using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using IOPath = System.IO.Path;

namespace NiHubNative
{
    /// <summary>
    /// Exact native recreation of 1480_monitoroff_gadgetsrevived.com.gadget:
    /// Real Dell monitor PNG (images/dell.png -> images/dell2.png on hover/click) + configurable delay (0/10/20/30s).
    /// Zero DropShadowEffect for zero-lag layered window rendering.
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
        TextBlock countBadge;
        DispatcherTimer delayTimer;
        int remainSec;
        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        int DelaySec { get { return GadgetAssets.OptInt(Opts, "delay", 0, 0, 60); } }

        public MonitorOffWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var normal = GadgetAssets.Load(Folder, "images/dell.png");
            var hover = GadgetAssets.Load(Folder, "images/dell2.png") ?? normal;

            var grid = new Grid { Width = 135, Height = 98, Cursor = Cursors.Hand };
            img = new Image
            {
                Source = normal,
                Width = 135, Height = 98,
                Stretch = Stretch.Uniform,
                ToolTip = "کلیک برای خاموش کردن نمایشگر",
                Opacity = GadgetAssets.OpacityFactor(Opts, 255)
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.Linear);
            GadgetAssets.SetRoundClip(img, 8);
            grid.Children.Add(img);

            countBadge = new TextBlock
            {
                Text = "",
                FontFamily = Theme.Font,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 14),
                IsHitTestVisible = false
            };
            grid.Children.Add(countBadge);

            Point downPt = new Point();
            bool pressing = false;
            grid.MouseEnter += delegate { img.Source = hover; };
            grid.MouseLeave += delegate { img.Source = normal; pressing = false; };
            grid.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                downPt = e.GetPosition(this);
                pressing = true;
            };
            grid.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!pressing || e.LeftButton != MouseButtonState.Pressed) return;
                Vector d = e.GetPosition(this) - downPt;
                if (Math.Abs(d.X) >= 5 || Math.Abs(d.Y) >= 5)
                {
                    pressing = false;
                    try { DragMove(); } catch (InvalidOperationException) { }
                    ScheduleSave();
                }
            };
            grid.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (!pressing) return;
                pressing = false;
                if (delayTimer != null && delayTimer.IsEnabled)
                {
                    delayTimer.Stop();
                    remainSec = 0;
                    countBadge.Text = "";
                    return;
                }
                int d = DelaySec;
                if (d <= 0)
                {
                    DisplayOffWidget.TurnOff();
                    return;
                }
                remainSec = d;
                countBadge.Text = Persian.Digits(remainSec);
                if (delayTimer == null)
                {
                    delayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                    delayTimer.Tick += delegate
                    {
                        remainSec--;
                        if (remainSec <= 0)
                        {
                            delayTimer.Stop();
                            countBadge.Text = "";
                            DisplayOffWidget.TurnOff();
                        }
                        else countBadge.Text = Persian.Digits(remainSec);
                    };
                }
                delayTimer.Start();
            };
            Closed += delegate { if (delayTimer != null) delayTimer.Stop(); };
            return grid;
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();
                var sDel = GadgetAssets.SettingsSection("تاخیر قبل از خاموش شدن نمایشگر");
                var wp = new WrapPanel();
                Action rDel = null;
                int[] vals = { 0, 10, 20, 30 };
                string[] lbls = { "فوری", "۱۰ ثانیه", "۲۰ ثانیه", "۳۰ ثانیه" };
                rDel = delegate
                {
                    wp.Children.Clear();
                    for (int i = 0; i < vals.Length; i++)
                    {
                        int v = vals[i];
                        wp.Children.Add(GadgetAssets.SettingsPill(lbls[i], DelaySec == v, delegate
                        {
                            Opts["delay"] = v.ToString(CultureInfo.InvariantCulture);
                            ScheduleSave();
                            rDel();
                        }));
                    }
                };
                rDel();
                sDel.Children.Add(wp);
                root.Children.Add(sDel);

                root.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), 5,
                    v => Persian.Digits((int)Math.Round(v / 2.55)) + "٪",
                    v => { Opts["opacity"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); img.Opacity = GadgetAssets.OpacityFactor(Opts, 255); }));

                return GadgetAssets.CreateSettingsWindow("تنظیمات MonitorOff", 320, 240, root);
            });
        }
    }

    /// <summary>
    /// Exact native recreation of FlipClip.gadget:
    /// - 6 physical body themes + 9 independent panel colors (pn) + 8 complementary accents (acc)
    /// - Floating 3D metallic trash can sticking out right gutter (2-click clear)
    /// - Complete settings: bg, pn, acc, img (image capture), rows (3..10), cw (148..260), fs (9..15), hist (10..50), opacity
    /// - Zero DropShadowEffect for zero-lag layered window rendering!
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
            new PanelDef("milk", "سفید شیری", "#fcfcfa", "#f0eee9", "#1d2126", "#6d747e", "#dcdad3", false),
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
        protected override Size BaseSize { get { return new Size(CardWidth + 34, 72 + VisibleRows * 39); } }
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

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string BgKey { get { return GadgetAssets.Opt(Opts, "bg", "sage"); } }
        string PnKey { get { return GadgetAssets.Opt(Opts, "pn", "cream"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "acc", "rust"); } }
        int CardWidth { get { return GadgetAssets.OptInt(Opts, "cw", 220, 148, 300); } }
        int VisibleRows { get { return GadgetAssets.OptInt(Opts, "rows", 6, 3, 10); } }
        double FontSz { get { return GadgetAssets.OptInt(Opts, "fs", 11, 9, 15); } }
        int HistLimit { get { return GadgetAssets.OptInt(Opts, "hist", 24, 6, 50); } }
        bool ShowImages { get { return GadgetAssets.Opt(Opts, "img", "1") != "0"; } }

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

            var mainWrap = new Grid { Margin = new Thickness(0, 0, 0, 6) };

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
                BorderBrush = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)),
                BorderThickness = new Thickness(1)
            };

            bodyInner = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                FlowDirection = FlowDirection.RightToLeft,
                ClipToBounds = true
            };

            var dock = new DockPanel { LastChildFill = true };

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

            list = new StackPanel { Margin = new Thickness(8, 2, 8, 4) };
            var sv = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            dock.Children.Add(sv);

            bodyInner.Child = dock;
            GadgetAssets.SetRoundClip(bodyInner, 12);
            bodyFrame.Child = bodyInner;
            GadgetAssets.SetRoundClip(bodyFrame, 15);
            mainWrap.Children.Add(bodyFrame);
            Grid.SetColumn(mainWrap, 0);
            rootGrid.Children.Add(mainWrap);

            trashHost = new Border
            {
                Width = 28, Height = 34,
                CornerRadius = new CornerRadius(0, 9, 9, 0),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(-2, 18, 0, 0),
                BorderThickness = new Thickness(0, 1, 1, 1),
                Cursor = Cursors.Hand,
                ToolTip = "پاک کردن موارد غیرسنجاق‌شده (دو بار کلیک)"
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

            handler = delegate { Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Render)); };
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
            ApplyScale();
        }

        void Render()
        {
            list.Children.Clear();
            var pn = CurPanel();
            Color acc = CurAcc();
            var items = ClipboardHub.Snapshot(HistLimit, ShowImages);
            headCount.Text = Persian.Digits(items.Count) + " مورد";

            if (items.Count == 0)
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

                var hinge = new Border
                {
                    Height = 1,
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = GadgetAssets.HexBrush(pn.Hinge, 145),
                    IsHitTestVisible = false
                };
                cardGrid.Children.Add(hinge);

                var row = new DockPanel { Margin = new Thickness(7, 5, 7, 5) };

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
                    var bmp = GadgetAssets.LoadFileSized(captured.ImagePath, 96);
                    var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    if (bmp != null)
                    {
                        var thumb = new Image { Source = bmp, Width = 38, Height = 26, Stretch = Stretch.UniformToFill, Margin = new Thickness(0, 0, 6, 0) };
                        RenderOptions.SetBitmapScalingMode(thumb, BitmapScalingMode.Linear);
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

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();

                var sBg = GadgetAssets.SettingsSection("پس‌زمینه بدنه (۶ رنگ فیزیکی)");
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

                var sAcc = GadgetAssets.SettingsSection("رنگ تأکید");
                var wpAcc = new WrapPanel();
                Action rAcc = null;
                rAcc = delegate
                {
                    wpAcc.Children.Clear();
                    for (int i = 0; i < AccKeys.Length; i++)
                    {
                        string k = AccKeys[i];
                        wpAcc.Children.Add(GadgetAssets.SettingsSwatch(AccHex[i], AccKey == k, delegate { Opts["acc"] = k; ScheduleSave(); ApplySkin(); Render(); rAcc(); }));
                    }
                };
                rAcc();
                sAcc.Children.Add(wpAcc);
                root.Children.Add(sAcc);

                root.Children.Add(GadgetAssets.SettingsToggle("ثبت عکس‌های کلیپ‌بورد", ShowImages, on => { Opts["img"] = on ? "1" : "0"; ScheduleSave(); Render(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("تعداد ردیف نمایش", 3, 10, VisibleRows, 1,
                    v => Persian.Digits((int)Math.Round(v)) + " ردیف",
                    v => { Opts["rows"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplyScale(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("عرض ویجت (پیکسل)", 148, 300, CardWidth, 4,
                    v => Persian.Digits((int)Math.Round(v)) + " px",
                    v => { Opts["cw"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplyScale(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("اندازهٔ فونت", 9, 15, FontSz, 1,
                    v => Persian.Digits((int)Math.Round(v)),
                    v => { Opts["fs"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); Render(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("سقف تاریخچه", 6, 50, HistLimit, 2,
                    v => Persian.Digits((int)Math.Round(v)) + " مورد",
                    v => { Opts["hist"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); Render(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), 5,
                    v => Persian.Digits((int)Math.Round(v / 2.55)) + "٪",
                    v => { Opts["opacity"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                return GadgetAssets.CreateSettingsWindow("تنظیمات FlipClip", 360, 560, root);
            });
        }
    }

    /// <summary>
    /// Exact native recreation of RetroClip.gadget:
    /// CRT phosphor clipboard with scanlines, full settings (bg, acc, img, rows, cw, fs, hist, opacity).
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
        protected override Size BaseSize { get { return new Size(CardWidth, 46 + VisibleRows * 32); } }
        protected override int DefaultRow { get { return 20; } }

        Border crtFrame;
        TextBlock titleTxt, countTxt, clrTxt;
        StackPanel list;
        Action handler;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThKey { get { return GadgetAssets.Opt(Opts, "bg", "crt"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "acc", "cyan"); } }
        int CardWidth { get { return GadgetAssets.OptInt(Opts, "cw", 217, 160, 300); } }
        int VisibleRows { get { return GadgetAssets.OptInt(Opts, "rows", 6, 3, 10); } }
        double FontSz { get { return GadgetAssets.OptInt(Opts, "fs", 10, 9, 15); } }
        int HistLimit { get { return GadgetAssets.OptInt(Opts, "hist", 24, 6, 50); } }
        bool ShowImages { get { return GadgetAssets.Opt(Opts, "img", "1") != "0"; } }

        Color CurAcc() { int i = Array.IndexOf(AccKeys, AccKey); return GadgetAssets.Hex(i >= 0 ? AccHex[i] : AccHex[0]); }

        public RetroClipWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            ClipboardHub.Initialize(Store);
            crtFrame = new Border
            {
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

            var scan = new Border { IsHitTestVisible = false, Opacity = 0.14 };
            var scanBrush = new DrawingBrush
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 4, 3),
                ViewportUnits = BrushMappingMode.Absolute,
                Drawing = new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(0, 0, 4, 1)))
            };
            scanBrush.Freeze();
            scan.Background = scanBrush;
            layers.Children.Add(scan);

            crtFrame.Child = layers;

            handler = delegate { Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Render)); };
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
            crtFrame.Width = CardWidth;
            crtFrame.Height = 46 + VisibleRows * 32;
            GadgetAssets.SetRoundClip(crtFrame, 10);
            crtFrame.Background = GadgetAssets.HexBrush(ThBg[ti]);
            crtFrame.BorderBrush = new SolidColorBrush(Color.FromArgb(165, acc.R, acc.G, acc.B));
            crtFrame.Opacity = GadgetAssets.OpacityFactor(Opts, 245);
            titleTxt.Foreground = new SolidColorBrush(acc);
            countTxt.Foreground = new SolidColorBrush(Color.FromArgb(180, acc.R, acc.G, acc.B));
            clrTxt.Foreground = new SolidColorBrush(acc);
            ApplyScale();
        }

        void Render()
        {
            list.Children.Clear();
            Color acc = CurAcc();
            bool isLight = ThKey == "paper";
            var ink = GadgetAssets.HexBrush(isLight ? "#1b2028" : "#e2f1f8");
            var items = ClipboardHub.Snapshot(HistLimit, ShowImages);
            countTxt.Text = items.Count.ToString("00", CultureInfo.InvariantCulture);

            if (items.Count == 0)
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
                    FontSize = FontSz,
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

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();
                var sT = GadgetAssets.SettingsSection("پس‌زمینه CRT");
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

                var sA = GadgetAssets.SettingsSection("رنگ نئون");
                var wpA = new WrapPanel();
                Action rA = null;
                rA = delegate
                {
                    wpA.Children.Clear();
                    for (int i = 0; i < AccKeys.Length; i++)
                    {
                        string k = AccKeys[i];
                        wpA.Children.Add(GadgetAssets.SettingsSwatch(AccHex[i], AccKey == k, delegate { Opts["acc"] = k; ScheduleSave(); ApplySkin(); Render(); rA(); }));
                    }
                };
                rA();
                sA.Children.Add(wpA);
                root.Children.Add(sA);

                root.Children.Add(GadgetAssets.SettingsToggle("ثبت عکس‌های کلیپ‌بورد", ShowImages, on => { Opts["img"] = on ? "1" : "0"; ScheduleSave(); Render(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("تعداد ردیف", 3, 10, VisibleRows, 1,
                    v => Persian.Digits((int)Math.Round(v)) + " ردیف",
                    v => { Opts["rows"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("عرض ویجت (پیکسل)", 160, 300, CardWidth, 4,
                    v => Persian.Digits((int)Math.Round(v)) + " px",
                    v => { Opts["cw"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("اندازهٔ فونت", 9, 15, FontSz, 1,
                    v => Persian.Digits((int)Math.Round(v)),
                    v => { Opts["fs"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); Render(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("سقف تاریخچه", 6, 50, HistLimit, 2,
                    v => Persian.Digits((int)Math.Round(v)) + " مورد",
                    v => { Opts["hist"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); Render(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 245, 60, 255), 5,
                    v => Persian.Digits((int)Math.Round(v / 2.55)) + "٪",
                    v => { Opts["opacity"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                return GadgetAssets.CreateSettingsWindow("تنظیمات RetroClip", 340, 520, root);
            });
        }
    }

    /// <summary>
    /// High-performance 60 FPS native recreation of MagneticDock.gadget:
    /// - 0.00% idle CPU: CompositionTarget.Rendering subscribes ONLY while hovered/animating and unsubscribes on settle!
    /// - ZERO DropShadowEffect / ZERO layout Measure() on MouseMove: pure GPU ScaleTransform + TranslateTransform!
    /// - Reads/writes exact legacy Opts["items"] JSON (supports user's GadgetHub shortcuts + bundled icons/ PNGs!)
    /// - Drag-to-reorder on the bar + drag outside (>36px) turns bar red ("رها کن تا حذف شود") to delete!
    /// - Drag-and-drop files/.lnk/.exe/folders directly from Desktop/Explorer!
    /// - Complete Settings: theme (glass/dark/solid), panel opacity (op 40..255), icon size (32..104), slot count (3..12),
    ///   labels toggle, Start Menu apps picker (Get-StartApps async), per-slot editor (label/target/browse/emoji/move/delete), Reset!
    /// </summary>
    public sealed class DockWidget : UtilityWidget
    {
        const string Folder = "MagneticDock.gadget";
        const double MaxScale = 1.52;
        const double Sigma = 1.15;
        public const int HoldDurationMs = 2000;
        const double HoldRingDelayMs = 180.0;
        const double MaxClickMs = 550.0;
        const double HoldJitterPx = 10.0;
        const double TrashMarginPx = 32.0;

        const int GWL_EXSTYLE = -20;
        const int WS_EX_TRANSPARENT = 0x00000020;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        static readonly Brush HitCatchBrush = CreateHitCatchBrush();
        static Brush CreateHitCatchBrush() { var b = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)); b.Freeze(); return b; }

        public sealed class DockItem
        {
            public string Label = "";
            public string Target = "";
            public string Emoji = "";
            public string IconFile = "";
        }

        sealed class SlotVisual
        {
            public int Index;
            public DockItem Item;
            public Border HitHost;
            public ScaleTransform Scale;
            public TranslateTransform Translate;
            public Image IconImg;
            public TextBlock EmojiTxt;
            public double CurScale = 1.0;
            public double CurLift = 0.0;
            public double CurShiftX = 0.0;
            public int LastZ;
            public double BaseCenterX;
        }

        public override string Id { get { return "dock"; } }
        public override string Title { get { return "Magnetic Dock"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return ComputeSize(); } }
        protected override int DefaultRow { get { return 21; } }

        Grid rootGrid;
        Border barPill, tipPill;
        TranslateTransform tipShift;
        TextBlock tipTxt;
        Canvas iconLayer;
        readonly List<SlotVisual> slots = new List<SlotVisual>();
        List<DockItem> items;

        // Demand-driven animation state (0% CPU when settled!)
        bool animating;
        double pointerX = -9999;
        bool pointerInside;
        int lastTipIdx = -1;
        bool trashMode;
        long lastFrameTicks;
        double[] targetScalesBuf = new double[16];
        double[] extraWidthsBuf = new double[16];
        double[] targetShiftXBuf = new double[16];

        // 2-second hold-to-pick -> drag-to-reorder / drag-outside-to-delete state
        int holdIdx = -1;
        long holdStartTicks;
        Point holdStartPt;
        Point lastPointerPt;
        bool holdCancelled;
        bool simulatedInteraction;
        bool suppressLostCapture;
        double holdProgress;
        int dragIdx = -1;
        bool dragActive;
        List<DockItem> preDragSnapshot;

        // Visual hold-progress ring (pure vector Path arc, 0% CPU when hidden)
        Canvas holdRingHost;
        Ellipse holdRingTrack;
        System.Windows.Shapes.Path holdRingArc;

        // Floating click-through ghost window (carries picked icon freely outside dock bounds onto desktop)
        Window ghostWin;
        Border ghostFrame;
        Border ghostDeleteBadge;
        ScaleTransform ghostScale;

        // Cached Start Menu apps (loaded once off UI thread)
        static List<KeyValuePair<string, string>> cachedStartApps;

        public int ItemCount { get { return EnsureItems().Count; } }
        public string[] ItemLabels { get { return EnsureItems().Select(x => x.Label).ToArray(); } }
        public bool IsHolding { get { return holdIdx >= 0; } }
        public bool IsDragActive { get { return dragActive; } }
        public bool IsTrashMode { get { return trashMode; } }
        public bool HasActiveGhostWindow { get { return ghostWin != null; } }
        public double HoldProgress { get { return holdProgress; } }
        public double IconLayerWidth { get { return iconLayer != null ? iconLayer.Width : BaseSize.Width; } }
        public double IconLayerHeight { get { return iconLayer != null ? iconLayer.Height : BaseSize.Height; } }
        public Point GetSlotCenterForTest(int index)
        {
            if (index < 0 || index >= slots.Count) return new Point(BarPadX + IconSize * 0.5, LiftHead + BarHeight * 0.5);
            return new Point(slots[index].BaseCenterX, LiftHead + BarHeight * 0.5);
        }

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThKey { get { return GadgetAssets.Opt(Opts, "theme", "glass"); } }
        int IconSize { get { return GadgetAssets.OptInt(Opts, "size", 46, 32, 104); } }
        int SlotCount { get { return GadgetAssets.OptInt(Opts, "n", Math.Max(3, Math.Min(12, EnsureItems().Count)), 3, 12); } }
        int PanelOp { get { return GadgetAssets.OptInt(Opts, "op", GadgetAssets.OptInt(Opts, "opacity", 175, 40, 255), 40, 255); } }
        bool ShowLabels { get { return GadgetAssets.Opt(Opts, "labels", "1") != "0"; } }

        static readonly DockItem[] DefaultItems = {
            new DockItem { Label = "فایل‌ها", Target = "explorer.exe", Emoji = "📁" },
            new DockItem { Label = "مرورگر", Target = "msedge.exe", Emoji = "🌐" },
            new DockItem { Label = "تنظیمات", Target = "ms-settings:", Emoji = "⚙" },
            new DockItem { Label = "ترمینال", Target = "wt.exe", Emoji = "💻" },
            new DockItem { Label = "یادداشت", Target = "notepad.exe", Emoji = "📝" },
            new DockItem { Label = "ماشین‌حساب", Target = "calc.exe", Emoji = "🧮" }
        };

        public DockWidget(NativeStore store) : base(store) { }

        double CellStride { get { return IconSize + Math.Max(8, Math.Round(IconSize * 0.22)); } }
        double BarPadX { get { return Math.Max(14, Math.Round(IconSize * 0.42)); } }
        double BarHeight { get { return IconSize + 18; } }
        double LiftHead { get { return Math.Round(IconSize * 0.56); } }
        double TopHeadroom { get { return Math.Round(IconSize * (MaxScale - 1.0)) + 34; } }

        Size ComputeSize()
        {
            int count = VisibleItems().Count;
            double w = count > 0 ? (count * CellStride + BarPadX * 2 + 24) : 240;
            double h = BarHeight + TopHeadroom + 10;
            return new Size(Math.Max(220, w), Math.Max(92, h));
        }

        List<DockItem> EnsureItems()
        {
            if (items != null) return items;
            items = new List<DockItem>();

            // 1. Primary: exact legacy MagneticDock JSON array Opts["items"]
            string json = GadgetAssets.Opt(Opts, "items", "");
            bool explicitlyEmpty = Opts.ContainsKey("items") && (json ?? "").Trim() == "[]";
            if (!String.IsNullOrEmpty(json))
            {
                items = ParseItemsJson(json);
            }
            if (explicitlyEmpty) return items;

            // 2. Fallback: legacy native pipe-delimited Opts["dock_entries"]
            if (items.Count == 0)
            {
                string raw = GadgetAssets.Opt(Opts, "dock_entries", "");
                if (!String.IsNullOrEmpty(raw))
                {
                    foreach (string line in raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = line.Split('|');
                        if (parts.Length >= 2)
                            items.Add(new DockItem { Label = parts[0].Trim(), Target = parts[1].Trim() });
                    }
                }
            }

            // 2b. If still only default/empty items, check user's existing GadgetHub settings (read-only) so their exact 11 MagneticDock shortcuts & ic_*.png icons carry over!
            bool looksGeneric = items.Count == 0 || (items.Count == 6 && items[0].Target == "explorer.exe" && String.IsNullOrEmpty(items[0].IconFile));
            if (looksGeneric)
            {
                var imported = TryReadLegacyDockItems();
                if (imported != null && imported.Count > 0)
                {
                    items = imported;
                    Opts["n"] = Math.Min(12, Math.Max(3, items.Count)).ToString(CultureInfo.InvariantCulture);
                    SaveItems();
                }
            }

            // 3. Default items if still empty
            if (items.Count == 0)
            {
                foreach (var d in DefaultItems)
                    items.Add(new DockItem { Label = d.Label, Target = d.Target, Emoji = d.Emoji });
            }
            return items;
        }

        List<DockItem> VisibleItems()
        {
            var all = EnsureItems();
            int lim = GadgetAssets.OptInt(Opts, "n", Math.Max(3, Math.Min(12, all.Count)), 3, 12);
            var list = new List<DockItem>();
            for (int i = 0; i < all.Count && list.Count < lim; i++)
            {
                if (!String.IsNullOrWhiteSpace(all[i].Target) || !String.IsNullOrWhiteSpace(all[i].Label))
                    list.Add(all[i]);
            }
            if (list.Count == 0 && all.Count > 0) list.Add(all[0]);
            return list;
        }

        void SaveItems()
        {
            if (items == null) return;
            Opts["items"] = SerializeItemsJson(items);
            Opts["n"] = Math.Max(3, Math.Min(12, items.Count)).ToString(CultureInfo.InvariantCulture);
            ScheduleSave();
        }

        static List<DockItem> ParseItemsJson(string json)
        {
            var list = new List<DockItem>();
            if (String.IsNullOrWhiteSpace(json)) return list;
            foreach (Match m in Regex.Matches(json, @"\{[^{}]*\}"))
            {
                string obj = m.Value;
                var it = new DockItem
                {
                    Label = ReadJsonField(obj, "label"),
                    Target = ReadJsonField(obj, "target"),
                    Emoji = ReadJsonField(obj, "emoji"),
                    IconFile = ReadJsonField(obj, "icon")
                };
                if (!String.IsNullOrEmpty(it.Target) || !String.IsNullOrEmpty(it.Label))
                    list.Add(it);
            }
            return list;
        }

        static string ReadJsonField(string obj, string key)
        {
            var m = Regex.Match(obj, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            if (!m.Success) return "";
            return UnescapeJson(m.Groups[1].Value);
        }

        static string UnescapeJson(string s)
        {
            if (String.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    if (n == 'n') sb.Append('\n');
                    else if (n == 'r') sb.Append('\r');
                    else if (n == 't') sb.Append('\t');
                    else if (n == 'u' && i + 4 < s.Length)
                    {
                        int code;
                        if (int.TryParse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                        { sb.Append((char)code); i += 4; }
                    }
                    else sb.Append(n);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static string EscapeJson(string s)
        {
            if (String.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n");
        }

        static string SerializeItemsJson(List<DockItem> list)
        {
            var sb = new StringBuilder();
            sb.Append('[');
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(',');
                var it = list[i];
                sb.Append("{\"label\":\"").Append(EscapeJson(it.Label))
                  .Append("\",\"target\":\"").Append(EscapeJson(it.Target))
                  .Append("\",\"emoji\":\"").Append(EscapeJson(it.Emoji))
                  .Append("\",\"icon\":\"").Append(EscapeJson(it.IconFile)).Append("\"}");
            }
            sb.Append(']');
            return sb.ToString();
        }

        protected override UIElement BuildContent()
        {
            AllowDrop = true;
            DragOver += delegate(object s, DragEventArgs e)
            {
                e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            Drop += delegate(object s, DragEventArgs e)
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;
                var list = EnsureItems();
                foreach (string f in files)
                {
                    if (list.Count >= 12) break;
                    string name = IOPath.GetFileNameWithoutExtension(f);
                    if (String.IsNullOrWhiteSpace(name)) name = f;
                    list.Add(new DockItem { Label = name, Target = f });
                }
                SaveItems();
                RebuildIcons();
                ApplyScale();
            };

            rootGrid = new Grid
            {
                FlowDirection = FlowDirection.LeftToRight,
                Background = Brushes.Transparent,
                ClipToBounds = false
            };

            // Floating tooltip pill — moves PURELY via TranslateTransform (ZERO layout pass on MouseMove!)
            tipShift = new TranslateTransform(0, 0);
            tipPill = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(9, 3, 9, 3),
                Background = GadgetAssets.HexBrush("#0f172a", 232),
                BorderBrush = GadgetAssets.HexBrush("#ffffff", 48),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 0, 0),
                Opacity = 0,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                RenderTransform = tipShift
            };
            tipTxt = new TextBlock
            {
                FontFamily = Theme.Font,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };
            tipPill.Child = tipTxt;

            // Translucent dock pill (#bar — NO DropShadowEffect, opacity strictly on pill background!)
            barPill = new Border
            {
                CornerRadius = new CornerRadius(18),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(10, 0, 10, 8)
            };

            // Continuous alpha=1/255 hit-catch surface across icons + upward zoom band so Windows WS_EX_LAYERED
            // NEVER drops MouseEnter/MouseLeave between icons or above the pill!
            iconLayer = new Canvas
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(10, 0, 10, 8),
                ClipToBounds = false,
                Background = HitCatchBrush
            };

            rootGrid.Children.Add(barPill);
            rootGrid.Children.Add(iconLayer);
            rootGrid.Children.Add(tipPill);

            // Smooth pointer tracking on the continuous iconLayer hit area
            iconLayer.MouseEnter += delegate(object s, MouseEventArgs e)
            {
                pointerInside = true;
                pointerX = e.GetPosition(iconLayer).X;
                StartAnim();
            };
            iconLayer.MouseMove += OnDockMouseMove;
            iconLayer.MouseLeave += delegate
            {
                if (dragActive || holdIdx >= 0) return;
                pointerInside = false;
                pointerX = -9999;
                HideTip();
                StartAnim(); // smoothly ease icons back to 1.0, then auto-unsubscribe!
            };
            iconLayer.MouseLeftButtonUp += OnDockMouseUp;
            iconLayer.MouseRightButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (dragActive || holdIdx >= 0)
                {
                    CancelIconInteraction();
                    e.Handled = true;
                }
            };
            iconLayer.LostMouseCapture += delegate
            {
                if (suppressLostCapture || simulatedInteraction) return;
                if (dragActive || holdIdx >= 0) CancelIconInteraction();
            };
            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape && (dragActive || holdIdx >= 0))
                {
                    CancelIconInteraction();
                    e.Handled = true;
                }
            };

            Closed += delegate { CloseGhostWindow(); StopAnim(); };
            IsVisibleChanged += delegate { if (!IsVisible) { CancelIconInteraction(); StopAnim(); } };

            ApplyBarSkin();
            RebuildIcons();
            return rootGrid;
        }

        void StartAnim()
        {
            if (animating) return;
            animating = true;
            CompositionTarget.Rendering += OnRenderFrame;
        }

        void StopAnim()
        {
            if (!animating) return;
            animating = false;
            CompositionTarget.Rendering -= OnRenderFrame;
        }

        bool IsOutsideBar(Point pt)
        {
            if (iconLayer == null) return false;
            double topTrash = LiftHead - Math.Max(38.0, IconSize * 0.85);
            return pt.Y < topTrash
                || pt.Y > iconLayer.Height + TrashMarginPx
                || pt.X < -TrashMarginPx
                || pt.X > iconLayer.Width + TrashMarginPx;
        }

        public void BeginIconHold(int slotIndex, Point pt)
        {
            BeginIconHoldCore(slotIndex, pt, false);
        }

        public void BeginIconHoldForTest(int slotIndex, Point pt)
        {
            BeginIconHoldCore(slotIndex, pt, true);
        }

        void BeginIconHoldCore(int slotIndex, Point pt, bool simulated)
        {
            if (slotIndex < 0 || slotIndex >= slots.Count) return;
            CancelIconInteraction();
            simulatedInteraction = simulated;
            holdIdx = slotIndex;
            holdStartTicks = Stopwatch.GetTimestamp();
            holdStartPt = pt;
            lastPointerPt = pt;
            holdCancelled = false;
            holdProgress = 0.0;
            dragIdx = -1;
            dragActive = false;
            trashMode = false;
            pointerInside = true;
            pointerX = pt.X;
            if (!simulated && iconLayer != null && IsLoaded && !iconLayer.IsMouseCaptured)
                iconLayer.CaptureMouse();
            StartAnim();
        }

        public void TickHoldAt(double elapsedMs)
        {
            TickHoldInternal(elapsedMs, true);
        }

        void TickHoldInternal(double elapsedMs, bool syncStartClock)
        {
            if (holdIdx < 0 || dragActive) return;
            if (holdIdx >= slots.Count) { CancelIconInteraction(); return; }
            if (syncStartClock)
                holdStartTicks = Stopwatch.GetTimestamp() - (long)(elapsedMs * Stopwatch.Frequency / 1000.0);

            if (elapsedMs >= HoldDurationMs)
            {
                holdProgress = 1.0;
                ActivateDragPickup();
                return;
            }

            if (elapsedMs > HoldRingDelayMs)
            {
                holdProgress = Math.Max(0.0, Math.Min(1.0, (elapsedMs - HoldRingDelayMs) / (HoldDurationMs - HoldRingDelayMs)));
                UpdateHoldRingVisual(holdIdx, holdProgress);
                ShowTip(L10n.T("نگه دارید برای جابه‌جایی / حذف…", "Hold to move or remove…"), slots[holdIdx].BaseCenterX);
            }
            else
            {
                holdProgress = 0.0;
                HideHoldRing();
            }
        }

        void ActivateDragPickup()
        {
            if (holdIdx < 0 || holdIdx >= slots.Count) return;
            dragIdx = holdIdx;
            holdIdx = -1;
            holdProgress = 0.0;
            dragActive = true;
            trashMode = false;
            HideHoldRing();

            preDragSnapshot = new List<DockItem>(EnsureItems());

            for (int i = 0; i < slots.Count; i++)
                slots[i].HitHost.Opacity = (i == dragIdx) ? 0.22 : 1.0;

            if (iconLayer != null) iconLayer.Cursor = Cursors.SizeAll;
            CreateGhostWindow(slots[dragIdx], lastPointerPt);
            ApplyBarSkin();
            ShowTip(L10n.T("جابه‌جا کنید یا بیرون بیندازید", "Drag to reorder • Drag out to remove"), slots[dragIdx].BaseCenterX);
            StartAnim();
        }

        public void MoveIconPointer(Point pt)
        {
            lastPointerPt = pt;
            pointerInside = true;
            pointerX = pt.X;
            StartAnim();

            if (holdIdx >= 0 && !dragActive)
            {
                Vector delta = pt - holdStartPt;
                if (Math.Abs(delta.X) > HoldJitterPx || Math.Abs(delta.Y) > HoldJitterPx)
                {
                    holdCancelled = true;
                    holdIdx = -1;
                    holdProgress = 0.0;
                    HideHoldRing();
                    HideTip();
                    if (iconLayer != null && iconLayer.IsMouseCaptured) iconLayer.ReleaseMouseCapture();
                }
                return;
            }

            if (dragActive && dragIdx >= 0)
            {
                if (Keyboard.IsKeyDown(Key.Escape))
                {
                    CancelIconInteraction();
                    return;
                }

                PositionGhostWindow(pt);
                bool outside = IsOutsideBar(pt);
                if (outside != trashMode)
                {
                    trashMode = outside;
                    ApplyBarSkin();
                    UpdateGhostTrashVisual(trashMode);
                    for (int i = 0; i < slots.Count; i++)
                        slots[i].HitHost.Opacity = (i == dragIdx) ? 0.16 : (trashMode ? 0.45 : 1.0);
                }

                if (trashMode)
                {
                    double clampedX = Math.Max(20, Math.Min((iconLayer != null ? iconLayer.Width : 200) - 60, pt.X));
                    ShowTip(L10n.T("رها کن تا حذف شود", "Release to remove"), clampedX);
                }
                else
                {
                    // Smooth live horizontal reorder IN-PLACE (neighbors glide via TranslateTransform!)
                    int targetIdx = (int)Math.Floor((pt.X - BarPadX) / CellStride);
                    targetIdx = Math.Max(0, Math.Min(slots.Count - 1, targetIdx));
                    if (targetIdx != dragIdx && targetIdx >= 0 && targetIdx < slots.Count && dragIdx < slots.Count)
                    {
                        var all = EnsureItems();
                        var movedSlot = slots[dragIdx];
                        var targetSlot = slots[targetIdx];
                        int itemFrom = all.IndexOf(movedSlot.Item);
                        int itemTo = all.IndexOf(targetSlot.Item);

                        double[] oldLefts = new double[slots.Count];
                        for (int k = 0; k < slots.Count; k++) oldLefts[k] = Canvas.GetLeft(slots[k].HitHost);
                        var slotOrderBefore = new List<SlotVisual>(slots);

                        if (itemFrom >= 0 && itemTo >= 0 && itemFrom != itemTo)
                        {
                            var movedItem = all[itemFrom];
                            all.RemoveAt(itemFrom);
                            all.Insert(itemTo, movedItem);
                        }
                        slots.RemoveAt(dragIdx);
                        slots.Insert(targetIdx, movedSlot);
                        dragIdx = targetIdx;

                        RelayoutSlotPositions();

                        // Inject inverse offset into displaced neighbors so OnRenderFrame glides them smoothly into place
                        for (int k = 0; k < slots.Count; k++)
                        {
                            var sl = slots[k];
                            if (k == dragIdx) { sl.CurShiftX = 0; sl.Translate.X = 0; continue; }
                            int prevPos = slotOrderBefore.IndexOf(sl);
                            if (prevPos >= 0)
                            {
                                double newLeft = Canvas.GetLeft(sl.HitHost);
                                double dx = oldLefts[prevPos] - newLeft;
                                if (Math.Abs(dx) > 0.5)
                                {
                                    sl.CurShiftX += dx;
                                    sl.Translate.X = sl.CurShiftX;
                                }
                            }
                        }

                        SaveItems();
                        StartAnim();
                    }
                    if (dragIdx >= 0 && dragIdx < slots.Count)
                        ShowTip(slots[dragIdx].Item.Label, slots[dragIdx].BaseCenterX);
                }
                return;
            }

            // Hover tooltip (ZERO Measure() layout pass!)
            if (ShowLabels && slots.Count > 0)
            {
                int nearest = -1;
                double bestD = CellStride * 0.72;
                for (int i = 0; i < slots.Count; i++)
                {
                    double d = Math.Abs(pt.X - slots[i].BaseCenterX);
                    if (d < bestD) { bestD = d; nearest = i; }
                }
                if (nearest >= 0)
                {
                    if (nearest != lastTipIdx)
                    {
                        lastTipIdx = nearest;
                        ShowTip(slots[nearest].Item.Label, slots[nearest].BaseCenterX);
                    }
                }
                else if (lastTipIdx >= 0)
                {
                    HideTip();
                }
            }
        }

        public void EndIconInteraction(Point pt, bool suppressLaunchForTest)
        {
            if (dragActive)
            {
                int idx = dragIdx;
                bool doDelete = trashMode || IsOutsideBar(pt);
                DockItem pickedItem = (idx >= 0 && idx < slots.Count) ? slots[idx].Item : null;

                dragIdx = -1;
                dragActive = false;
                trashMode = false;
                simulatedInteraction = false;
                preDragSnapshot = null;
                CloseGhostWindow();
                if (iconLayer != null)
                {
                    iconLayer.Cursor = Cursors.Arrow;
                    if (iconLayer.IsMouseCaptured) iconLayer.ReleaseMouseCapture();
                }
                for (int i = 0; i < slots.Count; i++) slots[i].HitHost.Opacity = 1.0;
                ApplyBarSkin();
                HideTip();

                if (doDelete && pickedItem != null)
                {
                    var all = EnsureItems();
                    int pos = all.IndexOf(pickedItem);
                    if (pos >= 0)
                    {
                        all.RemoveAt(pos);
                        SaveItems();
                        RebuildIcons();
                        ApplyScale();
                    }
                }
                else
                {
                    SaveItems();
                }
                StartAnim();
                return;
            }

            if (holdIdx >= 0)
            {
                int clickedIdx = holdIdx;
                double elapsedMs = (double)(Stopwatch.GetTimestamp() - holdStartTicks) * 1000.0 / Stopwatch.Frequency;
                bool cancelled = holdCancelled;
                Vector delta = pt - holdStartPt;

                holdIdx = -1;
                holdProgress = 0.0;
                holdCancelled = false;
                HideHoldRing();
                HideTip();
                if (iconLayer != null && iconLayer.IsMouseCaptured) iconLayer.ReleaseMouseCapture();
                StartAnim();

                if (!suppressLaunchForTest
                    && !cancelled
                    && elapsedMs < MaxClickMs
                    && Math.Abs(delta.X) <= HoldJitterPx
                    && Math.Abs(delta.Y) <= HoldJitterPx
                    && clickedIdx >= 0 && clickedIdx < slots.Count)
                {
                    LaunchTarget(slots[clickedIdx].Item.Target);
                }
                return;
            }

            if (iconLayer != null && iconLayer.IsMouseCaptured) iconLayer.ReleaseMouseCapture();
        }

        public void CancelIconInteraction()
        {
            bool wasDrag = dragActive;
            List<DockItem> restore = preDragSnapshot;
            holdIdx = -1;
            holdProgress = 0.0;
            holdCancelled = false;
            dragIdx = -1;
            dragActive = false;
            trashMode = false;
            simulatedInteraction = false;
            preDragSnapshot = null;

            HideHoldRing();
            CloseGhostWindow();
            if (iconLayer != null)
            {
                iconLayer.Cursor = Cursors.Arrow;
                if (iconLayer.IsMouseCaptured) iconLayer.ReleaseMouseCapture();
            }
            HideTip();

            if (wasDrag && restore != null)
            {
                items = new List<DockItem>(restore);
                SaveItems();
                RebuildIcons();
                ApplyScale();
            }
            else
            {
                for (int i = 0; i < slots.Count; i++) slots[i].HitHost.Opacity = 1.0;
                ApplyBarSkin();
            }
            StartAnim();
        }

        void OnDockMouseMove(object sender, MouseEventArgs e)
        {
            Point pt = e.GetPosition(iconLayer);
            if ((holdIdx >= 0 || dragActive) && e.LeftButton != MouseButtonState.Pressed)
            {
                EndIconInteraction(pt, false);
                return;
            }
            MoveIconPointer(pt);
        }

        void OnDockMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (holdIdx < 0 && !dragActive) return;
            Point pt = e.GetPosition(iconLayer);
            e.Handled = true;
            EndIconInteraction(pt, false);
        }

        void EnsureHoldRingVisual()
        {
            if (iconLayer == null) return;
            if (holdRingHost != null && iconLayer.Children.Contains(holdRingHost)) return;
            holdRingHost = new Canvas { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            Panel.SetZIndex(holdRingHost, 900);
            holdRingTrack = new Ellipse { StrokeThickness = 2.6, Fill = Brushes.Transparent };
            holdRingArc = new System.Windows.Shapes.Path
            {
                StrokeThickness = 2.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Fill = Brushes.Transparent
            };
            holdRingHost.Children.Add(holdRingTrack);
            holdRingHost.Children.Add(holdRingArc);
            iconLayer.Children.Add(holdRingHost);
        }

        void UpdateHoldRingVisual(int slotIndex, double progress)
        {
            if (iconLayer == null || slotIndex < 0 || slotIndex >= slots.Count) return;
            EnsureHoldRingVisual();
            var sl = slots[slotIndex];
            double sz = IconSize;
            double sc = Math.Max(1.0, sl.CurScale);
            double visSz = sz * sc;
            double d = visSz + 10.0;
            double r = d * 0.5 - 2.0;
            double cx = d * 0.5;
            double cy = d * 0.5;
            double top = LiftHead + (BarHeight - sz) * 0.5;
            double visCenterY = top + sz * 0.88 - 0.38 * visSz + sl.CurLift;

            holdRingHost.Width = d;
            holdRingHost.Height = d;
            Canvas.SetLeft(holdRingHost, sl.BaseCenterX + sl.CurShiftX - d * 0.5);
            Canvas.SetTop(holdRingHost, Math.Max(2.0, visCenterY - d * 0.5));

            holdRingTrack.Width = r * 2;
            holdRingTrack.Height = r * 2;
            Canvas.SetLeft(holdRingTrack, cx - r);
            Canvas.SetTop(holdRingTrack, cy - r);
            bool light = ThKey == "light";
            holdRingTrack.Stroke = light ? Theme.Brush(Color.FromArgb(46, 15, 23, 42)) : Theme.Brush(Color.FromArgb(64, 255, 255, 255));
            holdRingArc.Stroke = light ? GadgetAssets.HexBrush("#0284c7") : GadgetAssets.HexBrush("#38bdf8");

            double clamped = Math.Max(0.015, Math.Min(0.999, progress));
            double startRad = -Math.PI * 0.5;
            double endRad = startRad + clamped * Math.PI * 2.0;
            Point p0 = new Point(cx + r * Math.Cos(startRad), cy + r * Math.Sin(startRad));
            Point p1 = new Point(cx + r * Math.Cos(endRad), cy + r * Math.Sin(endRad));
            bool largeArc = clamped > 0.5;

            var geo = new StreamGeometry();
            using (var gctx = geo.Open())
            {
                gctx.BeginFigure(p0, false, false);
                gctx.ArcTo(p1, new Size(r, r), 0, largeArc, SweepDirection.Clockwise, true, false);
            }
            geo.Freeze();
            holdRingArc.Data = geo;
            if (holdRingHost.Visibility != Visibility.Visible) holdRingHost.Visibility = Visibility.Visible;
        }

        void HideHoldRing()
        {
            if (holdRingHost != null && holdRingHost.Visibility != Visibility.Collapsed)
                holdRingHost.Visibility = Visibility.Collapsed;
        }

        void CreateGhostWindow(SlotVisual sl, Point pt)
        {
            CloseGhostWindow();
            if (!IsLoaded || PresentationSource.FromVisual(this) == null || sl == null) return;
            try
            {
                double scaleFactor = Position != null && Position.Scale > 0.2 ? Position.Scale : 1.0;
                double sz = Math.Round(IconSize * scaleFactor);
                double winSize = Math.Round(sz * 1.48) + 18;

                var cell = new Grid { Width = sz, Height = sz };
                if (sl.IconImg != null && sl.IconImg.Visibility == Visibility.Visible && sl.IconImg.Source != null)
                {
                    var img = new Image { Source = sl.IconImg.Source, Width = sz, Height = sz, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    cell.Children.Add(img);
                }
                else
                {
                    cell.Children.Add(new TextBlock
                    {
                        Text = sl.EmojiTxt != null ? sl.EmojiTxt.Text : "?",
                        FontFamily = new FontFamily("Segoe UI Emoji, Segoe UI"),
                        FontSize = sz * 0.62,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = Brushes.White
                    });
                }

                ghostScale = new ScaleTransform(1.16, 1.16);
                ghostFrame = new Border
                {
                    Width = sz + 12,
                    Height = sz + 12,
                    CornerRadius = new CornerRadius(14),
                    Background = Theme.Brush(Color.FromArgb(46, 56, 189, 248)),
                    BorderBrush = Theme.Brush(Color.FromArgb(220, 56, 189, 248)),
                    BorderThickness = new Thickness(2),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = ghostScale,
                    Child = cell
                };

                ghostDeleteBadge = new Border
                {
                    Width = 22,
                    Height = 22,
                    CornerRadius = new CornerRadius(11),
                    Background = GadgetAssets.HexBrush("#ef4444"),
                    BorderBrush = Brushes.White,
                    BorderThickness = new Thickness(1.5),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 6, 6, 0),
                    Visibility = Visibility.Collapsed,
                    Child = new TextBlock
                    {
                        Text = "✕",
                        FontFamily = new FontFamily("Segoe UI"),
                        FontSize = 11,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };

                var gRoot = new Grid { Width = winSize, Height = winSize, Background = Brushes.Transparent };
                gRoot.Children.Add(ghostFrame);
                gRoot.Children.Add(ghostDeleteBadge);

                ghostWin = new Window
                {
                    Width = winSize,
                    Height = winSize,
                    WindowStyle = WindowStyle.None,
                    AllowsTransparency = true,
                    Background = Brushes.Transparent,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    Topmost = true,
                    ResizeMode = ResizeMode.NoResize,
                    IsHitTestVisible = false,
                    Content = gRoot
                };
                ghostWin.SourceInitialized += delegate
                {
                    IntPtr hwnd = new WindowInteropHelper(ghostWin).Handle;
                    if (hwnd != IntPtr.Zero)
                    {
                        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                        SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
                    }
                };
                PositionGhostWindow(pt);
                bool hadCapture = iconLayer != null && iconLayer.IsMouseCaptured;
                suppressLostCapture = true;
                try
                {
                    ghostWin.Show();
                    if (hadCapture && !simulatedInteraction && iconLayer != null && !iconLayer.IsMouseCaptured)
                        iconLayer.CaptureMouse();
                }
                finally { suppressLostCapture = false; }
            }
            catch { CloseGhostWindow(); }
        }

        void PositionGhostWindow(Point ptInIconLayer)
        {
            if (ghostWin == null || iconLayer == null || !IsLoaded) return;
            try
            {
                PresentationSource src = PresentationSource.FromVisual(this);
                double invDpiX = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformFromDevice.M11 : 1.0;
                double invDpiY = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformFromDevice.M22 : 1.0;
                Point screenPx = iconLayer.PointToScreen(ptInIconLayer);
                ghostWin.Left = screenPx.X * invDpiX - ghostWin.Width * 0.5;
                ghostWin.Top = screenPx.Y * invDpiY - ghostWin.Height * 0.5;
            }
            catch { }
        }

        void UpdateGhostTrashVisual(bool isTrash)
        {
            if (ghostFrame == null) return;
            if (isTrash)
            {
                ghostFrame.Background = Theme.Brush(Color.FromArgb(68, 239, 68, 68));
                ghostFrame.BorderBrush = Theme.Brush(Color.FromArgb(240, 248, 113, 113));
                if (ghostScale != null) { ghostScale.ScaleX = 0.90; ghostScale.ScaleY = 0.90; }
                if (ghostDeleteBadge != null) ghostDeleteBadge.Visibility = Visibility.Visible;
            }
            else
            {
                ghostFrame.Background = Theme.Brush(Color.FromArgb(46, 56, 189, 248));
                ghostFrame.BorderBrush = Theme.Brush(Color.FromArgb(220, 56, 189, 248));
                if (ghostScale != null) { ghostScale.ScaleX = 1.16; ghostScale.ScaleY = 1.16; }
                if (ghostDeleteBadge != null) ghostDeleteBadge.Visibility = Visibility.Collapsed;
            }
        }

        void CloseGhostWindow()
        {
            if (ghostWin != null)
            {
                try { ghostWin.Close(); } catch { }
                ghostWin = null;
                ghostFrame = null;
                ghostDeleteBadge = null;
                ghostScale = null;
            }
        }

        void RelayoutSlotPositions()
        {
            double sz = IconSize;
            double stride = CellStride;
            double padX = BarPadX;
            for (int i = 0; i < slots.Count; i++)
            {
                var sl = slots[i];
                sl.Index = i;
                double left = padX + i * stride + (stride - sz) * 0.5;
                Canvas.SetLeft(sl.HitHost, left);
                sl.BaseCenterX = left + sz * 0.5;
            }
        }

        void ShowTip(string text, double centerX)
        {
            if (String.IsNullOrWhiteSpace(text)) { HideTip(); return; }
            if (tipTxt.Text != text) tipTxt.Text = text;
            // Fast approximate width (ZERO tipPill.Measure() layout pass!)
            double approxW = Math.Max(44, text.Length * 6.8 + 20);
            double x = Math.Max(6, Math.Min(BaseSize.Width - approxW - 6, centerX + 10 - approxW * 0.5));
            tipShift.X = x;
            if (tipPill.Visibility != Visibility.Visible) tipPill.Visibility = Visibility.Visible;
            if (tipPill.Opacity < 0.99) tipPill.Opacity = 1;
        }

        void HideTip()
        {
            lastTipIdx = -1;
            if (tipPill.Opacity > 0) tipPill.Opacity = 0;
            if (tipPill.Visibility != Visibility.Collapsed) tipPill.Visibility = Visibility.Collapsed;
        }

        void OnRenderFrame(object sender, EventArgs e)
        {
            if (!IsVisible || slots.Count == 0) { StopAnim(); return; }

            long nowTicks = System.Diagnostics.Stopwatch.GetTimestamp();
            double dt = lastFrameTicks > 0
                ? Math.Min(0.05, Math.Max(0.004, (double)(nowTicks - lastFrameTicks) / System.Diagnostics.Stopwatch.Frequency))
                : 0.016;
            lastFrameTicks = nowTicks;
            double ease = 1.0 - Math.Exp(-26.0 * dt);

            int count = slots.Count;
            if (targetScalesBuf.Length < count)
            {
                targetScalesBuf = new double[count];
                extraWidthsBuf = new double[count];
                targetShiftXBuf = new double[count];
            }

            // Advance 2-second hold timer live at 60 FPS (even if cursor is completely motionless!)
            if (holdIdx >= 0 && !dragActive)
            {
                if (!simulatedInteraction && iconLayer != null && iconLayer.IsMouseCaptured && Mouse.LeftButton != MouseButtonState.Pressed)
                {
                    EndIconInteraction(lastPointerPt, false);
                }
                else
                {
                    double elapsedMs = (double)(nowTicks - holdStartTicks) * 1000.0 / Stopwatch.Frequency;
                    TickHoldInternal(elapsedMs, false);
                }
            }

            double stride = CellStride;
            double sz = IconSize;
            double range = Math.Max(110.0, stride * 2.35);
            bool settled = (holdIdx < 0);

            // Cosine-weighted magnetic bell curve (matches MagneticDock feel!)
            for (int i = 0; i < count; i++)
            {
                double tScale = 1.0;
                if (pointerInside && !dragActive)
                {
                    double d = Math.Abs(pointerX - slots[i].BaseCenterX);
                    if (d < range)
                    {
                        double k = 1.0 - d / range;
                        tScale = 1.0 + (MaxScale - 1.0) * (0.5 + 0.5 * Math.Cos(Math.PI * (1.0 - k))) * k;
                    }
                }
                if (holdIdx == i && !dragActive) tScale *= 0.94;
                targetScalesBuf[i] = tScale;
                extraWidthsBuf[i] = (tScale - 1.0) * sz * 0.22;
                targetShiftXBuf[i] = 0;
            }

            // Gentle symmetric X spread (won't yank icons out from under the cursor!)
            if (pointerInside && !dragActive)
            {
                for (int i = 0; i < count; i++)
                {
                    double shift = 0;
                    for (int j = 0; j < count; j++)
                    {
                        if (j < i) shift += extraWidthsBuf[j] * 0.32;
                        else if (j > i) shift -= extraWidthsBuf[j] * 0.32;
                    }
                    targetShiftXBuf[i] = shift;
                }
            }

            for (int i = 0; i < count; i++)
            {
                var sl = slots[i];
                double tScale = targetScalesBuf[i];
                double tLift = -(tScale - 1.0) * sz * 0.44;
                double tX = targetShiftXBuf[i];
                double prevScale = sl.CurScale;
                double prevLift = sl.CurLift;
                double prevX = sl.CurShiftX;

                if (Math.Abs(tScale - sl.CurScale) > 0.002 || Math.Abs(tX - sl.CurShiftX) > 0.15)
                {
                    settled = false;
                    sl.CurScale += (tScale - sl.CurScale) * ease;
                    sl.CurLift += (tLift - sl.CurLift) * ease;
                    sl.CurShiftX += (tX - sl.CurShiftX) * ease;
                }
                else
                {
                    sl.CurScale = tScale;
                    sl.CurLift = tLift;
                    sl.CurShiftX = tX;
                }

                // Dirty-check DP writes: never trigger WPF render invalidation for motionless neighbor icons!
                if (Math.Abs(sl.CurScale - prevScale) > 0.0004)
                {
                    sl.Scale.ScaleX = sl.CurScale;
                    sl.Scale.ScaleY = sl.CurScale;
                    int z = (int)(sl.CurScale * 100.0);
                    if (z != sl.LastZ) { sl.LastZ = z; Panel.SetZIndex(sl.HitHost, z); }
                }
                if (Math.Abs(sl.CurShiftX - prevX) > 0.05) sl.Translate.X = sl.CurShiftX;
                if (Math.Abs(sl.CurLift - prevLift) > 0.05) sl.Translate.Y = sl.CurLift;
            }

            // UNSUBSCRIBE when settled (even while mouse hovers motionless!) -> 0.00% IDLE CPU!
            if (settled) { lastFrameTicks = 0; StopAnim(); }
        }

        static List<DockItem> TryReadLegacyDockItems()
        {
            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string path = System.IO.Path.Combine(System.IO.Path.Combine(appData, "GadgetHub"), "settings.json");
                if (!File.Exists(path)) return null;
                string txt = File.ReadAllText(path, System.Text.Encoding.UTF8);
                int dockPos = txt.IndexOf("\"dock\"", StringComparison.OrdinalIgnoreCase);
                if (dockPos < 0) return null;
                int itemsPos = txt.IndexOf("\"items\"", dockPos, StringComparison.OrdinalIgnoreCase);
                if (itemsPos < 0) return null;
                int colon = txt.IndexOf(':', itemsPos + 7);
                if (colon < 0) return null;
                int q1 = txt.IndexOf('"', colon + 1);
                if (q1 < 0) return null;
                // Read JSON string value for "items" (which itself holds escaped JSON array)
                var sb = new System.Text.StringBuilder();
                bool esc = false;
                for (int i = q1 + 1; i < txt.Length; i++)
                {
                    char c = txt[i];
                    if (esc)
                    {
                        if (c == 'n') sb.Append('\n');
                        else if (c == 'r') sb.Append('\r');
                        else if (c == 't') sb.Append('\t');
                        else if (c == 'u' && i + 4 < txt.Length)
                        {
                            int code;
                            if (int.TryParse(txt.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                            { sb.Append((char)code); i += 4; }
                        }
                        else sb.Append(c);
                        esc = false;
                    }
                    else if (c == '\\') esc = true;
                    else if (c == '"') break;
                    else sb.Append(c);
                }
                string arrJson = sb.ToString();
                if (String.IsNullOrEmpty(arrJson)) return null;
                var parsed = ParseItemsJson(arrJson);
                return parsed != null && parsed.Count > 0 ? parsed : null;
            }
            catch { return null; }
        }

        void ApplyBarSkin()
        {
            if (barPill == null) return;
            byte a = (byte)PanelOp;
            if (trashMode)
            {
                barPill.Background = Theme.Brush(Color.FromArgb(Math.Max(a, (byte)190), 210, 46, 46));
                barPill.BorderBrush = Theme.Brush(Color.FromArgb(200, 252, 165, 165));
                return;
            }
            if (ThKey == "solid")
            {
                barPill.Background = GadgetAssets.Grad(Color.FromArgb(a, 24, 28, 38), Color.FromArgb(a, 14, 17, 26), 180);
                barPill.BorderBrush = Theme.Brush(Color.FromArgb(62, 255, 255, 255));
            }
            else if (ThKey == "dark")
            {
                // Exact MagneticDock.gadget dark smoked glass capsule
                byte aTop = (byte)Math.Min(230, Math.Round(a * 0.92));
                byte aBot = (byte)Math.Min(215, Math.Round(a * 0.78));
                barPill.Background = GadgetAssets.Grad(Color.FromArgb(aTop, 22, 26, 38), Color.FromArgb(aBot, 12, 15, 24), 180);
                barPill.BorderBrush = Theme.Brush(Color.FromArgb(52, 255, 255, 255));
            }
            else if (ThKey == "light")
            {
                barPill.Background = GadgetAssets.Grad(Color.FromArgb(a, 255, 255, 255), Color.FromArgb((byte)Math.Max(40, a - 20), 240, 244, 250), 180);
                barPill.BorderBrush = Theme.Brush(Color.FromArgb(46, 15, 23, 42));
            }
            else
            {
                // Exact MagneticDock.gadget floating translucent macOS glass capsule (NOT solid milky gray!)
                byte a1 = (byte)Math.Max(26, Math.Min(135, Math.Round(a * 0.56)));
                byte a2 = (byte)Math.Max(18, Math.Min(96, Math.Round(a * 0.34)));
                byte a3 = (byte)Math.Max(14, Math.Min(72, Math.Round(a * 0.24)));
                var gb = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
                gb.GradientStops.Add(new GradientStop(Color.FromArgb(a1, 255, 255, 255), 0.0));
                gb.GradientStops.Add(new GradientStop(Color.FromArgb(a2, 232, 238, 246), 0.55));
                gb.GradientStops.Add(new GradientStop(Color.FromArgb(a3, 255, 255, 255), 1.0));
                gb.Freeze();
                barPill.Background = gb;
                barPill.BorderBrush = Theme.Brush(Color.FromArgb((byte)Math.Min(165, a1 + 58), 255, 255, 255));
            }
        }

        void RebuildIcons()
        {
            if (iconLayer == null) return;
            iconLayer.Children.Clear();
            slots.Clear();
            holdRingHost = null;
            holdRingTrack = null;
            holdRingArc = null;

            var vis = VisibleItems();
            double sz = IconSize;
            double stride = CellStride;
            double padX = BarPadX;
            double barW = vis.Count > 0 ? (vis.Count * stride + padX * 2) : 216;
            double liftHead = LiftHead;

            barPill.Width = barW;
            barPill.Height = BarHeight;
            barPill.CornerRadius = new CornerRadius(Math.Min(22, Math.Max(12, BarHeight * 0.28)));
            iconLayer.Width = barW;
            iconLayer.Height = BarHeight + liftHead;

            if (vis.Count == 0)
            {
                var emptyTxt = new TextBlock
                {
                    Text = L10n.T("فایل یا میانبر را اینجا بکشید", "Drop shortcuts here"),
                    FontFamily = L10n.UiFont,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = ThKey == "light" ? Theme.Brush(Color.FromArgb(165, 15, 23, 42)) : Theme.Brush(Color.FromArgb(185, 255, 255, 255)),
                    TextAlignment = TextAlignment.Center,
                    Width = barW
                };
                Canvas.SetLeft(emptyTxt, 0);
                Canvas.SetTop(emptyTxt, liftHead + (BarHeight - 18) * 0.5);
                iconLayer.Children.Add(emptyTxt);
                return;
            }

            for (int i = 0; i < vis.Count; i++)
            {
                DockItem item = vis[i];
                double left = padX + i * stride + (stride - sz) * 0.5;
                double top = liftHead + (BarHeight - sz) * 0.5;

                var sc = new ScaleTransform(1, 1);
                var tr = new TranslateTransform(0, 0);
                var tg = new TransformGroup();
                tg.Children.Add(sc);
                tg.Children.Add(tr);

                var host = new Border
                {
                    Width = sz,
                    Height = sz,
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    RenderTransformOrigin = new Point(0.5, 0.88),
                    RenderTransform = tg
                };

                Image img = null;
                TextBlock emj = null;

                // Try bundled icon PNG synchronously (instant cached hit!), otherwise load ShellIcon asynchronously off UI thread!
                BitmapSource bundled = null;
                if (!String.IsNullOrEmpty(item.IconFile))
                    bundled = GadgetAssets.LoadSized(Folder, "icons/" + item.IconFile, 128);

                img = new Image
                {
                    Source = bundled,
                    Width = sz,
                    Height = sz,
                    Stretch = Stretch.Uniform,
                    Visibility = bundled != null ? Visibility.Visible : Visibility.Collapsed
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

                emj = new TextBlock
                {
                    Text = !String.IsNullOrEmpty(item.Emoji) ? item.Emoji : GuessGlyph(item.Target, item.Label),
                    FontFamily = new FontFamily("Segoe UI Emoji, Segoe UI"),
                    FontSize = sz * 0.62,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = Brushes.White,
                    Visibility = bundled == null ? Visibility.Visible : Visibility.Collapsed
                };

                var cell = new Grid();
                cell.Children.Add(img);
                cell.Children.Add(emj);
                host.Child = cell;

                if (bundled == null && !String.IsNullOrEmpty(item.Target))
                {
                    // Extract real Windows icon immediately so icons never flash faded monochrome emoji!
                    ImageSource extracted = null;
                    try { extracted = ShellIcons.Extract(item.Target); } catch { }
                    if (extracted != null)
                    {
                        img.Source = extracted;
                        img.Visibility = Visibility.Visible;
                        emj.Visibility = Visibility.Collapsed;
                    }
                }

                var slot = new SlotVisual
                {
                    Index = i,
                    Item = item,
                    HitHost = host,
                    Scale = sc,
                    Translate = tr,
                    IconImg = img,
                    EmojiTxt = emj,
                    LastZ = 100,
                    BaseCenterX = left + sz * 0.5
                };

                host.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true; // Prevent window DragMove when clicking/holding an icon!
                    BeginIconHold(slot.Index, e.GetPosition(iconLayer));
                };

                host.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    OnDockMouseUp(s, e);
                };

                var ctx = new ContextMenu { FlowDirection = FlowDirection.RightToLeft, FontFamily = Theme.Font };
                var miOpen = new MenuItem { Header = "باز کردن «" + item.Label + "»" };
                miOpen.Click += delegate { LaunchTarget(item.Target); };
                ctx.Items.Add(miOpen);
                if (!String.IsNullOrEmpty(item.Target) && (File.Exists(item.Target) || Directory.Exists(item.Target)))
                {
                    var miLoc = new MenuItem { Header = "نمایش در پوشه" };
                    miLoc.Click += delegate { try { Process.Start("explorer.exe", "/select,\"" + item.Target + "\""); } catch { } };
                    ctx.Items.Add(miLoc);
                }
                ctx.Items.Add(new Separator());
                var miCfg = new MenuItem { Header = "تنظیمات داک…" };
                miCfg.Click += delegate { OpenSettings(); };
                ctx.Items.Add(miCfg);
                var miDel = new MenuItem { Header = "حذف این میانبر" };
                miDel.Click += delegate
                {
                    var all = EnsureItems();
                    int pos = all.IndexOf(item);
                    if (pos >= 0) { all.RemoveAt(pos); SaveItems(); RebuildIcons(); ApplyScale(); }
                };
                ctx.Items.Add(miDel);
                host.ContextMenu = ctx;

                Canvas.SetLeft(host, left);
                Canvas.SetTop(host, top);
                iconLayer.Children.Add(host);

                slots.Add(slot);
            }
        }

        static string GuessGlyph(string target, string label)
        {
            string s = ((target ?? "") + " " + (label ?? "")).ToLowerInvariant();
            if (s.Contains("explorer") || s.Contains("pc")) return "📁";
            if (s.Contains("edge") || s.Contains("chrome") || s.Contains("brave") || s.Contains("firefox")) return "🌐";
            if (s.Contains("settings")) return "⚙";
            if (s.Contains("wt") || s.Contains("cmd") || s.Contains("powershell")) return "💻";
            if (s.Contains("calc")) return "🧮";
            if (s.Contains("notepad") || s.Contains("obsidian")) return "📝";
            if (s.Contains("vpn")) return "🛡";
            return "🚀";
        }

        static void LaunchTarget(string target)
        {
            if (String.IsNullOrWhiteSpace(target)) return;
            try
            {
                if (target.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", target) { UseShellExecute = true });
                }
                else
                {
                    Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                }
            }
            catch { }
        }

        static void LoadStartAppsAsync(Action<List<KeyValuePair<string, string>>> onReady, Dispatcher disp)
        {
            if (cachedStartApps != null) { onReady(cachedStartApps); return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                var found = new List<KeyValuePair<string, string>>();
                try
                {
                    var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -Command \"Get-StartApps | Sort-Object Name | ForEach-Object { $_.Name + '|' + $_.AppID }\"")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        StandardOutputEncoding = Encoding.UTF8
                    };
                    using (var p = Process.Start(psi))
                    {
                        string output = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(5000);
                        foreach (string line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            int sep = line.IndexOf('|');
                            if (sep > 0 && sep + 1 < line.Length)
                                found.Add(new KeyValuePair<string, string>(line.Substring(0, sep).Trim(), "shell:AppsFolder\\" + line.Substring(sep + 1).Trim()));
                        }
                    }
                }
                catch { }
                cachedStartApps = found;
                try { disp.BeginInvoke(DispatcherPriority.Background, (Action)delegate { onReady(found); }); } catch { }
            });
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();

                // 1. ظاهر (شیشه‌ای / تیره / توپر)
                var sTh = GadgetAssets.SettingsSection("ظاهر نوار داک");
                var wpTh = new WrapPanel();
                string[] thK = { "glass", "dark", "solid" };
                string[] thN = { "شیشه‌ای", "تیره", "توپر" };
                Action rTh = null;
                rTh = delegate
                {
                    wpTh.Children.Clear();
                    for (int i = 0; i < thK.Length; i++)
                    {
                        string k = thK[i];
                        wpTh.Children.Add(GadgetAssets.SettingsPill(thN[i], ThKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplyBarSkin(); rTh(); }));
                    }
                };
                rTh();
                sTh.Children.Add(wpTh);
                root.Children.Add(sTh);

                // 2. شفافیت پنل (فقط روی پس‌زمینه، آیکون‌ها شارپ!)
                root.Children.Add(GadgetAssets.SettingsSlider("شفافیت پنل (آیکون‌ها همیشه شفاف و شارپ می‌مانند)", 40, 255, PanelOp, 5,
                    v => Persian.Digits((int)Math.Round(v / 2.55)) + "٪",
                    v => { string s = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); Opts["op"] = s; Opts["opacity"] = s; ScheduleSave(); ApplyBarSkin(); }));

                // 3. اندازه آیکون (32..104)
                root.Children.Add(GadgetAssets.SettingsSlider("اندازهٔ آیکون‌ها", 32, 104, IconSize, 2,
                    v => Persian.Digits((int)Math.Round(v)) + " px",
                    v => { Opts["size"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); RebuildIcons(); ApplyScale(); }));

                // 4. تعداد آیتم‌ها (3..12)
                root.Children.Add(GadgetAssets.SettingsSlider("تعداد آیتم‌های نمایشی", 3, 12, SlotCount, 1,
                    v => Persian.Digits((int)Math.Round(v)) + " آیتم",
                    v => { Opts["n"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); RebuildIcons(); ApplyScale(); }));

                // 5. برچسب روی آیکون
                root.Children.Add(GadgetAssets.SettingsToggle("نمایش نام برنامه هنگام حرکت ماوس روی آیکون", ShowLabels,
                    on => { Opts["labels"] = on ? "1" : "0"; if (!on) HideTip(); ScheduleSave(); }));

                // 6. افزودن از برنامه‌های منوی استارت (Get-StartApps غیرهمگام)
                var sStart = GadgetAssets.SettingsSection("افزودن از برنامه‌های نصب‌شده (منوی استارت)");
                var startRow = new DockPanel();
                var startCombo = new ComboBox
                {
                    Height = 28,
                    FontFamily = Theme.Font,
                    FontSize = 11.5,
                    Margin = new Thickness(6, 0, 0, 0)
                };
                startCombo.Items.Add("در حال بارگذاری برنامه‌ها…");
                startCombo.SelectedIndex = 0;

                StackPanel editorHost = null;
                Action rebuildEditor = null;

                var addStartBtn = GadgetAssets.SettingsPill("افزودن", true, delegate
                {
                    if (cachedStartApps == null || startCombo.SelectedIndex < 0 || startCombo.SelectedIndex >= cachedStartApps.Count) return;
                    var kv = cachedStartApps[startCombo.SelectedIndex];
                    var all = EnsureItems();
                    if (all.Count >= 12) return;
                    all.Add(new DockItem { Label = kv.Key, Target = kv.Value });
                    SaveItems();
                    RebuildIcons();
                    ApplyScale();
                    if (rebuildEditor != null) rebuildEditor();
                });
                DockPanel.SetDock(addStartBtn, Dock.Left);
                startRow.Children.Add(addStartBtn);
                startRow.Children.Add(startCombo);
                sStart.Children.Add(startRow);
                root.Children.Add(sStart);

                LoadStartAppsAsync(apps =>
                {
                    startCombo.Items.Clear();
                    foreach (var kv in apps) startCombo.Items.Add(kv.Key);
                    if (startCombo.Items.Count > 0) startCombo.SelectedIndex = 0;
                    else startCombo.Items.Add("برنامه‌ای یافت نشد");
                }, Dispatcher);

                // 7. فهرست شورتکات‌ها با ویرایش کامل (نام، مسیر، انتخاب فایل، ایموجی، بالا/پایین، حذف)
                var sList = GadgetAssets.SettingsSection("ویرایش میانبرها (همچنین می‌توانید فایل را مستقیم روی داک بکشید)");
                editorHost = new StackPanel();
                rebuildEditor = delegate
                {
                    editorHost.Children.Clear();
                    var all = EnsureItems();
                    for (int i = 0; i < all.Count; i++)
                    {
                        int idx = i;
                        var it = all[i];
                        var card = new Border
                        {
                            Background = GadgetAssets.HexBrush("#192030"),
                            BorderBrush = GadgetAssets.HexBrush("#2a344a"),
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(8),
                            Padding = new Thickness(8, 6, 8, 6),
                            Margin = new Thickness(0, 0, 0, 6)
                        };
                        var col = new StackPanel();

                        // Row 1: index + label + emoji + up/down/del
                        var r1 = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                        var btns = new StackPanel { Orientation = Orientation.Horizontal };
                        if (idx > 0)
                            btns.Children.Add(GadgetAssets.SettingsPill("▲", false, delegate { var m = all[idx]; all.RemoveAt(idx); all.Insert(idx - 1, m); SaveItems(); RebuildIcons(); rebuildEditor(); }));
                        if (idx < all.Count - 1)
                            btns.Children.Add(GadgetAssets.SettingsPill("▼", false, delegate { var m = all[idx]; all.RemoveAt(idx); all.Insert(idx + 1, m); SaveItems(); RebuildIcons(); rebuildEditor(); }));
                        btns.Children.Add(GadgetAssets.SettingsPill("×", false, delegate { all.RemoveAt(idx); SaveItems(); RebuildIcons(); ApplyScale(); rebuildEditor(); }));
                        DockPanel.SetDock(btns, Dock.Left);
                        r1.Children.Add(btns);

                        var idxTxt = new TextBlock
                        {
                            Text = Persian.Digits(idx + 1) + ".",
                            FontSize = 11.5, FontWeight = FontWeights.Bold,
                            Foreground = GadgetAssets.HexBrush("#60a5fa"),
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(0, 0, 6, 0)
                        };
                        DockPanel.SetDock(idxTxt, Dock.Right);
                        r1.Children.Add(idxTxt);

                        var tbEmoji = GadgetAssets.SettingsTextBox(it.Emoji, 36, true, val => { it.Emoji = val; SaveItems(); RebuildIcons(); });
                        tbEmoji.ToolTip = "ایموجی (اختیاری)";
                        tbEmoji.Margin = new Thickness(4, 0, 0, 0);
                        DockPanel.SetDock(tbEmoji, Dock.Left);
                        r1.Children.Add(tbEmoji);

                        var tbLabel = GadgetAssets.SettingsTextBox(it.Label, 0, false, val => { it.Label = val; SaveItems(); });
                        tbLabel.ToolTip = "نام نمایشی";
                        r1.Children.Add(tbLabel);
                        col.Children.Add(r1);

                        // Row 2: target path + browse button
                        var r2 = new DockPanel();
                        var browse = GadgetAssets.SettingsPill("انتخاب فایل…", false, delegate
                        {
                            var dlg = new OpenFileDialog { Title = "انتخاب برنامه یا میانبر", Filter = "برنامه‌ها و میانبرها|*.exe;*.lnk;*.bat;*.cmd|همه فایل‌ها|*.*", DereferenceLinks = false };
                            if (dlg.ShowDialog() == true)
                            {
                                it.Target = dlg.FileName;
                                it.IconFile = "";
                                if (String.IsNullOrWhiteSpace(it.Label)) it.Label = IOPath.GetFileNameWithoutExtension(dlg.FileName);
                                SaveItems();
                                RebuildIcons();
                                rebuildEditor();
                            }
                        });
                        DockPanel.SetDock(browse, Dock.Left);
                        r2.Children.Add(browse);

                        var tbTarget = GadgetAssets.SettingsTextBox(it.Target, 0, true, val => { it.Target = val; it.IconFile = ""; SaveItems(); });
                        tbTarget.ToolTip = "مسیر فایل، پوشه یا آدرس برنامه";
                        tbTarget.Margin = new Thickness(6, 0, 0, 0);
                        r2.Children.Add(tbTarget);
                        col.Children.Add(r2);

                        card.Child = col;
                        editorHost.Children.Add(card);
                    }
                };
                rebuildEditor();
                sList.Children.Add(editorHost);

                var actRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                actRow.Children.Add(GadgetAssets.SettingsPill("+ افزودن فایل جدید…", true, delegate
                {
                    var all = EnsureItems();
                    if (all.Count >= 12) return;
                    var dlg = new OpenFileDialog { Title = "انتخاب برنامه یا میانبر", Filter = "برنامه‌ها و میانبرها|*.exe;*.lnk;*.bat;*.cmd|همه فایل‌ها|*.*", DereferenceLinks = false };
                    if (dlg.ShowDialog() == true)
                    {
                        all.Add(new DockItem { Label = IOPath.GetFileNameWithoutExtension(dlg.FileName), Target = dlg.FileName });
                        SaveItems();
                        RebuildIcons();
                        ApplyScale();
                        rebuildEditor();
                    }
                }));
                actRow.Children.Add(GadgetAssets.SettingsPill("+ ردیف دستی", false, delegate
                {
                    var all = EnsureItems();
                    if (all.Count >= 12) return;
                    all.Add(new DockItem { Label = "میانبر جدید", Target = "", Emoji = "🚀" });
                    SaveItems();
                    RebuildIcons();
                    ApplyScale();
                    rebuildEditor();
                }));
                actRow.Children.Add(GadgetAssets.SettingsPill("بازنشانی پیش‌فرض", false, delegate
                {
                    items = new List<DockItem>();
                    foreach (var d in DefaultItems)
                        items.Add(new DockItem { Label = d.Label, Target = d.Target, Emoji = d.Emoji });
                    SaveItems();
                    RebuildIcons();
                    ApplyScale();
                    rebuildEditor();
                }));
                sList.Children.Add(actRow);
                root.Children.Add(sList);

                return GadgetAssets.CreateSettingsWindow("تنظیمات Magnetic Dock", 460, 620, root);
            });
        }
    }
}
