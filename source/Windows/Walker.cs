// Copyright (C) 2026 Pip Desktop contributors
// SPDX-License-Identifier: GPL-3.0-only
// This program comes without warranty. See LICENSE for the full terms.

using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace PipDesktop {
    // Physical coordinates from UIA drive only Pip's own transparent, click-through
    // window. They are never used as an input target.
    internal sealed class Walker {
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr w, int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr w, int index, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr order, int x, int y, int width, int h, uint flags);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        readonly Window window;
        readonly Image bird;
        readonly TextBlock digit;
        readonly Border pill;
        readonly ScaleTransform face = new ScaleTransform(-1,1);
        readonly Brush coral = Art.Paint("#C6442B"), green = Art.Paint("#147C62");
        readonly DispatcherTimer frames = new DispatcherTimer();
        readonly Func<double> now;
        IntPtr h, owner;
        double x, y, first, goal, size, last, phase, speed, shownAt, backAt;
        bool closing, returning;
        internal event Action Interrupted;
        internal Walker(Func<double> seconds) {
            now = seconds;
            var canvas = new Canvas { Width=66, Height=42, Background=Brushes.Transparent };
            bird = new Image { Width=42, Height=42, Source=Art.Frames[0], IsHitTestVisible=false,
                RenderTransform=face, RenderTransformOrigin=new Point(0.5,0.5) };
            RenderOptions.SetBitmapScalingMode(bird, BitmapScalingMode.HighQuality);
            digit = new TextBlock { FontWeight=FontWeights.Bold, FontSize=12, Foreground=Brushes.White,
                HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center };
            pill = new Border { Child=digit, CornerRadius=new CornerRadius(10), Background=coral,
                Width=21, Height=21, BorderBrush=Brushes.White, BorderThickness=new Thickness(1) };
            Canvas.SetLeft(pill,42);
            Canvas.SetTop(pill,10);
            canvas.Children.Add(bird);
            canvas.Children.Add(pill);
            window = new Window { Width=66, Height=42, Content=new Viewbox { Child=canvas },
                WindowStyle=WindowStyle.None, AllowsTransparency=true, Background=Brushes.Transparent,
                ResizeMode=ResizeMode.NoResize, Topmost=true, ShowActivated=false, ShowInTaskbar=false,
                Focusable=false, IsHitTestVisible=false, Opacity=0, WindowStartupLocation=WindowStartupLocation.Manual };
            window.SourceInitialized += delegate {
                h = new WindowInteropHelper(window).Handle;
                SetStyle(h, -20, GetStyle(h,-20) | 0x20 | 0x80 | 0x08000000);
            };
            frames.Interval = TimeSpan.FromMilliseconds(33);
            frames.Tick += delegate { Draw(); };
        }
        // IsWindowVisible is also true for a window outside the desktop. Keep
        // the walk on the target monitor and require its countdown band to fit.
        internal static bool FitsWarning(Snapshot tab, int left, int top, int right, int bottom) {
            double s = tab.Scale;
            return s >= 1 && s <= 10 && tab.X >= left + 2*s && tab.X + 65*s <= right &&
                tab.Y >= top + 11*s && tab.Y + 11*s <= bottom && Math.Min(tab.Right,right) >= left + 90*s;
        }
        internal bool Update(Snapshot tab, Indication step) {
            var point = new System.Drawing.Point((int)Math.Round(tab.X),(int)Math.Round(tab.Y));
            var area = System.Windows.Forms.Screen.FromPoint(point).WorkingArea;
            if (!FitsWarning(tab,area.Left,area.Top,area.Right,area.Bottom)) return false;
            double t = now();
            if (owner != tab.Window || !window.IsVisible || returning || step.Fraction < phase - 0.08) {
                shownAt = t;
                owner = tab.Window;
            }
            last = t;
            phase = step.Fraction;
            speed = Math.Max(0, 1 - phase) / Math.Max(0.4, step.Seconds - 0.5);
            size = tab.Scale;
            closing = step.Close;
            y = tab.Y - 42 * size * 0.535;
            first = Math.Min(tab.Right,area.Right) - 90 * size;
            goal = Math.Min(first, tab.X - 42 * size * 0.037 + (closing ? 0 : 11 * size));
            digit.Text = step.Close ? step.Seconds.ToString() : "\u2713";
            pill.Background = step.Close ? coral : green;
            pill.Visibility = Visibility.Visible;
            returning = false;
            if (!window.IsVisible) { window.Opacity=0; window.Show(); }
            frames.Start();
            Draw();
            return window.IsVisible;
        }
        internal bool VisibleForClose() {
            return h != IntPtr.Zero && !returning && closing && window.IsVisible && window.Opacity > 0.95 &&
                IsWindowVisible(h) && now()-shownAt >= 3.70 && Browser.Active(owner);
        }
        internal bool ComingBack { get { return returning; } }
        internal void Return() {
            if (!window.IsVisible) return;
            returning = true;
            backAt = now();
            pill.Visibility = Visibility.Hidden;
        }
        internal void Stop() {
            frames.Stop();
            if (window.IsVisible) window.Hide();
            returning = false;
            owner = IntPtr.Zero;
        }
        void LostWalk() {
            bool notify = !returning && owner != IntPtr.Zero;
            Stop();
            if (notify && Interrupted != null) Interrupted();
        }
        void Draw() {
            double t = now();
            if (!Browser.Active(owner) || (!returning && t - last > 1.15) || (returning && t - backAt > 1.65)) {
                LostWalk();
                return;
            }
            double f = returning ? 1 - Math.Max(0,t-backAt-0.12)/1.55 : Math.Min(1,phase + Math.Min(0.24,t-last)*speed);
            x = first + (goal-first) * f;
            window.Opacity = Math.Min(1, Math.Max(0, returning ? f*5 : (t-shownAt)*7));
            int frame = (int)((t-shownAt)*12) % 8;
            if (!returning && f > 0.945) frame = !closing ? 9 : (f >= 1 ? 11 : 10);
            bird.RenderTransform = returning ? Transform.Identity : (Transform)face;
            bird.Source = Art.Frames[frame];
            if (!SetWindowPos(h, IntPtr.Zero, (int)Math.Round(x), (int)Math.Round(y),
                (int)Math.Round(66*size), (int)Math.Round(42*size), 0x0004 | 0x0010 | 0x0200)) LostWalk();
        }
    }
}
