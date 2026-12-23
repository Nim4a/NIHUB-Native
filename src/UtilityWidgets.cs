using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NiHubNative
{
    public abstract class UtilityWidget : NativeWidget
    {
        protected UtilityWidget(NativeStore store) : base(store) { }
        protected override bool InitiallyVisible { get { return false; } }

        protected static TextBlock L(string value, double size, Brush color, bool bold)
        {
            return Theme.Label(value, size, color, bold);
        }

        protected static Button Flat(string caption, Action click)
        {
            var button = Theme.IconButton(caption, caption, 28, delegate { click(); });
            button.Width = Double.NaN;
            button.Padding = new Thickness(9, 0, 9, 0);
            button.MinWidth = 34;
            button.FontSize = 11.5;
            button.Foreground = Theme.Text;
            button.Background = Theme.CardAlt;
            button.BorderBrush = new SolidColorBrush(Color.FromArgb(56, 255, 255, 255));
            button.BorderThickness = new Thickness(1);
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.Content = caption;
            return button;
        }
    }

    /// <summary>
    /// Exact native recreation of TopFive10.gadget using the REAL PNG skin assets
    /// (orb/red/green/blue/purple _back_b.png + _back_b_.png + usage48.png) at 130x80 Viewbox scaled to 173x123!
    /// </summary>
    public sealed class TopFiveWidget : UtilityWidget
    {
        static readonly string[] BackKeys = { "orb", "red", "green", "blue", "purple" };
        static readonly string[] BackNames = { "سیاه", "قرمز", "سبز", "آبی", "بنفش" };

        public override string Id { get { return "topfive10"; } }
        public override string Title { get { return "Top 5"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(173, 123); } }
        protected override int DefaultRow { get { return 10; } }

        readonly Dictionary<int, TimeSpan> previous = new Dictionary<int, TimeSpan>();
        DateTime previousStamp = DateTime.MinValue;
        StackPanel rows;
        Image bgImg, iconImg;
        Grid rootGrid;
        DispatcherTimer pollTimer;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string BackKey { get { return GadgetAssets.Opt(Opts, "back", "purple"); } }
        int IntervalSec { get { return GadgetAssets.OptInt(Opts, "interval", 3, 1, 30); } }

        public bool ByMemory
        {
            get { return GadgetAssets.Opt(Opts, "mod", "0") == "1"; }
            set { Opts["mod"] = value ? "1" : "0"; ScheduleSave(); Refresh(); }
        }

        public int RenderedRowCount { get { return rows != null ? rows.Children.Count : 0; } }

        public TopFiveWidget(NativeStore store) : base(store) { }

        protected override void PopulateContextMenu(ContextMenu menu)
        {
            menu.Items.Add(MenuOption("حالت پردازنده (CPU)", delegate { ByMemory = false; }));
            menu.Items.Add(MenuOption("حالت حافظه (RAM)", delegate { ByMemory = true; }));
            menu.Items.Add(MenuOption("باز کردن Task Manager", delegate { try { Process.Start("taskmgr.exe"); } catch { } }));
        }

        protected override UIElement BuildContent()
        {
            rootGrid = new Grid { Width = 173, Height = 123, FlowDirection = FlowDirection.LeftToRight };
            var vb = new Viewbox { Stretch = Stretch.Fill };
            var canvas = new Canvas { Width = 130, Height = 80, ClipToBounds = true };

            bgImg = new Image { Width = 130, Height = 80, Stretch = Stretch.Fill, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(bgImg, BitmapScalingMode.HighQuality);
            canvas.Children.Add(bgImg);

            iconImg = new Image
            {
                Source = GadgetAssets.Load("TopFive10.gadget", "usage48.png"),
                Width = 11, Height = 11, Stretch = Stretch.Uniform,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(iconImg, 9); Canvas.SetTop(iconImg, 6.5);
            canvas.Children.Add(iconImg);

            var textShadow = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 2.5,
                ShadowDepth = 1.0,
                Direction = 315,
                Opacity = 0.72
            };

            var title = new TextBlock
            {
                Text = "Top 5",
                FontFamily = new FontFamily("Segoe UI, Arial"),
                FontSize = 9.5,
                FontWeight = FontWeights.ExtraBold,
                Foreground = Brushes.White,
                Cursor = Cursors.Hand,
                Effect = textShadow,
                ToolTip = "کلیک برای جابجایی CPU / RAM · دوبار کلیک برای Task Manager"
            };
            title.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) { e.Handled = true; try { Process.Start("taskmgr.exe"); } catch { } return; }
                e.Handled = true;
            };
            title.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                ByMemory = !ByMemory;
            };
            Canvas.SetLeft(title, 26); Canvas.SetTop(title, 5);
            canvas.Children.Add(title);

            rows = new StackPanel { Width = 116, Effect = textShadow };
            Canvas.SetLeft(rows, 7); Canvas.SetTop(rows, 19);
            canvas.Children.Add(rows);

            canvas.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) { try { Process.Start("taskmgr.exe"); } catch { } }
            };

            vb.Child = canvas;
            rootGrid.Children.Add(vb);

            ApplySkin();
            Refresh();
            pollTimer = WhileVisible(TimeSpan.FromSeconds(IntervalSec), Refresh);
            return rootGrid;
        }

        internal double BgOpacityValue { get { return bgImg != null ? bgImg.Opacity : 1.0; } }
        internal double RootOpacityValue { get { return rootGrid != null ? rootGrid.Opacity : 1.0; } }
        internal double RowsOpacityValue { get { return rows != null ? rows.Opacity : 1.0; } }

        internal void ApplySkin()
        {
            string b = BackKey;
            if (Array.IndexOf(BackKeys, b) < 0) b = "purple";
            bgImg.Source = GadgetAssets.Load("TopFive10.gadget", b + "_back_b.png")
                ?? GadgetAssets.Load("TopFive10.gadget", "orb_back_b.png");
            // Opacity affects ONLY the background skin image so process names and numbers stay 100% crisp!
            bgImg.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
            rootGrid.Opacity = 1.0;
            if (pollTimer != null) pollTimer.Interval = TimeSpan.FromSeconds(IntervalSec);
        }

        sealed class ProcSample { public string Name; public double Cpu; public double MemMiB; }
        sealed class TopFiveSnap { public List<ProcSample> Top; public bool MemMode; public bool NeedQuick; }
        readonly int[] bgGate = new int[1];

        // "Very high" thresholds: CPU row turns red from 50% of all cores, RAM row from 1 GiB
        const double HotCpuPct = 50.0;
        const double HotMemMiB = 1024.0;
        static readonly Brush HotBrush = FrozenBrush("#FF4D4D");

        static Brush FrozenBrush(string hex)
        {
            var b = GadgetAssets.HexBrush(hex);
            var sb = b as SolidColorBrush;
            if (sb != null && sb.CanFreeze) { sb.Freeze(); return sb; }
            return b;
        }

        TopFiveSnap CollectTopFive(bool memMode)
        {
            DateTime now = DateTime.UtcNow;
            double seconds = previousStamp == DateTime.MinValue ? 0 : (now - previousStamp).TotalSeconds;
            var raw = NativeSystem.SampleProcesses();
            var samples = new List<ProcSample>(raw.Count);
            var reading = new Dictionary<int, TimeSpan>(raw.Count);
            int cores = Math.Max(1, Environment.ProcessorCount);
            for (int i = 0; i < raw.Count; i++)
            {
                var p = raw[i];
                var t = TimeSpan.FromTicks(p.CpuTicks);
                reading[p.Pid] = t;
                double cpu = 0;
                TimeSpan prev;
                if (seconds > 0.05 && previous.TryGetValue(p.Pid, out prev))
                    cpu = Math.Min(100.0, Math.Max(0, (t - prev).TotalSeconds) / seconds / cores * 100.0);
                samples.Add(new ProcSample { Name = p.Name, Cpu = cpu, MemMiB = p.MemMiB });
            }
            previousStamp = now;
            previous.Clear();
            foreach (var kv in reading) previous[kv.Key] = kv.Value;

            bool sortByMem = memMode || seconds <= 0.05;
            var top = (sortByMem
                ? samples.OrderByDescending(x => x.MemMiB)
                : samples.OrderByDescending(x => x.Cpu).ThenByDescending(x => x.MemMiB))
                .Take(5).ToList();
            return new TopFiveSnap { Top = top, MemMode = sortByMem, NeedQuick = !memMode && seconds <= 0.05 };
        }

        public void Refresh()
        {
            if (rows == null) return;
            bool memMode = ByMemory;
            // Synchronous only if called before Dispatcher loop (unit tests); otherwise background ThreadPool!
            if (rows.Children.Count == 0 && !IsVisible)
            {
                ApplyTopFive(CollectTopFive(memMode));
                return;
            }
            GadgetAssets.RunBgGate(bgGate, () => CollectTopFive(memMode), ApplyTopFive, Dispatcher);
        }

        readonly TextBlock[] rowNames = new TextBlock[5];
        readonly TextBlock[] rowVals = new TextBlock[5];
        bool rowsBuilt;

        void EnsureRowsBuilt()
        {
            if (rowsBuilt || rows == null) return;
            rowsBuilt = true;
            var fam = new FontFamily("Segoe UI, Arial");
            for (int i = 0; i < 5; i++)
            {
                var line = new DockPanel { MinHeight = 10.6 };
                var valTxt = new TextBlock
                {
                    Text = "",
                    FontFamily = fam,
                    FontSize = 7.6,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    MinWidth = 30,
                    TextAlignment = TextAlignment.Right
                };
                DockPanel.SetDock(valTxt, Dock.Right);
                line.Children.Add(valTxt);

                var nameTxt = new TextBlock
                {
                    Text = "",
                    FontFamily = fam,
                    FontSize = 7.6,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                line.Children.Add(nameTxt);
                rows.Children.Add(line);
                rowNames[i] = nameTxt;
                rowVals[i] = valTxt;
            }
        }

        internal void ApplyRowsForTest(bool memMode, string[] names, double[] values)
        {
            var snap = new TopFiveSnap { MemMode = memMode, Top = new List<ProcSample>(), NeedQuick = false };
            for (int i = 0; i < names.Length; i++)
                snap.Top.Add(new ProcSample { Name = names[i], Cpu = memMode ? 0 : values[i], MemMiB = memMode ? values[i] : 0 });
            ApplyTopFive(snap);
        }

        internal bool RowIsHot(int i)
        {
            if (i < 0 || i >= 5 || rowNames[i] == null) return false;
            return ReferenceEquals(rowNames[i].Foreground, HotBrush);
        }

        void ApplyTopFive(TopFiveSnap snap)
        {
            if (snap == null || rows == null) return;
            if (snap.NeedQuick)
            {
                var quick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                quick.Tick += delegate { quick.Stop(); Refresh(); };
                quick.Start();
            }

            EnsureRowsBuilt();
            int n = Math.Min(5, snap.Top.Count);
            for (int i = 0; i < 5; i++)
            {
                if (i < n)
                {
                    ProcSample s = snap.Top[i];
                    string valStr = snap.MemMode
                        ? (s.MemMiB >= 1024 ? (s.MemMiB / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + "G" : ((int)Math.Round(s.MemMiB)).ToString(CultureInfo.InvariantCulture) + "M")
                        : (((int)Math.Round(s.Cpu)).ToString(CultureInfo.InvariantCulture) + "%");
                    if (rowNames[i].Text != s.Name) rowNames[i].Text = s.Name;
                    if (rowVals[i].Text != valStr) rowVals[i].Text = valStr;
                    // Heavy consumer -> whole row turns red so it stands out at a glance
                    bool hot = snap.MemMode ? s.MemMiB >= HotMemMiB : s.Cpu >= HotCpuPct;
                    Brush rowBrush = hot ? HotBrush : Brushes.White;
                    if (!ReferenceEquals(rowNames[i].Foreground, rowBrush)) rowNames[i].Foreground = rowBrush;
                    if (!ReferenceEquals(rowVals[i].Foreground, rowBrush)) rowVals[i].Foreground = rowBrush;
                }
                else
                {
                    if (rowNames[i].Text.Length > 0) rowNames[i].Text = "";
                    if (rowVals[i].Text.Length > 0) rowVals[i].Text = "";
                    if (!ReferenceEquals(rowNames[i].Foreground, Brushes.White))
                    {
                        rowNames[i].Foreground = Brushes.White;
                        rowVals[i].Foreground = Brushes.White;
                    }
                }
            }
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();
                var sMod = GadgetAssets.SettingsSection("معیار نمایش");
                var wpMod = new WrapPanel();
                Action rMod = null;
                rMod = delegate
                {
                    wpMod.Children.Clear();
                    wpMod.Children.Add(GadgetAssets.SettingsPill("پردازنده (CPU)", !ByMemory, delegate { ByMemory = false; rMod(); }));
                    wpMod.Children.Add(GadgetAssets.SettingsPill("حافظه (RAM)", ByMemory, delegate { ByMemory = true; rMod(); }));
                };
                rMod();
                sMod.Children.Add(wpMod);
                root.Children.Add(sMod);

                var sBack = GadgetAssets.SettingsSection("پوسته پس‌زمینه (۵ رنگ اصلی)");
                var wpBack = new WrapPanel();
                Action rBack = null;
                rBack = delegate
                {
                    wpBack.Children.Clear();
                    for (int i = 0; i < BackKeys.Length; i++)
                    {
                        string k = BackKeys[i];
                        wpBack.Children.Add(GadgetAssets.SettingsPill(BackNames[i], BackKey == k, delegate { Opts["back"] = k; ScheduleSave(); ApplySkin(); rBack(); }));
                    }
                };
                rBack();
                sBack.Children.Add(wpBack);
                root.Children.Add(sBack);

                var sInt = GadgetAssets.SettingsSection("بازه به‌روزرسانی (ثانیه)");
                var wpInt = new WrapPanel();
                Action rInt = null;
                rInt = delegate
                {
                    wpInt.Children.Clear();
                    foreach (int sec in new[] { 1, 2, 3, 5, 10 })
                    {
                        int cs = sec;
                        wpInt.Children.Add(GadgetAssets.SettingsPill(Persian.Digits(cs) + " ث", IntervalSec == cs, delegate { Opts["interval"] = cs.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); rInt(); }));
                    }
                };
                rInt();
                sInt.Children.Add(wpInt);
                root.Children.Add(sInt);

                root.Children.Add(GadgetAssets.SettingsSlider("شفافیت پس‌زمینه", 0, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 0, 255), 5,
                    v => Persian.Digits((int)Math.Round(v / 2.55)) + "٪",
                    v => { Opts["opacity"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                return GadgetAssets.CreateSettingsWindow("تنظیمات Top 5", 330, 380, root);
            });
        }
    }

    /// <summary>
    /// Exact native recreation of IP.Gadget (300x150):
    /// WHITE rounded card (#eef2fa outer, #ffffff inner, #c9d2e4 border),
    /// country flag PNG (flagcdn.com/w80/<cc>.png), Country Name + City/Region,
    /// dashed #f6f9ff IP box with big blue Consolas IP + "کپی" button,
    /// ISP/Org + IPv4 + "جزئیات" & "تازه‌سازی" buttons!
    /// </summary>
    public sealed class IpInfoWidget : UtilityWidget
    {
        public override string Id { get { return "ipinfo"; } }
        public override string Title { get { return "IP Info"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(dynamicWidth, dynamicHeight); } }
        double dynamicWidth = 300;
        double dynamicHeight = 150;
        protected override int DefaultRow { get { return 11; } }

        Border outerCard, innerCard, copyBtn, refreshBtn, detBtn;
        Image flagImg;
        TextBlock flagFallback, countryTxt, cityTxt, ipTxt, orgTxt, copyTxt, refreshTxt;
        Window detailsWin;
        string lastIp = "";
        string lastDetail = "";
        DispatcherTimer pollTimer;
        int refreshingFlag;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        int PollSec { get { return GadgetAssets.OptInt(Opts, "interval", 300, 30, 3600); } }
        string SrcMode { get { return GadgetAssets.Opt(Opts, "src", "public"); } }

        internal Border CopyButtonElement { get { return copyBtn; } }
        internal Border RefreshButtonElement { get { return refreshBtn; } }
        internal Border DetailsButtonElement { get { return detBtn; } }

        public IpInfoWidget(NativeStore store) : base(store) { }

        void ApplyCardOpacity()
        {
            byte op = (byte)GadgetAssets.OptInt(Opts, "opacity", 255, 40, 255);
            if (outerCard != null) outerCard.Background = new SolidColorBrush(Color.FromArgb(op, 0xee, 0xf2, 0xfa));
            if (innerCard != null) innerCard.Background = new SolidColorBrush(Color.FromArgb(op, 0xff, 0xff, 0xff));
        }

        static bool SafeCopyText(string text)
        {
            if (String.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    Clipboard.SetDataObject(text, true);
                    return true;
                }
                catch { System.Threading.Thread.Sleep(25); }
            }
            return false;
        }

        protected override UIElement BuildContent()
        {
            outerCard = new Border
            {
                Width = 300,
                Background = GadgetAssets.HexBrush("#eef2fa"),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(6),
                FlowDirection = FlowDirection.LeftToRight
            };
            innerCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = GadgetAssets.HexBrush("#c9d2e4"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(10, 8, 10, 8)
            };

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 44 });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 44 });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 32 });

            // Top row: Flag (left 52x38) + Country & City (right, RTL)
            var top = new DockPanel();
            var flagBox = new Border
            {
                Width = 52, Height = 36,
                CornerRadius = new CornerRadius(6),
                Background = GadgetAssets.HexBrush("#eef2fa"),
                BorderBrush = GadgetAssets.HexBrush("#d8e0ef"),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center
            };
            var fg = new Grid();
            flagFallback = new TextBlock { Text = "🌐", FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            flagImg = new Image { Width = 52, Height = 36, Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(flagImg, BitmapScalingMode.HighQuality);
            fg.Children.Add(flagFallback);
            fg.Children.Add(flagImg);
            flagBox.Child = fg;
            DockPanel.SetDock(flagBox, Dock.Left);
            top.Children.Add(flagBox);

            var geoStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
                FlowDirection = FlowDirection.RightToLeft
            };
            countryTxt = new TextBlock { Text = "در حال بررسی…", FontFamily = Theme.Font, FontSize = 15.5, FontWeight = FontWeights.ExtraBold, Foreground = GadgetAssets.HexBrush("#162135"), TextTrimming = TextTrimming.CharacterEllipsis };
            cityTxt = new TextBlock { Text = "اتصال به شبکه", FontFamily = Theme.Font, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush("#475569"), TextTrimming = TextTrimming.CharacterEllipsis };
            geoStack.Children.Add(countryTxt);
            geoStack.Children.Add(cityTxt);
            top.Children.Add(geoStack);
            Grid.SetRow(top, 0);
            grid.Children.Add(top);

            // Middle row: dashed #f6f9ff IP box with "کپی" button on left + big blue Consolas IP
            var ipBoxGrid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            ipBoxGrid.Children.Add(new Rectangle
            {
                RadiusX = 7, RadiusY = 7,
                Fill = GadgetAssets.HexBrush("#f6f9ff"),
                Stroke = GadgetAssets.HexBrush("#b9c3d8"),
                StrokeThickness = 1.1,
                StrokeDashArray = new DoubleCollection { 4, 2.5 },
                IsHitTestVisible = false
            });
            var ipRow = new DockPanel { Margin = new Thickness(6, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            copyBtn = new Border
            {
                Background = GadgetAssets.HexBrush("#e7eefc"),
                BorderBrush = GadgetAssets.HexBrush("#c4d4f4"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 3, 8, 3),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            copyTxt = new TextBlock { Text = "کپی", FontFamily = Theme.Font, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush("#1a56db"), IsHitTestVisible = false };
            copyBtn.Child = copyTxt;
            copyBtn.MouseEnter += delegate { copyBtn.Background = GadgetAssets.HexBrush("#dce7fb"); };
            copyBtn.MouseLeave += delegate { copyBtn.Background = GadgetAssets.HexBrush("#e7eefc"); copyBtn.Opacity = 1.0; };
            copyBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; copyBtn.Opacity = 0.72; };
            copyBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                copyBtn.Opacity = 1.0;
                string toCopy = !String.IsNullOrEmpty(lastIp) ? lastIp : (ipTxt != null && ipTxt.Text != "…" ? ipTxt.Text : "");
                if (!String.IsNullOrEmpty(toCopy))
                {
                    SafeCopyText(toCopy);
                    copyTxt.Text = "کپی شد ✓";
                    var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                    t.Tick += delegate { t.Stop(); copyTxt.Text = "کپی"; };
                    t.Start();
                }
            };
            DockPanel.SetDock(copyBtn, Dock.Left);
            ipRow.Children.Add(copyBtn);

            ipTxt = new TextBlock
            {
                Text = "…",
                FontFamily = new FontFamily("Consolas, Segoe UI"),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = GadgetAssets.HexBrush("#1652c8"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            ipRow.Children.Add(ipTxt);
            ipBoxGrid.Children.Add(ipRow);
            Grid.SetRow(ipBoxGrid, 1);
            grid.Children.Add(ipBoxGrid);

            // Bottom row: Org/ISP left + "جزئیات" & "تازه‌سازی" buttons right
            var bot = new DockPanel { VerticalAlignment = VerticalAlignment.Bottom };
            var btns = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.RightToLeft };
            refreshBtn = SmallWhiteBtn("تازه‌سازی", delegate { Refresh(true); }, out refreshTxt);
            btns.Children.Add(refreshBtn);
            TextBlock detTxtTmp;
            detBtn = SmallWhiteBtn("جزئیات", ShowDetails, out detTxtTmp);
            detBtn.Margin = new Thickness(4, 0, 0, 0);
            btns.Children.Add(detBtn);
            DockPanel.SetDock(btns, Dock.Right);
            bot.Children.Add(btns);

            orgTxt = new TextBlock
            {
                Text = "IPv4",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = GadgetAssets.HexBrush("#475569"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 6, 0)
            };
            bot.Children.Add(orgTxt);
            Grid.SetRow(bot, 2);
            grid.Children.Add(bot);

            innerCard.Child = grid;
            outerCard.Child = innerCard;
            outerCard.Loaded += delegate { RecomputeIpSize(); };
            GadgetAssets.SetRoundClip(outerCard, 14);
            GadgetAssets.SetRoundClip(flagBox, 6);
            ApplyCardOpacity();
            RecomputeIpSize();

            Refresh(false);
            pollTimer = WhileVisible(TimeSpan.FromSeconds(PollSec), delegate { Refresh(false); });
            return outerCard;
        }

        void RecomputeIpSize()
        {
            if (outerCard == null) return;
            double f = Math.Max(1.0, GlobalFontFactor);
            double newW = Math.Round(300.0 * (1.0 + (f - 1.0) * 0.65));
            bool changed = Math.Abs(newW - dynamicWidth) > 0.5;
            dynamicWidth = newW;
            outerCard.Width = dynamicWidth;
            outerCard.Height = double.NaN;
            outerCard.Measure(new Size(dynamicWidth, double.PositiveInfinity));
            double needed = Math.Max(150.0, Math.Ceiling(outerCard.DesiredSize.Height) + 2.0);
            if (Math.Abs(needed - dynamicHeight) > 0.5)
            {
                dynamicHeight = needed;
                changed = true;
            }
            outerCard.Height = dynamicHeight;
            if (changed) ApplyScale();
            GadgetAssets.SetRoundClip(outerCard, 14);
        }

        protected override void OnGlobalFontScaleChanged()
        {
            RecomputeIpSize();
        }

        static Border SmallWhiteBtn(string caption, Action click, out TextBlock label)
        {
            var b = new Border
            {
                Background = GadgetAssets.HexBrush("#f1f5fd"),
                BorderBrush = GadgetAssets.HexBrush("#cbd5e8"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 2.5, 7, 2.5),
                Cursor = Cursors.Hand
            };
            label = new TextBlock { Text = caption, FontFamily = Theme.Font, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush("#253655"), IsHitTestVisible = false };
            b.Child = label;
            b.MouseEnter += delegate { b.Background = GadgetAssets.HexBrush("#e2ebfb"); };
            b.MouseLeave += delegate { b.Background = GadgetAssets.HexBrush("#f1f5fd"); b.Opacity = 1.0; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; b.Opacity = 0.72; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; b.Opacity = 1.0; click(); };
            return b;
        }

        void ShowDetails()
        {
            if (detailsWin != null && detailsWin.IsVisible)
            {
                detailsWin.Activate();
                return;
            }
            string localIps = "—";
            try
            {
                var ips = Dns.GetHostAddresses(Dns.GetHostName())
                    .Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    .Select(a => a.ToString()).ToArray();
                if (ips.Length > 0) localIps = String.Join(" ، ", ips);
            }
            catch { }

            string fullText = "آی‌پی عمومی: " + (String.IsNullOrEmpty(lastIp) ? "—" : lastIp)
                + "\nآی‌پی محلی: " + localIps
                + "\nنام سیستم: " + Dns.GetHostName()
                + (String.IsNullOrEmpty(lastDetail) ? "" : "\n" + lastDetail);

            var root = new StackPanel { Margin = new Thickness(14) };
            var infoCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = GadgetAssets.HexBrush("#d8e0ef"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 10, 12, 10),
                Child = new TextBlock
                {
                    Text = fullText,
                    FontFamily = Theme.Font,
                    FontSize = 12,
                    Foreground = GadgetAssets.HexBrush("#162135"),
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 22
                }
            };
            root.Children.Add(infoCard);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
            TextBlock copyAllLbl;
            var copyAllBtn = SmallWhiteBtn("کپی همه", delegate { }, out copyAllLbl);
            copyAllBtn.Padding = new Thickness(12, 5, 12, 5);
            copyAllLbl.FontSize = 11.5;
            copyAllBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                SafeCopyText(fullText);
                copyAllLbl.Text = "کپی شد ✓";
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                t.Tick += delegate { t.Stop(); copyAllLbl.Text = "کپی همه"; };
                t.Start();
            };
            btnRow.Children.Add(copyAllBtn);

            TextBlock closeLbl;
            var closeBtn = SmallWhiteBtn("بستن", delegate { if (detailsWin != null) detailsWin.Close(); }, out closeLbl);
            closeBtn.Padding = new Thickness(12, 5, 12, 5);
            closeBtn.Margin = new Thickness(8, 0, 0, 0);
            closeLbl.FontSize = 11.5;
            btnRow.Children.Add(closeBtn);
            root.Children.Add(btnRow);

            detailsWin = new Window
            {
                Title = "جزئیات IP Info",
                Width = 330,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                FlowDirection = FlowDirection.RightToLeft,
                Background = GadgetAssets.HexBrush("#f4f6fb"),
                Topmost = true,
                Content = root
            };
            detailsWin.Closed += delegate { detailsWin = null; };
            detailsWin.Show();
        }

        void Refresh() { Refresh(false); }

        void Refresh(bool manual)
        {
            if (System.Threading.Interlocked.CompareExchange(ref refreshingFlag, 1, 0) != 0) return;
            if (manual && refreshTxt != null) refreshTxt.Text = "…";
            string mode = SrcMode;
            var worker = new Thread(delegate()
            {
                try
                {
                    string localIp = "";
                    try
                    {
                        localIp = Dns.GetHostAddresses(Dns.GetHostName())
                            .Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                            .Select(a => a.ToString()).FirstOrDefault() ?? "127.0.0.1";
                    }
                    catch { localIp = "127.0.0.1"; }

                    if (mode == "local")
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            lastIp = localIp;
                            ipTxt.Text = localIp;
                            countryTxt.Text = "شبکه محلی (LAN)";
                            cityTxt.Text = Dns.GetHostName();
                            orgTxt.Text = "Local · IPv4";
                            flagImg.Source = null;
                            flagFallback.Visibility = Visibility.Visible;
                            FinishRefreshUi(manual);
                        }));
                        return;
                    }

                    string ip = "", country = "", cc = "", city = "", org = "";
                    try
                    {
                        string json = FetchText("http://ip-api.com/json/?fields=status,country,countryCode,regionName,city,isp,org,query", 4500);
                        if (!String.IsNullOrEmpty(json) && json.Contains("\"success\""))
                        {
                            ip = JsonStr(json, "query");
                            country = JsonStr(json, "country");
                            cc = JsonStr(json, "countryCode");
                            string c = JsonStr(json, "city"), r = JsonStr(json, "regionName");
                            city = !String.IsNullOrEmpty(c) && !String.IsNullOrEmpty(r) && c != r ? (c + "، " + r) : (!String.IsNullOrEmpty(c) ? c : r);
                            org = JsonStr(json, "isp");
                            if (String.IsNullOrEmpty(org)) org = JsonStr(json, "org");
                        }
                        if (String.IsNullOrEmpty(ip))
                        {
                            string j2 = FetchText("https://ipwho.is/", 4500);
                            if (!String.IsNullOrEmpty(j2) && j2.Contains("\"ip\""))
                            {
                                ip = JsonStr(j2, "ip");
                                country = JsonStr(j2, "country");
                                cc = JsonStr(j2, "country_code");
                                city = JsonStr(j2, "city");
                                org = JsonStr(j2, "isp");
                            }
                        }
                        if (String.IsNullOrEmpty(ip))
                        {
                            ip = FetchText("https://api.ipify.org", 4000).Trim();
                        }
                    }
                    catch { }

                    BitmapImage flagBmp = null;
                    if (!String.IsNullOrEmpty(cc) && cc.Length == 2)
                    {
                        try
                        {
                            byte[] bytes = FetchBytes("https://flagcdn.com/w80/" + cc.ToLowerInvariant() + ".png", 4000);
                            if (bytes != null && bytes.Length > 100)
                            {
                                var bmp = new BitmapImage();
                                bmp.BeginInit();
                                bmp.CacheOption = BitmapCacheOption.OnLoad;
                                bmp.StreamSource = new MemoryStream(bytes);
                                bmp.EndInit();
                                bmp.Freeze();
                                flagBmp = bmp;
                            }
                        }
                        catch { }
                    }

                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (!String.IsNullOrEmpty(ip))
                        {
                            lastIp = ip;
                            ipTxt.Text = ip;
                        }
                        else if (String.IsNullOrEmpty(lastIp))
                        {
                            lastIp = localIp;
                            ipTxt.Text = localIp;
                        }
                        countryTxt.Text = !String.IsNullOrEmpty(country) ? country : "شبکه محلی";
                        cityTxt.Text = !String.IsNullOrEmpty(city) ? city : Dns.GetHostName();
                        orgTxt.Text = (!String.IsNullOrEmpty(org) ? org + " · " : "") + (ip.Contains(":") ? "IPv6" : "IPv4");
                        lastDetail = "کشور: " + country + " (" + cc + ")\nشهر: " + city + "\nسرویس‌دهنده: " + org;
                        if (flagBmp != null) { flagImg.Source = flagBmp; flagFallback.Visibility = Visibility.Collapsed; }
                        FinishRefreshUi(manual);
                    }));
                }
                finally
                {
                    System.Threading.Interlocked.Exchange(ref refreshingFlag, 0);
                }
            });
            worker.IsBackground = true;
            worker.Start();
        }

        void FinishRefreshUi(bool manual)
        {
            if (refreshTxt == null) return;
            if (!manual) { refreshTxt.Text = "تازه‌سازی"; return; }
            refreshTxt.Text = "به‌روز ✓";
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
            t.Tick += delegate { t.Stop(); refreshTxt.Text = "تازه‌سازی"; };
            t.Start();
        }

        static string FetchText(string url, int timeoutMs)
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = timeoutMs;
                req.UserAgent = "NiHUB/2.0";
                using (var resp = req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream()))
                    return sr.ReadToEnd();
            }
            catch { return ""; }
        }

        static byte[] FetchBytes(string url, int timeoutMs)
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = timeoutMs;
                req.UserAgent = "NiHUB/2.0";
                using (var resp = req.GetResponse())
                using (var ms = new MemoryStream())
                {
                    resp.GetResponseStream().CopyTo(ms);
                    return ms.ToArray();
                }
            }
            catch { return null; }
        }

        static string JsonStr(string json, string key)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"])*)\"");
            return m.Success ? Regex.Unescape(m.Groups[1].Value) : "";
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();
                var sSrc = GadgetAssets.SettingsSection("منبع آی‌پی");
                var wpS = new WrapPanel();
                Action rSrc = null;
                rSrc = delegate
                {
                    wpS.Children.Clear();
                    wpS.Children.Add(GadgetAssets.SettingsPill("آی‌پی عمومی (اینترنت)", SrcMode != "local", delegate { Opts["src"] = "public"; ScheduleSave(); Refresh(); rSrc(); }));
                    wpS.Children.Add(GadgetAssets.SettingsPill("آی‌پی محلی (LAN)", SrcMode == "local", delegate { Opts["src"] = "local"; ScheduleSave(); Refresh(); rSrc(); }));
                };
                rSrc();
                sSrc.Children.Add(wpS);
                root.Children.Add(sSrc);

                var sInt = GadgetAssets.SettingsSection("بازه بررسی خودکار");
                var wp = new WrapPanel();
                Action rInt = null;
                rInt = delegate
                {
                    wp.Children.Clear();
                    foreach (var pair in new[] { new KeyValuePair<string, int>("۱ دقیقه", 60), new KeyValuePair<string, int>("۵ دقیقه", 300), new KeyValuePair<string, int>("۱۵ دقیقه", 900) })
                    {
                        int v = pair.Value;
                        wp.Children.Add(GadgetAssets.SettingsPill(pair.Key, PollSec == v, delegate { Opts["interval"] = v.ToString(CultureInfo.InvariantCulture); if (pollTimer != null) pollTimer.Interval = TimeSpan.FromSeconds(v); ScheduleSave(); rInt(); }));
                    }
                };
                rInt();
                sInt.Children.Add(wp);
                root.Children.Add(sInt);

                root.Children.Add(GadgetAssets.SettingsSlider("شفافیت پس‌زمینه", 40, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 40, 255), 5,
                    v => Persian.Digits((int)Math.Round(v / 2.55)) + "٪",
                    v => { Opts["opacity"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplyCardOpacity(); }));

                return GadgetAssets.CreateSettingsWindow("تنظیمات IP Info", 330, 320, root);
            });
        }
    }

    /// <summary>
    /// Exact native recreation of DisplayOff.gadget (170x162):
    /// 5 themes (dark/black/slate/navy/light), 6 accents (red/amber/emerald/blue/violet/white),
    /// 66x66 circular power button + live SVG countdown progress ring, "Display off",
    /// "click to turn off" / live MM:SS countdown, and 4 timer chips (5m, 15m, 30m, 60m)!
    /// </summary>
    public sealed class DisplayOffWidget : UtilityWidget
    {
        static readonly string[] ThemeKeys = { "dark", "black", "slate", "navy", "light" };
        static readonly string[] ThemeNames = { "تیره", "مشکی", "سربی", "سرمه‌ای", "روشن" };
        static readonly string[] ThemeBg = { "#161922", "#090a0e", "#1e2533", "#101a2e", "#f5f5f7" };
        static readonly string[] AccKeys = { "red", "amber", "emerald", "blue", "violet", "white" };
        static readonly string[] AccHex = { "#ef4444", "#f59e0b", "#10b981", "#3b82f6", "#8b5cf6", "#e2e8f0" };

        public override string Id { get { return "displayoff"; } }
        public override string Title { get { return "Display Off"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(170, 162); } }
        protected override int DefaultRow { get { return 12; } }

        const uint WM_SYSCOMMAND = 0x0112;
        static readonly IntPtr HWND_BROADCAST = (IntPtr)0xFFFF;
        const int SC_MONITORPOWER = 0xF170;
        const uint SMTO_ABORTIFHUNG = 0x0002;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeoutW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

        Border card, powerBtn, cancelChip;
        System.Windows.Shapes.Path ringArc, powerIconArc, powerIconBar;
        Ellipse ringTrack;
        TextBlock labelTxt, subTxt, cancelChipTxt;
        readonly List<Border> chips = new List<Border>();
        readonly List<TextBlock> chipTxts = new List<TextBlock>();
        readonly int[] chipMins = { 5, 15, 30, 60 };
        int totalSecs;
        DateTime? targetUtc;
        DispatcherTimer countTimer;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "light"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "accent", "red"); } }
        int RadVal { get { return GadgetAssets.OptInt(Opts, "radius", 10, 0, 24); } }

        public DisplayOffWidget(NativeStore store) : base(store) { }

        public static void TurnOff()
        {
            // Run off-UI thread with a brief 350ms settle delay after click release so
            // WM_LBUTTONUP / tiny pointer tremor does not immediately wake the display back up,
            // and use SendMessageTimeoutW (SMTO_ABORTIFHUNG) so hung windows never block the app.
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                System.Threading.Thread.Sleep(350);
                IntPtr res;
                SendMessageTimeoutW(HWND_BROADCAST, WM_SYSCOMMAND, (IntPtr)SC_MONITORPOWER, (IntPtr)2, SMTO_ABORTIFHUNG, 1000, out res);
            });
        }

        internal bool HasActiveTimer { get { return targetUtc.HasValue; } }
        internal Border PowerButtonElement { get { return powerBtn; } }
        internal Border FirstChipElement { get { return chips.Count > 0 ? chips[0] : null; } }

        internal void TriggerChip(int mins)
        {
            if (targetUtc.HasValue && totalSecs == mins * 60) targetUtc = null;
            else { totalSecs = mins * 60; targetUtc = DateTime.UtcNow.AddSeconds(totalSecs); }
            UpdateTimerUi();
        }

        Color AccColor()
        {
            int i = Array.IndexOf(AccKeys, AccKey);
            return GadgetAssets.Hex(i >= 0 ? AccHex[i] : AccHex[0]);
        }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = 170, Height = 162,
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1),
                FlowDirection = FlowDirection.LeftToRight
            };

            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            // 66x66 circular power button + progress ring
            var ringHost = new Grid { Width = 66, Height = 66, HorizontalAlignment = HorizontalAlignment.Center };
            powerBtn = new Border
            {
                Width = 58, Height = 58,
                CornerRadius = new CornerRadius(29),
                BorderThickness = new Thickness(1.2),
                Cursor = Cursors.Hand,
                ToolTip = "خاموش کردن نمایشگر (کلیک)"
            };
            var pwrCanvas = new Canvas { Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            powerIconArc = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 9,6.5 A 10,10 0 1 0 19,6.5"),
                StrokeThickness = 2.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            powerIconBar = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 14,3 L 14,13"),
                StrokeThickness = 2.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            pwrCanvas.Children.Add(powerIconArc);
            pwrCanvas.Children.Add(powerIconBar);
            powerBtn.Child = pwrCanvas;
            powerBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                powerBtn.Opacity = 0.72;
            };
            powerBtn.MouseLeave += delegate { powerBtn.Opacity = 1.0; };
            powerBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                powerBtn.Opacity = 1.0;
                if (targetUtc.HasValue) { targetUtc = null; UpdateTimerUi(); }
                else
                {
                    subTxt.Text = "turning off…";
                    TurnOff();
                    var reset = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                    reset.Tick += delegate { reset.Stop(); if (!targetUtc.HasValue) subTxt.Text = "click to turn off"; };
                    reset.Start();
                }
            };

            var svg = new Canvas { Width = 66, Height = 66, IsHitTestVisible = false };
            ringTrack = new Ellipse { Width = 62, Height = 62, StrokeThickness = 2.5 };
            Canvas.SetLeft(ringTrack, 2); Canvas.SetTop(ringTrack, 2);
            svg.Children.Add(ringTrack);
            ringArc = new System.Windows.Shapes.Path { StrokeThickness = 2.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            svg.Children.Add(ringArc);

            ringHost.Children.Add(powerBtn);
            ringHost.Children.Add(svg);
            stack.Children.Add(ringHost);

            labelTxt = new TextBlock
            {
                Text = "Display off",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 7, 0, 0)
            };
            stack.Children.Add(labelTxt);

            subTxt = new TextBlock
            {
                Text = "click to turn off",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 9.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 8)
            };
            stack.Children.Add(subTxt);

            // Cancel chip (visible while countdown is active) + 4 timer chips: 5m, 15m, 30m, 60m
            var chipRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            cancelChipTxt = new TextBlock { Text = "✕", FontFamily = new FontFamily("Segoe UI"), FontSize = 9.5, FontWeight = FontWeights.Bold };
            cancelChip = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(4.5, 2, 4.5, 2),
                Margin = new Thickness(1.5, 0, 1.5, 0),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = "لغو تایمر",
                Visibility = Visibility.Collapsed,
                Child = cancelChipTxt
            };
            cancelChip.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; cancelChip.Opacity = 0.72; };
            cancelChip.MouseLeave += delegate { cancelChip.Opacity = 1.0; };
            cancelChip.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                cancelChip.Opacity = 1.0;
                targetUtc = null;
                UpdateTimerUi();
            };
            chipRow.Children.Add(cancelChip);

            chips.Clear(); chipTxts.Clear();
            for (int i = 0; i < chipMins.Length; i++)
            {
                int mins = chipMins[i];
                var txt = new TextBlock { Text = mins + "m", FontFamily = new FontFamily("Segoe UI"), FontSize = 9.5, FontWeight = FontWeights.SemiBold };
                var ch = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(4.5, 2, 4.5, 2),
                    Margin = new Thickness(1.5, 0, 1.5, 0),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    Child = txt
                };
                ch.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ch.Opacity = 0.72; };
                ch.MouseLeave += delegate { ch.Opacity = 1.0; };
                ch.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    ch.Opacity = 1.0;
                    TriggerChip(mins);
                };
                chips.Add(ch);
                chipTxts.Add(txt);
                chipRow.Children.Add(ch);
            }
            stack.Children.Add(chipRow);

            card.Child = stack;
            ApplySkin();
            UpdateTimerUi();
            countTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            countTimer.Tick += delegate { UpdateTimerUi(); };
            Closed += delegate { countTimer.Stop(); };
            return card;
        }

        void ApplySkin()
        {
            int ti = Math.Max(0, Array.IndexOf(ThemeKeys, ThemeKey));
            bool isLight = ThemeKey == "light";
            Color acc = AccColor();
            byte opByte = (byte)GadgetAssets.OptInt(Opts, "opacity", 190, 45, 255);

            Color bgC = GadgetAssets.Hex(ThemeBg[ti], opByte);
            card.Background = new SolidColorBrush(bgC);
            card.CornerRadius = new CornerRadius(RadVal);
            GadgetAssets.SetRoundClip(card, RadVal);
            card.BorderBrush = isLight ? GadgetAssets.HexBrush("#0f172a", 28) : GadgetAssets.HexBrush("#ffffff", 28);

            powerBtn.Background = new SolidColorBrush(Color.FromArgb(isLight ? (byte)22 : (byte)32, acc.R, acc.G, acc.B));
            powerBtn.BorderBrush = new SolidColorBrush(Color.FromArgb(145, acc.R, acc.G, acc.B));
            powerIconArc.Stroke = new SolidColorBrush(acc);
            powerIconBar.Stroke = new SolidColorBrush(acc);
            ringTrack.Stroke = isLight ? GadgetAssets.HexBrush("#0f172a", 22) : GadgetAssets.HexBrush("#ffffff", 26);
            ringArc.Stroke = new SolidColorBrush(acc);

            labelTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#f1f5f9");
            subTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#475569" : "#94a3b8");

            if (cancelChip != null)
            {
                cancelChip.Visibility = targetUtc.HasValue ? Visibility.Visible : Visibility.Collapsed;
                cancelChip.Background = new SolidColorBrush(Color.FromArgb(42, acc.R, acc.G, acc.B));
                cancelChip.BorderBrush = new SolidColorBrush(Color.FromArgb(145, acc.R, acc.G, acc.B));
                cancelChipTxt.Foreground = new SolidColorBrush(acc);
            }
            for (int i = 0; i < chips.Count; i++)
            {
                bool active = targetUtc.HasValue && totalSecs == chipMins[i] * 60;
                chips[i].Background = active ? new SolidColorBrush(acc) : (isLight ? GadgetAssets.HexBrush("#0f172a", 16) : GadgetAssets.HexBrush("#ffffff", 18));
                chips[i].BorderBrush = active ? new SolidColorBrush(acc) : (isLight ? GadgetAssets.HexBrush("#0f172a", 26) : GadgetAssets.HexBrush("#ffffff", 28));
                chipTxts[i].Foreground = active ? Brushes.White : GadgetAssets.HexBrush(isLight ? "#334155" : "#cbd5e1");
                chips[i].Opacity = (targetUtc.HasValue && !active) ? 0.50 : 1.0;
            }
        }

        void UpdateTimerUi()
        {
            if (!targetUtc.HasValue)
            {
                if (countTimer != null) countTimer.Stop();
                subTxt.Text = "click to turn off";
                ringArc.Data = null;
                ApplySkin();
                return;
            }
            if (countTimer != null && !countTimer.IsEnabled) countTimer.Start();
            double rem = (targetUtc.Value - DateTime.UtcNow).TotalSeconds;
            if (rem <= 0)
            {
                targetUtc = null;
                if (countTimer != null) countTimer.Stop();
                ringArc.Data = null;
                subTxt.Text = "click to turn off";
                ApplySkin();
                TurnOff();
                return;
            }
            int mm = (int)(rem / 60);
            int ss = (int)(rem % 60);
            subTxt.Text = "off in " + mm.ToString("00") + ":" + ss.ToString("00");
            ApplySkin();
            double frac = Math.Max(0.01, Math.Min(0.999, rem / Math.Max(1, totalSecs)));
            double angle = frac * 360.0;
            double rad = (angle - 90) * Math.PI / 180.0;
            double r = 31, cx = 33, cy = 33;
            double sx = cx, sy = cy - r;
            double ex = cx + r * Math.Cos(rad), ey = cy + r * Math.Sin(rad);
            var fig = new PathFigure { StartPoint = new Point(sx, sy) };
            fig.Segments.Add(new ArcSegment(new Point(ex, ey), new Size(r, r), 0, angle > 180, SweepDirection.Clockwise, true));
            var geom = new PathGeometry();
            geom.Figures.Add(fig);
            ringArc.Data = geom;
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();
                var sTh = GadgetAssets.SettingsSection("پوسته");
                var wpTh = new WrapPanel();
                Action rTh = null;
                rTh = delegate
                {
                    wpTh.Children.Clear();
                    for (int i = 0; i < ThemeKeys.Length; i++)
                    {
                        string k = ThemeKeys[i];
                        wpTh.Children.Add(GadgetAssets.SettingsPill(ThemeNames[i], ThemeKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); rTh(); }));
                    }
                };
                rTh();
                sTh.Children.Add(wpTh);
                root.Children.Add(sTh);

                var sAcc = GadgetAssets.SettingsSection("رنگ دکمه و حلقه");
                var wpAcc = new WrapPanel();
                Action rAcc = null;
                rAcc = delegate
                {
                    wpAcc.Children.Clear();
                    for (int i = 0; i < AccKeys.Length; i++)
                    {
                        string k = AccKeys[i];
                        wpAcc.Children.Add(GadgetAssets.SettingsSwatch(AccHex[i], AccKey == k, delegate { Opts["accent"] = k; ScheduleSave(); ApplySkin(); rAcc(); }));
                    }
                };
                rAcc();
                sAcc.Children.Add(wpAcc);
                root.Children.Add(sAcc);

                root.Children.Add(GadgetAssets.SettingsSlider("گردی گوشه", 0, 24, RadVal, 1,
                    v => Persian.Digits((int)Math.Round(v)) + " px",
                    v => { Opts["radius"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 45, 255, GadgetAssets.OptInt(Opts, "opacity", 190, 45, 255), 5,
                    v => Persian.Digits((int)Math.Round(v / 2.55)) + "٪",
                    v => { Opts["opacity"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                return GadgetAssets.CreateSettingsWindow("تنظیمات Display Off", 340, 390, root);
            });
        }
    }

    /// <summary>
    /// Exact 1:1 native recreation of 1327_autoshutdown_gadgetsrevived.com.gadget:
    /// - All 42 REAL PNG skins (skins/back.png, back1..41.png) at native 130x75 ratio
    /// - Exact gadget.html layout: at: --:-- / --:--:--, status icon, _down/_up cover toggle + cover.png,
    ///   autoload.gif (Repeat LED), ForceSleep.gif LED, Cancel/Load links, 5/6 button sprites (Normal/Hover/Down)
    /// - Exact fl_*.html dark confirmation flyout card (with inline error if Hibernate is disabled)
    /// - Exact settings.html + gadget-hub footer settings dialog (Select Action, Set Timer, Set Time,
    ///   Repeat, Advanced Options, Vista Quick Launch icons, Skins 0..41 preview with arrows,
    ///   Buttons Configuration, and Cancel / Scale % / OK footer bar)!
    /// </summary>
    public sealed class AutoShutdownWidget : UtilityWidget
    {
        const string Folder = "1327_autoshutdown_gadgetsrevived.com.gadget";
        const int MaxSkin = 41; // skins/back.png (0) .. skins/back41.png (41)

        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

        public override string Id { get { return "1327-autoshutdown-gadgetsrevived-com"; } }
        public override string Title { get { return "AutoShutdown"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(260, 150); } }
        protected override int DefaultRow { get { return 13; } }

        Border chassis, statusOrb, downBtn, coverShutter, alLed, fsLed, timerBtn, displayHit;
        Image skinImg;
        System.Windows.Shapes.Path statusGlyph, downChevron;
        TextBlock atLabel, atValTxt, containTxt, cancTxt, loadTxt;
        System.Windows.Controls.Primitives.UniformGrid btnBar;
        DateTime? scheduledUtc;
        string scheduledAction = "none";
        bool buttonsCovered;
        DispatcherTimer countTimer;
        Window activeFlyout;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        int SkinIndex { get { return GadgetAssets.OptInt(Opts, "CurrSkin", 4, 0, MaxSkin); } }
        string ButtonSet
        {
            get
            {
                string raw = GadgetAssets.Opt(Opts, "chkButton", "ButtonSet=Five_H");
                if (raw.StartsWith("ButtonSet=", StringComparison.OrdinalIgnoreCase)) raw = raw.Substring("ButtonSet=".Length);
                return (raw == "Six" || raw == "Five_S" || raw == "Five_H") ? raw : "Five_H";
            }
        }
        bool ForceSleep
        {
            get
            {
                string raw = GadgetAssets.Opt(Opts, "ForceSleep", "ForceSleep=OFF").Trim();
                if (raw.StartsWith("ForceSleep=", StringComparison.OrdinalIgnoreCase)) raw = raw.Substring("ForceSleep=".Length);
                return raw == "1" || raw.Equals("true", StringComparison.OrdinalIgnoreCase) || raw.Equals("ON", StringComparison.OrdinalIgnoreCase) || raw.Equals("yes", StringComparison.OrdinalIgnoreCase);
            }
        }
        bool RepeatOn
        {
            get
            {
                string raw = GadgetAssets.Opt(Opts, "autoLD", "Repeat=OFF").Trim();
                if (raw.StartsWith("Repeat=", StringComparison.OrdinalIgnoreCase)) raw = raw.Substring("Repeat=".Length);
                return raw == "1" || raw.Equals("true", StringComparison.OrdinalIgnoreCase) || raw.Equals("ON", StringComparison.OrdinalIgnoreCase) || raw.Equals("yes", StringComparison.OrdinalIgnoreCase);
            }
        }

        static string NormalizeAction(string raw)
        {
            if (String.IsNullOrEmpty(raw)) return "none";
            raw = raw.Trim();
            if (raw.StartsWith("Action=", StringComparison.OrdinalIgnoreCase)) raw = raw.Substring("Action=".Length);
            raw = raw.ToLowerInvariant();
            if (raw == "shutdown") return "shutdown";
            if (raw == "restart") return "restart";
            if (raw == "hibernation" || raw == "hibernate") return "hibernation";
            if (raw == "suspend" || raw == "sleep") return "suspend";
            if (raw == "logoff") return "logoff";
            if (raw == "lockon" || raw == "lock") return "lockon";
            return "none";
        }

        static string SkinFile(int idx)
        {
            idx = Math.Max(0, Math.Min(MaxSkin, idx));
            return idx == 0 ? "skins/back.png" : ("skins/back" + idx + ".png");
        }

        public AutoShutdownWidget(NativeStore store) : base(store)
        {
            scheduledAction = NormalizeAction(GadgetAssets.Opt(Opts, "action", GadgetAssets.Opt(Opts, "Action", "none")));
            string hStr = GadgetAssets.Opt(Opts, "Hours", "");
            string mStr = GadgetAssets.Opt(Opts, "Minutes", "");
            int hh, mm;
            if (scheduledAction != "none" && int.TryParse(hStr, out hh) && int.TryParse(mStr, out mm))
            {
                DateTime now = DateTime.Now;
                DateTime target = new DateTime(now.Year, now.Month, now.Day, Math.Max(0, Math.Min(23, hh)), Math.Max(0, Math.Min(59, mm)), 0);
                if (target <= now) target = target.AddDays(1);
                scheduledUtc = target.ToUniversalTime();
            }
        }

        static ImageSource LoadCleanSkinInterior(int idx)
        {
            var bmp = GadgetAssets.Load(Folder, SkinFile(idx)) ?? GadgetAssets.Load(Folder, "skins/back4.png");
            if (bmp == null) return null;
            try
            {
                int w = bmp.PixelWidth, h = bmp.PixelHeight;
                // Trim the blurry 2007 4-5px baked drop-shadow/bezel halo so the sharp vector chassis owns the rim
                int padX = w >= 40 ? 5 : 0;
                int padY = h >= 30 ? 5 : 0;
                var crop = new CroppedBitmap(bmp, new Int32Rect(padX, padY, Math.Max(1, w - padX * 2), Math.Max(1, h - padY * 2)));
                crop.Freeze();
                return crop;
            }
            catch { return bmp; }
        }

        static System.Windows.Media.Effects.DropShadowEffect MicroTextShadow()
        {
            var fx = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                Direction = 270,
                ShadowDepth = 1.2,
                BlurRadius = 2.4,
                Opacity = 0.85
            };
            fx.Freeze();
            return fx;
        }

        static System.Windows.Shapes.Path MakeVectorGlyph(string geom, double size, Brush stroke, double thickness)
        {
            return new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(geom),
                Stroke = stroke,
                StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
        }

        const string GlyphPower   = "M12,2.8 L12,11.2 M6.8,5.8 A7.8,7.8 0 1 0 17.2,5.8";
        const string GlyphHiber   = "M19.2,14.5 A7.8,7.8 0 0 1 9.5,4.8 A8.2,8.2 0 1 0 19.2,14.5 Z";
        const string GlyphSleep   = "M3.2,12 L6.8,12 L8.8,7.2 L11.8,16.8 L14.1,12 L20.8,12";
        const string GlyphRestart = "M20.2,12 A8.2,8.2 0 1 1 17.4,5.8 M20.2,4.2 L20.2,9.2 L15.2,9.2";
        const string GlyphLogoff  = "M13.5,3.8 L18.5,3.8 A1.6,1.6 0 0 1 20.1,5.4 L20.1,18.6 A1.6,1.6 0 0 1 18.5,20.2 L13.5,20.2 M9.8,8.2 L5.2,12 L9.8,15.8 M5.2,12 L15.2,12";
        const string GlyphLock    = "M6.5,10.5 L17.5,10.5 A1.5,1.5 0 0 1 19,12 L19,19 A1.5,1.5 0 0 1 17.5,20.5 L6.5,20.5 A1.5,1.5 0 0 1 5,19 L5,12 A1.5,1.5 0 0 1 6.5,10.5 Z M8.5,10.5 L8.5,7.2 A3.5,3.5 0 0 1 15.5,7.2 L15.5,10.5 M12,14.4 L12,16.8";
        const string GlyphClock   = "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z M12,7 L12,12.2 L15.6,14.4";
        const string GlyphGear    = "M12,8.4 A3.6,3.6 0 1 0 12,15.6 A3.6,3.6 0 1 0 12,8.4 Z M12,2.6 L12,5.0 M12,19.0 L12,21.4 M2.6,12 L5.0,12 M19.0,12 L21.4,12 M5.4,5.4 L7.1,7.1 M16.9,16.9 L18.6,18.6 M18.6,5.4 L16.9,7.1 M7.1,16.9 L5.4,18.6";

        protected override UIElement BuildContent()
        {
            // Native 260x150 Hi-DPI vector canvas (NO Viewbox scaling blur!)
            chassis = new Border
            {
                Width = 260,
                Height = 150,
                CornerRadius = new CornerRadius(15),
                FlowDirection = FlowDirection.LeftToRight,
                UseLayoutRounding = true,
                SnapsToDevicePixels = true,
                Background = GadgetAssets.HexBrush("#161A22")
            };
            TextOptions.SetTextFormattingMode(chassis, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(chassis, TextRenderingMode.ClearType);
            GadgetAssets.SetRoundClip(chassis, 15);

            var root = new Grid { Width = 260, Height = 150 };

            // 1. Cropped interior skin texture (all 42 original skins 0..41, zero jagged 130px border!)
            skinImg = new Image { Width = 260, Height = 150, Stretch = Stretch.Fill, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(skinImg, BitmapScalingMode.Fant);
            root.Children.Add(skinImg);

            // 2. Razor-sharp vector Vista glass specular top curve + bottom dark vignette
            var glassGloss = new Border
            {
                Height = 68,
                VerticalAlignment = VerticalAlignment.Top,
                CornerRadius = new CornerRadius(15, 15, 42, 42),
                IsHitTestVisible = false,
                Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(62, 255, 255, 255), 0.0),
                        new GradientStop(Color.FromArgb(24, 255, 255, 255), 0.55),
                        new GradientStop(Color.FromArgb(4, 255, 255, 255), 1.0)
                    }, 90)
            };
            root.Children.Add(glassGloss);

            // 3. Crisp 1.4px vector metallic outer rim + subtle inner shadow frame
            var outerRim = new Border
            {
                CornerRadius = new CornerRadius(15),
                BorderThickness = new Thickness(1.4),
                IsHitTestVisible = false,
                BorderBrush = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(195, 240, 246, 255), 0.0),
                        new GradientStop(Color.FromArgb(75, 148, 163, 184), 0.45),
                        new GradientStop(Color.FromArgb(145, 203, 213, 225), 1.0)
                    }, 90)
            };
            var innerRim = new Border
            {
                Margin = new Thickness(1.4),
                CornerRadius = new CornerRadius(13.6),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(135, 0, 0, 0)),
                IsHitTestVisible = false
            };
            root.Children.Add(outerRim);
            root.Children.Add(innerRim);

            // 4. Native Hi-DPI Vector Overlay Canvas (260x150 — exact 2x gadget.html coordinates!)
            var canvas = new Canvas { Width = 260, Height = 150, ClipToBounds = true };
            var txtShadow = MicroTextShadow();
            var uiFont = new FontFamily("Segoe UI, Verdana, Tahoma");
            var monoFont = new FontFamily("Consolas, Segoe UI, Verdana");

            // Clickable timer display hit area -> opens settings in one click
            displayHit = new Border
            {
                Width = 148, Height = 54,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = L10n.T("کلیک برای تنظیم تایمر AutoShutdown", "Click to open AutoShutdown timer settings")
            };
            displayHit.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            displayHit.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenSettings(); };
            Canvas.SetLeft(displayHit, 64); Canvas.SetTop(displayHit, 10);
            canvas.Children.Add(displayHit);

            // Exact gadget.html timer text at 2x native vector resolution
            var atInner = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            atLabel = new TextBlock
            {
                Text = "at: ",
                FontFamily = uiFont, FontSize = 15, FontWeight = FontWeights.SemiBold,
                Foreground = GadgetAssets.HexBrush("#D8FFFF"),
                Effect = txtShadow
            };
            atValTxt = new TextBlock
            {
                Text = "--:--",
                FontFamily = monoFont, FontSize = 15, FontWeight = FontWeights.Bold,
                Foreground = GadgetAssets.HexBrush("#D8FFFF"),
                Effect = txtShadow
            };
            atInner.Children.Add(atLabel);
            atInner.Children.Add(atValTxt);
            var atCenter = new Grid { Width = 148, IsHitTestVisible = false };
            atCenter.Children.Add(atInner);
            Canvas.SetLeft(atCenter, 64); Canvas.SetTop(atCenter, 11);
            canvas.Children.Add(atCenter);

            containTxt = new TextBlock
            {
                Text = "--:--:--",
                Width = 156,
                FontFamily = monoFont, FontSize = 24, FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                TextAlignment = TextAlignment.Center,
                Effect = txtShadow,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(containTxt, 60); Canvas.SetTop(containTxt, 31);
            canvas.Children.Add(containTxt);

            // 5. Crisp Vector Glossy Status Orb (40x40 at left=16, top=18)
            statusGlyph = MakeVectorGlyph(GlyphClock, 21, Brushes.White, 2.0);
            var orbContent = new Grid();
            orbContent.Children.Add(new Border
            {
                Height = 18,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(3, 2, 3, 0),
                CornerRadius = new CornerRadius(14, 14, 8, 8),
                IsHitTestVisible = false,
                Background = new LinearGradientBrush(Color.FromArgb(130, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 90)
            });
            orbContent.Children.Add(statusGlyph);

            statusOrb = new Border
            {
                Width = 40, Height = 40,
                CornerRadius = new CornerRadius(20),
                BorderThickness = new Thickness(1.5),
                BorderBrush = new SolidColorBrush(Color.FromArgb(190, 226, 232, 240)),
                Cursor = Cursors.Hand,
                ToolTip = L10n.T("تنظیمات تایمر", "Timer Settings"),
                Child = orbContent
            };
            statusOrb.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            statusOrb.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenSettings(); };
            Canvas.SetLeft(statusOrb, 16); Canvas.SetTop(statusOrb, 18);
            canvas.Children.Add(statusOrb);

            // 6. Crisp Vector Repeat LED ("RPT") & ForceSleep LED ("FS")
            alLed = new Border
            {
                Padding = new Thickness(5, 1.5, 5, 1.5),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Color.FromArgb(205, 16, 185, 129)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(180, 209, 250, 229)),
                BorderThickness = new Thickness(0.8),
                Visibility = Visibility.Collapsed,
                ToolTip = "Repeat: ON",
                Child = new TextBlock { Text = "RPT", FontFamily = uiFont, FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White }
            };
            Canvas.SetLeft(alLed, 188); Canvas.SetTop(alLed, 12);
            canvas.Children.Add(alLed);

            fsLed = new Border
            {
                Padding = new Thickness(5, 1.5, 5, 1.5),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Color.FromArgb(210, 217, 119, 6)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(180, 254, 243, 199)),
                BorderThickness = new Thickness(0.8),
                Visibility = Visibility.Collapsed,
                ToolTip = "ForceSleep: ON",
                Child = new TextBlock { Text = "FS", FontFamily = uiFont, FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White }
            };
            Canvas.SetLeft(fsLed, 18); Canvas.SetTop(fsLed, 69);
            canvas.Children.Add(fsLed);

            // 7. Crisp Vector Cover Toggle Pill (_down / _up at left=68, top=67)
            downChevron = MakeVectorGlyph("M5,8.5 L12,15.5 L19,8.5", 11, Brushes.White, 2.2);
            downBtn = new Border
            {
                Width = 28, Height = 20,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Color.FromArgb(110, 10, 14, 22)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(130, 255, 255, 255)),
                BorderThickness = new Thickness(0.9),
                Cursor = Cursors.Hand,
                ToolTip = L10n.T("پوشاندن / باز کردن دکمه‌ها", "Cover / Uncover Shortcuts"),
                Child = downChevron
            };
            downBtn.MouseEnter += delegate { downBtn.Background = new SolidColorBrush(Color.FromArgb(175, 255, 255, 255)); downChevron.Stroke = GadgetAssets.HexBrush("#0F172A"); };
            downBtn.MouseLeave += delegate { downBtn.Background = new SolidColorBrush(Color.FromArgb(110, 10, 14, 22)); downChevron.Stroke = Brushes.White; };
            downBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            downBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ToggleCover(); };
            Canvas.SetLeft(downBtn, 68); Canvas.SetTop(downBtn, 67);
            canvas.Children.Add(downBtn);

            // 8. Crisp Vector Cancel / Load links (left=116, top=68, #FFF8C4)
            cancTxt = new TextBlock
            {
                Text = "Cancel",
                FontFamily = uiFont, FontSize = 13.5, FontWeight = FontWeights.SemiBold,
                Foreground = GadgetAssets.HexBrush("#FFF6BF"),
                Effect = txtShadow,
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
                ToolTip = L10n.T("لغو تایمر فعال", "Cancel Active Timer")
            };
            cancTxt.MouseEnter += delegate { cancTxt.TextDecorations = TextDecorations.Underline; };
            cancTxt.MouseLeave += delegate { cancTxt.TextDecorations = null; };
            cancTxt.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            cancTxt.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; CancelSchedule(); };
            Canvas.SetLeft(cancTxt, 118); Canvas.SetTop(cancTxt, 67);
            canvas.Children.Add(cancTxt);

            loadTxt = new TextBlock
            {
                Text = "Load",
                FontFamily = uiFont, FontSize = 13.5, FontWeight = FontWeights.SemiBold,
                Foreground = GadgetAssets.HexBrush("#FFF6BF"),
                Effect = txtShadow,
                Cursor = Cursors.Hand,
                Visibility = Visibility.Visible,
                ToolTip = L10n.T("بارگذاری آخرین تنظیم تایمر", "Load Last Settings")
            };
            loadTxt.MouseEnter += delegate { loadTxt.TextDecorations = TextDecorations.Underline; };
            loadTxt.MouseLeave += delegate { loadTxt.TextDecorations = null; };
            loadTxt.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            loadTxt.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; LoadLastSchedule(); };
            Canvas.SetLeft(loadTxt, 122); Canvas.SetTop(loadTxt, 67);
            canvas.Children.Add(loadTxt);

            // 9. Razor-sharp SVG Gear Settings Button (top-right, 26x26)
            var gearPath = MakeVectorGlyph(GlyphGear, 14, Brushes.White, 1.85);
            timerBtn = new Border
            {
                Width = 26, Height = 26,
                CornerRadius = new CornerRadius(7),
                Background = new SolidColorBrush(Color.FromArgb(128, 14, 18, 26)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(145, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Opacity = 0.86,
                ToolTip = L10n.T("باز کردن تنظیمات AutoShutdown", "Open AutoShutdown Settings"),
                Child = gearPath
            };
            timerBtn.MouseEnter += delegate { timerBtn.Opacity = 1.0; timerBtn.Background = new SolidColorBrush(Color.FromArgb(220, 15, 118, 110)); };
            timerBtn.MouseLeave += delegate { timerBtn.Opacity = 0.86; timerBtn.Background = new SolidColorBrush(Color.FromArgb(128, 14, 18, 26)); };
            timerBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            timerBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenSettings(); };
            Canvas.SetLeft(timerBtn, 224); Canvas.SetTop(timerBtn, 10);
            canvas.Children.Add(timerBtn);

            // 10. Recessed Metallic Button Dock Tray (replaces blurry 111x19 undercover.png!)
            var dockTray = new Border
            {
                Width = 228, Height = 40,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(3, 3, 3, 3),
                Background = new SolidColorBrush(Color.FromArgb(165, 6, 8, 12)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(115, 255, 255, 255)),
                BorderThickness = new Thickness(0.9)
            };
            btnBar = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
            dockTray.Child = btnBar;
            Canvas.SetLeft(dockTray, 16); Canvas.SetTop(dockTray, 96);
            canvas.Children.Add(dockTray);

            // 11. Razor-sharp Vector Metallic Protective Shutter (replaces blurry 115x22 cover.png!)
            var shutterGrid = new Grid();
            shutterGrid.Children.Add(new Border
            {
                Height = 16, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(2, 1, 2, 0),
                CornerRadius = new CornerRadius(7, 7, 3, 3), IsHitTestVisible = false,
                Background = new LinearGradientBrush(Color.FromArgb(85, 255, 255, 255), Color.FromArgb(8, 255, 255, 255), 90)
            });
            var gripStack = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            gripStack.Children.Add(new Border { Width = 46, Height = 2, CornerRadius = new CornerRadius(1), Background = new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)), Margin = new Thickness(0, 0, 10, 0) });
            gripStack.Children.Add(MakeVectorGlyph("M5,15 L12,8 L19,15", 11, new SolidColorBrush(Color.FromArgb(195, 226, 232, 240)), 2.0));
            gripStack.Children.Add(new Border { Width = 46, Height = 2, CornerRadius = new CornerRadius(1), Background = new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)), Margin = new Thickness(10, 0, 0, 0) });
            shutterGrid.Children.Add(gripStack);

            coverShutter = new Border
            {
                Width = 232, Height = 44,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1.2),
                BorderBrush = new SolidColorBrush(Color.FromArgb(170, 203, 213, 225)),
                Background = GadgetAssets.Grad(GadgetAssets.Hex("#334155"), GadgetAssets.Hex("#0F172A"), 90),
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
                ToolTip = L10n.T("کلیک برای باز کردن دکمه‌ها", "Click to uncover buttons"),
                Child = shutterGrid
            };
            coverShutter.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            coverShutter.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ToggleCover(); };
            Canvas.SetLeft(coverShutter, 14); Canvas.SetTop(coverShutter, 94);
            canvas.Children.Add(coverShutter);

            root.Children.Add(canvas);
            chassis.Child = root;

            ApplySkin();
            BuildButtons();
            UpdateCountdown();
            countTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            countTimer.Tick += delegate { UpdateCountdown(); };
            if (scheduledUtc.HasValue) countTimer.Start();
            Closed += delegate
            {
                countTimer.Stop();
                CloseFlyout();
            };
            return chassis;
        }

        void ToggleCover()
        {
            buttonsCovered = !buttonsCovered;
            if (coverShutter != null) coverShutter.Visibility = buttonsCovered ? Visibility.Visible : Visibility.Collapsed;
            if (downChevron != null) downChevron.Data = Geometry.Parse(buttonsCovered ? "M5,15.5 L12,8.5 L19,15.5" : "M5,8.5 L12,15.5 L19,8.5");
            if (downBtn != null)
                downBtn.ToolTip = buttonsCovered ? L10n.T("باز کردن دکمه‌ها", "Uncover Buttons") : L10n.T("پوشاندن دکمه‌ها", "Cover Buttons");
        }

        public override void RefreshLocalization()
        {
            base.RefreshLocalization();
            if (timerBtn != null) timerBtn.ToolTip = L10n.T("باز کردن تنظیمات AutoShutdown", "Open AutoShutdown Settings");
            if (displayHit != null) displayHit.ToolTip = L10n.T("کلیک برای تنظیم تایمر AutoShutdown", "Click to open AutoShutdown timer settings");
            if (cancTxt != null) cancTxt.ToolTip = L10n.T("لغو تایمر فعال", "Cancel Active Timer");
            if (loadTxt != null) loadTxt.ToolTip = L10n.T("بارگذاری آخرین تنظیم تایمر", "Load Last Settings");
            BuildButtons();
        }

        void ApplySkin()
        {
            ApplySkinPreview(SkinIndex);
        }

        void ApplySkinPreview(int idx)
        {
            if (skinImg != null)
                skinImg.Source = LoadCleanSkinInterior(idx);
            if (chassis != null)
                chassis.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
            if (fsLed != null)
                fsLed.Visibility = ForceSleep ? Visibility.Visible : Visibility.Collapsed;
        }

        void BuildButtons()
        {
            if (btnBar == null) return;
            btnBar.Children.Clear();
            string set = ButtonSet;
            if (set == "Six")
            {
                btnBar.Columns = 6;
                AddVectorKeycap(GlyphPower,   "#A8151F", "#5A070D", "#DC2626", "Shutdown",                   delegate { ShowConfirmFlyout("shutdown"); });
                AddVectorKeycap(GlyphHiber,   "#B45309", "#652B04", "#EA580C", "Hibernation",                delegate { ShowConfirmFlyout("hibernation"); });
                AddVectorKeycap(GlyphSleep,   "#9A8F0E", "#524C06", "#CA8A04", ForceSleep ? "Force Sleep" : "Suspend", delegate { ShowConfirmFlyout("suspend"); });
                AddVectorKeycap(GlyphRestart, "#15803D", "#08421D", "#22C55E", "Restart",                    delegate { ShowConfirmFlyout("restart"); });
                AddVectorKeycap(GlyphLogoff,  "#1D4ED8", "#0E2468", "#3B82F6", "Log Off",                    delegate { ShowConfirmFlyout("logoff"); });
                AddVectorKeycap(GlyphLock,    "#7E22CE", "#420F6E", "#A855F7", "Lock WorkStation",           delegate { ExecuteAction("lockon"); });
            }
            else if (set == "Five_S")
            {
                btnBar.Columns = 5;
                AddVectorKeycap(GlyphPower,   "#A8151F", "#5A070D", "#DC2626", "Shutdown",                   delegate { ShowConfirmFlyout("shutdown"); });
                AddVectorKeycap(GlyphSleep,   "#9A8F0E", "#524C06", "#CA8A04", ForceSleep ? "Force Sleep" : "Suspend", delegate { ShowConfirmFlyout("suspend"); });
                AddVectorKeycap(GlyphRestart, "#15803D", "#08421D", "#22C55E", "Restart",                    delegate { ShowConfirmFlyout("restart"); });
                AddVectorKeycap(GlyphLogoff,  "#1D4ED8", "#0E2468", "#3B82F6", "Log Off",                    delegate { ShowConfirmFlyout("logoff"); });
                AddVectorKeycap(GlyphLock,    "#7E22CE", "#420F6E", "#A855F7", "Lock WorkStation",           delegate { ExecuteAction("lockon"); });
            }
            else // Five_H
            {
                btnBar.Columns = 5;
                AddVectorKeycap(GlyphPower,   "#A8151F", "#5A070D", "#DC2626", "Shutdown",                   delegate { ShowConfirmFlyout("shutdown"); });
                AddVectorKeycap(GlyphHiber,   "#B45309", "#652B04", "#EA580C", "Hibernation",                delegate { ShowConfirmFlyout("hibernation"); });
                AddVectorKeycap(GlyphRestart, "#15803D", "#08421D", "#22C55E", "Restart",                    delegate { ShowConfirmFlyout("restart"); });
                AddVectorKeycap(GlyphLogoff,  "#1D4ED8", "#0E2468", "#3B82F6", "Log Off",                    delegate { ShowConfirmFlyout("logoff"); });
                AddVectorKeycap(GlyphLock,    "#7E22CE", "#420F6E", "#A855F7", "Lock WorkStation",           delegate { ExecuteAction("lockon"); });
            }
        }

        void AddVectorKeycap(string glyphData, string topHex, string botHex, string hovHex, string tip, Action click)
        {
            var normBg = GadgetAssets.Grad(GadgetAssets.Hex(topHex), GadgetAssets.Hex(botHex), 90);
            var hovBg  = GadgetAssets.Grad(GadgetAssets.Hex(hovHex), GadgetAssets.Hex(topHex), 90);
            var downBg = GadgetAssets.Grad(GadgetAssets.Hex(botHex), GadgetAssets.Hex("#090B10"), 90);

            var g = new Grid();
            g.Children.Add(new Border
            {
                Height = 14, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1, 1, 1, 0),
                CornerRadius = new CornerRadius(5, 5, 2, 2), IsHitTestVisible = false,
                Background = new LinearGradientBrush(Color.FromArgb(95, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 90)
            });
            g.Children.Add(MakeVectorGlyph(glyphData, 16, Brushes.White, 2.0));

            var cap = new Border
            {
                Margin = new Thickness(1.5, 0, 1.5, 0),
                CornerRadius = new CornerRadius(6),
                Background = normBg,
                BorderBrush = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)),
                BorderThickness = new Thickness(0.9),
                Cursor = Cursors.Hand,
                ToolTip = tip,
                Child = g
            };
            cap.MouseEnter += delegate { cap.Background = hovBg; cap.BorderBrush = Brushes.White; };
            cap.MouseLeave += delegate { cap.Background = normBg; cap.BorderBrush = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)); };
            cap.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; cap.Background = downBg; };
            cap.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; cap.Background = hovBg; click(); };
            btnBar.Children.Add(cap);
        }

        void CloseFlyout()
        {
            if (activeFlyout != null)
            {
                try { activeFlyout.Close(); } catch { }
                activeFlyout = null;
            }
        }

        /// <summary>
        /// Exact native recreation of fl_shutdown.html / fl_restart.html / fl_hibernation.html /
        /// fl_suspend.html / fl_sleep.html / fl_logoff.html + css/flyout.css!
        /// </summary>
        void ShowConfirmFlyout(string action)
        {
            CloseFlyout();
            string accentHex = "#E5484D";
            string title = L10n.T("خاموش کردن کامپیوتر؟", "Shut down computer?");
            string sub = L10n.T("همهٔ برنامه‌ها بسته می‌شوند.", "All open apps will close.");
            string svgData = "M12,3 L12,11 M7.3,6.4 A7.6,7.6 0 1 0 16.7,6.4";

            if (action == "restart")
            {
                accentHex = "#E5484D";
                title = L10n.T("ری‌استارت کنم؟", "Restart computer?");
                sub = L10n.T("برنامه‌ها بسته و سیستم دوباره بالا می‌آید.", "Apps close and Windows restarts.");
                svgData = "M20,12 A8,8 0 1 1 17.4,6.1 M20,4.6 L20,9.2 L15.4,9.2";
            }
            else if (action == "hibernation")
            {
                accentHex = "#E3A008";
                title = L10n.T("هایبرنیت کنم؟", "Hibernate computer?");
                sub = L10n.T("وضعیت روی دیسک ذخیره و سیستم خاموش می‌شود.", "Saves state to disk and powers off.");
                svgData = "M20,14.2 A8.2,8.2 0 0 1 9.8,4 A8.6,8.6 0 1 0 20,14.2 Z";
            }
            else if (action == "suspend")
            {
                accentHex = "#6E8BFF";
                title = ForceSleep ? L10n.T("به خواب ببرم؟", "Force sleep now?") : L10n.T("به حالت تعلیق ببرم؟", "Put PC to sleep?");
                sub = ForceSleep
                    ? L10n.T("Force Sleep فعال است؛ سیستم کامل خواب می‌رود.", "Force Sleep is ON; entering sleep now.")
                    : L10n.T("کارها در حافظه می‌مانند و سریع برمی‌گردند.", "Session stays in RAM for fast resume.");
                svgData = "M3.5,12 L6.7,12 L8.7,7.8 L11.7,16.2 L13.9,12 L20.5,12";
            }
            else if (action == "logoff")
            {
                accentHex = "#58A6FF";
                title = L10n.T("از حساب خارج شوم؟", "Log off account?");
                sub = L10n.T("برنامه‌ها بسته می‌شوند.", "All running apps will close.");
                svgData = "M14,4 L18.5,4 A1.5,1.5 0 0 1 20,5.5 L20,18.5 A1.5,1.5 0 0 1 18.5,20 L14,20 M10,8.5 L5.5,12 L10,15.5 M5.5,12 L15,12";
            }

            Color acc = GadgetAssets.Hex(accentHex);
            var subTxt = new TextBlock
            {
                Text = sub,
                FontSize = 10.5,
                Foreground = GadgetAssets.HexBrush("#9AA5B2"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            };

            var card = new Border
            {
                Width = 216,
                Padding = new Thickness(12, 11, 12, 12),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1, 2.2, 1, 1),
                BorderBrush = new SolidColorBrush(acc),
                Background = GadgetAssets.Grad(GadgetAssets.Hex("#1E232B"), GadgetAssets.Hex("#171B22"), 90)
            };
            GadgetAssets.SetRoundClip(card, 10);

            var stack = new StackPanel { FlowDirection = L10n.Flow };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 11) };
            var icoBox = new Border
            {
                Width = 26, Height = 26,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(42, acc.R, acc.G, acc.B)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(80, acc.R, acc.G, acc.B)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse(svgData),
                    Stroke = new SolidColorBrush(acc),
                    StrokeThickness = 1.9,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    Width = 15, Height = 15, Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            DockPanel.SetDock(icoBox, Dock.Left);
            head.Children.Add(icoBox);
            var titles = new StackPanel();
            titles.Children.Add(new TextBlock { Text = title, FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush("#F4F7FB") });
            titles.Children.Add(subTxt);
            head.Children.Add(titles);
            stack.Children.Add(head);

            var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 1 };
            var okBtn = new Border
            {
                Height = 27, CornerRadius = new CornerRadius(7), Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 4, 0),
                Background = new SolidColorBrush(acc),
                Child = new TextBlock { Text = L10n.T("تأیید", "Confirm"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            var cancelBtn = new Border
            {
                Height = 27, CornerRadius = new CornerRadius(7), Cursor = Cursors.Hand,
                Margin = new Thickness(4, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(14, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = L10n.T("انصراف", "Cancel"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = GadgetAssets.HexBrush("#CBD5E1"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            row.Children.Add(okBtn);
            row.Children.Add(cancelBtn);
            stack.Children.Add(row);
            card.Child = stack;

            var fly = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                SizeToContent = SizeToContent.WidthAndHeight,
                ShowInTaskbar = false,
                Topmost = true,
                FontFamily = L10n.UiFont,
                Content = card
            };
            double fx = Left - 224;
            if (fx < 8) fx = Left + ActualWidth + 8;
            fly.Left = fx;
            fly.Top = Math.Max(8, Top);

            okBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                string err = ExecuteAction(action);
                if (String.IsNullOrEmpty(err))
                {
                    CloseFlyout();
                }
                else
                {
                    subTxt.Text = err;
                    subTxt.Foreground = new SolidColorBrush(acc);
                    subTxt.FontWeight = FontWeights.SemiBold;
                }
            };
            cancelBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; CloseFlyout(); };
            fly.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) CloseFlyout(); };
            fly.Deactivated += delegate { CloseFlyout(); };

            activeFlyout = fly;
            fly.Show();
        }

        string ExecuteAction(string action)
        {
            action = NormalizeAction(action);
            try
            {
                switch (action)
                {
                    case "shutdown":
                        Process.Start(new ProcessStartInfo("shutdown.exe", "/s /f /t 0") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
                        return null;
                    case "restart":
                        Process.Start(new ProcessStartInfo("shutdown.exe", "/r /f /t 0") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
                        return null;
                    case "logoff":
                        Process.Start(new ProcessStartInfo("shutdown.exe", "/l /f") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
                        return null;
                    case "suspend":
                        if (!SetSuspendState(false, ForceSleep, false))
                            return L10n.T("خواب انجام نشد.", "Sleep failed.");
                        return null;
                    case "hibernation":
                        if (!SetSuspendState(true, false, false))
                            return L10n.T("هایبرنیت روی این سیستم فعال نیست — از «خواب» استفاده کن.", "Hibernate is disabled on this PC — use Sleep.");
                        return null;
                    case "lockon":
                        LockWorkStation();
                        return null;
                }
            }
            catch (Exception ex) { return ex.Message; }
            return null;
        }

        void ScheduleAtTime(int hh, int mm, string action, bool repeat)
        {
            scheduledAction = NormalizeAction(action);
            if (scheduledAction == "none") { CancelSchedule(); return; }
            hh = Math.Max(0, Math.Min(23, hh));
            mm = Math.Max(0, Math.Min(59, mm));
            DateTime now = DateTime.Now;
            DateTime target = new DateTime(now.Year, now.Month, now.Day, hh, mm, 0);
            if (target <= now) target = target.AddDays(1);
            scheduledUtc = target.ToUniversalTime();

            Opts["Hours"] = hh.ToString(CultureInfo.InvariantCulture);
            Opts["Minutes"] = mm.ToString(CultureInfo.InvariantCulture);
            Opts["action"] = "Action=" + scheduledAction;
            Opts["autoLD"] = repeat ? "Repeat=ON" : "Repeat=OFF";
            // Save "last settings" for the Load link (equivalent to settings.asr)
            Opts["LastHours"] = hh.ToString(CultureInfo.InvariantCulture);
            Opts["LastMinutes"] = mm.ToString(CultureInfo.InvariantCulture);
            Opts["LastAction"] = scheduledAction;
            Opts["LastRepeat"] = repeat ? "1" : "0";
            ScheduleSave();

            if (countTimer != null) countTimer.Start();
            UpdateCountdown();
        }

        void LoadLastSchedule()
        {
            string act = NormalizeAction(GadgetAssets.Opt(Opts, "LastAction", ""));
            int hh, mm;
            if (act == "none" || !int.TryParse(GadgetAssets.Opt(Opts, "LastHours", ""), out hh) || !int.TryParse(GadgetAssets.Opt(Opts, "LastMinutes", ""), out mm))
            {
                OpenSettings();
                return;
            }
            bool rep = GadgetAssets.Opt(Opts, "LastRepeat", "0") == "1";
            ScheduleAtTime(hh, mm, act, rep);
        }

        void CancelSchedule()
        {
            scheduledUtc = null;
            scheduledAction = "none";
            Opts["Hours"] = "";
            Opts["Minutes"] = "";
            Opts["action"] = "Action=none";
            Opts["autoLD"] = "Repeat=OFF";
            ScheduleSave();
            if (countTimer != null) countTimer.Stop();
            try { Process.Start(new ProcessStartInfo("shutdown.exe", "/a") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden }); } catch { }
            UpdateCountdown();
        }

        void SetStatusOrbVisual(string action)
        {
            if (statusOrb == null || statusGlyph == null) return;
            string top = "#64748B", bot = "#1E293B", glyph = GlyphClock;
            if (action == "shutdown")      { top = "#DC2626"; bot = "#7F1D1D"; glyph = GlyphPower; }
            else if (action == "restart")  { top = "#22C55E"; bot = "#14532D"; glyph = GlyphRestart; }
            else if (action == "hibernation") { top = "#EA580C"; bot = "#7C2D12"; glyph = GlyphHiber; }
            else if (action == "suspend")  { top = "#CA8A04"; bot = "#713F12"; glyph = GlyphSleep; }
            else if (action == "logoff")   { top = "#3B82F6"; bot = "#1E3A8A"; glyph = GlyphLogoff; }
            else if (action == "lockon")   { top = "#A855F7"; bot = "#581C87"; glyph = GlyphLock; }
            statusOrb.Background = GadgetAssets.Grad(GadgetAssets.Hex(top), GadgetAssets.Hex(bot), 90);
            statusGlyph.Data = Geometry.Parse(glyph);
        }

        void UpdateCountdown()
        {
            if (fsLed != null) fsLed.Visibility = ForceSleep ? Visibility.Visible : Visibility.Collapsed;
            if (!scheduledUtc.HasValue || scheduledAction == "none")
            {
                if (countTimer != null) countTimer.Stop();
                if (atValTxt != null) atValTxt.Text = "--:--";
                if (containTxt != null) containTxt.Text = "--:--:--";
                SetStatusOrbVisual("none");
                if (cancTxt != null) cancTxt.Visibility = Visibility.Collapsed;
                if (loadTxt != null) loadTxt.Visibility = Visibility.Visible;
                if (alLed != null) alLed.Visibility = Visibility.Collapsed;
                return;
            }
            TimeSpan rem = scheduledUtc.Value - DateTime.UtcNow;
            if (rem.TotalSeconds <= 0)
            {
                string act = scheduledAction;
                bool rep = RepeatOn;
                int hh = GadgetAssets.OptInt(Opts, "Hours", 0, 0, 23);
                int mm = GadgetAssets.OptInt(Opts, "Minutes", 0, 0, 59);
                if (rep)
                {
                    // Reset for next day (exact gadget.js Reset())
                    DateTime nextDay = DateTime.Now.Date.AddDays(1).AddHours(hh).AddMinutes(mm);
                    scheduledUtc = nextDay.ToUniversalTime();
                    UpdateCountdown();
                }
                else
                {
                    CancelSchedule();
                }
                ExecuteAction(act);
                return;
            }
            if (atValTxt != null) atValTxt.Text = scheduledUtc.Value.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
            if (containTxt != null) containTxt.Text = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", (int)rem.TotalHours, rem.Minutes, rem.Seconds);
            SetStatusOrbVisual(scheduledAction);
            if (cancTxt != null) cancTxt.Visibility = Visibility.Visible;
            if (loadTxt != null) loadTxt.Visibility = Visibility.Collapsed;
            if (alLed != null) alLed.Visibility = RepeatOn ? Visibility.Visible : Visibility.Collapsed;
        }

        void CreateQuickLaunchShortcut(string lnkName, string icoName, string label)
        {
            try
            {
                string qlDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch");
                if (!Directory.Exists(qlDir)) qlDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string srcLnk = GadgetAssets.FindFile(Folder, "core/" + lnkName);
                if (!String.IsNullOrEmpty(srcLnk) && File.Exists(srcLnk)) File.Copy(srcLnk, System.IO.Path.Combine(qlDir, lnkName), true);
                string msDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft");
                string srcIco = GadgetAssets.FindFile(Folder, "images/" + icoName);
                if (!String.IsNullOrEmpty(srcIco) && File.Exists(srcIco) && Directory.Exists(msDir)) File.Copy(srcIco, System.IO.Path.Combine(msDir, icoName), true);
                MessageBox.Show(label + " shortcut has been added.", "AutoShutdown", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "AutoShutdown", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        void ClearQuickLaunchShortcuts()
        {
            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string qlDir = System.IO.Path.Combine(appData, @"Microsoft\Internet Explorer\Quick Launch");
                string deskDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string[] lnks = { "Shutdown.lnk", "Hibernation.lnk", "Restart.lnk", "LockOn.lnk", "Suspend.lnk", "LogOff.lnk", "ForceSleep.lnk" };
                foreach (string f in lnks)
                {
                    string p1 = System.IO.Path.Combine(qlDir, f);
                    string p2 = System.IO.Path.Combine(deskDir, f);
                    if (File.Exists(p1)) File.Delete(p1);
                    if (File.Exists(p2)) File.Delete(p2);
                }
                MessageBox.Show("Shortcuts and Icons have been deleted.", "AutoShutdown", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch { }
        }

        /// <summary>
        /// Exact 1:1 recreation of AutoShutdown settings.html + gadget-hub bottom footer bar
        /// (Select Action 2x3 checkboxes, Set Timer + Set Time 00..23/00..59 combos, Repeat,
        /// Advanced Options view, Vista Quick Launch bar 6 PNG icons, Skins 0..41 with left/right arrows,
        /// Buttons Configuration 3 radios, and Cancel | Scale % Slider | OK footer bar).
        /// </summary>
        public Window BuildSettingsWindow()
        {
            int origSkin = SkinIndex;
            int origScalePct = Math.Max(50, Math.Min(200, (int)Math.Round((Position.Scale <= 0 ? 1.0 : Position.Scale) * 100)));
            int draftSkin = origSkin;
            string draftBtnSet = ButtonSet;
            bool draftForceSleep = ForceSleep;
            bool committed = false;

            var verdana = new FontFamily("Verdana, Segoe UI, Tahoma");
            Brush blueHdr = GadgetAssets.HexBrush("#0000FF");
            Brush greenLbl = GadgetAssets.HexBrush("#008000");
            Brush redTxt = GadgetAssets.HexBrush("#A80000");
            Brush hrBrush = GadgetAssets.HexBrush("#CFCFD4");

            var win = new Window
            {
                Title = L10n.T("تنظیمات AutoShutdown", "AutoShutdown Settings"),
                Width = 236,
                Height = 524,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = Brushes.White,
                Foreground = Brushes.Black,
                FontFamily = verdana,
                FlowDirection = FlowDirection.LeftToRight,
                ShowInTaskbar = false
            };
            GadgetAssets.ApplyRoundedWindowCorners(win);
            GadgetAssets.ApplyDarkTitleBar(win, false);

            var outerDock = new DockPanel { LastChildFill = true };

            // ── Bottom Footer Bar (exact gadget-hub screenshot: انصراف | Scale Slider 100% | تأیید) ──
            var footer = new Border
            {
                Background = GadgetAssets.HexBrush("#F4F5F7"),
                BorderBrush = GadgetAssets.HexBrush("#DCDFE4"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(8, 7, 8, 8)
            };
            var footGrid = new Grid();
            footGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var btnCancel = new Button
            {
                Content = L10n.T("انصراف", "Cancel"),
                FontFamily = L10n.UiFont, FontSize = 11,
                Padding = new Thickness(9, 3, 9, 4),
                MinWidth = 54,
                Background = Brushes.White,
                BorderBrush = GadgetAssets.HexBrush("#CBD5E1"),
                Foreground = GadgetAssets.HexBrush("#1E293B"),
                Cursor = Cursors.Hand
            };
            Grid.SetColumn(btnCancel, 0);
            footGrid.Children.Add(btnCancel);

            var scalePanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            var scaleLbl = new TextBlock
            {
                Text = origScalePct + "%",
                FontSize = 10, FontWeight = FontWeights.SemiBold,
                Foreground = GadgetAssets.HexBrush("#334155"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 1)
            };
            var scaleSlider = new Slider
            {
                Minimum = 50, Maximum = 200, Value = origScalePct,
                TickFrequency = 5, IsSnapToTickEnabled = true,
                VerticalAlignment = VerticalAlignment.Center
            };
            scaleSlider.ValueChanged += delegate
            {
                int pct = (int)Math.Round(scaleSlider.Value);
                scaleLbl.Text = pct + "%";
                SetScalePercent(pct);
            };
            scalePanel.Children.Add(scaleLbl);
            scalePanel.Children.Add(scaleSlider);
            Grid.SetColumn(scalePanel, 1);
            footGrid.Children.Add(scalePanel);

            var btnOk = new Button
            {
                Content = L10n.T("تأیید", "OK"),
                FontFamily = L10n.UiFont, FontSize = 11, FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(11, 3, 11, 4),
                MinWidth = 54,
                Background = Brushes.White,
                BorderBrush = GadgetAssets.HexBrush("#94A3B8"),
                Foreground = GadgetAssets.HexBrush("#0F172A"),
                Cursor = Cursors.Hand,
                IsDefault = true
            };
            Grid.SetColumn(btnOk, 2);
            footGrid.Children.Add(btnOk);
            footer.Child = footGrid;
            DockPanel.SetDock(footer, Dock.Bottom);
            outerDock.Children.Add(footer);

            // ── Main Scrollable / Compact Settings Content (exact settings.html!) ──
            var main = new StackPanel { Margin = new Thickness(12, 8, 12, 6) };

            Func<UIElement> makeHr = delegate
            {
                return new Border { Height = 1, Background = hrBrush, Margin = new Thickness(0, 6, 0, 5) };
            };
            Func<string, TextBlock> makeBlueHeader = delegate(string txt)
            {
                return new TextBlock
                {
                    Text = txt, FontFamily = verdana, FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold, Foreground = blueHdr,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 4)
                };
            };

            // ── 1. Select Action (2x3 mutually exclusive checkboxes) ──
            main.Children.Add(makeBlueHeader("Select Action"));
            var actGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 3, Margin = new Thickness(4, 0, 4, 2) };
            var chkShut = new CheckBox { Content = "Shutdown", FontSize = 11, Margin = new Thickness(0, 1, 4, 2) };
            var chkRest = new CheckBox { Content = "Restart", FontSize = 11, Margin = new Thickness(4, 1, 0, 2) };
            var chkHibe = new CheckBox { Content = "Hibernation", FontSize = 11, Margin = new Thickness(0, 1, 4, 2) };
            var chkSlee = new CheckBox { Content = "Suspend", FontSize = 11, Margin = new Thickness(4, 1, 0, 2) };
            var chkLogoff = new CheckBox { Content = "Log Off", FontSize = 11, Margin = new Thickness(0, 1, 4, 2) };
            var chkLock = new CheckBox { Content = "Lock On", FontSize = 11, Margin = new Thickness(4, 1, 0, 2) };
            var allChks = new[] { chkShut, chkRest, chkHibe, chkSlee, chkLogoff, chkLock };
            foreach (var c in allChks) actGrid.Children.Add(c);
            main.Children.Add(actGrid);

            string curAct = scheduledUtc.HasValue ? scheduledAction : "none";
            chkShut.IsChecked = curAct == "shutdown";
            chkRest.IsChecked = curAct == "restart";
            chkHibe.IsChecked = curAct == "hibernation";
            chkSlee.IsChecked = curAct == "suspend";
            chkLogoff.IsChecked = curAct == "logoff";
            chkLock.IsChecked = curAct == "lockon";

            // ── 2. Timer Section (Set Timer / Set Time / Repeat) ──
            main.Children.Add(makeHr());
            main.Children.Add(makeBlueHeader("Set Timer:"));

            var cbH1 = new ComboBox { Width = 46, FontSize = 11, Padding = new Thickness(4, 1, 2, 1) };
            var cbM1 = new ComboBox { Width = 46, FontSize = 11, Padding = new Thickness(4, 1, 2, 1) };
            var cbH = new ComboBox { Width = 46, FontSize = 11, Padding = new Thickness(4, 1, 2, 1) };
            var cbM = new ComboBox { Width = 46, FontSize = 11, Padding = new Thickness(4, 1, 2, 1) };
            for (int i = 0; i < 24; i++) { string s = i.ToString("00", CultureInfo.InvariantCulture); cbH1.Items.Add(s); cbH.Items.Add(s); }
            for (int i = 0; i < 60; i++) { string s = i.ToString("00", CultureInfo.InvariantCulture); cbM1.Items.Add(s); cbM.Items.Add(s); }
            cbH1.SelectedIndex = 0; cbM1.SelectedIndex = 0;
            cbH.SelectedIndex = GadgetAssets.OptInt(Opts, "Hours", 0, 0, 23);
            cbM.SelectedIndex = GadgetAssets.OptInt(Opts, "Minutes", 0, 0, 59);

            bool updatingCombos = false;
            SelectionChangedEventHandler onTimerDelta = delegate
            {
                if (updatingCombos) return;
                updatingCombos = true;
                try
                {
                    int addH = Math.Max(0, cbH1.SelectedIndex);
                    int addM = Math.Max(0, cbM1.SelectedIndex);
                    DateTime target = DateTime.Now.AddHours(addH).AddMinutes(addM);
                    cbH.SelectedIndex = target.Hour;
                    cbM.SelectedIndex = target.Minute;
                }
                finally { updatingCombos = false; }
            };
            SelectionChangedEventHandler onExactTime = delegate
            {
                if (updatingCombos) return;
                updatingCombos = true;
                try { cbH1.SelectedIndex = 0; cbM1.SelectedIndex = 0; }
                finally { updatingCombos = false; }
            };
            cbH1.SelectionChanged += onTimerDelta;
            cbM1.SelectionChanged += onTimerDelta;
            cbH.SelectionChanged += onExactTime;
            cbM.SelectionChanged += onExactTime;

            var rowTimer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };
            rowTimer.Children.Add(cbH1);
            rowTimer.Children.Add(new TextBlock { Text = " hours ", FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
            rowTimer.Children.Add(cbM1);
            rowTimer.Children.Add(new TextBlock { Text = " min", FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
            main.Children.Add(rowTimer);

            main.Children.Add(makeBlueHeader("Set Time:"));
            var rowTime = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };
            rowTime.Children.Add(cbH);
            rowTime.Children.Add(new TextBlock { Text = " hours ", FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
            rowTime.Children.Add(cbM);
            rowTime.Children.Add(new TextBlock { Text = " min", FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
            main.Children.Add(rowTime);

            var chkRepeat = new CheckBox
            {
                Content = "Repeat", FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                IsChecked = RepeatOn,
                Margin = new Thickness(0, 1, 0, 1)
            };
            main.Children.Add(chkRepeat);

            Action syncTimerEnable = delegate
            {
                bool any = chkShut.IsChecked == true || chkRest.IsChecked == true || chkHibe.IsChecked == true
                    || chkSlee.IsChecked == true || chkLogoff.IsChecked == true || chkLock.IsChecked == true;
                cbH1.IsEnabled = any; cbM1.IsEnabled = any;
                cbH.IsEnabled = any; cbM.IsEnabled = any;
                chkRepeat.IsEnabled = any;
            };
            foreach (var c in allChks)
            {
                CheckBox self = c;
                self.Click += delegate
                {
                    if (self.IsChecked == true)
                    {
                        foreach (var other in allChks)
                            if (other != self) other.IsChecked = false;
                    }
                    syncTimerEnable();
                };
            }
            syncTimerEnable();

            // ── 3. Lower switchable area: Standard (Adv button + Quick Launch + Skins/Buttons) vs Advanced Options ──
            main.Children.Add(makeHr());

            var normalLower = new StackPanel();
            var advLower = new StackPanel { Visibility = Visibility.Collapsed };

            // Advanced Options toggle button (red bold, exact settings.html:204)
            var btnAdvOn = new Button
            {
                Content = "Advanced Options",
                FontSize = 10.5, FontWeight = FontWeights.Bold,
                Foreground = redTxt,
                Background = GadgetAssets.HexBrush("#F8F8FA"),
                BorderBrush = GadgetAssets.HexBrush("#BDBDC6"),
                Height = 23, Margin = new Thickness(4, 1, 4, 2),
                Cursor = Cursors.Hand
            };
            normalLower.Children.Add(btnAdvOn);

            // ── 4. Vista Quick Launch bar (6 real PNG icons!) ──
            normalLower.Children.Add(makeHr());
            normalLower.Children.Add(makeBlueHeader("Vista Quick Launch bar"));
            normalLower.Children.Add(new TextBlock
            {
                Text = "Add Shortcut:", FontSize = 11, Foreground = greenLbl,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -2, 0, 5)
            });

            var qlRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 2) };
            string[][] qlSpecs = {
                new[] { "Icoshutdown.png", "Shutdown.lnk", "shutdown.ico", "Shutdown" },
                new[] { "Icohibernation.png", "Hibernation.lnk", "hibernation.ico", "Hibernation" },
                new[] { "Icosuspend.png", "Suspend.lnk", "suspend.ico", "Suspend" },
                new[] { "Icorestart.png", "Restart.lnk", "restart.ico", "Restart" },
                new[] { "Icologoff.png", "LogOff.lnk", "logoff.ico", "Log Off" },
                new[] { "Icolockon.png", "LockOn.lnk", "lockon.ico", "Lock On" }
            };
            foreach (var sp in qlSpecs)
            {
                string icoPng = sp[0], lnk = sp[1], ico = sp[2], lbl = sp[3];
                var qImg = new Image
                {
                    Source = GadgetAssets.Load(Folder, "images/" + icoPng),
                    Width = 20, Height = 20, Stretch = Stretch.Uniform,
                    Margin = new Thickness(3, 0, 3, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = "Add " + lbl + " Shortcut"
                };
                RenderOptions.SetBitmapScalingMode(qImg, BitmapScalingMode.HighQuality);
                qImg.MouseLeftButtonUp += delegate { CreateQuickLaunchShortcut(lnk, ico, lbl); };
                qlRow.Children.Add(qImg);
            }
            normalLower.Children.Add(qlRow);

            // ── 5. Skins / Buttons Configuration toggleable bottom panel ──
            normalLower.Children.Add(makeHr());
            var visualPanel = new StackPanel();
            var butCfgPanel = new StackPanel { Visibility = Visibility.Collapsed };

            visualPanel.Children.Add(makeBlueHeader("Skins"));
            var skinRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 6) };
            var skinPrevImg = new Image
            {
                Source = LoadCleanSkinInterior(draftSkin),
                Width = 130, Height = 67, Stretch = Stretch.Fill
            };
            RenderOptions.SetBitmapScalingMode(skinPrevImg, BitmapScalingMode.Fant);
            var skinPrevBox = new Border
            {
                Width = 130, Height = 67,
                CornerRadius = new CornerRadius(8),
                BorderBrush = GadgetAssets.HexBrush("#94A3B8"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(6, 0, 6, 0),
                Child = skinPrevImg
            };
            GadgetAssets.SetRoundClip(skinPrevBox, 8);

            var leftArrow = new Image
            {
                Source = GadgetAssets.Load(Folder, "images/left.png"),
                Width = 16, Height = 16, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Previous Skin"
            };
            var rightArrow = new Image
            {
                Source = GadgetAssets.Load(Folder, "images/right.png"),
                Width = 16, Height = 16, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Next Skin"
            };
            leftArrow.MouseLeftButtonUp += delegate
            {
                draftSkin = draftSkin <= 0 ? MaxSkin : draftSkin - 1;
                skinPrevImg.Source = LoadCleanSkinInterior(draftSkin);
                ApplySkinPreview(draftSkin);
            };
            rightArrow.MouseLeftButtonUp += delegate
            {
                draftSkin = draftSkin >= MaxSkin ? 0 : draftSkin + 1;
                skinPrevImg.Source = LoadCleanSkinInterior(draftSkin);
                ApplySkinPreview(draftSkin);
            };
            skinRow.Children.Add(leftArrow);
            skinRow.Children.Add(skinPrevBox);
            skinRow.Children.Add(rightArrow);
            visualPanel.Children.Add(skinRow);

            var btnCfgOn = new Button
            {
                Content = "Buttons Configuration",
                FontSize = 10.5, FontWeight = FontWeights.Bold,
                Background = GadgetAssets.HexBrush("#F8F8FA"),
                BorderBrush = GadgetAssets.HexBrush("#BDBDC6"),
                Height = 23, Margin = new Thickness(4, 0, 4, 2),
                Cursor = Cursors.Hand
            };
            visualPanel.Children.Add(btnCfgOn);

            // Buttons Configuration subview
            butCfgPanel.Children.Add(makeBlueHeader("Buttons configuration"));
            var rb6 = new RadioButton { GroupName = "AsrButtons", Content = "Show All Buttons", FontSize = 10.5, IsChecked = draftBtnSet == "Six", Margin = new Thickness(4, 3, 0, 3) };
            var rb5H = new RadioButton { GroupName = "AsrButtons", Content = "Don't show Suspend button", FontSize = 10.5, IsChecked = draftBtnSet == "Five_H", Margin = new Thickness(4, 3, 0, 3) };
            var rb5S = new RadioButton { GroupName = "AsrButtons", Content = "Don't show Hibernation button", FontSize = 10.5, IsChecked = draftBtnSet == "Five_S", Margin = new Thickness(4, 3, 0, 9) };
            rb6.Checked += delegate { draftBtnSet = "Six"; };
            rb5H.Checked += delegate { draftBtnSet = "Five_H"; };
            rb5S.Checked += delegate { draftBtnSet = "Five_S"; };
            butCfgPanel.Children.Add(rb6);
            butCfgPanel.Children.Add(rb5H);
            butCfgPanel.Children.Add(rb5S);

            var btnSkinSel = new Button
            {
                Content = "Skin selection",
                FontSize = 10.5, FontWeight = FontWeights.Bold,
                Background = GadgetAssets.HexBrush("#F8F8FA"),
                BorderBrush = GadgetAssets.HexBrush("#BDBDC6"),
                Height = 23, Margin = new Thickness(4, 4, 4, 2),
                Cursor = Cursors.Hand
            };
            butCfgPanel.Children.Add(btnSkinSel);

            btnCfgOn.Click += delegate { visualPanel.Visibility = Visibility.Collapsed; butCfgPanel.Visibility = Visibility.Visible; };
            btnSkinSel.Click += delegate { butCfgPanel.Visibility = Visibility.Collapsed; visualPanel.Visibility = Visibility.Visible; };

            normalLower.Children.Add(visualPanel);
            normalLower.Children.Add(butCfgPanel);

            // ── Advanced Options Panel (exact settings.html FSOLayer) ──
            var btnAdvOff = new Button
            {
                Content = "Hide Advanced Options",
                FontSize = 10.5, FontWeight = FontWeights.Bold,
                Foreground = Brushes.Black,
                Background = GadgetAssets.HexBrush("#F8F8FA"),
                BorderBrush = GadgetAssets.HexBrush("#BDBDC6"),
                Height = 23, Margin = new Thickness(4, 1, 4, 5),
                Cursor = Cursors.Hand
            };
            advLower.Children.Add(btnAdvOff);
            advLower.Children.Add(makeBlueHeader("Advanced Options"));
            var btnDelQl = new Button
            {
                Content = "Delete added Quick Launch icons",
                FontSize = 9.5, Height = 22, Margin = new Thickness(2, 2, 2, 4), Cursor = Cursors.Hand
            };
            btnDelQl.Click += delegate { ClearQuickLaunchShortcuts(); };
            advLower.Children.Add(btnDelQl);
            advLower.Children.Add(makeHr());
            advLower.Children.Add(new TextBlock
            {
                Text = "Using these options you must understand what you do!",
                FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = redTxt,
                TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 4)
            });
            advLower.Children.Add(makeHr());
            var chkFs = new CheckBox
            {
                Content = "Force Sleep for Suspend Mode",
                FontSize = 10.5, Foreground = GadgetAssets.HexBrush("#550000"),
                IsChecked = draftForceSleep,
                Margin = new Thickness(2, 3, 2, 6),
                ToolTip = "Forces S3 suspend even when wake timers or drivers object."
            };
            chkFs.Click += delegate { draftForceSleep = chkFs.IsChecked == true; };
            advLower.Children.Add(chkFs);

            var fsRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 2, 2, 8) };
            var fsIconBtn = new Image
            {
                Source = GadgetAssets.Load(Folder, "images/Icoforcesleep.png"),
                Width = 20, Height = 20, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 6, 0)
            };
            fsIconBtn.MouseLeftButtonUp += delegate { CreateQuickLaunchShortcut("ForceSleep.lnk", "forcesleep.ico", "ForceSleep"); };
            fsRow.Children.Add(fsIconBtn);
            fsRow.Children.Add(new TextBlock { Text = "Add Force Sleep Shortcut", FontSize = 10, Foreground = greenLbl, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
            advLower.Children.Add(fsRow);

            var btnEnHib = new Button { Content = "Enable Hibernation", FontSize = 10, Height = 22, Width = 136, Margin = new Thickness(0, 1, 0, 3), Cursor = Cursors.Hand };
            var btnDisHib = new Button { Content = "Disable Hibernation", FontSize = 10, Height = 22, Width = 136, Margin = new Thickness(0, 0, 0, 2), Cursor = Cursors.Hand };
            btnEnHib.Click += delegate { try { Process.Start(new ProcessStartInfo("powercfg.exe", "/h on") { UseShellExecute = true, Verb = "runas" }); } catch { } };
            btnDisHib.Click += delegate { try { Process.Start(new ProcessStartInfo("powercfg.exe", "/h off") { UseShellExecute = true, Verb = "runas" }); } catch { } };
            advLower.Children.Add(btnEnHib);
            advLower.Children.Add(btnDisHib);

            btnAdvOn.Click += delegate { normalLower.Visibility = Visibility.Collapsed; advLower.Visibility = Visibility.Visible; };
            btnAdvOff.Click += delegate { advLower.Visibility = Visibility.Collapsed; normalLower.Visibility = Visibility.Visible; };

            main.Children.Add(normalLower);
            main.Children.Add(advLower);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = main
            };
            outerDock.Children.Add(scroll);
            win.Content = outerDock;

            // ── Commit / Cancel Actions ──
            btnCancel.Click += delegate
            {
                ApplySkinPreview(origSkin);
                SetScalePercent(origScalePct);
                win.Close();
            };
            win.Closed += delegate
            {
                if (!committed)
                {
                    ApplySkinPreview(origSkin);
                    SetScalePercent(origScalePct);
                }
            };
            btnOk.Click += delegate
            {
                committed = true;
                Opts["CurrSkin"] = draftSkin.ToString(CultureInfo.InvariantCulture);
                Opts["chkButton"] = "ButtonSet=" + draftBtnSet;
                Opts["ForceSleep"] = draftForceSleep ? "ForceSleep=ON" : "ForceSleep=OFF";

                string chosenAct = "none";
                if (chkShut.IsChecked == true) chosenAct = "shutdown";
                else if (chkRest.IsChecked == true) chosenAct = "restart";
                else if (chkHibe.IsChecked == true) chosenAct = "hibernation";
                else if (chkSlee.IsChecked == true) chosenAct = "suspend";
                else if (chkLogoff.IsChecked == true) chosenAct = "logoff";
                else if (chkLock.IsChecked == true) chosenAct = "lockon";

                ApplySkin();
                BuildButtons();
                if (chosenAct != "none")
                {
                    ScheduleAtTime(Math.Max(0, cbH.SelectedIndex), Math.Max(0, cbM.SelectedIndex), chosenAct, chkRepeat.IsChecked == true);
                }
                else
                {
                    CancelSchedule();
                }
                ScheduleSave();
                win.Close();
            };

            return win;
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate { return BuildSettingsWindow(); });
        }
    }
}
