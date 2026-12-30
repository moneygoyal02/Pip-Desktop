// Copyright (C) 2026 Pip Desktop contributors
// SPDX-License-Identifier: GPL-3.0-only
// This program comes without warranty. See LICENSE for the full terms.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace PipDesktop {
    // Absence of a choice is not permission, including after an upgrade.
    internal enum Access { Unset, Off, Regular, All }

    internal static class Privacy {
        internal static bool Enabled(Access scope) {
            return scope == Access.Regular || scope == Access.All;
        }
        internal static bool Covers(Access scope, bool regular, bool privateIndicator) {
            return scope == Access.All || (scope == Access.Regular && regular && !privateIndicator);
        }
        internal static bool PrivateLabel(string label) {
            return label != null && (label.IndexOf("incognito", StringComparison.OrdinalIgnoreCase) >= 0 ||
                label.IndexOf("private", StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }

    internal sealed class Settings {
        internal static readonly int[] Limits = { 15, 30, 60, 120, 300, 600, 900 };
        internal static readonly string[] Labels = { "15 seconds", "30 seconds", "1 minute", "2 minutes", "5 minutes", "10 minutes", "15 minutes" };
        internal static readonly string[] Sites = { "Instagram", "TikTok", "YouTube Shorts", "Reddit", "X" };
        internal int Seconds = 15;
        internal int Feeds = 1;
        internal Access Scope;
        internal bool Allowed { get { return Privacy.Enabled(Scope); } }
        internal bool Close;
        internal bool Enabled(int feed) { return feed >= 0 && feed < Sites.Length && (Feeds & (1 << feed)) != 0; }
        static string Location {
            get {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PipDesktop", "settings.txt");
            }
        }
        // Migrate the old limit and feed mask, never an old close flag or an
        // implicit grant. Unknown or malformed choices need a new decision.
        internal static Settings Decode(string[] fields) {
            int seconds, feeds;
            if (fields == null || fields.Length < 2 || fields.Length > 4 ||
                !Int32.TryParse(fields[0], out seconds) || !Limits.Contains(seconds) ||
                !Int32.TryParse(fields[1], out feeds) || feeds < 1 || feeds >= 32) return new Settings();
            var result = new Settings { Seconds = seconds, Feeds = feeds };
            if (fields.Length == 4 && fields[2] == "nudge") {
                switch (fields[3]) {
                    case "privacy-v1:off": result.Scope = Access.Off; break;
                    case "privacy-v1:regular": result.Scope = Access.Regular; break;
                    case "privacy-v1:all": result.Scope = Access.All; break;
                }
            }
            return result;
        }
        internal string[] Encode() {
            var fields = new List<string> { Seconds.ToString(), Feeds.ToString(), "nudge" };
            switch (Scope) {
                case Access.Off: fields.Add("privacy-v1:off"); break;
                case Access.Regular: fields.Add("privacy-v1:regular"); break;
                case Access.All: fields.Add("privacy-v1:all"); break;
            }
            return fields.ToArray();
        }
        internal static Settings Read() {
            try {
                return Decode(File.ReadAllLines(Location));
            } catch (IOException) {
            } catch (UnauthorizedAccessException) { }
            return new Settings();
        }
        internal bool Save() { return SaveAt(Location); }
        internal bool SaveAt(string path) {
            string next = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(next, Encode());
                if (File.Exists(path)) File.Replace(next, path, null);
                else File.Move(next, path);
                return true;
            } catch (IOException) {
            } catch (UnauthorizedAccessException) { }
            try { File.Delete(next); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return false;
        }
        internal bool Matches(Settings other) {
            return Seconds == other.Seconds && Feeds == other.Feeds && Close == other.Close && Scope == other.Scope;
        }
    }

    // A toolbar often omits the scheme and www. Reject credentials, lookalike
    // hosts, paths outside the selected feeds and anything the bar truncates.
    internal static class Feeds {
        static readonly char[] suffix = { '?', '#' };
        static readonly Regex[] rules = Read();
        static Regex[] Read() {
            var list = new List<Regex>();
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Pip.feeds"))
            using (var reader = new StreamReader(stream)) {
                while (!reader.EndOfStream) {
                    string row = reader.ReadLine().Trim();
                    if (row.Length != 0) list.Add(new Regex(row, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)));
                }
            }
            if (list.Count != Settings.Sites.Length + 1) throw new InvalidDataException("Invalid site rules");
            return list.ToArray();
        }
        internal static int Which(string address, bool viewerOnly = false) {
            if (String.IsNullOrEmpty(address) || address.Length > 4096 || address.Contains("\u2026")) return -1;
            int end = address.IndexOfAny(suffix);
            string path = end < 0 ? address : address.Substring(0, end);
            if (path.Length > 512) return -1;
            for (int i = 0; i < path.Length; i++) {
                char c = path[i];
                if (c < 33 || c > 126 || c == '\\') return -1;
            }
            try {
                // The last expression is a second, narrower gate for embedded
                // Instagram viewers. It cannot independently authorize a site.
                if (viewerOnly) return rules[0].IsMatch(path) && rules[Settings.Sites.Length].IsMatch(path) ? 0 : -1;
                for (int i = 0; i < Settings.Sites.Length; i++) if (rules[i].IsMatch(path)) return i;
            } catch (RegexMatchTimeoutException) { return -1; }
            return -1;
        }
    }

    // No monitoring pulse until Start. A snooze schedules its expiry, not a
    // sequence of wake-ups to update a tooltip the user cannot currently see.
    internal static class Sampling {
        internal const int SettleMs = 400;
        internal static bool OnTime(double elapsed, double wall, double maxAge) {
            return elapsed >= 0 && elapsed < maxAge && wall >= 0 && wall < maxAge && Math.Abs(wall-elapsed)<0.25;
        }
        internal static int DelayMs(bool running, bool active, double snoozeLeft, int secondsLeft = 0) {
            if (!running) return 0;
            if (snoozeLeft > 0) return (int)Math.Ceiling(Math.Min(300, snoozeLeft) * 1000);
            if (!active) return 900;
            // Long visits need fewer native inspections, not coarser timekeeping.
            return secondsLeft > 15 ? 500 : 225;
        }
    }

    internal sealed class Indication {
        internal double Fraction;
        internal int Seconds;
        internal bool Walk, Close, Done;
        internal string Detail;
    }

    // Progress is per native tab, not per address. Never store a URL in the clock.
    // Only a continuous visible walk authorizes an action. After any break the
    // remaining number holds until the warning is visible for at least 4 s.
    internal sealed class Clocks {
        sealed class Record {
            internal int Site;
            internal double Spent, Seen;
            internal bool Draft, Attempted;
        }
        readonly Dictionary<string,Record> sessions = new Dictionary<string,Record>();
        Record active;
        string target, otherTab;
        int tabCount;
        double last, lastWall, shown, anchorX, anchorY, anchorScale;
        bool walking, action;
        int changes;
        internal bool HasVisits { get { return sessions.Count != 0; } }
        internal bool NeedsButton(Settings config) {
            if (!config.Close || !config.Allowed) return false;
            // Allow three seconds of headroom before the eight-second walk.
            // Include paused visits, so a late tab switch is ready to recheck.
            foreach (var visit in sessions.Values) {
                if (config.Enabled(visit.Site) && !visit.Draft && !visit.Attempted &&
                    config.Seconds - visit.Spent <= 11) return true;
            }
            return false;
        }
        internal void Pause() {
            active = null;
            target = otherTab = null;
            shown = 0;
            changes = 0;
            walking = false;
        }
        internal void Clear() { sessions.Clear(); Pause(); }
        internal void RestartTimers() {
            // Snooze and a new limit reset time, but do not make drafts safe.
            foreach (var visit in sessions.Values) visit.Spent = 0;
            Pause();
        }
        internal void Leave(string key) {
            if (!String.IsNullOrEmpty(key)) sessions.Remove(key);
            Pause();
        }
        internal void FinishCycle(string key, bool attempted) {
            // A reminder is not a new visit. Record the attempt BEFORE native
            // verification so a cancelled close or focus change cannot retry it.
            Record rec;
            if (!String.IsNullOrEmpty(key) && sessions.TryGetValue(key, out rec)) {
                rec.Spent = 0;
                rec.Attempted |= attempted;
                if (!rec.Draft && !rec.Attempted) sessions.Remove(key);
            }
            Pause();
        }
        internal void OnEdit(string key, int site, double now) {
            if (site >= 0 && !String.IsNullOrEmpty(key)) Get(key, site, now).Draft = true;
            Pause();
        }
        Record Get(string key, int site, double now) {
            Record item;
            if (!sessions.TryGetValue(key, out item) || item.Site != site) {
                if (item == null && sessions.Count >= 128) {
                    // Prefer to evict an unprotected, inactive visit.
                    var oldest = sessions.OrderBy(x => x.Value.Draft || x.Value.Attempted)
                        .ThenBy(x => x.Value.Seen).First();
                    sessions.Remove(oldest.Key);
                }
                item = new Record { Site = site };
                sessions[key] = item;
            } else if (now - item.Seen > 3600) {
                // A long absence expires timing, not a known draft or attempted close.
                item.Spent = 0;
            }
            item.Seen = now;
            return item;
        }
        internal Indication Tick(string key, int site, string button, bool available,
                                 Settings config, double now, double? wallTime = null, int count = 2,
                                 double x = 0, double y = 0, double scale = 1, string peer = null) {
            if (String.IsNullOrEmpty(key) || count < 1 || count > 250) { Pause(); return null; }
            if (!config.Enabled(site)) { Leave(key); return null; }
            var rec = Get(key, site, now);
            bool eligible = config.Close && available && !rec.Draft && !rec.Attempted && count > 1 &&
                !String.IsNullOrEmpty(button);
            double wall = wallTime ?? now;
            double dt = now - last;
            double wallStep = wall - lastWall;
            // Some monotonic clocks stop during sleep. A wall-clock discontinuity
            // must pause the walk, never spend a user's remaining seconds.
            bool interrupted = dt < 0 || dt > 1.75 || wallStep < -0.10 || wallStep > 1.75 ||
                Math.Abs(wallStep - dt) > 0.75;
            bool continuous = active == rec && !interrupted;
            if (!continuous) dt = 0;
            rec.Spent = Math.Min(config.Seconds, rec.Spent + dt);
            int left = Math.Max(1, (int)Math.Ceiling(config.Seconds - rec.Spent));
            bool warn = rec.Spent >= config.Seconds - 8;

            // The clock follows the selected tab. The right to close follows
            // a stable button. Never freeze time if a toolbar is refreshing.
            bool first = !continuous || !walking || !warn;
            if (first) changes = 0;
            bool moved = Math.Abs(anchorX - x) > 2 || Math.Abs(anchorY - y) > 2 ||
                Math.Abs(anchorScale - scale) > 0.01;
            bool changed = !first && changes < 2 && (eligible != action ||
                (eligible && (target != button || tabCount != count || peer != otherTab || moved)));
            if (changed) changes++;
            bool mayClose = eligible && changes < 2;
            if (first || changed) {
                shown = 0;
                anchorX = x;
                anchorY = y;
                anchorScale = scale;
            } else shown += dt;
            active = rec;
            tabCount = count;
            lastWall = wall;
            target = button;
            otherTab = peer;
            action = mayClose;
            last = now;
            walking = warn;
            return new Indication {
                Seconds = left, Walk = warn, Close = mayClose,
                Detail = mayClose ? "Close" : !config.Close ? "Nudge" :
                    rec.Draft ? "Nudge: draft protected" : rec.Attempted ? "Nudge: no retry" :
                    changes >= 2 ? "Nudge: tab bar changed" : count == 1 ? "Nudge: last tab" :
                    !warn ? "Close if safe" : "Nudge: no safe button",
                Fraction = Math.Min(1.0, (shown + 0.02) / Math.Max(3.50, config.Seconds - rec.Spent + shown - 0.50)),
                Done = rec.Spent >= config.Seconds && shown >= 4
            };
        }
    }
}
