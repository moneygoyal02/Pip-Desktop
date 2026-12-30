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
        internal Button Start, Quit;
        internal Image Bird;
        internal CheckBox Consent;
        internal Action<Settings> Apply;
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
            Consent = Get<CheckBox>("Consent");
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
            Consent.Checked += delegate { Refresh(); };
            Consent.Unchecked += delegate { Refresh(); };
            nudge.Click += delegate { Refresh(); };
            close.Click += delegate { Refresh(); };
            limit.SelectionChanged += delegate { Refresh(); };
            Start.Click += delegate {
                var settings = Current();
                if (Consent.IsChecked == true && settings.Feeds != 0 && Apply != null) Apply(settings);
            };
            Populate(first, false);
        }
        internal void Populate(Settings settings, bool paused) {
            for (int i = 0; i < 5; i++) boxes[i].IsChecked = settings.Enabled(i);
            if (settings.Close) close.IsChecked = true;
            else nudge.IsChecked = true;
            limit.SelectedIndex = Array.IndexOf(Settings.Limits, settings.Seconds);
            state.Text = paused ? "Desktop  ·  Paused" : "Desktop  ·  Ready";
            Start.Content = paused ? "Resume Pip" : "Start Pip";
            Refresh();
        }
        Settings Current() {
            var value = new Settings { Seconds = Settings.Limits[Math.Max(0,limit.SelectedIndex)], Feeds = 0, Close = close.IsChecked == true };
            for (int i = 0; i < boxes.Length; i++) if (boxes[i].IsChecked == true) value.Feeds |= 1 << i;
            return value;
        }
        void Refresh() {
            int count = boxes.Count(box => box.IsChecked == true);
            total.Text = count + " of 5";
            Start.IsEnabled = count != 0 && Consent.IsChecked == true;
            var config = Current();
            message.Text = config.Close ? "Walks at " + (config.Seconds - 8) + "s  ·  Closes at " + config.Seconds + "s if safe"
                                        : "Pip takes a walk. Your tab stays open.";
            info.Text = count == 0 ? "Choose at least one feed to start." : config.Close ?
                "Closing is for this session only. Save drafts first." :
                "Addresses stay on this device. No history is saved.";
        }
    }
}
