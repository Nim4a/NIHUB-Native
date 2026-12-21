using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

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
                if (current is ButtonBase || current is TextBoxBase || current is ScrollBar || current is Thumb) return false;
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

    public sealed class MonitorWidget : NativeWidget
    {
        readonly NativeSystem system = new NativeSystem();
        TextBlock cpuValue;
        TextBlock ramValue;
        Border cpuFill;
        Border ramFill;
        Border cpuTrack;
        Border ramTrack;

        public override string Id { get { return "nimonitor"; } }
        public override string Title { get { return "مانیتور سیستم"; } }
        protected override Size BaseSize { get { return new Size(264, 132); } }
        protected override int DefaultRow { get { return 2; } }

        public MonitorWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            cpuValue = Theme.Label("—", 13, Theme.Text, true);
            ramValue = Theme.Label("—", 13, Theme.Text, true);
            cpuTrack = Track(); cpuFill = Fill(Theme.Good);
            ramTrack = Track(); ramFill = Fill(Theme.Accent2);
            var cpuBar = Layer(cpuTrack, cpuFill);
            var ramBar = Layer(ramTrack, ramFill);
            var stack = new StackPanel();
            stack.Children.Add(Row("پردازنده", cpuValue, cpuBar));
            var gap = new Border { Height = 10 };
            stack.Children.Add(gap);
            stack.Children.Add(Row("حافظه", ramValue, ramBar));
            cpuTrack.SizeChanged += delegate { Paint(); };
            ramTrack.SizeChanged += delegate { Paint(); };
            Sample();
            WhileVisible(TimeSpan.FromSeconds(2), Sample);
            return stack;
        }

        static Border Track()
        {
            return new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)), ClipToBounds = true };
        }

        static Border Fill(Brush brush)
        {
            return new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = brush, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        }

        static UIElement Layer(Border track, Border fill)
        {
            var grid = new Grid();
            grid.Children.Add(track);
            Grid.SetZIndex(fill, 1);
            grid.Children.Add(fill);
            fill.HorizontalAlignment = HorizontalAlignment.Left;
            return grid;
        }

        static UIElement Row(string label, TextBlock value, UIElement bar)
        {
            var stack = new StackPanel();
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = Theme.Label(label, 12, Theme.Muted, false);
            Grid.SetColumn(name, 0); head.Children.Add(name);
            Grid.SetColumn(value, 1); head.Children.Add(value);
            stack.Children.Add(head);
            var wrapper = new Border { Margin = new Thickness(0, 5, 0, 0), Child = bar };
            stack.Children.Add(wrapper);
            return stack;
        }

        void Sample()
        {
            MachineSample sample = system.Sample();
            if (sample.MemoryReady)
            {
                ramValue.Text = Persian.Digits(Math.Round(sample.RamPercent)) + "٪ · " + Persian.Digits(sample.RamUsedGiB.ToString("0.0", CultureInfo.InvariantCulture)) + " از " + Persian.Digits(sample.RamTotalGiB.ToString("0", CultureInfo.InvariantCulture)) + " گیگ";
                Paint(ramTrack, ramFill, sample.RamPercent / 100.0);
            }
            else ramValue.Text = "در دسترس نیست";
            if (sample.CpuReady)
            {
                cpuValue.Text = Persian.Digits(Math.Round(sample.CpuPercent)) + "٪";
                Paint(cpuTrack, cpuFill, sample.CpuPercent / 100.0);
            }
            else cpuValue.Text = "…";
        }

        void Paint() { Sample(); }

        static void Paint(Border track, Border fill, double ratio)
        {
            double width = track.ActualWidth <= 0 ? 0 : Math.Max(0, Math.Min(1, ratio)) * track.ActualWidth;
            fill.Width = width;
        }
    }

    public sealed class NotesWidget : NativeWidget
    {
        TextBox editor;
        TextBlock counter;
        Button prevButton;
        Button nextButton;
        Button removeButton;
        bool loading;

        public override string Id { get { return "notes"; } }
        public override string Title { get { return "یادداشت"; } }
        public override string Category { get { return "tools"; } }
        protected override Size BaseSize { get { return new Size(286, 232); } }
        protected override int DefaultRow { get { return 3; } }

        public NotesWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            editor = new TextBox
            {
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Theme.Text,
                CaretBrush = Theme.Accent2,
                SelectionBrush = Theme.Accent,
                FontFamily = Theme.Font,
                FontSize = Store.Data.NoteFontSize,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                FlowDirection = FlowDirection.RightToLeft,
                TextAlignment = TextAlignment.Right,
                Padding = new Thickness(0)
            };
            editor.TextChanged += OnTextChanged;

            counter = Theme.Label("", 11, Theme.Muted, false);
            counter.VerticalAlignment = VerticalAlignment.Center;
            counter.HorizontalAlignment = HorizontalAlignment.Center;

            removeButton = Theme.IconButton("−", "حذف این صفحه", 24, delegate { RemovePage(); });
            prevButton = Theme.IconButton("›", "صفحه قبل", 24, delegate { Navigate(-1); });
            nextButton = Theme.IconButton("‹", "صفحه بعد", 24, delegate { Navigate(1); });
            var addButton = Theme.IconButton("+", "صفحه تازه", 24, delegate { AddPage(); });

            var footer = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(addButton, 0); footer.Children.Add(addButton);
            Grid.SetColumn(removeButton, 1); footer.Children.Add(removeButton);
            Grid.SetColumn(counter, 2); footer.Children.Add(counter);
            Grid.SetColumn(prevButton, 3); footer.Children.Add(prevButton);
            Grid.SetColumn(nextButton, 4); footer.Children.Add(nextButton);

            var separator = new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(0, 6, 0, 0) };
            var host = new DockPanel { LastChildFill = true };
            var footerHost = new StackPanel();
            footerHost.Children.Add(separator);
            footerHost.Children.Add(footer);
            DockPanel.SetDock(footerHost, Dock.Bottom);
            host.Children.Add(footerHost);
            host.Children.Add(editor);
            LoadPage();
            return host;
        }

        void OnTextChanged(object sender, TextChangedEventArgs e)
        {
            if (loading) return;
            Store.Data.CurrentNote = editor.Text;
            RefreshFooter();
            ScheduleSave();
        }

        void LoadPage()
        {
            loading = true;
            editor.Text = Store.Data.CurrentNote;
            loading = false;
            RefreshFooter();
        }

        void RefreshFooter()
        {
            NativeSettings data = Store.Data;
            counter.Text = "صفحهٔ " + Persian.Digits(data.PageIndex + 1) + " از " + Persian.Digits(data.Pages.Count);
            prevButton.IsEnabled = data.PageIndex > 0;
            nextButton.IsEnabled = data.PageIndex < data.Pages.Count - 1;
            removeButton.IsEnabled = data.Pages.Count > 1 || data.CurrentNote.Length > 0;
        }

        void Navigate(int direction)
        {
            if (!Store.Data.MovePage(direction)) return;
            LoadPage();
            ScheduleSave();
        }

        void AddPage()
        {
            Store.Data.CurrentNote = editor.Text;
            Store.Data.AddPage();
            LoadPage();
            editor.Focus();
            ScheduleSave();
        }

        void RemovePage()
        {
            Store.Data.CurrentNote = editor.Text;
            if (editor.Text.Length > 0 && MessageBox.Show(this, "متن این صفحه حذف شود؟", "یادداشت", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            Store.Data.RemoveCurrentPage();
            LoadPage();
            ScheduleSave();
        }

        public void ApplyFontSize(int size)
        {
            Store.Data.NoteFontSize = size;
            if (editor != null) editor.FontSize = size;
        }
    }

    public sealed class NetworkWidget : NativeWidget
    {
        TextBlock host;
        TextBlock addresses;

        public override string Id { get { return "network"; } }
        public override string Title { get { return "شبکه"; } }
        protected override Size BaseSize { get { return new Size(268, 118); } }
        protected override int DefaultRow { get { return 4; } }

        public NetworkWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            host = Theme.Label("", 13, Theme.Text, true);
            addresses = Theme.Label("", 12, Theme.Muted, false);
            addresses.TextWrapping = TextWrapping.Wrap;
            addresses.Margin = new Thickness(0, 6, 0, 0);
            var stack = new StackPanel();
            stack.Children.Add(host);
            stack.Children.Add(addresses);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(15), Refresh);
            return stack;
        }

        void Refresh()
        {
            host.Text = Dns.GetHostName();
            var lines = new List<string>();
            try
            {
                foreach (IPAddress address in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (address.AddressFamily == AddressFamily.InterNetwork) lines.Add(address.ToString());
            }
            catch (SocketException) { }
            if (lines.Count == 0) lines.Add("آدرس IPv4 یافت نشد");
            addresses.Text = string.Join("  ·  ", lines.ToArray());
        }
    }

    public sealed class DiskWidget : NativeWidget
    {
        StackPanel list;

        public override string Id { get { return "disk"; } }
        public override string Title { get { return "فضای دیسک"; } }
        protected override Size BaseSize { get { return new Size(268, 148); } }
        protected override int DefaultRow { get { return 5; } }

        public DiskWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            list = new StackPanel();
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(30), Refresh);
            return list;
        }

        void Refresh()
        {
            list.Children.Clear();
            int shown = 0;
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (shown >= 3) break;
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                double total = drive.TotalSize / 1073741824.0;
                double free = drive.TotalFreeSpace / 1073741824.0;
                if (total < 1) continue;
                var head = new Grid();
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var name = Theme.Label(drive.Name.TrimEnd('\\') + " · " + drive.DriveFormat, 12, Theme.Muted, false);
                var value = Theme.Label(Persian.Digits(free.ToString("0", CultureInfo.InvariantCulture)) + " آزاد از " + Persian.Digits(total.ToString("0", CultureInfo.InvariantCulture)) + " گیگ", 12, Theme.Text, true);
                Grid.SetColumn(name, 0); head.Children.Add(name);
                Grid.SetColumn(value, 1); head.Children.Add(value);
                var bar = Theme.Bar(free / total, free / total < 0.12 ? Theme.BadColor : Theme.GoodColor, 6);
                var block = new StackPanel { Margin = new Thickness(0, shown == 0 ? 0 : 10, 0, 0) };
                block.Children.Add(head);
                var wrapper = new Border { Margin = new Thickness(0, 5, 0, 0), Child = bar };
                block.Children.Add(wrapper);
                list.Children.Add(block);
                shown++;
            }
            if (shown == 0) list.Children.Add(Theme.Label("دیسک ثابتی یافت نشد", 12, Theme.Muted, false));
        }
    }
}