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
        [STAThread]
        static int Main() {
            try {
                TrustAndScheduling();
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
                var ui = new Panel(new Settings());
                var view = (FrameworkElement)ui.Window.Content;
                view.Measure(new Size(396,624));
                view.Arrange(new Rect(0,0,396,624));
                view.UpdateLayout();
                var output = new RenderTargetBitmap(495,780,120,120,PixelFormats.Pbgra32);
                output.Render(view);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(output));
                using(var writer=File.Create("panel.png")) encoder.Save(writer);
                Check(ui.Start.IsEnabled, "ready");
                ui.Populate(new Settings { Feeds=0 }, false);
                Check(!ui.Start.IsEnabled,"must choose a feed");
                Console.WriteLine(count + " timer, matching, safety and settings checks passed.");
                return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
