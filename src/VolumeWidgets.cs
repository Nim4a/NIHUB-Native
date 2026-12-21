using System;
using System.Collections.Generic;
using System.Globalization;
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
            uint raw;
            if (waveOutGetVolume(IntPtr.Zero, out raw) != 0) return 0;
            uint left = raw & 0xFFFF;
            return (int)Math.Round(left / 65535.0 * 100.0);
        }

        public static void SetPercent(int percent)
        {
            int clamped = Math.Max(0, Math.Min(100, percent));
            uint channel = (uint)Math.Round(clamped / 100.0 * 65535.0);
            waveOutSetVolume(IntPtr.Zero, channel | (channel << 16));
        }
    }

    public sealed class VolumeWidget : UtilityWidget
    {
        readonly bool detailed;
        Slider slider;
        TextBlock label;
        bool updating;

        public override string Id { get { return detailed ? "sounddeck" : "audiooutput"; } }
        public override string Title { get { return detailed ? "SoundDeck" : "AudioOutput"; } }
        protected override Size BaseSize { get { return detailed ? new Size(250, 132) : new Size(214, 104); } }
        protected override int DefaultRow { get { return detailed ? 15 : 14; } }

        public VolumeWidget(NativeStore store, bool detailed) : base(store) { this.detailed = detailed; }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel();
            var head = new DockPanel();
            var title = L(detailed ? "SoundDeck" : "AudioOutput", 12, Theme.Muted, true);
            DockPanel.SetDock(title, Dock.Right);
            head.Children.Add(title);
            label = L("", 13, Theme.Text, true);
            head.Children.Add(label);
            stack.Children.Add(head);
            slider = new Slider { Minimum = 0, Maximum = 100, TickFrequency = 1, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 6, 0, 4), Value = Audio.GetPercent() };
            slider.ValueChanged += delegate
            {
                if (updating) return;
                Audio.SetPercent((int)slider.Value);
                label.Text = Persian.Digits((int)slider.Value) + "٪";
                ScheduleSave();
            };
            stack.Children.Add(slider);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var mute = Flat("۰", delegate { Audio.SetPercent(0); Refresh(); });
            mute.ToolTip = "بی‌صدا";
            mute.Margin = new Thickness(0, 0, 6, 0);
            row.Children.Add(mute);
            if (detailed)
            {
                var half = Flat("۵۰", delegate { Audio.SetPercent(50); Refresh(); });
                half.ToolTip = "صدای ۵۰ درصد";
                half.Margin = new Thickness(0, 0, 6, 0);
                row.Children.Add(half);
            }
            var full = Flat("۱۰۰", delegate { Audio.SetPercent(100); Refresh(); });
            full.ToolTip = "حداکثر صدا";
            row.Children.Add(full);
            stack.Children.Add(row);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(4), Refresh);
            return stack;
        }

        void Refresh()
        {
            int value = Audio.GetPercent();
            updating = true;
            slider.Value = value;
            updating = false;
            label.Text = Persian.Digits(value) + "٪";
        }
    }

    public sealed class WaveWidget : UtilityWidget
    {
        public override string Id { get { return "wavevolume"; } }
        public override string Title { get { return "موج صدا"; } }
        protected override Size BaseSize { get { return new Size(268, 104); } }
        protected override int DefaultRow { get { return 16; } }
        readonly List<Rectangle> bars = new List<Rectangle>();
        TextBlock label;
        double phase;

        public WaveWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var canvas = new Canvas { Height = 56, ClipToBounds = true };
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
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            timer.Tick += delegate { if (IsVisible) Animate(); };
            IsVisibleChanged += delegate { if (IsVisible) timer.Start(); else timer.Stop(); };
            Closed += delegate { timer.Stop(); };
            timer.Start();
            return external;
        }

        void Refresh()
        {
            label.Text = "صدای سیستم: " + Persian.Digits(Audio.GetPercent()) + "٪";
        }

        void Animate()
        {
            phase += 0.28;
            for (int i = 0; i < bars.Count; i++)
            {
                double wave = (Math.Sin(phase + i * 0.55) + 1) / 2 * (Math.Sin(phase * 0.4 + i * 0.2) + 1) / 2;
                bars[i].Height = 4 + wave * 44;
            }
            Refresh();
        }
    }

    public sealed class ClipWidget : UtilityWidget
    {
        public override string Id { get { return "niclip"; } }
        public override string Title { get { return "کلیپ‌بورد"; } }
        protected override Size BaseSize { get { return new Size(280, 210); } }
        protected override int DefaultRow { get { return 17; } }
        readonly StackPanel list = new StackPanel();
        readonly List<string> items = new List<string>();
        string lastSeen = "";

        public ClipWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel();
            stack.Children.Add(L("کلیپ‌بورد", 12, Theme.Muted, true));
            var hint = L("آخرین متن‌های کپی‌شده را نگه می‌دارد؛ برای کپی دوباره، روی هر کدام بزن.", 10.5, Theme.Muted, false);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(0, 4, 0, 7);
            stack.Children.Add(hint);
            var clear = Flat("پاک کردن", delegate { items.Clear(); lastSeen = ""; Render(); });
            clear.HorizontalAlignment = HorizontalAlignment.Right;
            clear.Margin = new Thickness(0, 0, 0, 6);
            clear.ToolTip = "پاک کردن تاریخچه";
            stack.Children.Add(clear);
            stack.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 120 });
            Poll();
            Render();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            timer.Tick += delegate { if (IsVisible) Poll(); };
            IsVisibleChanged += delegate { if (IsVisible) timer.Start(); else timer.Stop(); };
            Closed += delegate { timer.Stop(); };
            timer.Start();
            return stack;
        }

        void Poll()
        {
            string text = "";
            try { if (Clipboard.ContainsText()) text = Clipboard.GetText().Trim(); }
            catch (Exception) { return; }
            if (text.Length == 0 || text == lastSeen) return;
            lastSeen = text;
            items.Remove(text);
            items.Insert(0, text.Length > 400 ? text.Substring(0, 400) + "…" : text);
            while (items.Count > 12) items.RemoveAt(items.Count - 1);
            Render();
        }

        void Render()
        {
            list.Children.Clear();
            if (items.Count == 0)
            {
                list.Children.Add(L("هنوز چیزی کپی نشده", 11, Theme.Muted, false));
                return;
            }
            foreach (string entry in items)
            {
                string value = entry;
                var button = new Button { Content = value.Replace("\r", " ").Replace("\n", " "), FontFamily = Theme.Font, FontSize = 11.5, Foreground = Theme.Text, Background = Theme.CardAlt, BorderThickness = new Thickness(0), Padding = new Thickness(9, 6, 9, 6), Margin = new Thickness(0, 0, 0, 4), Cursor = Cursors.Hand, HorizontalContentAlignment = HorizontalAlignment.Right, ToolTip = "کپی دوباره" };
                button.Click += delegate { try { Clipboard.SetText(value); } catch (Exception) { } };
                list.Children.Add(button);
            }
        }
    }
}
