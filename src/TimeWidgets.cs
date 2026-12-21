using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace NiHubNative
{
    public abstract class TimeWidget : NativeWidget
    {
        protected TimeWidget(NativeStore store) : base(store) { }
        protected override bool OwnSurface { get { return true; } }
        protected override bool InitiallyVisible { get { return false; } }
        public override string Category { get { return "time"; } }

        protected string Option(string key, string fallback)
        {
            string value;
            return Store.Data.OptionsFor(Id).TryGetValue(key, out value) && !String.IsNullOrEmpty(value) ? value : fallback;
        }

        protected void SetOption(string key, string value)
        {
            Store.Data.OptionsFor(Id)[key] = value;
            ScheduleSave();
        }

        protected static Color C(string value)
        {
            return (Color)ColorConverter.ConvertFromString(value);
        }

        protected static SolidColorBrush B(string value)
        {
            var brush = new SolidColorBrush(C(value));
            brush.Freeze();
            return brush;
        }

        protected static SolidColorBrush B(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        protected static LinearGradientBrush Gradient(string first, string last)
        {
            var brush = new LinearGradientBrush(C(first), C(last), 90);
            brush.Freeze();
            return brush;
        }

        protected static LinearGradientBrush Gradient(Color first, Color last)
        {
            var brush = new LinearGradientBrush(first, last, 90);
            brush.Freeze();
            return brush;
        }

        protected static TextBlock Text(string value, double size, Brush color, bool bold)
        {
            var t = Theme.Label(value, size, color, bold);
            t.TextAlignment = TextAlignment.Center;
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }

        protected static void Place(Canvas canvas, FrameworkElement element, double x, double y)
        {
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);
            canvas.Children.Add(element);
        }

        protected Window CreateSettingsWindow(string title, double width, double height, UIElement content)
        {
            return new Window
            {
                Title = title,
                Width = width,
                Height = height,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize,
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = Theme.Font,
                Background = B("#12151E"),
                Foreground = Theme.Text,
                Content = new Border { Padding = new Thickness(16), Child = content }
            };
        }

        protected static Button SwatchButton(Color fill, string tooltip, bool selected, Action click)
        {
            var btn = new Button
            {
                Width = 28, Height = 28,
                Background = B(fill),
                BorderBrush = selected ? Brushes.White : B("#55FFFFFF"),
                BorderThickness = new Thickness(selected ? 2.5 : 1),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
            btn.Click += delegate { click(); };
            return btn;
        }
    }

    public sealed class AnalogClockWidget : TimeWidget
    {
        public override string Id { get { return "analogclock"; } }
        public override string Title { get { return "ساعت آنالوگ"; } }
        protected override Size BaseSize { get { return new Size(170, 170); } }
        protected override int DefaultRow { get { return 6; } }
        readonly RotateTransform hour = new RotateTransform(0, 85, 85);
        readonly RotateTransform minute = new RotateTransform(0, 85, 85);
        TextBlock day;
        public AnalogClockWidget(NativeStore store) : base(store) { }

        static Point Polar(double radius, double angle)
        {
            double a = (angle - 90) * Math.PI / 180;
            return new Point(85 + radius * Math.Cos(a), 85 + radius * Math.Sin(a));
        }

        static void Circle(Canvas canvas, double radius, Brush fill, Brush stroke, double thickness)
        {
            var e = new Ellipse { Width = radius * 2, Height = radius * 2, Fill = fill, Stroke = stroke, StrokeThickness = thickness };
            Place(canvas, e, 85 - radius, 85 - radius);
        }

        static TextBlock CenterText(Canvas canvas, string value, Point point, double size, Brush color, bool bold)
        {
            var t = Text(value, size, color, bold);
            t.Width = 36;
            t.Height = size * 1.65;
            t.LineHeight = size * 1.35;
            t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            Place(canvas, t, point.X - 18, point.Y - t.Height / 2);
            return t;
        }

        static void Hand(Canvas canvas, string geometry, Brush brush, RotateTransform rotation)
        {
            var hand = new Path { Data = Geometry.Parse(geometry), Fill = brush, RenderTransform = rotation };
            canvas.Children.Add(hand);
        }

        protected override UIElement BuildContent()
        {
            var face = new Canvas { Width = 170, Height = 170, FlowDirection = FlowDirection.LeftToRight };
            var steel = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(.85, 1) };
            steel.GradientStops.Add(new GradientStop(C("#FFFFFF"), 0));
            steel.GradientStops.Add(new GradientStop(C("#C8CCD2"), .36));
            steel.GradientStops.Add(new GradientStop(C("#F2F4F7"), .62));
            steel.GradientStops.Add(new GradientStop(C("#9AA1AB"), 1));
            Circle(face, 84, steel, B("#B3BAC3"), .7);
            Circle(face, 75.5, B("#87919C"), B("#66707D"), .8);
            var dial = new RadialGradientBrush { Center = new Point(.42, .34), GradientOrigin = new Point(.42, .34), RadiusX = .82, RadiusY = .82 };
            dial.GradientStops.Add(new GradientStop(Colors.White, 0));
            dial.GradientStops.Add(new GradientStop(C("#F6F8FA"), .72));
            dial.GradientStops.Add(new GradientStop(C("#E6EAF0"), 1));
            Circle(face, 74.5, dial, B("#ADB5BF"), .6);
            var navy = B("#1B3A6B");
            var minor = B("#738399");
            for (int i = 0; i < 60; i++)
            {
                bool major = i % 5 == 0;
                Point a = Polar(major ? 65.6 : 69.4, i * 6);
                Point b = Polar(73.5, i * 6);
                face.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, Stroke = major ? navy : minor, StrokeThickness = major ? 1.9 : .9 });
                if (major) CenterText(face, (i == 0 ? 60 : i).ToString(CultureInfo.InvariantCulture), Polar(63.4, i * 6), 6.4, minor, false);
            }
            for (int i = 1; i <= 12; i++) CenterText(face, i.ToString(CultureInfo.InvariantCulture), Polar(53.5, i * 30), 14.5, navy, true);
            var brand = CenterText(face, "NIM4A", new Point(85, 47.5), 7.2, B("#0B0B0B"), true);
            brand.FontFamily = new FontFamily("Bahnschrift, Segoe UI");
            Place(face, new Border { Width = 22.2, Height = 22.2, CornerRadius = new CornerRadius(8), Background = Gradient("#AEB7C2", "#F8FAFC"), BorderBrush = B("#AFB8C2"), BorderThickness = new Thickness(1) }, 73.9, 102.5);
            Place(face, new Border { Width = 19.6, Height = 19.6, CornerRadius = new CornerRadius(7.8), Background = Gradient("#DAE0E7", "#FFFFFF") }, 75.2, 103.8);
            day = CenterText(face, "", new Point(85, 114), 10, B("#0B0B0B"), true);
            Hand(face, "M85,48.5 L89.3,58.5 L88.5,97 L81.5,97 L80.7,58.5 Z", navy, hour);
            Hand(face, "M85,52.2 L87.2,59.8 L86.8,95 L83.2,95 L82.8,59.8 Z", B("#738CAE"), hour);
            Hand(face, "M85,29.5 L88.7,41 L88.1,99 L81.9,99 L81.3,41 Z", navy, minute);
            Hand(face, "M85,33.4 L86.8,43 L86.5,97 L83.5,97 L83.2,43 Z", B("#738CAE"), minute);
            Circle(face, 3.4, navy, null, 0);
            Circle(face, 1.2, Brushes.White, null, 0);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(15), Refresh);
            return face;
        }

        void Refresh()
        {
            DateTime d = DateTime.Now;
            minute.Angle = (d.Minute + d.Second / 60.0) * 6;
            hour.Angle = (d.Hour % 12 + d.Minute / 60.0 + d.Second / 3600.0) * 30;
            day.Text = d.Day.ToString(CultureInfo.InvariantCulture);
        }
    }

    public sealed class FlipClockWidget : TimeWidget
    {
        static readonly string[] BodyKeys = { "cream", "ivory", "graphite", "bone" };
        static readonly string[] BodyNames = { "کرم", "عاجی", "زغالی", "استخوانی" };
        static readonly string[,] BodyColors = {
            { "#FBF7EE", "#F7F2E7", "#DED3BD", "#B6A98E", "#655943" },
            { "#FDFBF5", "#FBF8F0", "#DED6C6", "#BEB4A0", "#5C5446" },
            { "#524F48", "#4A4741", "#2B2925", "#1F1D1A", "#CFC7B8" },
            { "#F4EFE4", "#EFE9DD", "#CDC2A8", "#A89C82", "#5A5242" }
        };

        static readonly string[] PanelKeys = { "sage", "olive", "slate", "charcoal", "teal" };
        static readonly string[] PanelNames = { "مریمی", "زیتونی", "سنگی", "زغالی", "آبی‌سبز" };
        static readonly string[,] PanelColors = {
            { "#A6B39B", "#84947A", "#242921" },
            { "#9AA183", "#767F60", "#22261C" },
            { "#9AA3A8", "#71797F", "#1F2428" },
            { "#3F4550", "#2A2F36", "#DCE2EA" },
            { "#8FA9A4", "#6A8480", "#1E2726" }
        };

        static readonly string[] Segments = { "abcdef", "bc", "abdeg", "abcdg", "bcfg", "acdfg", "acdefg", "abc", "abcdefg", "abcdfg" };
        static readonly double[,] Geometry7 = { { 16, 6, 84, 30 }, { 76, 12, 96, 96 }, { 76, 104, 96, 188 }, { 16, 170, 84, 194 }, { 4, 104, 24, 188 }, { 4, 12, 24, 96 }, { 16, 88, 84, 112 } };

        public override string Id { get { return "flipclock"; } }
        public override string Title { get { return "Flip Clock"; } }
        public override bool HasSettings { get { return true; } }
        protected override Size BaseSize { get { return new Size(236, 151); } }
        protected override int DefaultRow { get { return 7; } }

        readonly Grid[] digitHosts = new Grid[4];
        Border outerBack, outerFront, innerPanel, lampGlow;
        TextBlock badge, am, pm, colon, brand;
        string last = "";
        Window settingsWin;

        public FlipClockWidget(NativeStore store) : base(store) { }

        public void ApplyPalette(string bodyKey, string panelKey)
        {
            if (!String.IsNullOrEmpty(bodyKey)) SetOption("body", bodyKey);
            if (!String.IsNullOrEmpty(panelKey)) SetOption("panel", panelKey);
            ApplySkin();
            Refresh();
        }

        protected override void PopulateContextMenu(ContextMenu menu)
        {
            var bodyMenu = new MenuItem { Header = "رنگ بدنه" };
            for (int i = 0; i < BodyKeys.Length; i++)
            {
                string key = BodyKeys[i];
                bodyMenu.Items.Add(MenuOption(BodyNames[i], delegate { ApplyPalette(key, null); }));
            }
            menu.Items.Add(bodyMenu);

            var panelMenu = new MenuItem { Header = "رنگ صفحه" };
            for (int i = 0; i < PanelKeys.Length; i++)
            {
                string key = PanelKeys[i];
                panelMenu.Items.Add(MenuOption(PanelNames[i], delegate { ApplyPalette(null, key); }));
            }
            menu.Items.Add(panelMenu);

            menu.Items.Add(MenuOption("قالب ۲۴ / ۱۲ ساعته", delegate { SetOption("h24", Option("h24", "1") == "1" ? "0" : "1"); last = ""; Refresh(); }));
            menu.Items.Add(MenuOption("چراغ شب", delegate { SetOption("lamp", Option("lamp", "1") == "1" ? "0" : "1"); ApplySkin(); }));
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var stack = new StackPanel();
            stack.Children.Add(Theme.Label("رنگ بدنه", 12, Theme.Muted, true));
            var bodyRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 10) };
            Action rebuildBody = null;
            Action rebuildPanel = null;
            rebuildBody = delegate
            {
                bodyRow.Children.Clear();
                string cur = Option("body", "cream");
                for (int i = 0; i < BodyKeys.Length; i++)
                {
                    int idx = i;
                    bodyRow.Children.Add(SwatchButton(C(BodyColors[idx, 1]), BodyNames[idx], cur == BodyKeys[idx], delegate
                    {
                        ApplyPalette(BodyKeys[idx], null);
                        rebuildBody();
                    }));
                }
            };
            rebuildBody();
            stack.Children.Add(bodyRow);

            stack.Children.Add(Theme.Label("رنگ صفحه", 12, Theme.Muted, true));
            var panelRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 12) };
            rebuildPanel = delegate
            {
                panelRow.Children.Clear();
                string cur = Option("panel", "sage");
                for (int i = 0; i < PanelKeys.Length; i++)
                {
                    int idx = i;
                    panelRow.Children.Add(SwatchButton(C(PanelColors[idx, 0]), PanelNames[idx], cur == PanelKeys[idx], delegate
                    {
                        ApplyPalette(null, PanelKeys[idx]);
                        rebuildPanel();
                    }));
                }
            };
            rebuildPanel();
            stack.Children.Add(panelRow);

            var h24 = new CheckBox { Content = "نمایش ۲۴ ساعته", IsChecked = Option("h24", "1") == "1", Foreground = Theme.Text, Margin = new Thickness(0, 0, 0, 8) };
            h24.Click += delegate { SetOption("h24", h24.IsChecked == true ? "1" : "0"); last = ""; Refresh(); };
            stack.Children.Add(h24);

            var secs = new CheckBox { Content = "نمایش ثانیه در پایین", IsChecked = Option("secs", "0") == "1", Foreground = Theme.Text, Margin = new Thickness(0, 0, 0, 8) };
            secs.Click += delegate { SetOption("secs", secs.IsChecked == true ? "1" : "0"); Refresh(); };
            stack.Children.Add(secs);

            var lamp = new CheckBox { Content = "نور گرم چراغ شب", IsChecked = Option("lamp", "1") == "1", Foreground = Theme.Text };
            lamp.Click += delegate { SetOption("lamp", lamp.IsChecked == true ? "1" : "0"); ApplySkin(); };
            stack.Children.Add(lamp);

            settingsWin = CreateSettingsWindow("تنظیمات Flip Clock", 280, 300, stack);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }

        protected override UIElement BuildContent()
        {
            var canvas = new Canvas { Width = 236, Height = 151, FlowDirection = FlowDirection.LeftToRight };
            outerBack = new Border { Width = 204, Height = 116, CornerRadius = new CornerRadius(12) };
            Place(canvas, outerBack, 14, 5);
            outerFront = new Border { Width = 219, Height = 130, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1) };
            Place(canvas, outerFront, 5, 12);
            for (int i = 0; i < 3; i++)
                Place(canvas, new Border { Width = i == 2 ? 27 : 14, Height = 5, CornerRadius = new CornerRadius(2), Background = Gradient("#FFFAEF", "#D9CDB4"), BorderThickness = new Thickness(.5), BorderBrush = B("#AC9D84") }, 39 + i * 19, 8);
            Place(canvas, new Ellipse { Width = 22, Height = 22, Fill = Gradient("#6B5A49", "#241B16"), Stroke = B("#241B16"), StrokeThickness = 1 }, 212, 68);
            Place(canvas, new Ellipse { Width = 15, Height = 15, Fill = B("#493829"), Stroke = B("#77614D"), StrokeThickness = 1 }, 215.5, 71.5);
            badge = Text("NIM4A", 8, B("#655943"), true);
            Place(canvas, badge, 23, 17);
            innerPanel = new Border { Width = 190, Height = 92, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(2), BorderBrush = B("#C9CED2") };
            Place(canvas, innerPanel, 19, 33);

            lampGlow = new Border
            {
                Width = 186, Height = 88, CornerRadius = new CornerRadius(4),
                IsHitTestVisible = false,
                Background = new RadialGradientBrush(C("#28FFDF9A"), C("#00FFDF9A")) { Center = new Point(0.5, 0.15), GradientOrigin = new Point(0.5, 0.1), RadiusX = 0.75, RadiusY = 0.7 }
            };
            Place(canvas, lampGlow, 21, 35);

            am = Text("AM", 7.5, B("#242921"), true);
            pm = Text("PM", 7.5, B("#242921"), true);
            Place(canvas, am, 28, 34);
            Place(canvas, pm, 46, 34);

            for (int i = 0; i < 4; i++)
            {
                double x = 27 + i * 42 + (i >= 2 ? 7 : 0);
                var host = new Grid { Width = 39, Height = 63, ClipToBounds = true };
                digitHosts[i] = host;
                Place(canvas, new Border { Width = 41, Height = 65, Background = B("#0E0D0B"), CornerRadius = new CornerRadius(3), Child = host, Padding = new Thickness(1) }, x - 1, 46);
            }
            colon = Text(":", 21, B("#2B2B2B"), true);
            Place(canvas, colon, 108, 61);
            brand = Text("mocur", 8, B("#262C22"), true);
            Place(canvas, brand, 92, 111);

            ApplySkin();
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(1), Refresh);
            return canvas;
        }

        void ApplySkin()
        {
            int bi = Array.IndexOf(BodyKeys, Option("body", "cream"));
            if (bi < 0) bi = 0;
            int pi = Array.IndexOf(PanelKeys, Option("panel", "sage"));
            if (pi < 0) pi = 0;

            outerBack.Background = Gradient(BodyColors[bi, 0], BodyColors[bi, 2]);
            outerFront.Background = Gradient(BodyColors[bi, 1], BodyColors[bi, 2]);
            outerFront.BorderBrush = B(BodyColors[bi, 3]);
            badge.Foreground = B(BodyColors[bi, 4]);

            innerPanel.Background = Gradient(PanelColors[pi, 0], PanelColors[pi, 1]);
            Brush panelInk = B(PanelColors[pi, 2]);
            am.Foreground = panelInk;
            pm.Foreground = panelInk;
            colon.Foreground = panelInk;
            brand.Foreground = panelInk;
            lampGlow.Visibility = Option("lamp", "1") == "1" ? Visibility.Visible : Visibility.Collapsed;
        }

        static Canvas BuildDigitFace(int value, bool upperOnly, bool lowerOnly)
        {
            var face = new Canvas
            {
                Width = 39, Height = 63,
                Background = upperOnly ? Gradient("#FAF4E2", "#F2EBD6") : Gradient("#EFE7D0", "#E7DEC3")
            };
            if (upperOnly) face.Clip = new RectangleGeometry(new Rect(0, 0, 39, 31.5));
            else if (lowerOnly) face.Clip = new RectangleGeometry(new Rect(0, 31.5, 39, 31.5));

            string active = Segments[Math.Max(0, Math.Min(9, value))];
            for (int i = 0; i < 7; i++)
            {
                if (active.IndexOf((char)('a' + i)) < 0) continue;
                double x = Geometry7[i, 0] * .39, y = Geometry7[i, 1] * .315;
                var seg = new Rectangle
                {
                    Width = (Geometry7[i, 2] - Geometry7[i, 0]) * .39,
                    Height = (Geometry7[i, 3] - Geometry7[i, 1]) * .315,
                    RadiusX = 2.2, RadiusY = 2.2,
                    Fill = B("#23231F")
                };
                Place(face, seg, x, y);
            }
            return face;
        }

        static UIElement BuildHingeSeam()
        {
            var seam = new Canvas { Width = 39, Height = 63, IsHitTestVisible = false };
            Place(seam, new Border { Width = 39, Height = 2, Background = Gradient("#88000000", "#55FFFFFF") }, 0, 30.5);
            Place(seam, new Border { Width = 3, Height = 6, Background = B("#3B372E"), CornerRadius = new CornerRadius(1) }, 0.5, 28.5);
            Place(seam, new Border { Width = 3, Height = 6, Background = B("#3B372E"), CornerRadius = new CornerRadius(1) }, 35.5, 28.5);
            return seam;
        }

        public void PaintDigit(int index, int oldValue, int newValue, bool animate)
        {
            if (index < 0 || index >= digitHosts.Length || digitHosts[index] == null) return;
            Grid host = digitHosts[index];
            host.Children.Clear();

            if (!animate || !SystemParameters.ClientAreaAnimation || oldValue < 0 || oldValue == newValue)
            {
                host.Children.Add(BuildDigitFace(newValue, true, false));
                host.Children.Add(BuildDigitFace(newValue, false, true));
                host.Children.Add(BuildHingeSeam());
                return;
            }

            // Static background layers: new top (revealed as top flap falls) + old bottom (covered by bottom flap).
            host.Children.Add(BuildDigitFace(newValue, true, false));
            host.Children.Add(BuildDigitFace(oldValue, false, true));

            // Dynamic top flap: old digit upper half folding downward around Y=31.5 (Origin=0.5).
            var topFlap = BuildDigitFace(oldValue, true, false);
            var topShadow = new Rectangle { Width = 39, Height = 31.5, Fill = Brushes.Black, Opacity = 0 };
            Place(topFlap, topShadow, 0, 0);
            var topScale = new ScaleTransform(1, 1);
            topFlap.RenderTransformOrigin = new Point(0.5, 0.5);
            topFlap.RenderTransform = topScale;
            host.Children.Add(topFlap);

            // Dynamic bottom flap: new digit lower half unfolding from Y=31.5 downward.
            var botFlap = BuildDigitFace(newValue, false, true);
            var botScale = new ScaleTransform(1, 0);
            botFlap.RenderTransformOrigin = new Point(0.5, 0.5);
            botFlap.RenderTransform = botScale;
            host.Children.Add(botFlap);

            host.Children.Add(BuildHingeSeam());

            var topFold = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(135))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            var topDarken = new DoubleAnimation(0.0, 0.35, TimeSpan.FromMilliseconds(135));
            var botUnfold = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(165))
            {
                BeginTime = TimeSpan.FromMilliseconds(135),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            botUnfold.Completed += delegate
            {
                // Settle back to static 2-half stack to release animated layers cleanly.
                host.Children.Clear();
                host.Children.Add(BuildDigitFace(newValue, true, false));
                host.Children.Add(BuildDigitFace(newValue, false, true));
                host.Children.Add(BuildHingeSeam());
            };
            topScale.BeginAnimation(ScaleTransform.ScaleYProperty, topFold);
            topShadow.BeginAnimation(UIElement.OpacityProperty, topDarken);
            botScale.BeginAnimation(ScaleTransform.ScaleYProperty, botUnfold);
        }

        void Refresh()
        {
            DateTime now = DateTime.Now;
            string stamp = now.ToString(Option("h24", "1") == "1" ? "HHmm" : "hhmm", CultureInfo.InvariantCulture);
            if (stamp != last)
            {
                for (int i = 0; i < 4; i++)
                {
                    int nextVal = stamp[i] - '0';
                    int prevVal = last.Length == 4 ? last[i] - '0' : -1;
                    if (prevVal != nextVal) PaintDigit(i, prevVal, nextVal, last.Length == 4);
                }
                last = stamp;
            }
            am.Opacity = now.Hour < 12 ? 1 : .32;
            pm.Opacity = now.Hour >= 12 ? 1 : .32;
            brand.Text = (Option("brand", "1") == "1" ? "mocur" : "") + (Option("secs", "0") == "1" ? " · " + now.ToString("ss", CultureInfo.InvariantCulture) : "");
        }
    }

    public sealed class CyberClockWidget : TimeWidget
    {
        static readonly string[] BgNames = { "نیمه‌شب", "تهی", "سرمه‌ای", "کربنی", "بادمجانی" };
        static readonly byte[,] BgRgb = {
            { 11, 11, 18 },
            { 5, 5, 10 },
            { 8, 16, 32 },
            { 17, 17, 21 },
            { 19, 10, 31 }
        };

        static readonly string[] AccKeys = { "cyan", "magenta", "lime", "amber", "violet", "red" };
        static readonly string[] AccNames = { "فیروزه‌ای", "سرخابی", "لیمویی", "کهربایی", "بنفش", "قرمز" };
        static readonly byte[,] AccRgb = {
            { 34, 225, 255 },
            { 255, 59, 212 },
            { 185, 255, 59 },
            { 255, 176, 32 },
            { 139, 92, 255 },
            { 255, 77, 94 }
        };

        public override string Id { get { return "cyberclock"; } }
        public override string Title { get { return "Cyber Clock"; } }
        public override bool HasSettings { get { return true; } }
        protected override Size BaseSize { get { return new Size(200, 112); } }
        protected override int DefaultRow { get { return 8; } }

        Border shell;
        Ellipse dot;
        TextBlock tag, time, seconds, date, mode;
        readonly Line[] gridLines = new Line[14];
        Window settingsWin;

        public CyberClockWidget(NativeStore store) : base(store) { }

        public void ApplyTheme(string bgIndex, string accentKey)
        {
            if (!String.IsNullOrEmpty(bgIndex)) SetOption("bg", bgIndex);
            if (!String.IsNullOrEmpty(accentKey)) SetOption("accent", accentKey);
            ApplySkin();
            Refresh();
        }

        protected override void PopulateContextMenu(ContextMenu menu)
        {
            var bgMenu = new MenuItem { Header = "پس‌زمینه" };
            for (int i = 0; i < BgNames.Length; i++)
            {
                string key = i.ToString(CultureInfo.InvariantCulture);
                bgMenu.Items.Add(MenuOption(BgNames[i], delegate { ApplyTheme(key, null); }));
            }
            menu.Items.Add(bgMenu);

            var accMenu = new MenuItem { Header = "رنگ نئون" };
            for (int i = 0; i < AccKeys.Length; i++)
            {
                string key = AccKeys[i];
                accMenu.Items.Add(MenuOption(AccNames[i], delegate { ApplyTheme(null, key); }));
            }
            menu.Items.Add(accMenu);

            menu.Items.Add(MenuOption("قالب ۲۴ / ۱۲ ساعته", delegate { SetOption("h24", Option("h24", "1") == "1" ? "0" : "1"); Refresh(); }));
            menu.Items.Add(MenuOption("نمایش ثانیه", delegate { SetOption("secs", Option("secs", "1") == "1" ? "0" : "1"); Refresh(); }));
            menu.Items.Add(MenuOption("نمایش تاریخ شمسی", delegate { SetOption("date", Option("date", "1") == "1" ? "0" : "1"); Refresh(); }));
            menu.Items.Add(MenuOption("درخشش نئون", delegate { SetOption("glow", Option("glow", "1") == "1" ? "0" : "1"); ApplySkin(); }));
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var stack = new StackPanel();
            stack.Children.Add(Theme.Label("پالت پس‌زمینه", 12, Theme.Muted, true));
            var bgRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 10) };
            Action rebuildBg = null;
            Action rebuildAcc = null;
            rebuildBg = delegate
            {
                bgRow.Children.Clear();
                string cur = Option("bg", "0");
                for (int i = 0; i < BgNames.Length; i++)
                {
                    string key = i.ToString(CultureInfo.InvariantCulture);
                    Color preview = Color.FromRgb((byte)Math.Min(255, BgRgb[i, 0] * 3), (byte)Math.Min(255, BgRgb[i, 1] * 3), (byte)Math.Min(255, BgRgb[i, 2] * 3));
                    bgRow.Children.Add(SwatchButton(preview, BgNames[i], cur == key, delegate
                    {
                        ApplyTheme(key, null);
                        rebuildBg();
                    }));
                }
            };
            rebuildBg();
            stack.Children.Add(bgRow);

            stack.Children.Add(Theme.Label("رنگ نئون", 12, Theme.Muted, true));
            var accRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 12) };
            rebuildAcc = delegate
            {
                accRow.Children.Clear();
                string cur = Option("accent", "cyan");
                for (int i = 0; i < AccKeys.Length; i++)
                {
                    string key = AccKeys[i];
                    Color col = Color.FromRgb(AccRgb[i, 0], AccRgb[i, 1], AccRgb[i, 2]);
                    accRow.Children.Add(SwatchButton(col, AccNames[i], cur == key, delegate
                    {
                        ApplyTheme(null, key);
                        rebuildAcc();
                    }));
                }
            };
            rebuildAcc();
            stack.Children.Add(accRow);

            var h24 = new CheckBox { Content = "نمایش ۲۴ ساعته", IsChecked = Option("h24", "1") == "1", Foreground = Theme.Text, Margin = new Thickness(0, 0, 0, 7) };
            h24.Click += delegate { SetOption("h24", h24.IsChecked == true ? "1" : "0"); Refresh(); };
            stack.Children.Add(h24);

            var secs = new CheckBox { Content = "نمایش ثانیه", IsChecked = Option("secs", "1") == "1", Foreground = Theme.Text, Margin = new Thickness(0, 0, 0, 7) };
            secs.Click += delegate { SetOption("secs", secs.IsChecked == true ? "1" : "0"); Refresh(); };
            stack.Children.Add(secs);

            var dateCb = new CheckBox { Content = "نمایش تاریخ شمسی", IsChecked = Option("date", "1") == "1", Foreground = Theme.Text, Margin = new Thickness(0, 0, 0, 7) };
            dateCb.Click += delegate { SetOption("date", dateCb.IsChecked == true ? "1" : "0"); Refresh(); };
            stack.Children.Add(dateCb);

            var glowCb = new CheckBox { Content = "درخشش نئون", IsChecked = Option("glow", "1") == "1", Foreground = Theme.Text };
            glowCb.Click += delegate { SetOption("glow", glowCb.IsChecked == true ? "1" : "0"); ApplySkin(); };
            stack.Children.Add(glowCb);

            settingsWin = CreateSettingsWindow("تنظیمات Cyber Clock", 290, 326, stack);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }

        static Color Shade(byte r, byte g, byte b, double k, Color acc, double ka, byte alpha)
        {
            double rr = r * k + (acc.R - r * k) * ka;
            double gg = g * k + (acc.G - g * k) * ka;
            double bb = b * k + (acc.B - b * k) * ka;
            return Color.FromArgb(alpha,
                (byte)Math.Max(0, Math.Min(255, Math.Round(rr))),
                (byte)Math.Max(0, Math.Min(255, Math.Round(gg))),
                (byte)Math.Max(0, Math.Min(255, Math.Round(bb))));
        }

        protected override UIElement BuildContent()
        {
            var canvas = new Canvas { Width = 200, Height = 112, FlowDirection = FlowDirection.LeftToRight, ClipToBounds = true };
            shell = new Border { Width = 200, Height = 112, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14) };
            Place(canvas, shell, 0, 0);
            int idx = 0;
            for (int i = 0; i < 9; i++)
            {
                var ln = new Line { X1 = 100 + (i - 4) * 12, Y1 = 76, X2 = 100 + (i - 4) * 24, Y2 = 106, StrokeThickness = .65 };
                gridLines[idx++] = ln;
                canvas.Children.Add(ln);
            }
            for (int i = 0; i < 5; i++)
            {
                var ln = new Line { X1 = 9, Y1 = 78 + i * 6, X2 = 191, Y2 = 78 + i * 6, StrokeThickness = .55 };
                gridLines[idx++] = ln;
                canvas.Children.Add(ln);
            }
            dot = new Ellipse { Width = 5, Height = 5 };
            Place(canvas, dot, 13, 16);
            tag = Text("SYS·TIME", 10, Brushes.White, true);
            tag.FontFamily = new FontFamily("Consolas");
            Place(canvas, tag, 23, 10);
            mode = Text("24H", 10, Brushes.White, true);
            mode.FontFamily = new FontFamily("Consolas");
            Place(canvas, mode, 143, 10);
            time = Text("", 39, Brushes.White, true);
            time.FontFamily = new FontFamily("Consolas");
            Place(canvas, time, 21, 29);
            seconds = Text("", 20, Brushes.White, true);
            seconds.FontFamily = new FontFamily("Consolas");
            Place(canvas, seconds, 133, 47);
            date = Text("", 11, Brushes.White, false);
            date.FlowDirection = FlowDirection.RightToLeft;
            date.Width = 180;
            Place(canvas, date, 10, 83);
            for (int i = 0; i < 32; i++)
                canvas.Children.Add(new Line { X1 = 11, X2 = 189, Y1 = 9 + i * 3, Y2 = 9 + i * 3, Stroke = B("#09FFFFFF"), StrokeThickness = .55, IsHitTestVisible = false });

            ApplySkin();
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(1), Refresh);
            return canvas;
        }

        void ApplySkin()
        {
            int bgIdx;
            if (!Int32.TryParse(Option("bg", "0"), out bgIdx) || bgIdx < 0 || bgIdx >= BgNames.Length) bgIdx = 0;
            int accIdx = Array.IndexOf(AccKeys, Option("accent", "cyan"));
            if (accIdx < 0) accIdx = 0;
            bool glow = Option("glow", "1") == "1";

            Color acc = Color.FromRgb(AccRgb[accIdx, 0], AccRgb[accIdx, 1], AccRgb[accIdx, 2]);
            Color bgTop = Shade(BgRgb[bgIdx, 0], BgRgb[bgIdx, 1], BgRgb[bgIdx, 2], 0.65, acc, 0.03, 238);
            Color bgBot = Shade(BgRgb[bgIdx, 0], BgRgb[bgIdx, 1], BgRgb[bgIdx, 2], 2.50, acc, 0.06, 238);
            Brush accBrush = B(acc);
            Brush gridBrush = B(Color.FromArgb(glow ? (byte)42 : (byte)24, acc.R, acc.G, acc.B));

            shell.Background = Gradient(bgTop, bgBot);
            shell.BorderBrush = B(Color.FromArgb(glow ? (byte)115 : (byte)64, acc.R, acc.G, acc.B));
            foreach (Line ln in gridLines) if (ln != null) ln.Stroke = gridBrush;
            dot.Fill = accBrush;
            tag.Foreground = accBrush;
            mode.Foreground = B(Color.FromRgb((byte)((acc.R + 220) / 2), (byte)((acc.G + 230) / 2), (byte)((acc.B + 240) / 2)));
            time.Foreground = accBrush;
            seconds.Foreground = accBrush;
            date.Foreground = B(Color.FromRgb((byte)((acc.R + 340) / 3), (byte)((acc.G + 360) / 3), (byte)((acc.B + 380) / 3)));
            time.Effect = glow ? new DropShadowEffect { BlurRadius = 13, ShadowDepth = 0, Color = acc, Opacity = .55 } : null;
        }

        void Refresh()
        {
            DateTime now = DateTime.Now;
            bool h24 = Option("h24", "1") == "1";
            time.Text = now.ToString(h24 ? "HH:mm" : "hh:mm", CultureInfo.InvariantCulture);
            seconds.Text = Option("secs", "1") == "1" ? now.ToString(":ss", CultureInfo.InvariantCulture) : "";
            mode.Text = h24 ? "24H" : now.ToString("tt", CultureInfo.InvariantCulture) + " 12H";
            date.Text = Option("date", "1") == "1" ? Persian.Date(now) : "";
        }
    }

    public sealed class DualCalendarWidget : TimeWidget
    {
        public override string Id { get { return "dualcalendar"; } }
        public override string Title { get { return "تقویم دوگانه"; } }
        protected override Size BaseSize { get { return new Size(242, 147); } }
        protected override int DefaultRow { get { return 9; } }
        TextBlock weekday, gregorianWeekday, jday, jmonth, gday, gmonth;
        public DualCalendarWidget(NativeStore store) : base(store) { }

        Border Half(bool jalali)
        {
            var holder = new Grid();
            var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var number = Text("", 31, B(jalali ? "#EAFFFB" : "#F2EFFF"), true);
            number.FlowDirection = FlowDirection.LeftToRight;
            var month = Text("", 10.5, B("#E6EEF4"), false);
            if (!jalali) month.FlowDirection = FlowDirection.LeftToRight;
            var label = Text(jalali ? "شمسی" : "میلادی", 9, B("#A3B4C0"), false);
            center.Children.Add(number);
            center.Children.Add(month);
            center.Children.Add(label);
            holder.Children.Add(center);
            holder.Children.Add(new Border { Width = 2, Height = 65, Background = B(jalali ? "#22C7C0" : "#8B7BF7"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(2) });
            if (jalali) { jday = number; jmonth = month; } else { gday = number; gmonth = month; }
            return new Border { Background = Gradient(jalali ? "#2922C7C0" : "#298B7BF7", "#08FFFFFF"), CornerRadius = new CornerRadius(11), Child = holder };
        }

        protected override UIElement BuildContent()
        {
            var grid = new Grid { FlowDirection = FlowDirection.RightToLeft };
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(23) });
            grid.RowDefinitions.Add(new RowDefinition());
            var top = new Grid();
            weekday = Text("", 11.5, B("#C9D7E2"), false);
            weekday.HorizontalAlignment = HorizontalAlignment.Right;
            gregorianWeekday = Text("", 11, B("#9FB3C2"), false);
            gregorianWeekday.HorizontalAlignment = HorizontalAlignment.Left;
            gregorianWeekday.FlowDirection = FlowDirection.LeftToRight;
            top.Children.Add(weekday);
            top.Children.Add(gregorianWeekday);
            grid.Children.Add(top);
            var halves = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            halves.ColumnDefinitions.Add(new ColumnDefinition());
            halves.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9) });
            halves.ColumnDefinitions.Add(new ColumnDefinition());
            var jalali = Half(true);
            var gregorian = Half(false);
            Grid.SetColumn(gregorian, 2);
            halves.Children.Add(jalali);
            halves.Children.Add(gregorian);
            Grid.SetRow(halves, 1);
            grid.Children.Add(halves);
            Refresh();
            WhileVisible(TimeSpan.FromMinutes(1), Refresh);
            return new Border { Width = 242, Height = 147, CornerRadius = new CornerRadius(16), Background = Gradient("#EB1C222C", "#F00E1218"), BorderBrush = B("#12FFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(11, 9, 11, 10), Child = grid };
        }

        void Refresh()
        {
            DateTime now = DateTime.Now;
            weekday.Text = Persian.Date(now).Split('،')[0];
            gregorianWeekday.Text = now.ToString("dddd", CultureInfo.InvariantCulture);
            jday.Text = Persian.Digits(Persian.Day(now));
            jmonth.Text = Persian.MonthTitle(now);
            gday.Text = now.Day.ToString(CultureInfo.InvariantCulture);
            gmonth.Text = now.ToString("MMM yyyy", CultureInfo.InvariantCulture);
        }
    }
}
