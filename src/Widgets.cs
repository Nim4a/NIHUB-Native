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
        bool applyingGlobalFont;
        bool fontSyncQueued;

        public static readonly DependencyProperty BaseFontSizeProperty = DependencyProperty.RegisterAttached(
            "BaseFontSize", typeof(double), typeof(NativeWidget), new PropertyMetadata(double.NaN));
        static readonly DependencyProperty BaseLineHeightProperty = DependencyProperty.RegisterAttached(
            "BaseLineHeight", typeof(double), typeof(NativeWidget), new PropertyMetadata(double.NaN));
        static readonly DependencyProperty AppliedFontScaleProperty = DependencyProperty.RegisterAttached(
            "AppliedFontScale", typeof(double), typeof(NativeWidget), new PropertyMetadata(1.0));

        protected double GlobalFontFactor
        {
            get { return Store != null && Store.Data != null ? Math.Max(0.75, Math.Min(1.60, Store.Data.WidgetFontScale / 100.0)) : 1.0; }
        }

        public static void SetBaseFontSize(DependencyObject obj, double size)
        {
            if (obj == null) return;
            obj.SetValue(BaseFontSizeProperty, size);
            obj.SetValue(AppliedFontScaleProperty, 1.0);
        }

        public void ApplyGlobalFontScale()
        {
            if (applyingGlobalFont || Content == null) return;
            double factor = GlobalFontFactor;
            applyingGlobalFont = true;
            bool changed = false;
            try
            {
                var visited = new HashSet<DependencyObject>();
                changed = ApplyFontScaleTree(Content as DependencyObject, factor, visited);
            }
            finally { applyingGlobalFont = false; }
            if (changed) OnGlobalFontScaleChanged();
        }

        protected virtual void OnGlobalFontScaleChanged() { }

        static bool ScaleSingleFont(DependencyObject node, double factor, Func<double> getter, Action<double> setter)
        {
            double baseFs = (double)node.GetValue(BaseFontSizeProperty);
            if (double.IsNaN(baseFs))
            {
                baseFs = getter();
                if (double.IsNaN(baseFs) || baseFs <= 0) return false;
                node.SetValue(BaseFontSizeProperty, baseFs);
            }
            double applied = (double)node.GetValue(AppliedFontScaleProperty);
            if (Math.Abs(applied - factor) < 0.001) return false;
            setter(Math.Max(6.0, Math.Round(baseFs * factor, 2)));
            node.SetValue(AppliedFontScaleProperty, factor);
            return true;
        }

        static bool ApplyFontScaleTree(DependencyObject node, double factor, HashSet<DependencyObject> visited)
        {
            if (node == null || !visited.Add(node)) return false;
            bool changed = false;

            var tb = node as TextBlock;
            if (tb != null)
            {
                if (!double.IsNaN(tb.LineHeight))
                {
                    double baseLh = (double)tb.GetValue(BaseLineHeightProperty);
                    if (double.IsNaN(baseLh))
                    {
                        baseLh = tb.LineHeight;
                        tb.SetValue(BaseLineHeightProperty, baseLh);
                    }
                    double appliedLh = (double)tb.GetValue(AppliedFontScaleProperty);
                    if (Math.Abs(appliedLh - factor) >= 0.001)
                        tb.LineHeight = Math.Max(8.0, Math.Round(baseLh * factor, 2));
                }
                if (ScaleSingleFont(tb, factor, delegate { return tb.FontSize; }, delegate(double v) { tb.FontSize = v; }))
                    changed = true;
                foreach (var inl in tb.Inlines)
                {
                    var run = inl as System.Windows.Documents.Run;
                    if (run != null)
                    {
                        var src = DependencyPropertyHelper.GetValueSource(run, System.Windows.Documents.TextElement.FontSizeProperty);
                        if (src.BaseValueSource != BaseValueSource.Inherited)
                        {
                            if (ScaleSingleFont(run, factor, delegate { return run.FontSize; }, delegate(double v) { run.FontSize = v; }))
                                changed = true;
                        }
                    }
                }
            }
            else if (node is TextBoxBase)
            {
                var ctrl = (Control)node;
                if (ScaleSingleFont(ctrl, factor, delegate { return ctrl.FontSize; }, delegate(double v) { ctrl.FontSize = v; }))
                    changed = true;
            }
            else if (node is ContentControl)
            {
                var cc = (ContentControl)node;
                if (cc.Content is string)
                {
                    if (ScaleSingleFont(cc, factor, delegate { return cc.FontSize; }, delegate(double v) { cc.FontSize = v; }))
                        changed = true;
                }
            }

            if (node is Visual || node is System.Windows.Media.Media3D.Visual3D)
            {
                int vc = VisualTreeHelper.GetChildrenCount(node);
                for (int i = 0; i < vc; i++)
                    if (ApplyFontScaleTree(VisualTreeHelper.GetChild(node, i), factor, visited))
                        changed = true;
            }
            foreach (object child in LogicalTreeHelper.GetChildren(node))
            {
                var d = child as DependencyObject;
                if (d != null && ApplyFontScaleTree(d, factor, visited))
                    changed = true;
            }
            return changed;
        }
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
        public void OpenSettings()
        {
            // Every settings dialog gets the shared "Size" slider (see GadgetAssets.AppendSizeSection).
            GadgetAssets.SizeSettingsTarget = this;
            try { OpenSettingsCore(); }
            finally { GadgetAssets.SizeSettingsTarget = null; }
        }

        protected virtual void OpenSettingsCore() { }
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
            ApplyGlobalFontScale();
            ApplyScale();
            ApplyBounds();
            Topmost = Position.Pinned;
            MouseLeftButtonDown += OnDragStart;
            ContextMenu = BuildMenu();
            LayoutUpdated += delegate
            {
                if (Math.Abs(GlobalFontFactor - 1.0) > 0.001 && !applyingGlobalFont && !fontSyncQueued)
                {
                    fontSyncQueued = true;
                    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
                    {
                        fontSyncQueued = false;
                        ApplyGlobalFontScale();
                    }));
                }
            };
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

        protected virtual void ApplyScale()
        {
            double scale = Position.Scale <= 0 ? 1.0 : Position.Scale;
            var content = Content as FrameworkElement;
            if (content != null)
                content.LayoutTransform = Math.Abs(scale - 1.0) < 0.001 ? Transform.Identity : (Transform)new ScaleTransform(scale, scale);
            Width = Math.Round(BaseSize.Width * scale);
            Height = Math.Round(BaseSize.Height * scale);
        }

        void ApplyBounds()
        {
            // NetworkWidget uses SizeToContent.Height, so Height can be NaN: fall back to the real height.
            double winH = double.IsNaN(Height) || Height <= 0 ? (ActualHeight > 0 ? ActualHeight : PreferredSize.Height) : Height;
            double dpi = GadgetAssets.SystemDpiScale();
            Rect area = SystemParameters.WorkArea;
            double x = Position.X;
            double y = Position.Y;
            bool saved = x != 0 || y != 0;
            if (saved)
            {
                bool matched = false;
                Rect unionArea = Rect.Empty;
                foreach (var screen in System.Windows.Forms.Screen.AllScreens)
                {
                    var b = screen.WorkingArea;
                    var dipRect = new Rect(b.X / dpi, b.Y / dpi, b.Width / dpi, b.Height / dpi);
                    unionArea.Union(dipRect);
                    if (dipRect.Contains(new Point(x + Width / 2.0, y + winH / 2.0)))
                    {
                        area = dipRect;
                        matched = true;
                        break;
                    }
                }
                if (!matched && !unionArea.IsEmpty)
                {
                    // Saved coordinates were outside all monitors (e.g. legacy physical pixels or removed monitor):
                    // pick nearest monitor in DIPs and clamp cleanly inside its working area.
                    Rect best = area;
                    double bestDist = double.MaxValue;
                    double cx = x + Width / 2.0, cy = y + winH / 2.0;
                    foreach (var screen in System.Windows.Forms.Screen.AllScreens)
                    {
                        var b = screen.WorkingArea;
                        var dipRect = new Rect(b.X / dpi, b.Y / dpi, b.Width / dpi, b.Height / dpi);
                        double nx = Math.Max(dipRect.Left, Math.Min(cx, dipRect.Right));
                        double ny = Math.Max(dipRect.Top, Math.Min(cy, dipRect.Bottom));
                        double d = (cx - nx) * (cx - nx) + (cy - ny) * (cy - ny);
                        if (d < bestDist) { bestDist = d; best = dipRect; }
                    }
                    area = best;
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
            Left = Math.Round(Math.Max(area.Left + 4, Math.Min(x, Math.Max(area.Left + 4, area.Right - Width - 4))));
            Top = Math.Round(Math.Max(area.Top + 4, Math.Min(y, Math.Max(area.Top + 4, area.Bottom - winH - 4))));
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

        internal static bool IsDragSurface(DependencyObject source)
        {
            DependencyObject current = source;
            while (current != null)
            {
                if (current is ButtonBase || current is TextBoxBase || current is ScrollBar || current is Thumb || current is Slider) return false;
                var fe = current as FrameworkElement;
                if (fe != null && fe.Cursor == Cursors.Hand) return false;
                if (current is Visual || current is System.Windows.Media.Media3D.Visual3D)
                    current = VisualTreeHelper.GetParent(current);
                else
                    current = LogicalTreeHelper.GetParent(current);
            }
            return true;
        }

        ContextMenu BuildMenu()
        {
            var menu = new ContextMenu { FlowDirection = L10n.Flow, FontFamily = L10n.UiFont };
            if (HasSettings)
            {
                menu.Items.Add(Item(L10n.T("تنظیمات ویجت…", "Widget Settings…"), OpenSettings));
                menu.Items.Add(new Separator());
            }
            int before = menu.Items.Count;
            PopulateContextMenu(menu);
            if (menu.Items.Count > before) menu.Items.Add(new Separator());
            menu.Items.Add(Item(L10n.T("بزرگ‌تر", "Larger"), delegate
            {
                Position.Scale = Math.Min(2.2, Position.Scale + 0.1);
                ApplyScale(); ScheduleSave(); NativeApp.NotifyWidgetChanged(this);
            }));
            menu.Items.Add(Item(L10n.T("کوچک‌تر", "Smaller"), delegate
            {
                Position.Scale = Math.Max(0.5, Position.Scale - 0.1);
                ApplyScale(); ScheduleSave(); NativeApp.NotifyWidgetChanged(this);
            }));
            menu.Items.Add(Item(L10n.T("اندازهٔ پیش‌فرض (۱۰۰٪)", "Default Size (100%)"), delegate
            {
                Position.Scale = 1.0;
                ApplyScale(); ScheduleSave(); NativeApp.NotifyWidgetChanged(this);
            }));
            menu.Items.Add(new Separator());
            var pin = Item(Position.Pinned ? L10n.T("آزاد کردن", "Unpin") : L10n.T("سنجاق به بالا", "Pin Always on Top"), null);
            pin.Click += delegate
            {
                Position.Pinned = !Position.Pinned;
                Topmost = Position.Pinned;
                pin.Header = Position.Pinned ? L10n.T("آزاد کردن", "Unpin") : L10n.T("سنجاق به بالا", "Pin Always on Top");
                ScheduleSave();
                NativeApp.NotifyWidgetChanged(this);
            };
            menu.Items.Add(pin);
            menu.Items.Add(Item(L10n.T("بستن این ویجت", "Close This Widget"), CloseWidget));
            menu.Items.Add(new Separator());
            menu.Items.Add(Item(L10n.T("باز کردن پنل NiHUB", "Open NiHUB Manager"), delegate { NativeApp.ShowManager(); }));
            return menu;
        }

        public virtual void RefreshLocalization()
        {
            ContextMenu = BuildMenu();
        }

        public void CloseWidget()
        {
            Hide();
            Enabled = false;
            SavePositionNow();
            try { Store.Save(); } catch (Exception) { }
            NativeApp.NotifyWidgetChanged(this);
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
            ApplyScale();
            ApplyBounds();
            if (!IsVisible) Show();
            Position.Visible = true;
        }
    }

    public sealed class ClockWidget : NativeWidget
    {
        TextBlock time;
        TextBlock date;
        StackPanel bodyStack;
        Window settingsWin;
        int lastTickSec = -1;

        public override string Id { get { return "clock"; } }
        public override string Title { get { return "ساعت"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override Size BaseSize { get { return new Size(248, 104); } }
        protected override int DefaultRow { get { return 0; } }

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        bool ShowDate { get { return GadgetAssets.Opt(Opts, "date", "1") != "0"; } }

        public ClockWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            time = Theme.Label("", 40, Theme.Text, true);
            time.FontFamily = Theme.Font;
            time.HorizontalAlignment = HorizontalAlignment.Center;
            date = Theme.Label("", 13, Theme.Muted, false);
            date.HorizontalAlignment = HorizontalAlignment.Center;
            date.Margin = new Thickness(0, 2, 0, 0);
            bodyStack = new StackPanel { FlowDirection = FlowDirection.RightToLeft };
            bodyStack.Children.Add(time);
            bodyStack.Children.Add(date);
            ApplySkin();
            Refresh(DateTime.Now, true);
            WhileVisible(TimeSpan.FromMilliseconds(500), delegate { Refresh(DateTime.Now, false); });
            return bodyStack;
        }

        void ApplySkin()
        {
            if (bodyStack == null) return;
            date.Visibility = ShowDate ? Visibility.Visible : Visibility.Collapsed;
            Opacity = GadgetAssets.OpacityFactor(Opts, 255);
        }

        void Refresh(DateTime now, bool force)
        {
            if (!force && now.Second == lastTickSec) return;
            lastTickSec = now.Second;
            time.Text = Persian.Clock(now, Store.Data.ShowSeconds);
            date.Text = Persian.Date(now);
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات ساعت", 310, 280, delegate(StackPanel root, Action rebuild)
            {
                var sOpt = GadgetAssets.SettingsSection("نمایش");
                sOpt.Children.Add(GadgetAssets.SettingsToggle("نمایش ثانیه", Store.Data.ShowSeconds, delegate(bool v)
                {
                    Store.Data.ShowSeconds = v; ScheduleSave(); Refresh(DateTime.Now, true);
                }));
                sOpt.Children.Add(GadgetAssets.SettingsToggle("نمایش تاریخ شمسی", ShowDate, delegate(bool v)
                {
                    Opts["date"] = v ? "1" : "0"; ScheduleSave(); ApplySkin();
                }));
                root.Children.Add(sOpt);

                var sVis = GadgetAssets.SettingsSection("ظاهر");
                sVis.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), "", delegate(int v)
                {
                    Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin();
                }));
                root.Children.Add(sVis);
            });
        }
    }

    public sealed class CalendarWidget : NativeWidget
    {
        TextBlock title;
        UniformGrid days;
        DateTime cursor = DateTime.Now;
        Window settingsWin;

        public override string Id { get { return "calendar"; } }
        public override string Title { get { return "تقویم"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override Size BaseSize { get { return new Size(268, 262); } }
        protected override int DefaultRow { get { return 1; } }

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }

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
            Opacity = GadgetAssets.OpacityFactor(Opts, 255);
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

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات تقویم", 300, 240, delegate(StackPanel root, Action rebuild)
            {
                var sAct = GadgetAssets.SettingsSection("ماه جاری");
                sAct.Children.Add(GadgetAssets.SettingsPill("بازگشت به امروز", true, delegate { cursor = DateTime.Now; BuildMonth(); }));
                root.Children.Add(sAct);

                var sVis = GadgetAssets.SettingsSection("ظاهر");
                sVis.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), "", delegate(int v)
                {
                    Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); Opacity = GadgetAssets.OpacityFactor(Opts, 255);
                }));
                root.Children.Add(sVis);
            });
        }
    }

    public sealed class DiskWidget : NativeWidget
    {
        Border shell;
        TextBlock titleLbl;
        StackPanel rows;
        Window settingsWin;
        readonly int[] busyGate = new int[1];
        double dynamicHeight = 258;

        public override string Id { get { return "disks"; } }
        public override string Title { get { return "فضای دیسک"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(276, dynamicHeight); } }
        protected override int DefaultRow { get { return 5; } }
        protected override bool InitiallyVisible { get { return false; } }

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        bool ShowRemovable { get { return GadgetAssets.Opt(Opts, "removable", "1") != "0"; } }
        string DiskTheme { get { return GadgetAssets.Opt(Opts, "theme", "light"); } }

        public DiskWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel();
            titleLbl = new TextBlock
            {
                Text = L10n.T("فضای دیسک", "Disk Space"),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                FontFamily = L10n.UiFont
            };
            stack.Children.Add(titleLbl);
            rows = new StackPanel { Margin = new Thickness(0, 9, 0, 0) };
            stack.Children.Add(rows);

            shell = new Border
            {
                Width = 276,
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 12, 14, 14),
                ClipToBounds = true,
                Child = stack
            };
            ApplySkin();

            // Fast initial populate so height matches actual drives immediately (never cut off!)
            ApplyDrives(ReadDrivesSync(ShowRemovable));
            WhileVisible(TimeSpan.FromSeconds(15), Refresh);
            return shell;
        }

        void ApplySkin()
        {
            if (shell == null) return;
            bool dark = DiskTheme == "dark";
            byte op = (byte)GadgetAssets.OptInt(Opts, "opacity", 248, 80, 255);
            shell.Background = new SolidColorBrush(dark ? Color.FromArgb(op, 24, 23, 21) : Color.FromArgb(op, 252, 251, 248));
            shell.BorderBrush = dark ? GadgetAssets.HexBrush("#FFFFFF", 28) : GadgetAssets.HexBrush("#1C1917", 24);
            shell.FlowDirection = L10n.Flow;
            if (titleLbl != null)
            {
                titleLbl.Text = L10n.T("فضای دیسک", "Disk Space");
                titleLbl.FontFamily = L10n.UiFont;
                titleLbl.Foreground = GadgetAssets.HexBrush(dark ? "#F5F3EE" : "#1C1917");
            }
            GadgetAssets.SetRoundClip(shell, 14);
        }

        public override void RefreshLocalization()
        {
            base.RefreshLocalization();
            ApplySkin();
            Refresh();
        }

        static List<Tuple<string, double, double, double>> ReadDrivesSync(bool incRem)
        {
            var list = new List<Tuple<string, double, double, double>>();
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady) continue;
                    if (d.DriveType != DriveType.Fixed && !(incRem && d.DriveType == DriveType.Removable)) continue;
                    double total = d.TotalSize / 1073741824.0;
                    double free = d.AvailableFreeSpace / 1073741824.0;
                    double pct = total > 0 ? Math.Max(0, Math.Min(100, Math.Round((total - free) / total * 100.0))) : 0;
                    list.Add(Tuple.Create(d.Name.TrimEnd('\\'), free, total, pct));
                }
                catch { }
            }
            return list;
        }

        void Refresh()
        {
            bool incRem = ShowRemovable;
            GadgetAssets.RunBgGate(busyGate, delegate { return ReadDrivesSync(incRem); }, ApplyDrives, Dispatcher);
        }

        void ApplyDrives(List<Tuple<string, double, double, double>> list)
        {
            if (rows == null || list == null) return;
            bool dark = DiskTheme == "dark";
            var ink = GadgetAssets.HexBrush(dark ? "#F5F3EE" : "#1C1917");
            var muted = GadgetAssets.HexBrush(dark ? "#A8A29E" : "#57534E");
            var trackBg = dark ? GadgetAssets.HexBrush("#FFFFFF", 28) : GadgetAssets.HexBrush("#1C1917", 20);

            rows.Children.Clear();
            int count = list.Count;
            for (int i = 0; i < count; i++)
            {
                var item = list[i];
                string name = item.Item1;
                double free = item.Item2;
                double pct = item.Item4;

                var line = new StackPanel { Margin = new Thickness(0, 0, 0, i == count - 1 ? 0 : 9) };
                var top = new DockPanel();
                string freeText = L10n.IsEn
                    ? string.Format(CultureInfo.InvariantCulture, "{0:0.0} GB free", free)
                    : string.Format(CultureInfo.InvariantCulture, "{0:0.0} GB آزاد", free);
                var freeLbl = new TextBlock { Text = freeText, FontSize = 10.5, Foreground = muted, FontFamily = L10n.UiFont, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(freeLbl, Dock.Left);
                top.Children.Add(freeLbl);

                string driveText = name + "  ·  " + L10n.Num((int)pct) + (L10n.IsEn ? "%" : "٪");
                top.Children.Add(new TextBlock { Text = driveText, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = ink, FontFamily = L10n.UiFont });
                line.Children.Add(top);

                // Star-grid progress bar — NEVER overflows track bounds even at 100%!
                var barGrid = new Grid { Height = 6, FlowDirection = FlowDirection.LeftToRight };
                double fillStar = Math.Max(2.0, pct);
                double remStar = Math.Max(0.0, 100.0 - fillStar);
                barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(fillStar, GridUnitType.Star) });
                barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(remStar, GridUnitType.Star) });
                var fillBar = new Border
                {
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    Background = pct >= 90 ? GadgetAssets.HexBrush("#DC2626") : pct >= 75 ? GadgetAssets.HexBrush("#D97706") : GadgetAssets.HexBrush("#0D9488")
                };
                Grid.SetColumn(fillBar, 0);
                barGrid.Children.Add(fillBar);

                var track = new Border
                {
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    Background = trackBg,
                    Margin = new Thickness(0, 4, 0, 0),
                    ClipToBounds = true,
                    Child = barGrid
                };
                line.Children.Add(track);
                rows.Children.Add(line);
            }

            // Dynamic height: header(22) + rowsTop(9) + padding(26) + N*36 (with generous breathing room so NOTHING cuts off!)
            double needed = Math.Max(110, 62 + Math.Max(1, count) * 37);
            if (Math.Abs(needed - dynamicHeight) > 0.5)
            {
                dynamicHeight = needed;
                shell.Height = dynamicHeight;
                ApplyScale();
            }
            else
            {
                shell.Height = dynamicHeight;
            }
            GadgetAssets.SetRoundClip(shell, 14);
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, L10n.T("تنظیمات فضای دیسک", "Disk Space Settings"), 310, 290, delegate(StackPanel root, Action rebuild)
            {
                var sTh = GadgetAssets.SettingsSection(L10n.T("پوسته", "Theme"));
                var wTh = new WrapPanel();
                wTh.Children.Add(GadgetAssets.SettingsPill(L10n.T("روشن", "Light"), DiskTheme != "dark", delegate { Opts["theme"] = "light"; ScheduleSave(); ApplySkin(); Refresh(); rebuild(); }));
                wTh.Children.Add(GadgetAssets.SettingsPill(L10n.T("تیره", "Dark"), DiskTheme == "dark", delegate { Opts["theme"] = "dark"; ScheduleSave(); ApplySkin(); Refresh(); rebuild(); }));
                sTh.Children.Add(wTh);
                root.Children.Add(sTh);

                var sOpt = GadgetAssets.SettingsSection(L10n.T("نمایش", "Display"));
                sOpt.Children.Add(GadgetAssets.SettingsToggle(L10n.T("نمایش درایوهای جداشدنی (فلش / USB)", "Show removable drives (USB)"), ShowRemovable, delegate(bool v)
                {
                    Opts["removable"] = v ? "1" : "0"; ScheduleSave(); Refresh();
                }));
                root.Children.Add(sOpt);

                var sVis = GadgetAssets.SettingsSection(L10n.T("ظاهر", "Appearance"));
                sVis.Children.Add(GadgetAssets.SettingsSlider(L10n.T("شفافیت", "Opacity"), 80, 255, GadgetAssets.OptInt(Opts, "opacity", 248, 80, 255), "", delegate(int v)
                {
                    Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin();
                }));
                root.Children.Add(sVis);
            });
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
        protected override Size BaseSize { get { return new Size(dynamicWidth, dynamicHeight); } }
        protected override int DefaultRow { get { return 2; } }

        readonly NativeSystem system = new NativeSystem();
        Border card, cpuFill, ramFill, gpuFill;
        Border cpuMod, ramMod, gpuMod, netMod, tempMod;
        TextBlock tempCpuVal, tempGpuVal, tempBoardVal, tempCpuCap, tempGpuCap, tempBoardCap;
        TempSensor tempSensor;
        double dynamicWidth = 275;
        double dynamicHeight = 224;
        double InnerBarWidth { get { return Math.Max(180.0, dynamicWidth - 43.0); } }
        TextBlock hdrTitle, hdrHost, cpuVal, ramVal, ramSub, gpuVal, netRxTxt, netTxTxt;
        UniformGrid coreGrid;
        readonly List<Border> coreBars = new List<Border>();
        Canvas sparkCanvas;
        Polyline sparkLine;
        Polygon sparkArea;
        readonly double[] rxHist = new double[28];
        int rxIdx;
        Window settingsWin;
        DispatcherTimer sampleTimer;
        readonly int[] sampleGate = new int[1];
        static readonly Brush B_Cyan = GadgetAssets.HexBrush("#06b6d4");
        static readonly Brush B_Emerald = GadgetAssets.HexBrush("#10b981");
        static readonly Brush B_Amber = GadgetAssets.HexBrush("#f59e0b");
        static readonly Brush B_Rose = GadgetAssets.HexBrush("#f43f5e");
        static readonly Brush B_Red = GadgetAssets.HexBrush("#ef4444");
        static readonly Brush B_Sky = GadgetAssets.HexBrush("#0ea5e9");

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "light"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "accent", "status"); } }
        bool ModCpu { get { return GadgetAssets.Opt(Opts, "mod_cpu", "1") != "0"; } }
        bool ModRam { get { return GadgetAssets.Opt(Opts, "mod_ram", "1") != "0"; } }
        bool ModGpu { get { return GadgetAssets.Opt(Opts, "mod_gpu", "0") == "1"; } }
        bool ModNet { get { return GadgetAssets.Opt(Opts, "mod_net", "1") != "0"; } }
        bool ModTemp { get { return GadgetAssets.Opt(Opts, "mod_temp", "1") != "0"; } }
        bool PerCore { get { return GadgetAssets.Opt(Opts, "percore", "1") != "0"; } }
        bool ShowHost { get { return GadgetAssets.Opt(Opts, "host", "1") != "0"; } }
        int IntervalSec { get { return GadgetAssets.OptInt(Opts, "interval", 1, 1, 5); } }
        string NetUnit { get { return GadgetAssets.Opt(Opts, "net_unit", "auto"); } }
        int CardRad { get { return GadgetAssets.OptInt(Opts, "rad", 14, 0, 22); } }
        // value/reading typography scale (percent): the non-title texts (numbers, sub-labels, rates,
        // temperatures) grow by this factor; titles and captions keep their size.
        int ValueScalePct { get { return GadgetAssets.OptInt(Opts, "vscale", 130, 100, 160); } }
        readonly List<TextBlock> valueTexts = new List<TextBlock>();
        readonly List<double> valueBaseSizes = new List<double>();
        const double MetricValBase = 11.5;
        const double MetricSubBase = 9.5;
        const double NetRateBase = 10.0;
        const double TempValBase = 12.5;

        void RegisterValueText(TextBlock tb, double baseSize)
        {
            if (tb == null) return;
            valueTexts.Add(tb);
            valueBaseSizes.Add(baseSize);
        }

        /// <summary>
        /// Applies the value scale to every reading text, registers the scaled size as that
        /// element's BaseFontSize (so the global widget font factor still stacks on top) and
        /// re-fits the card height.
        /// </summary>
        internal void ApplyValueTypography()
        {
            double k = ValueScalePct / 100.0;
            for (int i = 0; i < valueTexts.Count; i++)
            {
                TextBlock tb = valueTexts[i];
                double fs = Math.Round(valueBaseSizes[i] * k, 2);
                tb.FontSize = fs;
                SetBaseFontSize(tb, fs);
            }
            ApplyGlobalFontScale();
            RecomputeHeight();
        }

        public MonitorWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = 275,
                CornerRadius = new CornerRadius(CardRad),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 10),
                FlowDirection = FlowDirection.RightToLeft,
                ClipToBounds = true,
                UseLayoutRounding = true
            };

            var stack = new StackPanel();

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            hdrHost = new TextBlock
            {
                Text = Environment.MachineName,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(8, 0, 0, 0),
                FlowDirection = FlowDirection.LeftToRight
            };
            DockPanel.SetDock(hdrHost, Dock.Right);
            head.Children.Add(hdrHost);

            var titleWrap = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleWrap.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = GadgetAssets.HexBrush("#10b981"), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            hdrTitle = new TextBlock { Text = "مانیتور سیستم", FontFamily = Theme.Font, FontSize = 12, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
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

            // Temperature card: CPU / GPU / motherboard numbers side by side in one compact card (no title)
            tempMod = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 6, 9, 6), Margin = new Thickness(0, 0, 0, 6) };
            var tempRow = new UniformGrid { Columns = 3, Margin = new Thickness(0, 5, 0, 5) };
            tempCpuVal = TempCell("پردازنده", out tempCpuCap, tempRow);
            tempGpuVal = TempCell("گرافیک", out tempGpuCap, tempRow);
            tempBoardVal = TempCell("مادربرد", out tempBoardCap, tempRow);
            RegisterValueText(tempCpuVal, TempValBase);
            RegisterValueText(tempGpuVal, TempValBase);
            RegisterValueText(tempBoardVal, TempValBase);
            // spread the three readings across the card: right cell hugs the right edge (RTL start),
            // middle centred, left cell hugs the left edge (aligned with the other cards' left numbers)
            ((FrameworkElement)tempRow.Children[1]).HorizontalAlignment = HorizontalAlignment.Center;
            ((FrameworkElement)tempRow.Children[2]).HorizontalAlignment = HorizontalAlignment.Right;
            tempMod.Child = tempRow;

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

            sparkCanvas = new Canvas { Width = InnerBarWidth, Height = 26, Margin = new Thickness(0, 4, 0, 0), FlowDirection = FlowDirection.LeftToRight, ClipToBounds = true };
            sparkArea = new Polygon { Fill = GadgetAssets.HexBrush("#10b981", 46) };
            sparkLine = new Polyline { Stroke = GadgetAssets.HexBrush("#10b981"), StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round };
            sparkCanvas.Children.Add(sparkArea);
            sparkCanvas.Children.Add(sparkLine);
            netStack.Children.Add(sparkCanvas);
            netMod.Child = netStack;
            stack.Children.Add(netMod);
            stack.Children.Add(tempMod);

            RegisterValueText(cpuVal, MetricValBase);
            RegisterValueText(ramVal, MetricValBase);
            RegisterValueText(ramSub, MetricSubBase);
            RegisterValueText(gpuVal, MetricValBase);
            RegisterValueText(netRxTxt, NetRateBase);
            RegisterValueText(netTxTxt, NetRateBase);

            card.Child = stack;
            card.Loaded += delegate { RecomputeHeight(); };
            ApplyValueTypography();
            ApplySkin();
            sampleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(IntervalSec) };
            sampleTimer.Tick += delegate { if (IsVisible) SampleAsync(); };
            IsVisibleChanged += delegate
            {
                if (IsVisible) { sampleTimer.Interval = TimeSpan.FromSeconds(IntervalSec); sampleTimer.Start(); SampleAsync(); }
                else sampleTimer.Stop();
            };
            Closed += delegate { sampleTimer.Stop(); try { if (tempSensor != null) tempSensor.Dispose(); } catch { } };
            if (IsVisible) sampleTimer.Start();
            SampleAsync();
            return card;
        }

        static TextBlock TempCell(string caption, out TextBlock capTxt, UniformGrid host)
        {
            // one horizontal line per cell: caption then the bold number, all cells share the row
            var cell = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            var cap = new TextBlock { Text = caption, FontFamily = Theme.Font, FontSize = 9.5, Foreground = GadgetAssets.HexBrush("#94a3b8"), VerticalAlignment = VerticalAlignment.Center };
            var val = new TextBlock { Text = "—", FontFamily = Theme.Font, FontSize = TempValBase, FontWeight = FontWeights.Bold, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
            cell.Children.Add(cap);
            cell.Children.Add(val);
            host.Children.Add(cell);
            capTxt = cap;
            return val;
        }

        const double TempLimitCpu = 80;   // °C — past this the reading turns red
        const double TempLimitGpu = 80;
        const double TempLimitBoard = 60;

        static void ApplyTempText(TextBlock val, bool ready, double celsius, double limit)
        {
            if (!ready || double.IsNaN(celsius))
            {
                val.Text = "—";
                val.Foreground = GadgetAssets.HexBrush("#94a3b8");
                return;
            }
            val.Text = Persian.Digits((int)Math.Round(celsius)) + "°";
            val.Foreground = celsius > limit ? B_Red : B_Emerald;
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

        Brush BrushForLoad(int pct)
        {
            string a = AccKey;
            if (a == "cyan") return B_Cyan;
            if (a == "emerald") return B_Emerald;
            if (a == "amber") return B_Amber;
            if (a == "rose") return B_Rose;
            if (pct >= 85) return B_Red;
            if (pct >= 65) return B_Amber;
            return B_Sky;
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
            card.CornerRadius = new CornerRadius(CardRad);
            GadgetAssets.SetRoundClip(card, CardRad);

            var subBg = isLight ? GadgetAssets.HexBrush("#ffffff", 215) : (th == "oled" ? GadgetAssets.HexBrush("#111318") : GadgetAssets.HexBrush("#1e2534"));
            foreach (var b in new[] { cpuMod, ramMod, gpuMod, tempMod, netMod }) b.Background = subBg;

            var ink = GadgetAssets.HexBrush(isLight ? "#111827" : "#f8fafc");
            hdrTitle.Foreground = ink;
            hdrHost.Foreground = GadgetAssets.HexBrush(isLight ? "#64748b" : "#94a3b8");
            hdrHost.Visibility = ShowHost ? Visibility.Visible : Visibility.Collapsed;
            cpuVal.Foreground = ink; ramVal.Foreground = ink; gpuVal.Foreground = ink;

            cpuMod.Visibility = ModCpu ? Visibility.Visible : Visibility.Collapsed;
            ramMod.Visibility = ModRam ? Visibility.Visible : Visibility.Collapsed;
            gpuMod.Visibility = ModGpu ? Visibility.Visible : Visibility.Collapsed;
            tempMod.Visibility = ModTemp ? Visibility.Visible : Visibility.Collapsed;
            netMod.Visibility = ModNet ? Visibility.Visible : Visibility.Collapsed;
            coreGrid.Visibility = PerCore ? Visibility.Visible : Visibility.Collapsed;

            // Zero bottom margin on whichever module is last visible so card bottom padding is symmetric
            var mods = new[] { cpuMod, ramMod, gpuMod, netMod, tempMod };
            int lastVis = -1;
            for (int i = 0; i < mods.Length; i++) if (mods[i].Visibility == Visibility.Visible) lastVis = i;
            for (int i = 0; i < mods.Length; i++) mods[i].Margin = new Thickness(0, 0, 0, i == lastVis ? 0 : 6);

            RecomputeHeight();
        }

        static void InvalidateMeasureTree(DependencyObject node)
        {
            UIElement el = node as UIElement;
            if (el != null) el.InvalidateMeasure();
            int n = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < n; i++) InvalidateMeasureTree(VisualTreeHelper.GetChild(node, i));
        }

        public void RecomputeHeight()
        {
            if (card == null) return;
            double f = Math.Max(1.0, GlobalFontFactor);
            double newW = Math.Round(275.0 * (1.0 + (f - 1.0) * 0.85));
            bool changed = Math.Abs(newW - dynamicWidth) > 0.5;
            dynamicWidth = newW;
            card.Width = dynamicWidth;
            if (sparkCanvas != null) sparkCanvas.Width = InnerBarWidth;

            // Measure in NATURAL units: once the widget scale (LayoutTransform, e.g. 74%) is active,
            // card.DesiredSize is reported in scaled parent coordinates and the available width is
            // scaled too, so measuring with the transform on computes a shrunken height and the card
            // clips its bottom rows. Drop the transform for the measure, then restore it.
            Transform savedTransform = card.LayoutTransform;
            bool hadTransform = savedTransform != null && !savedTransform.Value.IsIdentity;
            if (hadTransform) card.LayoutTransform = Transform.Identity;
            double needed;
            try
            {
                card.Width = dynamicWidth;
                card.Height = double.NaN;
                // Changing a TextBlock's FontSize invalidates only that element; a cached ancestor Measure()
                // then returns the stale DesiredSize without ever descending to the dirty text. Mark the whole
                // subtree dirty so measuring here reflects the new typography immediately.
                InvalidateMeasureTree(card);
                card.Measure(new Size(dynamicWidth, double.PositiveInfinity));
                needed = Math.Max(64, Math.Ceiling(card.DesiredSize.Height) + 4);
            }
            finally
            {
                if (hadTransform) card.LayoutTransform = savedTransform;
            }
            if (Math.Abs(needed - dynamicHeight) > 0.5)
            {
                dynamicHeight = needed;
                changed = true;
            }
            card.Height = dynamicHeight;
            ApplyScale();
            GadgetAssets.SetRoundClip(card, CardRad);
        }

        protected override void OnGlobalFontScaleChanged()
        {
            RecomputeHeight();
        }

        internal Border TempCardElement { get { return tempMod; } }
        internal double CpuValueFontSize { get { return cpuVal != null ? cpuVal.FontSize : 0; } }
        internal double CardDesiredHeight { get { return card != null ? card.DesiredSize.Height : 0; } }
        internal double CpuValueHeightForTest { get { return cpuVal != null ? cpuVal.ActualHeight : 0; } }
        internal double CardActualHeightForTest { get { return card != null ? card.ActualHeight : 0; } }
        internal double DynamicHeightForTest { get { return dynamicHeight; } }
        internal double TitleFontSize { get { return hdrTitle != null ? hdrTitle.FontSize : 0; } }
        internal double TempValueFontSize { get { return tempCpuVal != null ? tempCpuVal.FontSize : 0; } }
        internal void SetValueScaleForTest(int pct) { Opts["vscale"] = pct.ToString(CultureInfo.InvariantCulture); ApplyValueTypography(); }
        internal Border RamCardElement { get { return ramMod; } }
        internal Border NetCardElement { get { return netMod; } }
        internal void SetTempForTest(int idx, double c) { if (idx == 1) ApplyTempText(tempGpuVal, true, c, TempLimitGpu); else if (idx == 2) ApplyTempText(tempBoardVal, true, c, TempLimitBoard); else ApplyTempText(tempCpuVal, true, c, TempLimitCpu); }
        internal string TempCellColorHex(int idx) { var b = (idx == 1 ? tempGpuVal : idx == 2 ? tempBoardVal : tempCpuVal).Foreground as SolidColorBrush; return b == null ? "" : b.Color.ToString(); }
        internal string TempValuesText { get { return tempCpuVal.Text + "|" + tempGpuVal.Text + "|" + tempBoardVal.Text; } }
        internal void RefreshForTest() { ApplySkin(); }
        internal bool SampleTempSyncForTest()
        {
            try
            {
                if (tempSensor == null) tempSensor = new TempSensor();
                TempSample ts = tempSensor.Sample();
                ApplyTempText(tempCpuVal, ts.CpuReady, ts.Cpu, TempLimitCpu);
                ApplyTempText(tempGpuVal, ts.GpuReady, ts.Gpu, TempLimitGpu);
                ApplyTempText(tempBoardVal, ts.BoardReady, ts.Board, TempLimitBoard);
                return ts.CpuReady;
            }
            catch { return false; }
        }

        const int TempEveryTicks = 10;   // temps move slowly; LHM's CPU update is ~70 ms, so 10 s keeps it ~0.7% of one core
        int tempSkip;

        sealed class MonSnap { public MachineSample S; public double[] Cores; public double GpuPct; public TempSample T; }

        void SampleAsync()
        {
            bool needCores = PerCore;
            bool needGpu = ModGpu;
            // LibreHardwareMonitor's CPU update costs ~60-90 ms, so temperatures are refreshed every
            // TempEveryTicks samples (they move slowly) instead of on every 1 s tick.
            bool needTemp = false;
            if (ModTemp)
            {
                if (tempSkip <= 0) { needTemp = true; tempSkip = TempEveryTicks - 1; }
                else tempSkip--;
            }
            GadgetAssets.RunBgGate(sampleGate, delegate
            {
                var snap = new MonSnap { S = system.Sample(), GpuPct = -1 };
                if (needCores) snap.Cores = system.SamplePerCore();
                if (needGpu) snap.GpuPct = system.SampleGpuPercent();
                if (needTemp)
                {
                    try
                    {
                        if (tempSensor == null) tempSensor = new TempSensor();
                        snap.T = tempSensor.Sample();
                    }
                    catch { snap.T = null; }
                }
                return snap;
            }, ApplySample, Dispatcher);
        }

        void ApplySample(MonSnap snap)
        {
            if (snap == null) return;
            MachineSample s = snap.S;
            int cpu = s.CpuReady ? (int)Math.Round(s.CpuPercent) : 0;
            double barW = InnerBarWidth;
            cpuVal.Text = Persian.Digits(cpu) + "٪";
            cpuFill.Width = Math.Max(2, barW * cpu / 100.0);
            cpuFill.Background = BrushForLoad(cpu);

            if (PerCore)
            {
                double[] cores = snap.Cores;
                for (int i = 0; i < coreBars.Count; i++)
                {
                    int v = (cores != null && i < cores.Length) ? (int)Math.Round(cores[i]) : cpu;
                    coreBars[i].Height = Math.Max(2, 16.0 * v / 100.0);
                    coreBars[i].Background = BrushForLoad(v);
                }
            }

            int ram = s.MemoryReady ? (int)Math.Round(s.RamPercent) : 0;
            ramVal.Text = Persian.Digits(ram) + "٪";
            ramSub.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} / {1:0.0} GB", s.RamUsedGiB, s.RamTotalGiB);
            ramFill.Width = Math.Max(2, barW * ram / 100.0);
            ramFill.Background = BrushForLoad(ram);

            if (ModGpu)
            {
                int gpu = snap.GpuPct >= 0 ? (int)Math.Round(snap.GpuPct) : 0;
                gpuVal.Text = Persian.Digits(gpu) + "٪";
                gpuFill.Width = Math.Max(2, barW * gpu / 100.0);
                gpuFill.Background = BrushForLoad(gpu);
            }

            if (ModTemp)
            {
                // Temps are sampled every TempEveryTicks ticks: on ticks without a fresh sample keep the
                // last reading on screen instead of blanking it back to "—".
                TempSample ts = snap.T;
                if (ts != null)
                {
                    ApplyTempText(tempCpuVal, ts.CpuReady, ts.Cpu, TempLimitCpu);
                    ApplyTempText(tempGpuVal, ts.GpuReady, ts.Gpu, TempLimitGpu);
                    ApplyTempText(tempBoardVal, ts.BoardReady, ts.Board, TempLimitBoard);
                }
            }

            if (ModNet)
            {
                double rxBps = s.NetRxBps;
                double txBps = s.NetTxBps;
                netRxTxt.Text = "↓ " + FormatRate(rxBps);
                netTxTxt.Text = "↑ " + FormatRate(txBps);

                rxHist[rxIdx] = rxBps + txBps;
                rxIdx = (rxIdx + 1) % rxHist.Length;
                double peak = 10240;
                foreach (double v in rxHist) if (v > peak) peak = v;

                var pts = new PointCollection(rxHist.Length);
                var area = new PointCollection(rxHist.Length + 2);
                double w = barW, h = 25;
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
        }

        string FormatRate(double bps)
        {
            string u = NetUnit;
            if (u == "mbps") return ((bps * 8.0) / 1000000.0).ToString("0.0", CultureInfo.InvariantCulture) + " Mbps";
            if (u == "mb") return (bps / 1048576.0).ToString("0.00", CultureInfo.InvariantCulture) + " MB/s";
            if (u == "kb") return (bps / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB/s";
            if (bps >= 1048576) return (bps / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB/s";
            if (bps >= 1024) return (bps / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB/s";
            return ((int)bps).ToString(CultureInfo.InvariantCulture) + " B/s";
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات مانیتور سیستم", 340, 560, delegate(StackPanel root, Action rebuild)
            {
                var sT = GadgetAssets.SettingsSection("پوسته");
                var wpT = new WrapPanel();
                for (int i = 0; i < ThKeys.Length; i++)
                {
                    string k = ThKeys[i];
                    wpT.Children.Add(GadgetAssets.SettingsPill(ThNames[i], ThemeKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); rebuild(); }));
                }
                sT.Children.Add(wpT); root.Children.Add(sT);

                var sA = GadgetAssets.SettingsSection("رنگ نمودارها");
                var wpA = new WrapPanel();
                for (int i = 0; i < AccKeys.Length; i++)
                {
                    string k = AccKeys[i];
                    wpA.Children.Add(GadgetAssets.SettingsPill(AccNames[i], AccKey == k, delegate { Opts["accent"] = k; ScheduleSave(); SampleAsync(); rebuild(); }));
                }
                sA.Children.Add(wpA); root.Children.Add(sA);

                var sM = GadgetAssets.SettingsSection("ماژول‌های فعال");
                sM.Children.Add(GadgetAssets.SettingsToggle("پردازنده (CPU)", ModCpu, delegate(bool v) { Opts["mod_cpu"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                sM.Children.Add(GadgetAssets.SettingsToggle("نمودار هسته‌ها (Per-Core)", PerCore, delegate(bool v) { Opts["percore"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                sM.Children.Add(GadgetAssets.SettingsToggle("حافظه (RAM)", ModRam, delegate(bool v) { Opts["mod_ram"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                sM.Children.Add(GadgetAssets.SettingsToggle("گرافیک (GPU)", ModGpu, delegate(bool v) { Opts["mod_gpu"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); if (v) SampleAsync(); }));
                sM.Children.Add(GadgetAssets.SettingsToggle("دما (پردازنده / گرافیک / مادربرد)", ModTemp, delegate(bool v) { Opts["mod_temp"] = v ? "1" : "0"; tempSkip = 0; ScheduleSave(); ApplySkin(); if (v) SampleAsync(); }));
                sM.Children.Add(GadgetAssets.SettingsToggle("شبکه + نمودار زنده", ModNet, delegate(bool v) { Opts["mod_net"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                sM.Children.Add(GadgetAssets.SettingsToggle("نمایش نام سیستم در هدر", ShowHost, delegate(bool v) { Opts["host"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sM);

                var sInt = GadgetAssets.SettingsSection("بازه تازه‌سازی و واحد شبکه");
                var wpI = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
                foreach (int sec in new[] { 1, 2, 3, 5 })
                {
                    int sv = sec;
                    wpI.Children.Add(GadgetAssets.SettingsPill(Persian.Digits(sv) + " ثانیه", IntervalSec == sv, delegate
                    {
                        Opts["interval"] = sv.ToString(CultureInfo.InvariantCulture);
                        ScheduleSave();
                        if (sampleTimer != null) sampleTimer.Interval = TimeSpan.FromSeconds(sv);
                        rebuild();
                    }));
                }
                sInt.Children.Add(wpI);
                var wpU = new WrapPanel();
                string[] uks = { "auto", "kb", "mb", "mbps" };
                string[] uns = { "خودکار", "KB/s", "MB/s", "Mbps" };
                for (int i = 0; i < uks.Length; i++)
                {
                    string uk = uks[i];
                    wpU.Children.Add(GadgetAssets.SettingsPill(uns[i], NetUnit == uk, delegate { Opts["net_unit"] = uk; ScheduleSave(); SampleAsync(); rebuild(); }));
                }
                sInt.Children.Add(wpU);
                root.Children.Add(sInt);

                var sVis = GadgetAssets.SettingsSection("ظاهر");
                sVis.Children.Add(GadgetAssets.SettingsSlider("اندازهٔ نوشته‌های مقادیر", 100, 160, ValueScalePct, "٪", delegate(int v) { Opts["vscale"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplyValueTypography(); }));
                sVis.Children.Add(GadgetAssets.SettingsSlider("گردی گوشه", 0, 22, CardRad, "px", delegate(int v) { Opts["rad"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                sVis.Children.Add(GadgetAssets.SettingsSlider("شفافیت پس‌زمینه", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 245, 60, 255), "", delegate(int v) { Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sVis);
            });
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
            if (editor != null)
            {
                SetBaseFontSize(editor, clamped);
                ApplyGlobalFontScale();
            }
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
                FlowDirection = FlowDirection.RightToLeft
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

            int noteRad = GadgetAssets.OptInt(Opts, "rad", 14, 0, 22);
            card.CornerRadius = new CornerRadius(noteRad);
            GadgetAssets.SetRoundClip(card, noteRad);
            accTick.Background = GadgetAssets.HexBrush(GadgetAssets.Opt(Opts, "acc", "#f59e0b"));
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

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات یادداشت", 325, 420, delegate(StackPanel root, Action rebuild)
            {
                var sT = GadgetAssets.SettingsSection("پوسته");
                var wp = new WrapPanel();
                for (int i = 0; i < ThKeys.Length; i++)
                {
                    string k = ThKeys[i];
                    wp.Children.Add(GadgetAssets.SettingsPill(ThNames[i], ThemeKey == k, delegate { Opts["th"] = k; ScheduleSave(); ApplySkin(); rebuild(); }));
                }
                sT.Children.Add(wp); root.Children.Add(sT);

                var sAc = GadgetAssets.SettingsSection("رنگ نوار عنوان");
                var wpAc = new WrapPanel();
                string curAcc = GadgetAssets.Opt(Opts, "acc", "#f59e0b");
                foreach (string hex in new[] { "#f59e0b", "#0ea5e9", "#10b981", "#f43f5e", "#a855f7", "#eab308" })
                {
                    string hx = hex;
                    wpAc.Children.Add(GadgetAssets.SettingsSwatch(hx, curAcc == hx, delegate { Opts["acc"] = hx; ScheduleSave(); ApplySkin(); rebuild(); }));
                }
                sAc.Children.Add(wpAc); root.Children.Add(sAc);

                var sFs = GadgetAssets.SettingsSection("ظاهر و قلم");
                sFs.Children.Add(GadgetAssets.SettingsSlider("اندازه فونت", 10, 24, FontSz, "pt", delegate(int v) { ApplyFontSize(v); }));
                sFs.Children.Add(GadgetAssets.SettingsSlider("گردی گوشه", 0, 22, GadgetAssets.OptInt(Opts, "rad", 14, 0, 22), "px", delegate(int v) { Opts["rad"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                sFs.Children.Add(GadgetAssets.SettingsSlider("شفافیت پس‌زمینه", 60, 255, GadgetAssets.OptInt(Opts, "op", 242, 60, 255), "", delegate(int v) { Opts["op"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                sFs.Children.Add(GadgetAssets.SettingsToggle("نمایش شمارنده حروف", ShowCount, delegate(bool v) { Opts["ct"] = v ? "1" : "0"; ScheduleSave(); UpdateCounters(EnsurePages().Count); }));
                root.Children.Add(sFs);
            });
        }
    }

    /// <summary>
    /// <summary>
    /// Exact 1:1 native recreation of NetSwitch.gadget:
    /// - Themes: light (default, clean frosted white matching user's GadgetHub config), dark (#121620), oled (#04060A)
    /// - Accents: sky, violet, teal, amber (user's saved default)
    /// - Header: "شبکه‌ها" / "Networks" + live glowing status dot (green ok / amber busy / red err) + click refresh
    /// - Crisp vector SVG icons (Wi-Fi arcs, Ethernet plug, Tunnel shield), LTR adapter names, AdminEnabled pill switches,
    ///   filter toggles (f_wifi, f_eth, f_tunnel, f_off), auto-sized height, and real error reporting.
    /// </summary>
    /// <summary>
    /// Exact 1:1 native WPF recreation of NetSwitch.gadget (cfg.js + gadget.css + gadget.js):
    /// - Compact 212px card, zero ScrollViewer (always auto-measures exact content height, never scrolls)
    /// - Clean header: title + 6px live dot with soft halo on opposite side (no divider, no extra buttons)
    /// - Borderless soft-tinted pill rows (rgba(15,23,42,.045) light / rgba(255,255,255,.035) dark)
    /// - Bare 16x16 SVG icons (Ethernet green, Tunnel/VPN accent, Wi-Fi signal)
    /// - Multi-colored subtitle: green 'وصل' + muted ' · IP'
    /// - Translucent mint-green toggle track (rgba(52,211,153,.30)) with solid emerald knob
    /// - Real adapter toggle via NativeSystem.SetAdapterEnabled
    /// </summary>
    public sealed class NetworkWidget : NativeWidget
    {
        public override string Id { get { return "network"; } }
        public override string Title { get { return "شبکه‌ها"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(212, dynamicHeight); } }
        protected override int DefaultRow { get { return 4; } }

        const double CardW = 212;
        Border card;
        Border liveHalo;
        Ellipse liveDot;
        TextBlock hdrTitle, errBar;
        StackPanel rows;
        Window settingsWin;
        DispatcherTimer pollTimer;
        readonly int[] pollGate = new int[1];
        readonly HashSet<string> busyAdapters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<NetAdapterInfo> lastAdapters = new List<NetAdapterInfo>();
        BluetoothStatusInfo lastBluetooth = null;
        bool busyBluetooth = false;
        string lastAdaptersSig = "";
        string lastError = "";
        double dynamicHeight = 148;
        internal UIElement BluetoothRowElement { get; private set; }
        internal StackPanel RowsContainer { get { return rows; } }

        static readonly string[] ColorKeys = { "emerald", "teal", "sky", "blue", "indigo", "violet", "rose", "coral", "amber", "slate" };
        static readonly string[] ColorLightHex = { "#059669", "#0D9488", "#0284C7", "#2563EB", "#4F46E5", "#7C3AED", "#E11D48", "#EA580C", "#D97706", "#334155" };
        static readonly string[] ColorDarkHex  = { "#34D399", "#2DD4BF", "#38BDF8", "#60A5FA", "#818CF8", "#A78BFA", "#FB7185", "#FB923C", "#F59E0B", "#94A3B8" };
        static readonly string[] ColorNamesFa  = { "زمردی", "فیروزه‌ای", "آبی آسمانی", "آبی کلاسیک", "نیلی", "بنفش", "رُز", "نارنجی", "کهربایی", "ذغالی" };
        static readonly string[] ColorNamesEn  = { "Emerald", "Teal", "Sky", "Blue", "Indigo", "Violet", "Rose", "Coral", "Amber", "Slate" };

        static string NormalizeColorKey(string raw, string fallback)
        {
            if (String.IsNullOrEmpty(raw)) return fallback;
            string s = raw.Trim().ToLowerInvariant();
            if (s == "match") return "match";
            for (int i = 0; i < ColorKeys.Length; i++)
                if (s == ColorKeys[i] || s == ColorLightHex[i].ToLowerInvariant() || s == ColorDarkHex[i].ToLowerInvariant())
                    return ColorKeys[i];
            if (s == "#0ea5e9") return "sky";
            if (s == "#14b8a6" || s == "#10b981") return "teal";
            if (s == "#8b5cf6" || s == "#a855f7") return "violet";
            if (s == "#6366f1") return "indigo";
            if (s == "#fbbf24") return "amber";
            return fallback;
        }

        static string ResolveColorHex(string key, bool isLight)
        {
            for (int i = 0; i < ColorKeys.Length; i++)
                if (ColorKeys[i] == key) return isLight ? ColorLightHex[i] : ColorDarkHex[i];
            return isLight ? "#059669" : "#34D399";
        }

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string NetTheme { get { return GadgetAssets.Opt(Opts, "theme", "light").ToLowerInvariant(); } }
        string NetAccKey { get { return NormalizeColorKey(GadgetAssets.Opt(Opts, "accent", GadgetAssets.Opt(Opts, "acc", "amber")), "amber"); } }
        string NetOkKey  { get { return NormalizeColorKey(GadgetAssets.Opt(Opts, "ok_color", "emerald"), "emerald"); } }
        int Density { get { return GadgetAssets.OptInt(Opts, "density", 0, 0, 2); } }
        int PollSec { get { return GadgetAssets.OptInt(Opts, "interval", 5, 1, 60); } }
        bool FilterBluetooth { get { return GadgetAssets.Opt(Opts, "f_bt", "1") != "0"; } }
        bool FilterWifi { get { return GadgetAssets.Opt(Opts, "f_wifi", "1") != "0"; } }
        bool FilterEth { get { return GadgetAssets.Opt(Opts, "f_eth", "1") != "0"; } }
        bool FilterTunnel { get { return GadgetAssets.Opt(Opts, "f_tunnel", GadgetAssets.Opt(Opts, "virtual", "1")) != "0"; } }
        bool FilterOff { get { return GadgetAssets.Opt(Opts, "f_off", "0") != "0"; } }
        int CardRad { get { return GadgetAssets.OptInt(Opts, "radius", GadgetAssets.OptInt(Opts, "rad", 22, 0, 24), 0, 24); } }

        string AccentHex(bool isLight) { return ResolveColorHex(NetAccKey, isLight); }
        string OkHex(bool isLight)
        {
            string k = NetOkKey;
            return ResolveColorHex(k == "match" ? NetAccKey : k, isLight);
        }

        public NetworkWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = CardW,
                CornerRadius = new CornerRadius(CardRad),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 9, 10, 8),
                ClipToBounds = true,
                UseLayoutRounding = true,
                SnapsToDevicePixels = true
            };
            TextOptions.SetTextFormattingMode(card, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(card, TextRenderingMode.ClearType);

            var rootStack = new StackPanel();

            // Exact NetSwitch.gadget #hd: title on start side, 6px live status dot + halo on opposite side (zero divider!)
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };

            liveDot = new Ellipse
            {
                Width = 6,
                Height = 6,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            liveHalo = new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = L10n.T("وضعیت به‌روز (کلیک برای تازه‌سازی)", "Status live (click to refresh)"),
                Child = liveDot
            };
            liveHalo.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            liveHalo.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                lastError = "";
                lastAdaptersSig = "";
                NativeSystem.InvalidateNetshCache();
                NativeSystem.InvalidateBluetoothCache();
                RefreshAsync();
            };
            DockPanel.SetDock(liveHalo, Dock.Right);
            head.Children.Add(liveHalo);

            hdrTitle = new TextBlock
            {
                Text = L10n.T("شبکه‌ها", "Networks"),
                FontFamily = L10n.UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            head.Children.Add(hdrTitle);
            rootStack.Children.Add(head);

            // Direct StackPanel (NO ScrollViewer! Card grows smoothly to fit every visible adapter)
            rows = new StackPanel();
            rootStack.Children.Add(rows);

            errBar = new TextBlock
            {
                FontFamily = L10n.UiFont,
                FontSize = 9.5,
                Foreground = GadgetAssets.HexBrush("#B45309"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 5, 0, 0),
                Visibility = Visibility.Collapsed
            };
            rootStack.Children.Add(errBar);

            card.Child = rootStack;
            ApplySkin();

            // Synchronous initial seed so the widget NEVER renders empty on open or QA screenshot
            try
            {
                var initial = NativeSystem.ListNetworkAdapters();
                lastBluetooth = NativeSystem.GetBluetoothStatus();
                ApplyAdapters(initial);
            }
            catch { }

            pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(PollSec) };
            pollTimer.Tick += delegate { if (IsVisible && busyAdapters.Count == 0 && !busyBluetooth) RefreshAsync(); };
            IsVisibleChanged += delegate
            {
                if (IsVisible) { pollTimer.Interval = TimeSpan.FromSeconds(PollSec); pollTimer.Start(); RefreshAsync(); }
                else pollTimer.Stop();
            };
            Closed += delegate { pollTimer.Stop(); };
            if (IsVisible) pollTimer.Start();
            return card;
        }

        public override void RefreshLocalization()
        {
            base.RefreshLocalization();
            ApplySkin();
            lastAdaptersSig = "";
            ApplyAdapters(lastAdapters);
        }

        void ApplySkin()
        {
            if (card == null) return;
            int rawOp = GadgetAssets.OptInt(Opts, "opacity", 240, 40, 255);
            string th = NetTheme;
            bool isLight = th == "light";
            bool isOled = th == "oled";
            card.FlowDirection = L10n.Flow;

            // Exact cfg.js THEMES bg/line/fg values (default opacity 255 maps to 0.94/0.86/0.92 or user slider)
            double baseA = isLight ? 0.94 : isOled ? 0.92 : 0.86;
            byte op = rawOp >= 250 ? (byte)Math.Round(baseA * 255.0) : (byte)rawOp;

            if (isLight)
            {
                card.Background = new SolidColorBrush(Color.FromArgb(op, 250, 251, 253));
                card.BorderBrush = new SolidColorBrush(Color.FromArgb(26, 15, 23, 42));
                hdrTitle.Foreground = GadgetAssets.HexBrush("#0F172A");
            }
            else if (isOled)
            {
                card.Background = new SolidColorBrush(Color.FromArgb(op, 0, 0, 0));
                card.BorderBrush = new SolidColorBrush(Color.FromArgb(31, 255, 255, 255));
                hdrTitle.Foreground = GadgetAssets.HexBrush("#FFFFFF");
            }
            else
            {
                card.Background = new SolidColorBrush(Color.FromArgb(op, 14, 18, 26));
                card.BorderBrush = new SolidColorBrush(Color.FromArgb(22, 255, 255, 255));
                hdrTitle.Foreground = GadgetAssets.HexBrush("#EEF4FB");
            }

            hdrTitle.Text = L10n.T("شبکه‌ها", "Networks");
            hdrTitle.FontFamily = L10n.UiFont;
            liveHalo.ToolTip = L10n.T("وضعیت به‌روز (کلیک برای تازه‌سازی)", "Status live (click to refresh)");
            card.CornerRadius = new CornerRadius(CardRad);
            GadgetAssets.SetRoundClip(card, CardRad);
            lastAdaptersSig = "";
        }

        // Exact 16x16 vector icons from NetSwitch.gadget/gadget.js (24x24 viewBox scaled crisply to 16x16)
        static UIElement BuildVectorIcon(string kind, bool active, int signal, Brush okB, Brush warnB, Brush offB, Brush acB)
        {
            var c = new Canvas { Width = 24, Height = 24, FlowDirection = FlowDirection.LeftToRight };
            if (kind == "wifi")
            {
                Brush col = !active ? offB : (signal >= 60 ? okB : signal >= 25 ? warnB : offB);
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 2.5,8.5 A 16,16 0 0 1 21.5,8.5"), Stroke = col, StrokeThickness = 2.0, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Opacity = active ? 1.0 : 0.30 });
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 5.5,12.2 A 11.5,11.5 0 0 1 18.5,12.2"), Stroke = col, StrokeThickness = 2.0, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Opacity = (active && signal >= 25) ? 1.0 : 0.28 });
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 8.6,15.8 A 7,7 0 0 1 15.4,15.8"), Stroke = col, StrokeThickness = 2.0, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Opacity = (active && signal >= 60) ? 1.0 : 0.24 });
                var dot = new Ellipse { Width = 3.0, Height = 3.0, Fill = col, Opacity = active ? 1.0 : 0.40 };
                Canvas.SetLeft(dot, 10.5); Canvas.SetTop(dot, 17.9);
                c.Children.Add(dot);
            }
            else if (kind == "bluetooth")
            {
                Brush col = active ? okB : offB;
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 6.5,7 L 17.5,17 L 12,21 V 3 L 17.5,7 L 6.5,17"),
                    Stroke = col,
                    StrokeThickness = 1.9,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    Opacity = active ? 1.0 : 0.48
                });
            }
            else if (kind == "tunnel")
            {
                Brush col = active ? acB : offB;
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 12,3.4 L 19,6 V 12.1 C 19,15.7 16.3,18.7 12,20.6 C 7.7,18.7 5,15.7 5,12.1 V 6 Z"),
                    Stroke = col, StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
                });
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 9.2,12.1 L 11.2,14.1 L 14.8,10.1"),
                    Stroke = col, StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                    Opacity = active ? 1.0 : 0.35
                });
            }
            else
            {
                // Exact iconEth from gadget.js: RJ45 connector with top pins + bottom lead
                Brush col = active ? okB : offB;
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 4,7.5 H 20 V 13.7 A 1.8,1.8 0 0 1 18.2,15.5 H 5.8 A 1.8,1.8 0 0 1 4,13.7 Z"),
                    Stroke = col, StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
                });
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 8.4,7.5 V 4.6 M 12,7.5 V 4.6 M 15.6,7.5 V 4.6"),
                    Stroke = col, StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, Opacity = 0.75
                });
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 12,15.5 V 18.9"),
                    Stroke = col, StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, Opacity = active ? 0.90 : 0.35
                });
            }
            return new Viewbox { Width = 16, Height = 16, Stretch = Stretch.Uniform, Child = c };
        }

        sealed class NetworkPollSnapshot
        {
            public List<NetAdapterInfo> Adapters;
            public BluetoothStatusInfo Bluetooth;
        }

        void RefreshAsync()
        {
            GadgetAssets.RunBgGate(pollGate, delegate
            {
                return new NetworkPollSnapshot
                {
                    Adapters = NativeSystem.ListNetworkAdapters(),
                    Bluetooth = NativeSystem.GetBluetoothStatus()
                };
            }, delegate(NetworkPollSnapshot snap)
            {
                if (snap == null) return;
                lastBluetooth = snap.Bluetooth;
                ApplyAdapters(snap.Adapters);
            }, Dispatcher);
        }

        internal void ApplyBluetoothForTest(BluetoothStatusInfo bt)
        {
            lastBluetooth = bt;
            lastAdaptersSig = "";
            ApplyAdapters(lastAdapters);
        }

        void ApplyAdapters(List<NetAdapterInfo> allAdapters)
        {
            if (allAdapters == null || rows == null) return;
            lastAdapters = allAdapters;

            bool showBt = FilterBluetooth && lastBluetooth != null && lastBluetooth.Present;

            // Exact gadget.js sort: Enabled+Up first, Enabled+Down second, Disabled last, then name
            var adapters = allAdapters.Where(a =>
            {
                if (a.Kind == "wifi" && !FilterWifi) return false;
                if (a.Kind == "eth" && !FilterEth) return false;
                if (a.Kind == "tunnel" && !FilterTunnel) return false;
                if (!a.AdminEnabled && !FilterOff) return false;
                return true;
            }).OrderBy(a => a.AdminEnabled ? (a.Up ? 0 : 1) : 2)
              .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
              .ToList();

            var sigSb = new System.Text.StringBuilder();
            sigSb.Append(NetTheme).Append('|').Append(NetAccKey).Append('|').Append(NetOkKey).Append('|').Append(Density).Append('|').Append(CardRad).Append('|').Append(L10n.Lang).Append('|').Append(lastError).Append('|');
            sigSb.Append(showBt ? "BT1:" : "BT0:");
            if (lastBluetooth != null)
                sigSb.Append(lastBluetooth.Present ? '1' : '0').Append(':').Append(lastBluetooth.Enabled ? '1' : '0').Append(':').Append(lastBluetooth.ConnectedCount).Append(':').Append(lastBluetooth.ConnectedName ?? "").Append(':').Append(busyBluetooth ? 'B' : 'I').Append('|');
            foreach (var a in adapters)
                sigSb.Append(a.Name).Append(':').Append(a.AdminEnabled ? '1' : '0').Append(':').Append(a.Up ? '1' : '0').Append(':').Append(a.Signal).Append(':').Append(a.IPv4).Append(':').Append(busyAdapters.Contains(a.Name) ? 'B' : 'I').Append(';');
            string sig = sigSb.ToString();
            if (sig == lastAdaptersSig && rows.Children.Count > 0) return;
            lastAdaptersSig = sig;

            bool isLight = NetTheme == "light";
            bool isOled = NetTheme == "oled";
            var fgBrush    = GadgetAssets.HexBrush(isLight ? "#0F172A" : isOled ? "#FFFFFF" : "#EEF4FB");
            var fg2Brush   = isLight ? new SolidColorBrush(Color.FromArgb(209, 51, 65, 85))
                           : isOled  ? new SolidColorBrush(Color.FromArgb(199, 203, 213, 225))
                                     : new SolidColorBrush(Color.FromArgb(199, 203, 218, 233));
            var lineBrush  = isLight ? new SolidColorBrush(Color.FromArgb(26, 15, 23, 42))
                           : isOled  ? new SolidColorBrush(Color.FromArgb(31, 255, 255, 255))
                                     : new SolidColorBrush(Color.FromArgb(22, 255, 255, 255));
            var rowBg      = isLight ? new SolidColorBrush(Color.FromArgb(12, 15, 23, 42))
                           : isOled  ? new SolidColorBrush(Color.FromArgb(13, 255, 255, 255))
                                     : new SolidColorBrush(Color.FromArgb(9, 255, 255, 255));
            var rowHover   = isLight ? new SolidColorBrush(Color.FromArgb(22, 15, 23, 42))
                                     : new SolidColorBrush(Color.FromArgb(20, 255, 255, 255));
            Color okCol    = GadgetAssets.Hex(OkHex(isLight));
            var okBrush    = new SolidColorBrush(okCol);
            var warnBrush  = GadgetAssets.HexBrush(isLight ? "#B45309" : "#FBBF24");
            var offBrush   = GadgetAssets.HexBrush(isOled ? "#8B95A5" : "#94A3B8");
            var accBrush   = GadgetAssets.HexBrush(AccentHex(isLight));
            var knobOff    = GadgetAssets.HexBrush(isLight ? "#FFFFFF" : "#CBD5E1");
            var trackOff   = isLight ? new SolidColorBrush(Color.FromArgb(41, 15, 23, 42))
                           : isOled  ? new SolidColorBrush(Color.FromArgb(36, 255, 255, 255))
                                     : new SolidColorBrush(Color.FromArgb(31, 255, 255, 255));
            var trackOn    = new SolidColorBrush(Color.FromArgb(74, okCol.R, okCol.G, okCol.B));

            // Exact cfg.js DENS presets: 0=compact, 1=normal, 2=cozy
            double fs  = Density == 0 ? 10.8 : Density == 1 ? 11.5 : 12.4;
            double fsi = Density == 0 ? 9.2  : Density == 1 ? 9.8  : 10.5;
            double padH = Density == 0 ? 7 : Density == 1 ? 8 : 10;
            double padV = Density == 0 ? 5 : Density == 1 ? 6 : 8;
            double rowGap = Density == 0 ? 3 : Density == 1 ? 3 : 4;
            double minRowH = Density == 0 ? 30 : Density == 1 ? 34 : 38;
            double rowRad = Math.Max(4, Math.Min(17, CardRad - 5));

            bool anyBusy = busyAdapters.Count > 0 || busyBluetooth;
            if (!String.IsNullOrEmpty(lastError))
            {
                liveDot.Fill = GadgetAssets.HexBrush("#F87171");
                liveHalo.Background = new SolidColorBrush(Color.FromArgb(42, 248, 113, 113));
                errBar.Text = lastError;
                errBar.Foreground = warnBrush;
                errBar.Visibility = Visibility.Visible;
            }
            else if (anyBusy)
            {
                liveDot.Fill = warnBrush;
                liveHalo.Background = new SolidColorBrush(Color.FromArgb(38, 251, 191, 36));
                errBar.Visibility = Visibility.Collapsed;
            }
            else
            {
                liveDot.Fill = okBrush;
                liveHalo.Background = new SolidColorBrush(Color.FromArgb(42, okCol.R, okCol.G, okCol.B));
                errBar.Visibility = Visibility.Collapsed;
            }

            rows.Children.Clear();
            BluetoothRowElement = null;

            if (showBt)
            {
                bool btOn = lastBluetooth.Enabled;
                bool btBusy = busyBluetooth;
                bool btConnected = btOn && lastBluetooth.ConnectedCount > 0;

                var btGrid = new Grid();
                btGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                btGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                btGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var btIco = BuildVectorIcon("bluetooth", btOn, -1, okBrush, warnBrush, offBrush, accBrush);
                var btIcoFe = btIco as FrameworkElement;
                if (btIcoFe != null)
                {
                    btIcoFe.VerticalAlignment = VerticalAlignment.Center;
                    btIcoFe.HorizontalAlignment = HorizontalAlignment.Center;
                }
                Grid.SetColumn(btIco, 0);
                btGrid.Children.Add(btIco);

                var btInfo = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 8, 0)
                };
                btInfo.Children.Add(new TextBlock
                {
                    Text = L10n.T("بلوتوث", "Bluetooth"),
                    FontFamily = L10n.UiFont,
                    FontSize = fs,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = btOn ? fgBrush : fg2Brush,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Left
                });

                if (btBusy)
                {
                    btInfo.Children.Add(new TextBlock
                    {
                        Text = L10n.T("در حال تغییر…", "Switching…"),
                        FontFamily = L10n.UiFont,
                        FontSize = fsi,
                        Foreground = warnBrush,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        HorizontalAlignment = HorizontalAlignment.Left
                    });
                }
                else if (btConnected && !String.IsNullOrEmpty(lastBluetooth.ConnectedName))
                {
                    string sub = lastBluetooth.ConnectedCount > 1
                        ? lastBluetooth.ConnectedName + " +" + (lastBluetooth.ConnectedCount - 1).ToString(CultureInfo.InvariantCulture)
                        : lastBluetooth.ConnectedName;
                    btInfo.Children.Add(new TextBlock
                    {
                        Text = sub,
                        FontFamily = new FontFamily("Segoe UI, Vazirmatn, Tahoma"),
                        FontSize = fsi,
                        Foreground = fg2Brush,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        FlowDirection = FlowDirection.LeftToRight,
                        HorizontalAlignment = HorizontalAlignment.Left
                    });
                }
                Grid.SetColumn(btInfo, 1);
                btGrid.Children.Add(btInfo);

                var btSw = new Border
                {
                    Width = 34,
                    Height = 18,
                    CornerRadius = new CornerRadius(9),
                    Background = btOn ? trackOn : trackOff,
                    BorderBrush = lineBrush,
                    BorderThickness = new Thickness(1),
                    Opacity = btBusy ? 0.55 : 1.0,
                    Padding = new Thickness(1),
                    VerticalAlignment = VerticalAlignment.Center,
                    FlowDirection = FlowDirection.LeftToRight,
                    Cursor = btBusy ? Cursors.Wait : Cursors.Hand,
                    Child = new Ellipse
                    {
                        Width = 14,
                        Height = 14,
                        Fill = btOn ? okBrush : knobOff,
                        HorizontalAlignment = btOn ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                Grid.SetColumn(btSw, 2);
                btGrid.Children.Add(btSw);

                var btBox = new Border
                {
                    Background = rowBg,
                    CornerRadius = new CornerRadius(rowRad),
                    Padding = new Thickness(padH, padV, padH, padV),
                    MinHeight = minRowH,
                    Opacity = btOn ? 1.0 : 0.62,
                    Margin = new Thickness(0, 0, 0, adapters.Count > 0 ? rowGap : 0),
                    Cursor = btBusy ? Cursors.Wait : Cursors.Hand,
                    ToolTip = btOn ? L10n.T("خاموش کردن بلوتوث", "Turn off Bluetooth")
                                   : L10n.T("روشن کردن بلوتوث", "Turn on Bluetooth"),
                    Child = btGrid
                };
                btBox.MouseEnter += delegate { btBox.Background = rowHover; };
                btBox.MouseLeave += delegate { btBox.Background = rowBg; };
                btBox.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
                btBox.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    if (busyBluetooth) return;
                    ToggleBluetooth(!btOn);
                };
                BluetoothRowElement = btBox;
                rows.Children.Add(btBox);
            }

            if (adapters.Count == 0 && !showBt)
            {
                var emptyBox = new Border
                {
                    Background = rowBg,
                    CornerRadius = new CornerRadius(rowRad),
                    Padding = new Thickness(padH, padV + 2, padH, padV + 2),
                    Child = new TextBlock
                    {
                        Text = lastAdapters.Count > 0
                            ? L10n.T("همه پنهان شده‌اند", "All adapters hidden")
                            : L10n.T("آداپتور شبکه‌ای یافت نشد", "No network adapters found"),
                        FontFamily = L10n.UiFont,
                        FontSize = fs,
                        Foreground = fg2Brush,
                        HorizontalAlignment = HorizontalAlignment.Center
                    }
                };
                rows.Children.Add(emptyBox);
            }
            else
            {
                for (int idx = 0; idx < adapters.Count; idx++)
                {
                    NetAdapterInfo captured = adapters[idx];
                    bool isBusy = busyAdapters.Contains(captured.Name);
                    bool swOn = captured.AdminEnabled;
                    bool isActive = captured.AdminEnabled && captured.Up;

                    var rowGrid = new Grid();
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    // Col 0 (RTL Right = Start): Bare 16x16 SVG icon (NO square background box!)
                    var icoEl = BuildVectorIcon(captured.Kind, isActive, captured.Signal, okBrush, warnBrush, offBrush, accBrush);
                    var icoFe = icoEl as FrameworkElement;
                    if (icoFe != null)
                    {
                        icoFe.VerticalAlignment = VerticalAlignment.Center;
                        icoFe.HorizontalAlignment = HorizontalAlignment.Center;
                    }
                    Grid.SetColumn(icoEl, 0);
                    rowGrid.Children.Add(icoEl);

                    // Col 1 (Middle): Adapter Name (LTR) + clean optional detail line (ONLY IP / Wi-Fi signal — NO redundant 'وصل'/'خاموش'!)
                    var info = new StackPanel
                    {
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(8, 0, 8, 0)
                    };
                    info.Children.Add(new TextBlock
                    {
                        Text = captured.Name,
                        FontFamily = new FontFamily("Segoe UI, Vazirmatn, Tahoma"),
                        FontSize = fs,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = swOn ? fgBrush : fg2Brush,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        FlowDirection = FlowDirection.LeftToRight,
                        HorizontalAlignment = HorizontalAlignment.Left
                    });

                    if (isBusy)
                    {
                        info.Children.Add(new TextBlock
                        {
                            Text = L10n.T("در حال تغییر…", "Switching…"),
                            FontFamily = L10n.UiFont,
                            FontSize = fsi,
                            Foreground = warnBrush,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            HorizontalAlignment = HorizontalAlignment.Left
                        });
                    }
                    else if (captured.AdminEnabled && captured.Up)
                    {
                        if (captured.Kind == "wifi" && captured.Signal >= 0)
                        {
                            info.Children.Add(new TextBlock
                            {
                                Text = L10n.T("سیگنال " + L10n.Num(captured.Signal) + "٪", "Signal " + captured.Signal + "%"),
                                FontFamily = L10n.UiFont,
                                FontSize = fsi,
                                Foreground = fg2Brush,
                                TextTrimming = TextTrimming.CharacterEllipsis,
                                HorizontalAlignment = HorizontalAlignment.Left
                            });
                        }
                        else if (!String.IsNullOrEmpty(captured.IPv4))
                        {
                            info.Children.Add(new TextBlock
                            {
                                Text = captured.IPv4,
                                FontFamily = new FontFamily("Segoe UI, Consolas, Tahoma"),
                                FontSize = fsi,
                                Foreground = fg2Brush,
                                TextTrimming = TextTrimming.CharacterEllipsis,
                                FlowDirection = FlowDirection.LeftToRight,
                                HorizontalAlignment = HorizontalAlignment.Left
                            });
                        }
                    }
                    Grid.SetColumn(info, 1);
                    rowGrid.Children.Add(info);

                    // Col 2 (RTL Left = End): Exact NetSwitch.gadget .sw pill switch (34x18, soft emerald tint track + emerald knob on left when ON)
                    var sw = new Border
                    {
                        Width = 34,
                        Height = 18,
                        CornerRadius = new CornerRadius(9),
                        Background = swOn ? trackOn : trackOff,
                        BorderBrush = lineBrush,
                        BorderThickness = new Thickness(1),
                        Opacity = isBusy ? 0.55 : 1.0,
                        Padding = new Thickness(1),
                        VerticalAlignment = VerticalAlignment.Center,
                        FlowDirection = FlowDirection.LeftToRight,
                        Cursor = isBusy ? Cursors.Wait : Cursors.Hand,
                        Child = new Ellipse
                        {
                            Width = 14,
                            Height = 14,
                            Fill = swOn ? okBrush : knobOff,
                            HorizontalAlignment = swOn ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    };
                    Grid.SetColumn(sw, 2);
                    rowGrid.Children.Add(sw);

                    var itemBox = new Border
                    {
                        Background = rowBg,
                        CornerRadius = new CornerRadius(rowRad),
                        Padding = new Thickness(padH, padV, padH, padV),
                        MinHeight = minRowH,
                        Opacity = swOn ? 1.0 : 0.62,
                        Margin = new Thickness(0, 0, 0, idx == adapters.Count - 1 ? 0 : rowGap),
                        Cursor = isBusy ? Cursors.Wait : Cursors.Hand,
                        ToolTip = swOn ? L10n.T("خاموش کردن " + captured.Name, "Disable " + captured.Name)
                                       : L10n.T("روشن کردن " + captured.Name, "Enable " + captured.Name),
                        Child = rowGrid
                    };
                    itemBox.MouseEnter += delegate { itemBox.Background = rowHover; };
                    itemBox.MouseLeave += delegate { itemBox.Background = rowBg; };
                    itemBox.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
                    itemBox.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                    {
                        e.Handled = true;
                        if (busyAdapters.Contains(captured.Name)) return;
                        ToggleAdapter(captured.Name, !captured.AdminEnabled);
                    };
                    rows.Children.Add(itemBox);
                }
            }

            // Measure TRUE rendered content height so the card ALWAYS fits every visible row with ZERO scrolling!
            RecomputeNetworkHeight();
        }

        // Height is CONTENT-DRIVEN (SizeToContent.Height): the window always equals the card, so no
        // row can be clipped at any font scale / widget scale, and a stale WPF measure cache can
        // never leave the card shorter than its rows again.
        protected override void ApplyScale()
        {
            double scale = Position.Scale <= 0 ? 1.0 : Position.Scale;
            var content = Content as FrameworkElement;
            if (content != null)
                content.LayoutTransform = Math.Abs(scale - 1.0) < 0.001 ? Transform.Identity : (Transform)new ScaleTransform(scale, scale);
            Width = Math.Round(BaseSize.Width * scale);
            // Height intentionally untouched: SizeToContent.Height + LayoutTransform give the exact
            // scaled height (content.DesiredHeight * scale).
        }

        void RecomputeNetworkHeight()
        {
            if (card == null) return;
            card.Height = double.NaN;
            card.Measure(new Size(CardW, double.PositiveInfinity));
            double needed = Math.Max(74, Math.Ceiling(card.DesiredSize.Height));
            dynamicHeight = needed;      // bookkeeping only (BaseSize / PreferredSize)
            if (SizeToContent != SizeToContent.Height) SizeToContent = SizeToContent.Height;
            GadgetAssets.SetRoundClip(card, CardRad);
        }

        bool heightRecomputeQueued;

        protected override void OnGlobalFontScaleChanged()
        {
            // A FontSize change only reaches WPF's measure caches on the NEXT layout pass
            // (Render priority runs before Loaded), so measuring synchronously here returns the
            // PRE-scale height: the card keeps the old height and the last adapter row is cut off
            // at font scales > 100%. Re-measure once the layout pass has settled.
            RecomputeNetworkHeight();
            if (heightRecomputeQueued) return;
            heightRecomputeQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                heightRecomputeQueued = false;
                RecomputeNetworkHeight();
            }));
        }

        void ToggleBluetooth(bool targetEnabled)
        {
            lastError = "";
            busyBluetooth = true;
            lastAdaptersSig = "";
            ApplyAdapters(lastAdapters);

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string err;
                bool ok = NativeSystem.SetBluetoothEnabled(targetEnabled, out err);
                if (ok) System.Threading.Thread.Sleep(350);
                NativeSystem.InvalidateBluetoothCache();
                var freshBt = NativeSystem.GetBluetoothStatus();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    busyBluetooth = false;
                    lastBluetooth = freshBt;
                    lastError = ok ? "" : (String.IsNullOrEmpty(err) ? L10n.T("تغییر وضعیت بلوتوث ناموفق بود", "Failed to toggle Bluetooth") : err);
                    lastAdaptersSig = "";
                    ApplyAdapters(lastAdapters);
                }));
            });
        }

        void ToggleAdapter(string name, bool targetEnabled)
        {
            lastError = "";
            busyAdapters.Add(name);
            lastAdaptersSig = "";
            ApplyAdapters(lastAdapters);

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string err;
                bool ok = NativeSystem.SetAdapterEnabled(name, targetEnabled, out err);
                if (ok) System.Threading.Thread.Sleep(450);
                NativeSystem.InvalidateNetshCache();
                var fresh = NativeSystem.ListNetworkAdapters();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    busyAdapters.Remove(name);
                    lastError = ok ? "" : (String.IsNullOrEmpty(err) ? L10n.T("اعمال نشد (دسترسی/خطای netsh)", "Failed to toggle adapter") : err);
                    lastAdaptersSig = "";
                    ApplyAdapters(fresh);
                }));
            });
        }

        static UIElement MakeColorDot(string hex, string label, bool active, Action onPick)
        {
            var g = new Grid { Width = 22, Height = 22, FlowDirection = FlowDirection.LeftToRight };
            g.Children.Add(new Ellipse
            {
                Width = 18,
                Height = 18,
                Fill = GadgetAssets.HexBrush(hex),
                Stroke = new SolidColorBrush(Color.FromArgb(42, 0, 0, 0)),
                StrokeThickness = 0.8
            });
            if (active)
            {
                g.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 6.8,11.3 L 9.7,14.1 L 15.4,8.2"),
                    Stroke = Brushes.White,
                    StrokeThickness = 2.0,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    IsHitTestVisible = false
                });
            }
            var ring = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Margin = new Thickness(0, 0, 4, 4),
                BorderThickness = new Thickness(active ? 1.8 : 0),
                BorderBrush = active ? GadgetAssets.HexBrush(hex) : Brushes.Transparent,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = label,
                Child = g
            };
            ring.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            ring.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; onPick(); };
            return ring;
        }

        public void BuildSettingsContent(StackPanel root, Action rebuild)
        {
            bool isLight = NetTheme == "light";

            // 1. نمایش (فیلتر آداپتورها)
            var sFil = GadgetAssets.SettingsSection(L10n.T("نمایش", "Show"));
            sFil.Children.Add(GadgetAssets.SettingsToggle(L10n.T("بلوتوث", "Bluetooth"), FilterBluetooth, delegate(bool v) { Opts["f_bt"] = v ? "1" : "0"; ScheduleSave(); lastAdaptersSig = ""; ApplyAdapters(lastAdapters); }));
            sFil.Children.Add(GadgetAssets.SettingsToggle(L10n.T("وای‌فای", "Wi-Fi"), FilterWifi, delegate(bool v) { Opts["f_wifi"] = v ? "1" : "0"; ScheduleSave(); lastAdaptersSig = ""; ApplyAdapters(lastAdapters); }));
            sFil.Children.Add(GadgetAssets.SettingsToggle(L10n.T("اترنت", "Ethernet"), FilterEth, delegate(bool v) { Opts["f_eth"] = v ? "1" : "0"; ScheduleSave(); lastAdaptersSig = ""; ApplyAdapters(lastAdapters); }));
            sFil.Children.Add(GadgetAssets.SettingsToggle(L10n.T("تونل / VPN", "Tunnel / VPN"), FilterTunnel, delegate(bool v) { Opts["f_tunnel"] = v ? "1" : "0"; ScheduleSave(); lastAdaptersSig = ""; ApplyAdapters(lastAdapters); }));
            sFil.Children.Add(GadgetAssets.SettingsToggle(L10n.T("خاموش‌ها", "Disabled"), FilterOff, delegate(bool v) { Opts["f_off"] = v ? "1" : "0"; ScheduleSave(); lastAdaptersSig = ""; ApplyAdapters(lastAdapters); }));
            root.Children.Add(sFil);

            // 2. تم (روشن / تیره / مشکی)
            var sTh = GadgetAssets.SettingsSection(L10n.T("تم", "Theme"));
            var wTh = new WrapPanel();
            string[] tks = { "light", "dark", "oled" };
            string[] tns = { L10n.T("روشن", "Light"), L10n.T("تیره", "Dark"), L10n.T("مشکی", "OLED") };
            for (int i = 0; i < tks.Length; i++)
            {
                string k = tks[i];
                wTh.Children.Add(GadgetAssets.SettingsPill(tns[i], NetTheme == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); ApplyAdapters(lastAdapters); rebuild(); }));
            }
            sTh.Children.Add(wTh); root.Children.Add(sTh);

            // 3. رنگ تاگل و وضعیت فعال (مستقل — با گزینهٔ «هم‌رنگ لهجه» + ۱۰ رنگ متنوع)
            var sOk = GadgetAssets.SettingsSection(L10n.T("رنگ تاگل و وضعیت فعال", "Toggle & Active Color"));
            var okTop = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            okTop.Children.Add(GadgetAssets.SettingsPill(L10n.T("هم‌رنگ لهجه", "Match Accent"), NetOkKey == "match", delegate
            {
                Opts["ok_color"] = "match"; ScheduleSave(); lastAdaptersSig = ""; ApplyAdapters(lastAdapters); rebuild();
            }));
            sOk.Children.Add(okTop);
            var wOk = new WrapPanel();
            for (int i = 0; i < ColorKeys.Length; i++)
            {
                string k = ColorKeys[i];
                string hex = isLight ? ColorLightHex[i] : ColorDarkHex[i];
                string nm = L10n.T(ColorNamesFa[i], ColorNamesEn[i]);
                wOk.Children.Add(MakeColorDot(hex, nm, NetOkKey == k, delegate
                {
                    Opts["ok_color"] = k; ScheduleSave(); lastAdaptersSig = ""; ApplyAdapters(lastAdapters); rebuild();
                }));
            }
            sOk.Children.Add(wOk); root.Children.Add(sOk);

            // 4. رنگ لهجه (آیکون تونل / VPN — ۱۰ رنگ متنوع)
            var sAc = GadgetAssets.SettingsSection(L10n.T("رنگ لهجه (تونل / VPN)", "Accent (Tunnel / VPN)"));
            var wAc = new WrapPanel();
            for (int i = 0; i < ColorKeys.Length; i++)
            {
                string k = ColorKeys[i];
                string hex = isLight ? ColorLightHex[i] : ColorDarkHex[i];
                string nm = L10n.T(ColorNamesFa[i], ColorNamesEn[i]);
                wAc.Children.Add(MakeColorDot(hex, nm, NetAccKey == k, delegate
                {
                    Opts["accent"] = k; ScheduleSave(); ApplySkin(); ApplyAdapters(lastAdapters); rebuild();
                }));
            }
            sAc.Children.Add(wAc); root.Children.Add(sAc);

            // 5. چیدمان (فشرده / معمولی / جادار)
            var sDen = GadgetAssets.SettingsSection(L10n.T("چیدمان", "Density"));
            var wDen = new WrapPanel();
            string[] dns = { L10n.T("فشرده", "Compact"), L10n.T("معمولی", "Normal"), L10n.T("جادار", "Cozy") };
            for (int i = 0; i < 3; i++)
            {
                int dv = i;
                wDen.Children.Add(GadgetAssets.SettingsPill(dns[i], Density == dv, delegate { Opts["density"] = dv.ToString(CultureInfo.InvariantCulture); ScheduleSave(); lastAdaptersSig = ""; ApplyAdapters(lastAdapters); rebuild(); }));
            }
            sDen.Children.Add(wDen); root.Children.Add(sDen);

            // 6. گردی گوشه (مربع 0 / کم 8 / گرد 14 / قرصی 22)
            var sRad = GadgetAssets.SettingsSection(L10n.T("گردی گوشه", "Corner Radius"));
            var wRad = new WrapPanel();
            int[] rvs = { 0, 8, 14, 22 };
            string[] rns = { L10n.T("مربع", "Square"), L10n.T("کم", "Low"), L10n.T("گرد", "Round"), L10n.T("قرصی", "Pill") };
            for (int i = 0; i < rvs.Length; i++)
            {
                int rv = rvs[i];
                wRad.Children.Add(GadgetAssets.SettingsPill(rns[i], CardRad == rv, delegate { Opts["radius"] = rv.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); ApplyAdapters(lastAdapters); rebuild(); }));
            }
            sRad.Children.Add(wRad); root.Children.Add(sRad);

            // 7. به‌روزرسانی + شفافیت
            var sVis = GadgetAssets.SettingsSection(L10n.T("به‌روزرسانی و شفافیت", "Refresh & Opacity"));
            var wIv = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            int[] ivs = { 2, 5, 10, 30 };
            for (int i = 0; i < ivs.Length; i++)
            {
                int iv = ivs[i];
                wIv.Children.Add(GadgetAssets.SettingsPill(L10n.Num(iv) + L10n.T(" ثانیه", "s"), PollSec == iv, delegate
                {
                    Opts["interval"] = iv.ToString(CultureInfo.InvariantCulture);
                    ScheduleSave();
                    if (pollTimer != null) pollTimer.Interval = TimeSpan.FromSeconds(iv);
                    rebuild();
                }));
            }
            sVis.Children.Add(wIv);
            sVis.Children.Add(GadgetAssets.SettingsSlider(L10n.T("شفافیت پس‌زمینه", "Opacity"), 60, 255, GadgetAssets.OptInt(Opts, "opacity", 240, 60, 255), "", delegate(int v)
            {
                Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin();
            }));
            sVis.Children.Add(GadgetAssets.SettingsSlider(L10n.T("اندازه", "Size"), 60, 160,
                Math.Max(60, Math.Min(160, (int)Math.Round((Position.Scale <= 0 ? 1.0 : Position.Scale) * 100))), "%",
                delegate(int v) { SetScalePercent(v); }));
            root.Children.Add(sVis);
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, L10n.T("تنظیمات شبکه‌ها", "Networks Settings"), 320, 580, BuildSettingsContent);
        }
    }
}
