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
                Button = "native-close", Address = "instagram.com/sample/", X = 700, Y = 24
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
                AccessChecks();
                PanelChecks();
                Console.WriteLine(count + " timer, matching, safety and settings checks passed.");
                return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
