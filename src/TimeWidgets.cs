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
                Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 3, Opacity = 0.4, Color = Colors.Black }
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
            tickTimer = WhileVisible(TimeSpan.FromMilliseconds(Sweep ? 50 : 250), UpdateHands);
            return dialCanvas;
        }

        void ApplySkin()
        {
            int fi = Math.Max(0, Array.IndexOf(FaceKeys, FaceKey));
            int hi = Math.Max(0, Array.IndexOf(HandKeys, HandKey));
            int ci = Math.Max(0, Array.IndexOf(CaseKeys, CaseKey));
            bool dk = FaceDark[fi];

            if (CaseKey == "none") caseRing.Fill = Brushes.Transparent;
            else caseRing.Fill = GadgetAssets.Grad(GadgetAssets.Hex(CaseTop[ci]), GadgetAssets.Hex(CaseBot[ci]), 135);

            faceDisc.Fill = GadgetAssets.Grad(GadgetAssets.Hex(FaceTop[fi]), GadgetAssets.Hex(FaceBot[fi]), 150);
            faceDisc.Stroke = dk ? GadgetAssets.HexBrush("#ffffff", 28) : GadgetAssets.HexBrush("#0f172a", 28);
            faceDisc.StrokeThickness = 1;

            var handBrush = GadgetAssets.HexBrush(HandHex[hi]);
            hourHand.Fill = handBrush;
            minuteHand.Fill = handBrush;
            centerPin.Fill = handBrush;

            var majorBrush = dk ? GadgetAssets.HexBrush("#e2e8f0") : GadgetAssets.HexBrush("#334155");
            var minorBrush = dk ? GadgetAssets.HexBrush("#64748b") : GadgetAssets.HexBrush("#94a3b8");
            for (int i = 0; i < ticks.Count; i++) ticks[i].Stroke = (i % 5 == 0) ? majorBrush : minorBrush;

            var numBrush = dk ? GadgetAssets.HexBrush("#f1f5f9") : GadgetAssets.HexBrush("#1e293b");
            foreach (var tb in numerals) tb.Foreground = numBrush;

            dialCanvas.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
            if (tickTimer != null) tickTimer.Interval = TimeSpan.FromMilliseconds(Sweep ? 50 : 250);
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

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();

            var sF = GadgetAssets.SettingsSection("صفحه ساعت");
            var wpF = new WrapPanel();
            Action rF = null;
            rF = delegate { wpF.Children.Clear(); for (int i = 0; i < FaceKeys.Length; i++) { string k = FaceKeys[i]; wpF.Children.Add(GadgetAssets.SettingsPill(FaceNames[i], FaceKey == k, delegate { Opts["face"] = k; ScheduleSave(); ApplySkin(); rF(); })); } };
            rF(); sF.Children.Add(wpF); root.Children.Add(sF);

            var sH = GadgetAssets.SettingsSection("رنگ عقربه‌ها");
            var wpH = new WrapPanel();
            Action rH = null;
            rH = delegate { wpH.Children.Clear(); for (int i = 0; i < HandKeys.Length; i++) { string k = HandKeys[i]; wpH.Children.Add(GadgetAssets.SettingsPill(HandNames[i], HandKey == k, delegate { Opts["hands"] = k; ScheduleSave(); ApplySkin(); rH(); })); } };
            rH(); sH.Children.Add(wpH); root.Children.Add(sH);

            var sC = GadgetAssets.SettingsSection("قاب دور ساعت");
            var wpC = new WrapPanel();
            Action rC = null;
            rC = delegate { wpC.Children.Clear(); for (int i = 0; i < CaseKeys.Length; i++) { string k = CaseKeys[i]; wpC.Children.Add(GadgetAssets.SettingsPill(CaseNames[i], CaseKey == k, delegate { Opts["kase"] = k; ScheduleSave(); ApplySkin(); rC(); })); } };
            rC(); sC.Children.Add(wpC); root.Children.Add(sC);

            var cbSw = new CheckBox { Content = "حرکت نرم ثانیه‌شمار (Sweep)", IsChecked = Sweep, Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 8) };
            cbSw.Click += delegate { Opts["sweep"] = cbSw.IsChecked == true ? "1" : "0"; ScheduleSave(); ApplySkin(); };
            root.Children.Add(cbSw);

            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var sl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            sl.ValueChanged += delegate { Opts["opacity"] = ((int)sl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sOp.Children.Add(sl); root.Children.Add(sOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات ساعت آنالوگ", 330, 430, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of FlipClock.gadget (236x151):
    /// Physical split-flap desk clock with 8 body finishes, 8 panel tints, 4 flap faces,
    /// REAL bundled `img/logo.png` (NIM4A logo!), bottom metallic clip, hour/min/sec flaps + AM/PM badge!
    /// </summary>
    public sealed class FlipClockWidget : UtilityWidget
    {
        sealed class Palette { public string Key, Name, BgTop, BgBot, Rim, Ink; public Palette(string k, string n, string t, string b, string r, string i) { Key = k; Name = n; BgTop = t; BgBot = b; Rim = r; Ink = i; } }

        static readonly Palette[] Bodies = {
            new Palette("bone", "استخوانی", "#f5f1e6", "#ded6c5", "#b7ad9a", "#26231e"),
            new Palette("olive", "زیتونی", "#66745d", "#4b5743", "#36402f", "#f4f6f0"),
            new Palette("espresso", "اسپرسو", "#46372d", "#2c221b", "#1c1510", "#f6ede4"),
            new Palette("slate", "سربی", "#3d4656", "#272e3a", "#191e27", "#eff4fa"),
            new Palette("graphite", "گرافیتی", "#2b2d32", "#1a1c20", "#111216", "#f3f4f6"),
            new Palette("sand", "شنی", "#e6d8be", "#cbb998", "#a99674", "#2b2419"),
            new Palette("navy", "سرمه‌ای", "#1f2e48", "#131d30", "#0b1220", "#eef4ff"),
            new Palette("rust", "آجری", "#8f4736", "#6a3124", "#4b2016", "#fdf2ee")
        };

        static readonly Palette[] Panels = {
            new Palette("olive", "زیتونی", "#54614c", "#424d3b", "#2f3829", "#eef3e8"),
            new Palette("bone", "استخوانی", "#ede7da", "#dcd4c3", "#bdb4a1", "#23201b"),
            new Palette("obsidian", "مشکی", "#1e2025", "#14161a", "#0b0c0f", "#f2f4f8"),
            new Palette("charcoal", "زغالی", "#2e3138", "#202329", "#15171c", "#f1f3f5"),
            new Palette("walnut", "گردویی", "#523c2c", "#3b2a1e", "#271b12", "#f6eee6"),
            new Palette("navy", "سرمه‌ای", "#1b273d", "#121b2b", "#0a101c", "#edf3fc"),
            new Palette("moss", "خزه‌ای", "#2f4032", "#223025", "#162118", "#eaf4ec"),
            new Palette("cream", "کرم", "#f6f0e2", "#e7decb", "#cabfa8", "#26211a")
        };

        static readonly Palette[] Flaps = {
            new Palette("dark", "تیره", "#262930", "#1b1e24", "#0e1014", "#f8fafc"),
            new Palette("ink", "جوهری", "#14161b", "#0c0e12", "#050608", "#f1f5f9"),
            new Palette("cream", "کرم", "#f8f4ea", "#e8e0cf", "#c9bfa8", "#1f1d19"),
            new Palette("olive", "زیتونی", "#333d2e", "#262e22", "#171d14", "#f1f5ec")
        };

        public override string Id { get { return "flipclock"; } }
        public override string Title { get { return "Flip Clock"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(236, 151); } }
        protected override int DefaultRow { get { return 5; } }

        Grid rootGrid;
        Border bodyFrame, panelBox, hourCard, minCard, secCard, clipFoot;
        TextBlock hourTxt, minTxt, secTxt, ampmTxt, brandTxt;
        Image logoImg;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string BodyKey { get { return GadgetAssets.Opt(Opts, "body", "bone"); } }
        string PanelKey { get { return GadgetAssets.Opt(Opts, "panel", "olive"); } }
        string FlapKey { get { return GadgetAssets.Opt(Opts, "flapFace", "dark"); } }
        bool Mode24 { get { return GadgetAssets.Opt(Opts, "h24", "1") != "0"; } }
        bool ShowSec { get { return GadgetAssets.Opt(Opts, "sec", "1") != "0"; } }
        bool ShowLogo { get { return GadgetAssets.Opt(Opts, "logo", "1") != "0"; } }
        int RadVal { get { return GadgetAssets.OptInt(Opts, "radius", 16, 4, 24); } }

        Palette Find(Palette[] list, string k) { foreach (var p in list) if (p.Key == k) return p; return list[0]; }

        public FlipClockWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            rootGrid = new Grid { Width = 236, Height = 151, FlowDirection = FlowDirection.LeftToRight };

            clipFoot = new Border
            {
                Width = 54, Height = 8,
                CornerRadius = new CornerRadius(0, 0, 5, 5),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = GadgetAssets.Grad(GadgetAssets.Hex("#cfd6e0"), GadgetAssets.Hex("#7a8494"), 90)
            };
            rootGrid.Children.Add(clipFoot);

            bodyFrame = new Border
            {
                Margin = new Thickness(4, 3, 4, 8),
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1.5),
                Padding = new Thickness(7),
                Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 4, Opacity = 0.35, Color = Colors.Black }
            };

            var bodyStack = new DockPanel { LastChildFill = true };

            // Bottom brand / real NIM4A logo row
            var footRow = new Grid { Height = 20, Margin = new Thickness(2, 4, 2, 0) };
            logoImg = new Image
            {
                Source = GadgetAssets.Load("FlipClock.gadget", "img/logo.png"),
                Height = 14, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(logoImg, BitmapScalingMode.HighQuality);
            brandTxt = new TextBlock
            {
                Text = GadgetAssets.Opt(Opts, "brand", "NIM4A"),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 9.5, FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            footRow.Children.Add(logoImg);
            footRow.Children.Add(brandTxt);
            DockPanel.SetDock(footRow, Dock.Bottom);
            bodyStack.Children.Add(footRow);

            panelBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 8, 8, 8)
            };

            var flapsRow = new Grid();
            flapsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            flapsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7) });
            flapsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            flapsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            flapsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            hourCard = MakeFlapCard(52, out hourTxt, out ampmTxt);
            Grid.SetColumn(hourCard, 0);
            flapsRow.Children.Add(hourCard);

            TextBlock minIgnore, secIgnore;
            minCard = MakeFlapCard(52, out minTxt, out minIgnore);
            Grid.SetColumn(minCard, 2);
            flapsRow.Children.Add(minCard);

            secCard = MakeFlapCard(24, out secTxt, out secIgnore);
            secCard.Width = 42;
            secCard.Height = 46;
            secCard.VerticalAlignment = VerticalAlignment.Bottom;
            Grid.SetColumn(secCard, 4);
            flapsRow.Children.Add(secCard);

            panelBox.Child = flapsRow;
            bodyStack.Children.Add(panelBox);
            bodyFrame.Child = bodyStack;
            rootGrid.Children.Add(bodyFrame);

            ApplySkin();
            UpdateClock();
            WhileVisible(TimeSpan.FromMilliseconds(250), UpdateClock);
            return rootGrid;
        }

        static Border MakeFlapCard(double fontSize, out TextBlock bigTxt, out TextBlock badge)
        {
            var g = new Grid();
            bigTxt = new TextBlock
            {
                Text = "00",
                FontFamily = new FontFamily("Segoe UI, Impact"),
                FontSize = fontSize,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            g.Children.Add(bigTxt);

            // Split-flap mechanical center hinge + side notches
            g.Children.Add(new Border { Height = 2, VerticalAlignment = VerticalAlignment.Center, Background = GadgetAssets.HexBrush("#000000", 140), IsHitTestVisible = false });
            g.Children.Add(new Border { Width = 3.5, Height = 8, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Background = GadgetAssets.HexBrush("#7a8290"), CornerRadius = new CornerRadius(1), IsHitTestVisible = false });
            g.Children.Add(new Border { Width = 3.5, Height = 8, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Background = GadgetAssets.HexBrush("#7a8290"), CornerRadius = new CornerRadius(1), IsHitTestVisible = false });

            badge = new TextBlock
            {
                Text = "",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 8.5, FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(5, 3, 0, 0)
            };
            g.Children.Add(badge);

            return new Border
            {
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Effect = new DropShadowEffect { BlurRadius = 5, ShadowDepth = 2, Opacity = 0.35, Color = Colors.Black },
                Child = g
            };
        }

        void ApplySkin()
        {
            var b = Find(Bodies, BodyKey);
            var p = Find(Panels, PanelKey);
            var f = Find(Flaps, FlapKey);

            bodyFrame.CornerRadius = new CornerRadius(RadVal);
            bodyFrame.Background = GadgetAssets.Grad(GadgetAssets.Hex(b.BgTop), GadgetAssets.Hex(b.BgBot), 165);
            bodyFrame.BorderBrush = GadgetAssets.HexBrush(b.Rim);
            rootGrid.Opacity = GadgetAssets.OpacityFactor(Opts, 255);

            panelBox.Background = GadgetAssets.Grad(GadgetAssets.Hex(p.BgTop), GadgetAssets.Hex(p.BgBot), 165);
            panelBox.BorderBrush = GadgetAssets.HexBrush(p.Rim);

            var flapBg = GadgetAssets.Grad(GadgetAssets.Hex(f.BgTop), GadgetAssets.Hex(f.BgBot), 180);
            var flapBd = GadgetAssets.HexBrush(f.Rim);
            var flapInk = GadgetAssets.HexBrush(f.Ink);
            foreach (var c in new[] { hourCard, minCard, secCard }) { c.Background = flapBg; c.BorderBrush = flapBd; }
            hourTxt.Foreground = flapInk;
            minTxt.Foreground = flapInk;
            secTxt.Foreground = flapInk;
            ampmTxt.Foreground = flapInk;
            brandTxt.Foreground = GadgetAssets.HexBrush(b.Ink);

            bool hasLogoPng = logoImg.Source != null && ShowLogo;
            logoImg.Visibility = hasLogoPng ? Visibility.Visible : Visibility.Collapsed;
            brandTxt.Visibility = !hasLogoPng ? Visibility.Visible : Visibility.Collapsed;
            secCard.Visibility = ShowSec ? Visibility.Visible : Visibility.Collapsed;
        }

        void UpdateClock()
        {
            DateTime now = DateTime.Now;
            int h = Mode24 ? now.Hour : (now.Hour % 12 == 0 ? 12 : now.Hour % 12);
            hourTxt.Text = h.ToString("00", CultureInfo.InvariantCulture);
            minTxt.Text = now.Minute.ToString("00", CultureInfo.InvariantCulture);
            secTxt.Text = now.Second.ToString("00", CultureInfo.InvariantCulture);
            ampmTxt.Text = Mode24 ? "" : (now.Hour >= 12 ? "PM" : "AM");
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
            if (hourTxt == null || minTxt == null || secTxt == null) return;
            UpdateClock();
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();

            var sB = GadgetAssets.SettingsSection("بدنه ساعت");
            var wpB = new WrapPanel();
            Action rB = null;
            rB = delegate { wpB.Children.Clear(); foreach (var p in Bodies) { var cp = p; wpB.Children.Add(GadgetAssets.SettingsPill(cp.Name, BodyKey == cp.Key, delegate { Opts["body"] = cp.Key; ScheduleSave(); ApplySkin(); rB(); })); } };
            rB(); sB.Children.Add(wpB); root.Children.Add(sB);

            var sP = GadgetAssets.SettingsSection("پنل داخلی");
            var wpP = new WrapPanel();
            Action rP = null;
            rP = delegate { wpP.Children.Clear(); foreach (var p in Panels) { var cp = p; wpP.Children.Add(GadgetAssets.SettingsPill(cp.Name, PanelKey == cp.Key, delegate { Opts["panel"] = cp.Key; ScheduleSave(); ApplySkin(); rP(); })); } };
            rP(); sP.Children.Add(wpP); root.Children.Add(sP);

            var sF = GadgetAssets.SettingsSection("صفحه فلیپ‌ها");
            var wpF = new WrapPanel();
            Action rF = null;
            rF = delegate { wpF.Children.Clear(); foreach (var p in Flaps) { var cp = p; wpF.Children.Add(GadgetAssets.SettingsPill(cp.Name, FlapKey == cp.Key, delegate { Opts["flapFace"] = cp.Key; ScheduleSave(); ApplySkin(); rF(); })); } };
            rF(); sF.Children.Add(wpF); root.Children.Add(sF);

            var cb24 = new CheckBox { Content = "نمایش ۲۴ ساعته", IsChecked = Mode24, Foreground = Brushes.White, Margin = new Thickness(0, 2, 0, 4) };
            cb24.Click += delegate { Opts["h24"] = cb24.IsChecked == true ? "1" : "0"; ScheduleSave(); UpdateClock(); };
            var cbSec = new CheckBox { Content = "نمایش ثانیه‌شمار", IsChecked = ShowSec, Foreground = Brushes.White, Margin = new Thickness(0, 2, 0, 4) };
            cbSec.Click += delegate { Opts["sec"] = cbSec.IsChecked == true ? "1" : "0"; ScheduleSave(); ApplySkin(); };
            var cbLogo = new CheckBox { Content = "نمایش لوگو پایین ساعت", IsChecked = ShowLogo, Foreground = Brushes.White, Margin = new Thickness(0, 2, 0, 8) };
            cbLogo.Click += delegate { Opts["logo"] = cbLogo.IsChecked == true ? "1" : "0"; ScheduleSave(); ApplySkin(); };
            root.Children.Add(cb24); root.Children.Add(cbSec); root.Children.Add(cbLogo);

            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var sl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            sl.ValueChanged += delegate { Opts["opacity"] = ((int)sl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sOp.Children.Add(sl); root.Children.Add(sOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات Flip Clock", 340, 480, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of CyberClock.gadget (272x150):
    /// CRT phosphor terminal clock with 4 themes, scanlines/vignette FX, 24h/sec/date toggles!
    /// </summary>
    public sealed class CyberClockWidget : UtilityWidget
    {
        static readonly string[] ThKeys = { "cyan", "amber", "green", "magenta" };
        static readonly string[] ThNames = { "فیروزه‌ای", "کهربایی", "سبز ترمینال", "ارغوانی" };
        static readonly string[] ThHex = { "#38e8ff", "#fbbf24", "#4ade80", "#f472b6" };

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

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "cyan"); } }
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
            WhileVisible(TimeSpan.FromMilliseconds(250), UpdateClock);
            return crtFrame;
        }

        void ApplySkin()
        {
            int ti = Math.Max(0, Array.IndexOf(ThKeys, ThemeKey));
            Color c = GadgetAssets.Hex(ThHex[ti]);
            var brush = new SolidColorBrush(c);
            crtFrame.CornerRadius = new CornerRadius(RadVal);
            crtFrame.BorderBrush = new SolidColorBrush(Color.FromArgb(165, c.R, c.G, c.B));
            crtFrame.Opacity = GadgetAssets.OpacityFactor(Opts, 245);
            timeTxt.Foreground = brush;
            secTxt.Foreground = new SolidColorBrush(Color.FromArgb(200, c.R, c.G, c.B));
            dateTxt.Foreground = new SolidColorBrush(Color.FromArgb(190, c.R, c.G, c.B));
            tagTxt.Foreground = brush;
            timeTxt.Effect = new DropShadowEffect { Color = c, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.72 };
            scanOverlay.Opacity = FxLevel == 0 ? 0 : FxLevel == 1 ? 0.18 : 0.32;
            secTxt.Visibility = ShowSec ? Visibility.Visible : Visibility.Collapsed;
            dateTxt.Visibility = ShowDate ? Visibility.Visible : Visibility.Collapsed;
        }

        void UpdateClock()
        {
            DateTime now = DateTime.Now;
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

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();
            var sT = GadgetAssets.SettingsSection("رنگ فسفری");
            var wp = new WrapPanel();
            Action rT = null;
            rT = delegate { wp.Children.Clear(); for (int i = 0; i < ThKeys.Length; i++) { string k = ThKeys[i]; wp.Children.Add(GadgetAssets.SettingsPill(ThNames[i], ThemeKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); rT(); })); } };
            rT(); sT.Children.Add(wp); root.Children.Add(sT);

            var cb24 = new CheckBox { Content = "۲۴ ساعته", IsChecked = Mode24, Foreground = Brushes.White, Margin = new Thickness(0, 2, 0, 4) };
            cb24.Click += delegate { Opts["h24"] = cb24.IsChecked == true ? "1" : "0"; ScheduleSave(); UpdateClock(); };
            var cbSec = new CheckBox { Content = "نمایش ثانیه", IsChecked = ShowSec, Foreground = Brushes.White, Margin = new Thickness(0, 2, 0, 4) };
            cbSec.Click += delegate { Opts["sec"] = cbSec.IsChecked == true ? "1" : "0"; ScheduleSave(); ApplySkin(); };
            var cbDt = new CheckBox { Content = "نمایش تاریخ", IsChecked = ShowDate, Foreground = Brushes.White, Margin = new Thickness(0, 2, 0, 8) };
            cbDt.Click += delegate { Opts["date"] = cbDt.IsChecked == true ? "1" : "0"; ScheduleSave(); ApplySkin(); };
            root.Children.Add(cb24); root.Children.Add(cbSec); root.Children.Add(cbDt);

            var sFx = GadgetAssets.SettingsSection("افکت خطوط CRT");
            var wpFx = new WrapPanel();
            string[] fxNames = { "خاموش", "ملایم", "پررنگ" };
            Action rFx = null;
            rFx = delegate { wpFx.Children.Clear(); for (int i = 0; i <= 2; i++) { int ci = i; wpFx.Children.Add(GadgetAssets.SettingsPill(fxNames[i], FxLevel == ci, delegate { Opts["fx"] = ci.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); rFx(); })); } };
            rFx(); sFx.Children.Add(wpFx); root.Children.Add(sFx);

            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var sl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 245, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            sl.ValueChanged += delegate { Opts["opacity"] = ((int)sl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sOp.Children.Add(sl); root.Children.Add(sOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات Cyber Clock", 310, 370, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of DualCalendar.gadget (258x150):
    /// Split card with Shamsi (right half, teal/amber/rose/emerald) and Gregorian (left half, blue/violet/slate/coral),
    /// supporting exact `dark`, `glass`, AND `light` (#f7f4ee -> #eae5dc — Nima's active theme!),
    /// corner radius, opacity, and full Settings window!
    /// </summary>
    public sealed class DualCalendarWidget : UtilityWidget
    {
        static readonly string[] ThKeys = { "light", "dark", "glass" };
        static readonly string[] ThNames = { "روشن (کرم)", "تیره", "شیشه‌ای" };
        static readonly string[] AccSKeys = { "teal", "amber", "rose", "emerald" };
        static readonly string[] AccSHex = { "#0d9488", "#d97706", "#e11d48", "#059669" };
        static readonly string[] AccGKeys = { "blue", "violet", "slate", "coral" };
        static readonly string[] AccGHex = { "#2563eb", "#7c3aed", "#475569", "#ea580c" };

        public override string Id { get { return "dualcalendar"; } }
        public override string Title { get { return "تقویم دوگانه"; } }
        public override string Category { get { return "time"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(258, 150); } }
        protected override int DefaultRow { get { return 7; } }

        Border card, divLine, sBar, gBar;
        TextBlock sTag, sWeek, sDay, sMonth, gTag, gWeek, gDay, gMonth;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "light"); } }
        string AccS { get { return GadgetAssets.Opt(Opts, "accS", "teal"); } }
        string AccG { get { return GadgetAssets.Opt(Opts, "accG", "blue"); } }
        int RadVal { get { return GadgetAssets.OptInt(Opts, "rad", 16, 4, 24); } }

        public DualCalendarWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = 258, Height = 150,
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1),
                FlowDirection = FlowDirection.LeftToRight,
                Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 3, Opacity = 0.24, Color = Colors.Black }
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // LEFT half: Gregorian (LTR)
            var gSide = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6) };
            gTag = new TextBlock { Text = "GREGORIAN", FontFamily = new FontFamily("Segoe UI"), FontSize = 8.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
            gWeek = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 11, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
            gBar = new Border { Width = 28, Height = 3, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(0, 5, 0, 3) };
            gDay = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 42, FontWeight = FontWeights.Bold, LineHeight = 44, HorizontalAlignment = HorizontalAlignment.Center };
            gMonth = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 10.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
            gSide.Children.Add(gTag); gSide.Children.Add(gWeek); gSide.Children.Add(gBar); gSide.Children.Add(gDay); gSide.Children.Add(gMonth);
            Grid.SetColumn(gSide, 0);
            grid.Children.Add(gSide);

            divLine = new Border { Width = 1, Margin = new Thickness(0, 14, 0, 14) };
            Grid.SetColumn(divLine, 1);
            grid.Children.Add(divLine);

            // RIGHT half: Shamsi (RTL)
            var sSide = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6), FlowDirection = FlowDirection.RightToLeft };
            sTag = new TextBlock { Text = "خورشیدی", FontFamily = Theme.Font, FontSize = 9, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
            sWeek = new TextBlock { FontFamily = Theme.Font, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
            sBar = new Border { Width = 28, Height = 3, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(0, 5, 0, 3) };
            sDay = new TextBlock { FontFamily = Theme.Font, FontSize = 42, FontWeight = FontWeights.Bold, LineHeight = 44, HorizontalAlignment = HorizontalAlignment.Center };
            sMonth = new TextBlock { FontFamily = Theme.Font, FontSize = 11, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
            sSide.Children.Add(sTag); sSide.Children.Add(sWeek); sSide.Children.Add(sBar); sSide.Children.Add(sDay); sSide.Children.Add(sMonth);
            Grid.SetColumn(sSide, 2);
            grid.Children.Add(sSide);

            card.Child = grid;
            ApplySkin();
            UpdateDates();
            WhileVisible(TimeSpan.FromSeconds(30), UpdateDates);
            return card;
        }

        void ApplySkin()
        {
            string th = ThemeKey;
            bool isLight = th == "light";
            Color cs = GadgetAssets.Hex(AccSHex[Math.Max(0, Array.IndexOf(AccSKeys, AccS))]);
            Color cg = GadgetAssets.Hex(AccGHex[Math.Max(0, Array.IndexOf(AccGKeys, AccG))]);

            card.CornerRadius = new CornerRadius(RadVal);
            card.Opacity = GadgetAssets.OpacityFactor(Opts, 255);

            if (isLight)
            {
                card.Background = GadgetAssets.Grad(GadgetAssets.Hex("#f7f4ee"), GadgetAssets.Hex("#eae5dc"), 165);
                card.BorderBrush = GadgetAssets.HexBrush("#1c1a16", 34);
                divLine.Background = GadgetAssets.HexBrush("#1c1a16", 28);
            }
            else if (th == "glass")
            {
                card.Background = GadgetAssets.Grad(Color.FromArgb(160, 22, 30, 44), Color.FromArgb(132, 12, 18, 28), 165);
                card.BorderBrush = GadgetAssets.HexBrush("#ffffff", 56);
                divLine.Background = GadgetAssets.HexBrush("#ffffff", 34);
            }
            else
            {
                card.Background = GadgetAssets.Grad(GadgetAssets.Hex("#19202e"), GadgetAssets.Hex("#101520"), 165);
                card.BorderBrush = GadgetAssets.HexBrush("#ffffff", 30);
                divLine.Background = GadgetAssets.HexBrush("#ffffff", 26);
            }

            var ink = GadgetAssets.HexBrush(isLight ? "#16181d" : "#f8fafc");
            var muted = GadgetAssets.HexBrush(isLight ? "#525866" : "#9aa6b8");

            sBar.Background = new SolidColorBrush(cs);
            gBar.Background = new SolidColorBrush(cg);
            sTag.Foreground = new SolidColorBrush(cs);
            gTag.Foreground = new SolidColorBrush(cg);
            sDay.Foreground = ink; gDay.Foreground = ink;
            sWeek.Foreground = muted; gWeek.Foreground = muted;
            sMonth.Foreground = muted; gMonth.Foreground = muted;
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

            var sS = GadgetAssets.SettingsSection("رنگ بخش خورشیدی");
            var wpS = new WrapPanel();
            Action rS = null;
            rS = delegate
            {
                wpS.Children.Clear();
                for (int i = 0; i < AccSKeys.Length; i++)
                {
                    string k = AccSKeys[i];
                    var b = new Button { Width = 26, Height = 26, Margin = new Thickness(0, 0, 6, 6), Background = GadgetAssets.HexBrush(AccSHex[i]), BorderBrush = AccS == k ? Brushes.White : Brushes.Gray, BorderThickness = new Thickness(AccS == k ? 2.5 : 1), Cursor = Cursors.Hand };
                    b.Click += delegate { Opts["accS"] = k; ScheduleSave(); ApplySkin(); rS(); };
                    wpS.Children.Add(b);
                }
            };
            rS(); sS.Children.Add(wpS); root.Children.Add(sS);

            var sG = GadgetAssets.SettingsSection("رنگ بخش میلادی");
            var wpG = new WrapPanel();
            Action rG = null;
            rG = delegate
            {
                wpG.Children.Clear();
                for (int i = 0; i < AccGKeys.Length; i++)
                {
                    string k = AccGKeys[i];
                    var b = new Button { Width = 26, Height = 26, Margin = new Thickness(0, 0, 6, 6), Background = GadgetAssets.HexBrush(AccGHex[i]), BorderBrush = AccG == k ? Brushes.White : Brushes.Gray, BorderThickness = new Thickness(AccG == k ? 2.5 : 1), Cursor = Cursors.Hand };
                    b.Click += delegate { Opts["accG"] = k; ScheduleSave(); ApplySkin(); rG(); };
                    wpG.Children.Add(b);
                }
            };
            rG(); sG.Children.Add(wpG); root.Children.Add(sG);

            var sOp = GadgetAssets.SettingsSection("گردی گوشه و شفافیت");
            var slR = new Slider { Minimum = 4, Maximum = 24, Value = RadVal, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 6) };
            slR.ValueChanged += delegate { Opts["rad"] = ((int)slR.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            var slO = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            slO.ValueChanged += delegate { Opts["opacity"] = ((int)slO.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sOp.Children.Add(slR); sOp.Children.Add(slO); root.Children.Add(sOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات تقویم دوگانه", 320, 410, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }
}
