using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NiHubNative
{
    public static class Audio
    {
        [DllImport("winmm.dll")]
        static extern int waveOutGetVolume(IntPtr device, out uint volume);
        [DllImport("winmm.dll")]
        static extern int waveOutSetVolume(IntPtr device, uint volume);

        public static int GetPercent()
        {
            if (CoreAudio.Available()) return CoreAudio.GetVolume();
            uint raw;
            if (waveOutGetVolume(IntPtr.Zero, out raw) != 0) return 0;
            uint left = raw & 0xFFFF;
            return (int)Math.Round(left / 65535.0 * 100.0);
        }

        public static void SetPercent(int percent)
        {
            int clamped = Math.Max(0, Math.Min(100, percent));
            if (CoreAudio.Available()) { CoreAudio.SetVolume(clamped); return; }
            uint channel = (uint)Math.Round(clamped / 100.0 * 65535.0);
            waveOutSetVolume(IntPtr.Zero, channel | (channel << 16));
        }

        public static bool Muted
        {
            get { return CoreAudio.Available() && CoreAudio.GetMute(); }
        }

        public static void ToggleMute()
        {
            if (CoreAudio.Available()) CoreAudio.SetMute(!CoreAudio.GetMute());
        }
    }

    public sealed class VolumeWidget : UtilityWidget
    {
        readonly bool detailed;
        Slider slider;
        TextBlock label;
        Button deviceBtn;
        Slider micSlider;
        TextBlock micLabel;
        Button micMuteBtn;
        bool updating;

        public override string Id { get { return detailed ? "sounddeck" : "audiooutput"; } }
        public override string Title { get { return detailed ? "SoundDeck" : "AudioOutput"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override Size BaseSize { get { return detailed ? new Size(276, 178) : new Size(238, 124); } }
        protected override int DefaultRow { get { return detailed ? 15 : 14; } }

        public VolumeWidget(NativeStore store, bool detailed) : base(store)
        {
            this.detailed = detailed;
            PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                int delta = e.Delta > 0 ? 5 : -5;
                Audio.SetPercent(Audio.GetPercent() + delta);
                Refresh();
                e.Handled = true;
            };
        }

        public override void OpenSettings()
        {
            OpenDeviceMenu();
        }

        protected override void PopulateContextMenu(ContextMenu menu)
        {
            menu.Items.Add(MenuOption("انتخاب دستگاه خروجی صدا…", OpenDeviceMenu));
            menu.Items.Add(MenuOption("بی‌صدا / وصل صدا", delegate { Audio.ToggleMute(); Refresh(); }));
        }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel();
            var head = new DockPanel();
            var title = L(detailed ? "SoundDeck" : "AudioOutput", 12, Theme.Muted, true);
            title.FlowDirection = FlowDirection.LeftToRight;
            DockPanel.SetDock(title, Dock.Left);
            head.Children.Add(title);
            label = L("", 13, Theme.Text, true);
            label.HorizontalAlignment = HorizontalAlignment.Right;
            head.Children.Add(label);
            stack.Children.Add(head);

            deviceBtn = Flat("خروجی پیش‌فرض ▾", OpenDeviceMenu);
            deviceBtn.Height = 26;
            deviceBtn.FontSize = 11;
            deviceBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            deviceBtn.HorizontalContentAlignment = HorizontalAlignment.Left;
            deviceBtn.Margin = new Thickness(0, 6, 0, 2);
            deviceBtn.ToolTip = "کلیک برای تغییر دستگاه خروجی صدا";
            stack.Children.Add(deviceBtn);

            slider = new Slider
            {
                Minimum = 0, Maximum = 100, TickFrequency = 1,
                IsSnapToTickEnabled = true, IsMoveToPointEnabled = true,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Thickness(0, 4, 0, 4),
                Value = Audio.GetPercent()
            };
            slider.ValueChanged += delegate
            {
                if (updating) return;
                Audio.SetPercent((int)slider.Value);
                label.Text = Persian.Digits((int)slider.Value) + "٪" + (Audio.Muted ? " · بی‌صدا" : "");
            };
            stack.Children.Add(slider);

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var mute = Flat("بی‌صدا", delegate { Audio.ToggleMute(); Refresh(); });
            mute.Height = 25;
            mute.FontSize = 11;
            mute.ToolTip = "بی‌صدا / فعال کردن صدا";
            mute.Margin = new Thickness(0, 0, 6, 0);
            row.Children.Add(mute);
            if (detailed)
            {
                var half = Flat("۵۰٪", delegate { Audio.SetPercent(50); Refresh(); });
                half.Height = 25;
                half.FontSize = 11;
                half.Margin = new Thickness(0, 0, 6, 0);
                row.Children.Add(half);
            }
            var full = Flat("۱۰۰٪", delegate { Audio.SetPercent(100); Refresh(); });
            full.Height = 25;
            full.FontSize = 11;
            row.Children.Add(full);
            stack.Children.Add(row);

            if (detailed)
            {
                stack.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(0, 7, 0, 6) });
                var micRow = new DockPanel();
                micMuteBtn = Flat("میکروفون", delegate
                {
                    if (!CoreAudio.HasMic()) return;
                    CoreAudio.SetMicMute(!CoreAudio.GetMicMute());
                    Refresh();
                });
                micMuteBtn.Height = 24;
                micMuteBtn.FontSize = 10.5;
                micMuteBtn.Margin = new Thickness(0, 0, 6, 0);
                DockPanel.SetDock(micMuteBtn, Dock.Left);
                micRow.Children.Add(micMuteBtn);

                micLabel = L("—", 11, Theme.Muted, true);
                micLabel.VerticalAlignment = VerticalAlignment.Center;
                micLabel.MinWidth = 34;
                micLabel.TextAlignment = TextAlignment.Right;
                DockPanel.SetDock(micLabel, Dock.Right);
                micRow.Children.Add(micLabel);

                micSlider = new Slider
                {
                    Minimum = 0, Maximum = 100, TickFrequency = 1,
                    IsSnapToTickEnabled = true, IsMoveToPointEnabled = true,
                    FlowDirection = FlowDirection.LeftToRight,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 4, 0)
                };
                micSlider.ValueChanged += delegate
                {
                    if (updating || !CoreAudio.HasMic()) return;
                    CoreAudio.SetMicVolume((int)micSlider.Value);
                    micLabel.Text = Persian.Digits((int)micSlider.Value) + "٪";
                };
                micRow.Children.Add(micSlider);
                stack.Children.Add(micRow);
            }

            Refresh();
            WhileVisible(TimeSpan.FromSeconds(3), Refresh);
            return stack;
        }

        void OpenDeviceMenu()
        {
            var devices = CoreAudio.ListOutputDevices();
            var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft, FontFamily = Theme.Font };
            if (devices.Count == 0)
            {
                menu.Items.Add(new MenuItem { Header = "دستگاه خروجی فعالی پیدا نشد", IsEnabled = false });
            }
            else
            {
                foreach (AudioDeviceInfo dev in devices)
                {
                    AudioDeviceInfo captured = dev;
                    var item = new MenuItem
                    {
                        Header = (captured.IsDefault ? "✓  " : "    ") + captured.Name,
                        FontWeight = captured.IsDefault ? FontWeights.Bold : FontWeights.Normal
                    };
                    item.Click += delegate
                    {
                        CoreAudio.SetDefaultOutputDevice(captured.Id);
                        Refresh();
                    };
                    menu.Items.Add(item);
                }
            }
            menu.PlacementTarget = deviceBtn;
            menu.IsOpen = true;
        }

        void Refresh()
        {
            int value = Audio.GetPercent();
            updating = true;
            slider.Value = value;
            if (micSlider != null)
            {
                bool hasMic = CoreAudio.HasMic();
                micSlider.IsEnabled = hasMic;
                micMuteBtn.IsEnabled = hasMic;
                if (hasMic)
                {
                    int mv = CoreAudio.GetMicVolume();
                    bool mm = CoreAudio.GetMicMute();
                    micSlider.Value = mv;
                    micLabel.Text = mm ? "قطع" : Persian.Digits(mv) + "٪";
                    micMuteBtn.Foreground = mm ? Theme.Bad : Theme.Text;
                }
                else
                {
                    micLabel.Text = "ندارد";
                }
            }
            updating = false;
            label.Text = Persian.Digits(value) + "٪" + (Audio.Muted ? " · بی‌صدا" : "");
            string devName = CoreAudio.GetDefaultOutputName();
            if (String.IsNullOrEmpty(devName)) devName = "خروجی سیستم";
            if (devName.Length > 26) devName = devName.Substring(0, 26) + "…";
            deviceBtn.Content = "🔊  " + devName + "  ▾";
        }
    }

    public sealed class WaveWidget : UtilityWidget
    {
        public override string Id { get { return "wavevolume"; } }
        public override string Title { get { return "موج صدا"; } }
        public override string Category { get { return "tools"; } }
        protected override Size BaseSize { get { return new Size(268, 108); } }
        protected override int DefaultRow { get { return 16; } }
        readonly List<Rectangle> bars = new List<Rectangle>();
        TextBlock label;
        double smoothed;
        double phase;

        public WaveWidget(NativeStore store) : base(store)
        {
            PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                Audio.SetPercent(Audio.GetPercent() + (e.Delta > 0 ? 5 : -5));
                Refresh();
                e.Handled = true;
            };
        }

        protected override UIElement BuildContent()
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var canvas = new Canvas { Height = 58, ClipToBounds = true, Cursor = Cursors.Hand, ToolTip = "اسکرول موس برای تغییر صدا · کلیک برای بی‌صدا" };
            canvas.MouseLeftButtonUp += delegate { Audio.ToggleMute(); Refresh(); };
            const int count = 26;
            for (int i = 0; i < count; i++)
            {
                var bar = new Rectangle { Width = 6, Height = 4, RadiusX = 3, RadiusY = 3, Fill = i % 3 == 0 ? Theme.Accent2 : Theme.Good };
                Canvas.SetLeft(bar, 4 + i * 10);
                Canvas.SetBottom(bar, 2);
                canvas.Children.Add(bar);
                bars.Add(bar);
            }
            grid.Children.Add(canvas);
            label = L("", 11.5, Theme.Muted, false);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetRow(label, 1);
            grid.Children.Add(label);
            var external = new StackPanel();
            external.Children.Add(grid);
            Refresh();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(75) };
            timer.Tick += delegate { if (IsVisible) Animate(); };
            IsVisibleChanged += delegate { if (IsVisible) timer.Start(); else timer.Stop(); };
            Closed += delegate { timer.Stop(); };
            timer.Start();
            return external;
        }

        void Refresh()
        {
            string state = Audio.Muted ? " · بی‌صدا" : "";
            label.Text = "صدای سیستم: " + Persian.Digits(Audio.GetPercent()) + "٪" + state;
        }

        void Animate()
        {
            phase += 0.22;
            bool muted = Audio.Muted;
            float peak = (!muted && CoreAudio.Available()) ? CoreAudio.GetPeak() : 0f;
            smoothed = Math.Max(peak, smoothed * 0.85);
            if (smoothed < 0.004) smoothed = 0;
            // Subtle idle breath scaled by volume when audio is silent, full live VU when playing.
            double vol = muted ? 0.0 : Audio.GetPercent() / 100.0;
            double idle = smoothed > 0.01 ? 0.0 : vol * 0.08;
            for (int i = 0; i < bars.Count; i++)
            {
                double center = 1.0 - Math.Abs(i - (bars.Count - 1) / 2.0) / ((bars.Count - 1) / 2.0);
                double flutter = 0.72 + 0.28 * Math.Sin(phase + i * 0.45);
                double wave = (smoothed + idle) * (0.35 + 0.65 * center) * flutter;
                bars[i].Height = 4 + wave * 48;
                bars[i].Opacity = muted ? 0.35 : 1.0;
            }
            Refresh();
        }
    }

    public sealed class ClipWidget : UtilityWidget
    {
        public override string Id { get { return "niclip"; } }
        public override string Title { get { return "کلیپ‌بورد"; } }
        public override string Category { get { return "tools"; } }
        protected override Size BaseSize { get { return new Size(286, 224); } }
        protected override int DefaultRow { get { return 17; } }
        readonly StackPanel list = new StackPanel();
        TextBlock countLabel;
        TextBlock statusLabel;
        Action handler;

        public ClipWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            ClipboardHub.Initialize(Store);
            var stack = new StackPanel();
            var head = new DockPanel();
            countLabel = L("۰ مورد", 10.5, Theme.Muted, false);
            countLabel.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(countLabel, Dock.Right);
            head.Children.Add(countLabel);
            head.Children.Add(L("کلیپ‌بورد", 12.5, Theme.Text, true));
            stack.Children.Add(head);

            var bar = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
            var clear = Flat("پاک کردن", delegate { ClipboardHub.Clear(); });
            clear.Height = 24;
            clear.FontSize = 10.5;
            clear.ToolTip = "پاک کردن موارد غیرسنجاق‌شده";
            DockPanel.SetDock(clear, Dock.Right);
            bar.Children.Add(clear);
            statusLabel = L("کلیک = کپی · ★ = سنجاق (ذخیره روی دیسک)", 10, Theme.Muted, false);
            statusLabel.VerticalAlignment = VerticalAlignment.Center;
            bar.Children.Add(statusLabel);
            stack.Children.Add(bar);

            stack.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 136 });
            handler = delegate { Dispatcher.BeginInvoke(new Action(Render)); };
            ClipboardHub.Changed += handler;
            Closed += delegate { ClipboardHub.Changed -= handler; };
            ClipboardHub.Poll();
            Render();
            WhileVisible(TimeSpan.FromMilliseconds(900), ClipboardHub.Poll);
            return stack;
        }

        void Render()
        {
            list.Children.Clear();
            ClipItem[] items = ClipboardHub.SnapshotItems();
            countLabel.Text = Persian.Digits(items.Length) + " مورد";
            if (items.Length == 0)
            {
                list.Children.Add(L("هنوز چیزی کپی نشده", 11, Theme.Muted, false));
                return;
            }
            foreach (ClipItem item in items)
            {
                string value = item.Text;
                bool isPinned = item.Pinned;
                var row = new DockPanel();

                var del = new Button
                {
                    Content = "×", Width = 20, Height = 20, FontSize = 11, FontFamily = Theme.Font,
                    Foreground = Theme.Muted, Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0), Cursor = Cursors.Hand, ToolTip = "حذف"
                };
                del.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; ClipboardHub.Remove(value); };
                DockPanel.SetDock(del, Dock.Right);
                row.Children.Add(del);

                var pin = new Button
                {
                    Content = isPinned ? "★" : "☆", Width = 22, Height = 20, FontSize = 12, FontFamily = Theme.Font,
                    Foreground = isPinned ? Theme.Accent2 : Theme.Muted, Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0), Cursor = Cursors.Hand, ToolTip = isPinned ? "برداشتن سنجاق" : "سنجاق کردن"
                };
                pin.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; ClipboardHub.TogglePin(value); };
                DockPanel.SetDock(pin, Dock.Right);
                row.Children.Add(pin);

                var text = L(value.Replace("\r", " ").Replace("\n", " "), 11.5, Theme.Text, isPinned);
                text.TextTrimming = TextTrimming.CharacterEllipsis;
                text.TextWrapping = TextWrapping.NoWrap;
                text.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(text);

                var card = new Border
                {
                    Background = Theme.CardAlt,
                    BorderBrush = isPinned ? Theme.Accent2 : Theme.Line,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 0, 0, 4),
                    Cursor = Cursors.Hand,
                    ToolTip = value,
                    Child = row
                };
                card.MouseLeftButtonUp += delegate
                {
                    ClipboardHub.Copy(value);
                    statusLabel.Text = "در کلیپ‌بورد کپی شد ✓";
                };
                list.Children.Add(card);
            }
        }
    }
}
