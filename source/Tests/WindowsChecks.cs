// Copyright (C) 2026 Pip Desktop contributors
// SPDX-License-Identifier: GPL-3.0-only
// This program comes without warranty. See LICENSE for the full terms.

using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace PipDesktop {
    internal static class Tests {
        static int count;
        static void Check(bool valid, string message) {
            if (!valid) throw new Exception(message);
            count++;
        }
        static Snapshot Example() {
            return new Snapshot {
                Window = new IntPtr(712), Count = 2, Site = 0, Key = "selected",
                Button = "native-close", Peer = "other-tab", Address = "instagram.com/sample/", X = 700, Y = 24
            };
        }
        static void TrustAndScheduling() {
            Check(Sampling.DelayMs(false,true,0) == 0, "start is explicit");
            Check(Sampling.DelayMs(false,true,270) == 0, "pause wins over snooze");
            Check(Sampling.DelayMs(true,false,0) == 900, "idle cadence");
            Check(Sampling.DelayMs(true,true,0) == 225, "active cadence");
            Check(Sampling.DelayMs(true,true,300) == 300000, "one wake after snooze");
            Check(Sampling.DelayMs(true,true,0.0001) == 1, "never round down a short snooze");
            Check(Sampling.DelayMs(true,false,-1) == 900, "snooze elapsed");
            var old = Settings.Decode(new string[]{"120", "17", "close"});
            Check(old.Seconds == 120 && old.Feeds == 17 && !old.Close, "migrate settings without restoring authority");
            old.Close = true;
            var saved = old.Encode();
            Check(saved.Length==3 && saved[2]=="nudge" && !Settings.Decode(saved).Close, "no saved close");
            Check(old.Close, "saving does not change the running session");
            Check(!Settings.Decode(new string[]{"0", "0", "close"}).Close, "bad preferences fail safe");
            var a = Example();
            var b = Example();
            Check(a.SameIdentity(b), "matches verified tab identity");
            Check(!a.SameTarget(b), "metadata alone cannot press");
            b.Address = "instagram.com/other/";
            Check(!a.SameIdentity(b), "profile move invalidates old close check");
            b = Example();
            b.Key = "new-tab";
            Check(!a.SameIdentity(b), "another tab at the same address");
            b = Example();
            b.Window = new IntPtr(900);
            Check(!a.SameIdentity(b), "different browser window");
            b = Example();
            b.Button = "";
            Check(!b.Identified && !a.SameIdentity(b), "unknown close button");
            b = Example();
            b.Editing = true;
            Check(!a.SameIdentity(b), "draft during confirmation");
            b = Example();
            b.X += 5;
            Check(!a.SameIdentity(b), "moved control");
            b = Example();
            b.Count = 1;
            Check(!a.SameIdentity(b), "last tab at confirmation");
            a.Address = "instagram.com/direct/inbox/";
            b = Example();
            b.Address = a.Address;
            Check(!a.SameIdentity(b), "excluded route despite a stale site ID");
        }
        static void InterruptionsAndPrivacy() {
            var config = new Settings { Seconds = 15, Close = true, Feeds = 3 };
            var clock = new Clocks();
            Check(clock.Tick(null, 0, "button", true, config, 0) == null, "unknown native tab");
            Check(clock.Tick("tab", 0, "button", true, config, 0, 0, 0) == null, "missing tab count");
            Check(!clock.Tick("tab", 0, "button", true, config, 0, 0, 1).Close, "last tab nudge only");
            Check(!clock.Tick("tab", 0, "", true, config, 0).Close, "no close without a button identity");
            clock.Clear();
            Indication state = null;
            for (int i=0; i<=40; i++) state = clock.Tick("tab",0,"button",true,config,i*0.25,100+i*0.25);
            Check(state.Seconds == 5 && state.Walk, "warning active before sleep");
            state = clock.Tick("tab",0,"button",true,config,10.25,1310.25);
            Check(state.Seconds == 5 && !state.Done && state.Fraction < 0.1, "wall clock alone jumped");
            state = clock.Tick("tab",0,"button",true,config,10.5,900);
            Check(state.Seconds == 5 && !state.Done, "wall clock rolled back");
            state = clock.Tick("tab",1,"button",true,config,11.5,901);
            Check(state.Seconds == 15, "no charge inherited across supported sites");
            clock.Clear();
            for (int i=0; i<=14; i++) state = clock.Tick("tab",0,"button",true,config,i);
            state = clock.Tick("tab",0,"button",true,config,15,15,3);
            Check(!state.Done && state.Seconds == 1 && state.Fraction < 0.1, "strip changed at final second");
            for (int i=16;i<19;i++) state = clock.Tick("tab",0,"button",true,config,i,i,3);
            Check(!state.Done, "strip change requires new visible warning");
            Check(clock.Tick("tab",0,"button",true,config,19,19,3).Done, "new warning completes once stable");
            clock.Pause();
            state = clock.Tick("tab",0,"button",true,config,19.1,19.1,3);
            Check(!state.Done && state.Seconds == 1, "sub-poll overlay interruption invalidates action");
            clock.Clear();
            for (int i=0;i<=10;i++) state=clock.Tick("feed",0,"button",true,config,i);
            Check(clock.Tick("feed",-1,"button",true,config,11)==null,"DM cancels countdown");
            Check(clock.Tick("feed",0,"button",true,config,12).Seconds==15,"fresh visit after leaving");
            config.Close = false;
            clock.Clear(); // starting a new mode creates a new session
            for (int i=0;i<=15;i++) {
                state=clock.Tick("feed",0,"button",true,config,i);
                Check(!state.Close && state.Done == (i==15),"nudge never arms an action or completes early");
            }
        }
        static void InstagramStories() {
            const string first = "https://www.instagram.com/stories/pip.test_1/3456789012345678910/";
            const string next = "instagram.com/stories/pip.test_1/3456789012345678911/?source=tray";
            const string other = "instagram.com/stories/another_user/3456789012345678912";
            const string highlight = "www.instagram.com/stories/highlights/17876543210987654/";
            foreach (string url in new[] {
                first, next, other, highlight, "instagram.com/stories/pip.test_1/",
                "https://m.instagram.com/stories/_a/123456789/#play",
                "instagram.com/stories/User_28", "WWW.INSTAGRAM.COM/stories/a/1",
                "https://instagram.com/stories/highlights/17876543210987654?igsh=example"
            }) Check(Feeds.Which(url)==0, "missing Instagram viewer " + url);

            Check(Feeds.Which(first, true)==0 && Feeds.Which(highlight, true)==0, "embedded Story viewer");
            foreach (string path in new[] {
                "instagram.com/", "instagram.com/p/stories/", "instagram.com/reels/", "instagram.com/direct/",
                "instagram.com/?next=/stories/user/1", "instagram.com/#/stories/user/1", "instagram.com/stories/create/",
                "instagram.com/stories/invalid/12/delete/", "https://example.test/stories/pip/1234/", "x.com/home"
            }) Check(Feeds.Which(path,true)<0, "unrelated dialog: " + path);

            // Only viewing routes count. Never use a wildcard for stories/.
            foreach (string path in new[] {
                "", "highlights/", "highlights/edit/", "highlights/12/edit/", "archive/",
                "create/", "create/1234/", "edit/", "upload/", "drafts/", "settings/",
                "camera/", "DIRECT/", "accounts/", "share/", "user/reply/", "user/123/reply/",
                "user/abc/", "user/123abc/", "user/0/", "user/123456789012345678901/",
                "user../123/", ".bad/123/", "bad./123/", "a..b/123/", "a-b/123/",
                "a%2Fb/123/", "abcdefghijklmnopqrstuvwxyz12345/123/", "/user/123/"
            }) Check(Feeds.Which("instagram.com/stories/"+path)<0, "not a viewer: " + path);
            Check(Feeds.Which("instagram.com.evil.test/stories/pip/123/")<0, "lookalike Story host");
            Check(Feeds.Which("instagram.com/direct/t/123/?next=/stories/pip/123/")<0, "Story in a DM link");
            Check(Feeds.Which("instagram.com/create/story/")<0, "Story composer");

            // Drive the real matching and timing code together, not just a site ID.
            var config = new Settings { Seconds=15, Feeds=1, Close=true, Scope=Access.Regular };
            var clock = new Clocks();
            Indication state = null;
            for (int second=0; second<=15; second++) {
                string url = second<6 ? "instagram.com/" : second<8 ? first : second<10 ? next :
                    second<12 ? other : second<14 ? highlight : "instagram.com/pip.test_1/";
                state = clock.Tick("same-tab", Feeds.Which(url), "close", true, config, second);
                Check(state!=null && state.Seconds==Math.Max(1,15-second) && state.Close &&
                    state.Walk==(second>=7) && state.Done==(second==15), "feed/Story continuity: " + second);
            }
            Check(clock.Tick("separate-tab", Feeds.Which(first), "close", true, config, 15).Seconds==15,
                "independent Story tab");
            clock.Clear();
            for (int second=0; second<=15; second++) {
                state = clock.Tick("viewer", Feeds.Which(second<10 ? "instagram.com" : first), "close", true, config, second);
            }
            Check(state!=null && state.Done && state.Close, "finish in Stories without restarting the walk");
            var before = Example();
            var after = Example();
            before.Address = after.Address = first;
            Check(before.SameIdentity(after), "stable Story can be reverified");
            after.WebDialog = true;
            Check(!before.SameIdentity(after), "changed dialog cancels final verification");
            before.WebDialog = true;
            Check(before.SameIdentity(after), "verified Story dialog");
            after.Address = next;
            Check(!before.SameIdentity(after), "auto-advance invalidates a stale close");
            clock.OnEdit("viewer", Feeds.Which(first), 16);
            state = clock.Tick("viewer", Feeds.Which(next), "close", true, config, 17);
            Check(state!=null && !state.Close && !state.Done, "Story reply blocks closing");
            Check(clock.Tick("viewer", Feeds.Which("instagram.com/direct/inbox/"), "close", true, config, 18)==null,
                "DM from Story ends the visit");
            Check(clock.Tick("viewer", Feeds.Which(other), "close", true, config, 19).Seconds==15,
                "fresh timer after an excluded route");
        }
        static void GuardedVisits() {
            var config = new Settings { Seconds=15, Feeds=3, Close=true, Scope=Access.Regular };
            foreach (bool editing in new[] { true, false }) {
                var clocks = new Clocks();
                int actions=0, reminders=0;
                if (editing) clocks.OnEdit("one",0,0);
                for (int second=1; second<=48; second++) {
                    var state = clocks.Tick("one",0,"button",true,config,second);
                    if (!state.Done) continue;
                    if (state.Close) actions++;
                    else reminders++;
                    // Model the user cancelling an attempted close, or staying
                    // on the same tab after a reminder with a draft present.
                    clocks.FinishCycle("one",state.Close);
                }
                Check(actions==(editing ? 0 : 1) && reminders+actions==3, "guard survives three full cycles");
                Check(clocks.HasVisits && !clocks.NeedsButton(config), "guarded visit needs no close lookup");
                clocks.RestartTimers();
                Check(!clocks.Tick("one",0,"button",true,config,55).Close, "snoozing keeps a draft protected");
                Check(clocks.Tick("two",0,"button",true,config,56).Close, "guard belongs to one tab");
                Check(!clocks.Tick("one",0,"button",true,config,3700).Close, "idle timeout never restores authority");
                clocks.Leave("one");
                Check(clocks.Tick("one",0,"button",true,config,3701).Close, "explicit departure ends visit");
                clocks.Clear();
                Check(!clocks.HasVisits, "revocation forgets retained visits");
            }
            var many = new Clocks();
            many.OnEdit("draft",0,0);
            for (int i=1; i<=180; i++) many.Tick("other-"+i,0,"button",true,config,i);
            Check(!many.Tick("draft",0,"button",true,config,181).Close, "evict inactive unguarded visits first");
            many.Pause();
            many.OnEdit(null,0,182);
            many.Leave(null);
            Check(!many.Tick("draft",0,"button",true,config,183).Close, "null key never clears a draft");
        }
        static void ChangingControls() {
            var config = new Settings { Seconds=15, Scope=Access.Regular };
            foreach (bool closing in new[] { false, true }) {
                config.Close = closing;
                foreach (string drift in new[] { "count", "button", "available", "position", "dpi" }) {
                    var clock = new Clocks();
                    Indication state = null;
                    int last=15;
                    bool steady=true, early=false;
                    for (int tick=0;tick<=60;tick++) {
                        bool flicker = tick>24 && tick%2!=0;
                        string button = drift=="button" && flicker ? "new" : "original";
                        bool available = drift!="available" || !flicker;
                        int tabs = drift=="count" && flicker ? 3 : 2;
                        double scale = drift=="dpi" && flicker ? 1.25 : 1;
                        double x = drift=="position" && flicker ? 135 : 100;
                        state=clock.Tick("feed",0,button,available,config,tick*0.25,null,tabs,x,24,scale);
                        steady &= state.Seconds<=last && state.Seconds==Math.Max(1,(int)Math.Ceiling(15-tick*0.25));
                        early |= state.Done && tick<60;
                        last=state.Seconds;
                    }
                    Check(steady && !early, "countdown stays live during "+drift);
                    Check(state.Done && !state.Close, "unstable target ends as reminder: "+drift);
                }
            }
            var oneMove = new Clocks();
            Indication step = null;
            for (int i=0;i<=18;i++) step=oneMove.Tick("feed",0,"button",true,config,i,null,2,i<15 ? 200 : 240,19);
            Check(!step.Done && step.Walk && step.Close,"one move needs a fresh visible warning");
            step=oneMove.Tick("feed",0,"button",true,config,19,null,2,240,19);
            Check(step.Done && step.Close,"stable new location can be reverified");
            Check(oneMove.Tick("feed",0,"button",true,config,20,null,251)==null,"out-of-range tab count");
            var a=Example();
            var b=Example();
            b.Scale=1.5;
            Check(!a.SameIdentity(b),"mixed DPI final check");
            b=Example();
            b.Right=900;
            Check(!a.SameIdentity(b),"resized window before press");
            b=Example();
            b.Button=b.Key;
            Check(!b.Identified,"button and tab must be distinct");
            b=Example();
            b.X=Double.NaN;
            Check(!b.Identified,"invalid control location");
            a.Right=1400;
            Check(Walker.FitsWarning(a,0,0,1920,1040),"on screen");
            a.X=-610;
            a.Right=100;
            Check(Walker.FitsWarning(a,-1920,0,0,1080),"negative-coordinate monitor");
            a.X=-30;
            Check(!Walker.FitsWarning(a,-1920,0,0,1080),"clipped countdown");
            a.X=-610;
            a.Scale=2;
            a.Y=18;
            Check(!Walker.FitsWarning(a,-1920,0,0,1080),"hidden high-DPI tab bar");
            a.Y=48;
            Check(Walker.FitsWarning(a,-1920,0,0,1080),"high-DPI screen");
        }
        static void NarrowRoutes() {
            foreach (string leaf in new[] { "upload", "COMPOSE", "inbox", "new", "edit", "archive", "drafts", "privacy", "accounts", "delete", "logout", "messages", "settings" }) {
                Check(Feeds.Which("instagram.com/"+leaf+"/")<0, "reserved page not a profile: "+leaf);
                Check(Feeds.Which("instagram.com/_u/"+leaf+"/")<0, "reserved profile alias: "+leaf);
                Check(Feeds.Which("instagram.com/reels/"+leaf+"/")<0, "not a Reel: "+leaf);
            }
            foreach (string url in new[] { "instagram.com/p/C45Z0b-aq__", "https://www.instagram.com/reel/C4Ja3DR83ST/",
                "instagram.com/demo.user/p/C44TJN55SsA/?view=grid", "m.instagram.com/user/reel/C42AAQWDDou/#post" }) {
                Check(Feeds.Which(url,true)==0 && Feeds.Which(url)==0,"valid in-page media viewer");
            }
            foreach (string url in new[] { "instagram.com/explore/", "instagram.com/p/short", "instagram.com/direct/p/A1234567890/",
                "instagram.com/p/A1112223334/edit/", "instagram.com/direct/?go=/reel/C45Z0b-aq__", "instagram.com/settings/reel/C45Z0b-aq__",
                "instagram.com/stories/upload/123", "instagram.com/reels/", "instagram.com/p/C45Z0b-aq__\n.../edit",
                "https://youtube.com/shorts/C45Z0b-aq__", "instagram.com@foo.invalid/p/C45Z0b-aq__" }) {
                Check(Feeds.Which(url,true)<0,"restricted modal route");
            }
            foreach (string url in new[] { "instagram.com/"+new string('x',513), "instagram.com/a\nb/", "instagram.com/..",
                "instagram.com:443/", "instagram.com/ab%2fcd", "instagram.com/…", "instagram.com/?"+new string('q',4096),
                "tiktok.com/messages", "tiktok.com/upload", "youtube.com/shorts/create", "youtube.com/watch?v=feed", "reddit.com/r/ex/submit/",
                "reddit.com/message/inbox", "x.com/i/flow/login", "x.com/compose/post", "x.com/messages?go=/home" }) {
                Check(Feeds.Which(url)<0,"unexpected monitoring outside selected feeds");
            }
            foreach (string url in new[] { "instagram.com/demo/reels/", "www.tiktok.com/following?from=home", "youtube.com/shorts/Ab1_xyDrr2A#sample", "reddit.com/r/test/new/", "x.com/explore/" }) {
                Check(Feeds.Which(url)>=0,"existing feed no longer recognized");
            }
        }
        static void LastTabSafety() {
            var before = Example();
            var after = Example();
            after.Peer = null;
            Check(!after.Identified && !before.SameIdentity(after),"a count is not independent proof of a second tab");
            after.Peer = "different-tab";
            Check(!before.SameIdentity(after),"different peer despite unchanged count");
            var selected = new Rect(121,91,311,44);
            var normal = new Rect(429,91,311,44);
            var shrinking = new Rect(429,91,177,44);
            before.Peer = Browser.PeerToken("second",normal,selected,1);
            after.Peer = Browser.PeerToken("second",shrinking,selected,1);
            Check(before.Identified && after.Identified && !before.SameIdentity(after),"animated closing peer invalidates old action");
            Check(Browser.PeerToken("second",Rect.Empty,selected,1)==null,"invisible peer");
            Check(Browser.PeerToken("second",selected,selected,1)==null,"overlapping duplicate");
            Check(Browser.PeerToken("second",new Rect(430,91,3,44),selected,1)==null,"collapsed tab");
            Check(Browser.PeerToken("second",new Rect(430,192,100,44),selected,1)==null,"other row");
            Check(Browser.PeerToken(null,normal,selected,1)==null,"unknown peer identity");
            var timer = new Clocks();
            var config = new Settings { Seconds=15, Scope=Access.Regular, Close=true };
            Indication step=null;
            for (int i=0;i<=15;i++) step=timer.Tick("active",0,"button",true,config,i,null,2,410,100,1,
                i==15 ? after.Peer : before.Peer);
            Check(!step.Done && step.Walk,"shrinking peer cancels last second");
            for (int i=16;i<=20;i++) step=timer.Tick("active",0,"",false,config,i,null,1,410,100,1,null);
            Check(step.Done && !step.Close,"last real tab can only be nudged");
            Check(Sampling.SettleMs>=350 && Sampling.SettleMs<600,"bounded settling interval");
            Check(Sampling.OnTime(0.41,0.42,0.70),"ordinary confirmation");
            Check(!Sampling.OnTime(0.40,11.9,0.70),"suspend during settlement");
            Check(!Sampling.OnTime(0.40,-0.3,0.70),"clock rollback during settlement");
            Check(!Sampling.OnTime(1.35,1.35,1.1),"overdue final action");
        }
        static void AdaptiveSampling() {
            foreach (int limit in Settings.Limits) {
                foreach (bool closing in new[] {false,true}) {
                    var config = new Settings { Seconds=limit, Close=closing, Scope=Access.Regular };
                    var clocks = new Clocks();
                    int reads=0, searches=0, elapsed=0;
                    bool searchedEarly=false, missed=false;
                    Indication state=null;
                    while (elapsed <= (limit+2)*1000) {
                        bool scan=clocks.NeedsButton(config);
                        if (scan) searches++;
                        if (scan && elapsed<(limit-11)*1000) searchedEarly=true;
                        state=clocks.Tick("timed",0,scan ? "button" : "",scan,config,elapsed/1000.0);
                        reads++;
                        if (state.Walk && closing && !state.Close) missed=true;
                        if (state.Done) break;
                        elapsed+=Sampling.DelayMs(true,true,0,state.Seconds);
                    }
                    Check(state.Done && elapsed>=limit*1000 && elapsed<limit*1000+500,"cadence deadline "+limit);
                    Check(!searchedEarly && !missed && (closing ? searches>0 && searches<51 : searches==0),"deferred search "+limit);
                    Check(state.Close==closing && (limit<60 || reads<limit*3),"less work before the warning "+limit);
                }
            }
            Check(Sampling.DelayMs(true,true,0,16)==500 && Sampling.DelayMs(true,true,0,15)==225,"fast final approach");
            Check(Sampling.DelayMs(false,true,0,300)==0 && Sampling.DelayMs(true,true,300,300)==300000,"no new idle timer");
        }
        static void AccessChecks() {
            Check(new Settings().Scope == Access.Unset, "no default authority");
            Check(!Settings.Decode(new[] {"15", "1"}).Allowed, "two-line legacy preferences");
            Check(!Settings.Decode(new[] {"15", "1", "close"}).Allowed, "legacy close is not consent");
            Check(!Settings.Decode(new[] {"15", "1", "close", "privacy-v1:all"}).Allowed, "malformed grant");
            Check(!Settings.Decode(new[] {"15", "0", "nudge", "privacy-v1:all"}).Allowed, "corrupt mask");
            Check(!Settings.Decode(new[] {"15", "1", "nudge", "privacy-v2:all"}).Allowed, "unknown scope version");
            Check(!Settings.Decode(new[] {"15", "1", "nudge", "privacy-v1:all", "more"}).Allowed, "bad length");
            foreach (var scope in new[] {Access.Off, Access.Regular, Access.All}) {
                var settings = new Settings { Feeds = 7, Seconds = 120, Scope = scope, Close = true };
                var copy = Settings.Decode(settings.Encode());
                Check(copy.Scope == scope && copy.Feeds == 7 && copy.Seconds == 120, "round trip " + scope);
                Check(!copy.Close && settings.Close, "close remains session-only " + scope);
            }
            Check(!Privacy.Covers(Access.Unset, true, false), "no permission before onboarding");
            Check(!Privacy.Covers(Access.Off, true, false), "revoked");
            Check(!Privacy.Covers((Access)44, true, false), "unrecognized scope denied");
            Check(Privacy.Covers(Access.Regular, true, false), "positive regular marker");
            Check(!Privacy.Covers(Access.Regular, false, false), "no marker means skip");
            Check(!Privacy.Covers(Access.Regular, true, true), "private indicator takes precedence");
            Check(Privacy.Covers(Access.All, false, true), "opt in to private windows");
            Check(Privacy.PrivateLabel("New Private Window") && Privacy.PrivateLabel("INCOGNITO"), "private markers");
            Check(!Privacy.PrivateLabel(null) && !Privacy.PrivateLabel("You"), "no private label");
            int visits = 0;
            Check(Browser.Read(false, Access.Off, () => { visits++; return false; }) == null && visits == 0,
                "revocation gates discovery");
            Check(Browser.Read(true, Access.All, () => false) == null, "invalidated request cannot verify");
            var folder = Path.GetFullPath(Path.Combine("artifacts", Guid.NewGuid().ToString("N")));
            try {
                var path = Path.Combine(folder, "preferences");
                var value = new Settings { Scope = Access.Regular, Feeds = 5 };
                Check(value.SaveAt(path) && Settings.Decode(File.ReadAllLines(path)).Allowed, "stored locally");
                value.Scope = Access.Off;
                Check(value.SaveAt(path) && Settings.Decode(File.ReadAllLines(path)).Scope == Access.Off, "replaced with off");
                Check(Directory.GetFiles(folder).Length == 1, "no leftover temporary file");
                Check(!value.SaveAt(Path.Combine(path, "invalid")), "write error reported");
            } finally {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
        static void Click(Button button) {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Render(Panel ui, string name) {
            var view = (FrameworkElement)ui.Window.Content;
            var size = new Size(396,586);
            view.Measure(size);
            view.Arrange(new Rect(size));
            view.UpdateLayout();
            Check(((ScrollViewer)view).ScrollableHeight == 0, "fits at normal window height: " + name);
            var output = new RenderTargetBitmap(495,733,120,120,PixelFormats.Pbgra32);
            output.Render(view);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(output));
            Directory.CreateDirectory("artifacts");
            using (var writer = File.Create(Path.Combine("artifacts", name + ".png"))) encoder.Save(writer);
        }
        static void PanelChecks() {
            var notice = Panel.LicenseWindow();
            var contents = (DockPanel)notice.Content;
            var terms = (TextBox)contents.Children[contents.Children.Count-1];
            Check(terms.IsReadOnly && terms.Text.Contains("GNU GENERAL PUBLIC LICENSE"), "license available offline");
            Check(terms.Text.Contains("Version 3, 29 June 2007") && terms.Text.Contains("END OF TERMS AND CONDITIONS"),
                "complete GPL version 3 text");
            Check(((TextBlock)contents.Children[1]).Text.Contains("no warranty"), "visible warranty notice");
            Check(((Button)contents.Children[2]).IsCancel, "keyboard dismissal of license");
            notice.Close();
            var ui = new Panel(new Settings());
            Settings started = null;
            Access stored = Access.Unset;
            ui.Apply = value => started = value;
            ui.StoreAccess = choice => { stored = choice; return true; };
            Check(ui.InPrivacy && !ui.Start.IsEnabled && ui.IncludePrivate.IsChecked == false, "private off initially");
            Render(ui, "setup");
            Click(ui.Start);
            Check(started == null && stored == Access.Unset, "no hidden start");
            Click(ui.Accept);
            Check(stored == Access.Regular && !ui.InPrivacy && started == null && ui.Start.IsEnabled, "grant does not start");
            Render(ui, "timer");
            Click(ui.Start);
            Check(started != null && started.Allowed && !started.Close, "explicit start with nudge");
            var restored = Settings.Decode(started.Encode());
            started = null;
            ui.Populate(restored, false);
            Check(!ui.InPrivacy && ui.Start.IsEnabled && started == null, "no repeat consent or automatic start");
            Click(ui.PrivacyLink);
            Check(ui.InPrivacy && !ui.Start.IsEnabled, "privacy open");
            Render(ui, "privacy");
            ui.IncludePrivate.IsChecked = true;
            Click(ui.PrivacyLink);
            Check(!ui.InPrivacy && stored == Access.Regular, "Back cancels");
            Click(ui.PrivacyLink);
            Check(ui.IncludePrivate.IsChecked == false, "discarded broader choice");
            ui.IncludePrivate.IsChecked = true;
            Click(ui.Accept);
            Check(stored == Access.All && !ui.InPrivacy && started == null, "broader choice is explicit");
            ui.Populate(new Settings { Feeds = 7, Scope = stored, Close = true }, true);
            Click(ui.PrivacyLink);
            Check(ui.IncludePrivate.IsChecked == true, "show current choice");
            Click(ui.Decline);
            Check(stored == Access.Off && started == null && !ui.InPrivacy, "turn off");
            Click(ui.Start);
            Check(ui.InPrivacy && started == null, "off goes to privacy, never starts");
            Click(ui.Accept);
            Click(ui.Start);
            Check(started != null && !started.Close && started.Feeds == 7 && started.Scope == Access.Regular,
                "changing access clears close but keeps feeds");
            ui.Populate(new Settings { Feeds = 0, Scope = stored }, false);
            Check(!ui.Start.IsEnabled, "must choose a feed");
            ui.Populate(new Settings(), false);
            Click(ui.Decline);
            Check(stored == Access.Off && !ui.InPrivacy, "decline stored");
            ui.Populate(Settings.Decode(new Settings { Scope = stored }.Encode()), false);
            Check(!ui.InPrivacy && (string)ui.Start.Content == "Review privacy", "decline remembered");
            started = null;
            ui.StoreAccess = choice => false;
            Click(ui.Start);
            Click(ui.Accept);
            Click(ui.Start);
            Check(ui.InPrivacy && !ui.Start.IsEnabled && started == null, "failed save cannot grant checks");
        }
        [STAThread]
        static int Main() {
            try {
                TrustAndScheduling();
                InterruptionsAndPrivacy();
                var config = new Settings();
                Check(!config.Close && config.Seconds == 15 && config.Enabled(0), "default");
                foreach (string url in new[]{"instagram.com", "https://www.instagram.com/", "instagram.com/user.name_2/reels/", "instagram.com/_a/tagged/", "m.instagram.com/reels/", "www.instagram.com/reel/X-34/", "https://instagram.com/p/abcd/?igsh=123", "instagram.com/demo.one/"})
                    Check(Feeds.Which(url) == 0, "missing Instagram route " + url);
                foreach (string url in new[]{"", "instagram.com.evil.test", "instagram.com@other.invalid/a", "instagram.com/direct/", "instagram.com/direct/inbox/", "instagram.com/accounts/login/", "instagram.com/accounts/", "instagram.com/a..b/", "http://instagram.com/", "instagram.com:8123", "https://instagram.com/create/", "youtube.com/", "youtube.com/watch?v=123", "x.com/messages", "instagram.com/a%2Fb/"})
                    Check(Feeds.Which(url) < 0, "invalid feed " + url);
                Check(Feeds.Which("www.tiktok.com/foryou/") == 1, "TikTok");
                Check(Feeds.Which("youtube.com/shorts/kbo07") == 2, "Shorts");
                Check(Feeds.Which("reddit.com/r/design/top/") == 3, "Reddit");
                Check(Feeds.Which("https://x.com/home") == 4, "X");
                var t = new Clocks();
                config.Close = true;
                Indication state = null;
                for (int i=0; i<=40; i++) state = t.Tick("first",0,"x",true,config,i*0.25);
                Check(state.Close && state.Walk && state.Seconds == 5 && !state.Done, "profile countdown");
                t.Pause();
                state = t.Tick("first",0,"x",true,config,67);
                Check(state.Seconds == 5 && state.Fraction < 0.1, "screenshot pause");
                for (int i=1;i<=20;i++) state=t.Tick("first",0,"x",true,config,67+i*0.25);
                Check(state.Done && state.Close, "close after full warning");
                Check(t.Tick("other",0,"x",true,config,73).Seconds == 15, "independent tabs");
                t.OnEdit("first", 0, 74);
                Check(!t.Tick("first",0,"x",true,config,75).Close,"draft skips close");
                Check(!t.Tick("other",0,"x",false,config,75).Close,"no close action");
                Check(t.Tick("other", -1,"x",true,config,75) == null, "excluded profile section");
                t.Clear();
                for(int i=0;i<=14;i++) state=t.Tick("tab",0,"x",true,config,i);
                Check(state.Seconds == 1 && !state.Done, "one second");
                state = t.Tick("tab",0,"x",true,config,145);
                Check(!state.Done && state.Seconds == 1,"sleep pause");
                for(int i=1;i<=3;i++) state=t.Tick("tab",0,"x",true,config,145+i);
                Check(!state.Done,"minimum walk after pause");
                Check(t.Tick("tab",0,"x",true,config,149).Done,"enough time after pause");
                t.Clear();
                for (int i=0; i<15;i++) state = t.Tick("first",0,"x",true,config,i);
                Check(!t.Tick("first",0,"new",true,config,15).Done,"new button cancels pending close");
                InstagramStories();
                GuardedVisits();
                ChangingControls();
                NarrowRoutes();
                LastTabSafety();
                AdaptiveSampling();
                AccessChecks();
                PanelChecks();
                Console.WriteLine(count + " timer, matching, safety and settings checks passed.");
                return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
