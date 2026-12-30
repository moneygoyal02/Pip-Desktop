// Copyright (C) 2026 Pip Desktop contributors
// SPDX-License-Identifier: GPL-3.0-only
// This program comes without warranty. See LICENSE for the full terms.

using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Pip Desktop")]
[assembly: AssemblyProduct("Pip Desktop")]
[assembly: AssemblyCopyright("Copyright (C) 2026 Pip Desktop contributors")]
[assembly: AssemblyDescription("Local focus timer for Brave and Chrome. GPL-3.0-only.")]
[assembly: AssemblyVersion("0.4.5.0")]
[assembly: AssemblyFileVersion("0.4.5.0")]
[assembly: AssemblyInformationalVersion("0.4.5-preview.1")]

namespace PipDesktop {
    internal sealed class App {
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        readonly Stopwatch timer = Stopwatch.StartNew();
        readonly Clocks clocks = new Clocks();
        readonly Panel panel;
        readonly Walker walker;
        readonly DispatcherTimer pulse = new DispatcherTimer();
        readonly Forms.NotifyIcon tray;
        readonly Forms.ToolStripMenuItem status, snooze;
        readonly Application app;
        Settings settings;
        double sleepUntil;
        bool running, wasStarted, checking, quitting;
        volatile int epoch;
        double Now() { return timer.Elapsed.TotalSeconds; }

        App(Application application) {
            app = application;
            settings = Settings.Read();
            panel = new Panel(settings);
            app.MainWindow = panel.Window;
            walker = new Walker(Now);
            // The overlay checks focus more often than the slower feed timer.
            // Invalidate outstanding checks even for a brief snipping overlay.
            walker.Interrupted += delegate {
                if (!running || quitting) return;
                ++epoch;
                clocks.Pause();
                Schedule(false);
                Label("Walk paused · checking focus");
            };
            var menu = new Forms.ContextMenuStrip();
            status = new Forms.ToolStripMenuItem("Pip · Ready") { Enabled = false };
            menu.Items.Add(status);
            menu.Items.Add("Settings and pause", null, delegate { Show(); });
            menu.Items.Add("Privacy…", null, delegate { Show(); panel.ShowPrivacy(); });
            snooze = new Forms.ToolStripMenuItem("Snooze 5 minutes");
            snooze.Click += delegate {
                if (!running) return;
                ++epoch;
                sleepUntil = sleepUntil > Now() ? 0 : Now() + 300;
                clocks.RestartTimers();
                walker.Stop();
                Schedule(true);
                Label(sleepUntil > Now() ? "Snoozed for 5 minutes" : "Watching selected feeds");
            };
            menu.Items.Add(snooze);
            menu.Items.Add(new Forms.ToolStripSeparator());
            var about = new Forms.ToolStripMenuItem("About Pip and license…");
            about.Click += delegate {
                if (quitting || !about.Enabled) return;
                if (!panel.Window.IsVisible) Show();
                if (!panel.Window.IsVisible) return;
                about.Enabled = false;
                try {
                    var notice = Panel.LicenseWindow();
                    notice.Owner = panel.Window;
                    notice.ShowDialog();
                } finally { about.Enabled = true; }
            };
            menu.Items.Add(about);
            menu.Items.Add("Quit Pip", null, delegate { Exit(); });
            tray = new Forms.NotifyIcon {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
                ContextMenuStrip = menu, Text = "Pip · Ready", Visible = true
            };
            tray.MouseClick += delegate(object sender, Forms.MouseEventArgs e) {
                if (e.Button == Forms.MouseButtons.Left) Show();
            };
            panel.Quit.Click += delegate { Exit(); };
            panel.StoreAccess = delegate(Access scope) {
                if (quitting || (scope != Access.Off && !Privacy.Enabled(scope))) return false;
                // Invalidate queued reads and any in-flight close before changing authority.
                ++epoch;
                running = false;
                pulse.Stop();
                walker.Stop();
                clocks.Clear();
                sleepUntil = 0;
                settings.Close = false;
                settings.Scope = scope;
                bool saved = settings.Save();
                if (!saved) settings.Scope = Access.Unset;
                Label(settings.Allowed ? (wasStarted ? "Paused" : "Ready") : "Address checks off");
                return saved;
            };
            panel.Apply = delegate(Settings value) {
                if (quitting || panel.InPrivacy || !settings.Allowed || value.Scope != settings.Scope || value.Feeds == 0) return;
                ++epoch;
                if (!settings.Matches(value)) clocks.RestartTimers();
                settings = value;
                bool saved = settings.Save();
                sleepUntil = 0;
                running = wasStarted = true;
                panel.Window.Hide();
                Schedule(true);
                Label("Watching selected feeds");
                tray.ShowBalloonTip(2500, "Pip is on", saved ? "Find Pip in the tray for settings, pause or snooze." :
                    "Settings could not be saved. This session still works.", Forms.ToolTipIcon.Info);
            };
            panel.Window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs args) {
                if (!quitting) {
                    args.Cancel = true;
                    app.Dispatcher.BeginInvoke(new Action(Exit));
                }
            };
            pulse.Tick += delegate { Poll(); };
            app.Exit += delegate { tray.Visible = false; tray.Dispose(); };
            Label(settings.Allowed ? "Ready" : "Address checks off");
        }
        void Schedule(bool activeFeed, int secondsLeft = 0) {
            int ms = Sampling.DelayMs(running && !quitting, activeFeed, sleepUntil - Now(), secondsLeft);
            if (ms == 0) {
                pulse.Stop();
                return;
            }
            var interval = TimeSpan.FromMilliseconds(ms);
            if (pulse.Interval != interval) pulse.Interval = interval;
            if (!pulse.IsEnabled) pulse.Start();
        }
        internal void Show() {
            if (quitting) return;
            ++epoch;
            running = false;
            pulse.Stop();
            clocks.Pause();
            walker.Stop();
            panel.Populate(settings, wasStarted);
            if (!panel.Window.IsVisible) panel.Window.Show();
            panel.Window.WindowState = WindowState.Normal;
            panel.Window.Activate();
            Label(settings.Allowed ? (wasStarted ? "Paused" : "Ready") : "Address checks off");
        }
        void Exit() {
            if (quitting) return;
            quitting = true;
            running = false;
            ++epoch;
            pulse.Stop();
            walker.Stop();
            app.Shutdown();
        }
        void Label(string text) {
            text = "Pip · " + text;
            if (tray.Text != text) { tray.Text = text; status.Text = text; }
            snooze.Enabled = running;
            snooze.Text = sleepUntil > Now() ? "End snooze" : "Snooze 5 minutes";
        }
        void Suspend(string text) {
            clocks.Pause();
            walker.Stop();
            Label(text);
        }
        async void Poll() {
            if (!running || checking || quitting || !settings.Allowed) return;
            if (sleepUntil > Now()) {
                Schedule(false);
                return;
            }
            bool activeFeed = false;
            int secondsLeft = 0;
            int version = epoch;
            checking = true;
            try {
                double before = Now();
                var scope = settings.Scope;
                int feeds = settings.Feeds;
                bool seekClose = clocks.NeedsButton(settings), hasVisits = clocks.HasVisits;
                var tab = await Task.Run(() => Browser.Read(false, scope, () => epoch == version,
                    feeds, seekClose, hasVisits));
                if (epoch != version || !running) return;
                if (tab != null && tab.PrivacyBlocked) {
                    Suspend("Window skipped · see Privacy");
                    return;
                }
                if (tab == null || !Browser.Active(tab.Window) || Now()-before > 0.95) {
                    Suspend("Waiting for a focused feed");
                    return;
                }
                if (!settings.Enabled(tab.Site)) {
                    clocks.Leave(tab.Key);
                    if (!walker.ComingBack) walker.Stop();
                    Label("Watching selected feeds");
                    return;
                }
                if (tab.Editing) {
                    clocks.OnEdit(tab.Key, tab.Site, Now());
                    Suspend("Editing · timer paused");
                    return;
                }
                activeFeed = true;
                var step = clocks.Tick(tab.Key, tab.Site, tab.Button, tab.Usable, settings,
                    Now(), DateTime.UtcNow.Ticks / (double)TimeSpan.TicksPerSecond, tab.Count, tab.X, tab.Y, tab.Scale, tab.Peer);
                if (step == null) { Suspend("Waiting for a stable tab"); return; }
                secondsLeft = step.Seconds;
                Label(Settings.Sites[tab.Site] + " · " + step.Seconds + "s · " + step.Detail);
                if (!step.Walk) {
                    if (!walker.ComingBack) walker.Stop();
                    return;
                }
                if (!walker.Update(tab, step)) {
                    if (epoch == version) {
                        activeFeed = false;
                        Suspend("Paused · move the tab fully on screen");
                    }
                    return;
                }
                if (epoch != version || !step.Done) return;
                bool pressed = false;
                if (step.Close) {
                    // A tab that has just closed can still be counted by the
                    // browser during its exit animation. Keep the warning visible
                    // and cancellable, then re-read the selected tab and a peer.
                    double start = Now();
                    DateTime wall = DateTime.UtcNow;
                    await Task.Delay(Sampling.SettleMs);
                    if (epoch != version || !running) return;
                    if (!walker.VisibleForClose() || !Sampling.OnTime(Now()-start,(DateTime.UtcNow-wall).TotalSeconds,0.70)) {
                        Suspend("Paused · waiting for a visible warning");
                        return;
                    }
                    clocks.FinishCycle(tab.Key,true);
                    pressed = await Task.Run(() => Browser.PressIfSame(tab, scope,
                        () => epoch == version && Sampling.OnTime(Now()-start,(DateTime.UtcNow-wall).TotalSeconds,1.10)));
                } else clocks.FinishCycle(tab.Key,false);
                if (epoch != version) return;
                walker.Return();
                Label(pressed ? "Back to it" : (step.Close ? "Close skipped · tab not verified" : "Take a break"));
            } catch (Exception) {
                if (epoch == version) Suspend("Waiting for a compatible tab");
            } finally {
                checking = false;
                // A late response must not wake a paused or snoozed session.
                if (version == epoch) Schedule(activeFeed, secondsLeft);
            }
        }
        [STAThread]
        public static int Main() {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch (EntryPointNotFoundException) { }
            bool single;
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PipDesktop.Standalone.040", out single)) {
                if (!single) { wake.Set(); return 0; }
                // A tiny transparent sprite does not need a full GPU rendering
                // context. Keep resource use small, including on mixed-DPI PCs.
                System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
                var application = new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                var client = new App(application);
                var listener = ThreadPool.RegisterWaitForSingleObject(wake,
                    delegate {
                        // Reopening an existing instance must also work with all timers off.
                        if (!application.Dispatcher.HasShutdownStarted) {
                            application.Dispatcher.BeginInvoke(new Action(client.Show));
                        }
                    }, null, Timeout.Infinite, false);
                client.panel.Window.Show();
                application.Run();
                listener.Unregister(null);
                return 0;
            }
        }
    }
}
