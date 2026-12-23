using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NiHubNative
{
    /// <summary>
    /// "NETWORK//TOPOLOGY" card — pixel port of the supplied reference design:
    /// white paper card, bold left-aligned latin header, a near-black tile carrying a faint
    /// 100.x.x.x wallpaper, ten orange "node" pills arranged on an ellipse and joined in a
    /// complete graph (45 edges, trimmed 12 px around every pill), a centre dot, the black
    /// "tailscale" pill badge bottom-right and the right-aligned Persian caption underneath.
    /// Every coordinate below lives in the 1080x854 reference pixel space; a Viewbox maps that
    /// canvas onto the widget, so the proportions stay exact at any size / global font scale.
    /// </summary>
    public sealed class TopologyWidget : UtilityWidget
    {
        const double RefW = 1080.0;
        const double RefH = 854.0;
        const double BaseW = 320.0;
        const double BaseH = 253.0;

        // ---- measured palette of the reference image ----
        static readonly Brush PaperBrush = GadgetAssets.HexBrush("#FCFCFC");
        static readonly Brush CardEdgeBrush = GadgetAssets.HexBrush("#E9E9E9");
        static readonly Brush TileBrush = GadgetAssets.HexBrush("#1E1E1E");
        static readonly Brush OrangeBrush = GadgetAssets.HexBrush("#DA7918");
        static readonly Brush WallpaperBrush = GadgetAssets.HexBrush("#242424");
        static readonly Brush BadgeBrush = GadgetAssets.HexBrush("#050505");
        static readonly Brush InkBrush = GadgetAssets.HexBrush("#0B0B0B");
        static readonly Brush WhiteBrush = Brushes.White;

        static readonly FontFamily LatinFont = new FontFamily("Segoe UI");
        static readonly FontFamily MonoFont = new FontFamily("Consolas");

        // ---- reference geometry (all in 1080x854 px) ----
        const double PadX = 77.0;
        const double HeaderTop = 39.0;
        const double HeaderSize = 48.0;
        const double HeaderWidth = 476.0;
        const double TileX = 77.0, TileY = 136.0, TileW = 926.0, TileH = 521.0;
        const double TileRadius = 42.0;
        const double PillW = 73.0, PillH = 39.0, PillRadius = 19.5, PillFont = 14.2;
        const double EdgeGap = 12.0;           // mesh lines stop this far from a pill border
        const double DotD = 12.5;
        const double BadgeW = 166.0, BadgeH = 75.5, BadgeFont = 30.0;
        const double CaptionTop = 680.0;
        const double CaptionWidth = 926.0;
        const double CaptionSize = 46.0;
        const double CaptionLineHeight = 73.0;

        // pill centres in TILE coordinates, measured from the reference render
        static readonly double[,] Nodes =
        {
            { 405.7, 48.5 }, { 561.8, 48.6 }, { 677.4, 143.0 }, { 715.0, 258.8 }, { 677.4, 374.1 },
            { 561.8, 472.7 }, { 405.7, 472.8 }, { 290.9, 374.1 }, { 253.3, 258.8 }, { 290.9, 142.9 }
        };
        const double DotCx = 483.5, DotCy = 258.9;   // tile coords

        double dynamicWidth = BaseW;
        double dynamicHeight = BaseH;
        Border card;
        Viewbox viewBox;
        Border tile;
        Canvas mesh;
        TextBlock header, caption;
        int lineCount;
        double captionFs = CaptionSize;
        readonly List<TextBlock> texts = new List<TextBlock>();

        public override string Id { get { return "nettopology"; } }
        public override string Title { get { return "توپولوژی شبکه"; } }
        public override string Category { get { return "network"; } }
        protected override bool OwnSurface { get { return true; } }
        protected override bool InitiallyVisible { get { return false; } }
        protected override Size BaseSize { get { return new Size(dynamicWidth, dynamicHeight); } }
        protected override int DefaultRow { get { return 23; } }

        public TopologyWidget(NativeStore store) : base(store) { }

        internal TextBlock HeaderElement { get { return header; } }
        internal bool FontsUnscaledForTest
        {
            get
            {
                return caption != null && header != null
                    && Math.Abs(caption.FontSize - captionFs) < 0.01
                    && Math.Abs(header.FontSize - HeaderSize) < 0.01;
            }
        }
        internal TextBlock CaptionElement { get { return caption; } }
        internal Canvas MeshCanvas { get { return mesh; } }
        internal int PillCount { get { return Nodes.GetLength(0); } }
        internal int MeshLineCount { get { return lineCount; } }
        internal Border TileElement { get { return tile; } }

        static double MeasureText(string text, FontFamily family, FontWeight weight, double size, FlowDirection dir)
        {
            var tf = new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal);
            var ft = new FormattedText(text, CultureInfo.InvariantCulture, dir, tf, size, Brushes.Black);
            return ft.WidthIncludingTrailingWhitespace;
        }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Background = PaperBrush,
                BorderBrush = CardEdgeBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                ClipToBounds = true,
                FlowDirection = FlowDirection.LeftToRight
            };
            GadgetAssets.SetRoundClip(card, 8);

            viewBox = new Viewbox { Stretch = Stretch.Uniform, Child = BuildCanvas() };
            card.Child = viewBox;

            RecomputeSize();
            return card;
        }

        static string MakeWallpaperRow(int row, out double leftOffset)
        {
            // deterministic pseudo-random 100.x.y.z tokens; every row starts cut off on the left
            uint seed = (uint)(0x9E3779B9u * (uint)(row + 7));
            var sb = new System.Text.StringBuilder();
            leftOffset = -((double)((seed >> 5) % 34));
            while (sb.Length < 44)
            {
                seed = seed * 1664525u + 1013904223u;
                int a = 1 + (int)((seed >> 8) % 63);
                seed = seed * 1664525u + 1013904223u;
                int b = (int)((seed >> 8) % 256);
                seed = seed * 1664525u + 1013904223u;
                int c = 1 + (int)((seed >> 8) % 254);
                if (sb.Length > 0) sb.Append("  ");
                sb.Append("100.").Append(a.ToString(CultureInfo.InvariantCulture)).Append('.')
                  .Append(b.ToString(CultureInfo.InvariantCulture)).Append('.')
                  .Append(c.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        Canvas BuildCanvas()
        {
            var root = new Canvas
            {
                Width = RefW,
                Height = RefH,
                Background = Brushes.Transparent,
                FlowDirection = FlowDirection.LeftToRight
            };

            // ---- header: NETWORK//TOPOLOGY (bold, left aligned, condensed to the reference width) ----
            header = new TextBlock
            {
                Text = "NETWORK//TOPOLOGY",
                FontFamily = LatinFont,
                FontWeight = FontWeights.Bold,
                FontSize = HeaderSize,
                Foreground = InkBrush
            };
            double natHeader = MeasureText(header.Text, LatinFont, FontWeights.Bold, HeaderSize, FlowDirection.LeftToRight);
            double sx = natHeader > 0 ? HeaderWidth / natHeader : 1.0;
            header.RenderTransform = new ScaleTransform(sx, 1.0);
            header.RenderTransformOrigin = new Point(0, 0);
            texts.Add(header);
            Canvas.SetLeft(header, PadX);
            Canvas.SetTop(header, HeaderTop);
            root.Children.Add(header);

            // ---- dark tile ----
            tile = new Border
            {
                Width = TileW,
                Height = TileH,
                Background = TileBrush,
                CornerRadius = new CornerRadius(TileRadius),
                ClipToBounds = true,
                FlowDirection = FlowDirection.LeftToRight
            };
            GadgetAssets.SetRoundClip(tile, TileRadius);
            Canvas.SetLeft(tile, TileX);
            Canvas.SetTop(tile, TileY);
            root.Children.Add(tile);

            var tc = new Canvas { Width = TileW, Height = TileH };

            // wallpaper rows (faint monospace addresses, cut off at both edges like the source)
            for (int i = 0; i < 13; i++)
            {
                double off;
                string line = MakeWallpaperRow(i, out off);
                var tb = new TextBlock
                {
                    Text = line,
                    FontFamily = MonoFont,
                    FontSize = 42.5,
                    Foreground = WallpaperBrush,
                    IsHitTestVisible = false
                };
                texts.Add(tb);
                Canvas.SetLeft(tb, off);
                Canvas.SetTop(tb, -6.0 + i * 42.7);
                tc.Children.Add(tb);
            }

            // complete graph: every pill centre pair, clipped so no line enters a (padded) pill
            mesh = new Canvas { Width = TileW, Height = TileH, IsHitTestVisible = false };
            int n = Nodes.GetLength(0);
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    var ln = new Line
                    {
                        X1 = Nodes[i, 0], Y1 = Nodes[i, 1],
                        X2 = Nodes[j, 0], Y2 = Nodes[j, 1],
                        Stroke = OrangeBrush,
                        StrokeThickness = 1.5,
                        SnapsToDevicePixels = false
                    };
                    mesh.Children.Add(ln);
                    lineCount++;
                }
            }
            var holes = new GeometryGroup();
            for (int i = 0; i < n; i++)
            {
                holes.Children.Add(new RectangleGeometry(
                    new Rect(Nodes[i, 0] - PillW / 2.0 - EdgeGap, Nodes[i, 1] - PillH / 2.0 - EdgeGap,
                             PillW + 2 * EdgeGap, PillH + 2 * EdgeGap),
                    PillRadius + EdgeGap, PillRadius + EdgeGap));
            }
            mesh.Clip = new CombinedGeometry(
                GeometryCombineMode.Exclude,
                new RectangleGeometry(new Rect(-20, -20, TileW + 40, TileH + 40)),
                holes);
            tc.Children.Add(mesh);

            // centre dot
            var dot = new Ellipse { Width = DotD, Height = DotD, Fill = OrangeBrush, IsHitTestVisible = false };
            Canvas.SetLeft(dot, DotCx - DotD / 2.0);
            Canvas.SetTop(dot, DotCy - DotD / 2.0);
            tc.Children.Add(dot);

            // the ten "node" pills
            for (int i = 0; i < n; i++)
            {
                var pillText = new TextBlock
                {
                    Text = "node",
                    FontFamily = LatinFont,
                    FontWeight = FontWeights.Normal,
                    FontSize = PillFont,
                    Foreground = WhiteBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                texts.Add(pillText);
                var pill = new Border
                {
                    Width = PillW,
                    Height = PillH,
                    Background = OrangeBrush,
                    CornerRadius = new CornerRadius(PillRadius),
                    Child = pillText
                };
                Canvas.SetLeft(pill, Nodes[i, 0] - PillW / 2.0);
                Canvas.SetTop(pill, Nodes[i, 1] - PillH / 2.0);
                tc.Children.Add(pill);
            }

            // tailscale badge, pinned bottom-right of the tile
            double badgeFs = BadgeFont;
            double natBadge = MeasureText("tailscale", LatinFont, FontWeights.Normal, BadgeFont, FlowDirection.LeftToRight);
            if (natBadge > 0) badgeFs = BadgeFont * 121.0 / natBadge;
            var badgeText = new TextBlock
            {
                Text = "tailscale",
                FontFamily = LatinFont,
                FontWeight = FontWeights.Normal,
                FontSize = badgeFs,
                Foreground = WhiteBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            texts.Add(badgeText);
            var badge = new Border
            {
                Width = BadgeW,
                Height = BadgeH,
                Background = BadgeBrush,
                CornerRadius = new CornerRadius(BadgeH / 2.0),
                Child = badgeText
            };
            Canvas.SetLeft(badge, TileW - 23.0 - BadgeW);
            Canvas.SetTop(badge, TileH - 24.0 - BadgeH);
            tc.Children.Add(badge);

            tile.Child = tc;

            // ---- Persian caption, right aligned to the tile's right edge ----
            double natCap = MeasureText("نقشه زنده تمام دستگاه‌های شبکه خانگی با ارتباط", Theme.Font, FontWeights.Normal, CaptionSize, FlowDirection.RightToLeft);
            if (natCap > 0) captionFs = CaptionSize * 858.0 / natCap;
            caption = new TextBlock
            {
                Text = "نقشه زنده تمام دستگاه‌های شبکه خانگی با ارتباط\nبین آن‌ها.",
                FontFamily = Theme.Font,
                FontWeight = FontWeights.Normal,
                FontSize = captionFs,
                Foreground = InkBrush,
                FlowDirection = FlowDirection.RightToLeft,
                TextAlignment = TextAlignment.Left,   // RTL: TextAlignment.Left is the visual RIGHT edge
                Width = CaptionWidth,
                LineHeight = CaptionLineHeight,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight
            };
            Canvas.SetLeft(caption, TileX);
            texts.Add(caption);
            Canvas.SetTop(caption, CaptionTop);
            root.Children.Add(caption);

            return root;
        }

        void RecomputeSize()
        {
            double f = Math.Max(0.75, GlobalFontFactor);
            dynamicWidth = Math.Round(BaseW * f);
            dynamicHeight = Math.Round(BaseH * f);
            if (card != null)
            {
                double rr = Math.Round(8.0 * f);
                card.CornerRadius = new CornerRadius(rr);
                GadgetAssets.SetRoundClip(card, rr);
                card.Width = dynamicWidth;
                card.Height = dynamicHeight;
                if (viewBox != null)
                {
                    viewBox.Width = dynamicWidth;
                    viewBox.Height = dynamicHeight;
                }
            }
        }

        /// <summary>
        /// The whole card lives in a Viewbox, so a global font-scale change is already applied as a
        /// geometric scale of the 1080x854 canvas. NativeWidget.ApplyGlobalFontScale additionally
        /// multiplies every TextBlock.FontSize by the same factor, which double-scales the type and
        /// pushes the fixed-width Persian caption past its box (clipped start of line). Undo the
        /// per-element font multiply here; BaseFontSize stays registered so the framework can still
        /// react to later factor changes.
        /// </summary>
        void RestoreBaseFonts()
        {
            for (int i = 0; i < texts.Count; i++)
            {
                TextBlock tb = texts[i];
                if (tb == null) continue;
                object v = tb.GetValue(BaseFontSizeProperty);
                if (v is double && !double.IsNaN((double)v))
                    tb.FontSize = (double)v;
                // LineHeight is multiplied by the same framework factor and is not restorable through
                // the private BaseLineHeightProperty — pin the caption's leading back to its base value.
                if (ReferenceEquals(tb, caption))
                    tb.LineHeight = CaptionLineHeight;
            }
        }

        protected override void OnGlobalFontScaleChanged()
        {
            RestoreBaseFonts();
            RecomputeSize();
            ApplyScale();
        }
    }
}
