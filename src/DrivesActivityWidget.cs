using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NiHubNative
{
    /// <summary>
    /// "فعالیت درایوها" — per-drive busy meter in the same card language as the system monitor:
    /// one rounded sub-card per ready drive with a bold busy % and a coloured load bar
    /// (blue &lt; 60%, amber &lt; 85%, red &gt;= 85%) plus the current read/write throughput.
    /// Busy time comes from PDH LogicalDisk "%% Idle Time" (busy = 100 - idle) per drive
    /// instance ("C:", "D:", ...); read/write from LogicalDisk Disk Read/Write Bytes/sec.
    /// </summary>
    public sealed class DrivesActivityWidget : UtilityWidget
    {
        static readonly string[] ThKeys = { "light", "dark" };
        static readonly string[] ThNames = { "روشن", "تیره" };

        const double BaseW = 275.0;

        public override string Id { get { return "driveactivity"; } }
        public override string Title { get { return "فعالیت درایوها"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(dynamicWidth, dynamicHeight); } }
        protected override int DefaultRow { get { return 24; } }

        static readonly Brush B_Sky = GadgetAssets.HexBrush("#0ea5e9");
        static readonly Brush B_Amber = GadgetAssets.HexBrush("#f59e0b");
        static readonly Brush B_Red = GadgetAssets.HexBrush("#ef4444");
        static readonly Brush B_Emerald = GadgetAssets.HexBrush("#10b981");

        double dynamicWidth = BaseW;
        double dynamicHeight = 220;
        Border card;
        StackPanel rowsPanel;
        TextBlock hdrTitle, emptyTxt, hostTxt;
        Ellipse hdrDot;
        Window settingsWin;
        DispatcherTimer sampleTimer;
        readonly int[] sampleGate = new int[1];
        string rowsSig = "";
        List<DriveSnap> lastSnap;

        sealed class DriveSnap
        {
            public string Key, Name;
            public double Busy, RBps, WBps;
        }

        sealed class RowUi
        {
            public Border Box, Fill, Chip;
            public StackPanel RatePanel;
            public TextBlock Letter, Name, Val, RdTxt, WrTxt;
            public ScaleTransform FillScale;
            public Polyline SparkLine;
            public Polygon SparkArea;
            public readonly double[] Hist = new double[24];
            public int HistIdx;
            public bool HasHist;
        }

        readonly Dictionary<string, RowUi> rows = new Dictionary<string, RowUi>(StringComparer.OrdinalIgnoreCase);

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "light"); } }
        bool ShowRemovable { get { return GadgetAssets.Opt(Opts, "removable", "1") != "0"; } }
        bool ShowRw { get { return GadgetAssets.Opt(Opts, "rw", "1") != "0"; } }
        int IntervalSec { get { return GadgetAssets.OptInt(Opts, "interval", 1, 1, 5); } }
        int CardRad { get { return GadgetAssets.OptInt(Opts, "rad", 14, 0, 22); } }

        public DrivesActivityWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = BaseW,
                CornerRadius = new CornerRadius(CardRad),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 10),
                FlowDirection = FlowDirection.RightToLeft,
                ClipToBounds = true,
                UseLayoutRounding = true
            };
            var stack = new StackPanel();

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            hostTxt = new TextBlock
            {
                Text = "IO",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
                FlowDirection = FlowDirection.LeftToRight
            };
            DockPanel.SetDock(hostTxt, Dock.Right);
            head.Children.Add(hostTxt);
            var titleWrap = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            hdrDot = new Ellipse { Width = 7, Height = 7, Fill = B_Emerald, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            titleWrap.Children.Add(hdrDot);
            hdrTitle = new TextBlock { Text = "فعالیت درایوها", FontFamily = Theme.Font, FontSize = 12, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
            titleWrap.Children.Add(hdrTitle);
            head.Children.Add(titleWrap);
            stack.Children.Add(head);

            rowsPanel = new StackPanel();
            stack.Children.Add(rowsPanel);

            emptyTxt = new TextBlock
            {
                Text = "درایوی یافت نشد",
                FontFamily = Theme.Font,
                FontSize = 11,
                Margin = new Thickness(0, 8, 0, 8),
                Visibility = Visibility.Collapsed
            };
            stack.Children.Add(emptyTxt);

            card.Child = stack;
            card.Loaded += delegate { RecomputeHeight(); };
            ApplySkin();

            sampleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(IntervalSec) };
            sampleTimer.Tick += delegate { if (IsVisible) SampleAsync(); };
            IsVisibleChanged += delegate
            {
                if (IsVisible) { sampleTimer.Interval = TimeSpan.FromSeconds(IntervalSec); sampleTimer.Start(); SampleAsync(); }
                else sampleTimer.Stop();
            };
            Closed += delegate { sampleTimer.Stop(); CloseDiskQuery(); };
            if (IsVisible) sampleTimer.Start();
            SampleAsync();
            return card;
        }

        // ------------------------------------------------------------------ sampling

        sealed class Snapshot { public List<DriveSnap> Drives; }

        void SampleAsync()
        {
            bool incRem = ShowRemovable;
            GadgetAssets.RunBgGate(sampleGate, delegate
            {
                return new Snapshot { Drives = Collect(incRem) };
            }, delegate(Snapshot s) { if (s != null) ApplySnap(s.Drives); }, Dispatcher);
        }

        List<DriveSnap> Collect(bool incRem)
        {
            var list = new List<DriveSnap>();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (!d.IsReady) continue;
                        if (d.DriveType != DriveType.Fixed && !(incRem && d.DriveType == DriveType.Removable)) continue;
                        string letter = d.Name.TrimEnd('\\');
                        if (String.IsNullOrEmpty(letter)) continue;
                        string name = "";
                        try { name = (d.VolumeLabel ?? "").Trim(); } catch { }
                        list.Add(new DriveSnap { Key = letter, Name = name, Busy = -1 });
                    }
                    catch { }
                }
            }
            catch { }
            list.Sort(delegate(DriveSnap a, DriveSnap b) { return StringComparer.OrdinalIgnoreCase.Compare(a.Key, b.Key); });

            try
            {
                EnsureDiskQuery();
                if (diskQuery != IntPtr.Zero)
                {
                    PdhCollectQueryData(diskQuery);
                    Dictionary<string, double> idle = ReadArray(diskIdleCounter);
                    Dictionary<string, double> rd = ReadArray(diskReadCounter);
                    Dictionary<string, double> wr = ReadArray(diskWriteCounter);
                    foreach (DriveSnap s in list)
                    {
                        double v;
                        if (idle.TryGetValue(s.Key, out v)) s.Busy = Math.Max(0, Math.Min(100, 100.0 - v));
                        if (rd.TryGetValue(s.Key, out v)) s.RBps = Math.Max(0, v);
                        if (wr.TryGetValue(s.Key, out v)) s.WBps = Math.Max(0, v);
                    }
                }
            }
            catch { }
            return list;
        }

        internal int SampleSyncForTest()
        {
            List<DriveSnap> list = Collect(ShowRemovable);
            ApplySnap(list);
            return list.Count;
        }

        // ------------------------------------------------------------------ applying

        void ApplySnap(List<DriveSnap> list)
        {
            if (list == null || rowsPanel == null) return;
            lastSnap = list;

            var sb = new System.Text.StringBuilder();
            foreach (DriveSnap d in list) sb.Append(d.Key).Append('|').Append(d.Name).Append(';');
            string sig = sb.ToString();
            if (sig != rowsSig) RebuildRows(list, sig);

            double barW = Math.Max(120.0, dynamicWidth - 42.0);
            double peakBusy = 0;
            bool firstFill = rows.Count > 0 && rows.Values.All(r => !r.HasHist);
            foreach (DriveSnap d in list)
            {
                RowUi r;
                if (!rows.TryGetValue(d.Key, out r)) continue;
                bool known = d.Busy >= 0;
                int busy = known ? (int)Math.Round(d.Busy) : 0;
                if (known && busy > peakBusy) peakBusy = busy;

                r.Val.Text = known ? Persian.Digits(busy) + "٪" : "—";
                r.Val.Foreground = !known ? MutedBrush() : busy >= 85 ? B_Red : busy >= 60 ? B_Amber : InkBrush();

                // animated fill: the bar is full-width and scaled on X (transform-only, no layout work);
                // 220 ms strong ease-out keeps every 1 s refresh feeling alive without ever stuttering
                r.Fill.Width = barW;
                r.Fill.Background = busy >= 85 ? B_Red : busy >= 60 ? B_Amber : B_Sky;
                double target = Math.Max(0.012, busy / 100.0);
                if (firstFill || !known)
                {
                    r.FillScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                    r.FillScale.ScaleX = target;
                }
                else
                {
                    var anim = new DoubleAnimation(target, TimeSpan.FromMilliseconds(220))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    };
                    r.FillScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                }

                // sparkline history + drawing
                r.Hist[r.HistIdx] = known ? busy : 0;
                r.HistIdx = (r.HistIdx + 1) % r.Hist.Length;
                r.HasHist = true;
                DrawSpark(r);

                // read / write throughput (colored arrows, same language as the network card)
                r.RatePanel.Visibility = ShowRw ? Visibility.Visible : Visibility.Collapsed;
                if (ShowRw)
                {
                    r.RdTxt.Text = "↓ " + FormatRate(d.RBps);
                    r.WrTxt.Text = "↑ " + FormatRate(d.WBps);
                }
            }
            hdrDot.Fill = peakBusy >= 85 ? B_Red : peakBusy >= 60 ? B_Amber : B_Emerald;
            emptyTxt.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            RecomputeHeight();
        }

        void RebuildRows(List<DriveSnap> list, string sig)
        {
            rowsSig = sig;
            rowsPanel.Children.Clear();
            rows.Clear();
            double barW = Math.Max(120.0, dynamicWidth - 42.0);
            foreach (DriveSnap d in list)
            {
                var box = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 7, 10, 7),
                    Margin = new Thickness(0, 0, 0, 6),
                    Tag = d.Key
                };
                var sp = new StackPanel();

                // LTR grid inside the RTL card: col 0 = value pinned to the visual left edge, col 1 = the
                // drive label stack hugging the visual right edge. (A DockPanel inside an RTL parent mirrors
                // its fill child onto the docked one and overlapped the % with the drive letter.)
                var row = new Grid { FlowDirection = FlowDirection.LeftToRight };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var val = new TextBlock
                {
                    Text = "—",
                    FontFamily = Theme.Font,
                    FontSize = 17,
                    FontWeight = FontWeights.Bold,
                    FlowDirection = FlowDirection.LeftToRight,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(val, 0);
                row.Children.Add(val);

                var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, FlowDirection = FlowDirection.LeftToRight };
                Grid.SetColumn(left, 1);

                var letter = new TextBlock
                {
                    Text = d.Key,
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    FlowDirection = FlowDirection.LeftToRight
                };
                var chip = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1, 6, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = letter
                };
                left.Children.Add(chip);
                var name = new TextBlock
                {
                    Text = d.Name,
                    FontFamily = Theme.Font,
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(6, 1, 0, 0),
                    FlowDirection = FlowDirection.LeftToRight,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                left.Children.Add(name);
                row.Children.Add(left);
                sp.Children.Add(row);

                var track = new Border
                {
                    Height = 8,
                    CornerRadius = new CornerRadius(4),
                    Background = GadgetAssets.HexBrush("#64748b", 50),
                    Margin = new Thickness(0, 5, 0, 0),
                    FlowDirection = FlowDirection.LeftToRight,
                    ClipToBounds = true
                };
                var fillScale = new ScaleTransform(1, 1);
                var fill = new Border
                {
                    Height = 8,
                    Width = barW,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    CornerRadius = new CornerRadius(4),
                    Background = B_Sky,
                    RenderTransformOrigin = new Point(0, 0.5),
                    RenderTransform = fillScale
                };
                track.Child = fill;
                sp.Children.Add(track);

                // bottom row: read/write rates (left) + 24-sample busy sparkline (right)
                var bottom = new Grid { FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 4, 0, 0) };
                bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var rates = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
                var rd = new TextBlock
                {
                    Text = "↓ 0 B/s",
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = B_Emerald,
                    FlowDirection = FlowDirection.LeftToRight,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                var wr = new TextBlock
                {
                    Text = "↑ 0 B/s",
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = B_Sky,
                    FlowDirection = FlowDirection.LeftToRight
                };
                rates.Children.Add(rd);
                rates.Children.Add(wr);
                Grid.SetColumn(rates, 0);
                bottom.Children.Add(rates);

                var spark = new Canvas { Width = 66, Height = 16, ClipToBounds = true, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
                var sparkArea = new Polygon { Fill = GadgetAssets.HexBrush("#10b981", 42) };
                var sparkLine = new Polyline { Stroke = B_Emerald, StrokeThickness = 1.4, StrokeLineJoin = PenLineJoin.Round };
                spark.Children.Add(sparkArea);
                spark.Children.Add(sparkLine);
                Grid.SetColumn(spark, 1);
                bottom.Children.Add(spark);
                sp.Children.Add(bottom);

                box.Child = sp;
                rowsPanel.Children.Add(box);
                rows[d.Key] = new RowUi
                {
                    Box = box, Fill = fill, FillScale = fillScale, Chip = chip,
                    Letter = letter, Name = name, Val = val, RdTxt = rd, WrTxt = wr,
                    RatePanel = rates, SparkLine = sparkLine, SparkArea = sparkArea
                };
            }
            ApplyRowColors();
        }

        /// <summary>Draws the rolling 24-sample busy history as a tiny area+line sparkline.</summary>
        static void DrawSpark(RowUi r)
        {
            const double w = 66, h = 16, pad = 1.5;
            double peak = 15;
            for (int i = 0; i < r.Hist.Length; i++) if (r.Hist[i] > peak) peak = r.Hist[i];
            var pts = new PointCollection(r.Hist.Length);
            var area = new PointCollection(r.Hist.Length + 2);
            area.Add(new Point(0, h));
            for (int i = 0; i < r.Hist.Length; i++)
            {
                double v = r.Hist[(r.HistIdx + i) % r.Hist.Length];
                double x = i * (w / (r.Hist.Length - 1));
                double y = h - pad - Math.Min(h - 2 * pad, v / peak * (h - 2 * pad));
                pts.Add(new Point(x, y));
                area.Add(new Point(x, y));
            }
            area.Add(new Point(w, h));
            r.SparkLine.Points = pts;
            r.SparkArea.Points = area;
        }

        static string FormatRate(double bps)
        {
            if (bps >= 1073741824) return (bps / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB/s";
            if (bps >= 1048576) return (bps / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB/s";
            if (bps >= 1024) return (bps / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB/s";
            return ((int)bps).ToString(CultureInfo.InvariantCulture) + " B/s";
        }

        // ------------------------------------------------------------------ skin

        bool IsLight { get { return ThemeKey != "dark"; } }
        Brush InkBrush() { return GadgetAssets.HexBrush(IsLight ? "#111827" : "#f8fafc"); }
        Brush LabelBrush() { return GadgetAssets.HexBrush(IsLight ? "#64748b" : "#94a3b8"); }
        Brush MutedBrush() { return GadgetAssets.HexBrush("#94a3b8"); }

        void ApplySkin()
        {
            bool light = IsLight;
            card.Background = new SolidColorBrush(GadgetAssets.Hex(light ? "#eef1f6" : "#141923", 245));
            card.BorderBrush = light ? GadgetAssets.HexBrush("#0f172a", 26) : GadgetAssets.HexBrush("#ffffff", 30);
            card.CornerRadius = new CornerRadius(CardRad);
            GadgetAssets.SetRoundClip(card, CardRad);
            hdrTitle.Foreground = InkBrush();
            hostTxt.Foreground = LabelBrush();
            emptyTxt.Foreground = LabelBrush();
            ApplyRowColors();
            RecomputeHeight();
        }

        void ApplyRowColors()
        {
            bool light = IsLight;
            Brush subBg = light ? GadgetAssets.HexBrush("#ffffff", 225) : GadgetAssets.HexBrush("#1e2534");
            Brush ink = InkBrush();
            Brush label = LabelBrush();
            Brush muted = MutedBrush();
            Brush chipBg = light ? GadgetAssets.HexBrush("#0f172a", 20) : GadgetAssets.HexBrush("#ffffff", 26);
            foreach (RowUi r in rows.Values)
            {
                r.Box.Background = subBg;
                r.Chip.Background = chipBg;
                r.Letter.Foreground = ink;
                r.Name.Foreground = label;
                if (r.Val.Text == "—") r.Val.Foreground = muted;
                else r.Val.Foreground = ink;
            }
            hdrTitle.Foreground = ink;
            emptyTxt.Foreground = label;
        }

        internal static string BusyColorHex(double busyPct)
        {
            Brush b = busyPct >= 85 ? B_Red : busyPct >= 60 ? B_Amber : B_Sky;
            SolidColorBrush s = b as SolidColorBrush;
            return s == null ? "" : s.Color.ToString();
        }

        internal int RowCount { get { return rows.Count; } }
        internal string BusyTextFor(string key)
        {
            RowUi r;
            return rows.TryGetValue(key, out r) ? r.Val.Text : null;
        }

        // ------------------------------------------------------------------ sizing (same discipline as MonitorWidget)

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
            dynamicWidth = Math.Round(BaseW * (1.0 + (f - 1.0) * 0.85));
            card.Width = dynamicWidth;
            // measure in natural units (drop the widget LayoutTransform while measuring; DesiredSize would
            // otherwise be reported in scaled coordinates and shrink the card when the widget is scaled)
            Transform saved = card.LayoutTransform;
            bool had = saved != null && !saved.Value.IsIdentity;
            if (had) card.LayoutTransform = Transform.Identity;
            double needed;
            try
            {
                card.Height = double.NaN;
                InvalidateMeasureTree(card);
                card.Measure(new Size(dynamicWidth, double.PositiveInfinity));
                needed = Math.Max(64, Math.Ceiling(card.DesiredSize.Height) + 4);
            }
            finally { if (had) card.LayoutTransform = saved; }
            dynamicHeight = needed;
            card.Height = dynamicHeight;
            ApplyScale();
            GadgetAssets.SetRoundClip(card, CardRad);
        }

        protected override void OnGlobalFontScaleChanged()
        {
            RecomputeHeight();
        }

        // ------------------------------------------------------------------ settings

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات فعالیت درایوها", 340, 430, delegate(StackPanel root, Action rebuild)
            {
                var sT = GadgetAssets.SettingsSection("پوسته");
                var wpT = new WrapPanel();
                for (int i = 0; i < ThKeys.Length; i++)
                {
                    string k = ThKeys[i];
                    wpT.Children.Add(GadgetAssets.SettingsPill(ThNames[i], ThemeKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); rebuild(); }));
                }
                sT.Children.Add(wpT);
                root.Children.Add(sT);

                var sM = GadgetAssets.SettingsSection("نمایش");
                sM.Children.Add(GadgetAssets.SettingsToggle("سرعت خواندن/نوشتن", ShowRw, delegate(bool v)
                {
                    Opts["rw"] = v ? "1" : "0"; ScheduleSave();
                    if (lastSnap != null) ApplySnap(lastSnap);
                }));
                sM.Children.Add(GadgetAssets.SettingsToggle("درایوهای قابل حمل (USB / حافظه)", ShowRemovable, delegate(bool v)
                {
                    Opts["removable"] = v ? "1" : "0"; ScheduleSave(); SampleAsync();
                }));
                root.Children.Add(sM);

                var sInt = GadgetAssets.SettingsSection("بازه تازه‌سازی");
                var wpI = new WrapPanel();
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
                root.Children.Add(sInt);

                var sVis = GadgetAssets.SettingsSection("ظاهر");
                sVis.Children.Add(GadgetAssets.SettingsSlider("گردی گوشه", 0, 22, CardRad, "px", delegate(int v) { Opts["rad"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sVis);
            });
        }

        // ------------------------------------------------------------------ PDH disk counters

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhOpenQuery(string dataSource, IntPtr userData, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhAddEnglishCounterW(IntPtr query, string fullCounterPath, IntPtr userData, out IntPtr counter);
        [DllImport("pdh.dll")]
        static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bufferSize, out uint itemCount, IntPtr itemBuffer);
        [DllImport("pdh.dll")]
        static extern uint PdhCloseQuery(IntPtr query);

        [StructLayout(LayoutKind.Sequential)]
        struct PdhFmtCounterValue
        {
            public uint CStatus;
            public double DoubleValue;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PdhFmtCounterValueItem
        {
            public IntPtr SzName;
            public PdhFmtCounterValue FmtValue;
        }

        const uint PDH_FMT_DOUBLE = 0x00000200;
        const uint PDH_MORE_DATA = 0x800007D2;

        static IntPtr diskQuery, diskIdleCounter, diskReadCounter, diskWriteCounter;
        static bool diskQueryTried;

        static void CloseDiskQuery()
        {
            try { if (diskQuery != IntPtr.Zero) PdhCloseQuery(diskQuery); } catch { }
            diskQuery = IntPtr.Zero;
            diskIdleCounter = diskReadCounter = diskWriteCounter = IntPtr.Zero;
            diskQueryTried = false;
        }

        static void EnsureDiskQuery()
        {
            if (diskQueryTried) return;
            diskQueryTried = true;
            IntPtr q;
            if (PdhOpenQuery(null, IntPtr.Zero, out q) != 0 || q == IntPtr.Zero) return;
            IntPtr idle = IntPtr.Zero, rd = IntPtr.Zero, wr = IntPtr.Zero;
            bool ok = PdhAddEnglishCounterW(q, @"\LogicalDisk(*)\% Idle Time", IntPtr.Zero, out idle) == 0
                && PdhAddEnglishCounterW(q, @"\LogicalDisk(*)\Disk Read Bytes/sec", IntPtr.Zero, out rd) == 0
                && PdhAddEnglishCounterW(q, @"\LogicalDisk(*)\Disk Write Bytes/sec", IntPtr.Zero, out wr) == 0;
            if (!ok)
            {
                try { PdhCloseQuery(q); } catch { }
                return;
            }
            diskQuery = q;
            diskIdleCounter = idle;
            diskReadCounter = rd;
            diskWriteCounter = wr;
            PdhCollectQueryData(diskQuery);   // prime: rate counters need two samples
        }

        static Dictionary<string, double> ReadArray(IntPtr counter)
        {
            var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (counter == IntPtr.Zero) return result;
            uint bufSize = 0, count = 0;
            uint rc = PdhGetFormattedCounterArrayW(counter, PDH_FMT_DOUBLE, ref bufSize, out count, IntPtr.Zero);
            if (rc != PDH_MORE_DATA || bufSize == 0 || count == 0) return result;
            IntPtr buf = Marshal.AllocHGlobal((int)bufSize);
            try
            {
                rc = PdhGetFormattedCounterArrayW(counter, PDH_FMT_DOUBLE, ref bufSize, out count, buf);
                if (rc != 0) return result;
                int stride = Marshal.SizeOf(typeof(PdhFmtCounterValueItem));
                for (int i = 0; i < (int)count; i++)
                {
                    var item = (PdhFmtCounterValueItem)Marshal.PtrToStructure(new IntPtr(buf.ToInt64() + (long)i * stride), typeof(PdhFmtCounterValueItem));
                    if (item.FmtValue.CStatus != 0 || item.SzName == IntPtr.Zero) continue;
                    double val = item.FmtValue.DoubleValue;
                    if (double.IsNaN(val) || double.IsInfinity(val)) continue;
                    string name = Marshal.PtrToStringUni(item.SzName);
                    if (String.IsNullOrEmpty(name) || name == "_Total") continue;
                    if (name.StartsWith("HarddiskVolume", StringComparison.OrdinalIgnoreCase)) continue;
                    result[name] = val;
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
            return result;
        }
    }
}
