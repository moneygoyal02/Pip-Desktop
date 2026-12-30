using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace PipDesktop {
    internal sealed class Settings {
        internal static readonly int[] Limits = { 15, 30, 60, 120, 300, 600, 900 };
        internal static readonly string[] Labels = { "15 seconds", "30 seconds", "1 minute", "2 minutes", "5 minutes", "10 minutes", "15 minutes" };
        internal static readonly string[] Sites = { "Instagram", "TikTok", "YouTube Shorts", "Reddit", "X" };
        internal int Seconds = 15;
        internal int Feeds = 1;
        internal bool Close;
        internal bool Enabled(int feed) { return feed >= 0 && feed < Sites.Length && (Feeds & (1 << feed)) != 0; }
        static string Location {
            get {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PipDesktop", "settings.txt");
            }
        }
        // Preferences do not grant permission to close anything. Read the old
        // three-line format too, deliberately ignoring its persisted close flag.
        internal static Settings Decode(string[] fields) {
            int seconds, feeds;
            if (fields != null && (fields.Length == 2 || fields.Length == 3) &&
                Int32.TryParse(fields[0], out seconds) && Limits.Contains(seconds) &&
                Int32.TryParse(fields[1], out feeds) && feeds > 0 && feeds < 32) {
                return new Settings { Seconds = seconds, Feeds = feeds };
            }
            return new Settings();
        }
        internal string[] Encode() {
            // Existing previews can still load these preferences after rollback.
            return new string[] { Seconds.ToString(), Feeds.ToString(), "nudge" };
        }
        internal static Settings Read() {
            try {
                return Decode(File.ReadAllLines(Location));
            } catch (IOException) {
            } catch (UnauthorizedAccessException) { }
            return new Settings();
        }
        internal bool Save() {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Location));
                File.WriteAllLines(Location, Encode());
                return true;
            } catch (IOException) { return false; }
              catch (UnauthorizedAccessException) { return false; }
        }
        internal bool Matches(Settings other) {
            return Seconds == other.Seconds && Feeds == other.Feeds && Close == other.Close;
        }
    }

    // A toolbar often omits the scheme and www. Reject credentials, lookalike
    // hosts, paths outside the selected feeds and anything the bar truncates.
    internal static class Feeds {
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
            if (list.Count != 5) throw new InvalidDataException("Invalid site rules");
            return list.ToArray();
        }
        internal static int Which(string address) {
            if (String.IsNullOrEmpty(address) || address.Length > 4096 || address.Contains("\u2026")) return -1;
            int end = address.IndexOfAny(new char[]{'?', '#'});
            string path = end < 0 ? address : address.Substring(0, end);
            if (path.Length > 512 || path.Any(ch => ch < 33 || ch > 126 || ch == '\\')) return -1;
            for (int i = 0; i < rules.Length; i++) if (rules[i].IsMatch(path)) return i;
            return -1;
        }
    }

    // No monitoring pulse until Start. A snooze schedules its expiry, not a
    // sequence of wake-ups to update a tooltip the user cannot currently see.
    internal static class Sampling {
        internal static int DelayMs(bool running, bool active, double snoozeLeft) {
            if (!running) return 0;
            if (snoozeLeft > 0) return (int)Math.Ceiling(Math.Min(300, snoozeLeft) * 1000);
            return active ? 225 : 900;
        }
    }

    internal sealed class Indication {
        internal double Fraction;
        internal int Seconds;
        internal bool Walk, Close, Done;
    }

    // Progress is per native tab, not per address. Never store a URL in the clock.
    // Only a continuous visible walk authorizes an action. After any break the
    // remaining number holds until the warning is visible for at least 4 s.
    internal sealed class Clocks {
        sealed class Record {
            internal int Site;
            internal double Spent, Seen;
            internal bool Draft;
        }
        readonly Dictionary<string,Record> sessions = new Dictionary<string,Record>();
        Record active;
        string target;
        int tabCount;
        double last, lastWall, shown;
        bool walking, action;
        internal void Pause() {
            active = null;
            target = null;
            shown = 0;
            walking = false;
        }
        internal void Clear() { sessions.Clear(); Pause(); }
        internal void Complete(string key) { sessions.Remove(key); Pause(); }
        internal void OnEdit(string key, int site, double now) {
            if (site >= 0) Get(key, site, now).Draft = true;
            Pause();
        }
        Record Get(string key, int site, double now) {
            Record item;
            if (!sessions.TryGetValue(key, out item) || item.Site != site || now - item.Seen > 3600) {
                if (sessions.Count >= 128) sessions.Remove(sessions.OrderBy(x => x.Value.Seen).First().Key);
                item = new Record { Site = site };
                sessions[key] = item;
            }
            item.Seen = now;
            return item;
        }
        internal Indication Tick(string key, int site, string button, bool available,
                                 Settings config, double now, double? wallTime = null, int count = 2) {
            if (String.IsNullOrEmpty(key) || count < 1) { Pause(); return null; }
            if (!config.Enabled(site)) { Complete(key); return null; }
            var rec = Get(key, site, now);
            bool mayClose = config.Close && available && !rec.Draft && count > 1 && !String.IsNullOrEmpty(button);
            double wall = wallTime ?? now;
            double dt = now - last;
            double wallStep = wall - lastWall;
            // Some monotonic clocks stop during sleep. A wall-clock discontinuity
            // must pause the walk, never spend a user's remaining seconds.
            bool interrupted = dt < 0 || dt > 1.75 || wallStep < -0.10 || wallStep > 1.75 ||
                Math.Abs(wallStep - dt) > 0.75;
            if (active != rec || interrupted || target != button || tabCount != count || mayClose != action) {
                dt = 0;
                walking = false;
                shown = 0;
            }
            rec.Spent = Math.Min(config.Seconds, rec.Spent + dt);
            int left = Math.Max(1, (int)Math.Ceiling(config.Seconds - rec.Spent));
            bool warn = rec.Spent >= config.Seconds - 8;
            if (warn && walking) shown += dt;
            else shown = 0;
            active = rec;
            tabCount = count;
            lastWall = wall;
            target = button;
            action = mayClose;
            last = now;
            walking = warn;
            return new Indication {
                Seconds = left, Walk = warn, Close = mayClose,
                Fraction = Math.Min(1.0, (shown + 0.02) / Math.Max(3.50, config.Seconds - rec.Spent + shown - 0.50)),
                Done = rec.Spent >= config.Seconds && shown >= 4
            };
        }
    }
}
