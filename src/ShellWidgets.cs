using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace NiHubNative
{
    public sealed class MonitorOffWidget : UtilityWidget
    {
        public override string Id { get { return "1480-monitoroff-gadgetsrevived-com"; } }
        public override string Title { get { return "Monitor Off"; } }
        protected override Size BaseSize { get { return new Size(158, 112); } }
        protected override int DefaultRow { get { return 22; } }

        public MonitorOffWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var button = Theme.IconButton("⏻", "خاموش کردن نمایشگر", 62, delegate { DisplayOffWidget.TurnOff(); });
            button.Background = Theme.Accent;
            button.Foreground = Brushes.White;
            button.Content = "⏻";
            button.FontSize = 30;
            button.ToolTip = "خاموش کردن نمایشگر";
            button.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(button);
            var caption = L("Monitor Off", 12, Theme.Text, true);
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            caption.Margin = new Thickness(0, 8, 0, 0);
            stack.Children.Add(caption);
            var hint = L("برای بیدار شدن موس را تکان بده", 10, Theme.Muted, false);
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            hint.Margin = new Thickness(0, 3, 0, 0);
            stack.Children.Add(hint);
            return stack;
        }
    }

    public abstract class ClipVariantWidget : UtilityWidget
    {
        readonly StackPanel list = new StackPanel();
        readonly List<string> items = new List<string>();
        readonly List<string> previous = new List<string>();
        TextBlock counter;
        string lastSeen = "";
        protected abstract Color AccentColor { get; }
        protected abstract Color PanelColor { get; }
        protected abstract double PanelRadius { get; }

        protected ClipVariantWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var panel = new Border { Background = new SolidColorBrush(PanelColor), CornerRadius = new CornerRadius(PanelRadius), Padding = new Thickness(11, 9, 11, 9), BorderBrush = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)), BorderThickness = new Thickness(1) };
            var stack = new StackPanel();
            var head = new DockPanel();
            counter = L("۰", 11.5, Theme.Muted, true);
            DockPanel.SetDock(counter, Dock.Left);
            head.Children.Add(counter);
            head.Children.Add(L("کلیپ‌بورد", 12, new SolidColorBrush(AccentColor), true));
            stack.Children.Add(head);
            var clear = Theme.IconButton("⌫", "پاک کردن تاریخچه", 24, delegate
            {
                if (items.Count > 0) { previous.InsertRange(0, items); while (previous.Count > 40) previous.RemoveAt(previous.Count - 1); }
                items.Clear(); lastSeen = ""; Render();
            });
            clear.HorizontalAlignment = HorizontalAlignment.Left;
            clear.Margin = new Thickness(0, 4, 0, 4);
            stack.Children.Add(clear);
            stack.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 118 });
            panel.Child = stack;
            Poll();
            Render();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            timer.Tick += delegate { if (IsVisible) Poll(); };
            IsVisibleChanged += delegate { if (IsVisible) timer.Start(); else timer.Stop(); };
            Closed += delegate { timer.Stop(); };
            timer.Start();
            return panel;
        }

        void Poll()
        {
            string text;
            try
            {
                if (!Clipboard.ContainsText()) return;
                text = Clipboard.GetText().Trim();
            }
            catch (Exception) { return; }
            if (text.Length == 0 || text == lastSeen) return;
            lastSeen = text;
            items.Remove(text);
            items.Insert(0, text.Length > 300 ? text.Substring(0, 300) + "…" : text);
            while (items.Count > 8) items.RemoveAt(items.Count - 1);
            Render();
        }

        void Render()
        {
            list.Children.Clear();
            counter.Text = Persian.Digits(items.Count);
            if (items.Count == 0)
            {
                var empty = L("ورقی نیست", 12, Theme.Text, true);
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                empty.Margin = new Thickness(0, 18, 0, 4);
                list.Children.Add(empty);
                var sub = L("هر متنی را کپی کن تا بیفتد", 10.5, Theme.Muted, false);
                sub.HorizontalAlignment = HorizontalAlignment.Center;
                list.Children.Add(sub);
                return;
            }
            foreach (string entry in items)
            {
                string value = entry;
                var card = new Border { Background = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)), CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 4), Cursor = Cursors.Hand, ToolTip = "کپی دوباره" };
                var line = L(value.Replace("\r", " ").Replace("\n", " "), 11.5, Theme.Text, false);
                line.TextTrimming = TextTrimming.CharacterEllipsis;
                line.TextWrapping = TextWrapping.NoWrap;
                card.Child = line;
                card.MouseLeftButtonUp += delegate { try { Clipboard.SetText(value); } catch (Exception) { } };
                list.Children.Add(card);
            }
        }
    }

    public sealed class FlipClipWidget : ClipVariantWidget
    {
        public override string Id { get { return "flipclip"; } }
        public override string Title { get { return "کلیپ‌بورد ورقی"; } }
        protected override Size BaseSize { get { return new Size(266, 232); } }
        protected override int DefaultRow { get { return 23; } }
        protected override Color AccentColor { get { return Color.FromRgb(96, 84, 60); } }
        protected override Color PanelColor { get { return Color.FromRgb(246, 240, 221); } }
        protected override double PanelRadius { get { return 8; } }
        public FlipClipWidget(NativeStore store) : base(store) { }
    }

    public sealed class RetroClipWidget : ClipVariantWidget
    {
        public override string Id { get { return "retroclip"; } }
        public override string Title { get { return "کلیپ‌بورد رترو"; } }
        protected override Size BaseSize { get { return new Size(266, 232); } }
        protected override int DefaultRow { get { return 24; } }
        protected override Color AccentColor { get { return Color.FromRgb(34, 225, 255); } }
        protected override Color PanelColor { get { return Color.FromRgb(12, 16, 26); } }
        protected override double PanelRadius { get { return 12; } }
        public RetroClipWidget(NativeStore store) : base(store) { }
    }

    public sealed class DockWidget : UtilityWidget
    {
        public override string Id { get { return "dock"; } }
        public override string Title { get { return "داک آیکون‌ها"; } }
        protected override Size BaseSize { get { return new Size(396, 76); } }
        protected override int DefaultRow { get { return 25; } }

        public DockWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var items = new[]
            {
                new DockItem("مدیریت", "⚙", delegate { NativeApp.ShowManager(); }),
                new DockItem("فایل‌ها", "▤", delegate { Process.Start("explorer.exe"); }),
                new DockItem("مرورگر", "◐", delegate { OpenDefaultBrowser(); }),
                new DockItem("یادداشت", "✎", delegate { Launch("notepad.exe"); }),
                new DockItem("ماشین‌حساب", "▣", delegate { Launch("calc.exe"); }),
                new DockItem("کارها", "▦", delegate { Launch("taskmgr.exe"); })
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            foreach (DockItem item in items)
            {
                var glyph = L(item.Glyph, 18, Theme.Text, false);
                glyph.HorizontalAlignment = HorizontalAlignment.Center;
                glyph.VerticalAlignment = VerticalAlignment.Center;
                var tile = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(14), Background = Theme.CardAlt, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Child = glyph, ToolTip = item.Name, Cursor = Cursors.Hand, Margin = new Thickness(4, 0, 4, 0) };
                var action = item.Action;
                tile.MouseLeftButtonUp += delegate { action(); };
                row.Children.Add(tile);
            }
            return row;
        }

        static void Launch(string program)
        {
            try { Process.Start(new ProcessStartInfo(program) { UseShellExecute = true }); }
            catch (Exception) { }
        }

        static void OpenDefaultBrowser()
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", "https://") { UseShellExecute = true }); }
            catch (Exception) { }
        }

        sealed class DockItem
        {
            public readonly string Name;
            public readonly string Glyph;
            public readonly Action Action;
            public DockItem(string name, string glyph, Action action) { Name = name; Glyph = glyph; Action = action; }
        }
    }
}
