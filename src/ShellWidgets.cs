using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace NiHubNative
{
    /// <summary>
    /// Exact native recreation of 1480_monitoroff_gadgetsrevived.com.gadget:
    /// Real Dell monitor PNG (images/dell.png -> images/dell2.png on hover/click). Clicking turns off monitor!
    /// </summary>
    public sealed class MonitorOffWidget : UtilityWidget
    {
        const string Folder = "1480_monitoroff_gadgetsrevived.com.gadget";

        public override string Id { get { return "1480-monitoroff-gadgetsrevived-com"; } }
        public override string Title { get { return "MonitorOff"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(135, 98); } }
        protected override int DefaultRow { get { return 18; } }

        Image img;
        Window settingsWin;
        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }

        public MonitorOffWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var normal = GadgetAssets.Load(Folder, "images/dell.png");
            var hover = GadgetAssets.Load(Folder, "images/dell2.png") ?? normal;

            img = new Image
            {
                Source = normal,
                Width = 135, Height = 98,
                Stretch = Stretch.Uniform,
                Cursor = Cursors.Hand,
                ToolTip = "کلیک برای خاموش کردن نمایشگر",
                Opacity = GadgetAssets.OpacityFactor(Opts, 255)
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            img.MouseEnter += delegate { img.Source = hover; };
            img.MouseLeave += delegate { img.Source = normal; };
            img.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                DisplayOffWidget.TurnOff();
            };
            return img;
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();
            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var sl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            sl.ValueChanged += delegate { Opts["opacity"] = ((int)sl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); img.Opacity = GadgetAssets.OpacityFactor(Opts, 255); };
            sOp.Children.Add(sl);
            root.Children.Add(sOp);
            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات MonitorOff", 290, 170, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of FlipClip.gadget:
    /// - 6 physical body themes (sage/ivory/milk/walnut/graphite/midnight) + 9 independent panel colors (pn) + 8 complementary accents (acc)
    /// - Outer 3px bezel, bottom metallic #clip, header with accent dot + "کلیپ‌بورد" + Persian count, "flip clip" footer
    /// - Floating 3D metallic trash can SVG sticking out the right gutter (1st click arms red, 2nd click clears unpinned!)
    /// - Stacked physical flip cards with thin hinge hairline, subtle drop shadow + top highlight, image thumbnails + text, pin/del!
    /// </summary>
    public sealed class FlipClipWidget : UtilityWidget
    {
        sealed class BodyDef
        {
            public string Key, Name, Top, Bot, Rim, Ink, Muted;
            public bool Dark;
            public BodyDef(string k, string n, string t, string b, string r, string i, string m, bool dk)
            { Key = k; Name = n; Top = t; Bot = b; Rim = r; Ink = i; Muted = m; Dark = dk; }
        }
        sealed class PanelDef
        {
            public string Key, Name, Top, Bot, Ink, Muted, Hinge;
            public bool Dark;
            public PanelDef(string k, string n, string t, string b, string i, string m, string h, bool dk)
            { Key = k; Name = n; Top = t; Bot = b; Ink = i; Muted = m; Hinge = h; Dark = dk; }
        }

        static readonly BodyDef[] Bodies = {
            new BodyDef("sage", "مریم‌گلی", "#87977e", "#697960", "#4b5944", "#f8faf5", "#dbe4d6", true),
            new BodyDef("ivory", "عاجی", "#ebe4d6", "#d6ccba", "#b5a994", "#2c2822", "#6e6556", false),
            new BodyDef("milk", "شیری", "#f6f5f2", "#e6e4de", "#c9c5bc", "#1f2328", "#656b73", false),
            new BodyDef("walnut", "گردویی", "#5e4634", "#412e21", "#2c1e15", "#f6efe7", "#cdbca9", true),
            new BodyDef("graphite", "گرافیتی", "#3a3d42", "#26282c", "#181a1d", "#f1f3f5", "#a3aab4", true),
            new BodyDef("midnight", "نیمه‌شب", "#1c2434", "#111724", "#090d16", "#eef3fa", "#8ea1bd", true)
        };

        static readonly PanelDef[] Panels = {
            new PanelDef("cream", "کرم", "#f7f3ea", "#ebe4d6", "#23201b", "#776e60", "#d4cbb8", false),
            new PanelDef("milk", "سفید شیری", "#fcfcfa", "#f0eee9", "#1d2126", "#6d747e", "#dcdaD3", false),
            new PanelDef("slate", "سربی", "#2b323e", "#222832", "#f1f5f9", "#9aa6b8", "#181d25", true),
            new PanelDef("obsidian", "آبسیدین", "#1e2026", "#15171c", "#f4f4f6", "#959aa6", "#0e1014", true),
            new PanelDef("sage", "سبز مریم‌گلی", "#dce3d6", "#ccd6c5", "#1f291d", "#556452", "#b3c0aa", false),
            new PanelDef("sand", "شنی", "#f0e5d1", "#e3d3b8", "#2d2418", "#76654f", "#cbb99b", false),
            new PanelDef("moss", "خزه‌ای", "#27332a", "#1d2720", "#ecf4ee", "#92a898", "#141d17", true),
            new PanelDef("navy", "سرمه‌ای", "#1f2b42", "#172033", "#edf3fc", "#92a5c4", "#101726", true),
            new PanelDef("blush", "گلی", "#f5e7ea", "#e8d5d9", "#2e1b20", "#7d5b64", "#d6bbc2", false)
        };

        static readonly string[] AccKeys = { "rust", "amber", "teal", "sage", "slate", "ochre", "plum", "cobalt" };
        static readonly string[] AccHex = { "#c45b3e", "#d98a2b", "#2a8c82", "#5c7a56", "#5c6f8a", "#b88a32", "#8b4b75", "#3564a8" };

        public override string Id { get { return "flipclip"; } }
        public override string Title { get { return "FlipClip"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(GadgetAssets.OptInt(Opts, "cw", 220, 175, 340) + 34, 384); } }
        protected override int DefaultRow { get { return 19; } }

        Grid rootGrid;
        Border bodyFrame, bodyInner, clipFoot, trashHost;
        Ellipse headDot;
        TextBlock headTitle, headCount, footBrand;
        System.Windows.Shapes.Path trashBodyPath, trashLidPath;
        StackPanel list;
        Action handler;
        bool clearArmed;
        DispatcherTimer armTimer;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string BgKey { get { return GadgetAssets.Opt(Opts, "bg", "sage"); } }
        string PnKey { get { return GadgetAssets.Opt(Opts, "pn", "cream"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "acc", "rust"); } }
        double FontSz { get { return GadgetAssets.OptInt(Opts, "fs", 11, 9, 15); } }

        BodyDef CurBody() { string k = BgKey; foreach (var b in Bodies) if (b.Key == k) return b; return Bodies[0]; }
        PanelDef CurPanel() { string k = PnKey; foreach (var p in Panels) if (p.Key == k) return p; return Panels[0]; }
        Color CurAcc() { int i = Array.IndexOf(AccKeys, AccKey); return GadgetAssets.Hex(i >= 0 ? AccHex[i] : AccHex[0]); }

        public FlipClipWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            ClipboardHub.Initialize(Store);
            rootGrid = new Grid { FlowDirection = FlowDirection.LeftToRight };
            rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });

            // Main physical flip-clip body (left column)
            var mainWrap = new Grid { Margin = new Thickness(0, 0, 0, 6) };

            // Bottom metallic #clip foot sticking out underneath
            clipFoot = new Border
            {
                Width = 54, Height = 8,
                CornerRadius = new CornerRadius(0, 0, 5, 5),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, -5),
                Background = GadgetAssets.Grad(GadgetAssets.Hex("#cbd2dc"), GadgetAssets.Hex("#7c8594"), 90)
            };
            mainWrap.Children.Add(clipFoot);

            bodyFrame = new Border
            {
                CornerRadius = new CornerRadius(15),
                Padding = new Thickness(3),
                Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 4, Opacity = 0.35, Color = Colors.Black }
            };

            bodyInner = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                FlowDirection = FlowDirection.RightToLeft,
                ClipToBounds = true
            };

            var dock = new DockPanel { LastChildFill = true };

            // Header: accent dot + "کلیپ‌بورد" + count badge
            var head = new DockPanel { Margin = new Thickness(12, 10, 12, 8), MinHeight = 20 };
            headCount = new TextBlock { FontFamily = Theme.Font, FontSize = 10, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(headCount, Dock.Right);
            head.Children.Add(headCount);

            var titleWrap = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            headDot = new Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            headTitle = new TextBlock { Text = "کلیپ‌بورد", FontFamily = Theme.Font, FontSize = 11.5, FontWeight = FontWeights.Bold };
            titleWrap.Children.Add(headDot);
            titleWrap.Children.Add(headTitle);
            head.Children.Add(titleWrap);

            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            // Footer: "flip clip" brand label
            footBrand = new TextBlock
            {
                Text = "flip clip",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 9, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 6),
                Opacity = 0.72
            };
            DockPanel.SetDock(footBrand, Dock.Bottom);
            dock.Children.Add(footBrand);

            // Stacked physical flip cards list (all items scrollable!)
            list = new StackPanel { Margin = new Thickness(8, 2, 8, 4) };
            var sv = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            dock.Children.Add(sv);

            bodyInner.Child = dock;
            bodyFrame.Child = bodyInner;
            mainWrap.Children.Add(bodyFrame);
            Grid.SetColumn(mainWrap, 0);
            rootGrid.Children.Add(mainWrap);

            // Floating 3D metallic trash can SVG sticking out the right gutter (exact FlipClip signature!)
            trashHost = new Border
            {
                Width = 28, Height = 34,
                CornerRadius = new CornerRadius(0, 9, 9, 0),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(-2, 18, 0, 0),
                BorderThickness = new Thickness(0, 1, 1, 1),
                Cursor = Cursors.Hand,
                ToolTip = "پاک کردن موارد غیرسنجاق‌شده (دو بار کلیک)",
                Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 2, Opacity = 0.35, Color = Colors.Black }
            };
            var trashCanvas = new Canvas { Width = 18, Height = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            trashLidPath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M3,5 L15,5 M6.5,5 L7.2,2.5 L10.8,2.5 L11.5,5"),
                StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
            trashBodyPath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M4.2,6.5 L13.8,6.5 L12.8,17.2 Q12.6,18.2 11.4,18.2 L6.6,18.2 Q5.4,18.2 5.2,17.2 Z M7.5,9.5 L7.7,15.5 M10.5,9.5 L10.3,15.5"),
                StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
            trashCanvas.Children.Add(trashLidPath);
            trashCanvas.Children.Add(trashBodyPath);
            trashHost.Child = trashCanvas;
            trashHost.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (!clearArmed)
                {
                    clearArmed = true;
                    ApplyTrashVisual();
                    if (armTimer == null)
                    {
                        armTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
                        armTimer.Tick += delegate { armTimer.Stop(); clearArmed = false; ApplyTrashVisual(); };
                    }
                    armTimer.Stop();
                    armTimer.Start();
                }
                else
                {
                    clearArmed = false;
                    if (armTimer != null) armTimer.Stop();
                    ClipboardHub.Clear();
                    ApplyTrashVisual();
                }
            };
            Grid.SetColumn(trashHost, 1);
            rootGrid.Children.Add(trashHost);

            handler = delegate { Dispatcher.BeginInvoke(new Action(Render)); };
            ClipboardHub.Changed += handler;
            Closed += delegate { ClipboardHub.Changed -= handler; };

            ApplySkin();
            ClipboardHub.Poll();
            Render();
            WhileVisible(TimeSpan.FromMilliseconds(900), ClipboardHub.Poll);
            return rootGrid;
        }

        void ApplyTrashVisual()
        {
            if (clearArmed)
            {
                trashHost.Background = GadgetAssets.Grad(GadgetAssets.Hex("#ef4444"), GadgetAssets.Hex("#b91c1c"), 135);
                trashHost.BorderBrush = GadgetAssets.HexBrush("#fca5a5");
                trashLidPath.Stroke = Brushes.White;
                trashBodyPath.Stroke = Brushes.White;
                trashBodyPath.Fill = GadgetAssets.HexBrush("#ffffff", 40);
                trashHost.ToolTip = "برای پاک کردن دوباره کلیک کنید!";
            }
            else
            {
                trashHost.Background = GadgetAssets.Grad(GadgetAssets.Hex("#e2e7ee"), GadgetAssets.Hex("#9ca5b4"), 135);
                trashHost.BorderBrush = GadgetAssets.HexBrush("#6e7785");
                trashLidPath.Stroke = GadgetAssets.HexBrush("#334155");
                trashBodyPath.Stroke = GadgetAssets.HexBrush("#334155");
                trashBodyPath.Fill = GadgetAssets.HexBrush("#ffffff", 90);
                trashHost.ToolTip = "پاک کردن موارد غیرسنجاق‌شده (دو بار کلیک)";
            }
        }

        void ApplySkin()
        {
            var b = CurBody();
            Color acc = CurAcc();
            bodyFrame.Background = GadgetAssets.HexBrush(b.Rim);
            bodyInner.Background = GadgetAssets.Grad(GadgetAssets.Hex(b.Top), GadgetAssets.Hex(b.Bot), 165);
            bodyInner.BorderBrush = GadgetAssets.HexBrush("#ffffff", b.Dark ? (byte)36 : (byte)130);
            rootGrid.Opacity = GadgetAssets.OpacityFactor(Opts, 255);

            headDot.Fill = new SolidColorBrush(acc);
            headTitle.Foreground = GadgetAssets.HexBrush(b.Ink);
            headCount.Foreground = GadgetAssets.HexBrush(b.Muted);
            footBrand.Foreground = GadgetAssets.HexBrush(b.Muted);
            ApplyTrashVisual();
        }

        void Render()
        {
            list.Children.Clear();
            var pn = CurPanel();
            Color acc = CurAcc();
            ClipItem[] items = ClipboardHub.SnapshotItems();
            headCount.Text = Persian.Digits(items.Length) + " مورد";

            if (items.Length == 0)
            {
                list.Children.Add(new TextBlock
                {
                    Text = "تاریخچه خالی است",
                    FontFamily = Theme.Font, FontSize = 11,
                    Foreground = GadgetAssets.HexBrush(CurBody().Muted),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 32, 0, 0)
                });
                return;
            }

            int idx = 0;
            foreach (ClipItem item in items)
            {
                idx++;
                ClipItem captured = item;
                var cardGrid = new Grid();

                // Center flip-card hinge hairline across card!
                var hinge = new Border
                {
                    Height = 1,
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = GadgetAssets.HexBrush(pn.Hinge, 145),
                    IsHitTestVisible = false
                };
                cardGrid.Children.Add(hinge);

                var row = new DockPanel { Margin = new Thickness(7, 5, 7, 5) };

                // Index pill badge
                var numBadge = new Border
                {
                    Width = 17, Height = 17,
                    CornerRadius = new CornerRadius(5),
                    Background = captured.Pinned ? new SolidColorBrush(acc) : GadgetAssets.HexBrush(pn.Hinge, pn.Dark ? (byte)120 : (byte)170),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                };
                numBadge.Child = new TextBlock
                {
                    Text = Persian.Digits(idx),
                    FontFamily = Theme.Font, FontSize = 9, FontWeight = FontWeights.Bold,
                    Foreground = captured.Pinned ? Brushes.White : GadgetAssets.HexBrush(pn.Ink),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(numBadge, Dock.Left);
                row.Children.Add(numBadge);

                // Action buttons (Pin + Delete)
                var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var pin = new TextBlock
                {
                    Text = captured.Pinned ? "★" : "☆",
                    FontSize = 12, Cursor = Cursors.Hand,
                    Foreground = captured.Pinned ? new SolidColorBrush(acc) : GadgetAssets.HexBrush(pn.Muted),
                    Margin = new Thickness(3, 0, 2, 0), ToolTip = "سنجاق"
                };
                pin.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ClipboardHub.TogglePin(captured.Key); };
                var del = new TextBlock
                {
                    Text = "×", FontSize = 13, Cursor = Cursors.Hand,
                    Foreground = GadgetAssets.HexBrush(pn.Muted),
                    Margin = new Thickness(2, 0, 0, 0), ToolTip = "حذف"
                };
                del.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ClipboardHub.Remove(captured.Key); };
                acts.Children.Add(pin);
                acts.Children.Add(del);
                DockPanel.SetDock(acts, Dock.Right);
                row.Children.Add(acts);

                if (captured.IsImage)
                {
                    var bmp = GadgetAssets.LoadPath(captured.ImagePath);
                    var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    if (bmp != null)
                    {
                        var thumb = new Image { Source = bmp, Width = 38, Height = 26, Stretch = Stretch.UniformToFill, Margin = new Thickness(0, 0, 6, 0) };
                        RenderOptions.SetBitmapScalingMode(thumb, BitmapScalingMode.HighQuality);
                        sp.Children.Add(new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Child = thumb });
                    }
                    sp.Children.Add(new TextBlock { Text = captured.Text ?? "تصویر", FontFamily = Theme.Font, FontSize = FontSz - 0.5, Foreground = GadgetAssets.HexBrush(pn.Ink), VerticalAlignment = VerticalAlignment.Center });
                    row.Children.Add(sp);
                }
                else
                {
                    row.Children.Add(new TextBlock
                    {
                        Text = (captured.Text ?? "").Replace("\r", " ").Replace("\n", " "),
                        FontFamily = Theme.Font, FontSize = FontSz,
                        FontWeight = captured.Pinned ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = GadgetAssets.HexBrush(pn.Ink),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        TextWrapping = TextWrapping.NoWrap,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }

                cardGrid.Children.Add(row);

                var card = new Border
                {
                    Background = GadgetAssets.Grad(GadgetAssets.Hex(pn.Top), GadgetAssets.Hex(pn.Bot), 180),
                    BorderBrush = captured.Pinned ? new SolidColorBrush(acc) : GadgetAssets.HexBrush(pn.Hinge),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    MinHeight = 32,
                    Margin = new Thickness(0, 0, 0, 5),
                    Cursor = Cursors.Hand,
                    ToolTip = captured.Text,
                    Effect = new DropShadowEffect { BlurRadius = 3, ShadowDepth = 1.5, Opacity = 0.18, Color = Colors.Black },
                    Child = cardGrid
                };
                card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    ClipboardHub.CopyItem(captured);
                    card.BorderBrush = new SolidColorBrush(acc);
                };
                list.Children.Add(card);
            }
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();

            var sBg = GadgetAssets.SettingsSection("بدنه (۶ رنگ فیزیکی)");
            var wpBg = new WrapPanel();
            Action rBg = null;
            rBg = delegate
            {
                wpBg.Children.Clear();
                foreach (var b in Bodies)
                {
                    var cb = b;
                    wpBg.Children.Add(GadgetAssets.SettingsPill(cb.Name, BgKey == cb.Key, delegate { Opts["bg"] = cb.Key; ScheduleSave(); ApplySkin(); Render(); rBg(); }));
                }
            };
            rBg();
            sBg.Children.Add(wpBg);
            root.Children.Add(sBg);

            var sPn = GadgetAssets.SettingsSection("رنگ پنل کارت‌ها (۹ رنگ مستقل)");
            var wpPn = new WrapPanel();
            Action rPn = null;
            rPn = delegate
            {
                wpPn.Children.Clear();
                foreach (var p in Panels)
                {
                    var cp = p;
                    wpPn.Children.Add(GadgetAssets.SettingsPill(cp.Name, PnKey == cp.Key, delegate { Opts["pn"] = cp.Key; ScheduleSave(); Render(); rPn(); }));
                }
            };
            rPn();
            sPn.Children.Add(wpPn);
            root.Children.Add(sPn);

            var sAcc = GadgetAssets.SettingsSection("رنگ لهجه");
            var wpAcc = new WrapPanel();
            Action rAcc = null;
            rAcc = delegate
            {
                wpAcc.Children.Clear();
                for (int i = 0; i < AccKeys.Length; i++)
                {
                    string k = AccKeys[i];
                    bool sel = AccKey == k;
                    var btn = new Button
                    {
                        Width = 26, Height = 26, Margin = new Thickness(0, 0, 6, 6),
                        Background = GadgetAssets.HexBrush(AccHex[i]),
                        BorderBrush = sel ? Brushes.White : GadgetAssets.HexBrush("#ffffff", 70),
                        BorderThickness = new Thickness(sel ? 2.5 : 1), Cursor = Cursors.Hand
                    };
                    btn.Click += delegate { Opts["acc"] = k; ScheduleSave(); ApplySkin(); Render(); rAcc(); };
                    wpAcc.Children.Add(btn);
                }
            };
            rAcc();
            sAcc.Children.Add(wpAcc);
            root.Children.Add(sAcc);

            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var sl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            sl.ValueChanged += delegate { Opts["opacity"] = ((int)sl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sOp.Children.Add(sl);
            root.Children.Add(sOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات FlipClip", 340, 440, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of RetroClip.gadget (217x228):
    /// CRT phosphor clipboard with scanlines, glowing accent border, monospace counter,
    /// image thumbnails + text, pin/del, 2-click clear, 7 CRT themes + 8 neon accents!
    /// </summary>
    public sealed class RetroClipWidget : UtilityWidget
    {
        static readonly string[] ThKeys = { "crt", "amber", "matrix", "cobalt", "synth", "carbon", "paper" };
        static readonly string[] ThNames = { "CRT تیره", "کهربایی", "ماتریکس", "کبالت", "سینت‌ویو", "کربن", "کاغذی" };
        static readonly string[] ThBg = { "#0b1117", "#140e07", "#07140b", "#091020", "#160a1e", "#121215", "#f2efe4" };
        static readonly string[] AccKeys = { "cyan", "amber", "green", "pink", "violet", "red", "blue", "white" };
        static readonly string[] AccHex = { "#22d3ee", "#f59e0b", "#22c55e", "#f472b6", "#a78bfa", "#f87171", "#60a5fa", "#f8fafc" };

        public override string Id { get { return "retroclip"; } }
        public override string Title { get { return "RetroClip"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(217, 228); } }
        protected override int DefaultRow { get { return 20; } }

        Border crtFrame;
        TextBlock titleTxt, countTxt, clrTxt;
        StackPanel list;
        Action handler;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThKey { get { return GadgetAssets.Opt(Opts, "bg", "crt"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "acc", "cyan"); } }

        Color CurAcc() { int i = Array.IndexOf(AccKeys, AccKey); return GadgetAssets.Hex(i >= 0 ? AccHex[i] : AccHex[0]); }

        public RetroClipWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            ClipboardHub.Initialize(Store);
            crtFrame = new Border
            {
                Width = 217, Height = 228,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1.5),
                FlowDirection = FlowDirection.LeftToRight,
                ClipToBounds = true
            };

            var layers = new Grid();
            var dock = new DockPanel { LastChildFill = true, Margin = new Thickness(9, 7, 9, 7) };

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            clrTxt = new TextBlock { Text = "[CLR]", FontFamily = new FontFamily("Consolas"), FontSize = 10, FontWeight = FontWeights.Bold, Cursor = Cursors.Hand };
            clrTxt.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ClipboardHub.Clear(); };
            DockPanel.SetDock(clrTxt, Dock.Right);
            head.Children.Add(clrTxt);

            countTxt = new TextBlock { FontFamily = new FontFamily("Consolas"), FontSize = 10, Margin = new Thickness(6, 0, 6, 0) };
            DockPanel.SetDock(countTxt, Dock.Right);
            head.Children.Add(countTxt);

            titleTxt = new TextBlock { Text = "RETRO//CLIP", FontFamily = new FontFamily("Consolas"), FontSize = 11, FontWeight = FontWeights.Bold };
            head.Children.Add(titleTxt);

            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            list = new StackPanel();
            var sv = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            dock.Children.Add(sv);
            layers.Children.Add(dock);

            // Subtle CRT scanline overlay
            var scan = new Border { IsHitTestVisible = false, Opacity = 0.14 };
            var scanBrush = new DrawingBrush
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 4, 3),
                ViewportUnits = BrushMappingMode.Absolute,
                Drawing = new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(0, 0, 4, 1)))
            };
            scan.Background = scanBrush;
            layers.Children.Add(scan);

            crtFrame.Child = layers;

            handler = delegate { Dispatcher.BeginInvoke(new Action(Render)); };
            ClipboardHub.Changed += handler;
            Closed += delegate { ClipboardHub.Changed -= handler; };
            ApplySkin();
            ClipboardHub.Poll();
            Render();
            WhileVisible(TimeSpan.FromMilliseconds(900), ClipboardHub.Poll);
            return crtFrame;
        }

        void ApplySkin()
        {
            int ti = Math.Max(0, Array.IndexOf(ThKeys, ThKey));
            Color acc = CurAcc();
            crtFrame.Background = GadgetAssets.HexBrush(ThBg[ti]);
            crtFrame.BorderBrush = new SolidColorBrush(Color.FromArgb(165, acc.R, acc.G, acc.B));
            crtFrame.Opacity = GadgetAssets.OpacityFactor(Opts, 245);
            titleTxt.Foreground = new SolidColorBrush(acc);
            countTxt.Foreground = new SolidColorBrush(Color.FromArgb(180, acc.R, acc.G, acc.B));
            clrTxt.Foreground = new SolidColorBrush(acc);
        }

        void Render()
        {
            list.Children.Clear();
            Color acc = CurAcc();
            bool isLight = ThKey == "paper";
            var ink = GadgetAssets.HexBrush(isLight ? "#1b2028" : "#e2f1f8");
            ClipItem[] items = ClipboardHub.SnapshotItems();
            countTxt.Text = items.Length.ToString("00", CultureInfo.InvariantCulture);

            if (items.Length == 0)
            {
                list.Children.Add(new TextBlock { Text = "> BUFFER EMPTY_", FontFamily = new FontFamily("Consolas"), FontSize = 10.5, Foreground = new SolidColorBrush(acc), Margin = new Thickness(0, 20, 0, 0) });
                return;
            }
            foreach (ClipItem item in items)
            {
                ClipItem captured = item;
                var row = new DockPanel();
                var pin = new TextBlock { Text = captured.Pinned ? "*" : "·", FontFamily = new FontFamily("Consolas"), FontSize = 12, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(acc), Cursor = Cursors.Hand, Margin = new Thickness(4, 0, 4, 0) };
                pin.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ClipboardHub.TogglePin(captured.Key); };
                DockPanel.SetDock(pin, Dock.Right);
                row.Children.Add(pin);

                row.Children.Add(new TextBlock
                {
                    Text = "> " + (captured.IsImage ? "[IMG] " : "") + (captured.Text ?? "").Replace("\r", " ").Replace("\n", " "),
                    FontFamily = new FontFamily("Consolas, Segoe UI"),
                    FontSize = 10,
                    Foreground = ink,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                });

                var box = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(24, acc.R, acc.G, acc.B)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(captured.Pinned ? (byte)200 : (byte)65, acc.R, acc.G, acc.B)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 4, 6, 4),
                    Margin = new Thickness(0, 0, 0, 4),
                    Cursor = Cursors.Hand,
                    Child = row
                };
                box.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ClipboardHub.CopyItem(captured); };
                list.Children.Add(box);
            }
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();
            var sT = GadgetAssets.SettingsSection("پوسته CRT");
            var wpT = new WrapPanel();
            Action rT = null;
            rT = delegate
            {
                wpT.Children.Clear();
                for (int i = 0; i < ThKeys.Length; i++)
                {
                    string k = ThKeys[i];
                    wpT.Children.Add(GadgetAssets.SettingsPill(ThNames[i], ThKey == k, delegate { Opts["bg"] = k; ScheduleSave(); ApplySkin(); Render(); rT(); }));
                }
            };
            rT();
            sT.Children.Add(wpT);
            root.Children.Add(sT);

            var sA = GadgetAssets.SettingsSection("رنگ فسفری");
            var wpA = new WrapPanel();
            Action rA = null;
            rA = delegate
            {
                wpA.Children.Clear();
                for (int i = 0; i < AccKeys.Length; i++)
                {
                    string k = AccKeys[i];
                    bool sel = AccKey == k;
                    var btn = new Button { Width = 26, Height = 26, Margin = new Thickness(0, 0, 6, 6), Background = GadgetAssets.HexBrush(AccHex[i]), BorderBrush = sel ? Brushes.White : Brushes.Gray, BorderThickness = new Thickness(sel ? 2.5 : 1), Cursor = Cursors.Hand };
                    btn.Click += delegate { Opts["acc"] = k; ScheduleSave(); ApplySkin(); Render(); rA(); };
                    wpA.Children.Add(btn);
                }
            };
            rA();
            sA.Children.Add(wpA);
            root.Children.Add(sA);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات RetroClip", 320, 320, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of MagneticDock.gadget:
    /// - Floating translucent macOS-style pill (#bar: glass / dark / solid)
    /// - ZERO borders, boxes, circles, or masks behind app icons — crisp 256px icons with ONLY soft DropShadowEffect!
    /// - Smooth Gaussian magnetic fisheye magnification as the pointer moves across icons!
    /// - Floating dark pill tooltip above hovered icon!
    /// - Drag & drop files/shortcuts onto the dock + right-click remove/reveal + full Settings!
    /// </summary>
    public sealed class DockWidget : UtilityWidget
    {
        public override string Id { get { return "dock"; } }
        public override string Title { get { return "Magnetic Dock"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return ComputeBaseSize(); } }
        protected override int DefaultRow { get { return 21; } }

        sealed class IconSlot
        {
            public DockEntry Entry;
            public Border HitWrap;
            public Image Img;
            public ScaleTransform Scale;
            public TranslateTransform Shift;
            public double TargetScale = 1.0;
            public double CurrentScale = 1.0;
        }

        Grid rootGrid;
        Border barPill, tipPill;
        TextBlock tipTxt;
        StackPanel row;
        readonly List<DockEntry> entries = new List<DockEntry>();
        readonly List<IconSlot> slots = new List<IconSlot>();
        bool mouseInside;
        double mouseX;
        DispatcherTimer magTimer;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "glass"); } }
        int IconSize { get { return GadgetAssets.OptInt(Opts, "size", 48, 32, 68); } }

        List<DockEntry> EnsureEntries()
        {
            if (entries.Count > 0) return entries;
            string saved = GadgetAssets.Opt(Opts, "dock_entries", "");
            if (!String.IsNullOrWhiteSpace(saved))
            {
                foreach (string line in saved.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length >= 2)
                        entries.Add(new DockEntry { Label = parts[0], Path = parts[1], Arguments = parts.Length > 2 ? parts[2] : "" });
                }
            }
            if (entries.Count == 0)
            {
                var found = ShellIcons.DiscoverDesktopShortcuts(12);
                if (found.Count > 0) entries.AddRange(found);
                else entries.AddRange(ShellIcons.DefaultSystemEntries());
            }
            return entries;
        }

        void SaveEntries()
        {
            var lines = new List<string>();
            foreach (var e in entries) lines.Add((e.Label ?? "") + "\t" + (e.Path ?? "") + "\t" + (e.Arguments ?? ""));
            Opts["dock_entries"] = String.Join("\n", lines.ToArray());
            ScheduleSave();
        }

        Size ComputeBaseSize()
        {
            int cnt = Math.Max(4, Math.Min(16, EnsureEntries().Count));
            int sz = IconSize;
            double w = Math.Max(320, cnt * (sz + 14) + 34);
            return new Size(w, sz + 58);
        }

        public DockWidget(NativeStore store) : base(store)
        {
            AllowDrop = true;
            DragOver += delegate(object s, DragEventArgs e)
            {
                e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            Drop += OnDropFiles;
        }

        protected override void PopulateContextMenu(ContextMenu menu)
        {
            menu.Items.Add(MenuOption("افزودن فایل / برنامه به داک…", AddViaDialog));
            menu.Items.Add(MenuOption("همگام‌سازی با میانبرهای دسکتاپ", delegate
            {
                entries.Clear();
                var found = ShellIcons.DiscoverDesktopShortcuts(12);
                entries.AddRange(found.Count > 0 ? found : ShellIcons.DefaultSystemEntries());
                SaveEntries();
                Render();
            }));
        }

        protected override UIElement BuildContent()
        {
            rootGrid = new Grid { FlowDirection = FlowDirection.LeftToRight };

            // Floating dark pill tooltip above hovered icon (exact MagneticDock)
            tipPill = new Border
            {
                Background = GadgetAssets.HexBrush("#0f141e", 225),
                BorderBrush = GadgetAssets.HexBrush("#ffffff", 48),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 3, 9, 3),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 2, Opacity = 0.4, Color = Colors.Black }
            };
            tipTxt = new TextBlock { FontFamily = Theme.Font, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
            tipPill.Child = tipTxt;

            // Translucent floating pill bar docked at the bottom so magnified icons can rise cleanly above it!
            barPill = new Border
            {
                CornerRadius = new CornerRadius(18),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(8, 30, 8, 6),
                Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.38, Color = Colors.Black }
            };

            row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            barPill.Child = row;

            barPill.MouseMove += delegate(object s, MouseEventArgs e)
            {
                mouseInside = true;
                mouseX = e.GetPosition(row).X;
                UpdateTargets();
            };
            barPill.MouseLeave += delegate
            {
                mouseInside = false;
                tipPill.Visibility = Visibility.Collapsed;
                UpdateTargets();
            };

            rootGrid.Children.Add(barPill);
            rootGrid.Children.Add(tipPill);

            ApplySkin();
            Render();

            magTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            magTimer.Tick += delegate { StepMagnification(); };
            IsVisibleChanged += delegate { if (IsVisible) magTimer.Start(); else magTimer.Stop(); };
            Closed += delegate { magTimer.Stop(); };
            magTimer.Start();
            return rootGrid;
        }

        void ApplySkin()
        {
            string th = ThemeKey;
            byte op = (byte)GadgetAssets.OptInt(Opts, "opacity", 220, 60, 255);
            if (th == "solid")
            {
                barPill.Background = GadgetAssets.HexBrush("#1c202a", op);
                barPill.BorderBrush = GadgetAssets.HexBrush("#ffffff", 36);
            }
            else if (th == "dark")
            {
                barPill.Background = GadgetAssets.HexBrush("#0c1018", (byte)Math.Min(235, (int)op));
                barPill.BorderBrush = GadgetAssets.HexBrush("#ffffff", 40);
            }
            else // glass
            {
                barPill.Background = GadgetAssets.Grad(Color.FromArgb((byte)(op * 0.62), 245, 249, 255), Color.FromArgb((byte)(op * 0.45), 210, 224, 245), 180);
                barPill.BorderBrush = GadgetAssets.HexBrush("#ffffff", 110);
            }
        }

        void Render()
        {
            var list = EnsureEntries();
            row.Children.Clear();
            slots.Clear();
            int sz = IconSize;

            foreach (DockEntry entry in list)
            {
                DockEntry captured = entry;
                ImageSource icon = ShellIcons.Extract(captured.Path);
                var img = new Image
                {
                    Source = icon,
                    Width = sz, Height = sz,
                    Stretch = Stretch.Uniform,
                    RenderTransformOrigin = new Point(0.5, 1.0),
                    Effect = new DropShadowEffect { BlurRadius = 7, ShadowDepth = 2.5, Opacity = 0.45, Color = Colors.Black }
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

                var sc = new ScaleTransform(1, 1);
                var tr = new TranslateTransform(0, 0);
                var tg = new TransformGroup();
                tg.Children.Add(sc);
                tg.Children.Add(tr);
                img.RenderTransform = tg;

                // ZERO box/border/background around icon — just pure crisp floating icon!
                var wrap = new Border
                {
                    Background = Brushes.Transparent,
                    Padding = new Thickness(6, 2, 6, 2),
                    Cursor = Cursors.Hand,
                    Child = img
                };
                wrap.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    Launch(captured);
                };
                wrap.ContextMenu = BuildIconContextMenu(captured);

                row.Children.Add(wrap);
                slots.Add(new IconSlot { Entry = captured, HitWrap = wrap, Img = img, Scale = sc, Shift = tr });
            }

            double scale = Position.Scale <= 0 ? 1.0 : Position.Scale;
            Size ns = ComputeBaseSize();
            Width = Math.Round(ns.Width * scale);
            Height = Math.Round(ns.Height * scale);
        }

        ContextMenu BuildIconContextMenu(DockEntry entry)
        {
            var cm = new ContextMenu { FlowDirection = FlowDirection.RightToLeft, FontFamily = Theme.Font };
            var open = new MenuItem { Header = "اجرا (" + entry.Label + ")" };
            open.Click += delegate { Launch(entry); };
            cm.Items.Add(open);

            if (!String.IsNullOrEmpty(entry.Path) && (File.Exists(entry.Path) || Directory.Exists(entry.Path)))
            {
                var rev = new MenuItem { Header = "نمایش در Explorer" };
                rev.Click += delegate { try { Process.Start("explorer.exe", "/select,\"" + entry.Path + "\""); } catch { } };
                cm.Items.Add(rev);
            }

            var del = new MenuItem { Header = "حذف از داک" };
            del.Click += delegate { entries.Remove(entry); SaveEntries(); Render(); };
            cm.Items.Add(del);
            return cm;
        }

        void UpdateTargets()
        {
            IconSlot nearest = null;
            double bestDist = double.MaxValue;
            double slotW = IconSize + 12;

            for (int i = 0; i < slots.Count; i++)
            {
                var sl = slots[i];
                if (!mouseInside)
                {
                    sl.TargetScale = 1.0;
                    continue;
                }
                double cx = i * slotW + slotW / 2.0;
                double dist = Math.Abs(mouseX - cx);
                // Smooth Gaussian magnetic fisheye magnification
                double sigma = slotW * 1.45;
                double g = Math.Exp(-(dist * dist) / (2 * sigma * sigma));
                sl.TargetScale = 1.0 + 0.48 * g;
                if (dist < bestDist) { bestDist = dist; nearest = sl; }
            }

            if (mouseInside && nearest != null && bestDist < slotW * 0.75)
            {
                tipTxt.Text = nearest.Entry.Label;
                tipPill.Visibility = Visibility.Visible;
                Point pt = nearest.HitWrap.TranslatePoint(new Point(nearest.HitWrap.ActualWidth / 2.0, 0), rootGrid);
                tipPill.Measure(new Size(300, 40));
                double left = Math.Max(4, Math.Min(rootGrid.ActualWidth - tipPill.DesiredSize.Width - 4, pt.X - tipPill.DesiredSize.Width / 2.0));
                tipPill.Margin = new Thickness(left, 2, 0, 0);
            }
            else tipPill.Visibility = Visibility.Collapsed;
        }

        void StepMagnification()
        {
            foreach (var sl in slots)
            {
                double diff = sl.TargetScale - sl.CurrentScale;
                if (Math.Abs(diff) < 0.002) continue;
                sl.CurrentScale += diff * 0.28;
                sl.Scale.ScaleX = sl.CurrentScale;
                sl.Scale.ScaleY = sl.CurrentScale;
                sl.Shift.Y = -(sl.CurrentScale - 1.0) * 14.0;
            }
        }

        void Launch(DockEntry entry)
        {
            try
            {
                Process.Start(new ProcessStartInfo(entry.Path, entry.Arguments ?? "") { UseShellExecute = true });
            }
            catch { }
        }

        void OnDropFiles(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            foreach (string path in paths) AddPath(path);
            SaveEntries();
            Render();
        }

        void AddViaDialog()
        {
            var dlg = new OpenFileDialog { Title = "انتخاب برنامه یا میانبر برای داک", Filter = "همه فایل‌ها (*.*)|*.*", DereferenceLinks = false };
            if (dlg.ShowDialog(this) != true) return;
            AddPath(dlg.FileName);
            SaveEntries();
            Render();
        }

        void AddPath(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return;
            var list = EnsureEntries();
            if (list.Any(d => String.Equals(d.Path, path, StringComparison.OrdinalIgnoreCase))) return;
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            if (String.IsNullOrEmpty(name)) name = path;
            list.Add(new DockEntry { Label = name, Path = path, Arguments = "" });
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();
            var sT = GadgetAssets.SettingsSection("پوسته نوار داک");
            var wpT = new WrapPanel();
            Action rT = null;
            rT = delegate
            {
                wpT.Children.Clear();
                wpT.Children.Add(GadgetAssets.SettingsPill("شیشه‌ای (Glass)", ThemeKey == "glass", delegate { Opts["theme"] = "glass"; ScheduleSave(); ApplySkin(); rT(); }));
                wpT.Children.Add(GadgetAssets.SettingsPill("تیره (Dark)", ThemeKey == "dark", delegate { Opts["theme"] = "dark"; ScheduleSave(); ApplySkin(); rT(); }));
                wpT.Children.Add(GadgetAssets.SettingsPill("یکدست (Solid)", ThemeKey == "solid", delegate { Opts["theme"] = "solid"; ScheduleSave(); ApplySkin(); rT(); }));
            };
            rT();
            sT.Children.Add(wpT);
            root.Children.Add(sT);

            var sSz = GadgetAssets.SettingsSection("اندازه آیکون‌ها");
            var slSz = new Slider { Minimum = 32, Maximum = 64, IsSnapToTickEnabled = true, TickFrequency = 4, Value = IconSize, FlowDirection = FlowDirection.LeftToRight };
            slSz.ValueChanged += delegate { Opts["size"] = ((int)slSz.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); Render(); };
            sSz.Children.Add(slSz);
            root.Children.Add(sSz);

            var sOp = GadgetAssets.SettingsSection("شفافیت پس‌زمینه");
            var slOp = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 220, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            slOp.ValueChanged += delegate { Opts["opacity"] = ((int)slOp.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sOp.Children.Add(slOp);
            root.Children.Add(sOp);

            var sAct = GadgetAssets.SettingsSection("مدیریت میانبرها");
            var wpA = new WrapPanel();
            wpA.Children.Add(GadgetAssets.SettingsPill("➕ افزودن برنامه…", false, delegate { AddViaDialog(); }));
            wpA.Children.Add(GadgetAssets.SettingsPill("🔄 همگام‌سازی دسکتاپ", false, delegate
            {
                entries.Clear();
                var found = ShellIcons.DiscoverDesktopShortcuts(12);
                entries.AddRange(found.Count > 0 ? found : ShellIcons.DefaultSystemEntries());
                SaveEntries();
                Render();
            }));
            sAct.Children.Add(wpA);
            root.Children.Add(sAct);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات Magnetic Dock", 330, 360, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }
}
