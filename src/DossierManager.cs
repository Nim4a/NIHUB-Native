using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using VectorPath = System.Windows.Shapes.Path;
using IoPath = System.IO.Path;

namespace NiHubNative
{
    public sealed class DossierManager : Grid
    {
        sealed class Palette
        {
            public Brush Canvas;
            public Brush Rail;
            public Brush TopBar;
            public Brush Card;
            public Brush CardActive;
            public Brush CardHover;
            public Brush Surface;
            public Brush SurfaceHover;
            public Brush Border;
            public Brush BorderSubtle;
            public Brush Ink;
            public Brush Sub;
            public Brush Muted;
            public Brush Accent;
            public Brush AccentSoft;
            public Brush AccentText;
            public Brush Live;
            public Brush LiveSoft;
            public Brush Danger;
            public Brush DangerSoft;
            public Brush SwitchOff;
            public Brush Thumb;
        }

        sealed class WidgetMeta
        {
            public string Group;
            public string Subtitle;
            public string Keywords;
            public string IconData;
            public int SortRank;
        }

        sealed class CardHandle
        {
            public NativeWidget Widget;
            public WidgetMeta Meta;
            public Border Root;
            public Border TopStripe;
            public Border SwitchTrack;
            public Border SwitchThumb;
            public TextBlock PctLabel;
            public Button PinBtn;
            public VectorPath PinIcon;
            public Action Sync;
        }

        static Brush StudioCanvasBrush(bool dark)
        {
            var group = new DrawingGroup();
            Brush baseFill = dark
                ? new LinearGradientBrush(Color.FromRgb(16, 24, 39), Color.FromRgb(11, 17, 29), 45)
                : new LinearGradientBrush(Color.FromRgb(236, 242, 249), Color.FromRgb(227, 235, 244), 45);
            baseFill.Freeze();
            group.Children.Add(new GeometryDrawing(baseFill, null, new RectangleGeometry(new Rect(0, 0, 22, 22))));

            Brush dot = dark ? Br(34, 148, 163, 184) : Br(44, 100, 116, 139);
            group.Children.Add(new GeometryDrawing(dot, null, new RectangleGeometry(new Rect(10, 10, 1.5, 1.5))));
            group.Freeze();

            var tile = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 22, 22),
                ViewportUnits = BrushMappingMode.Absolute,
                Stretch = Stretch.None
            };
            tile.Freeze();
            return tile;
        }

        static SolidColorBrush Br(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        static SolidColorBrush Br(byte a, byte r, byte g, byte b)
        {
            var sb = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            sb.Freeze();
            return sb;
        }

        static readonly Palette DarkTheme = new Palette
        {
            Canvas = Br("#0C111B"),
            Rail = Br("#101725"),
            TopBar = Br("#0F1522"),
            Card = Br("#141D2D"),
            CardActive = Br("#162338"),
            CardHover = Br("#1B2840"),
            Surface = Br("#1C273B"),
            SurfaceHover = Br("#25344E"),
            Border = Br("#233047"),
            BorderSubtle = Br("#1B2538"),
            Ink = Br("#F1F5F9"),
            Sub = Br("#94A3B8"),
            Muted = Br("#64748B"),
            Accent = Br("#0EA5E9"),
            AccentSoft = Br(34, 14, 165, 233),
            AccentText = Br("#38BDF8"),
            Live = Br("#10B981"),
            LiveSoft = Br(34, 16, 185, 129),
            Danger = Br("#F43F5E"),
            DangerSoft = Br(30, 244, 63, 94),
            SwitchOff = Br("#334155"),
            Thumb = Br("#FFFFFF")
        };

        static readonly Palette LightTheme = new Palette
        {
            Canvas = Br("#EBF0F6"),
            Rail = Br("#FFFFFF"),
            TopBar = Br("#FFFFFF"),
            Card = Br("#FFFFFF"),
            CardActive = Br("#FFFFFF"),
            CardHover = Br("#F8FAFC"),
            Surface = Br("#EEF2F7"),
            SurfaceHover = Br("#E2E8F0"),
            Border = Br("#CBD5E1"),
            BorderSubtle = Br("#E2E8F0"),
            Ink = Br("#0F172A"),
            Sub = Br("#475569"),
            Muted = Br("#64748B"),
            Accent = Br("#0284C7"),
            AccentSoft = Br(26, 2, 132, 199),
            AccentText = Br("#0369A1"),
            Live = Br("#059669"),
            LiveSoft = Br(28, 5, 150, 105),
            Danger = Br("#DC2626"),
            DangerSoft = Br(24, 220, 38, 38),
            SwitchOff = Br("#CBD5E1"),
            Thumb = Br("#FFFFFF")
        };

        // Crisp 24x24 Lucide-style vector icon paths
        const string IcGrid = "M3 3h7v7H3z M14 3h7v7h-7z M14 14h7v7h-7z M3 14h7v7H3z";
        const string IcPulse = "M22 12h-4l-3 9L9 3l-3 9H2";
        const string IcClock = "M12 2a10 10 0 1 0 0 20 10 10 0 1 0 0-20z M12 6v6l4 2";
        const string IcCalendar = "M4 6h16a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2z M16 2v4 M8 2v4 M2 10h20";
        const string IcDualCal = "M3 6h18a1 1 0 0 1 1 1v13a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V7a1 1 0 0 1 1-1z M12 10v12 M8 2v4 M16 2v4 M2 10h20";
        const string IcCpu = "M6 6h12v12H6z M9 9h6v6H9z M9 2v4 M15 2v4 M9 18v4 M15 18v4 M2 9h4 M2 15h4 M18 9h4 M18 15h4";
        const string IcDrive = "M3 7h18v10H3z M7 12h6 M17 12h.01";
        const string IcWifi = "M5 12.55a11 11 0 0 1 14.08 0 M1.42 9a16 16 0 0 1 21.16 0 M8.53 16.11a6 6 0 0 1 6.95 0 M12 20h.01";
        const string IcGlobe = "M12 2a10 10 0 1 0 0 20 10 10 0 1 0 0-20z M2 12h20 M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z";
        const string IcWave = "M2 12h2 M6 8v8 M10 4v16 M14 7v10 M18 9v6 M22 12h-1";
        const string IcSpeaker = "M11 5L6 9H2v6h4l5 4V5z M15.54 8.46a5 5 0 0 1 0 7.07 M19.07 4.93a10 10 0 0 1 0 14.14";
        const string IcClip = "M9 3h6a1 1 0 0 1 1 1v2H8V4a1 1 0 0 1 1-1z M6 5H5a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-1 M8 11h8 M8 15h6";
        const string IcNote = "M4 4h16v12l-4 4H4z M16 16v4 M8 9h8 M8 13h5";
        const string IcDock = "M3 15h18a2 2 0 0 1 2 2v2a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2v-2a2 2 0 0 1 2-2z M6 11h2v2H6z M11 10h2v3h-2z M16 11h2v2h-2z";
        const string IcMonitor = "M3 4h18v12H3z M8 20h8 M12 16v4";
        const string IcPower = "M18.36 6.64a9 9 0 1 1-12.73 0 M12 2v10";
        const string IcSliders = "M4 6h16 M4 12h16 M4 18h16 M8 4v4 M15 10v4 M10 16v4";
        const string IcGear = "M12 8a4 4 0 1 0 0 8 4 4 0 1 0 0-8z M12 2v3 M12 19v3 M4.93 4.93l2.12 2.12 M16.95 16.95l2.12 2.12 M2 12h3 M19 12h3 M4.93 19.07l2.12-2.12 M16.95 7.05l2.12-2.12";
        const string IcPin = "M12 17v5 M9 3h6l-1 6 3 3v2H7v-2l3-3-1-6z";
        const string IcSearch = "M11 3a8 8 0 1 0 0 16 8 8 0 1 0 0-16z M21 21l-4.35-4.35";
        const string IcSun = "M12 7a5 5 0 1 0 0 10 5 5 0 1 0 0-10z M12 1v2 M12 21v2 M4.22 4.22l1.42 1.42 M18.36 18.36l1.42 1.42 M1 12h2 M21 12h2 M4.22 19.78l1.42-1.42 M18.36 5.64l1.42-1.42";
        const string IcMoon = "M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z";
        const string IcExit = "M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4 M16 17l5-5-5-5 M21 12H9";

        static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas");

        readonly IList<NativeWidget> widgets;
        readonly NativeStore store;
        readonly Func<bool> save;

        Palette pal;
        bool isDark;
        string activeNav = "all"; // all, active, time, system, media, tools, prefs
        bool activeFirst = true;
        string searchQuery = "";

        ColumnDefinition railCol;
        Border railBorder;
        Border topBarBorder;
        TextBlock headingTxt;
        TextBlock subHeadingTxt;
        TextBlock liveSummaryTxt;
        Border searchBoxBorder;
        TextBox searchInput;
        TextBlock searchPlaceholder;
        Button clearSearchBtn;
        Button sortBtn;
        Button showAllBtn;
        Button hideAllBtn;
        StackPanel topToolsPanel;
        ScrollViewer viewport;
        UniformGrid cardGrid;
        StackPanel bodyHost;
        TextBlock emptyMsg;
        Border emptyCard;
        Button langToggleBtn;
        Button themeToggleBtn;
        TextBlock themeToggleLabel;
        VectorPath themeToggleIcon;

        readonly Dictionary<string, Border> navRows = new Dictionary<string, Border>();
        readonly Dictionary<string, TextBlock> navLabels = new Dictionary<string, TextBlock>();
        readonly Dictionary<string, TextBlock> navBadges = new Dictionary<string, TextBlock>();
        readonly Dictionary<string, Border> navBadgePills = new Dictionary<string, Border>();
        readonly Dictionary<string, VectorPath> navIcons = new Dictionary<string, VectorPath>();
        readonly Dictionary<NativeWidget, CardHandle> handles = new Dictionary<NativeWidget, CardHandle>();

        internal UniformGrid CardGridElement { get { return cardGrid; } }
        internal ScrollViewer ViewportElement { get { return viewport; } }
        internal Button LanguageToggleButton { get { return langToggleBtn; } }

        public DossierManager(IList<NativeWidget> source, NativeStore storage, Func<bool> persist)
        {
            widgets = source;
            store = storage;
            save = persist;
            isDark = store != null && store.Data != null ? store.Data.DarkMode : false;
            pal = isDark ? DarkTheme : LightTheme;

            FlowDirection = L10n.Flow;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            BuildShell();
            SizeChanged += delegate(object s, SizeChangedEventArgs e)
            {
                if (e.WidthChanged) UpdateResponsiveLayout();
            };
            Loaded += delegate
            {
                UpdateResponsiveLayout();
                SyncAllWidgets();
            };
        }

        public void ApplyLanguageRefresh()
        {
            FlowDirection = L10n.Flow;
            BuildShell();
            UpdateResponsiveLayout();
            SyncAllWidgets();
        }

        void SwitchLanguage(string nextLang)
        {
            if (string.Equals(L10n.Lang, nextLang, StringComparison.OrdinalIgnoreCase)) return;
            NativeApp.ApplyLanguage(nextLang);
            // If hosted in SelfTest (where NativeApp.managerView is null), still refresh this instance directly
            if (FlowDirection != L10n.Flow) ApplyLanguageRefresh();
        }

        void BuildShell()
        {
            Children.Clear();
            ColumnDefinitions.Clear();
            navRows.Clear();
            navLabels.Clear();
            navBadges.Clear();
            navBadgePills.Clear();
            navIcons.Clear();
            handles.Clear();

            FlowDirection = L10n.Flow;
            pal = isDark ? DarkTheme : LightTheme;
            Background = StudioCanvasBrush(isDark);

            railCol = new ColumnDefinition { Width = new GridLength(210) };
            ColumnDefinitions.Add(railCol);
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ======================== SIDEBAR (RTL RIGHT / LTR LEFT) ========================
            var railDock = new DockPanel { LastChildFill = true };
            railBorder = new Border
            {
                Background = pal.Rail,
                BorderBrush = pal.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(12, 16, 12, 12),
                Child = railDock
            };
            Grid.SetColumn(railBorder, 0);
            Children.Add(railBorder);

            // Brand Header
            var brandRow = new DockPanel { Margin = new Thickness(4, 0, 4, 14) };
            var logoBadge = new Border
            {
                Width = 34, Height = 34,
                CornerRadius = new CornerRadius(9),
                Background = new LinearGradientBrush(
                    Color.FromRgb(14, 165, 233),
                    Color.FromRgb(20, 184, 166),
                    45),
                Margin = new Thickness(0, 0, 10, 0),
                Child = MakeIcon(IcGrid, 17, Brushes.White, 2.0)
            };
            DockPanel.SetDock(logoBadge, Dock.Left);
            brandRow.Children.Add(logoBadge);

            var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brandText.Children.Add(Txt(L10n.T("نی‌هاب", "NiHUB"), 15.5, pal.Ink, FontWeights.Bold));
            brandText.Children.Add(Txt(L10n.T("مرکز کنترل ویجت‌ها", "Widget Control Center"), 10.5, pal.Sub, FontWeights.Normal));
            brandRow.Children.Add(brandText);
            DockPanel.SetDock(brandRow, Dock.Top);
            railDock.Children.Add(brandRow);

            // Live Host Summary Pill
            var liveRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            liveRow.Children.Add(new Ellipse
            {
                Width = 7, Height = 7,
                Fill = pal.Live,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            liveSummaryTxt = Txt("", 11, pal.Sub, FontWeights.Medium);
            liveRow.Children.Add(liveSummaryTxt);
            var livePill = new Border
            {
                Background = pal.Surface,
                BorderBrush = pal.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(2, 0, 2, 14),
                Child = liveRow
            };
            DockPanel.SetDock(livePill, Dock.Top);
            railDock.Children.Add(livePill);

            // Bottom Footer (Language Toggle + Theme Toggle + Safe Full Exit)
            var footerStack = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            footerStack.Children.Add(new Border
            {
                Height = 1,
                Background = pal.BorderSubtle,
                Margin = new Thickness(2, 0, 2, 10)
            });

            var langContent = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var langIc = MakeIcon(IcGlobe, 14, pal.AccentText, 1.8);
            langIc.Margin = new Thickness(0, 0, 7, 0);
            langContent.Children.Add(langIc);
            langContent.Children.Add(Txt(L10n.T("زبان: فارسی / EN", "Language: EN / فارسی"), 11.5, pal.Ink, FontWeights.SemiBold));
            langToggleBtn = PillButton(langContent, pal.Surface, pal.BorderSubtle, pal.SurfaceHover, 34, delegate
            {
                SwitchLanguage(L10n.IsEn ? "fa" : "en");
            });
            langToggleBtn.ToolTip = L10n.T("تغییر زبان رابط کاربری به انگلیسی (LTR)", "Switch interface language to Persian (RTL)");
            langToggleBtn.Margin = new Thickness(0, 0, 0, 6);
            footerStack.Children.Add(langToggleBtn);

            var themeContent = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            themeToggleIcon = MakeIcon(isDark ? IcSun : IcMoon, 14, pal.Sub, 1.8);
            themeToggleIcon.Margin = new Thickness(0, 0, 7, 0);
            themeToggleLabel = Txt(isDark ? L10n.T("حالت روشن پنل", "Light Panel") : L10n.T("حالت تاریک پنل", "Dark Panel"), 11.5, pal.Ink, FontWeights.Medium);
            themeContent.Children.Add(themeToggleIcon);
            themeContent.Children.Add(themeToggleLabel);
            themeToggleBtn = PillButton(themeContent, pal.Surface, pal.BorderSubtle, pal.SurfaceHover, 34, delegate
            {
                isDark = !isDark;
                if (store != null && store.Data != null)
                {
                    store.Data.DarkMode = isDark;
                    save();
                }
                NativeApp.ApplyManagerTheme(isDark);
                BuildShell();
                UpdateResponsiveLayout();
                SyncAllWidgets();
            });
            themeToggleBtn.Margin = new Thickness(0, 0, 0, 6);
            footerStack.Children.Add(themeToggleBtn);

            var exitContent = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var exitIc = MakeIcon(IcExit, 13.5, pal.Danger, 1.8);
            exitIc.Margin = new Thickness(0, 0, 7, 0);
            exitContent.Children.Add(exitIc);
            exitContent.Children.Add(Txt(L10n.T("خروج کامل از برنامه", "Quit NiHUB"), 11.5, pal.Danger, FontWeights.SemiBold));
            var exitBtn = PillButton(exitContent, pal.DangerSoft, Br(55, 244, 63, 94), Br(55, 244, 63, 94), 34, delegate
            {
                var owner = Window.GetWindow(this);
                if (MessageBox.Show(owner,
                    L10n.T("کل برنامهٔ NiHUB و تمام ویجت‌های باز بسته شوند؟\n(برای بستن یک ویجت، از راست‌کلیک همان ویجت استفاده کنید.)",
                           "Close NiHUB and all active widgets?\n(To close a single widget, right-click that widget.)"),
                    L10n.T("خروج کامل از NiHUB", "Quit NiHUB"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    NativeApp.Quit();
            });
            exitBtn.ToolTip = L10n.T("بستن کامل میزبان و همهٔ ویجت‌ها", "Close host and all widgets");
            footerStack.Children.Add(exitBtn);

            DockPanel.SetDock(footerStack, Dock.Bottom);
            railDock.Children.Add(footerStack);

            // Navigation Menu
            var navList = new StackPanel();
            AddNavItem(navList, "all", L10n.T("همهٔ ویجت‌ها", "All Widgets"), IcGrid);
            AddNavItem(navList, "active", L10n.T("در حال اجرا", "Running"), IcPulse);
            navList.Children.Add(NavDivider(L10n.T("دسته‌بندی‌ها", "Categories")));
            AddNavItem(navList, "time", L10n.T("ساعت و تقویم", "Time & Calendar"), IcDualCal);
            AddNavItem(navList, "system", L10n.T("سیستم و شبکه", "System & Network"), IcCpu);
            AddNavItem(navList, "media", L10n.T("صدا و کلیپ‌بورد", "Audio & Clipboard"), IcWave);
            AddNavItem(navList, "tools", L10n.T("ابزارها و داک", "Tools & Dock"), IcDock);
            navList.Children.Add(NavDivider(L10n.T("مدیریت", "Manage")));
            AddNavItem(navList, "prefs", L10n.T("تنظیمات و چیدمان", "Settings & Layout"), IcSliders);

            var navScroll = new ScrollViewer
            {
                Content = navList,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            railDock.Children.Add(navScroll);

            // ======================== MAIN WORKSPACE ========================
            var mainDock = new DockPanel { LastChildFill = true };
            Grid.SetColumn(mainDock, 1);
            Children.Add(mainDock);

            // Top Toolbar
            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            headingTxt = Txt(L10n.T("همهٔ ویجت‌ها", "All Widgets"), 18, pal.Ink, FontWeights.Bold);
            subHeadingTxt = Txt("", 11.5, pal.Sub, FontWeights.Normal);
            subHeadingTxt.Margin = new Thickness(0, 2, 0, 0);
            titleStack.Children.Add(headingTxt);
            titleStack.Children.Add(subHeadingTxt);
            Grid.SetColumn(titleStack, 0);
            topGrid.Children.Add(titleStack);

            topToolsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(topToolsPanel, 1);

            // Search Box
            var searchDock = new DockPanel { LastChildFill = true };
            var searchIc = MakeIcon(IcSearch, 14, pal.Muted, 1.9);
            searchIc.Margin = new Thickness(8, 0, 6, 0);
            DockPanel.SetDock(searchIc, Dock.Left);
            searchDock.Children.Add(searchIc);

            clearSearchBtn = new Button
            {
                Content = "×",
                Width = 22, Height = 22,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = pal.Sub,
                FontSize = 14, FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                Visibility = string.IsNullOrEmpty(searchQuery) ? Visibility.Collapsed : Visibility.Visible,
                Margin = new Thickness(0, 0, 4, 0)
            };
            clearSearchBtn.Click += delegate
            {
                searchInput.Text = "";
                searchInput.Focus();
            };
            DockPanel.SetDock(clearSearchBtn, Dock.Right);
            searchDock.Children.Add(clearSearchBtn);

            var searchOverlay = new Grid();
            searchPlaceholder = Txt(L10n.T("جست‌وجو (مثلاً تقویم دوگانه)...", "Search (e.g. Dual Calendar)..."), 11.5, pal.Muted, FontWeights.Normal);
            searchPlaceholder.VerticalAlignment = VerticalAlignment.Center;
            searchPlaceholder.IsHitTestVisible = false;
            searchPlaceholder.Visibility = string.IsNullOrEmpty(searchQuery) ? Visibility.Visible : Visibility.Collapsed;
            searchInput = new TextBox
            {
                Text = searchQuery,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = pal.Ink,
                CaretBrush = pal.AccentText,
                FontFamily = L10n.UiFont,
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0, 1, 2, 1)
            };
            searchInput.TextChanged += delegate
            {
                searchQuery = searchInput.Text ?? "";
                searchPlaceholder.Visibility = searchQuery.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                clearSearchBtn.Visibility = searchQuery.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                RefreshCardsView();
            };
            searchOverlay.Children.Add(searchPlaceholder);
            searchOverlay.Children.Add(searchInput);
            searchDock.Children.Add(searchOverlay);

            searchBoxBorder = new Border
            {
                Width = 216, Height = 34,
                CornerRadius = new CornerRadius(9),
                Background = pal.Surface,
                BorderBrush = pal.Border,
                BorderThickness = new Thickness(1),
                Child = searchDock
            };
            searchInput.GotKeyboardFocus += delegate { searchBoxBorder.BorderBrush = pal.Accent; };
            searchInput.LostKeyboardFocus += delegate { searchBoxBorder.BorderBrush = pal.Border; };
            topToolsPanel.Children.Add(searchBoxBorder);

            // Sort Pill ("فعال‌ها اول")
            sortBtn = PillButton(Txt(L10n.T("فعال‌ها اول", "Active First"), 11.5, pal.AccentText, FontWeights.SemiBold),
                pal.AccentSoft, pal.Accent, pal.AccentSoft, 34, delegate
                {
                    activeFirst = !activeFirst;
                    UpdateSortButtonStyle();
                    RefreshCardsView();
                });
            sortBtn.Margin = new Thickness(8, 0, 0, 0);
            sortBtn.Padding = new Thickness(11, 0, 11, 0);
            sortBtn.ToolTip = L10n.T("مرتب‌سازی ویجت‌های فعال در بالای فهرست", "Sort running widgets to the top");
            topToolsPanel.Children.Add(sortBtn);

            // Bulk Show/Hide Buttons
            showAllBtn = PillButton(Txt(L10n.T("نمایش همه", "Show All"), 11.5, pal.Ink, FontWeights.Medium),
                pal.Surface, pal.Border, pal.SurfaceHover, 34, delegate
                {
                    SetVisibleScope(true);
                });
            showAllBtn.Margin = new Thickness(8, 0, 0, 0);
            showAllBtn.Padding = new Thickness(11, 0, 11, 0);
            showAllBtn.ToolTip = L10n.T("باز کردن همهٔ ویجت‌های دستهٔ فعلی", "Show all widgets in current view");
            topToolsPanel.Children.Add(showAllBtn);

            hideAllBtn = PillButton(Txt(L10n.T("بستن همه", "Hide All"), 11.5, pal.Sub, FontWeights.Medium),
                pal.Surface, pal.Border, pal.SurfaceHover, 34, delegate
                {
                    SetVisibleScope(false);
                });
            hideAllBtn.Margin = new Thickness(6, 0, 0, 0);
            hideAllBtn.Padding = new Thickness(11, 0, 11, 0);
            hideAllBtn.ToolTip = L10n.T("بستن همهٔ ویجت‌های دستهٔ فعلی", "Hide all widgets in current view");
            topToolsPanel.Children.Add(hideAllBtn);

            topGrid.Children.Add(topToolsPanel);

            topBarBorder = new Border
            {
                Background = pal.TopBar,
                BorderBrush = pal.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(20, 12, 20, 12),
                Child = topGrid
            };
            DockPanel.SetDock(topBarBorder, Dock.Top);
            mainDock.Children.Add(topBarBorder);

            // Content Scroll Area — UniformGrid with Rows=0 stretches cleanly across full viewport width (never leaves an empty side column when scrollbar toggles!)
            bodyHost = new StackPanel { Margin = new Thickness(14, 14, 14, 18) };
            cardGrid = new UniformGrid
            {
                Columns = 3,
                Rows = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            emptyMsg = Txt(L10n.T("هیچ ویجتی با این جست‌وجو پیدا نشد.", "No widgets match this search."), 13, pal.Sub, FontWeights.Medium);
            emptyMsg.HorizontalAlignment = HorizontalAlignment.Center;
            emptyCard = new Border
            {
                Background = pal.Card,
                BorderBrush = pal.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(24, 34, 24, 34),
                Margin = new Thickness(5),
                Child = emptyMsg
            };

            viewport = new ScrollViewer
            {
                Content = bodyHost,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                CanContentScroll = false
            };
            viewport.SizeChanged += delegate { UpdateGridColumns(); };
            viewport.ScrollChanged += delegate(object s, ScrollChangedEventArgs e)
            {
                if (Math.Abs(e.ViewportWidthChange) > 0.5) UpdateGridColumns();
            };
            mainDock.Children.Add(viewport);

            // Build all widget cards once
            foreach (NativeWidget w in widgets)
            {
                var h = BuildCard(w);
                handles[w] = h;
            }

            UpdateSortButtonStyle();
            SelectNav(activeNav);
        }

        UIElement NavDivider(string label)
        {
            var tb = Txt(label, 10, pal.Muted, FontWeights.SemiBold);
            tb.Margin = new Thickness(10, 12, 8, 5);
            return tb;
        }

        void AddNavItem(StackPanel parent, string key, string label, string iconPath)
        {
            var rowDock = new DockPanel { LastChildFill = true };

            var ic = MakeIcon(iconPath, 15, pal.Sub, 1.8);
            ic.Margin = new Thickness(0, 0, 9, 0);
            ic.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(ic, Dock.Left);
            rowDock.Children.Add(ic);

            var badgeTxt = Txt("", 10.5, pal.Sub, FontWeights.SemiBold);
            badgeTxt.VerticalAlignment = VerticalAlignment.Center;
            var badgePill = new Border
            {
                Background = pal.Surface,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(7, 1, 7, 1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = badgeTxt,
                Visibility = key == "prefs" ? Visibility.Collapsed : Visibility.Visible
            };
            DockPanel.SetDock(badgePill, Dock.Right);
            rowDock.Children.Add(badgePill);

            var text = Txt(label, 12.5, pal.Sub, FontWeights.Medium);
            text.VerticalAlignment = VerticalAlignment.Center;
            rowDock.Children.Add(text);

            var row = new Border
            {
                Height = 36,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 1, 0, 2),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = rowDock
            };

            row.MouseEnter += delegate
            {
                if (activeNav != key) row.Background = pal.Surface;
            };
            row.MouseLeave += delegate
            {
                if (activeNav != key) row.Background = Brushes.Transparent;
            };
            row.MouseLeftButtonUp += delegate
            {
                SelectNav(key);
            };

            navRows[key] = row;
            navLabels[key] = text;
            navBadges[key] = badgeTxt;
            navBadgePills[key] = badgePill;
            navIcons[key] = ic;
            parent.Children.Add(row);
        }

        internal void SelectNav(string key)
        {
            activeNav = key;
            bool isPrefs = key == "prefs";

            foreach (var pair in navRows)
            {
                bool sel = pair.Key == activeNav;
                pair.Value.Background = sel ? pal.AccentSoft : Brushes.Transparent;
                pair.Value.BorderBrush = sel ? Br(70, 14, 165, 233) : Brushes.Transparent;
                navLabels[pair.Key].Foreground = sel ? pal.Ink : pal.Sub;
                navLabels[pair.Key].FontWeight = sel ? FontWeights.SemiBold : FontWeights.Medium;
                navIcons[pair.Key].Stroke = sel ? pal.AccentText : pal.Sub;
                if (pair.Key == "active")
                {
                    navBadgePills[pair.Key].Background = pal.LiveSoft;
                    navBadges[pair.Key].Foreground = pal.Live;
                }
                else
                {
                    navBadgePills[pair.Key].Background = sel ? pal.Accent : pal.Surface;
                    navBadges[pair.Key].Foreground = sel ? Brushes.White : pal.Sub;
                }
            }

            headingTxt.Text = NavTitle(key);
            topToolsPanel.Visibility = isPrefs ? Visibility.Collapsed : Visibility.Visible;
            viewport.ScrollToTop();

            if (isPrefs)
            {
                subHeadingTxt.Text = L10n.T("تنظیم زبان، رفتار میزبان، ظاهر پنل، چیدمان و پشتیبان تنظیمات", "Language, host behavior, panel appearance, layout and backup tools");
                bodyHost.Children.Clear();
                bodyHost.Children.Add(BuildPreferencesView());
            }
            else
            {
                RefreshCardsView();
            }
            UpdateSidebarCounts();
        }

        static string NavTitle(string key)
        {
            if (key == "active") return L10n.T("ویجت‌های در حال اجرا", "Running Widgets");
            if (key == "time") return L10n.T("ساعت و تقویم", "Time & Calendar");
            if (key == "system") return L10n.T("سیستم و شبکه", "System & Network");
            if (key == "media") return L10n.T("صدا و کلیپ‌بورد", "Audio & Clipboard");
            if (key == "tools") return L10n.T("ابزارها و داک", "Tools & Dock");
            if (key == "prefs") return L10n.T("تنظیمات و چیدمان", "Settings & Layout");
            return L10n.T("همهٔ ویجت‌ها", "All Widgets");
        }

        void UpdateSortButtonStyle()
        {
            if (sortBtn == null) return;
            var tb = sortBtn.Content as TextBlock;
            if (tb != null) tb.Foreground = activeFirst ? pal.AccentText : pal.Sub;
            sortBtn.Background = activeFirst ? pal.AccentSoft : pal.Surface;
            sortBtn.BorderBrush = activeFirst ? pal.Accent : pal.Border;
        }

        void SetVisibleScope(bool visible)
        {
            var matched = GetMatchingWidgets();
            if (matched.Count == 0) return;
            if (!visible && matched.Count(w => w.IsVisible) > 4)
            {
                var owner = Window.GetWindow(this);
                int liveCnt = matched.Count(w => w.IsVisible);
                if (MessageBox.Show(owner,
                    L10n.T(Persian.Digits(liveCnt) + " ویجت در این بخش بسته شوند؟", "Hide " + liveCnt + " widgets in this view?"),
                    L10n.T("بستن ویجت‌ها", "Hide Widgets"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                    return;
            }
            foreach (NativeWidget w in matched)
            {
                w.Enabled = visible;
                if (visible) w.ShowWidget();
                else if (w.IsVisible) w.Hide();
            }
            save();
            SyncAllWidgets();
        }

        List<NativeWidget> GetMatchingWidgets()
        {
            string q = NormalizePersian(searchQuery.Trim());
            var list = new List<NativeWidget>();
            foreach (NativeWidget w in widgets)
            {
                WidgetMeta meta = MetaFor(w);
                if (activeNav == "active" && !w.IsVisible) continue;
                if (activeNav != "all" && activeNav != "active" && activeNav != "prefs" && meta.Group != activeNav) continue;
                if (q.Length > 0)
                {
                    string hay = NormalizePersian(w.Title + " " + L10n.WidgetTitle(w.Id, w.Title) + " " + w.Id + " " + meta.Subtitle + " " + meta.Keywords);
                    if (hay.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                }
                list.Add(w);
            }
            return list
                .OrderByDescending(w => activeFirst && w.IsVisible ? 1 : 0)
                .ThenBy(w => MetaFor(w).SortRank)
                .ThenBy(w => w.Order)
                .ToList();
        }

        void RefreshCardsView()
        {
            if (activeNav == "prefs") return;
            var matched = GetMatchingWidgets();

            bodyHost.Children.Clear();
            cardGrid.Children.Clear();

            if (matched.Count == 0)
            {
                bodyHost.Children.Add(emptyCard);
            }
            else
            {
                foreach (NativeWidget w in matched)
                {
                    CardHandle h;
                    if (handles.TryGetValue(w, out h))
                    {
                        h.Sync();
                        cardGrid.Children.Add(h.Root);
                    }
                }
                bodyHost.Children.Add(cardGrid);
                UpdateGridColumns();
            }

            int activeInView = matched.Count(w => w.IsVisible);
            subHeadingTxt.Text = L10n.T(
                Persian.Digits(matched.Count) + " ویجت · " + Persian.Digits(activeInView) + " فعال روی دسکتاپ",
                matched.Count + " widgets · " + activeInView + " active on desktop");
        }

        void UpdateSidebarCounts()
        {
            int total = widgets.Count;
            int live = widgets.Count(w => w.IsVisible);
            if (liveSummaryTxt != null)
                liveSummaryTxt.Text = L10n.T(
                    Persian.Digits(live) + " از " + Persian.Digits(total) + " ویجت فعال",
                    live + " of " + total + " widgets active");

            SetNavCount("all", total);
            SetNavCount("active", live);
            SetNavCount("time", widgets.Count(w => MetaFor(w).Group == "time"));
            SetNavCount("system", widgets.Count(w => MetaFor(w).Group == "system"));
            SetNavCount("media", widgets.Count(w => MetaFor(w).Group == "media"));
            SetNavCount("tools", widgets.Count(w => MetaFor(w).Group == "tools"));
        }

        void SetNavCount(string key, int value)
        {
            TextBlock tb;
            if (navBadges.TryGetValue(key, out tb))
                tb.Text = L10n.Num(value);
        }

        public void SyncWidget(NativeWidget widget)
        {
            if (widget == null) return;
            CardHandle h;
            if (handles.TryGetValue(widget, out h)) h.Sync();
            UpdateSidebarCounts();
            if (activeNav == "active")
                RefreshCardsView();
            else if (activeNav != "prefs")
            {
                var matched = GetMatchingWidgets();
                int activeInView = matched.Count(w => w.IsVisible);
                subHeadingTxt.Text = L10n.T(
                    Persian.Digits(matched.Count) + " ویجت · " + Persian.Digits(activeInView) + " فعال روی دسکتاپ",
                    matched.Count + " widgets · " + activeInView + " active on desktop");
            }
        }

        public void SyncAllWidgets()
        {
            foreach (var h in handles.Values) h.Sync();
            UpdateSidebarCounts();
            if (activeNav != "prefs") RefreshCardsView();
        }

        public void Reload()
        {
            SyncAllWidgets();
        }

        void UpdateResponsiveLayout()
        {
            if (ActualWidth <= 0) return;
            bool compact = ActualWidth < 920;
            double desiredRail = compact ? 182 : 210;
            if (Math.Abs(railCol.Width.Value - desiredRail) > 0.5)
                railCol.Width = new GridLength(desiredRail);

            if (searchBoxBorder != null)
                searchBoxBorder.Width = ActualWidth < 960 ? 156 : 216;
            if (showAllBtn != null && hideAllBtn != null)
                showAllBtn.Visibility = hideAllBtn.Visibility = ActualWidth < 890 ? Visibility.Collapsed : Visibility.Visible;

            UpdateGridColumns();
        }

        void UpdateGridColumns()
        {
            if (cardGrid == null) return;
            double rail = railCol != null ? railCol.Width.Value : 210;
            double vpW = viewport != null && viewport.ViewportWidth > 200
                ? viewport.ViewportWidth
                : Math.Max(300, ActualWidth - rail - SystemParameters.VerticalScrollBarWidth);
            double usable = Math.Max(260, vpW - 28);

            int cols = usable >= 1040 ? 4 : (usable >= 690 ? 3 : (usable >= 440 ? 2 : 1));
            if (cardGrid.Columns != cols) cardGrid.Columns = cols;
        }

        CardHandle BuildCard(NativeWidget widget)
        {
            WidgetMeta meta = MetaFor(widget);
            Brush catColor = CategoryAccent(meta.Group);
            Brush catSoft = CategoryAccentSoft(meta.Group);

            var handle = new CardHandle { Widget = widget, Meta = meta };

            // Top accent line (visible when active)
            handle.TopStripe = new Border
            {
                Height = 2.5,
                CornerRadius = new CornerRadius(12, 12, 0, 0),
                Background = pal.Live,
                Opacity = 0
            };

            var contentStack = new StackPanel { Margin = new Thickness(12, 11, 12, 10) };

            // ---- Row 1: Icon + Title/Subtitle + Pill Switch ----
            var topRow = new DockPanel { LastChildFill = true };

            var iconBox = new Border
            {
                Width = 36, Height = 36,
                CornerRadius = new CornerRadius(9),
                Background = catSoft,
                BorderBrush = Br(55, ((SolidColorBrush)catColor).Color.R, ((SolidColorBrush)catColor).Color.G, ((SolidColorBrush)catColor).Color.B),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = MakeIcon(meta.IconData, 17, catColor, 1.85)
            };
            DockPanel.SetDock(iconBox, Dock.Left);
            topRow.Children.Add(iconBox);

            // Toggle Switch (iOS/Win11 pill)
            handle.SwitchThumb = new Border
            {
                Width = 16, Height = 16,
                CornerRadius = new CornerRadius(8),
                Background = pal.Thumb,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(3, 0, 3, 0)
            };
            handle.SwitchTrack = new Border
            {
                Width = 40, Height = 22,
                CornerRadius = new CornerRadius(11),
                Background = pal.SwitchOff,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                FlowDirection = FlowDirection.LeftToRight,
                ToolTip = L10n.T("فعال / غیرفعال کردن این ویجت", "Show / hide this widget"),
                Child = handle.SwitchThumb
            };
            handle.SwitchTrack.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (widget.IsVisible)
                {
                    widget.Enabled = false;
                    widget.Hide();
                }
                else
                {
                    widget.ShowWidget();
                }
                save();
                SyncWidget(widget);
            };
            DockPanel.SetDock(handle.SwitchTrack, Dock.Right);
            topRow.Children.Add(handle.SwitchTrack);

            var titleCol = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            string cardTitle = L10n.WidgetTitle(widget.Id, widget.Title);
            var titleTxt = Txt(cardTitle, 13, pal.Ink, FontWeights.SemiBold);
            titleTxt.TextTrimming = TextTrimming.CharacterEllipsis;
            var subTxt = Txt(meta.Subtitle, 10.5, pal.Sub, FontWeights.Normal);
            subTxt.TextTrimming = TextTrimming.CharacterEllipsis;
            subTxt.Margin = new Thickness(0, 2, 0, 0);
            titleCol.Children.Add(titleTxt);
            titleCol.Children.Add(subTxt);
            topRow.Children.Add(titleCol);
            contentStack.Children.Add(topRow);

            // Hairline divider
            contentStack.Children.Add(new Border
            {
                Height = 1,
                Background = pal.BorderSubtle,
                Margin = new Thickness(0, 11, 0, 9)
            });

            // ---- Row 2: Scale Stepper + Pin + Settings ----
            var ctrlRow = new DockPanel { LastChildFill = false };

            // Compact Scale Stepper (- 100% +)
            var stepperPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var minusBtn = MiniIconBtn("−", L10n.T("کوچک‌تر (۱۰٪−)", "Smaller (-10%)"), delegate
            {
                int cur = (int)Math.Round(widget.Position.Scale * 100);
                int next = Math.Max(50, cur - 10);
                widget.SetScalePercent(next);
                handle.Sync();
            });
            handle.PctLabel = Txt(L10n.T("۱۰۰٪", "100%"), 11, pal.Ink, FontWeights.SemiBold);
            handle.PctLabel.VerticalAlignment = VerticalAlignment.Center;
            handle.PctLabel.MinWidth = 34;
            handle.PctLabel.TextAlignment = TextAlignment.Center;
            var pctBtn = new Button
            {
                Content = handle.PctLabel,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(3, 0, 3, 0),
                Height = 26,
                Cursor = Cursors.Hand,
                ToolTip = L10n.T("کلیک برای بازنشانی اندازه به ۱۰۰٪", "Click to reset scale to 100%")
            };
            pctBtn.Template = CleanButtonTemplate(6, pal.SurfaceHover);
            pctBtn.Click += delegate
            {
                widget.SetScalePercent(100);
                handle.Sync();
            };
            var plusBtn = MiniIconBtn("+", L10n.T("بزرگ‌تر (۱۰٪+)", "Larger (+10%)"), delegate
            {
                int cur = (int)Math.Round(widget.Position.Scale * 100);
                int next = Math.Min(200, cur + 10);
                widget.SetScalePercent(next);
                handle.Sync();
            });
            stepperPanel.Children.Add(minusBtn);
            stepperPanel.Children.Add(pctBtn);
            stepperPanel.Children.Add(plusBtn);

            var stepperBox = new Border
            {
                Background = pal.Surface,
                BorderBrush = pal.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(2, 0, 2, 0),
                Child = stepperPanel
            };
            DockPanel.SetDock(stepperBox, Dock.Left);
            ctrlRow.Children.Add(stepperBox);

            // Right actions: Pin + Settings
            var actionBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            handle.PinIcon = MakeIcon(IcPin, 13, pal.Sub, 1.8);
            handle.PinBtn = PillButton(handle.PinIcon, pal.Surface, pal.BorderSubtle, pal.SurfaceHover, 28, delegate
            {
                widget.Position.Pinned = !widget.Position.Pinned;
                widget.Topmost = widget.Position.Pinned;
                save();
                handle.Sync();
            });
            handle.PinBtn.Width = 30;
            handle.PinBtn.Padding = new Thickness(0);
            handle.PinBtn.ToolTip = L10n.T("سنجاق روی پنجره‌ها", "Pin above windows");
            actionBtns.Children.Add(handle.PinBtn);

            if (widget.HasSettings)
            {
                var cfgContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var gearIc = MakeIcon(IcGear, 12.5, pal.Sub, 1.8);
                gearIc.Margin = new Thickness(0, 0, 5, 0);
                cfgContent.Children.Add(gearIc);
                cfgContent.Children.Add(Txt(L10n.T("تنظیمات", "Settings"), 11, pal.Ink, FontWeights.Medium));
                var cfgBtn = PillButton(cfgContent, pal.Surface, pal.BorderSubtle, pal.SurfaceHover, 28, delegate
                {
                    widget.OpenSettings();
                });
                cfgBtn.Padding = new Thickness(8, 0, 8, 0);
                cfgBtn.Margin = new Thickness(6, 0, 0, 0);
                cfgBtn.ToolTip = L10n.T("باز کردن پنجرهٔ تنظیمات " + widget.Title, "Open settings for " + cardTitle);
                actionBtns.Children.Add(cfgBtn);
            }

            DockPanel.SetDock(actionBtns, Dock.Right);
            ctrlRow.Children.Add(actionBtns);
            contentStack.Children.Add(ctrlRow);

            var innerStack = new StackPanel();
            innerStack.Children.Add(handle.TopStripe);
            innerStack.Children.Add(contentStack);

            handle.Root = new Border
            {
                Background = pal.Card,
                BorderBrush = pal.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(5),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
                Child = innerStack
            };

            handle.Root.MouseEnter += delegate
            {
                handle.Root.Background = pal.CardHover;
                if (!widget.IsVisible) handle.Root.BorderBrush = pal.Accent;
            };
            handle.Root.MouseLeave += delegate
            {
                handle.Sync();
            };

            handle.Sync = delegate
            {
                bool active = widget.IsVisible;
                handle.Root.Background = active ? pal.CardActive : pal.Card;
                handle.Root.BorderBrush = active ? Br(135, 16, 185, 129) : pal.Border;
                handle.TopStripe.Opacity = active ? 1.0 : 0.0;

                handle.SwitchTrack.Background = active ? pal.Live : pal.SwitchOff;
                handle.SwitchThumb.HorizontalAlignment = active ? HorizontalAlignment.Right : HorizontalAlignment.Left;

                int pct = (int)Math.Round(widget.Position.Scale * 100);
                handle.PctLabel.Text = L10n.Num(pct) + L10n.T("٪", "%");
                handle.PctLabel.Foreground = pct == 100 ? pal.Sub : pal.AccentText;

                bool pinned = widget.Position.Pinned;
                handle.PinBtn.Background = pinned ? pal.AccentSoft : pal.Surface;
                handle.PinBtn.BorderBrush = pinned ? pal.Accent : pal.BorderSubtle;
                handle.PinIcon.Stroke = pinned ? pal.AccentText : pal.Sub;
                handle.PinBtn.ToolTip = pinned
                    ? L10n.T("سنجاق‌شده روی پنجره‌ها (کلیک برای آزاد کردن)", "Pinned on top (click to unpin)")
                    : L10n.T("سنجاق روی پنجره‌ها", "Pin above windows");
            };

            DependencyPropertyChangedEventHandler visChanged = delegate { SyncWidget(widget); };
            handle.Root.Loaded += delegate
            {
                widget.IsVisibleChanged -= visChanged;
                widget.IsVisibleChanged += visChanged;
                handle.Sync();
            };
            handle.Root.Unloaded += delegate
            {
                widget.IsVisibleChanged -= visChanged;
            };

            handle.Sync();
            return handle;
        }

        UIElement BuildPreferencesView()
        {
            var grid = new Grid { MaxWidth = 920, HorizontalAlignment = HorizontalAlignment.Stretch };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // ---- Card 1: Host Behavior & Language ----
            var behavior = new StackPanel();
            behavior.Children.Add(PrefHeading(L10n.T("زبان، رفتار میزبان و ظاهر", "Language, Behavior & Appearance"), IcSliders));

            // Language selector segmented pills
            var langRow = new DockPanel { Margin = new Thickness(0, 12, 0, 10) };
            var langPills = new StackPanel { Orientation = Orientation.Horizontal };
            bool isEn = L10n.IsEn;
            var faBtn = PillButton(Txt("فارسی", 11.5, !isEn ? Brushes.White : pal.Ink, FontWeights.SemiBold),
                !isEn ? pal.Accent : pal.Surface, !isEn ? pal.Accent : pal.Border, !isEn ? pal.Accent : pal.SurfaceHover, 30,
                delegate { SwitchLanguage("fa"); });
            faBtn.Padding = new Thickness(12, 0, 12, 0);
            var enBtn = PillButton(Txt("English", 11.5, isEn ? Brushes.White : pal.Ink, FontWeights.SemiBold),
                isEn ? pal.Accent : pal.Surface, isEn ? pal.Accent : pal.Border, isEn ? pal.Accent : pal.SurfaceHover, 30,
                delegate { SwitchLanguage("en"); });
            enBtn.Padding = new Thickness(12, 0, 12, 0);
            enBtn.Margin = new Thickness(6, 0, 0, 0);
            langPills.Children.Add(faBtn);
            langPills.Children.Add(enBtn);
            DockPanel.SetDock(langPills, Dock.Right);
            langRow.Children.Add(langPills);
            var langLbl = Txt(L10n.T("زبان رابط کاربری", "Interface language"), 12.5, pal.Ink, FontWeights.Medium);
            langLbl.VerticalAlignment = VerticalAlignment.Center;
            langRow.Children.Add(langLbl);
            behavior.Children.Add(langRow);

            var onTop = new CheckBox
            {
                Content = L10n.T("سنجاق کردن همهٔ ویجت‌ها روی پنجره‌ها", "Pin all widgets above windows"),
                IsChecked = widgets.Count > 0 && widgets.All(w => w.Position.Pinned),
                Foreground = pal.Ink,
                FontFamily = L10n.UiFont,
                FontSize = 12.5,
                Margin = new Thickness(0, 4, 0, 10)
            };
            onTop.Click += delegate
            {
                bool pin = onTop.IsChecked == true;
                foreach (NativeWidget w in widgets) { w.Position.Pinned = pin; w.Topmost = pin; }
                save();
                SyncAllWidgets();
            };
            behavior.Children.Add(onTop);

            var seconds = new CheckBox
            {
                Content = L10n.T("نمایش ثانیه در ساعت دیجیتال", "Show seconds on digital clock"),
                IsChecked = store.Data.ShowSeconds,
                Foreground = pal.Ink,
                FontFamily = L10n.UiFont,
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 14)
            };
            seconds.Click += delegate { store.Data.ShowSeconds = seconds.IsChecked == true; save(); };
            behavior.Children.Add(seconds);

            var fontRow = new DockPanel { Margin = new Thickness(0, 2, 0, 6) };
            var fontVal = Txt(L10n.Num(store.Data.WidgetFontScale) + L10n.T("٪", "%"), 11.5, pal.AccentText, FontWeights.SemiBold);
            var fontResetBtn = new Button
            {
                Content = fontVal,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 0, 4, 0),
                Cursor = Cursors.Hand,
                ToolTip = L10n.T("کلیک برای بازنشانی به ۱۰۰٪", "Click to reset to 100%")
            };
            fontResetBtn.Template = CleanButtonTemplate(6, pal.SurfaceHover);
            DockPanel.SetDock(fontResetBtn, Dock.Right);
            fontRow.Children.Add(fontResetBtn);
            fontRow.Children.Add(Txt(L10n.T("اندازهٔ فونت همهٔ ویجت‌ها", "All widgets font size"), 12, pal.Sub, FontWeights.Normal));
            behavior.Children.Add(fontRow);

            var fontSlider = new Slider
            {
                Minimum = 75, Maximum = 160,
                Value = store.Data.WidgetFontScale,
                TickFrequency = 5,
                SmallChange = 5,
                LargeChange = 10,
                IsSnapToTickEnabled = true,
                IsMoveToPointEnabled = true
            };
            Action<int> applyAllFonts = delegate(int pct)
            {
                store.Data.WidgetFontScale = Math.Max(75, Math.Min(160, pct));
                fontVal.Text = L10n.Num(store.Data.WidgetFontScale) + L10n.T("٪", "%");
                foreach (var w in widgets) w.ApplyGlobalFontScale();
            };
            fontSlider.ValueChanged += delegate { applyAllFonts((int)Math.Round(fontSlider.Value)); };
            fontSlider.LostMouseCapture += delegate { save(); };
            fontSlider.KeyUp += delegate { save(); };
            fontResetBtn.Click += delegate
            {
                fontSlider.Value = 100;
                applyAllFonts(100);
                save();
            };
            behavior.Children.Add(fontSlider);

            var card1 = PrefCard(behavior);
            Grid.SetColumn(card1, 0);
            Grid.SetRow(card1, 0);
            grid.Children.Add(card1);

            // ---- Card 2: Desktop Layout & Migration Tools ----
            var tools = new StackPanel();
            tools.Children.Add(PrefHeading(L10n.T("ابزارهای چیدمان و انتقال", "Layout & Migration Tools"), IcGrid));
            tools.Children.Add(Txt(L10n.T("مرتب‌سازی ویجت‌های باز روی دسکتاپ یا بازیابی چیدمان نسخهٔ قبلی:", "Arrange active desktop widgets or import layout from legacy GadgetHub:"), 11.5, pal.Sub, FontWeights.Normal));

            var toolBtns = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };

            var arrangeBtn = PillButton(Txt(L10n.T("مرتب‌سازی خودکار ویجت‌های فعال", "Auto-arrange active widgets"), 12, pal.Ink, FontWeights.Medium),
                pal.Surface, pal.Border, pal.SurfaceHover, 36, delegate
                {
                    NativeApp.ArrangeActiveWidgets();
                });
            arrangeBtn.Margin = new Thickness(0, 0, 0, 8);
            toolBtns.Children.Add(arrangeBtn);

            var pullBtn = PillButton(Txt(L10n.T("برگرداندن ویجت‌های خارج از صفحه به نمایشگر", "Bring off-screen widgets back"), 12, pal.Ink, FontWeights.Medium),
                pal.Surface, pal.Border, pal.SurfaceHover, 36, delegate
                {
                    NativeApp.BringAllOnScreen();
                });
            pullBtn.Margin = new Thickness(0, 0, 0, 8);
            toolBtns.Children.Add(pullBtn);

            var impBtn = PillButton(Txt(L10n.T("درون‌ریزی چیدمان و تنظیمات از GadgetHub قدیمی", "Import layout from legacy GadgetHub"), 12, Brushes.White, FontWeights.SemiBold),
                pal.Accent, pal.Accent, Br("#0284C7"), 36, delegate
                {
                    int imported = LegacyImporter.ImportReadOnly(store, widgets);
                    save();
                    foreach (NativeWidget w in widgets)
                    {
                        if (w.Enabled) w.ShowWidget();
                        else if (w.IsVisible) w.Hide();
                    }
                    SyncAllWidgets();
                    var owner = Window.GetWindow(this);
                    MessageBox.Show(owner,
                        imported > 0
                            ? L10n.T("چیدمان و تنظیمات " + Persian.Digits(imported) + " ویجت از نسخهٔ قبلی وارد شد.", "Imported layout and settings for " + imported + " widgets.")
                            : L10n.T("فایل تنظیمات نسخهٔ قبلی (GadgetHub) پیدا نشد.", "Legacy GadgetHub settings file was not found."),
                        L10n.T("درون‌ریزی تنظیمات", "Import Settings"), MessageBoxButton.OK, MessageBoxImage.Information);
                });
            toolBtns.Children.Add(impBtn);
            tools.Children.Add(toolBtns);

            var card2 = PrefCard(tools);
            Grid.SetColumn(card2, 2);
            Grid.SetRow(card2, 0);
            grid.Children.Add(card2);

            // ---- Card 3 (Span): Host Status & Data Folder ----
            var info = new StackPanel();
            info.Children.Add(PrefHeading(L10n.T("وضعیت میزبان بومی", "Native Host Status"), IcCpu));

            var statsGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 12, 0, 12) };
            int liveCnt = widgets.Count(w => w.IsVisible);
            statsGrid.Children.Add(StatTile(L10n.T("ویجت‌های فعال", "Active Widgets"),
                L10n.T(Persian.Digits(liveCnt) + " از " + Persian.Digits(widgets.Count), liveCnt + " of " + widgets.Count), pal.Live));
            statsGrid.Children.Add(StatTile(L10n.T("موتور اجرا", "Engine"), L10n.T("WPF بومی · بدون WebView2", "Native WPF · Zero WebView2"), pal.AccentText));
            statsGrid.Children.Add(StatTile(L10n.T("نسخهٔ میزبان", "Host Version"), L10n.T("NiHUB Native ۲.۲", "NiHUB Native 2.2"), pal.Ink));
            info.Children.Add(statsGrid);

            var pathRow = new DockPanel();
            var openDirBtn = PillButton(Txt(L10n.T("باز کردن پوشه", "Open Folder"), 11.5, pal.Ink, FontWeights.Medium),
                pal.Surface, pal.Border, pal.SurfaceHover, 32, delegate
                {
                    try
                    {
                        string dir = IoPath.GetDirectoryName(store.FileName);
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                            Process.Start("explorer.exe", dir);
                    }
                    catch { }
                });
            openDirBtn.Padding = new Thickness(12, 0, 12, 0);
            DockPanel.SetDock(openDirBtn, Dock.Right);
            pathRow.Children.Add(openDirBtn);

            var pathTxt = Txt(store.FileName, 11, pal.Sub, FontWeights.Normal);
            pathTxt.FontFamily = Mono;
            pathTxt.FlowDirection = FlowDirection.LeftToRight;
            pathTxt.VerticalAlignment = VerticalAlignment.Center;
            pathTxt.TextTrimming = TextTrimming.CharacterEllipsis;
            pathTxt.Margin = new Thickness(0, 0, 10, 0);
            pathTxt.ToolTip = store.FileName;
            pathRow.Children.Add(pathTxt);
            info.Children.Add(pathRow);

            var card3 = PrefCard(info);
            Grid.SetColumn(card3, 0);
            Grid.SetColumnSpan(card3, 3);
            Grid.SetRow(card3, 2);
            grid.Children.Add(card3);

            return grid;
        }

        Border PrefCard(UIElement child)
        {
            return new Border
            {
                Background = pal.Card,
                BorderBrush = pal.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 15, 16, 16),
                Child = child
            };
        }

        UIElement PrefHeading(string title, string iconData)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            var ic = MakeIcon(iconData, 15, pal.AccentText, 1.9);
            ic.Margin = new Thickness(0, 0, 8, 0);
            sp.Children.Add(ic);
            sp.Children.Add(Txt(title, 13.5, pal.Ink, FontWeights.Bold));
            return sp;
        }

        Border StatTile(string label, string val, Brush valBrush)
        {
            var sp = new StackPanel();
            sp.Children.Add(Txt(label, 10.5, pal.Muted, FontWeights.Normal));
            var v = Txt(val, 13, valBrush, FontWeights.Bold);
            v.Margin = new Thickness(0, 3, 0, 0);
            sp.Children.Add(v);
            return new Border
            {
                Background = pal.Surface,
                BorderBrush = pal.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 8, 0),
                Child = sp
            };
        }

        Button MiniIconBtn(string glyph, string tip, Action onClick)
        {
            var btn = new Button
            {
                Content = glyph,
                Width = 24, Height = 26,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = pal.Sub,
                FontFamily = Theme.Font,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                ToolTip = tip
            };
            btn.Template = CleanButtonTemplate(6, pal.SurfaceHover);
            btn.Click += delegate { onClick(); };
            return btn;
        }

        Button PillButton(object content, Brush bg, Brush border, Brush hoverBg, double height, Action onClick)
        {
            var btn = new Button
            {
                Content = content,
                Height = height,
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 0, 10, 0),
                Cursor = Cursors.Hand,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            btn.Template = CleanButtonTemplate(8, hoverBg);
            btn.Click += delegate { onClick(); };
            return btn;
        }

        static ControlTemplate CleanButtonTemplate(double radius, Brush hoverBg)
        {
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "Bd";
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, hoverBg, "Bd"));
            tpl.Triggers.Add(hover);

            var press = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            press.Setters.Add(new Setter(UIElement.OpacityProperty, 0.78, "Bd"));
            tpl.Triggers.Add(press);

            return tpl;
        }

        static VectorPath MakeIcon(string data, double size, Brush stroke, double thickness)
        {
            return new VectorPath
            {
                Data = Geometry.Parse(data),
                Width = size, Height = size,
                Stretch = Stretch.Uniform,
                Stroke = stroke,
                StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Fill = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
        }

        static TextBlock Txt(string text, double size, Brush brush, FontWeight weight)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = L10n.UiFont,
                FontSize = size,
                Foreground = brush,
                FontWeight = weight
            };
        }

        static string NormalizePersian(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('ي', 'ی').Replace('ك', 'ک').Replace('\u200c', ' ');
        }

        Brush CategoryAccent(string group)
        {
            if (group == "time") return Br("#38BDF8");
            if (group == "system") return Br("#10B981");
            if (group == "media") return Br("#F59E0B");
            return Br("#A78BFA");
        }

        Brush CategoryAccentSoft(string group)
        {
            byte a = isDark ? (byte)32 : (byte)24;
            if (group == "time") return Br(a, 56, 189, 248);
            if (group == "system") return Br(a, 16, 185, 129);
            if (group == "media") return Br(a, 245, 158, 11);
            return Br(a, 167, 139, 250);
        }

        static WidgetMeta MetaFor(NativeWidget w)
        {
            string id = w.Id ?? "";
            switch (id)
            {
                // ---- Time & Calendars (Dual Calendar prominently at top!) ----
                case "dualcalendar":
                    return new WidgetMeta { Group = "time", SortRank = 1, IconData = IcDualCal, Subtitle = L10n.T("شمسی و میلادی هم‌زمان", "Shamsi & Gregorian side by side"), Keywords = "تقویم دوتایی دوگانه شمسی میلادی جلالی dual calendar" };
                case "flipclock":
                    return new WidgetMeta { Group = "time", SortRank = 2, IconData = IcClock, Subtitle = L10n.T("ساعت مکانیکی ورق‌خور", "Mechanical split-flap clock"), Keywords = "ساعت فلیپ ورق خور flip clock" };
                case "shamsi":
                    return new WidgetMeta { Group = "time", SortRank = 3, IconData = IcCalendar, Subtitle = L10n.T("تقویم کامل هجری شمسی", "Full Persian Jalali calendar"), Keywords = "تقویم شمسی فارسی جلالی shamsi" };
                case "customcalendar":
                    return new WidgetMeta { Group = "time", SortRank = 4, IconData = IcCalendar, Subtitle = L10n.T("تقویم میلادی با نمای ماهانه", "Monthly Gregorian calendar"), Keywords = "تقویم میلادی انگلیسی gregorian custom calendar" };
                case "analogclock":
                    return new WidgetMeta { Group = "time", SortRank = 5, IconData = IcClock, Subtitle = L10n.T("ساعت عقربه‌ای کلاسیک", "Classic analog watch face"), Keywords = "ساعت عقربه ای آنالوگ analog clock" };
                case "cyberclock":
                    return new WidgetMeta { Group = "time", SortRank = 6, IconData = IcClock, Subtitle = L10n.T("ساعت نئونی CRT سایبرپانک", "Neon CRT cyberpunk clock"), Keywords = "ساعت سایبر نئون دیجیتال cyber clock" };
                case "clock":
                    return new WidgetMeta { Group = "time", SortRank = 7, IconData = IcClock, Subtitle = L10n.T("ساعت دیجیتال ساده و سبک", "Minimal lightweight digital clock"), Keywords = "ساعت دیجیتال ساده clock" };
                case "calendar":
                    return new WidgetMeta { Group = "time", SortRank = 8, IconData = IcCalendar, Subtitle = L10n.T("کارت روزشمار فشرده", "Compact day counter card"), Keywords = "تقویم روزشمار ساده calendar" };

                // ---- System & Network ----
                case "monitor":
                    return new WidgetMeta { Group = "system", SortRank = 11, IconData = IcCpu, Subtitle = L10n.T("پایش پردازنده، رم، GPU و شبکه", "CPU, RAM, GPU & network monitor"), Keywords = "مانیتور سیستم پردازنده رم سی پی یو گرافیک monitor cpu ram gpu" };
                case "All_CPU_Meter":
                    return new WidgetMeta { Group = "system", SortRank = 12, IconData = IcCpu, Subtitle = L10n.T("نمودار لحظه‌ای هسته‌های CPU", "Live per-core CPU meter"), Keywords = "پردازنده هسته سی پی یو cpu meter" };
                case "topfive10":
                    return new WidgetMeta { Group = "system", SortRank = 13, IconData = IcPulse, Subtitle = L10n.T("پنج پردازش پرمصرف سیستم", "Top 5 resource-heavy processes"), Keywords = "پرمصرف ترین پردازش ها top five process" };
                case "Drives_Meter":
                    return new WidgetMeta { Group = "system", SortRank = 14, IconData = IcDrive, Subtitle = L10n.T("وضعیت فضای درایوها و دیسک‌ها", "Drive space & disk usage bars"), Keywords = "درایو هارد دیسک فضا drives meter" };
                case "disks":
                    return new WidgetMeta { Group = "system", SortRank = 15, IconData = IcDrive, Subtitle = L10n.T("نمای سریع فضای ذخیره‌سازی", "Quick storage overview"), Keywords = "دیسک درایو حافظه disks" };
                case "network":
                    return new WidgetMeta { Group = "system", SortRank = 16, IconData = IcWifi, Subtitle = L10n.T("کلید سریع آداپتورهای شبکه", "One-click network adapter toggles"), Keywords = "شبکه وای فای آداپتور اینترنت network netswitch" };
                case "ipinfo":
                    return new WidgetMeta { Group = "system", SortRank = 17, IconData = IcGlobe, Subtitle = L10n.T("نمایش آی‌پی عمومی و کشور", "Public IP address & country"), Keywords = "آی پی کشور وی پی ان ip info" };

                // ---- Audio, Clipboard & Notes ----
                case "wavevolume":
                    return new WidgetMeta { Group = "media", SortRank = 21, IconData = IcWave, Subtitle = L10n.T("کنترل صدا با موج زنده", "Volume control with live wave"), Keywords = "صدا ولوم موج اکولایزر wave volume" };
                case "sounddeck":
                    return new WidgetMeta { Group = "media", SortRank = 22, IconData = IcSpeaker, Subtitle = L10n.T("میکسر خروجی و میکروفون", "Output & microphone mixer"), Keywords = "صدا میکروفون ولوم sounddeck" };
                case "audiooutput":
                    return new WidgetMeta { Group = "media", SortRank = 23, IconData = IcSpeaker, Subtitle = L10n.T("تغییر سریع خروجی صوتی", "Quick audio output switcher"), Keywords = "خروجی صدا اسپیکر هدفون audio output" };
                case "flipclip":
                    return new WidgetMeta { Group = "media", SortRank = 24, IconData = IcClip, Subtitle = L10n.T("کلیپ‌بورد کارتی با تاریخچه", "Flip-card clipboard history"), Keywords = "کلیپ بورد کپی پیست حافظه flipclip" };
                case "niclip":
                    return new WidgetMeta { Group = "media", SortRank = 25, IconData = IcClip, Subtitle = L10n.T("مدیریت سریع تاریخچهٔ کپی", "Fast clipboard manager"), Keywords = "کلیپ بورد کپی پیست niclip" };
                case "retroclip":
                    return new WidgetMeta { Group = "media", SortRank = 26, IconData = IcClip, Subtitle = L10n.T("کلیپ‌بورد با ظاهر رترو CRT", "Retro CRT clipboard"), Keywords = "کلیپ بورد رترو کپی retroclip" };
                case "notes":
                    return new WidgetMeta { Group = "media", SortRank = 27, IconData = IcNote, Subtitle = L10n.T("یادداشت سریع روی دسکتاپ", "Quick desktop sticky notes"), Keywords = "یادداشت متن نت notes" };

                // ---- Tools & Dock ----
                case "dock":
                    return new WidgetMeta { Group = "tools", SortRank = 31, IconData = IcDock, Subtitle = L10n.T("نوار میان‌بر برنامه‌ها و پوشه‌ها", "App & folder shortcut dock"), Keywords = "داک نوار میانبر لانچر dock" };
                case "displayoff":
                    return new WidgetMeta { Group = "tools", SortRank = 32, IconData = IcMonitor, Subtitle = L10n.T("خاموش کردن سریع صفحه‌نمایش", "Turn display off with timer"), Keywords = "خاموش کردن مانیتور صفحه نمایش display off" };
                case "1480-monitoroff-gadgetsrevived-com":
                    return new WidgetMeta { Group = "tools", SortRank = 33, IconData = IcMonitor, Subtitle = L10n.T("کلید کلاسیک خاموشی مانیتور", "Classic monitor power-off button"), Keywords = "مانیتور خاموش دل monitor off" };
                case "1327-autoshutdown-gadgetsrevived-com":
                    return new WidgetMeta { Group = "tools", SortRank = 34, IconData = IcPower, Subtitle = L10n.T("زمان‌بند خاموشی و ریستارت", "Scheduled shutdown & restart"), Keywords = "خاموش خودکار زمان بند پاور shutdown" };
            }
            return new WidgetMeta { Group = "tools", SortRank = 99, IconData = IcGrid, Subtitle = L10n.T("ویجت بومی دسکتاپ", "Native desktop widget"), Keywords = id };
        }
    }
}
