// Copyright (C) 2026 Pip Desktop contributors
// SPDX-License-Identifier: GPL-3.0-only
// This program comes without warranty. See LICENSE for the full terms.

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PipDesktop {
    internal static class Art {
        internal static readonly BitmapSource[] Frames = ReadArt();
        static BitmapSource[] ReadArt() {
            var sheet = new BitmapImage();
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Pip.sheet")) {
                sheet.BeginInit();
                sheet.CacheOption = BitmapCacheOption.OnLoad;
                sheet.StreamSource = stream;
                sheet.EndInit();
            }
            sheet.Freeze();
            int side = sheet.PixelHeight;
            if (side == 0 || sheet.PixelWidth != side * 12) throw new InvalidDataException();
            var list = new BitmapSource[12];
            for (int i = 0; i < 12; i++) {
                list[i] = new CroppedBitmap(sheet, new Int32Rect(side * i, 0, side, side));
                list[i].Freeze();
            }
            return list;
        }
        internal static SolidColorBrush Paint(string value) {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(value);
            brush.Freeze();
            return brush;
        }
    }

    internal sealed class Panel {
        internal Window Window;
        internal Button Start, Quit, PrivacyLink, Accept, Decline;
        internal Image Bird;
        internal CheckBox IncludePrivate;
        internal Action<Settings> Apply;
        internal Func<Access,bool> StoreAccess;
        StackPanel timerPage, privacyPage;
        Access scope;
        bool paused;
        internal bool InPrivacy { get { return privacyPage.Visibility == Visibility.Visible; } }
        ComboBox limit;
        RadioButton nudge, close;
        TextBlock message, info, total, state;
        CheckBox[] boxes = new CheckBox[5];
        T Get<T>(string name) where T : class { return Window.FindName(name) as T; }
        internal Panel(Settings first) {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Pip.view")) {
                Window = (Window)XamlReader.Load(stream);
            }
            Window.MaxHeight = SystemParameters.WorkArea.Height;
            Start = Get<Button>("Start");
            timerPage = Get<StackPanel>("TimerPage");
            privacyPage = Get<StackPanel>("PrivacyPage");
            PrivacyLink = Get<Button>("PrivacyLink");
            Accept = Get<Button>("Accept");
            Decline = Get<Button>("Decline");
            IncludePrivate = Get<CheckBox>("IncludePrivate");
            Quit = Get<Button>("Quit");
            Bird = Get<Image>("Bird");
            Bird.Source = Art.Frames[8];
            RenderOptions.SetBitmapScalingMode(Bird, BitmapScalingMode.HighQuality);
            limit = Get<ComboBox>("Limit");
            limit.ItemsSource = Settings.Labels;
            nudge = Get<RadioButton>("Nudge");
            close = Get<RadioButton>("CloseTab");
            message = Get<TextBlock>("ModeText");
            total = Get<TextBlock>("Total");
            info = Get<TextBlock>("Info");
            state = Get<TextBlock>("State");
            var rows = Get<StackPanel>("Switches");
            string[] marks = { "\u25ce", "\u266a", "\u25b6", "r/", "X" };
            string[] colors = { "#FFDCD3", "#BEEDEA", "#FFDDD0", "#FFE8B3", "#DFE3DD" };
            string[] inks = { "#B51455", "#00626A", "#AD3B21", "#A84419", "#1E3934" };
            for (int i = 0; i < 5; i++) {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new Border { Width = 27, Height = 27, Background = Art.Paint(colors[i]), CornerRadius = new CornerRadius(9),
                    Child = new TextBlock { Text = marks[i], Foreground = Art.Paint(inks[i]), FontSize = 14,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Bold } });
                row.Children.Add(new TextBlock { Text = Settings.Sites[i], Margin = new Thickness(12,0,0,0),
                    VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold });
                var item = new CheckBox { Style = (Style)Window.FindResource("Toggle"), Content = row };
                System.Windows.Automation.AutomationProperties.SetName(item, Settings.Sites[i]);
                boxes[i] = item;
                rows.Children.Add(item);
                item.Click += delegate { Refresh(); };
            }
            PrivacyLink.Click += delegate {
                if (!InPrivacy) ShowPrivacy();
                else if (scope != Access.Unset) ShowTimer();
            };
            Accept.Click += delegate {
                var both = scope != Access.Unset && IncludePrivate.IsChecked == true;
                Decide(both ? Access.All : Access.Regular);
            };
            Decline.Click += delegate { Decide(Access.Off); };
            nudge.Click += delegate { Refresh(); };
            close.Click += delegate { Refresh(); };
            limit.SelectionChanged += delegate { Refresh(); };
            Start.Click += delegate {
                if (InPrivacy) return;
                var settings = Current();
                if (!settings.Allowed) { ShowPrivacy(); return; }
                if (settings.Feeds != 0 && Apply != null) Apply(settings);
            };
            Populate(first, false);
        }
        internal void Populate(Settings settings, bool wasStarted) {
            scope = settings.Scope;
            paused = wasStarted;
            for (int i = 0; i < 5; i++) boxes[i].IsChecked = settings.Enabled(i);
            if (settings.Allowed && settings.Close) close.IsChecked = true;
            else nudge.IsChecked = true;
            limit.SelectedIndex = Array.IndexOf(Settings.Limits, settings.Seconds);
            if (scope == Access.Unset) ShowPrivacy();
            else ShowTimer();
        }
        // The legal notice is embedded: no network, external program or
        // permission prompt is needed, including when address checks are off.
        internal static Window LicenseWindow() {
            string terms;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Pip.license"))
            using (var reader = new StreamReader(stream)) terms = reader.ReadToEnd();
            var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            var ink = Art.Paint("#103B39");
            var frame = new DockPanel { Margin = new Thickness(22) };
            var title = new TextBlock {
                Text = "Pip Desktop  ·  " + version.InformationalVersion, FontSize = 22,
                FontWeight = FontWeights.Bold, Foreground = ink, TextWrapping = TextWrapping.Wrap
            };
            DockPanel.SetDock(title, Dock.Top);
            frame.Children.Add(title);
            var notice = new TextBlock {
                Text = "Copyright © 2026 Pip Desktop contributors.\n" +
                    "You may redistribute and modify Pip under version 3 only of the GNU General Public License. " +
                    "Pip comes with no warranty. The full terms follow.",
                Foreground = ink, FontSize = 14, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0,8,0,14)
            };
            DockPanel.SetDock(notice,Dock.Top);
            frame.Children.Add(notice);
            var close = new Button {
                Content = "Close", IsCancel = true, MinWidth = 104,
                Height = 34, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,14,0,0)
            };
            DockPanel.SetDock(close,Dock.Bottom);
            frame.Children.Add(close);
            var body = new TextBox {
                Text = terms, IsReadOnly = true, IsUndoEnabled = false, TextWrapping = TextWrapping.Wrap,
                FontFamily = new FontFamily("Consolas"), FontSize = 13, Padding = new Thickness(10),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            System.Windows.Automation.AutomationProperties.SetName(body,"GNU General Public License, version 3");
            frame.Children.Add(body);
            return new Window {
                Title = "About Pip · GPLv3", Content = frame, Width = 706, Height = 600,
                MaxWidth = SystemParameters.WorkArea.Width, MaxHeight = SystemParameters.WorkArea.Height,
                Background = Art.Paint("#FFFCF4"), ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
        }
        internal void ShowPrivacy() {
            bool first = scope == Access.Unset;
            timerPage.Visibility = Visibility.Collapsed;
            privacyPage.Visibility = Visibility.Visible;
            Start.IsEnabled = false;
            state.Text = first ? "Setup" : "Privacy";
            PrivacyLink.Visibility = first ? Visibility.Collapsed : Visibility.Visible;
            PrivacyLink.Content = "Back";
            Get<TextBlock>("PrivacyTitle").Text = first ? "Allow local address checks?" : "Browser access";
            Get<StackPanel>("Intro").Visibility = first ? Visibility.Visible : Visibility.Collapsed;
            Get<StackPanel>("Options").Visibility = first ? Visibility.Collapsed : Visibility.Visible;
            Get<TextBlock>("SaveError").Visibility = Visibility.Collapsed;
            IncludePrivate.IsChecked = scope == Access.All;
            Accept.Content = Privacy.Enabled(scope) ? "Save choices" : "Allow checks";
            Decline.Content = Privacy.Enabled(scope) ? "Turn off checks" : "Not now";
            Get<ScrollViewer>("Scroll").ScrollToTop();
        }
        void Decide(Access choice) {
            if (!InPrivacy || StoreAccess == null) return;
            if (choice != scope) {
                nudge.IsChecked = true;
                if (!StoreAccess(choice)) {
                    scope = Access.Unset;
                    ShowPrivacy();
                    Get<TextBlock>("SaveError").Visibility = Visibility.Visible;
                    return;
                }
                scope = choice;
            }
            ShowTimer();
        }
        void ShowTimer() {
            privacyPage.Visibility = Visibility.Collapsed;
            timerPage.Visibility = Visibility.Visible;
            PrivacyLink.Visibility = Visibility.Visible;
            PrivacyLink.Content = "Privacy";
            state.Text = !Privacy.Enabled(scope) ? "Off" : paused ? "Paused" : "Ready";
            Start.Content = !Privacy.Enabled(scope) ? "Review privacy" : paused ? "Resume Pip" : "Start Pip";
            Refresh();
            Get<ScrollViewer>("Scroll").ScrollToTop();
        }
        Settings Current() {
            var value = new Settings { Seconds = Settings.Limits[Math.Max(0,limit.SelectedIndex)],
                Feeds = 0, Close = close.IsChecked == true, Scope = scope };
            for (int i = 0; i < boxes.Length; i++) if (boxes[i].IsChecked == true) value.Feeds |= 1 << i;
            return value;
        }
        void Refresh() {
            int count = boxes.Count(box => box.IsChecked == true);
            total.Text = count + " of 5";
            var config = Current();
            Start.IsEnabled = !InPrivacy && (!config.Allowed || count != 0);
            message.Text = config.Close ? "Walks at " + (config.Seconds - 8) + "s  ·  Closes at " + config.Seconds + "s if safe"
                                        : "Pip takes a walk. Your tab stays open.";
            info.Text = !config.Allowed ? "Address checks are off. Nothing is being monitored." :
                count == 0 ? "Choose at least one feed to start." : config.Close ?
                "Closing is for this session only. Save drafts first." : scope == Access.All ?
                "Brave and Chrome  ·  Private windows included" : "Brave and Chrome  ·  No extension needed";
        }
    }
}
