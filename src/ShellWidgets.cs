using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NiHubNative
{
    public sealed class MonitorOffWidget : UtilityWidget
    {
        public override string Id { get { return "1480-monitoroff-gadgetsrevived-com"; } }
        public override string Title { get { return "Monitor Off"; } }
        public override string Category { get { return "tools"; } }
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
        TextBlock counter;
        TextBlock feedback;
        Action handler;
        protected abstract Color AccentColor { get; }
        protected abstract Color PanelColor { get; }
        protected abstract double PanelRadius { get; }
        public override string Category { get { return "tools"; } }

        protected ClipVariantWidget(NativeStore store) : base(store) { }

        protected bool LightPanel
        {
            get
            {
                Color c = PanelColor;
                double luminance = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
                return luminance > 0.55;
            }
        }

        Color BodyColor { get { return LightPanel ? Color.FromRgb(27, 24, 18) : Color.FromRgb(248, 250, 252); } }
        Color SubtleColor { get { return LightPanel ? Color.FromRgb(92, 82, 62) : Color.FromRgb(148, 163, 184); } }
        Color CardFill { get { return LightPanel ? Color.FromRgb(235, 226, 202) : Color.FromArgb(26, 255, 255, 255); } }
        Color CardBorder { get { return LightPanel ? Color.FromRgb(203, 191, 162) : Color.FromArgb(34, 255, 255, 255); } }

        protected override UIElement BuildContent()
        {
            ClipboardHub.Initialize(Store);
            var bodyBrush = new SolidColorBrush(BodyColor);
            var subtleBrush = new SolidColorBrush(SubtleColor);
            var panel = new Border
            {
                Background = new SolidColorBrush(PanelColor),
                CornerRadius = new CornerRadius(PanelRadius),
                Padding = new Thickness(11, 9, 11, 9),
                BorderBrush = new SolidColorBrush(LightPanel ? Color.FromRgb(186, 173, 146) : Color.FromArgb(46, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            var stack = new StackPanel();
            var head = new DockPanel();
            counter = L("۰", 11.5, subtleBrush, true);
            counter.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(counter, Dock.Right);
            head.Children.Add(counter);
            head.Children.Add(L(Title, 12, new SolidColorBrush(AccentColor), true));
            stack.Children.Add(head);

            var toolbar = new DockPanel { Margin = new Thickness(0, 5, 0, 5) };
            var clear = Theme.IconButton("⌫", "پاک کردن غیرسنجاق‌شده‌ها", 24, delegate { ClipboardHub.Clear(); });
            clear.Foreground = bodyBrush;
            clear.Background = new SolidColorBrush(CardFill);
            clear.BorderBrush = new SolidColorBrush(CardBorder);
            clear.BorderThickness = new Thickness(1);
            DockPanel.SetDock(clear, Dock.Right);
            toolbar.Children.Add(clear);
            feedback = L("برای کپی کلیک کن · ★ سنجاق", 10, subtleBrush, false);
            feedback.VerticalAlignment = VerticalAlignment.Center;
            toolbar.Children.Add(feedback);
            stack.Children.Add(toolbar);

            stack.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 132 });
            panel.Child = stack;

            handler = delegate { Dispatcher.BeginInvoke(new Action(Render)); };
            ClipboardHub.Changed += handler;
            Closed += delegate { ClipboardHub.Changed -= handler; };
            ClipboardHub.Poll();
            Render();
            WhileVisible(TimeSpan.FromMilliseconds(900), ClipboardHub.Poll);
            return panel;
        }

        void Render()
        {
            list.Children.Clear();
            ClipItem[] items = ClipboardHub.SnapshotItems();
            counter.Text = Persian.Digits(items.Length);
            var bodyBrush = new SolidColorBrush(BodyColor);
            var subtleBrush = new SolidColorBrush(SubtleColor);
            var accentBrush = new SolidColorBrush(AccentColor);
            if (items.Length == 0)
            {
                var empty = L("ورقی نیست", 12, bodyBrush, true);
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                empty.Margin = new Thickness(0, 18, 0, 4);
                list.Children.Add(empty);
                var sub = L("هر متنی را کپی کن تا ذخیره شود", 10.5, subtleBrush, false);
                sub.HorizontalAlignment = HorizontalAlignment.Center;
                list.Children.Add(sub);
                return;
            }
            foreach (ClipItem item in items)
            {
                string value = item.Text;
                bool isPinned = item.Pinned;
                var row = new DockPanel();

                var del = new Button
                {
                    Content = "×",
                    Width = 20, Height = 20, FontSize = 11, FontFamily = Theme.Font,
                    Foreground = subtleBrush, Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0), Cursor = Cursors.Hand,
                    ToolTip = "حذف", VerticalAlignment = VerticalAlignment.Center
                };
                del.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; ClipboardHub.Remove(value); };
                DockPanel.SetDock(del, Dock.Right);
                row.Children.Add(del);

                var pin = new Button
                {
                    Content = isPinned ? "★" : "☆",
                    Width = 20, Height = 20, FontSize = 11.5, FontFamily = Theme.Font,
                    Foreground = isPinned ? accentBrush : subtleBrush,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0), Cursor = Cursors.Hand,
                    ToolTip = isPinned ? "برداشتن سنجاق" : "سنجاق کردن", VerticalAlignment = VerticalAlignment.Center
                };
                pin.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; ClipboardHub.TogglePin(value); };
                DockPanel.SetDock(pin, Dock.Right);
                row.Children.Add(pin);

                var line = L(value.Replace("\r", " ").Replace("\n", " "), 11.5, bodyBrush, isPinned);
                line.TextTrimming = TextTrimming.CharacterEllipsis;
                line.TextWrapping = TextWrapping.NoWrap;
                line.VerticalAlignment = VerticalAlignment.Center;
                line.Margin = new Thickness(0, 0, 4, 0);
                row.Children.Add(line);

                var card = new Border
                {
                    Background = new SolidColorBrush(CardFill),
                    BorderBrush = new SolidColorBrush(isPinned ? AccentColor : CardBorder),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(7, 5, 7, 5),
                    Margin = new Thickness(0, 0, 0, 4),
                    Cursor = Cursors.Hand,
                    ToolTip = value,
                    Child = row
                };
                card.MouseLeftButtonUp += delegate
                {
                    ClipboardHub.Copy(value);
                    feedback.Text = "کپی شد ✓";
                };
                list.Children.Add(card);
            }
        }
    }

    public sealed class FlipClipWidget : ClipVariantWidget
    {
        public override string Id { get { return "flipclip"; } }
        public override string Title { get { return "کلیپ‌بورد ورقی"; } }
        protected override Size BaseSize { get { return new Size(268, 236); } }
        protected override int DefaultRow { get { return 23; } }
        protected override Color AccentColor { get { return Color.FromRgb(148, 72, 24); } }
        protected override Color PanelColor { get { return Color.FromRgb(246, 240, 221); } }
        protected override double PanelRadius { get { return 8; } }
        public FlipClipWidget(NativeStore store) : base(store) { }
    }

    public sealed class RetroClipWidget : ClipVariantWidget
    {
        public override string Id { get { return "retroclip"; } }
        public override string Title { get { return "کلیپ‌بورد رترو"; } }
        protected override Size BaseSize { get { return new Size(268, 236); } }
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
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override Size BaseSize { get { return new Size(468, 78); } }
        protected override int DefaultRow { get { return 25; } }

        readonly StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        readonly List<DockEntry> entries = new List<DockEntry>();

        public DockWidget(NativeStore store) : base(store)
        {
            AllowDrop = true;
            DragOver += OnDragOver;
            Drop += OnDrop;
        }

        protected override void PopulateContextMenu(ContextMenu menu)
        {
            menu.Items.Add(MenuOption("افزودن برنامه یا فایل…", PickAndAddItem));
            menu.Items.Add(MenuOption("همگام‌سازی با میان‌برهای دسکتاپ", SyncDesktop));
            menu.Items.Add(MenuOption("بازگردانی آیکون‌های پیش‌فرض", ResetDefaults));
        }

        public override void OpenSettings()
        {
            PickAndAddItem();
        }

        protected override UIElement BuildContent()
        {
            LoadEntries();
            RebuildRow();
            var scroll = new ScrollViewer
            {
                Content = row,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            scroll.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta * 0.4);
                e.Handled = true;
            };
            return scroll;
        }

        void LoadEntries()
        {
            entries.Clear();
            var opts = Store.Data.OptionsFor(Id);
            string raw;
            if (opts.TryGetValue("items", out raw) && !String.IsNullOrEmpty(raw))
            {
                foreach (string line in raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int sep = line.IndexOf('|');
                    if (sep <= 0 || sep >= line.Length - 1) continue;
                    entries.Add(new DockEntry { Label = line.Substring(0, sep), Path = line.Substring(sep + 1), Arguments = "" });
                }
            }
            if (entries.Count == 0)
            {
                var desktop = ShellIcons.DiscoverDesktopShortcuts(6);
                if (desktop.Count > 0) entries.AddRange(desktop);
                else entries.AddRange(ShellIcons.DefaultSystemEntries());
            }
        }

        void SaveEntries()
        {
            var opts = Store.Data.OptionsFor(Id);
            opts["items"] = String.Join("\n", entries.Select(e => e.Label.Replace("|", " ") + "|" + e.Path).ToArray());
            ScheduleSave();
        }

        void SyncDesktop()
        {
            var desktop = ShellIcons.DiscoverDesktopShortcuts(8);
            if (desktop.Count == 0) return;
            entries.Clear();
            entries.AddRange(desktop);
            SaveEntries();
            RebuildRow();
        }

        void ResetDefaults()
        {
            entries.Clear();
            entries.AddRange(ShellIcons.DefaultSystemEntries());
            SaveEntries();
            RebuildRow();
        }

        void PickAndAddItem()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "انتخاب برنامه یا میان‌بر برای داک",
                Filter = "برنامه‌ها و میان‌برها (*.exe;*.lnk;*.url;*.bat)|*.exe;*.lnk;*.url;*.bat|همه فایل‌ها (*.*)|*.*",
                DereferenceLinks = false
            };
            if (dlg.ShowDialog(this) == true && !String.IsNullOrEmpty(dlg.FileName))
            {
                AddPath(dlg.FileName);
            }
        }

        public void AddPath(string filePath)
        {
            if (String.IsNullOrEmpty(filePath)) return;
            string label = Path.GetFileNameWithoutExtension(filePath);
            if (String.IsNullOrEmpty(label)) label = Path.GetFileName(filePath);
            if (String.IsNullOrEmpty(label)) label = filePath;
            if (entries.Any(e => String.Equals(e.Path, filePath, StringComparison.OrdinalIgnoreCase))) return;
            entries.Add(new DockEntry { Label = label, Path = filePath, Arguments = "" });
            SaveEntries();
            RebuildRow();
        }

        void OnDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        void OnDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return;
            foreach (string f in files) AddPath(f);
            e.Handled = true;
        }

        void RebuildRow()
        {
            row.Children.Clear();
            // Always keep a quick Manager tile at the start of the dock.
            row.Children.Add(BuildTile("مدیریت NiHUB", Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hub.ico"), "⚙", delegate { NativeApp.ShowManager(); }, null));
            foreach (DockEntry entry in entries.Take(8))
            {
                DockEntry captured = entry;
                row.Children.Add(BuildTile(captured.Label, captured.Path, Monogram(captured.Label), delegate { Launch(captured.Path, captured.Arguments); }, captured));
            }
            var addTile = BuildTile("افزودن به داک (یا فایل را بکش و رها کن)", null, "+", PickAndAddItem, null);
            addTile.Opacity = 0.78;
            row.Children.Add(addTile);
        }

        Border BuildTile(string label, string iconPath, string fallbackGlyph, Action click, DockEntry removable)
        {
            ImageSource icon = !String.IsNullOrEmpty(iconPath) ? ShellIcons.Extract(iconPath) : null;
            UIElement content;
            if (icon != null)
            {
                var img = new Image { Source = icon, Width = 30, Height = 30, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                content = img;
            }
            else
            {
                var glyph = L(fallbackGlyph, 17, Theme.Text, true);
                glyph.HorizontalAlignment = HorizontalAlignment.Center;
                glyph.VerticalAlignment = VerticalAlignment.Center;
                content = glyph;
            }

            var scale = new ScaleTransform(1.0, 1.0);
            var tile = new Border
            {
                Width = 46, Height = 46,
                CornerRadius = new CornerRadius(13),
                Background = Theme.CardAlt,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                Child = content,
                ToolTip = label,
                Cursor = Cursors.Hand,
                Margin = new Thickness(3.5, 2, 3.5, 2),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = scale
            };

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            tile.MouseEnter += delegate
            {
                tile.Background = new SolidColorBrush(Color.FromRgb(42, 48, 62));
                tile.BorderBrush = Theme.Accent;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.16, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.16, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
            };
            tile.MouseLeave += delegate
            {
                tile.Background = Theme.CardAlt;
                tile.BorderBrush = Theme.Line;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            };
            tile.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(80)));
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(80)));
            };
            tile.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.08, TimeSpan.FromMilliseconds(120)) { EasingFunction = ease });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.08, TimeSpan.FromMilliseconds(120)) { EasingFunction = ease });
                click();
            };

            if (removable != null)
            {
                var itemMenu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft, FontFamily = Theme.Font };
                itemMenu.Items.Add(MenuOption("باز کردن " + removable.Label, delegate { Launch(removable.Path, removable.Arguments); }));
                if (File.Exists(removable.Path))
                {
                    itemMenu.Items.Add(MenuOption("نمایش در پوشه", delegate { Launch("explorer.exe", "/select,\"" + removable.Path + "\""); }));
                }
                itemMenu.Items.Add(new Separator());
                itemMenu.Items.Add(MenuOption("حذف از داک", delegate
                {
                    entries.Remove(removable);
                    SaveEntries();
                    RebuildRow();
                }));
                tile.ContextMenu = itemMenu;
            }
            return tile;
        }

        static string Monogram(string text)
        {
            if (String.IsNullOrEmpty(text)) return "•";
            string trimmed = text.Trim();
            return trimmed.Length <= 2 ? trimmed.ToUpperInvariant() : trimmed.Substring(0, 2).ToUpperInvariant();
        }

        static void Launch(string target, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(target) { UseShellExecute = true };
                if (!String.IsNullOrEmpty(args)) psi.Arguments = args;
                Process.Start(psi);
            }
            catch (Exception) { }
        }
    }
}
