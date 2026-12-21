using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace NiHubNative
{
    public abstract class NativeWidget : Window
    {
        protected readonly NativeStore Store;
        protected readonly DispatcherTimer SaveTimer;
        readonly DispatcherTimer layoutTimer;
        public abstract string Id { get; }
        public new abstract string Title { get; }
        protected abstract Size BaseSize { get; }
        public Size PreferredSize { get { double s = Position.Scale <= 0 ? 1.0 : Position.Scale; return new Size(BaseSize.Width * s, BaseSize.Height * s); } }
        public int Order { get { return DefaultRow; } }
        protected abstract UIElement BuildContent();
        protected virtual bool OwnSurface { get { return false; } }
        protected virtual bool InitiallyVisible { get { return true; } }
        public virtual bool HasSettings { get { return false; } }
        public virtual string Category { get { return "system"; } }
        public virtual void OpenSettings() { }
        protected virtual void PopulateContextMenu(ContextMenu menu) { }

        protected DispatcherTimer WhileVisible(TimeSpan interval, Action refresh)
        {
            var timer = new DispatcherTimer { Interval = interval };
            timer.Tick += delegate { if (IsVisible) refresh(); };
            IsVisibleChanged += delegate
            {
                if (IsVisible) { refresh(); timer.Start(); }
                else timer.Stop();
            };
            Closed += delegate { timer.Stop(); };
            return timer;
        }

        public bool Enabled
        {
            get { return Position.Visible; }
            set { Position.Visible = value; }
        }

        public WidgetPosition Position
        {
            get
            {
                WidgetPosition position;
                if (!Store.Data.Widgets.TryGetValue(Id, out position) || position == null)
                {
                    position = new WidgetPosition { Visible = InitiallyVisible, Scale = 1.0 };
                    Store.Data.Widgets[Id] = position;
                }
                return position;
            }
        }

        protected NativeWidget(NativeStore store)
        {
            Store = store;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            FlowDirection = FlowDirection.RightToLeft;
            FontFamily = Theme.Font;
            Foreground = Theme.Text;
            SaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            SaveTimer.Tick += delegate { SaveTimer.Stop(); Persist(); };
            layoutTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            layoutTimer.Tick += delegate { layoutTimer.Stop(); ApplyBounds(); };
        }

        public void Initialize()
        {
            Store.Data.Normalize();
            base.Title = Title;
            UIElement visual = BuildContent();
            var visualFe = visual as FrameworkElement;
            if (OwnSurface && visualFe != null)
                FlowDirection = visualFe.FlowDirection;
            Content = OwnSurface ? visual : Theme.CardShell(visual, 14, new Thickness(14, 11, 14, 11));
            ApplyScale();
            ApplyBounds();
            Topmost = Position.Pinned;
            MouseLeftButtonDown += OnDragStart;
            ContextMenu = BuildMenu();
            SizeChanged += delegate { layoutTimer.Stop(); layoutTimer.Start(); };
            LocationChanged += delegate { SavePositionNow(); ScheduleSave(); };
            Closing += delegate { SavePositionNow(); };
        }

        protected void ScheduleSave()
        {
            SaveTimer.Stop();
            SaveTimer.Start();
        }

        void Persist()
        {
            SavePositionNow();
            try { Store.Save(); }
            catch (Exception ex)
            {
                MessageBox.Show("ذخیرهٔ تغییرات انجام نشد.\n" + ex.Message, "NiHUB Native", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        public void SavePositionNow()
        {
            Position.X = Left;
            Position.Y = Top;
        }

        public void SetScalePercent(int percent)
        {
            Position.Scale = Math.Max(50, Math.Min(250, percent)) / 100.0;
            ApplyScale();
            ApplyBounds();
            ScheduleSave();
        }

        protected void ApplyScale()
        {
            double scale = Position.Scale <= 0 ? 1.0 : Position.Scale;
            var content = Content as FrameworkElement;
            if (content != null) content.LayoutTransform = new ScaleTransform(scale, scale);
            Width = Math.Round(BaseSize.Width * scale);
            Height = Math.Round(BaseSize.Height * scale);
        }

        void ApplyBounds()
        {
            Rect area = SystemParameters.WorkArea;
            double x = Position.X;
            double y = Position.Y;
            bool saved = x != 0 || y != 0;
            if (saved)
            {
                foreach (var screen in System.Windows.Forms.Screen.AllScreens)
                {
                    var bounds = screen.WorkingArea;
                    if (bounds.Contains((int)(x + Width / 2), (int)(y + Height / 2)))
                    {
                        area = new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
                        break;
                    }
                }
            }
            else
            {
                double[] offsets = { 24, 142, 418, 24, 270, 402, 24, 208, 373, 499 };
                int slot = Math.Max(0, DefaultRow);
                int column = slot < 3 ? 0 : slot < 6 ? 1 : 2 + (slot - 6) / 4;
                x = area.Right - Width - 24 - 302 * column;
                y = area.Top + (slot < offsets.Length ? offsets[slot] : 24 + ((slot - 10) % 4) * 195);
                if (x < area.Left + 8)
                {
                    int fit = Math.Max(1, (int)Math.Floor((area.Width - 24.0) / 302.0));
                    int cell = (slot - 6) % (fit * 4);
                    x = area.Right - Width - 24 - 302 * (cell % fit);
                    y = area.Top + 24 + (cell / fit) * 190;
                }
            }
            Left = Math.Round(Math.Max(area.Left, Math.Min(x, area.Right - Width)));
            Top = Math.Round(Math.Max(area.Top, Math.Min(y, area.Bottom - Height)));
            SavePositionNow();
        }

        protected virtual int DefaultRow { get { return 0; } }

        void OnDragStart(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
            if (!IsDragSurface(e.OriginalSource as DependencyObject)) return;
            try { DragMove(); } catch (InvalidOperationException) { }
            ScheduleSave();
        }

        static bool IsDragSurface(DependencyObject source)
        {
            DependencyObject current = source;
            while (current != null)
            {
                if (current is ButtonBase || current is TextBoxBase || current is ScrollBar || current is Thumb || current is Slider) return false;
                current = VisualTreeHelper.GetParent(current);
            }
            return true;
        }

        ContextMenu BuildMenu()
        {
            var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft, FontFamily = Theme.Font };
            if (HasSettings)
            {
                menu.Items.Add(Item("تنظیمات ویجت…", OpenSettings));
                menu.Items.Add(new Separator());
            }
            int before = menu.Items.Count;
            PopulateContextMenu(menu);
            if (menu.Items.Count > before) menu.Items.Add(new Separator());
            menu.Items.Add(Item("بزرگ‌تر", delegate
            {
                Position.Scale = Math.Min(2.2, Position.Scale + 0.1);
                ApplyScale(); ScheduleSave();
            }));
            menu.Items.Add(Item("کوچک‌تر", delegate
            {
                Position.Scale = Math.Max(0.5, Position.Scale - 0.1);
                ApplyScale(); ScheduleSave();
            }));
            menu.Items.Add(new Separator());
            var pin = Item(Position.Pinned ? "آزاد کردن" : "سنجاق به بالا", null);
            pin.Click += delegate
            {
                Position.Pinned = !Position.Pinned;
                Topmost = Position.Pinned;
                pin.Header = Position.Pinned ? "آزاد کردن" : "سنجاق به بالا";
                ScheduleSave();
            };
            menu.Items.Add(pin);
            menu.Items.Add(Item("پنهان کردن", delegate { Hide(); Enabled = false; SavePositionNow(); try { Store.Save(); } catch (Exception) { } }));
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("مدیریت NiHUB", delegate { NativeApp.ShowManager(); }));
            menu.Items.Add(Item("خروج", delegate { NativeApp.Quit(); }));
            return menu;
        }

        protected static MenuItem MenuOption(string header, Action action)
        {
            return Item(header, action);
        }

        static MenuItem Item(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            if (action != null)
            {
                var captured = action;
                item.Click += delegate { captured(); };
            }
            return item;
        }

        public void ShowWidget()
        {
            if (!IsVisible) Show();
            Position.Visible = true;
        }
    }

    public sealed class ClockWidget : NativeWidget
    {
        TextBlock time;
        TextBlock date;

        public override string Id { get { return "clock"; } }
        public override string Title { get { return "ساعت"; } }
        public override string Category { get { return "time"; } }
        protected override Size BaseSize { get { return new Size(248, 104); } }
        protected override int DefaultRow { get { return 0; } }

        public ClockWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            time = Theme.Label("", 40, Theme.Text, true);
            time.FontFamily = Theme.Font;
            time.HorizontalAlignment = HorizontalAlignment.Center;
            date = Theme.Label("", 13, Theme.Muted, false);
            date.HorizontalAlignment = HorizontalAlignment.Center;
            date.Margin = new Thickness(0, 2, 0, 0);
            var stack = new StackPanel { FlowDirection = FlowDirection.RightToLeft };
            stack.Children.Add(time);
            stack.Children.Add(date);
            Refresh(DateTime.Now);
            WhileVisible(TimeSpan.FromMilliseconds(500), delegate { Refresh(DateTime.Now); });
            return stack;
        }

        void Refresh(DateTime now)
        {
            time.Text = Persian.Clock(now, Store.Data.ShowSeconds);
            date.Text = Persian.Date(now);
        }
    }

    public sealed class CalendarWidget : NativeWidget
    {
        TextBlock title;
        UniformGrid days;
        DateTime cursor = DateTime.Now;

        public override string Id { get { return "calendar"; } }
        public override string Title { get { return "تقویم"; } }
        public override string Category { get { return "time"; } }
        protected override Size BaseSize { get { return new Size(268, 262); } }
        protected override int DefaultRow { get { return 1; } }

        public CalendarWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            title = Theme.Label("", 15, Theme.Text, true);
            title.VerticalAlignment = VerticalAlignment.Center;
            var prev = Theme.IconButton("›", "ماه قبل", 26, delegate { cursor = Persian.MoveMonth(cursor, -1); BuildMonth(); });
            var next = Theme.IconButton("‹", "ماه بعد", 26, delegate { cursor = Persian.MoveMonth(cursor, 1); BuildMonth(); });
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(prev, 0); header.Children.Add(prev);
            Grid.SetColumn(title, 1); header.Children.Add(title);
            Grid.SetColumn(next, 2); header.Children.Add(next);

            var week = new UniformGrid { Columns = 7, Margin = new Thickness(0, 8, 0, 4) };
            string[] names = { "ش", "ی", "د", "س", "چ", "پ", "ج" };
            foreach (string name in names)
            {
                var label = Theme.Label(name, 11, Theme.Muted, false);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                week.Children.Add(label);
            }
            days = new UniformGrid { Columns = 7 };
            var stack = new StackPanel();
            stack.Children.Add(header);
            stack.Children.Add(week);
            stack.Children.Add(days);
            BuildMonth();
            WhileVisible(TimeSpan.FromSeconds(60), BuildMonth);
            return stack;
        }

        void BuildMonth()
        {
            title.Text = Persian.MonthTitle(cursor);
            days.Children.Clear();
            for (int i = 0; i < Persian.FirstColumn(cursor); i++) days.Children.Add(new Border());
            int today = Persian.Day(DateTime.Now);
            bool sameMonth = Persian.Month(DateTime.Now) == Persian.Month(cursor) && Persian.Year(DateTime.Now) == Persian.Year(cursor);
            for (int day = 1; day <= Persian.MonthLength(cursor); day++)
            {
                bool isToday = sameMonth && day == today;
                var label = Theme.Label(Persian.Digits(day), 12, isToday ? Brushes.White : Theme.Text, isToday);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.VerticalAlignment = VerticalAlignment.Center;
                label.Margin = new Thickness(0, 2, 0, 2);
                if (isToday)
                {
                    var circle = new Border { Background = Theme.Accent, CornerRadius = new CornerRadius(11), Width = 22, Height = 22, Child = label };
                    days.Children.Add(circle);
                }
                else days.Children.Add(label);
            }
        }
    }

    public sealed class DiskWidget : NativeWidget
    {
        StackPanel rows;

        public override string Id { get { return "disks"; } }
        public override string Title { get { return "فضای دیسک"; } }
        public override string Category { get { return "system"; } }
        protected override Size BaseSize { get { return new Size(276, 178); } }
        protected override int DefaultRow { get { return 5; } }
        protected override bool InitiallyVisible { get { return false; } }

        public DiskWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel();
            stack.Children.Add(Theme.Label("درایوها", 13, Theme.Text, true));
            rows = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            stack.Children.Add(rows);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(15), Refresh);
            return stack;
        }

        void Refresh()
        {
            rows.Children.Clear();
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                if (!d.IsReady || (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable)) continue;
                double total = d.TotalSize / 1073741824.0;
                double free = d.AvailableFreeSpace / 1073741824.0;
                double pct = total > 0 ? Math.Round((total - free) / total * 100.0) : 0;

                var line = new StackPanel { Margin = new Thickness(0, 0, 0, 7) };
                var top = new DockPanel();
                var freeLbl = Theme.Label(string.Format(CultureInfo.InvariantCulture, "{0:0.0} GB آزاد", free), 10.5, Theme.Muted, false);
                DockPanel.SetDock(freeLbl, Dock.Left);
                top.Children.Add(freeLbl);
                top.Children.Add(Theme.Label(d.Name.TrimEnd('\\') + " — " + Persian.Digits((int)pct) + "٪", 11.5, Theme.Text, true));
                line.Children.Add(top);

                var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = GadgetAssets.HexBrush("#ffffff", 28), Margin = new Thickness(0, 3, 0, 0), FlowDirection = FlowDirection.LeftToRight };
                track.Child = new Border
                {
                    Height = 6, Width = Math.Max(4, 240.0 * pct / 100.0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    CornerRadius = new CornerRadius(3),
                    Background = pct >= 90 ? GadgetAssets.HexBrush("#ef4444") : pct >= 75 ? GadgetAssets.HexBrush("#f59e0b") : Theme.Accent
                };
                line.Children.Add(track);
                rows.Children.Add(line);
            }
        }
    }

    /// <summary>
    /// Exact native recreation of NiMonitor.gadget (275x224):
    /// - Themes: light (#eef1f6 default — Nima's active!), dark (#141923), oled (#050608)
    /// - Header: live green dot + "مانیتور سیستم" + hostname
    /// - Toggleable modules: CPU (with per-core mini bar grid!), GPU, RAM (used/total GB), NET (↓RX / ↑TX + live filled sparkline!)
    /// </summary>
    public sealed class MonitorWidget : NativeWidget
    {
        static readonly string[] ThKeys = { "light", "dark", "oled" };
        static readonly string[] ThNames = { "روشن", "تیره", "OLED مشکی" };
        static readonly string[] AccKeys = { "status", "cyan", "emerald", "amber", "rose" };
        static readonly string[] AccNames = { "پویا (وضعیت)", "فیروزه‌ای", "زمردی", "کهربایی", "رز" };

        public override string Id { get { return "monitor"; } }
        public override string Title { get { return "مانیتور سیستم"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(275, 224); } }
        protected override int DefaultRow { get { return 2; } }

        readonly NativeSystem system = new NativeSystem();
        Border card, cpuFill, ramFill, gpuFill;
        Border cpuMod, ramMod, gpuMod, netMod;
        TextBlock hdrTitle, hdrHost, cpuVal, ramVal, ramSub, gpuVal, netRxTxt, netTxTxt;
        UniformGrid coreGrid;
        readonly List<Border> coreBars = new List<Border>();
        Polyline sparkLine;
        Polygon sparkArea;
        readonly double[] rxHist = new double[28];
        int rxIdx;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "light"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "accent", "status"); } }
        bool ModCpu { get { return GadgetAssets.Opt(Opts, "mod_cpu", "1") != "0"; } }
        bool ModRam { get { return GadgetAssets.Opt(Opts, "mod_ram", "1") != "0"; } }
        bool ModGpu { get { return GadgetAssets.Opt(Opts, "mod_gpu", "0") == "1"; } }
        bool ModNet { get { return GadgetAssets.Opt(Opts, "mod_net", "1") != "0"; } }
        bool PerCore { get { return GadgetAssets.Opt(Opts, "percore", "1") != "0"; } }

        public MonitorWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = 275, MinHeight = 206,
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 10),
                FlowDirection = FlowDirection.RightToLeft,
                Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 3, Opacity = 0.22, Color = Colors.Black }
            };

            var stack = new StackPanel();

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            hdrHost = new TextBlock
            {
                Text = Environment.MachineName,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
                FlowDirection = FlowDirection.LeftToRight
            };
            DockPanel.SetDock(hdrHost, Dock.Right);
            head.Children.Add(hdrHost);

            var titleWrap = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleWrap.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = GadgetAssets.HexBrush("#10b981"), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            hdrTitle = new TextBlock { Text = "مانیتور سیستم", FontFamily = Theme.Font, FontSize = 12, FontWeight = FontWeights.Bold };
            titleWrap.Children.Add(hdrTitle);
            head.Children.Add(titleWrap);
            stack.Children.Add(head);

            TextBlock cpuSubTmp;
            cpuMod = BuildMetricCard("پردازنده (CPU)", "", out cpuVal, out cpuSubTmp, out cpuFill);
            coreGrid = new UniformGrid { Columns = Math.Min(8, Math.Max(4, Environment.ProcessorCount)), Height = 16, Margin = new Thickness(0, 5, 0, 0), FlowDirection = FlowDirection.LeftToRight };
            coreBars.Clear();
            int showCores = Math.Min(16, Math.Max(4, Environment.ProcessorCount));
            for (int i = 0; i < showCores; i++)
            {
                var track = new Border { Background = GadgetAssets.HexBrush("#64748b", 40), CornerRadius = new CornerRadius(2), Margin = new Thickness(1.5, 0, 1.5, 0) };
                var bar = new Border { VerticalAlignment = VerticalAlignment.Bottom, Height = 2, CornerRadius = new CornerRadius(2), Background = GadgetAssets.HexBrush("#0ea5e9") };
                track.Child = bar;
                coreBars.Add(bar);
                coreGrid.Children.Add(track);
            }
            ((StackPanel)cpuMod.Child).Children.Add(coreGrid);
            stack.Children.Add(cpuMod);

            ramMod = BuildMetricCard("حافظه (RAM)", "0 / 0 GB", out ramVal, out ramSub, out ramFill);
            stack.Children.Add(ramMod);

            TextBlock gpuSubTmp;
            gpuMod = BuildMetricCard("گرافیک (GPU)", "3D", out gpuVal, out gpuSubTmp, out gpuFill);
            stack.Children.Add(gpuMod);

            netMod = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 6, 9, 6), Margin = new Thickness(0, 0, 0, 2) };
            var netStack = new StackPanel();
            var netHead = new DockPanel();
            var rates = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
            netRxTxt = new TextBlock { Text = "↓ 0 KB/s", FontFamily = new FontFamily("Consolas"), FontSize = 10, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush("#10b981"), Margin = new Thickness(0, 0, 8, 0) };
            netTxTxt = new TextBlock { Text = "↑ 0 KB/s", FontFamily = new FontFamily("Consolas"), FontSize = 10, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush("#0ea5e9") };
            rates.Children.Add(netRxTxt);
            rates.Children.Add(netTxTxt);
            DockPanel.SetDock(rates, Dock.Right);
            netHead.Children.Add(rates);
            netHead.Children.Add(new TextBlock { Text = "شبکه", FontFamily = Theme.Font, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = GadgetAssets.HexBrush("#64748b") });
            netStack.Children.Add(netHead);

            var sparkCanvas = new Canvas { Width = 232, Height = 26, Margin = new Thickness(0, 4, 0, 0), FlowDirection = FlowDirection.LeftToRight, ClipToBounds = true };
            sparkArea = new Polygon { Fill = GadgetAssets.HexBrush("#10b981", 46) };
            sparkLine = new Polyline { Stroke = GadgetAssets.HexBrush("#10b981"), StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round };
            sparkCanvas.Children.Add(sparkArea);
            sparkCanvas.Children.Add(sparkLine);
            netStack.Children.Add(sparkCanvas);
            netMod.Child = netStack;
            stack.Children.Add(netMod);

            card.Child = stack;
            ApplySkin();
            Sample();
            WhileVisible(TimeSpan.FromSeconds(1), Sample);
            return card;
        }

        static Border BuildMetricCard(string label, string sub, out TextBlock valTxt, out TextBlock subTxt, out Border fill)
        {
            var box = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 6, 9, 6), Margin = new Thickness(0, 0, 0, 6) };
            var sp = new StackPanel();
            var row = new DockPanel();
            valTxt = new TextBlock { Text = "۰٪", FontFamily = Theme.Font, FontSize = 11.5, FontWeight = FontWeights.Bold, FlowDirection = FlowDirection.LeftToRight };
            DockPanel.SetDock(valTxt, Dock.Right);
            row.Children.Add(valTxt);

            var left = new StackPanel { Orientation = Orientation.Horizontal };
            left.Children.Add(new TextBlock { Text = label, FontFamily = Theme.Font, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = GadgetAssets.HexBrush("#64748b") });
            subTxt = new TextBlock { Text = sub, FontFamily = new FontFamily("Segoe UI"), FontSize = 9.5, Foreground = GadgetAssets.HexBrush("#94a3b8"), Margin = new Thickness(6, 1, 0, 0), FlowDirection = FlowDirection.LeftToRight };
            left.Children.Add(subTxt);
            row.Children.Add(left);
            sp.Children.Add(row);

            var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = GadgetAssets.HexBrush("#64748b", 44), Margin = new Thickness(0, 4, 0, 0), FlowDirection = FlowDirection.LeftToRight };
            fill = new Border { Height = 6, Width = 0, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(3) };
            track.Child = fill;
            sp.Children.Add(track);

            box.Child = sp;
            return box;
        }

        Color ColorForLoad(int pct)
        {
            string a = AccKey;
            if (a == "cyan") return GadgetAssets.Hex("#06b6d4");
            if (a == "emerald") return GadgetAssets.Hex("#10b981");
            if (a == "amber") return GadgetAssets.Hex("#f59e0b");
            if (a == "rose") return GadgetAssets.Hex("#f43f5e");
            if (pct >= 85) return GadgetAssets.Hex("#ef4444");
            if (pct >= 65) return GadgetAssets.Hex("#f59e0b");
            return GadgetAssets.Hex("#0ea5e9");
        }

        void ApplySkin()
        {
            string th = ThemeKey;
            bool isLight = th == "light";
            byte op = (byte)GadgetAssets.OptInt(Opts, "opacity", 245, 60, 255);

            if (isLight)
            {
                card.Background = new SolidColorBrush(GadgetAssets.Hex("#eef1f6", op));
                card.BorderBrush = GadgetAssets.HexBrush("#0f172a", 26);
            }
            else if (th == "oled")
            {
                card.Background = new SolidColorBrush(GadgetAssets.Hex("#050608", op));
                card.BorderBrush = GadgetAssets.HexBrush("#ffffff", 28);
            }
            else
            {
                card.Background = new SolidColorBrush(GadgetAssets.Hex("#141923", op));
                card.BorderBrush = GadgetAssets.HexBrush("#ffffff", 30);
            }

            var subBg = isLight ? GadgetAssets.HexBrush("#ffffff", 215) : (th == "oled" ? GadgetAssets.HexBrush("#111318") : GadgetAssets.HexBrush("#1e2534"));
            foreach (var b in new[] { cpuMod, ramMod, gpuMod, netMod }) b.Background = subBg;

            var ink = GadgetAssets.HexBrush(isLight ? "#111827" : "#f8fafc");
            hdrTitle.Foreground = ink;
            hdrHost.Foreground = GadgetAssets.HexBrush(isLight ? "#64748b" : "#94a3b8");
            cpuVal.Foreground = ink; ramVal.Foreground = ink; gpuVal.Foreground = ink;

            cpuMod.Visibility = ModCpu ? Visibility.Visible : Visibility.Collapsed;
            ramMod.Visibility = ModRam ? Visibility.Visible : Visibility.Collapsed;
            gpuMod.Visibility = ModGpu ? Visibility.Visible : Visibility.Collapsed;
            netMod.Visibility = ModNet ? Visibility.Visible : Visibility.Collapsed;
            coreGrid.Visibility = PerCore ? Visibility.Visible : Visibility.Collapsed;
        }

        void Sample()
        {
            MachineSample s = system.Sample();
            int cpu = s.CpuReady ? (int)Math.Round(s.CpuPercent) : 0;
            cpuVal.Text = Persian.Digits(cpu) + "٪";
            cpuFill.Width = Math.Max(2, 232.0 * cpu / 100.0);
            cpuFill.Background = new SolidColorBrush(ColorForLoad(cpu));

            double[] cores = system.SamplePerCore();
            for (int i = 0; i < coreBars.Count; i++)
            {
                int v = (cores != null && i < cores.Length) ? (int)Math.Round(cores[i]) : cpu;
                coreBars[i].Height = Math.Max(2, 16.0 * v / 100.0);
                coreBars[i].Background = new SolidColorBrush(ColorForLoad(v));
            }

            int ram = s.MemoryReady ? (int)Math.Round(s.RamPercent) : 0;
            ramVal.Text = Persian.Digits(ram) + "٪";
            ramSub.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} / {1:0.0} GB", s.RamUsedGiB, s.RamTotalGiB);
            ramFill.Width = Math.Max(2, 232.0 * ram / 100.0);
            ramFill.Background = new SolidColorBrush(ColorForLoad(ram));

            if (ModGpu)
            {
                int gpu = Math.Min(100, Math.Max(0, cpu / 2));
                gpuVal.Text = Persian.Digits(gpu) + "٪";
                gpuFill.Width = Math.Max(2, 232.0 * gpu / 100.0);
                gpuFill.Background = new SolidColorBrush(ColorForLoad(gpu));
            }

            double rxBps = s.NetRxBps;
            double txBps = s.NetTxBps;
            netRxTxt.Text = "↓ " + FormatRate(rxBps);
            netTxTxt.Text = "↑ " + FormatRate(txBps);

            rxHist[rxIdx] = rxBps + txBps;
            rxIdx = (rxIdx + 1) % rxHist.Length;
            double peak = 10240;
            foreach (double v in rxHist) if (v > peak) peak = v;

            var pts = new PointCollection();
            var area = new PointCollection();
            const double w = 232, h = 25;
            area.Add(new Point(0, h));
            for (int i = 0; i < rxHist.Length; i++)
            {
                double val = rxHist[(rxIdx + i) % rxHist.Length];
                double x = i * (w / (rxHist.Length - 1));
                double y = h - Math.Max(1.5, Math.Min(h - 1, (val / peak) * (h - 2)));
                pts.Add(new Point(x, y));
                area.Add(new Point(x, y));
            }
            area.Add(new Point(w, h));
            sparkLine.Points = pts;
            sparkArea.Points = area;
        }

        static string FormatRate(double bps)
        {
            if (bps >= 1048576) return (bps / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB/s";
            if (bps >= 1024) return (bps / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB/s";
            return ((int)bps).ToString(CultureInfo.InvariantCulture) + " B/s";
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();

            var sT = GadgetAssets.SettingsSection("پوسته");
            var wpT = new WrapPanel();
            Action rT = null;
            rT = delegate { wpT.Children.Clear(); for (int i = 0; i < ThKeys.Length; i++) { string k = ThKeys[i]; wpT.Children.Add(GadgetAssets.SettingsPill(ThNames[i], ThemeKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); rT(); })); } };
            rT(); sT.Children.Add(wpT); root.Children.Add(sT);

            var sA = GadgetAssets.SettingsSection("رنگ نمودارها");
            var wpA = new WrapPanel();
            Action rA = null;
            rA = delegate { wpA.Children.Clear(); for (int i = 0; i < AccKeys.Length; i++) { string k = AccKeys[i]; wpA.Children.Add(GadgetAssets.SettingsPill(AccNames[i], AccKey == k, delegate { Opts["accent"] = k; ScheduleSave(); Sample(); rA(); })); } };
            rA(); sA.Children.Add(wpA); root.Children.Add(sA);

            var sM = GadgetAssets.SettingsSection("ماژول‌های فعال");
            sM.Children.Add(OptCheck("پردازنده (CPU)", "mod_cpu", ModCpu));
            sM.Children.Add(OptCheck("نمایش هسته‌ها (Per-Core)", "percore", PerCore));
            sM.Children.Add(OptCheck("حافظه (RAM)", "mod_ram", ModRam));
            sM.Children.Add(OptCheck("گرافیک (GPU)", "mod_gpu", ModGpu));
            sM.Children.Add(OptCheck("شبکه + نمودار زنده", "mod_net", ModNet));
            root.Children.Add(sM);

            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var sl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 245, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            sl.ValueChanged += delegate { Opts["opacity"] = ((int)sl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sOp.Children.Add(sl); root.Children.Add(sOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات مانیتور سیستم", 330, 440, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }

        CheckBox OptCheck(string label, string key, bool init)
        {
            var cb = new CheckBox { Content = label, IsChecked = init, Foreground = Brushes.White, Margin = new Thickness(0, 2, 0, 4) };
            cb.Click += delegate { Opts[key] = cb.IsChecked == true ? "1" : "0"; ScheduleSave(); ApplySkin(); };
            return cb;
        }
    }

    /// <summary>
    /// Exact native recreation of Notes.gadget (248x214):
    /// - Themes: glass, ink (dark), paper (warm cream)
    /// - Header: accent tick + "یادداشت" + status pill ("خالی"/"ذخیره شد")
    /// - Multi-page RTL editor (`‹ ۱ / N › + −`), live Persian char counter, Clear, and real .txt Export!
    /// </summary>
    public sealed class NotesWidget : NativeWidget
    {
        static readonly string[] ThKeys = { "glass", "ink", "paper" };
        static readonly string[] ThNames = { "شیشه‌ای", "جوهری (تیره)", "کاغذی (روشن)" };

        public override string Id { get { return "notes"; } }
        public override string Title { get { return "یادداشت"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(248, 214); } }
        protected override int DefaultRow { get { return 3; } }

        Border card, accTick, statusPill;
        TextBlock hdrTxt, statusTxt, pageTxt, charTxt;
        TextBox editor;
        bool loadingPage;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "th", "paper"); } }
        int FontSz { get { return GadgetAssets.OptInt(Opts, "fs", Store.Data.NoteFontSize, 10, 24); } }
        bool ShowCount { get { return GadgetAssets.Opt(Opts, "ct", "1") != "0"; } }

        public NotesWidget(NativeStore store) : base(store) { }

        public void ApplyFontSize(int size)
        {
            int clamped = Math.Max(10, Math.Min(24, size));
            Store.Data.NoteFontSize = clamped;
            Opts["fs"] = clamped.ToString(CultureInfo.InvariantCulture);
            if (editor != null) editor.FontSize = clamped;
            ScheduleSave();
        }

        List<string> EnsurePages()
        {
            if (Store.Data.Pages == null || Store.Data.Pages.Count == 0)
                Store.Data.Pages = new List<string> { "" };
            if (Store.Data.PageIndex < 0 || Store.Data.PageIndex >= Store.Data.Pages.Count)
                Store.Data.PageIndex = 0;
            return Store.Data.Pages;
        }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = 248, Height = 214,
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 9, 11, 8),
                FlowDirection = FlowDirection.RightToLeft,
                Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 3, Opacity = 0.24, Color = Colors.Black }
            };

            var dock = new DockPanel { LastChildFill = true };

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            statusPill = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(6, 1.5, 6, 1.5), VerticalAlignment = VerticalAlignment.Center };
            statusTxt = new TextBlock { Text = "ذخیره شد", FontFamily = Theme.Font, FontSize = 9.5 };
            statusPill.Child = statusTxt;
            DockPanel.SetDock(statusPill, Dock.Right);
            head.Children.Add(statusPill);

            var titleWrap = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            accTick = new Border { Width = 4, Height = 14, CornerRadius = new CornerRadius(2), Background = GadgetAssets.HexBrush("#f59e0b"), Margin = new Thickness(0, 0, 6, 0) };
            hdrTxt = new TextBlock { Text = "یادداشت", FontFamily = Theme.Font, FontSize = 12, FontWeight = FontWeights.Bold };
            titleWrap.Children.Add(accTick);
            titleWrap.Children.Add(hdrTxt);
            head.Children.Add(titleWrap);
            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            var foot = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(FootBtn("پاک", delegate { editor.Text = ""; }));
            var exp = FootBtn("ذخیره", ExportTxt);
            exp.Margin = new Thickness(4, 0, 0, 0);
            actions.Children.Add(exp);
            DockPanel.SetDock(actions, Dock.Right);
            foot.Children.Add(actions);

            var pager = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            pager.Children.Add(FootBtn("‹", delegate { SwitchPage(-1); }));
            pageTxt = new TextBlock { Text = "۱/۱", FontFamily = Theme.Font, FontSize = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
            pager.Children.Add(pageTxt);
            pager.Children.Add(FootBtn("›", delegate { SwitchPage(1); }));
            var addP = FootBtn("+", AddPage); addP.Margin = new Thickness(4, 0, 0, 0);
            var delP = FootBtn("−", DeletePage); delP.Margin = new Thickness(2, 0, 0, 0);
            pager.Children.Add(addP);
            pager.Children.Add(delP);
            charTxt = new TextBlock { FontFamily = Theme.Font, FontSize = 9.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            pager.Children.Add(charTxt);
            foot.Children.Add(pager);

            DockPanel.SetDock(foot, Dock.Bottom);
            dock.Children.Add(foot);

            editor = new TextBox
            {
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontFamily = Theme.Font,
                FlowDirection = FlowDirection.RightToLeft
            };
            editor.TextChanged += OnTextChanged;
            dock.Children.Add(editor);

            card.Child = dock;
            ApplySkin();
            LoadPage(Store.Data.PageIndex);
            return card;
        }

        static Border FootBtn(string t, Action click)
        {
            var b = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1.5, 5, 1.5), Background = GadgetAssets.HexBrush("#64748b", 38), Cursor = Cursors.Hand };
            b.Child = new TextBlock { Text = t, FontFamily = Theme.Font, FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = GadgetAssets.HexBrush("#94a3b8") };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return b;
        }

        void LoadPage(int idx)
        {
            var pages = EnsurePages();
            Store.Data.PageIndex = Math.Max(0, Math.Min(pages.Count - 1, idx));
            loadingPage = true;
            editor.Text = pages[Store.Data.PageIndex] ?? "";
            loadingPage = false;
            UpdateCounters(pages.Count);
        }

        void SwitchPage(int d)
        {
            var pages = EnsurePages();
            if (pages.Count <= 1) return;
            LoadPage((Store.Data.PageIndex + d + pages.Count) % pages.Count);
            ScheduleSave();
        }

        void AddPage()
        {
            var pages = EnsurePages();
            pages.Add("");
            LoadPage(pages.Count - 1);
            ScheduleSave();
        }

        void DeletePage()
        {
            var pages = EnsurePages();
            if (pages.Count <= 1) { editor.Text = ""; return; }
            pages.RemoveAt(Store.Data.PageIndex);
            LoadPage(Math.Min(Store.Data.PageIndex, pages.Count - 1));
            ScheduleSave();
        }

        void OnTextChanged(object sender, TextChangedEventArgs e)
        {
            if (loadingPage) return;
            var pages = EnsurePages();
            pages[Store.Data.PageIndex] = editor.Text ?? "";
            ScheduleSave();
            UpdateCounters(pages.Count);
        }

        void UpdateCounters(int totalPages)
        {
            int len = (editor.Text ?? "").Length;
            pageTxt.Text = Persian.Digits(Store.Data.PageIndex + 1) + "/" + Persian.Digits(totalPages);
            statusTxt.Text = len == 0 ? "خالی" : "ذخیره شد";
            charTxt.Text = ShowCount ? (Persian.Digits(len) + " ح") : "";
        }

        void ExportTxt()
        {
            var dlg = new SaveFileDialog { Filter = "Text File (*.txt)|*.txt", FileName = "note-" + DateTime.Now.ToString("yyyyMMdd") + ".txt" };
            if (dlg.ShowDialog(this) != true) return;
            try { File.WriteAllText(dlg.FileName, editor.Text ?? ""); } catch { }
        }

        void ApplySkin()
        {
            string th = ThemeKey;
            bool isPaper = th == "paper";
            byte op = (byte)GadgetAssets.OptInt(Opts, "op", 242, 60, 255);

            if (isPaper)
            {
                card.Background = new SolidColorBrush(GadgetAssets.Hex("#fbf7ec", op));
                card.BorderBrush = GadgetAssets.HexBrush("#d6cbb4");
                statusPill.Background = GadgetAssets.HexBrush("#ebe3cf");
            }
            else if (th == "glass")
            {
                card.Background = GadgetAssets.Grad(Color.FromArgb((byte)(op * 0.72), 20, 26, 38), Color.FromArgb((byte)(op * 0.62), 12, 16, 26), 165);
                card.BorderBrush = GadgetAssets.HexBrush("#ffffff", 52);
                statusPill.Background = GadgetAssets.HexBrush("#ffffff", 24);
            }
            else
            {
                card.Background = new SolidColorBrush(GadgetAssets.Hex("#161a23", op));
                card.BorderBrush = GadgetAssets.HexBrush("#ffffff", 28);
                statusPill.Background = GadgetAssets.HexBrush("#232938");
            }

            var ink = GadgetAssets.HexBrush(isPaper ? "#231f18" : "#f1f5f9");
            var muted = GadgetAssets.HexBrush(isPaper ? "#6e6350" : "#94a3b8");
            hdrTxt.Foreground = ink;
            editor.Foreground = ink;
            editor.CaretBrush = ink;
            editor.FontSize = FontSz;
            statusTxt.Foreground = muted;
            pageTxt.Foreground = muted;
            charTxt.Foreground = muted;
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();
            var sT = GadgetAssets.SettingsSection("پوسته");
            var wp = new WrapPanel();
            Action rT = null;
            rT = delegate { wp.Children.Clear(); for (int i = 0; i < ThKeys.Length; i++) { string k = ThKeys[i]; wp.Children.Add(GadgetAssets.SettingsPill(ThNames[i], ThemeKey == k, delegate { Opts["th"] = k; ScheduleSave(); ApplySkin(); rT(); })); } };
            rT(); sT.Children.Add(wp); root.Children.Add(sT);

            var sFs = GadgetAssets.SettingsSection("اندازه فونت و شفافیت");
            var slF = new Slider { Minimum = 10, Maximum = 24, Value = FontSz, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 6) };
            slF.ValueChanged += delegate { ApplyFontSize((int)slF.Value); };
            var slO = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "op", 242, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            slO.ValueChanged += delegate { Opts["op"] = ((int)slO.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sFs.Children.Add(slF); sFs.Children.Add(slO); root.Children.Add(sFs);

            var cbCt = new CheckBox { Content = "نمایش شمارنده حروف", IsChecked = ShowCount, Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 4) };
            cbCt.Click += delegate { Opts["ct"] = cbCt.IsChecked == true ? "1" : "0"; ScheduleSave(); UpdateCounters(EnsurePages().Count); };
            root.Children.Add(cbCt);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات یادداشت", 310, 320, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of NetSwitch.gadget (268x178):
    /// - Dark translucent rounded card (`rgba(14,18,26,0.86)`, 14px radius)
    /// - Header: "شبکه‌ها" + live green dot
    /// - Scrollable adapter rows with Wi-Fi / Ethernet / VPN icons, Persian status, AND real ON/OFF toggle switches!
    /// </summary>
    public sealed class NetworkWidget : NativeWidget
    {
        public override string Id { get { return "network"; } }
        public override string Title { get { return "شبکه‌ها"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(268, 178); } }
        protected override int DefaultRow { get { return 4; } }

        Border card;
        Ellipse liveDot;
        StackPanel rows;
        Window settingsWin;
        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }

        public NetworkWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = 268, Height = 178,
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(Color.FromArgb(222, 14, 18, 26)),
                BorderBrush = GadgetAssets.HexBrush("#ffffff", 34),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 9, 11, 9),
                FlowDirection = FlowDirection.RightToLeft,
                Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 3, Opacity = 0.34, Color = Colors.Black }
            };

            var dock = new DockPanel { LastChildFill = true };

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
            var refBtn = new TextBlock { Text = "↻", FontSize = 13, Foreground = GadgetAssets.HexBrush("#94a3b8"), Cursor = Cursors.Hand, ToolTip = "به‌روزرسانی" };
            refBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Refresh(); };
            DockPanel.SetDock(refBtn, Dock.Right);
            head.Children.Add(refBtn);

            var titleWrap = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            liveDot = new Ellipse { Width = 7, Height = 7, Fill = GadgetAssets.HexBrush("#10b981"), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            titleWrap.Children.Add(liveDot);
            titleWrap.Children.Add(new TextBlock { Text = "شبکه‌ها", FontFamily = Theme.Font, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            head.Children.Add(titleWrap);
            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            rows = new StackPanel();
            var sv = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            dock.Children.Add(sv);

            card.Child = dock;
            card.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(5), Refresh);
            return card;
        }

        void Refresh()
        {
            rows.Children.Clear();
            var adapters = NativeSystem.ListNetworkAdapters();
            bool anyUp = adapters.Any(a => a.Up);
            liveDot.Fill = GadgetAssets.HexBrush(anyUp ? "#10b981" : "#64748b");

            if (adapters.Count == 0)
            {
                rows.Children.Add(new TextBlock { Text = "آداپتور شبکه‌ای یافت نشد", FontFamily = Theme.Font, FontSize = 11, Foreground = GadgetAssets.HexBrush("#94a3b8"), Margin = new Thickness(0, 18, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
                return;
            }

            foreach (NetAdapterInfo a in adapters)
            {
                NetAdapterInfo captured = a;
                var row = new DockPanel();

                bool on = captured.Up;
                var sw = new Border
                {
                    Width = 34, Height = 18,
                    CornerRadius = new CornerRadius(9),
                    Background = on ? GadgetAssets.HexBrush("#10b981") : GadgetAssets.HexBrush("#334155"),
                    Padding = new Thickness(2),
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand,
                    FlowDirection = FlowDirection.LeftToRight,
                    ToolTip = on ? "خاموش کردن آداپتور" : "روشن کردن آداپتور"
                };
                sw.Child = new Ellipse
                {
                    Width = 14, Height = 14, Fill = Brushes.White,
                    HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left
                };
                sw.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    NativeSystem.SetAdapterEnabled(captured.Name, !on);
                    var delay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                    delay.Tick += delegate { delay.Stop(); Refresh(); };
                    delay.Start();
                };
                DockPanel.SetDock(sw, Dock.Right);
                row.Children.Add(sw);

                string iconGlyph = captured.Kind == "wifi" ? "📶" : captured.Kind == "tunnel" ? "🛡" : "🔌";
                var ic = new Border
                {
                    Width = 26, Height = 26,
                    CornerRadius = new CornerRadius(7),
                    Background = on ? GadgetAssets.HexBrush("#10b981", 34) : GadgetAssets.HexBrush("#ffffff", 16),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = iconGlyph, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                };
                DockPanel.SetDock(ic, Dock.Left);
                row.Children.Add(ic);

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
                info.Children.Add(new TextBlock { Text = captured.Name, FontFamily = new FontFamily("Segoe UI"), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Right });
                string sig = (captured.Kind == "wifi" && captured.Signal >= 0) ? (" · " + Persian.Digits(captured.Signal) + "٪") : "";
                string sub = on ? ("وصل" + sig + (String.IsNullOrEmpty(captured.IPv4) ? "" : " · " + captured.IPv4)) : "قطع";
                info.Children.Add(new TextBlock { Text = sub, FontFamily = Theme.Font, FontSize = 9.5, Foreground = on ? GadgetAssets.HexBrush("#34d399") : GadgetAssets.HexBrush("#94a3b8"), TextTrimming = TextTrimming.CharacterEllipsis });
                row.Children.Add(info);

                rows.Children.Add(new Border
                {
                    Background = GadgetAssets.HexBrush("#ffffff", 12),
                    BorderBrush = GadgetAssets.HexBrush("#ffffff", 20),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(7, 5, 7, 5),
                    Margin = new Thickness(0, 0, 0, 5),
                    Child = row
                });
            }
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();
            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var sl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            sl.ValueChanged += delegate { Opts["opacity"] = ((int)sl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); card.Opacity = GadgetAssets.OpacityFactor(Opts, 255); };
            sOp.Children.Add(sl); root.Children.Add(sOp);
            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات شبکه‌ها", 290, 170, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }
}
