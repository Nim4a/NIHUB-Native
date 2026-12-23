using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NiHubNative
{
    /// <summary>
    /// Exact native recreation of All_CPU_Meter.gadget (AddGadgets classic):
    /// Uses real bundled PNGs (`images/bg_black.png`, `images/intel.png`/`amd.png`, `images/barback.png`, `images/bartop.png`),
    /// exact classic CPU brand header, total % + bar, per-core bars, RAM Used/Free/Total + Pagefile!
    /// </summary>
    public sealed class AllCpuWidget : UtilityWidget
    {
        const string Folder = "All_CPU_Meter.gadget";

        public override string Id { get { return "All_CPU_Meter"; } }
        public override string Title { get { return "All CPU Meter"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(156, 250); } }
        protected override int DefaultRow { get { return 8; } }

        Grid rootGrid;
        readonly NativeSystem sys = new NativeSystem();
        TextBlock cpuNameTxt, totalValTxt, ramValTxt, ramDetailTxt;
        Border totalFill, ramFill;
        readonly List<Border> coreFills = new List<Border>();
        readonly List<TextBlock> coreTxts = new List<TextBlock>();
        Window settingsWin;
        DispatcherTimer sampleTimer;
        readonly int[] sampleGate = new int[1];

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        int IntervalSec { get { return GadgetAssets.OptInt(Opts, "interval", 2, 1, 10); } }
        string CpuColor { get { return GadgetAssets.Opt(Opts, "cpu_col", "#38bdf8"); } }
        string RamColor { get { return GadgetAssets.Opt(Opts, "ram_col", "#fbbf24"); } }

        public AllCpuWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            rootGrid = new Grid { Width = 156, Height = 250, FlowDirection = FlowDirection.LeftToRight };
            var vb = new Viewbox { Stretch = Stretch.Fill };
            var canvas = new Canvas { Width = 130, Height = 216, ClipToBounds = true };

            var bg = new Image
            {
                Source = GadgetAssets.Load(Folder, "bg_230.png") ?? GadgetAssets.Load(Folder, "bg_200.png"),
                Width = 130, Height = 216, Stretch = Stretch.Fill, IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(bg, BitmapScalingMode.HighQuality);
            canvas.Children.Add(bg);

            string cpuName = NativeSystem.CpuBrandName();
            bool isAmd = cpuName.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0;
            var brandLogo = new Image
            {
                Source = GadgetAssets.Load(Folder, isAmd ? "amd.png" : "intel.png"),
                Width = 22, Height = 16, Stretch = Stretch.Uniform, IsHitTestVisible = false
            };
            Canvas.SetLeft(brandLogo, 9); Canvas.SetTop(brandLogo, 9);
            canvas.Children.Add(brandLogo);

            cpuNameTxt = new TextBlock
            {
                Text = ShortCpu(cpuName),
                Width = 86,
                FontFamily = new FontFamily("Segoe UI, Arial"),
                FontSize = 7.2, FontWeight = FontWeights.Bold,
                Foreground = GadgetAssets.HexBrush("#e2e8f0"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Canvas.SetLeft(cpuNameTxt, 34); Canvas.SetTop(cpuNameTxt, 12);
            canvas.Children.Add(cpuNameTxt);

            // Total CPU row
            var totLbl = new TextBlock { Text = "CPU Usage", FontFamily = new FontFamily("Segoe UI"), FontSize = 7.2, Foreground = GadgetAssets.HexBrush("#cbd5e1") };
            Canvas.SetLeft(totLbl, 10); Canvas.SetTop(totLbl, 29);
            canvas.Children.Add(totLbl);

            totalValTxt = new TextBlock { Text = "0%", Width = 34, TextAlignment = TextAlignment.Right, FontFamily = new FontFamily("Segoe UI"), FontSize = 7.8, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush("#38bdf8") };
            Canvas.SetLeft(totalValTxt, 86); Canvas.SetTop(totalValTxt, 28.5);
            canvas.Children.Add(totalValTxt);

            totalFill = AddClassicBar(canvas, 10, 40, 110, 8, "#38bdf8");

            // Per-core bars (up to 6 clean non-overlapping rows inside 130x216 shell)
            coreFills.Clear(); coreTxts.Clear();
            int showCores = Math.Min(6, Math.Max(2, Environment.ProcessorCount));
            double y = 54;
            for (int i = 0; i < showCores; i++)
            {
                var cLbl = new TextBlock { Text = "Core " + (i + 1), FontFamily = new FontFamily("Segoe UI"), FontSize = 7, Foreground = GadgetAssets.HexBrush("#94a3b8") };
                Canvas.SetLeft(cLbl, 10); Canvas.SetTop(cLbl, y);
                canvas.Children.Add(cLbl);

                var cVal = new TextBlock { Text = "0%", Width = 28, TextAlignment = TextAlignment.Right, FontFamily = new FontFamily("Segoe UI"), FontSize = 7, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
                Canvas.SetLeft(cVal, 92); Canvas.SetTop(cVal, y);
                canvas.Children.Add(cVal);
                coreTxts.Add(cVal);

                var cFill = AddClassicBar(canvas, 10, y + 9.5, 110, 6, i % 2 == 0 ? "#22c55e" : "#38bdf8");
                coreFills.Add(cFill);
                y += 18.5;
            }

            // RAM section at bottom
            double ry = Math.Max(y + 4, 170);
            var ramLbl = new TextBlock { Text = "RAM", FontFamily = new FontFamily("Segoe UI"), FontSize = 7.5, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush("#fbbf24") };
            Canvas.SetLeft(ramLbl, 10); Canvas.SetTop(ramLbl, ry);
            canvas.Children.Add(ramLbl);

            ramValTxt = new TextBlock { Text = "0%", Width = 40, TextAlignment = TextAlignment.Right, FontFamily = new FontFamily("Segoe UI"), FontSize = 7.5, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush("#fbbf24") };
            Canvas.SetLeft(ramValTxt, 80); Canvas.SetTop(ramValTxt, ry);
            canvas.Children.Add(ramValTxt);

            ramFill = AddClassicBar(canvas, 10, ry + 10.5, 110, 7, "#fbbf24");

            ramDetailTxt = new TextBlock { Text = "0 / 0 GB", Width = 110, FontFamily = new FontFamily("Segoe UI"), FontSize = 6.8, Foreground = GadgetAssets.HexBrush("#cbd5e1"), TextAlignment = TextAlignment.Center };
            Canvas.SetLeft(ramDetailTxt, 10); Canvas.SetTop(ramDetailTxt, ry + 20);
            canvas.Children.Add(ramDetailTxt);

            canvas.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) { try { Process.Start("taskmgr.exe"); } catch { } }
            };

            vb.Child = canvas;
            rootGrid.Children.Add(vb);
            ApplySkin();

            sampleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(IntervalSec) };
            sampleTimer.Tick += delegate { if (IsVisible) SampleAsync(); };
            IsVisibleChanged += delegate
            {
                if (IsVisible) { sampleTimer.Interval = TimeSpan.FromSeconds(IntervalSec); sampleTimer.Start(); SampleAsync(); }
                else sampleTimer.Stop();
            };
            Closed += delegate { sampleTimer.Stop(); };
            if (IsVisible) sampleTimer.Start();
            SampleAsync();
            return rootGrid;
        }

        void ApplySkin()
        {
            if (rootGrid == null) return;
            rootGrid.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
            var cb = GadgetAssets.HexBrush(CpuColor);
            var rb = GadgetAssets.HexBrush(RamColor);
            if (totalFill != null) totalFill.Background = cb;
            if (totalValTxt != null) totalValTxt.Foreground = cb;
            if (ramFill != null) ramFill.Background = rb;
            if (ramValTxt != null) ramValTxt.Foreground = rb;
        }

        static Border AddClassicBar(Canvas canvas, double x, double y, double w, double h, string fillHex)
        {
            var back = new Image
            {
                Source = GadgetAssets.Load(Folder, "barback.png"),
                Width = w, Height = h, Stretch = Stretch.Fill, IsHitTestVisible = false
            };
            Canvas.SetLeft(back, x); Canvas.SetTop(back, y);
            canvas.Children.Add(back);

            var fill = new Border
            {
                Width = 0, Height = h - 1.5,
                Background = GadgetAssets.HexBrush(fillHex),
                CornerRadius = new CornerRadius(1),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(fill, x + 0.5); Canvas.SetTop(fill, y + 0.75);
            canvas.Children.Add(fill);

            var top = new Image
            {
                Source = GadgetAssets.Load(Folder, "bartop.png"),
                Width = w, Height = h, Stretch = Stretch.Fill, Opacity = 0.45, IsHitTestVisible = false
            };
            Canvas.SetLeft(top, x); Canvas.SetTop(top, y);
            canvas.Children.Add(top);

            return fill;
        }

        static string ShortCpu(string name)
        {
            if (String.IsNullOrEmpty(name)) return "Processor";
            return name.Replace("(R)", "").Replace("(TM)", "").Replace("CPU", "").Replace("  ", " ").Trim();
        }

        sealed class CpuSnap { public MachineSample S; public double[] Cores; }

        void SampleAsync()
        {
            GadgetAssets.RunBgGate(sampleGate, delegate
            {
                return new CpuSnap { S = sys.Sample(false), Cores = sys.SamplePerCore() };
            }, ApplySample, Dispatcher);
        }

        int lastTot = -1;
        int[] lastCorePct;

        void ApplySample(CpuSnap snap)
        {
            if (snap == null) return;
            MachineSample sample = snap.S;
            int tot = sample.CpuReady ? (int)Math.Round(sample.CpuPercent) : 0;
            if (tot != lastTot)
            {
                lastTot = tot;
                totalValTxt.Text = tot.ToString(CultureInfo.InvariantCulture) + "%";
                totalFill.Width = Math.Max(0, Math.Min(111, tot / 100.0 * 111.0));
            }

            double[] cores = snap.Cores;
            if (lastCorePct == null || lastCorePct.Length != coreFills.Count)
            {
                lastCorePct = new int[coreFills.Count];
                for (int i = 0; i < lastCorePct.Length; i++) lastCorePct[i] = -1;
            }
            for (int i = 0; i < coreFills.Count; i++)
            {
                int v = (cores != null && i < cores.Length) ? (int)Math.Round(cores[i]) : tot;
                if (v != lastCorePct[i])
                {
                    lastCorePct[i] = v;
                    coreTxts[i].Text = v.ToString(CultureInfo.InvariantCulture) + "%";
                    coreFills[i].Width = Math.Max(0, Math.Min(111, v / 100.0 * 111.0));
                }
            }

            int ramPct = sample.MemoryReady ? (int)Math.Round(sample.RamPercent) : 0;
            ramValTxt.Text = ramPct.ToString(CultureInfo.InvariantCulture) + "%";
            ramFill.Width = Math.Max(0, Math.Min(111, ramPct / 100.0 * 111.0));
            ramDetailTxt.Text = string.Format(CultureInfo.InvariantCulture, "Used {0:0.0} / {1:0.0} GB", sample.RamUsedGiB, sample.RamTotalGiB);
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات All CPU Meter", 325, 390, delegate(StackPanel root, Action rebuild)
            {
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
                sInt.Children.Add(wpI); root.Children.Add(sInt);

                var sCc = GadgetAssets.SettingsSection("رنگ نمودار CPU");
                var wpC = new WrapPanel();
                foreach (string hex in new[] { "#38bdf8", "#22c55e", "#f43f5e", "#a855f7", "#f59e0b", "#ffffff" })
                {
                    string hx = hex;
                    wpC.Children.Add(GadgetAssets.SettingsSwatch(hx, CpuColor == hx, delegate { Opts["cpu_col"] = hx; ScheduleSave(); ApplySkin(); rebuild(); }));
                }
                sCc.Children.Add(wpC); root.Children.Add(sCc);

                var sRc = GadgetAssets.SettingsSection("رنگ نمودار RAM");
                var wpR = new WrapPanel();
                foreach (string hex in new[] { "#fbbf24", "#38bdf8", "#10b981", "#f43f5e", "#a855f7", "#e2e8f0" })
                {
                    string hx = hex;
                    wpR.Children.Add(GadgetAssets.SettingsSwatch(hx, RamColor == hx, delegate { Opts["ram_col"] = hx; ScheduleSave(); ApplySkin(); rebuild(); }));
                }
                sRc.Children.Add(wpR); root.Children.Add(sRc);

                var sOp = GadgetAssets.SettingsSection("شفافیت");
                sOp.Children.Add(GadgetAssets.SettingsSlider("شفافیت ویجت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), "", delegate(int v)
                {
                    Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin();
                }));
                root.Children.Add(sOp);
            });
        }
    }

    /// <summary>
    /// Exact native recreation of Drives_Meter.gadget (AddGadgets classic):
    /// Real bundled `images/back_black.png`, `images/drive.png`, `images/barblack.png`, `images/bartop.png`!
    /// Click any drive to open in Windows Explorer!
    /// </summary>
    public sealed class DrivesWidget : UtilityWidget
    {
        const string Folder = "Drives_Meter.gadget";

        public override string Id { get { return "Drives_Meter"; } }
        public override string Title { get { return "Drives Meter"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(164, currentHeight); } }
        protected override int DefaultRow { get { return 9; } }

        double currentHeight = 192;
        Grid rootGrid;
        Image bgImg;
        StackPanel driveList;
        Window settingsWin;
        DispatcherTimer pollTimer;
        readonly int[] pollGate = new int[1];
        string lastDriveSig = "";
        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        bool ShowRemovable { get { return GadgetAssets.Opt(Opts, "removable", "1") != "0"; } }
        int PollSec { get { return GadgetAssets.OptInt(Opts, "interval", 15, 5, 60); } }

        public DrivesWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            rootGrid = new Grid { Width = 164, Height = 192, FlowDirection = FlowDirection.LeftToRight };

            bgImg = new Image
            {
                Source = GadgetAssets.Load(Folder, "images/back_4.png") ?? GadgetAssets.Load(Folder, "images/back_3.png"),
                Stretch = Stretch.Fill, IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(bgImg, BitmapScalingMode.HighQuality);
            rootGrid.Children.Add(bgImg);

            var dock = new DockPanel { Margin = new Thickness(11, 10, 11, 10), LastChildFill = true };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            head.Children.Add(new Image { Source = GadgetAssets.Load(Folder, "images/drive.png"), Width = 15, Height = 15, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 5, 0) });
            head.Children.Add(new TextBlock { Text = "Drives Meter", FontFamily = new FontFamily("Segoe UI"), FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            driveList = new StackPanel();
            var sv = new ScrollViewer { Content = driveList, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            dock.Children.Add(sv);
            rootGrid.Children.Add(dock);
            rootGrid.Opacity = GadgetAssets.OpacityFactor(Opts, 255);

            pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(PollSec) };
            pollTimer.Tick += delegate { if (IsVisible) RefreshAsync(); };
            IsVisibleChanged += delegate
            {
                if (IsVisible) { pollTimer.Interval = TimeSpan.FromSeconds(PollSec); pollTimer.Start(); RefreshAsync(); }
                else pollTimer.Stop();
            };
            Closed += delegate { pollTimer.Stop(); };
            if (IsVisible) pollTimer.Start();
            RefreshAsync();
            return rootGrid;
        }

        sealed class DriveSnap { public string Root, Label; public double TotalGb, FreeGb; public int Pct; }

        void RefreshAsync()
        {
            bool incRem = ShowRemovable;
            GadgetAssets.RunBgGate(pollGate, delegate
            {
                var list = new List<DriveSnap>();
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (!d.IsReady) continue;
                        if (d.DriveType != DriveType.Fixed && !(incRem && d.DriveType == DriveType.Removable)) continue;
                        double totalGb = d.TotalSize / 1073741824.0;
                        double freeGb = d.AvailableFreeSpace / 1073741824.0;
                        double usedGb = Math.Max(0, totalGb - freeGb);
                        int pct = totalGb > 0 ? (int)Math.Round(usedGb / totalGb * 100.0) : 0;
                        string rp = d.RootDirectory.FullName;
                        string lbl = String.IsNullOrWhiteSpace(d.VolumeLabel) ? rp.TrimEnd('\\') : (rp.TrimEnd('\\') + " " + d.VolumeLabel);
                        list.Add(new DriveSnap { Root = rp, Label = lbl, TotalGb = totalGb, FreeGb = freeGb, Pct = pct });
                    }
                    catch { }
                }
                return list;
            }, ApplyDrives, Dispatcher);
        }

        void ApplyDrives(List<DriveSnap> ready)
        {
            if (ready == null) return;
            var sigSb = new System.Text.StringBuilder();
            foreach (var d in ready) sigSb.Append(d.Root).Append(':').Append(d.Pct).Append(':').Append((int)(d.FreeGb * 10)).Append(';');
            string sig = sigSb.ToString();
            if (sig == lastDriveSig && driveList.Children.Count > 0) return;
            lastDriveSig = sig;

            driveList.Children.Clear();
            var driveIcon = GadgetAssets.Load(Folder, "images/drive.png");
            var barBlue = GadgetAssets.Load(Folder, "images/barblue.png");
            var barOrange = GadgetAssets.Load(Folder, "images/barorange.png");
            var barRed = GadgetAssets.Load(Folder, "images/barred.png");

            int bgIdx = Math.Max(1, Math.Min(8, ready.Count));
            bgImg.Source = GadgetAssets.Load(Folder, "images/back_" + bgIdx + ".png") ?? GadgetAssets.Load(Folder, "images/back_4.png");
            currentHeight = Math.Max(110, 44 + ready.Count * 38);
            rootGrid.Height = currentHeight;
            ApplyScale();

            foreach (DriveSnap d in ready)
            {
                string rootPath = d.Root;
                int pct = d.Pct;
                double freeGb = d.FreeGb, totalGb = d.TotalGb;

                var block = new StackPanel { Margin = new Thickness(0, 0, 0, 5), Cursor = Cursors.Hand, ToolTip = "کلیک برای باز کردن " + rootPath };
                block.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    try { Process.Start("explorer.exe", rootPath); } catch { }
                };

                var topRow = new DockPanel();
                var pctTxt = new TextBlock { Text = pct + "%", FontFamily = new FontFamily("Segoe UI"), FontSize = 9, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush(pct >= 90 ? "#f87171" : "#38bdf8") };
                DockPanel.SetDock(pctTxt, Dock.Right);
                topRow.Children.Add(pctTxt);

                var left = new StackPanel { Orientation = Orientation.Horizontal };
                if (driveIcon != null) left.Children.Add(new Image { Source = driveIcon, Width = 12, Height = 12, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center });
                left.Children.Add(new TextBlock { Text = d.Label, FontFamily = new FontFamily("Segoe UI"), FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis });
                topRow.Children.Add(left);
                block.Children.Add(topRow);

                // Classic AddGadgets drive usage bar
                var barGrid = new Grid { Height = 8, Margin = new Thickness(0, 2, 0, 1) };
                barGrid.Children.Add(new Border { Background = GadgetAssets.HexBrush("#111827"), BorderBrush = GadgetAssets.HexBrush("#334155"), BorderThickness = new Thickness(0.75), CornerRadius = new CornerRadius(2) });
                var fillImg = pct >= 90 ? barRed : pct >= 75 ? barOrange : barBlue;
                double fw = Math.Max(2, 138.0 * pct / 100.0);
                if (fillImg != null)
                {
                    barGrid.Children.Add(new Image { Source = fillImg, HorizontalAlignment = HorizontalAlignment.Left, Width = fw, Height = 6, Stretch = Stretch.Fill, Margin = new Thickness(1, 0, 0, 0) });
                }
                else
                {
                    barGrid.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Left, Width = fw, Height = 6, CornerRadius = new CornerRadius(1.5), Background = GadgetAssets.HexBrush(pct >= 90 ? "#ef4444" : pct >= 75 ? "#f59e0b" : "#38bdf8") });
                }
                block.Children.Add(barGrid);

                block.Children.Add(new TextBlock
                {
                    Text = string.Format(CultureInfo.InvariantCulture, "Free {0:0.0} GB / {1:0.0} GB", freeGb, totalGb),
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 8,
                    Foreground = GadgetAssets.HexBrush("#cbd5e1")
                });
                driveList.Children.Add(block);
            }
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات Drives Meter", 320, 310, delegate(StackPanel root, Action rebuild)
            {
                var sOpt = GadgetAssets.SettingsSection("نمایش درایوها");
                sOpt.Children.Add(GadgetAssets.SettingsToggle("نمایش درایوهای جداشدنی (فلش / USB)", ShowRemovable, delegate(bool v)
                {
                    Opts["removable"] = v ? "1" : "0"; ScheduleSave(); lastDriveSig = ""; RefreshAsync();
                }));
                root.Children.Add(sOpt);

                var sInt = GadgetAssets.SettingsSection("بازه بررسی خودکار");
                var wpI = new WrapPanel();
                foreach (int sec in new[] { 5, 15, 30, 60 })
                {
                    int sv = sec;
                    wpI.Children.Add(GadgetAssets.SettingsPill(Persian.Digits(sv) + " ثانیه", PollSec == sv, delegate
                    {
                        Opts["interval"] = sv.ToString(CultureInfo.InvariantCulture);
                        ScheduleSave();
                        if (pollTimer != null) pollTimer.Interval = TimeSpan.FromSeconds(sv);
                        rebuild();
                    }));
                }
                sInt.Children.Add(wpI); root.Children.Add(sInt);

                var sOp = GadgetAssets.SettingsSection("شفافیت");
                sOp.Children.Add(GadgetAssets.SettingsSlider("شفافیت ویجت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), "", delegate(int v)
                {
                    Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); rootGrid.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
                }));
                root.Children.Add(sOp);
            });
        }
    }

    /// <summary>
    /// Exact native recreation of ShamsiCalendar.gadget (170x170):
    /// 5 themes + 6 accents + radius + opacity.
    /// Today card with top Reminder Bell button (with count badge) + click toggles FULL Persian Month Grid (‹ › امروز)!
    /// </summary>
    public sealed class ShamsiCalendarWidget : UtilityWidget
    {
        static readonly string[] BgKeys = { "dark", "black", "slate", "navy", "light" };
        static readonly string[] BgNames = { "تیره", "مشکی", "سربی", "سرمه‌ای", "روشن" };
        static readonly string[] BgHex = { "#161922", "#090a0e", "#1e2533", "#101a2e", "#f6f5f2" };
        static readonly string[] AccKeys = { "teal", "amber", "rose", "blue", "violet", "emerald" };
        static readonly string[] AccHex = { "#14b8a6", "#f59e0b", "#f43f5e", "#3b82f6", "#8b5cf6", "#10b981" };
        static readonly string[] ShortDays = { "ش", "ی", "د", "س", "چ", "پ", "ج" };

        public override string Id { get { return "shamsi"; } }
        public override string Title { get { return "تقویم شمسی"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(176, 176); } }
        protected override int DefaultRow { get { return 2; } }

        Border card, accentBar, bellBtn;
        Grid todayView, monthView;
        TextBlock weekTxt, dayTxt, monthTxt, bellBadge, monthHdrTxt;
        System.Windows.Controls.Primitives.UniformGrid monthGrid;
        bool showingMonth;
        int viewYear, viewMonth;
        Window settingsWin, reminderWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string BgKey { get { return GadgetAssets.Opt(Opts, "bg", "dark"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "acc", "teal"); } }
        int RadVal { get { return GadgetAssets.OptInt(Opts, "rad", 14, 4, 24); } }

        Color CurAcc() { int i = Array.IndexOf(AccKeys, AccKey); return GadgetAssets.Hex(i >= 0 ? AccHex[i] : AccHex[0]); }

        public ShamsiCalendarWidget(NativeStore store) : base(store)
        {
            var pc = new PersianCalendar();
            viewYear = pc.GetYear(DateTime.Now);
            viewMonth = pc.GetMonth(DateTime.Now);
        }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = 176, Height = 176,
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1),
                FlowDirection = FlowDirection.RightToLeft
            };

            var layers = new Grid();

            // View 1: Today Card
            todayView = new Grid { Cursor = Cursors.Hand, ToolTip = "کلیک برای نمایش نمای ماهانه" };
            todayView.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                showingMonth = true;
                UpdateView();
            };

            // Bell button top-left
            bellBtn = new Border
            {
                Width = 24, Height = 24,
                CornerRadius = new CornerRadius(12),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(8),
                Cursor = Cursors.Hand,
                ToolTip = "یادآورها"
            };
            var bgGrid = new Grid();
            bgGrid.Children.Add(new TextBlock { Text = "🔔", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            bellBadge = new TextBlock { FontFamily = Theme.Font, FontSize = 8, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            bgGrid.Children.Add(bellBadge);
            bellBtn.Child = bgGrid;
            bellBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenReminders(); };

            var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            weekTxt = new TextBlock { FontFamily = Theme.Font, FontSize = 13, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            accentBar = new Border { Width = 34, Height = 3, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(0, 6, 0, 4) };
            dayTxt = new TextBlock { FontFamily = Theme.Font, FontSize = 54, FontWeight = FontWeights.Bold, LineHeight = 56, HorizontalAlignment = HorizontalAlignment.Center };
            monthTxt = new TextBlock { FontFamily = Theme.Font, FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            center.Children.Add(weekTxt);
            center.Children.Add(accentBar);
            center.Children.Add(dayTxt);
            center.Children.Add(monthTxt);
            todayView.Children.Add(center);
            todayView.Children.Add(bellBtn);

            // View 2: Full Persian Month Grid
            monthView = new Grid { Visibility = Visibility.Collapsed, Margin = new Thickness(8) };
            var mDock = new DockPanel { LastChildFill = true };

            var mHead = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            var prevBtn = SmallNav("‹", delegate { StepMonth(-1); });
            var nextBtn = SmallNav("›", delegate { StepMonth(1); });
            var todayBtn = SmallNav("امروز", delegate { var pc = new PersianCalendar(); viewYear = pc.GetYear(DateTime.Now); viewMonth = pc.GetMonth(DateTime.Now); showingMonth = false; UpdateView(); });
            DockPanel.SetDock(prevBtn, Dock.Left);
            DockPanel.SetDock(nextBtn, Dock.Right);
            DockPanel.SetDock(todayBtn, Dock.Right);
            mHead.Children.Add(prevBtn);
            mHead.Children.Add(nextBtn);
            mHead.Children.Add(todayBtn);
            monthHdrTxt = new TextBlock { FontFamily = Theme.Font, FontSize = 10.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            mHead.Children.Add(monthHdrTxt);
            DockPanel.SetDock(mHead, Dock.Top);
            mDock.Children.Add(mHead);

            monthGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 };
            mDock.Children.Add(monthGrid);
            monthView.Children.Add(mDock);

            layers.Children.Add(todayView);
            layers.Children.Add(monthView);
            card.Child = layers;

            ApplySkin();
            UpdateView();
            WhileVisible(TimeSpan.FromSeconds(30), UpdateView);
            return card;
        }

        static TextBlock SmallNav(string text, Action click)
        {
            var tb = new TextBlock { Text = text, FontFamily = Theme.Font, FontSize = 10, FontWeight = FontWeights.Bold, Padding = new Thickness(4, 1, 4, 1), Cursor = Cursors.Hand, Foreground = GadgetAssets.HexBrush("#94a3b8") };
            tb.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return tb;
        }

        void StepMonth(int delta)
        {
            viewMonth += delta;
            if (viewMonth > 12) { viewMonth = 1; viewYear++; }
            if (viewMonth < 1) { viewMonth = 12; viewYear--; }
            UpdateView();
        }

        void ApplySkin()
        {
            int bi = Math.Max(0, Array.IndexOf(BgKeys, BgKey));
            bool isLight = BgKey == "light";
            Color acc = CurAcc();
            byte op = (byte)GadgetAssets.OptInt(Opts, "opacity", 240, 50, 255);

            card.CornerRadius = new CornerRadius(RadVal);
            GadgetAssets.SetRoundClip(card, RadVal);
            card.Background = new SolidColorBrush(GadgetAssets.Hex(BgHex[bi], op));
            card.BorderBrush = isLight ? GadgetAssets.HexBrush("#0f172a", 28) : GadgetAssets.HexBrush("#ffffff", 30);

            accentBar.Background = new SolidColorBrush(acc);
            weekTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#475569" : "#94a3b8");
            dayTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#f8fafc");
            monthTxt.Foreground = new SolidColorBrush(acc);
            monthHdrTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#f8fafc");
            bellBtn.Background = isLight ? GadgetAssets.HexBrush("#0f172a", 16) : GadgetAssets.HexBrush("#ffffff", 20);
        }

        void UpdateView()
        {
            DateTime now = DateTime.Now;
            var pc = new PersianCalendar();
            int ty = pc.GetYear(now), tm = pc.GetMonth(now), td = pc.GetDayOfMonth(now);

            weekTxt.Text = Persian.WeekdayName(now.DayOfWeek);
            dayTxt.Text = Persian.Digits(td);
            monthTxt.Text = Persian.MonthName(tm) + " " + Persian.Digits(ty);

            string remRaw = GadgetAssets.Opt(Opts, "reminders", "");
            int remCount = String.IsNullOrWhiteSpace(remRaw) ? 0 : remRaw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
            bellBadge.Text = remCount > 0 ? Persian.Digits(remCount) : "";

            todayView.Visibility = showingMonth ? Visibility.Collapsed : Visibility.Visible;
            monthView.Visibility = showingMonth ? Visibility.Visible : Visibility.Collapsed;
            if (!showingMonth) return;

            bool isLight = BgKey == "light";
            Color acc = CurAcc();
            monthHdrTxt.Text = Persian.MonthName(viewMonth) + " " + Persian.Digits(viewYear);
            monthGrid.Children.Clear();

            foreach (string sd in ShortDays)
                monthGrid.Children.Add(new TextBlock { Text = sd, FontFamily = Theme.Font, FontSize = 9, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(acc), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });

            DateTime first = pc.ToDateTime(viewYear, viewMonth, 1, 0, 0, 0, 0);
            int pad = ((int)first.DayOfWeek + 1) % 7; // Saturday = 0
            for (int i = 0; i < pad; i++) monthGrid.Children.Add(new TextBlock());

            int daysInMonth = pc.GetDaysInMonth(viewYear, viewMonth);
            for (int d = 1; d <= daysInMonth; d++)
            {
                bool isToday = (viewYear == ty && viewMonth == tm && d == td);
                bool isFri = (pad + d - 1) % 7 == 6;
                var cell = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Background = isToday ? new SolidColorBrush(acc) : Brushes.Transparent,
                    Child = new TextBlock
                    {
                        Text = Persian.Digits(d),
                        FontFamily = Theme.Font, FontSize = 9.5,
                        FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                        Foreground = isToday ? Brushes.White : (isFri ? GadgetAssets.HexBrush("#f43f5e") : GadgetAssets.HexBrush(isLight ? "#1e293b" : "#e2e8f0")),
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    }
                };
                monthGrid.Children.Add(cell);
            }
        }

        void OpenReminders()
        {
            if (reminderWin != null && reminderWin.IsVisible) { reminderWin.Activate(); return; }
            var root = new StackPanel();
            var listPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var tbNew = new TextBox { Background = GadgetAssets.HexBrush("#1c2432"), Foreground = Brushes.White, BorderBrush = GadgetAssets.HexBrush("#ffffff", 40), Padding = new Thickness(8, 5, 8, 5), FontFamily = Theme.Font, Margin = new Thickness(0, 0, 0, 6) };

            Func<List<string>> loadRems = delegate
            {
                string raw = GadgetAssets.Opt(Opts, "reminders", "");
                var l = new List<string>();
                if (!String.IsNullOrWhiteSpace(raw))
                    foreach (string line in raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)) l.Add(line.Trim());
                return l;
            };
            Action<List<string>> saveRems = delegate(List<string> l)
            {
                Opts["reminders"] = String.Join("\n", l.ToArray());
                ScheduleSave();
                UpdateView();
            };

            Action rebuild = null;
            rebuild = delegate
            {
                listPanel.Children.Clear();
                var items = loadRems();
                if (items.Count == 0)
                    listPanel.Children.Add(new TextBlock { Text = "یادآوری ثبت نشده است", Foreground = GadgetAssets.HexBrush("#94a3b8"), Margin = new Thickness(0, 4, 0, 4) });
                for (int i = 0; i < items.Count; i++)
                {
                    int ci = i;
                    var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                    var del = GadgetAssets.SettingsPill("حذف", false, delegate { var l = loadRems(); if (ci < l.Count) { l.RemoveAt(ci); saveRems(l); rebuild(); } });
                    DockPanel.SetDock(del, Dock.Right);
                    row.Children.Add(del);
                    row.Children.Add(new TextBlock { Text = "• " + items[ci], Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
                    listPanel.Children.Add(row);
                }
            };
            rebuild();

            root.Children.Add(GadgetAssets.SettingsSection("یادآورهای ثبت‌شده"));
            root.Children.Add(listPanel);
            root.Children.Add(tbNew);
            root.Children.Add(GadgetAssets.SettingsPill("➕ افزودن یادآور", true, delegate
            {
                string t = (tbNew.Text ?? "").Trim();
                if (t.Length == 0) return;
                var l = loadRems(); l.Add(t); saveRems(l); tbNew.Text = ""; rebuild();
            }));

            reminderWin = GadgetAssets.CreateSettingsWindow("یادآورهای تقویم شمسی", 320, 340, root);
            reminderWin.Closed += delegate { reminderWin = null; };
            reminderWin.Show();
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات تقویم شمسی", 325, 390, delegate(StackPanel root, Action rebuild)
            {
                var sBg = GadgetAssets.SettingsSection("پوسته");
                var wpBg = new WrapPanel();
                for (int i = 0; i < BgKeys.Length; i++) { string k = BgKeys[i]; wpBg.Children.Add(GadgetAssets.SettingsPill(BgNames[i], BgKey == k, delegate { Opts["bg"] = k; ScheduleSave(); ApplySkin(); UpdateView(); rebuild(); })); }
                sBg.Children.Add(wpBg); root.Children.Add(sBg);

                var sA = GadgetAssets.SettingsSection("رنگ لهجه");
                var wpA = new WrapPanel();
                for (int i = 0; i < AccKeys.Length; i++) { string k = AccKeys[i]; wpA.Children.Add(GadgetAssets.SettingsSwatch(AccHex[i], AccKey == k, delegate { Opts["acc"] = k; ScheduleSave(); ApplySkin(); UpdateView(); rebuild(); })); }
                sA.Children.Add(wpA); root.Children.Add(sA);

                var sOp = GadgetAssets.SettingsSection("ظاهر");
                sOp.Children.Add(GadgetAssets.SettingsSlider("گردی گوشه", 4, 24, RadVal, "px", delegate(int v) { Opts["rad"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                sOp.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 50, 255, GadgetAssets.OptInt(Opts, "opacity", 240, 50, 255), "", delegate(int v) { Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sOp);
            });
        }
    }

    /// <summary>
    /// Exact native recreation of CustomCalendar.gadget (176x176):
    /// 5 themes + 6 accents + week-start (Sat/Sun/Mon) + click toggles FULL Gregorian Month Grid!
    /// </summary>
    public sealed class GregorianCalendarWidget : UtilityWidget
    {
        static readonly string[] BgKeys = { "dark", "black", "slate", "navy", "light" };
        static readonly string[] BgNames = { "تیره", "مشکی", "سربی", "سرمه‌ای", "روشن" };
        static readonly string[] BgHex = { "#161922", "#090a0e", "#1e2533", "#101a2e", "#f6f5f2" };
        static readonly string[] AccKeys = { "blue", "teal", "amber", "rose", "violet", "emerald" };
        static readonly string[] AccHex = { "#3b82f6", "#14b8a6", "#f59e0b", "#f43f5e", "#8b5cf6", "#10b981" };

        public override string Id { get { return "customcalendar"; } }
        public override string Title { get { return "تقویم میلادی"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(176, 176); } }
        protected override int DefaultRow { get { return 3; } }

        Border card, accentBar;
        Grid todayView, monthView;
        TextBlock weekTxt, dayTxt, monthTxt, monthHdrTxt;
        System.Windows.Controls.Primitives.UniformGrid monthGrid;
        bool showingMonth;
        int viewYear, viewMonth;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string BgKey { get { return GadgetAssets.Opt(Opts, "bg", "dark"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "acc", "blue"); } }
        int WeekStart { get { return GadgetAssets.OptInt(Opts, "ws", 1, 0, 6); } } // 0=Sun, 1=Mon, 6=Sat
        int RadVal { get { return GadgetAssets.OptInt(Opts, "rad", 14, 4, 24); } }

        Color CurAcc() { int i = Array.IndexOf(AccKeys, AccKey); return GadgetAssets.Hex(i >= 0 ? AccHex[i] : AccHex[0]); }

        public GregorianCalendarWidget(NativeStore store) : base(store)
        {
            viewYear = DateTime.Now.Year;
            viewMonth = DateTime.Now.Month;
        }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = 176, Height = 176,
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1),
                FlowDirection = FlowDirection.LeftToRight
            };
            var layers = new Grid();

            todayView = new Grid { Cursor = Cursors.Hand, ToolTip = "Click to toggle monthly grid" };
            todayView.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; showingMonth = true; UpdateView(); };

            var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            weekTxt = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            accentBar = new Border { Width = 34, Height = 3, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(0, 6, 0, 4) };
            dayTxt = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 54, FontWeight = FontWeights.Bold, LineHeight = 56, HorizontalAlignment = HorizontalAlignment.Center };
            monthTxt = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            center.Children.Add(weekTxt); center.Children.Add(accentBar); center.Children.Add(dayTxt); center.Children.Add(monthTxt);
            todayView.Children.Add(center);

            monthView = new Grid { Visibility = Visibility.Collapsed, Margin = new Thickness(8) };
            var mDock = new DockPanel { LastChildFill = true };
            var mHead = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            var prevBtn = Nav("‹", delegate { StepMonth(-1); });
            var nextBtn = Nav("›", delegate { StepMonth(1); });
            var tdBtn = Nav("Today", delegate { viewYear = DateTime.Now.Year; viewMonth = DateTime.Now.Month; showingMonth = false; UpdateView(); });
            DockPanel.SetDock(prevBtn, Dock.Left);
            DockPanel.SetDock(nextBtn, Dock.Right);
            DockPanel.SetDock(tdBtn, Dock.Right);
            mHead.Children.Add(prevBtn); mHead.Children.Add(nextBtn); mHead.Children.Add(tdBtn);
            monthHdrTxt = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 10.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            mHead.Children.Add(monthHdrTxt);
            DockPanel.SetDock(mHead, Dock.Top);
            mDock.Children.Add(mHead);

            monthGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 };
            mDock.Children.Add(monthGrid);
            monthView.Children.Add(mDock);

            layers.Children.Add(todayView);
            layers.Children.Add(monthView);
            card.Child = layers;

            ApplySkin();
            UpdateView();
            WhileVisible(TimeSpan.FromSeconds(30), UpdateView);
            return card;
        }

        static TextBlock Nav(string t, Action click)
        {
            var tb = new TextBlock { Text = t, FontFamily = new FontFamily("Segoe UI"), FontSize = 10, FontWeight = FontWeights.Bold, Padding = new Thickness(4, 1, 4, 1), Cursor = Cursors.Hand, Foreground = GadgetAssets.HexBrush("#94a3b8") };
            tb.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return tb;
        }

        void StepMonth(int d) { viewMonth += d; if (viewMonth > 12) { viewMonth = 1; viewYear++; } if (viewMonth < 1) { viewMonth = 12; viewYear--; } UpdateView(); }

        void ApplySkin()
        {
            int bi = Math.Max(0, Array.IndexOf(BgKeys, BgKey));
            bool isLight = BgKey == "light";
            Color acc = CurAcc();
            byte op = (byte)GadgetAssets.OptInt(Opts, "opacity", 240, 50, 255);
            card.CornerRadius = new CornerRadius(RadVal);
            GadgetAssets.SetRoundClip(card, RadVal);
            card.Background = new SolidColorBrush(GadgetAssets.Hex(BgHex[bi], op));
            card.BorderBrush = isLight ? GadgetAssets.HexBrush("#0f172a", 28) : GadgetAssets.HexBrush("#ffffff", 30);
            accentBar.Background = new SolidColorBrush(acc);
            weekTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#475569" : "#94a3b8");
            dayTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#f8fafc");
            monthTxt.Foreground = new SolidColorBrush(acc);
            monthHdrTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#f8fafc");
        }

        void UpdateView()
        {
            DateTime now = DateTime.Now;
            weekTxt.Text = now.ToString("dddd", CultureInfo.InvariantCulture);
            dayTxt.Text = now.Day.ToString(CultureInfo.InvariantCulture);
            monthTxt.Text = now.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

            todayView.Visibility = showingMonth ? Visibility.Collapsed : Visibility.Visible;
            monthView.Visibility = showingMonth ? Visibility.Visible : Visibility.Collapsed;
            if (!showingMonth) return;

            bool isLight = BgKey == "light";
            Color acc = CurAcc();
            DateTime first = new DateTime(viewYear, viewMonth, 1);
            monthHdrTxt.Text = first.ToString("MMM yyyy", CultureInfo.InvariantCulture);
            monthGrid.Children.Clear();

            string[] dn = { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };
            int ws = WeekStart;
            for (int i = 0; i < 7; i++)
                monthGrid.Children.Add(new TextBlock { Text = dn[(ws + i) % 7], FontFamily = new FontFamily("Segoe UI"), FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(acc), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });

            int pad = ((int)first.DayOfWeek - ws + 7) % 7;
            for (int i = 0; i < pad; i++) monthGrid.Children.Add(new TextBlock());

            int days = DateTime.DaysInMonth(viewYear, viewMonth);
            for (int d = 1; d <= days; d++)
            {
                bool isToday = (viewYear == now.Year && viewMonth == now.Month && d == now.Day);
                var cell = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Background = isToday ? new SolidColorBrush(acc) : Brushes.Transparent,
                    Child = new TextBlock
                    {
                        Text = d.ToString(CultureInfo.InvariantCulture),
                        FontFamily = new FontFamily("Segoe UI"), FontSize = 9.5,
                        FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                        Foreground = isToday ? Brushes.White : GadgetAssets.HexBrush(isLight ? "#1e293b" : "#e2e8f0"),
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    }
                };
                monthGrid.Children.Add(cell);
            }
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات تقویم میلادی", 325, 430, delegate(StackPanel root, Action rebuild)
            {
                var sBg = GadgetAssets.SettingsSection("پوسته");
                var wpBg = new WrapPanel();
                for (int i = 0; i < BgKeys.Length; i++) { string k = BgKeys[i]; wpBg.Children.Add(GadgetAssets.SettingsPill(BgNames[i], BgKey == k, delegate { Opts["bg"] = k; ScheduleSave(); ApplySkin(); UpdateView(); rebuild(); })); }
                sBg.Children.Add(wpBg); root.Children.Add(sBg);

                var sA = GadgetAssets.SettingsSection("رنگ لهجه");
                var wpA = new WrapPanel();
                for (int i = 0; i < AccKeys.Length; i++) { string k = AccKeys[i]; wpA.Children.Add(GadgetAssets.SettingsSwatch(AccHex[i], AccKey == k, delegate { Opts["acc"] = k; ScheduleSave(); ApplySkin(); UpdateView(); rebuild(); })); }
                sA.Children.Add(wpA); root.Children.Add(sA);

                var sWs = GadgetAssets.SettingsSection("شروع هفته");
                var wpW = new WrapPanel();
                wpW.Children.Add(GadgetAssets.SettingsPill("شنبه", WeekStart == 6, delegate { Opts["ws"] = "6"; ScheduleSave(); UpdateView(); rebuild(); }));
                wpW.Children.Add(GadgetAssets.SettingsPill("یکشنبه", WeekStart == 0, delegate { Opts["ws"] = "0"; ScheduleSave(); UpdateView(); rebuild(); }));
                wpW.Children.Add(GadgetAssets.SettingsPill("دوشنبه", WeekStart == 1, delegate { Opts["ws"] = "1"; ScheduleSave(); UpdateView(); rebuild(); }));
                sWs.Children.Add(wpW); root.Children.Add(sWs);

                var sOp = GadgetAssets.SettingsSection("ظاهر");
                sOp.Children.Add(GadgetAssets.SettingsSlider("گردی گوشه", 4, 24, RadVal, "px", delegate(int v) { Opts["rad"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                sOp.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 50, 255, GadgetAssets.OptInt(Opts, "opacity", 240, 50, 255), "", delegate(int v) { Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sOp);
            });
        }
    }
}
