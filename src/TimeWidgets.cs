using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// Exact native recreation of AnalogClock.gadget (190x190):
    /// Full Braun/Bauhaus analog dial with configurable face (6), hands (6), numerals (follow+6),
    /// case bezel (6), sweep toggle, opacity, and full Settings window!
    /// </summary>
    public sealed class AnalogClockWidget : UtilityWidget
    {
        static readonly string[] FaceKeys = { "white", "cream", "obsidian", "slate", "navy", "sage" };
        static readonly string[] FaceNames = { "سفید", "کرم", "مشکی", "سربی", "سرمه‌ای", "سبز مریم‌گلی" };
        static readonly string[] FaceTop = { "#ffffff", "#faf6ec", "#1e2028", "#2d3544", "#17233a", "#dce5d7" };
        static readonly string[] FaceBot = { "#e8ecf2", "#eae2d0", "#111318", "#1d232e", "#0e1729", "#c7d4c0" };
        static readonly bool[] FaceDark = { false, false, true, true, true, false };

        static readonly string[] HandKeys = { "cobalt", "black", "crimson", "emerald", "amber", "white" };
        static readonly string[] HandNames = { "کبالت", "مشکی", "قرمز", "زمردی", "کهربایی", "سفید" };
        static readonly string[] HandHex = { "#2a7de1", "#1e242e", "#dc2626", "#10b981", "#d97706", "#f8fafc" };

        static readonly string[] CaseKeys = { "silver", "dark", "gold", "copper", "navy", "none" };
        static readonly string[] CaseNames = { "نقره‌ای", "تیره", "طلایی", "مسی", "سرمه‌ای", "بدون قاب" };
        static readonly string[] CaseTop = { "#f2f4f8", "#3a404c", "#e7cd8a", "#d69672", "#2b3d5e", "#00000000" };
        static readonly string[] CaseBot = { "#aeb6c4", "#1b1f27", "#a6833c", "#8f563a", "#141e30", "#00000000" };

        public override string Id { get { return "analogclock"; } }
        public override string Title { get { return "ساعت آنالوگ"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(190, 190); } }
        protected override int DefaultRow { get { return 4; } }

        Canvas dialCanvas;
        Ellipse caseRing, faceDisc, centerPin;
        readonly List<Line> ticks = new List<Line>();
        readonly List<TextBlock> numerals = new List<TextBlock>();
        Polygon hourHand, minuteHand;
        Line secondHand;
        RotateTransform hourRot, minuteRot, secondRot;
        DispatcherTimer tickTimer;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string FaceKey { get { return GadgetAssets.Opt(Opts, "face", "white"); } }
        string HandKey { get { return GadgetAssets.Opt(Opts, "hands", "cobalt"); } }
        string CaseKey { get { return GadgetAssets.Opt(Opts, "kase", "silver"); } }
        string NumMode { get { return GadgetAssets.Opt(Opts, "num", "auto"); } }
        string SecHex { get { return GadgetAssets.Opt(Opts, "sec_col", "#e04538"); } }
        bool ShowNumerals { get { return GadgetAssets.Opt(Opts, "show_num", "1") != "0"; } }
        bool Sweep { get { return GadgetAssets.Opt(Opts, "sweep", "1") != "0"; } }

        public AnalogClockWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            const double size = 190;
            const double c = size / 2.0;
            dialCanvas = new Canvas { Width = size, Height = size, FlowDirection = FlowDirection.LeftToRight };

            caseRing = new Ellipse
            {
                Width = size - 4, Height = size - 4,
                Stroke = GadgetAssets.HexBrush("#000000", 80),
                StrokeThickness = 1
            };
            Canvas.SetLeft(caseRing, 2); Canvas.SetTop(caseRing, 2);
            dialCanvas.Children.Add(caseRing);

            faceDisc = new Ellipse { Width = size - 18, Height = size - 18 };
            Canvas.SetLeft(faceDisc, 9); Canvas.SetTop(faceDisc, 9);
            dialCanvas.Children.Add(faceDisc);

            ticks.Clear(); numerals.Clear();
            for (int i = 0; i < 60; i++)
            {
                bool major = i % 5 == 0;
                double rad = (i * 6 - 90) * Math.PI / 180.0;
                double rOuter = 79;
                double rInner = major ? 71.5 : 75;
                var line = new Line
                {
                    X1 = c + rInner * Math.Cos(rad), Y1 = c + rInner * Math.Sin(rad),
                    X2 = c + rOuter * Math.Cos(rad), Y2 = c + rOuter * Math.Sin(rad),
                    StrokeThickness = major ? 1.8 : 0.9,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                };
                ticks.Add(line);
                dialCanvas.Children.Add(line);
            }

            for (int n = 1; n <= 12; n++)
            {
                double rad = (n * 30 - 90) * Math.PI / 180.0;
                double rNum = 59.5;
                var txt = new TextBlock
                {
                    Text = n.ToString(CultureInfo.InvariantCulture),
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = (n % 3 == 0) ? 13 : 11,
                    FontWeight = (n % 3 == 0) ? FontWeights.Bold : FontWeights.SemiBold,
                    Width = 22, TextAlignment = TextAlignment.Center
                };
                Canvas.SetLeft(txt, c + rNum * Math.Cos(rad) - 11);
                Canvas.SetTop(txt, c + rNum * Math.Sin(rad) - 8);
                numerals.Add(txt);
                dialCanvas.Children.Add(txt);
            }

            hourRot = new RotateTransform(0, c, c);
            minuteRot = new RotateTransform(0, c, c);
            secondRot = new RotateTransform(0, c, c);

            hourHand = new Polygon { Points = new PointCollection { new Point(c - 3.2, c + 12), new Point(c + 3.2, c + 12), new Point(c + 2.0, c - 44), new Point(c - 2.0, c - 44) }, RenderTransform = hourRot };
            minuteHand = new Polygon { Points = new PointCollection { new Point(c - 2.3, c + 15), new Point(c + 2.3, c + 15), new Point(c + 1.4, c - 64), new Point(c - 1.4, c - 64) }, RenderTransform = minuteRot };
            secondHand = new Line { X1 = c, Y1 = c + 18, X2 = c, Y2 = c - 70, Stroke = GadgetAssets.HexBrush("#e04538"), StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, RenderTransform = secondRot };

            dialCanvas.Children.Add(hourHand);
            dialCanvas.Children.Add(minuteHand);
            dialCanvas.Children.Add(secondHand);

            centerPin = new Ellipse { Width = 10, Height = 10, Stroke = Brushes.White, StrokeThickness = 1.5 };
            Canvas.SetLeft(centerPin, c - 5); Canvas.SetTop(centerPin, c - 5);
            dialCanvas.Children.Add(centerPin);

            ApplySkin();
            UpdateHands();
            tickTimer = WhileVisible(TimeSpan.FromMilliseconds(Sweep ? 100 : 1000), UpdateHands);
            return dialCanvas;
        }

        void ApplySkin()
        {
            int fi = Math.Max(0, Array.IndexOf(FaceKeys, FaceKey));
            int hi = Math.Max(0, Array.IndexOf(HandKeys, HandKey));
            int ci = Math.Max(0, Array.IndexOf(CaseKeys, CaseKey));
            bool dk = FaceDark[fi];

            if (CaseKey == "none") { caseRing.Fill = Brushes.Transparent; caseRing.StrokeThickness = 0; }
            else { caseRing.Fill = GadgetAssets.Grad(GadgetAssets.Hex(CaseTop[ci]), GadgetAssets.Hex(CaseBot[ci]), 135); caseRing.StrokeThickness = 1; }

            faceDisc.Fill = GadgetAssets.Grad(GadgetAssets.Hex(FaceTop[fi]), GadgetAssets.Hex(FaceBot[fi]), 150);
            faceDisc.Stroke = dk ? GadgetAssets.HexBrush("#ffffff", 28) : GadgetAssets.HexBrush("#0f172a", 28);
            faceDisc.StrokeThickness = 1;

            var handBrush = GadgetAssets.HexBrush(HandHex[hi]);
            hourHand.Fill = handBrush;
            minuteHand.Fill = handBrush;
            centerPin.Fill = handBrush;
            secondHand.Stroke = GadgetAssets.HexBrush(SecHex);

            var majorBrush = dk ? GadgetAssets.HexBrush("#e2e8f0") : GadgetAssets.HexBrush("#334155");
            var minorBrush = dk ? GadgetAssets.HexBrush("#64748b") : GadgetAssets.HexBrush("#94a3b8");
            for (int i = 0; i < ticks.Count; i++) ticks[i].Stroke = (i % 5 == 0) ? majorBrush : minorBrush;

            Brush numBrush;
            if (NumMode == "hands") numBrush = handBrush;
            else if (NumMode == "gold") numBrush = GadgetAssets.HexBrush("#d4af37");
            else if (NumMode == "crimson") numBrush = GadgetAssets.HexBrush("#dc2626");
            else numBrush = dk ? GadgetAssets.HexBrush("#f1f5f9") : GadgetAssets.HexBrush("#1e293b");
            Visibility numVis = ShowNumerals ? Visibility.Visible : Visibility.Collapsed;
            foreach (var tb in numerals) { tb.Foreground = numBrush; tb.Visibility = numVis; }

            dialCanvas.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
            if (tickTimer != null) tickTimer.Interval = TimeSpan.FromMilliseconds(Sweep ? 100 : 1000);
        }

        void UpdateHands()
        {
            DateTime now = DateTime.Now;
            double sec = Sweep ? (now.Second + now.Millisecond / 1000.0) : now.Second;
            double min = now.Minute + sec / 60.0;
            double hr = (now.Hour % 12) + min / 60.0;
            hourRot.Angle = hr * 30.0;
            minuteRot.Angle = min * 6.0;
            secondRot.Angle = sec * 6.0;
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات ساعت آنالوگ", 340, 520, delegate(StackPanel root, Action rebuild)
            {
                var sF = GadgetAssets.SettingsSection("صفحه ساعت");
                var wpF = new WrapPanel();
                for (int i = 0; i < FaceKeys.Length; i++) { string k = FaceKeys[i]; wpF.Children.Add(GadgetAssets.SettingsPill(FaceNames[i], FaceKey == k, delegate { Opts["face"] = k; ScheduleSave(); ApplySkin(); rebuild(); })); }
                sF.Children.Add(wpF); root.Children.Add(sF);

                var sH = GadgetAssets.SettingsSection("رنگ عقربه‌ها");
                var wpH = new WrapPanel();
                for (int i = 0; i < HandKeys.Length; i++) { string k = HandKeys[i]; wpH.Children.Add(GadgetAssets.SettingsPill(HandNames[i], HandKey == k, delegate { Opts["hands"] = k; ScheduleSave(); ApplySkin(); rebuild(); })); }
                sH.Children.Add(wpH); root.Children.Add(sH);

                var sSec = GadgetAssets.SettingsSection("رنگ عقربه ثانیه");
                var wpS = new WrapPanel();
                foreach (string hex in new[] { "#e04538", "#0ea5e9", "#10b981", "#f59e0b", "#a855f7", "#1e293b" })
                {
                    string hx = hex;
                    wpS.Children.Add(GadgetAssets.SettingsSwatch(hx, SecHex == hx, delegate { Opts["sec_col"] = hx; ScheduleSave(); ApplySkin(); rebuild(); }));
                }
                sSec.Children.Add(wpS); root.Children.Add(sSec);

                var sN = GadgetAssets.SettingsSection("اعداد صفحه");
                var wpN = new WrapPanel();
                string[] nks = { "auto", "hands", "gold", "crimson" };
                string[] nns = { "هماهنگ با صفحه", "هم‌رنگ عقربه", "طلایی", "قرمز" };
                for (int i = 0; i < nks.Length; i++) { string k = nks[i]; wpN.Children.Add(GadgetAssets.SettingsPill(nns[i], NumMode == k, delegate { Opts["num"] = k; ScheduleSave(); ApplySkin(); rebuild(); })); }
                sN.Children.Add(wpN);
                sN.Children.Add(GadgetAssets.SettingsToggle("نمایش اعداد ۱ تا ۱۲", ShowNumerals, delegate(bool v) { Opts["show_num"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sN);

                var sC = GadgetAssets.SettingsSection("قاب دور ساعت");
                var wpC = new WrapPanel();
                for (int i = 0; i < CaseKeys.Length; i++) { string k = CaseKeys[i]; wpC.Children.Add(GadgetAssets.SettingsPill(CaseNames[i], CaseKey == k, delegate { Opts["kase"] = k; ScheduleSave(); ApplySkin(); rebuild(); })); }
                sC.Children.Add(wpC); root.Children.Add(sC);

                var sOpt = GadgetAssets.SettingsSection("حرکت و شفافیت");
                sOpt.Children.Add(GadgetAssets.SettingsToggle("حرکت نرم ثانیه‌شمار (Sweep)", Sweep, delegate(bool v) { Opts["sweep"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                sOpt.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), "", delegate(int v) { Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sOpt);
            });
        }
    }

    /// <summary>
    /// Braun wall clock built from the supplied asset pack (braun_watch_face_and_hands.zip):
    /// face.png  = 1536² photo, hands erased, circle alpha-cropped (dial radius 620px);
    /// hour.png  = terracotta hour hand, pivot-centred, pointing 12;
    /// minute.png= navy minute hand, pivot-centred, pointing 12.
    /// Live hands are Image layers rotated around the shared pivot, so they match the photo 1:1.
    /// </summary>
    public sealed class BraunClockWidget : UtilityWidget
    {
        public override string Id { get { return "braunclock"; } }
        public override string Title { get { return "ساعت براون"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override bool InitiallyVisible { get { return false; } }
        protected override Size BaseSize { get { return new Size(196, 196); } }
        protected override int DefaultRow { get { return 22; } }

        const double Size_ = 196.0;
        const double C = Size_ / 2.0;
        const double DialR = 620.0;     // dial radius in face.png pixels (asset 1:1 with source photo)

        Canvas dial;
        Image faceImg, hourImg, minuteImg;
        Ellipse hubCap;
        Line secondHand;
        RotateTransform hourRot, minuteRot, secondRot;
        DispatcherTimer tickTimer;
        double k;                       // asset px -> widget px scale

        internal Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        bool Sweep { get { return GadgetAssets.Opt(Opts, "sweep", "1") != "0"; } }
        bool ShowSeconds { get { return GadgetAssets.Opt(Opts, "sec", "0") == "1"; } }
        double OpacityPct { get { return GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255); } }

        public BraunClockWidget(NativeStore store) : base(store) { }

        Image MakeHand(double assetSidePx)
        {
            double disp = assetSidePx * k;
            var img = new Image
            {
                Width = disp, Height = disp, Stretch = Stretch.Fill,
                RenderTransformOrigin = new Point(0.5, 0.5),
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(img, C - disp / 2.0);
            Canvas.SetTop(img, C - disp / 2.0);
            return img;
        }

        protected override UIElement BuildContent()
        {
            k = Size_ / (2.0 * DialR);   // face.png is the 1240px dial circle resampled to 620px
            dial = new Canvas { Width = Size_, Height = Size_, FlowDirection = FlowDirection.LeftToRight };

            faceImg = new Image { Width = Size_, Height = Size_, Stretch = Stretch.Fill, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(faceImg, BitmapScalingMode.HighQuality);
            dial.Children.Add(faceImg);

            hourRot = new RotateTransform(0);
            minuteRot = new RotateTransform(0);
            secondRot = new RotateTransform(0, C, C);

            hourImg = MakeHand(657);
            hourImg.RenderTransform = hourRot;
            minuteImg = MakeHand(977);
            minuteImg.RenderTransform = minuteRot;

            dial.Children.Add(hourImg);
            dial.Children.Add(minuteImg);

            // navy centre cap: hides the dial's mounting hole and both hand bases, like the real nut
            hubCap = new Ellipse { Width = 11.5, Height = 11.5, Fill = GadgetAssets.HexBrush("#162D65"), IsHitTestVisible = false };
            Canvas.SetLeft(hubCap, C - 5.75);
            Canvas.SetTop(hubCap, C - 5.75);
            dial.Children.Add(hubCap);

            secondHand = new Line
            {
                X1 = C, Y1 = C + 14, X2 = C, Y2 = C - 78,
                StrokeThickness = 1.1, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = secondRot
            };
            dial.Children.Add(secondHand);

            ApplySkin();
            UpdateHands();
            tickTimer = WhileVisible(TimeSpan.FromMilliseconds(Sweep ? 100 : 1000), UpdateHands);
            return dial;
        }

        internal RotateTransform SecondRotTransform { get { return secondRot; } }
        internal Image FaceImage { get { return faceImg; } }
        internal Image HourImage { get { return hourImg; } }
        internal Image MinuteImage { get { return minuteImg; } }

        internal void ApplySkin()
        {
            if (faceImg.Source == null) faceImg.Source = GadgetAssets.Load("BraunClock.gadget", "face.png");
            if (hourImg.Source == null) hourImg.Source = GadgetAssets.Load("BraunClock.gadget", "hour.png");
            if (minuteImg.Source == null) minuteImg.Source = GadgetAssets.Load("BraunClock.gadget", "minute.png");
            secondHand.Stroke = GadgetAssets.HexBrush("#9E1B22");
            secondHand.Visibility = ShowSeconds ? Visibility.Visible : Visibility.Collapsed;
            dial.Opacity = OpacityPct / 255.0;
            if (tickTimer != null) tickTimer.Interval = TimeSpan.FromMilliseconds(Sweep ? 100 : 1000);
        }

        internal void SetSecondForTest(double angle) { secondRot.Angle = angle; }

        internal void UpdateHands()
        {
            DateTime now = DateTime.Now;
            double sec = Sweep ? (now.Second + now.Millisecond / 1000.0) : now.Second;
            double min = now.Minute + sec / 60.0;
            double hr = (now.Hour % 12) + min / 60.0;
            hourRot.Angle = hr * 30.0;
            minuteRot.Angle = min * 6.0;
            secondRot.Angle = sec * 6.0;
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();
                var sO = GadgetAssets.SettingsSection(L10n.T("حرکت و شفافیت", "Motion & Opacity"));
                sO.Children.Add(GadgetAssets.SettingsToggle(L10n.T("نمایش عقربه ثانیه", "Second hand"), ShowSeconds, delegate(bool v) { Opts["sec"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                sO.Children.Add(GadgetAssets.SettingsToggle(L10n.T("حرکت نرم ثانیه‌شمار (Sweep)", "Smooth sweep"), Sweep, delegate(bool v) { Opts["sweep"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                sO.Children.Add(GadgetAssets.SettingsSlider(L10n.T("شفافیت", "Opacity"), 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), "", delegate(int v) { Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sO);
                return GadgetAssets.CreateSettingsWindow(L10n.T("تنظیمات ساعت براون", "Braun Clock Settings"), 320, 240, root);
            });
        }
    }

    /// <summary>
    /// Exact 1:1 native recreation of FlipClock.gadget (236x151):
    /// Braun/Mocur desk flip clock with top 3 ivory hardware buttons, right ribbed rotary knob, bottom dark foot,
    /// warm cream/bone shell + top-left img/logo.png, 3-layer metallic chrome bezel, recessed olive-sage panel,
    /// left AM/PM illuminated amber lamp pills, 4 individual ivory split-flap cards with crisp 7-segment vector digits
    /// and live flap animation, plus bottom-right `mocur` brand & optional seconds.
    /// </summary>
    public sealed class FlipClockWidget : UtilityWidget
    {
        sealed class Palette
        {
            public string Key, Name, BgTop, BgBot, Rim, Ink;
            public Palette(string k, string n, string t, string b, string r, string i)
            { Key = k; Name = n; BgTop = t; BgBot = b; Rim = r; Ink = i; }
        }

        static readonly Palette[] Bodies = {
            new Palette("bone", "کرم استخوانی", "#F7F2E7", "#DED3BD", "#B7A98E", "#5A5243"),
            new Palette("cream", "کرم کلاسیک", "#F7F2E7", "#DED3BD", "#B7A98E", "#5A5243"),
            new Palette("olive", "زیتونی", "#A6B39B", "#859479", "#69775E", "#263020"),
            new Palette("espresso", "اسپرسو", "#46372D", "#2C221B", "#1C1510", "#F6EDE4"),
            new Palette("slate", "سربی", "#3D4656", "#272E3A", "#191E27", "#EFF4FA"),
            new Palette("graphite", "گرافیتی", "#4B5058", "#26282E", "#5E646F", "#E2E8F0"),
            new Palette("sand", "شنی", "#E6D8BE", "#CBB998", "#A99674", "#2B2419"),
            new Palette("navy", "سرمه‌ای", "#1F2E48", "#131D30", "#0B1220", "#EEF4FF"),
            new Palette("rust", "آجری", "#CA886E", "#985841", "#7D4430", "#FFF3EE")
        };

        static readonly Palette[] Panels = {
            new Palette("olive", "زیتونی مریم‌گلی", "#A6B39B", "#8D9D81", "#6D7B63", "#23291E"),
            new Palette("sage", "سبز مریم‌گلی", "#A6B39B", "#8D9D81", "#6D7B63", "#23291E"),
            new Palette("bone", "استخوانی", "#EDE7DA", "#DCD4C3", "#BDB4A1", "#23201B"),
            new Palette("obsidian", "مشکی", "#1E2025", "#14161A", "#0B0C0F", "#F2F4F8"),
            new Palette("charcoal", "زغالی", "#30343B", "#1F2227", "#474D57", "#D8DCE2"),
            new Palette("walnut", "گردویی", "#523C2C", "#3B2A1E", "#271B12", "#F6EEE6"),
            new Palette("navy", "سرمه‌ای", "#22344D", "#152133", "#364C6D", "#D6E4F5"),
            new Palette("moss", "خزه‌ای", "#2F4032", "#223025", "#162118", "#EAF4EC"),
            new Palette("cream", "کرم", "#F6F0E2", "#E7DECB", "#CABFA8", "#26211A")
        };

        static readonly Palette[] Flaps = {
            new Palette("ivory", "عاجی کلاسیک", "#F6F0DD", "#ECE3CA", "#C9BFA4", "#23231F"),
            new Palette("cream", "کرم", "#F8F4EA", "#E8E0CF", "#C9BFA8", "#1F1D19"),
            new Palette("dark", "تیره", "#262930", "#17191E", "#3B404B", "#F3F4F6"),
            new Palette("ink", "جوهری", "#14161B", "#0C0E12", "#050608", "#F1F5F9"),
            new Palette("olive", "زیتونی", "#333D2E", "#262E22", "#171D14", "#F1F5EC")
        };

        // Exact 7-segment bitmask (a=top, b=top-right, c=bot-right, d=bot, e=bot-left, f=top-left, g=mid)
        static readonly int[] SegMask = {
            0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F
        };

        sealed class FlapSlot
        {
            public Border Shell, TopHalf, BotHalf;
            public Canvas DigitCanvas;
            public Rectangle[] Segs = new Rectangle[7];
            public ScaleTransform FlipScale;
            public int CurrentDigit = -1;
        }

        public override string Id { get { return "flipclock"; } }
        public override string Title { get { return "Flip Clock"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(236, 151); } }
        protected override int DefaultRow { get { return 5; } }

        Canvas rootCanvas;
        Border bodyFrame, chromeOuter, chromeMid, panelBox, btn1, btn2, btnWide, knobBody, clipFoot;
        Border amPill, pmPill;
        Ellipse amLamp, pmLamp, colonDot1, colonDot2;
        TextBlock amTxt, pmTxt, brandTxt, secTxt;
        Image logoImg;
        readonly FlapSlot[] digitSlots = new FlapSlot[4];
        Window settingsWin;
        int lastFlipSec = -1;
        readonly int[] lastDigits = { -1, -1, -1, -1 };

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string BodyKey { get { return GadgetAssets.Opt(Opts, "body", "bone"); } }
        string PanelKey { get { return GadgetAssets.Opt(Opts, "panel", "olive"); } }
        string FlapKey
        {
            get
            {
                string raw = GadgetAssets.Opt(Opts, "flapFace", "ivory");
                int dummy;
                if (int.TryParse(raw, out dummy)) return "ivory";
                return raw;
            }
        }
        bool Mode24 { get { return GadgetAssets.Opt(Opts, "h24", "0") == "1"; } }
        bool ShowSec { get { return GadgetAssets.Opt(Opts, "secs", GadgetAssets.Opt(Opts, "sec", "1")) != "0"; } }
        bool ShowLogo { get { return GadgetAssets.Opt(Opts, "logo", "1") != "0"; } }
        bool ShowBrand { get { return GadgetAssets.Opt(Opts, "brand", "1") != "0"; } }
        bool ShowLamp { get { return GadgetAssets.Opt(Opts, "lamp", "1") != "0"; } }
        int RadVal { get { return GadgetAssets.OptInt(Opts, "radius", 22, 6, 26); } }

        Palette Find(Palette[] list, string k)
        {
            foreach (var p in list) if (String.Equals(p.Key, k, StringComparison.OrdinalIgnoreCase)) return p;
            return list[0];
        }

        public FlipClockWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            rootCanvas = new Canvas { Width = 236, Height = 151, FlowDirection = FlowDirection.LeftToRight, Background = Brushes.Transparent };

            // 1. Bottom dark desk stand foot (exact FlipClock.gadget .foot)
            clipFoot = new Border
            {
                Width = 176, Height = 10,
                CornerRadius = new CornerRadius(0, 0, 6, 6),
                Background = GadgetAssets.Grad(GadgetAssets.Hex("#36383B"), GadgetAssets.Hex("#1A1B1D"), 90),
                BorderBrush = GadgetAssets.HexBrush("#0F1012"),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            Canvas.SetLeft(clipFoot, 26); Canvas.SetTop(clipFoot, 139);
            rootCanvas.Children.Add(clipFoot);

            // 2. Top 3 hardware push-buttons protruding above shell (exact btn1, btn2, btn-wide)
            btn1 = new Border { Width = 22, Height = 10, CornerRadius = new CornerRadius(4, 4, 1, 1), BorderThickness = new Thickness(1, 1, 1, 0) };
            Canvas.SetLeft(btn1, 28); Canvas.SetTop(btn1, 1);
            rootCanvas.Children.Add(btn1);

            btn2 = new Border { Width = 22, Height = 10, CornerRadius = new CornerRadius(4, 4, 1, 1), BorderThickness = new Thickness(1, 1, 1, 0) };
            Canvas.SetLeft(btn2, 56); Canvas.SetTop(btn2, 1);
            rootCanvas.Children.Add(btn2);

            btnWide = new Border { Width = 68, Height = 10, CornerRadius = new CornerRadius(4, 4, 1, 1), BorderThickness = new Thickness(1, 1, 1, 0) };
            Canvas.SetLeft(btnWide, 134); Canvas.SetTop(btnWide, 1);
            rootCanvas.Children.Add(btnWide);

            // 3. Right-side ribbed rotary setting knob (exact FlipClock.gadget .knob)
            var knobPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 0, 3) };
            for (int r = 0; r < 7; r++)
                knobPanel.Children.Add(new Border { Height = 2, Margin = new Thickness(1, 1.5, 1, 1.5), Background = GadgetAssets.HexBrush(r % 2 == 0 ? "#52565E" : "#1B1D20"), CornerRadius = new CornerRadius(1) });
            knobBody = new Border
            {
                Width = 10, Height = 42,
                CornerRadius = new CornerRadius(0, 4, 4, 0),
                Background = GadgetAssets.Grad(GadgetAssets.Hex("#3E4148"), GadgetAssets.Hex("#1E2024"), 90),
                BorderBrush = GadgetAssets.HexBrush("#16181B"),
                BorderThickness = new Thickness(0, 1, 1, 1),
                Child = knobPanel
            };
            Canvas.SetLeft(knobBody, 224); Canvas.SetTop(knobBody, 53);
            rootCanvas.Children.Add(knobBody);

            // 4. Main rounded Braun/Mocur body shell
            bodyFrame = new Border
            {
                Width = 224, Height = 136,
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1.2),
                ClipToBounds = true
            };
            var shellCanvas = new Canvas { Width = 224, Height = 136 };

            // Top specular bevel highlight
            var topBevel = new Border
            {
                Width = 222, Height = 18,
                CornerRadius = new CornerRadius(RadVal, RadVal, 0, 0),
                Background = new LinearGradientBrush(Color.FromArgb(115, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(topBevel, 0); Canvas.SetTop(topBevel, 0);
            shellCanvas.Children.Add(topBevel);

            // Top-left authentic logo.png (exact FlipClock.gadget position!)
            logoImg = new Image
            {
                Source = GadgetAssets.Load("FlipClock.gadget", "img/logo.png"),
                Height = 13,
                Stretch = Stretch.Uniform,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(logoImg, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(logoImg, 17); Canvas.SetTop(logoImg, 9);
            shellCanvas.Children.Add(logoImg);

            // 5. 3-layer metallic chrome bezel framing the recessed olive-sage face
            chromeOuter = new Border
            {
                Width = 202, Height = 98,
                CornerRadius = new CornerRadius(14),
                Background = GadgetAssets.Grad(GadgetAssets.Hex("#787E84"), GadgetAssets.Hex("#E3E7EA"), 155),
                Padding = new Thickness(1.6)
            };
            chromeMid = new Border
            {
                CornerRadius = new CornerRadius(12.5),
                Background = GadgetAssets.Grad(GadgetAssets.Hex("#DCE0E4"), GadgetAssets.Hex("#9EA4AB"), 135),
                Padding = new Thickness(2.8)
            };
            panelBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderBrush = GadgetAssets.HexBrush("#464D43", 160),
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };

            var faceCanvas = new Canvas { Width = 191, Height = 87 };

            // Left AM/PM indicator pills + glowing warm amber lamp dots
            amPill = new Border { Width = 22, Height = 17, CornerRadius = new CornerRadius(4), Background = GadgetAssets.HexBrush("#000000", 28), Padding = new Thickness(2, 1, 2, 1) };
            var amRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            amLamp = new Ellipse { Width = 4.5, Height = 4.5, Margin = new Thickness(0, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
            amTxt = new TextBlock { Text = "AM", FontFamily = new FontFamily("Segoe UI"), FontSize = 6.8, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            amRow.Children.Add(amLamp); amRow.Children.Add(amTxt);
            amPill.Child = amRow;
            Canvas.SetLeft(amPill, 6); Canvas.SetTop(amPill, 18);
            faceCanvas.Children.Add(amPill);

            pmPill = new Border { Width = 22, Height = 17, CornerRadius = new CornerRadius(4), Background = GadgetAssets.HexBrush("#000000", 28), Padding = new Thickness(2, 1, 2, 1) };
            var pmRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            pmLamp = new Ellipse { Width = 4.5, Height = 4.5, Margin = new Thickness(0, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
            pmTxt = new TextBlock { Text = "PM", FontFamily = new FontFamily("Segoe UI"), FontSize = 6.8, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            pmRow.Children.Add(pmLamp); pmRow.Children.Add(pmTxt);
            pmPill.Child = pmRow;
            Canvas.SetLeft(pmPill, 6); Canvas.SetTop(pmPill, 40);
            faceCanvas.Children.Add(pmPill);

            // 4 individual split-flap digit cards (H1, H2, :, M1, M2)
            double[] slotXs = { 34, 70, 114, 150 };
            for (int i = 0; i < 4; i++)
            {
                var fl = CreateFlapSlot();
                digitSlots[i] = fl;
                Canvas.SetLeft(fl.Shell, slotXs[i]);
                Canvas.SetTop(fl.Shell, 11);
                faceCanvas.Children.Add(fl.Shell);
            }

            // Colon dots between H2 and M1
            colonDot1 = new Ellipse { Width = 4.2, Height = 4.2 };
            colonDot2 = new Ellipse { Width = 4.2, Height = 4.2 };
            Canvas.SetLeft(colonDot1, 106); Canvas.SetTop(colonDot1, 31);
            Canvas.SetLeft(colonDot2, 106); Canvas.SetTop(colonDot2, 46);
            faceCanvas.Children.Add(colonDot1);
            faceCanvas.Children.Add(colonDot2);

            // Bottom subtle seconds + italic `mocur` brand inside panel
            secTxt = new TextBlock
            {
                Text = ":00",
                FontFamily = new FontFamily("Consolas, Segoe UI"),
                FontSize = 9.2,
                FontWeight = FontWeights.SemiBold,
                Opacity = 0.78
            };
            Canvas.SetLeft(secTxt, 35); Canvas.SetTop(secTxt, 71);
            faceCanvas.Children.Add(secTxt);

            brandTxt = new TextBlock
            {
                Text = "mocur",
                FontFamily = new FontFamily("Georgia, Segoe UI"),
                FontStyle = FontStyles.Italic,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Opacity = 0.72
            };
            Canvas.SetLeft(brandTxt, 146); Canvas.SetTop(brandTxt, 70);
            faceCanvas.Children.Add(brandTxt);

            panelBox.Child = faceCanvas;
            chromeMid.Child = panelBox;
            chromeOuter.Child = chromeMid;
            Canvas.SetLeft(chromeOuter, 11); Canvas.SetTop(chromeOuter, 27);
            shellCanvas.Children.Add(chromeOuter);

            bodyFrame.Child = shellCanvas;
            Canvas.SetLeft(bodyFrame, 4); Canvas.SetTop(bodyFrame, 7);
            rootCanvas.Children.Add(bodyFrame);

            ApplySkin();
            UpdateClock();
            WhileVisible(TimeSpan.FromMilliseconds(500), UpdateClock);
            return rootCanvas;
        }

        static FlapSlot CreateFlapSlot()
        {
            var fl = new FlapSlot();
            const double W = 32, H = 56;
            fl.Shell = new Border
            {
                Width = W, Height = H,
                CornerRadius = new CornerRadius(5),
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };
            var g = new Grid { Width = W - 2, Height = H - 2 };
            var stack = new Grid();
            stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            fl.TopHalf = new Border { CornerRadius = new CornerRadius(4, 4, 0, 0) };
            fl.BotHalf = new Border { CornerRadius = new CornerRadius(0, 0, 4, 4) };
            Grid.SetRow(fl.TopHalf, 0);
            Grid.SetRow(fl.BotHalf, 1);
            stack.Children.Add(fl.TopHalf);
            stack.Children.Add(fl.BotHalf);
            g.Children.Add(stack);

            // 7-segment rounded-bar vector geometry (authentic Braun/FlipClock.gadget style!)
            fl.DigitCanvas = new Canvas { Width = 30, Height = 54, IsHitTestVisible = false };
            double[,] geom = {
                { 6.5,  5.5, 17.0, 4.2 }, // a
                { 21.8, 8.2,  4.2, 16.2 }, // b
                { 21.8, 29.6, 4.2, 16.2 }, // c
                { 6.5,  44.3, 17.0, 4.2 }, // d
                { 4.0,  29.6, 4.2, 16.2 }, // e
                { 4.0,  8.2,  4.2, 16.2 }, // f
                { 6.5,  24.9, 17.0, 4.2 }  // g
            };
            for (int s = 0; s < 7; s++)
            {
                var r = new Rectangle { Width = geom[s, 2], Height = geom[s, 3], RadiusX = 1.9, RadiusY = 1.9 };
                Canvas.SetLeft(r, geom[s, 0]);
                Canvas.SetTop(r, geom[s, 1]);
                fl.DigitCanvas.Children.Add(r);
                fl.Segs[s] = r;
            }
            fl.FlipScale = new ScaleTransform(1, 1);
            fl.DigitCanvas.RenderTransformOrigin = new Point(0.5, 0.5);
            fl.DigitCanvas.RenderTransform = fl.FlipScale;
            g.Children.Add(fl.DigitCanvas);

            // Crisp horizontal split-flap mechanical seam + metallic side notches
            g.Children.Add(new Border { Height = 1.3, VerticalAlignment = VerticalAlignment.Center, Background = GadgetAssets.HexBrush("#1A1A17", 110), IsHitTestVisible = false });
            g.Children.Add(new Border { Width = 2.5, Height = 5, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Background = GadgetAssets.HexBrush("#75736B"), CornerRadius = new CornerRadius(0, 1, 1, 0), IsHitTestVisible = false });
            g.Children.Add(new Border { Width = 2.5, Height = 5, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Background = GadgetAssets.HexBrush("#75736B"), CornerRadius = new CornerRadius(1, 0, 0, 1), IsHitTestVisible = false });

            fl.Shell.Child = g;
            return fl;
        }

        void ApplySkin()
        {
            var b = Find(Bodies, BodyKey);
            var p = Find(Panels, PanelKey);
            var f = Find(Flaps, FlapKey);

            int rad = RadVal;
            bodyFrame.CornerRadius = new CornerRadius(rad);
            GadgetAssets.SetRoundClip(bodyFrame, rad);
            bodyFrame.Background = GadgetAssets.Grad(GadgetAssets.Hex(b.BgTop), GadgetAssets.Hex(b.BgBot), 168);
            bodyFrame.BorderBrush = GadgetAssets.HexBrush(b.Rim);

            Brush btnFill = GadgetAssets.Grad(GadgetAssets.Hex(b.BgTop), GadgetAssets.Hex(b.BgBot), 90);
            Brush btnBorder = GadgetAssets.HexBrush(b.Rim);
            btn1.Background = btnFill; btn1.BorderBrush = btnBorder;
            btn2.Background = btnFill; btn2.BorderBrush = btnBorder;
            btnWide.Background = btnFill; btnWide.BorderBrush = btnBorder;

            panelBox.Background = GadgetAssets.Grad(GadgetAssets.Hex(p.BgTop), GadgetAssets.Hex(p.BgBot), 165);
            Brush panelInk = GadgetAssets.HexBrush(p.Ink);
            colonDot1.Fill = panelInk;
            colonDot2.Fill = panelInk;
            secTxt.Foreground = panelInk;
            brandTxt.Foreground = panelInk;
            amTxt.Foreground = panelInk;
            pmTxt.Foreground = panelInk;

            Brush flapTop = GadgetAssets.Grad(GadgetAssets.Hex(f.BgTop), GadgetAssets.Hex(f.BgBot), 90);
            Brush flapBot = GadgetAssets.Grad(GadgetAssets.Hex(f.BgBot), GadgetAssets.Hex(f.BgTop), 90);
            Brush flapBd = GadgetAssets.HexBrush(f.Rim);
            Brush segOn = GadgetAssets.HexBrush(f.Ink);
            Brush segOff = GadgetAssets.HexBrush(f.Ink, 14);
            for (int i = 0; i < 4; i++)
            {
                var fl = digitSlots[i];
                if (fl == null) continue;
                fl.Shell.BorderBrush = flapBd;
                fl.TopHalf.Background = flapTop;
                fl.BotHalf.Background = flapBot;
                int d = fl.CurrentDigit >= 0 ? fl.CurrentDigit : 0;
                int mask = SegMask[d % 10];
                for (int s = 0; s < 7; s++)
                    fl.Segs[s].Fill = ((mask & (1 << s)) != 0) ? segOn : segOff;
            }

            bool hasLogo = logoImg.Source != null && ShowLogo;
            logoImg.Visibility = hasLogo ? Visibility.Visible : Visibility.Collapsed;
            string customBrand = GadgetAssets.Opt(Opts, "brand", "1");
            brandTxt.Text = (customBrand == "1" || String.IsNullOrEmpty(customBrand)) ? "mocur" : customBrand;
            brandTxt.Visibility = ShowBrand ? Visibility.Visible : Visibility.Collapsed;
            secTxt.Visibility = ShowSec ? Visibility.Visible : Visibility.Collapsed;
            rootCanvas.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
        }

        void UpdateClock()
        {
            DateTime now = DateTime.Now;
            if (now.Second == lastFlipSec) return;
            lastFlipSec = now.Second;
            int h = Mode24 ? now.Hour : (now.Hour % 12 == 0 ? 12 : now.Hour % 12);
            int[] d = { h / 10, h % 10, now.Minute / 10, now.Minute % 10 };
            for (int i = 0; i < 4; i++)
            {
                if (d[i] != lastDigits[i])
                {
                    int prev = lastDigits[i];
                    lastDigits[i] = d[i];
                    PaintDigit(i, prev < 0 ? d[i] : prev, d[i], prev >= 0);
                }
            }
            secTxt.Text = ":" + now.Second.ToString("00", CultureInfo.InvariantCulture);

            bool isPm = now.Hour >= 12;
            bool showAmPm = !Mode24;
            amPill.Opacity = showAmPm ? (isPm ? 0.36 : 1.0) : 0.22;
            pmPill.Opacity = showAmPm ? (isPm ? 1.0 : 0.36) : 0.22;
            Brush lampOn = ShowLamp ? GadgetAssets.HexBrush("#F59E0B") : GadgetAssets.HexBrush("#525252");
            Brush lampOff = GadgetAssets.HexBrush("#000000", 52);
            amLamp.Fill = (showAmPm && !isPm) ? lampOn : lampOff;
            pmLamp.Fill = (showAmPm && isPm) ? lampOn : lampOff;
        }

        public void ApplyPalette(string body, string panel)
        {
            Opts["body"] = body ?? "bone";
            Opts["panel"] = panel ?? "olive";
            ScheduleSave();
            ApplySkin();
        }

        public void PaintDigit(int slot, int fromDigit, int toDigit, bool animate)
        {
            if (slot < 0 || slot >= 4 || digitSlots[slot] == null) return;
            var fl = digitSlots[slot];
            var f = Find(Flaps, FlapKey);
            Brush segOn = GadgetAssets.HexBrush(f.Ink);
            Brush segOff = GadgetAssets.HexBrush(f.Ink, 14);
            int d = ((toDigit % 10) + 10) % 10;
            fl.CurrentDigit = d;
            int mask = SegMask[d];
            for (int s = 0; s < 7; s++)
                fl.Segs[s].Fill = ((mask & (1 << s)) != 0) ? segOn : segOff;

            if (animate && IsVisible)
            {
                var anim = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames();
                anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0.86, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(55))));
                anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(1.0, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
                fl.FlipScale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
            }
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, L10n.T("تنظیمات Flip Clock", "Flip Clock Settings"), 350, 560, delegate(StackPanel root, Action rebuild)
            {
                var sB = GadgetAssets.SettingsSection(L10n.T("بدنه ساعت", "Clock Casing"));
                var wpB = new WrapPanel();
                foreach (var p in Bodies)
                {
                    if (p.Key == "cream") continue;
                    var cp = p;
                    wpB.Children.Add(GadgetAssets.SettingsPill(cp.Name, BodyKey == cp.Key || (cp.Key == "bone" && BodyKey == "cream"), delegate { Opts["body"] = cp.Key; ScheduleSave(); ApplySkin(); rebuild(); }));
                }
                sB.Children.Add(wpB); root.Children.Add(sB);

                var sP = GadgetAssets.SettingsSection(L10n.T("پنل داخلی", "Inner Panel"));
                var wpP = new WrapPanel();
                foreach (var p in Panels)
                {
                    if (p.Key == "sage") continue;
                    var cp = p;
                    wpP.Children.Add(GadgetAssets.SettingsPill(cp.Name, PanelKey == cp.Key || (cp.Key == "olive" && PanelKey == "sage"), delegate { Opts["panel"] = cp.Key; ScheduleSave(); ApplySkin(); rebuild(); }));
                }
                sP.Children.Add(wpP); root.Children.Add(sP);

                var sF = GadgetAssets.SettingsSection(L10n.T("صفحه فلیپ‌ها", "Flap Cards"));
                var wpF = new WrapPanel();
                foreach (var p in Flaps) { var cp = p; wpF.Children.Add(GadgetAssets.SettingsPill(cp.Name, FlapKey == cp.Key, delegate { Opts["flapFace"] = cp.Key; ScheduleSave(); ApplySkin(); rebuild(); })); }
                sF.Children.Add(wpF); root.Children.Add(sF);

                var sOpt = GadgetAssets.SettingsSection(L10n.T("نمایش و زمان", "Display & Time"));
                sOpt.Children.Add(GadgetAssets.SettingsToggle(L10n.T("نمایش ۲۴ ساعته", "24-hour format"), Mode24, delegate(bool v) { Opts["h24"] = v ? "1" : "0"; ScheduleSave(); lastFlipSec = -1; UpdateClock(); }));
                sOpt.Children.Add(GadgetAssets.SettingsToggle(L10n.T("نمایش ثانیه‌شمار", "Show seconds"), ShowSec, delegate(bool v) { Opts["sec"] = v ? "1" : "0"; Opts["secs"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                sOpt.Children.Add(GadgetAssets.SettingsToggle(L10n.T("چراغ AM/PM", "AM/PM amber lamp"), ShowLamp, delegate(bool v) { Opts["lamp"] = v ? "1" : "0"; ScheduleSave(); lastFlipSec = -1; UpdateClock(); }));
                sOpt.Children.Add(GadgetAssets.SettingsToggle(L10n.T("نمایش لوگوی بالا چپ", "Show top-left logo"), ShowLogo, delegate(bool v) { Opts["logo"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                sOpt.Children.Add(GadgetAssets.SettingsToggle(L10n.T("نمایش برند (mocur)", "Show brand (mocur)"), ShowBrand, delegate(bool v) { Opts["brand"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sOpt);

                var sVis = GadgetAssets.SettingsSection(L10n.T("ظاهر", "Appearance"));
                sVis.Children.Add(GadgetAssets.SettingsSlider(L10n.T("گردی گوشه", "Corner radius"), 6, 26, RadVal, "px", delegate(int v) { Opts["radius"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                sVis.Children.Add(GadgetAssets.SettingsSlider(L10n.T("شفافیت", "Opacity"), 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), "", delegate(int v) { Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sVis);
            });
        }
    }

    /// <summary>
    /// Exact native recreation of CyberClock.gadget (272x150):
    /// CRT phosphor terminal clock with 4 themes, scanlines/vignette FX, 24h/sec/date toggles!
    /// </summary>
    public sealed class CyberClockWidget : UtilityWidget
    {
        static readonly string[] ThKeys = { "cyan", "amber", "green", "magenta", "red", "white" };
        static readonly string[] ThNames = { "فیروزه‌ای", "کهربایی", "سبز ترمینال", "ارغوانی", "قرمز", "سفید" };
        static readonly string[] ThHex = { "#38e8ff", "#fbbf24", "#4ade80", "#f472b6", "#f87171", "#f8fafc" };
        static readonly string[] BgKeys = { "0", "1", "2", "3", "4" };
        static readonly string[] BgNames = { "ترمینال مشکی", "شب سرمه‌ای", "ماتریکس", "بنفش سایبری", "گرافیتی" };
        static readonly string[] BgTop = { "#081018", "#0a1228", "#05140c", "#140822", "#161920" };
        static readonly string[] BgBot = { "#04080e", "#050916", "#020a05", "#090412", "#0b0d12" };

        public override string Id { get { return "cyberclock"; } }
        public override string Title { get { return "Cyber Clock"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(272, 150); } }
        protected override int DefaultRow { get { return 6; } }

        Border crtFrame, scanOverlay;
        TextBlock timeTxt, secTxt, dateTxt, tagTxt;
        Window settingsWin;
        int lastCyberSec = -1;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "cyan"); } }
        string BgKey { get { return GadgetAssets.Opt(Opts, "bg", "0"); } }
        bool Mode24 { get { return GadgetAssets.Opt(Opts, "h24", "1") != "0"; } }
        bool ShowSec { get { return GadgetAssets.Opt(Opts, "sec", "1") != "0"; } }
        bool ShowDate { get { return GadgetAssets.Opt(Opts, "date", "1") != "0"; } }
        int FxLevel { get { return GadgetAssets.OptInt(Opts, "fx", 1, 0, 2); } }
        int RadVal { get { return GadgetAssets.OptInt(Opts, "radius", 12, 0, 24); } }

        public CyberClockWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            crtFrame = new Border
            {
                Width = 272, Height = 150,
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1.5),
                Background = GadgetAssets.Grad(GadgetAssets.Hex("#081018"), GadgetAssets.Hex("#04080e"), 165),
                ClipToBounds = true,
                FlowDirection = FlowDirection.LeftToRight
            };
            var layers = new Grid();

            var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            tagTxt = new TextBlock { Text = "SYS//CLOCK", FontFamily = new FontFamily("Consolas"), FontSize = 9.5, HorizontalAlignment = HorizontalAlignment.Center, Opacity = 0.72, Margin = new Thickness(0, 0, 0, 2) };
            body.Children.Add(tagTxt);

            var timeRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            timeTxt = new TextBlock { Text = "00:00", FontFamily = new FontFamily("Consolas"), FontSize = 52, FontWeight = FontWeights.Bold };
            secTxt = new TextBlock { Text = ":00", FontFamily = new FontFamily("Consolas"), FontSize = 22, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(2, 0, 0, 9) };
            timeRow.Children.Add(timeTxt);
            timeRow.Children.Add(secTxt);
            body.Children.Add(timeRow);

            dateTxt = new TextBlock { FontFamily = new FontFamily("Consolas, Segoe UI"), FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            body.Children.Add(dateTxt);
            layers.Children.Add(body);

            scanOverlay = new Border { IsHitTestVisible = false };
            scanOverlay.Background = new DrawingBrush
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 4, 3),
                ViewportUnits = BrushMappingMode.Absolute,
                Drawing = new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(0, 0, 4, 1)))
            };
            layers.Children.Add(scanOverlay);

            crtFrame.Child = layers;
            ApplySkin();
            UpdateClock();
            WhileVisible(TimeSpan.FromMilliseconds(500), UpdateClock);
            return crtFrame;
        }

        void ApplySkin()
        {
            int ti = Math.Max(0, Array.IndexOf(ThKeys, ThemeKey));
            int bi = Math.Max(0, Array.IndexOf(BgKeys, BgKey));
            Color c = GadgetAssets.Hex(ThHex[ti]);
            var brush = new SolidColorBrush(c);
            crtFrame.CornerRadius = new CornerRadius(RadVal);
            GadgetAssets.SetRoundClip(crtFrame, RadVal);
            crtFrame.Background = GadgetAssets.Grad(GadgetAssets.Hex(BgTop[bi]), GadgetAssets.Hex(BgBot[bi]), 165);
            crtFrame.BorderBrush = new SolidColorBrush(Color.FromArgb(175, c.R, c.G, c.B));
            crtFrame.Opacity = GadgetAssets.OpacityFactor(Opts, 245);
            timeTxt.Foreground = brush;
            secTxt.Foreground = new SolidColorBrush(Color.FromArgb(200, c.R, c.G, c.B));
            dateTxt.Foreground = new SolidColorBrush(Color.FromArgb(190, c.R, c.G, c.B));
            tagTxt.Text = GadgetAssets.Opt(Opts, "tag", "SYS//CLOCK");
            tagTxt.Foreground = brush;
            scanOverlay.Opacity = FxLevel == 0 ? 0 : FxLevel == 1 ? 0.18 : 0.32;
            secTxt.Visibility = ShowSec ? Visibility.Visible : Visibility.Collapsed;
            dateTxt.Visibility = ShowDate ? Visibility.Visible : Visibility.Collapsed;
        }

        void UpdateClock()
        {
            DateTime now = DateTime.Now;
            if (now.Second == lastCyberSec) return;
            lastCyberSec = now.Second;
            int h = Mode24 ? now.Hour : (now.Hour % 12 == 0 ? 12 : now.Hour % 12);
            timeTxt.Text = h.ToString("00", CultureInfo.InvariantCulture) + ":" + now.Minute.ToString("00", CultureInfo.InvariantCulture);
            secTxt.Text = ":" + now.Second.ToString("00", CultureInfo.InvariantCulture);
            dateTxt.Text = now.ToString("ddd · dd MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
        }

        public void ApplyTheme(string bg, string accent)
        {
            Opts["bg"] = bg ?? "0";
            Opts["accent"] = accent ?? "cyan";
            Opts["theme"] = accent ?? "cyan";
            ScheduleSave();
            ApplySkin();
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات Cyber Clock", 340, 520, delegate(StackPanel root, Action rebuild)
            {
                var sBg = GadgetAssets.SettingsSection("پس‌زمینه صفحه");
                var wpBg = new WrapPanel();
                for (int i = 0; i < BgKeys.Length; i++) { string k = BgKeys[i]; wpBg.Children.Add(GadgetAssets.SettingsPill(BgNames[i], BgKey == k, delegate { Opts["bg"] = k; ScheduleSave(); ApplySkin(); rebuild(); })); }
                sBg.Children.Add(wpBg); root.Children.Add(sBg);

                var sT = GadgetAssets.SettingsSection("رنگ فسفری / نئون");
                var wp = new WrapPanel();
                for (int i = 0; i < ThKeys.Length; i++) { string k = ThKeys[i]; wp.Children.Add(GadgetAssets.SettingsPill(ThNames[i], ThemeKey == k, delegate { Opts["theme"] = k; Opts["accent"] = k; ScheduleSave(); ApplySkin(); rebuild(); })); }
                sT.Children.Add(wp); root.Children.Add(sT);

                var sFx = GadgetAssets.SettingsSection("افکت خطوط CRT");
                var wpFx = new WrapPanel();
                string[] fxNames = { "خاموش", "ملایم", "پررنگ" };
                for (int i = 0; i <= 2; i++) { int ci = i; wpFx.Children.Add(GadgetAssets.SettingsPill(fxNames[i], FxLevel == ci, delegate { Opts["fx"] = ci.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); rebuild(); })); }
                sFx.Children.Add(wpFx); root.Children.Add(sFx);

                var sOpt = GadgetAssets.SettingsSection("نمایش و زمان");
                sOpt.Children.Add(GadgetAssets.SettingsToggle("۲۴ ساعته", Mode24, delegate(bool v) { Opts["h24"] = v ? "1" : "0"; ScheduleSave(); lastCyberSec = -1; UpdateClock(); }));
                sOpt.Children.Add(GadgetAssets.SettingsToggle("نمایش ثانیه", ShowSec, delegate(bool v) { Opts["sec"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                sOpt.Children.Add(GadgetAssets.SettingsToggle("نمایش تاریخ", ShowDate, delegate(bool v) { Opts["date"] = v ? "1" : "0"; ScheduleSave(); ApplySkin(); }));
                var tbTag = new TextBox
                {
                    Text = GadgetAssets.Opt(Opts, "tag", "SYS//CLOCK"),
                    FontFamily = new FontFamily("Consolas"), FontSize = 11,
                    Background = GadgetAssets.HexBrush("#1c2434"), Foreground = Brushes.White,
                    BorderBrush = GadgetAssets.HexBrush("#334155"), BorderThickness = new Thickness(1),
                    Padding = new Thickness(7, 4, 7, 4), Margin = new Thickness(0, 4, 0, 2),
                    FlowDirection = FlowDirection.LeftToRight
                };
                tbTag.TextChanged += delegate { Opts["tag"] = tbTag.Text; ScheduleSave(); ApplySkin(); };
                sOpt.Children.Add(new TextBlock { Text = "برچسب بالای ساعت:", FontFamily = Theme.Font, FontSize = 10, Foreground = GadgetAssets.HexBrush("#94a3b8"), Margin = new Thickness(0, 4, 0, 2) });
                sOpt.Children.Add(tbTag);
                root.Children.Add(sOpt);

                var sVis = GadgetAssets.SettingsSection("ظاهر");
                sVis.Children.Add(GadgetAssets.SettingsSlider("گردی گوشه", 0, 24, RadVal, "px", delegate(int v) { Opts["radius"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                sVis.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 245, 60, 255), "", delegate(int v) { Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sVis);
            });
        }
    }

    /// <summary>
    /// Exact 1:1 native recreation of DualCalendar.gadget (242x147 base, auto-expands with global font scale):
    /// - Top header row (#top): Persian weekday (right) · English weekday (far left)
    /// - Two side-by-side rounded tinted sub-cards (.half.sham right, .half.greg left) separated by 9px gap (.rule)
    /// - Glowing 2px vertical accent strip on right edge (inset-inline-start) of each sub-card
    /// - Big colored day number (31px Bold), month+year (10.5px), bottom tag (شمسی / میلادی)
    /// - Exact dark, glass, and light (#f7f4ee -> #eae5dc) themes + cfg.js accents & settings!
    /// </summary>
    public sealed class DualCalendarWidget : UtilityWidget
    {
        static readonly string[] ThKeys = { "dark", "glass", "light" };
        static readonly string[] ThNames = { "تیره", "شیشه‌ای", "روشن" };
        static readonly string[] AccSKeys = { "teal", "green", "blue", "amber" };
        static readonly string[] AccSNames = { "فیروزه‌ای", "سبز", "آبی", "کهربایی" };
        static readonly string[] AccSHex = { "#22c7c0", "#50dc8c", "#4d96e1", "#ffb446" };
        static readonly string[] AccGKeys = { "violet", "blue", "pink", "orange" };
        static readonly string[] AccGNames = { "بنفش", "آبی", "صورتی", "نارنجی" };
        static readonly string[] AccGHex = { "#8b7bf7", "#4d96e1", "#e878be", "#f09650" };

        public override string Id { get { return "dualcalendar"; } }
        public override string Title { get { return "تقویم دوگانه"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(dynamicWidth, dynamicHeight); } }
        protected override int DefaultRow { get { return 7; } }

        double dynamicWidth = 242;
        double dynamicHeight = 147;
        Border card, topSheen, sHalf, gHalf, sEdge, gEdge;
        TextBlock sWeek, sepDot, gWeek, sDay, sMonth, sTag, gDay, gMonth, gTag, sDate, gDate;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "light"); } }
        string AccS { get { return GadgetAssets.Opt(Opts, "accS", "teal"); } }
        string AccG { get { return GadgetAssets.Opt(Opts, "accG", "violet"); } }
        int RadVal { get { return GadgetAssets.OptInt(Opts, "rad", 16, 0, 28); } }

        public DualCalendarWidget(NativeStore store) : base(store) { }

        internal TextBlock TopSeparatorElement { get { return sepDot; } }
        internal TextBlock ShamsiTagElement { get { return sTag; } }
        internal TextBlock GregorianTagElement { get { return gTag; } }

        static Color ResolveAccS(string key)
        {
            if (key == "emerald") key = "green";
            int idx = Array.IndexOf(AccSKeys, key);
            return GadgetAssets.Hex(AccSHex[idx >= 0 ? idx : 0]);
        }

        static Color ResolveAccG(string key)
        {
            if (key == "coral") key = "orange";
            if (key == "slate") key = "blue";
            int idx = Array.IndexOf(AccGKeys, key);
            return GadgetAssets.Hex(AccGHex[idx >= 0 ? idx : 0]);
        }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = 242,
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1),
                FlowDirection = FlowDirection.RightToLeft,
                ClipToBounds = true
            };

            var layers = new Grid();
            topSheen = new Border
            {
                IsHitTestVisible = false,
                Background = new RadialGradientBrush(Color.FromArgb(18, 255, 255, 255), Color.FromArgb(0, 255, 255, 255))
                {
                    Center = new Point(0.5, 0.0),
                    GradientOrigin = new Point(0.5, 0.0),
                    RadiusX = 0.85,
                    RadiusY = 0.70
                }
            };
            layers.Children.Add(topSheen);

            var body = new Grid { Margin = new Thickness(11, 9, 11, 10) };
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // #top header row: Persian weekday (right) · English weekday (far left)
            var topBar = new DockPanel { LastChildFill = true };
            sWeek = new TextBlock
            {
                FontFamily = Theme.Font,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(sWeek, Dock.Left); // In RTL, Dock.Left = visual RIGHT
            topBar.Children.Add(sWeek);

            sepDot = new TextBlock
            {
                Text = "·",
                FontFamily = Theme.Font,
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(7, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(sepDot, Dock.Left);
            topBar.Children.Add(sepDot);

            gWeek = new TextBlock
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11,
                FontWeight = FontWeights.Normal,
                FlowDirection = FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Right, // In RTL DockPanel fill, Right = visual FAR LEFT (margin-inline-start: auto)
                VerticalAlignment = VerticalAlignment.Center
            };
            topBar.Children.Add(gWeek);
            Grid.SetRow(topBar, 0);
            body.Children.Add(topBar);

            // #split: .half.sham (right) | .rule (9px gap) | .half.greg (left)
            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            sHalf = BuildHalfCard(true, out sEdge, out sDay, out sMonth, out sTag, out sDate);
            Grid.SetColumn(sHalf, 0); // In RTL, col 0 = visual RIGHT
            split.Children.Add(sHalf);

            gHalf = BuildHalfCard(false, out gEdge, out gDay, out gMonth, out gTag, out gDate);
            Grid.SetColumn(gHalf, 2); // In RTL, col 2 = visual LEFT
            split.Children.Add(gHalf);

            Grid.SetRow(split, 2);
            body.Children.Add(split);

            layers.Children.Add(body);
            card.Child = layers;
            card.Loaded += delegate { RecomputeSize(); };
            ApplySkin();
            UpdateDates();
            RecomputeSize();
            WhileVisible(TimeSpan.FromSeconds(30), UpdateDates);
            return card;
        }

        Border BuildHalfCard(bool isShamsi, out Border edgeBar, out TextBlock bigTxt, out TextBlock monTxt, out TextBlock tagTxt, out TextBlock dateTxt)
        {
            var half = new Border
            {
                CornerRadius = new CornerRadius(11),
                ClipToBounds = true
            };
            GadgetAssets.SetRoundClip(half, 11);

            var inner = new Grid();

            // .half::before — 2px glowing accent strip at inset-inline-start: 0 (visual RIGHT edge in RTL), top/bottom 14%
            edgeBar = new Border
            {
                Width = 2,
                CornerRadius = new CornerRadius(1),
                // Shamsi half: green strip on the box's visual LEFT edge (RTL: Right = visual left);
                // Gregorian half keeps its strip on the box's visual right (inline-start).
                HorizontalAlignment = isShamsi ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(0, 14, 0, 14),
                IsHitTestVisible = false
            };
            inner.Children.Add(edgeBar);

            var content = new Grid
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(6, 5, 6, 6)
            };
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            bigTxt = new TextBlock
            {
                FontFamily = isShamsi ? Theme.Font : new FontFamily("Segoe UI"),
                FontSize = 31,
                FontWeight = FontWeights.Bold,
                FlowDirection = isShamsi ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -3, 0, -1)
            };
            Grid.SetRow(bigTxt, 0);
            content.Children.Add(bigTxt);

            monTxt = new TextBlock
            {
                FontFamily = isShamsi ? Theme.Font : new FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.Medium,
                FlowDirection = isShamsi ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            };
            Grid.SetRow(monTxt, 1);
            content.Children.Add(monTxt);

            tagTxt = new TextBlock
            {
                Text = isShamsi ? "شمسی" : "میلادی",
                FontFamily = Theme.Font,
                FontSize = 8.5,
                FontWeight = FontWeights.Normal,
                FlowDirection = FlowDirection.RightToLeft,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            };
            Grid.SetRow(tagTxt, 2);
            content.Children.Add(tagTxt);

            // full numeric date of the day under the tag, e.g. ۱۱/۲/۱۴۰۵ (Shamsi) and 11/2/2026 (Gregorian)
            dateTxt = new TextBlock
            {
                Text = "",
                FontFamily = isShamsi ? Theme.Font : new FontFamily("Segoe UI"),
                FontSize = 9,
                FontWeight = FontWeights.Normal,
                FlowDirection = FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0)
            };
            Grid.SetRow(dateTxt, 3);
            content.Children.Add(dateTxt);

            inner.Children.Add(content);
            half.Child = inner;
            return half;
        }

        internal Border ShamsiEdgeElement { get { return sEdge; } }
        internal Border ShamsiHalfElement { get { return sHalf; } }
        internal string ShamsiDateText { get { return sDate != null ? sDate.Text : ""; } }
        internal string GregorianDateText { get { return gDate != null ? gDate.Text : ""; } }

        static void InvalidateMeasureTree(DependencyObject node)
        {
            UIElement el = node as UIElement;
            if (el != null) el.InvalidateMeasure();
            int n = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < n; i++) InvalidateMeasureTree(VisualTreeHelper.GetChild(node, i));
        }

        public void RecomputeSize()
        {
            if (card == null) return;
            double f = Math.Max(1.0, GlobalFontFactor);
            double newW = Math.Round(242.0 * f);
            bool changed = Math.Abs(newW - dynamicWidth) > 0.5;
            dynamicWidth = newW;
            card.Width = dynamicWidth;
            // Measure in natural units: with a widget LayoutTransform active (size slider) DesiredSize comes
            // back in scaled coordinates and would shrink the card instead of fitting the new row.
            Transform savedT = card.LayoutTransform;
            bool hadT = savedT != null && !savedT.Value.IsIdentity;
            if (hadT) card.LayoutTransform = Transform.Identity;
            double needed;
            try
            {
                card.Height = double.NaN;
                InvalidateMeasureTree(card);
                card.Measure(new Size(dynamicWidth, double.PositiveInfinity));
                needed = Math.Max(Math.Round(147.0 * (1.0 + (f - 1.0) * 0.65)), Math.Ceiling(card.DesiredSize.Height) + 6.0);
            }
            finally { if (hadT) card.LayoutTransform = savedT; }
            if (Math.Abs(needed - dynamicHeight) > 0.5)
            {
                dynamicHeight = needed;
                changed = true;
            }
            card.Height = dynamicHeight;
            if (changed) ApplyScale();
            GadgetAssets.SetRoundClip(card, RadVal);
            if (sHalf != null) GadgetAssets.SetRoundClip(sHalf, 11);
            if (gHalf != null) GadgetAssets.SetRoundClip(gHalf, 11);
        }

        protected override void OnGlobalFontScaleChanged()
        {
            RecomputeSize();
        }

        void ApplySkin()
        {
            string th = ThemeKey;
            bool isLight = th == "light";
            Color cs = ResolveAccS(AccS);
            Color cg = ResolveAccG(AccG);
            double op = GadgetAssets.OpacityFactor(Opts, 255);

            card.CornerRadius = new CornerRadius(RadVal);
            GadgetAssets.SetRoundClip(card, RadVal);
            card.Opacity = op;

            if (isLight)
            {
                // Exact DualCalendar.gadget body.light #card & .half.sham / .half.greg
                card.Background = GadgetAssets.Grad(GadgetAssets.Hex("#f7f4ee"), GadgetAssets.Hex("#eae5dc"), 180);
                card.BorderBrush = new SolidColorBrush(Color.FromArgb(41, 60, 50, 35));
                topSheen.Visibility = Visibility.Collapsed;

                sWeek.Foreground = GadgetAssets.HexBrush("#5d5346");
                sepDot.Foreground = GadgetAssets.HexBrush("#9b9082");
                gWeek.Foreground = GadgetAssets.HexBrush("#7b7062");

                sHalf.Background = GadgetAssets.Grad(Color.FromArgb(46, cs.R, cs.G, cs.B), Color.FromArgb(15, cs.R, cs.G, cs.B), 180);
                // Exact DualCalendar.gadget app.css:49 soft lavender tint on .half.greg in light mode
                Color gTint = GadgetAssets.Hex("#8b7bf7");
                gHalf.Background = GadgetAssets.Grad(Color.FromArgb(46, gTint.R, gTint.G, gTint.B), Color.FromArgb(15, gTint.R, gTint.G, gTint.B), 180);

                sDay.Foreground = GadgetAssets.HexBrush("#0f6f69");
                gDay.Foreground = GadgetAssets.HexBrush("#5a4b9e");
                sDay.Effect = null;
                gDay.Effect = null;
                sMonth.Foreground = GadgetAssets.HexBrush("#3a3327");
                gMonth.Foreground = GadgetAssets.HexBrush("#3a3327");
                sTag.Foreground = GadgetAssets.HexBrush("#847a6b");
                gTag.Foreground = GadgetAssets.HexBrush("#847a6b");
                sDate.Foreground = GadgetAssets.HexBrush("#847a6b");
                gDate.Foreground = GadgetAssets.HexBrush("#847a6b");
            }
            else if (th == "glass")
            {
                // Exact DualCalendar.gadget body.glass #card
                var gb = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                gb.GradientStops.Add(new GradientStop(Color.FromArgb(41, 255, 255, 255), 0.0));
                gb.GradientStops.Add(new GradientStop(Color.FromArgb(23, 232, 238, 246), 0.55));
                gb.GradientStops.Add(new GradientStop(Color.FromArgb(13, 255, 255, 255), 1.0));
                gb.Freeze();
                card.Background = gb;
                card.BorderBrush = new SolidColorBrush(Color.FromArgb(36, 255, 255, 255));
                topSheen.Visibility = Visibility.Visible;

                ApplyDarkOrGlassText(cs, cg);
            }
            else
            {
                // Exact DualCalendar.gadget dark #card
                card.Background = GadgetAssets.Grad(Color.FromArgb(235, 28, 34, 44), Color.FromArgb(240, 14, 18, 24), 180);
                card.BorderBrush = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255));
                topSheen.Visibility = Visibility.Visible;

                ApplyDarkOrGlassText(cs, cg);
            }

            // Glowing 2px vertical edge accent strips (.half.sham::before & .half.greg::before)
            sEdge.Background = new SolidColorBrush(cs);
            gEdge.Background = new SolidColorBrush(cg);
            var sGlow = new DropShadowEffect { Color = cs, BlurRadius = 9, ShadowDepth = 0, Opacity = isLight ? 0.55 : 0.85 };
            sGlow.Freeze();
            sEdge.Effect = sGlow;
            var gGlow = new DropShadowEffect { Color = cg, BlurRadius = 9, ShadowDepth = 0, Opacity = isLight ? 0.55 : 0.85 };
            gGlow.Freeze();
            gEdge.Effect = gGlow;
        }

        void ApplyDarkOrGlassText(Color cs, Color cg)
        {
            sWeek.Foreground = GadgetAssets.HexBrush("#c9d7e2");
            sepDot.Foreground = GadgetAssets.HexBrush("#5d707e");
            gWeek.Foreground = GadgetAssets.HexBrush("#9fb3c2");

            sHalf.Background = GadgetAssets.Grad(Color.FromArgb(41, cs.R, cs.G, cs.B), Color.FromArgb(8, 255, 255, 255), 180);
            gHalf.Background = GadgetAssets.Grad(Color.FromArgb(41, cg.R, cg.G, cg.B), Color.FromArgb(8, 255, 255, 255), 180);

            sDay.Foreground = GadgetAssets.HexBrush("#eafffb");
            gDay.Foreground = GadgetAssets.HexBrush("#f2efff");
            var ds = new DropShadowEffect { Color = cs, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.72 };
            ds.Freeze();
            sDay.Effect = ds;
            var dg = new DropShadowEffect { Color = cg, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.72 };
            dg.Freeze();
            gDay.Effect = dg;

            sMonth.Foreground = GadgetAssets.HexBrush("#e6eef4");
            gMonth.Foreground = GadgetAssets.HexBrush("#e6eef4");
            sTag.Foreground = GadgetAssets.HexBrush("#7c8e9c");
            gTag.Foreground = GadgetAssets.HexBrush("#7c8e9c");
            sDate.Foreground = GadgetAssets.HexBrush("#7c8e9c");
            gDate.Foreground = GadgetAssets.HexBrush("#7c8e9c");
        }

        void UpdateDates()
        {
            DateTime now = DateTime.Now;
            var pc = new PersianCalendar();
            int sy = pc.GetYear(now), sm = pc.GetMonth(now), sd = pc.GetDayOfMonth(now);
            sWeek.Text = Persian.WeekdayName(now.DayOfWeek);
            sDay.Text = Persian.Digits(sd);
            sMonth.Text = Persian.MonthName(sm) + " " + Persian.Digits(sy);

            gWeek.Text = now.ToString("dddd", CultureInfo.InvariantCulture);
            gDay.Text = now.Day.ToString(CultureInfo.InvariantCulture);
            gMonth.Text = now.ToString("MMM yyyy", CultureInfo.InvariantCulture);

            sDate.Text = Persian.Digits(sd) + "/" + Persian.Digits(sm) + "/" + Persian.Digits(sy);
            gDate.Text = now.Day.ToString(CultureInfo.InvariantCulture) + "/" + now.Month.ToString(CultureInfo.InvariantCulture) + "/" + now.Year.ToString(CultureInfo.InvariantCulture);
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(ref settingsWin, "تنظیمات تقویم دوگانه", 330, 440, delegate(StackPanel root, Action rebuild)
            {
                var sT = GadgetAssets.SettingsSection("تم");
                var wpT = new WrapPanel();
                for (int i = 0; i < ThKeys.Length; i++) { string k = ThKeys[i]; wpT.Children.Add(GadgetAssets.SettingsPill(ThNames[i], ThemeKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); rebuild(); })); }
                sT.Children.Add(wpT); root.Children.Add(sT);

                var sS = GadgetAssets.SettingsSection("لهجهٔ شمسی");
                var wpS = new WrapPanel();
                for (int i = 0; i < AccSKeys.Length; i++) { string k = AccSKeys[i]; wpS.Children.Add(GadgetAssets.SettingsSwatch(AccSHex[i], AccS == k, delegate { Opts["accS"] = k; ScheduleSave(); ApplySkin(); rebuild(); })); }
                sS.Children.Add(wpS); root.Children.Add(sS);

                var sG = GadgetAssets.SettingsSection("لهجهٔ میلادی");
                var wpG = new WrapPanel();
                for (int i = 0; i < AccGKeys.Length; i++) { string k = AccGKeys[i]; wpG.Children.Add(GadgetAssets.SettingsSwatch(AccGHex[i], AccG == k, delegate { Opts["accG"] = k; ScheduleSave(); ApplySkin(); rebuild(); })); }
                sG.Children.Add(wpG); root.Children.Add(sG);

                var sOp = GadgetAssets.SettingsSection("ظاهر");
                sOp.Children.Add(GadgetAssets.SettingsSlider("گردی گوشه", 0, 28, RadVal, "px", delegate(int v) { Opts["rad"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                sOp.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), "", delegate(int v) { Opts["opacity"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));
                root.Children.Add(sOp);
            });
        }
    }
}
