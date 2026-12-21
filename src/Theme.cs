using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Path = System.IO.Path;

namespace NiHubNative
{
    public static class Theme
    {
        public static readonly Color BgColor = Color.FromRgb(15, 23, 42);
        public static readonly Color CardColor = Color.FromRgb(25, 33, 52);
        public static readonly Color CardAltColor = Color.FromRgb(31, 41, 64);
        public static readonly Color TextColor = Color.FromRgb(248, 250, 252);
        public static readonly Color MutedColor = Color.FromRgb(148, 163, 184);
        public static readonly Color AccentColor = Color.FromRgb(217, 119, 6);
        public static readonly Color Accent2Color = Color.FromRgb(245, 158, 11);
        public static readonly Color GoodColor = Color.FromRgb(52, 211, 153);
        public static readonly Color BadColor = Color.FromRgb(220, 38, 38);
        public static readonly Color LineColor = Color.FromArgb(28, 255, 255, 255);

        public static SolidColorBrush Brush(Color color) { var b = new SolidColorBrush(color); b.Freeze(); return b; }
        public static readonly SolidColorBrush Text = Brush(TextColor);
        public static readonly SolidColorBrush Muted = Brush(MutedColor);
        public static readonly SolidColorBrush Accent = Brush(AccentColor);
        public static readonly SolidColorBrush Accent2 = Brush(Accent2Color);
        public static readonly SolidColorBrush Good = Brush(GoodColor);
        public static readonly SolidColorBrush Bad = Brush(BadColor);
        public static readonly SolidColorBrush Line = Brush(LineColor);
        public static readonly SolidColorBrush Card = Brush(CardColor);
        public static readonly SolidColorBrush CardAlt = Brush(CardAltColor);

        public static bool IsDark = false;

        public static SolidColorBrush SurfaceCard { get { return IsDark ? Card : Brush(Color.FromRgb(255, 255, 255)); } }
        public static SolidColorBrush SurfaceText { get { return IsDark ? Text : Brush(Color.FromRgb(28, 25, 23)); } }
        public static SolidColorBrush SurfaceMuted { get { return IsDark ? Muted : Brush(Color.FromRgb(87, 83, 78)); } }
        public static SolidColorBrush SurfaceLine { get { return IsDark ? Line : Brush(Color.FromRgb(226, 221, 210)); } }
        public static SolidColorBrush SurfaceTrack { get { return IsDark ? Brush(Color.FromArgb(40, 255, 255, 255)) : Brush(Color.FromArgb(26, 28, 25, 23)); } }

        public static FontFamily Font;
        public static FontFamily FontMedium;

        public static void InitFonts(string appDirectory)
        {
            string folder = Path.Combine(appDirectory, "fonts");
            string regular = Path.Combine(folder, "regular.ttf");
            if (File.Exists(regular))
            {
                try
                {
                    Font = new FontFamily(new Uri(Path.Combine(folder, "regular.ttf")), "./#Vazirmatn");
                    if (File.Exists(Path.Combine(folder, "medium.ttf")))
                        FontMedium = new FontFamily(new Uri(Path.Combine(folder, "medium.ttf")), "./#Vazirmatn Medium");
                }
                catch { Font = null; FontMedium = null; }
            }
            if (Font == null) Font = new FontFamily("Segoe UI");
            if (FontMedium == null) FontMedium = Font;
        }

        public static TextBlock Label(string text, double size, Brush color, bool bold)
        {
            var block = new TextBlock { Text = text, FontSize = size, Foreground = color, FontFamily = Font, TextTrimming = TextTrimming.CharacterEllipsis };
            if (bold) block.FontWeight = FontWeights.Bold;
            return block;
        }

        public static Border CardShell(UIElement content, double radius, Thickness padding)
        {
            var inner = new Border
            {
                Background = SurfaceCard,
                BorderBrush = SurfaceLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius),
                Padding = padding,
                ClipToBounds = true,
                Child = content
            };
            GadgetAssets.SetRoundClip(inner, radius);
            return inner;
        }

        public static Button IconButton(string glyph, string tip, double size, RoutedEventHandler click)
        {
            var button = new Button
            {
                Content = glyph,
                Width = size,
                Height = size,
                FontSize = size * 0.55,
                FontFamily = Font,
                Foreground = Text,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                ToolTip = tip,
                Cursor = System.Windows.Input.Cursors.Hand,
                Focusable = true
            };
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(Math.Min(size / 2, 10)));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            border.Name = "Bd";
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);
            template.VisualTree = border;
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            var hoverSetter = new Setter(Border.BorderBrushProperty, Accent2);
            hoverSetter.TargetName = "Bd";
            hover.Setters.Add(hoverSetter);
            template.Triggers.Add(hover);
            var press = new Trigger { Property = Button.IsPressedProperty, Value = true };
            var pressSetter = new Setter(UIElement.OpacityProperty, 0.72);
            pressSetter.TargetName = "Bd";
            press.Setters.Add(pressSetter);
            template.Triggers.Add(press);
            button.Template = template;
            if (click != null) button.Click += click;
            return button;
        }

        public static FrameworkElement Bar(double value, Color color, double height)
        {
            var track = new Border { Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), CornerRadius = new CornerRadius(height / 2), Height = height, ClipToBounds = true };
            var fill = new Border { Background = new SolidColorBrush(color), CornerRadius = new CornerRadius(height / 2), HorizontalAlignment = HorizontalAlignment.Left };
            double clamped = Math.Max(0, Math.Min(1, value));
            fill.Width = 0;
            track.SizeChanged += delegate { fill.Width = track.ActualWidth * clamped; };
            var grid = new Grid();
            grid.Children.Add(track);
            grid.Children.Add(fill);
            return grid;
        }
    }

    public sealed class Meter : Grid
    {
        readonly Border track;
        readonly Border fill;
        double ratio;

        public Meter(double value, Color color, double height)
        {
            Height = height;
            track = new Border { Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), CornerRadius = new CornerRadius(height / 2), Height = height };
            fill = new Border { Background = new SolidColorBrush(color), CornerRadius = new CornerRadius(height / 2), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            Children.Add(track);
            Children.Add(fill);
            SizeChanged += delegate { Apply(); };
            Set(value, color);
        }

        public void Set(double value, Color color)
        {
            ratio = Math.Max(0, Math.Min(1, value));
            fill.Background = new SolidColorBrush(color);
            Apply();
        }

        void Apply()
        {
            fill.Width = Math.Max(0, track.ActualWidth) * ratio;
        }
    }
}
