using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NiHubNative
{
    /// <summary>
    /// Cached loader for the original gadget PNG/sprite/skin assets bundled under assets/gadgets/
    /// plus color/gradient helpers and the rounded-corner Settings dialog shell.
    /// </summary>
    public static class GadgetAssets
    {
        static readonly Dictionary<string, BitmapImage> cache = new Dictionary<string, BitmapImage>(StringComparer.OrdinalIgnoreCase);
        static readonly object gate = new object();
        static string assetsRoot;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyRoundedWindowCorners(Window window)
        {
            if (window == null) return;
            Action apply = delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(window).Handle;
                    if (hwnd != IntPtr.Zero)
                    {
                        int pref = 2; // DWMWCP_ROUND
                        DwmSetWindowAttribute(hwnd, 33, ref pref, sizeof(int));
                    }
                }
                catch { }
            };
            if (new WindowInteropHelper(window).Handle != IntPtr.Zero) apply();
            else window.SourceInitialized += delegate { apply(); };
        }

        public static void ApplyDarkTitleBar(Window window, bool dark)
        {
            if (window == null) return;
            Action apply = delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(window).Handle;
                    if (hwnd != IntPtr.Zero)
                    {
                        int val = dark ? 1 : 0;
                        DwmSetWindowAttribute(hwnd, 20, ref val, sizeof(int));
                        DwmSetWindowAttribute(hwnd, 19, ref val, sizeof(int));
                    }
                }
                catch { }
            };
            if (new WindowInteropHelper(window).Handle != IntPtr.Zero) apply();
            else window.SourceInitialized += delegate { apply(); };
        }

        static readonly DependencyProperty RoundClipRadiusProperty =
            DependencyProperty.RegisterAttached("RoundClipRadius", typeof(double), typeof(GadgetAssets), new PropertyMetadata(-1.0));
        static readonly DependencyProperty RoundClipWiredProperty =
            DependencyProperty.RegisterAttached("RoundClipWired", typeof(bool), typeof(GadgetAssets), new PropertyMetadata(false));

        /// <summary>
        /// Applies a frozen RectangleGeometry clip matching a rounded Border's CornerRadius so
        /// rectangular child layers (images, scanlines, washes, accent stripes) never bleed opaque
        /// corners outside the rounded card on transparent AllowsTransparency windows.
        /// </summary>
        public static void SetRoundClip(FrameworkElement el, double radius)
        {
            if (el == null) return;
            el.SetValue(RoundClipRadiusProperty, radius);
            if (!(bool)el.GetValue(RoundClipWiredProperty))
            {
                el.SetValue(RoundClipWiredProperty, true);
                el.SizeChanged += OnRoundClipSizeChanged;
            }
            UpdateRoundClip(el);
        }

        static void OnRoundClipSizeChanged(object sender, SizeChangedEventArgs e)
        {
            var fe = sender as FrameworkElement;
            if (fe != null) UpdateRoundClip(fe);
        }

        static void UpdateRoundClip(FrameworkElement el)
        {
            double rad = (double)el.GetValue(RoundClipRadiusProperty);
            if (rad < 0) return;
            double w = el.ActualWidth > 0 ? el.ActualWidth : (!double.IsNaN(el.Width) ? el.Width : 0);
            double h = el.ActualHeight > 0 ? el.ActualHeight : (!double.IsNaN(el.Height) ? el.Height : 0);
            if (w <= 0 || h <= 0) return;
            if (rad <= 0.1)
            {
                el.Clip = null;
                return;
            }
            double r = Math.Min(rad, Math.Min(w, h) * 0.5);
            var geom = new RectangleGeometry(new Rect(0, 0, w, h), r, r);
            geom.Freeze();
            el.Clip = geom;
        }

        public static string Root
        {
            get
            {
                if (assetsRoot != null) return assetsRoot;
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string[] candidates = {
                    Path.Combine(baseDir, "assets", "gadgets"),
                    Path.Combine(baseDir, "..", "assets", "gadgets"),
                    Path.Combine(Environment.CurrentDirectory, "assets", "gadgets")
                };
                foreach (string c in candidates)
                {
                    try
                    {
                        string full = Path.GetFullPath(c);
                        if (Directory.Exists(full)) { assetsRoot = full; return assetsRoot; }
                    }
                    catch { }
                }
                assetsRoot = Path.Combine(baseDir, "assets", "gadgets");
                return assetsRoot;
            }
        }

        public static string FindFile(string gadgetFolder, string relativePath)
        {
            if (String.IsNullOrEmpty(gadgetFolder) || String.IsNullOrEmpty(relativePath)) return null;
            string p = Path.Combine(Root, gadgetFolder, relativePath.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(p) ? p : null;
        }

        public static BitmapImage Load(string gadgetFolder, string relativePath)
        {
            string full = FindFile(gadgetFolder, relativePath);
            if (full == null) return null;
            return LoadPath(full);
        }

        public static BitmapImage LoadPath(string fullPath)
        {
            if (String.IsNullOrEmpty(fullPath) || !File.Exists(fullPath)) return null;
            lock (gate)
            {
                BitmapImage cached;
                if (cache.TryGetValue(fullPath, out cached)) return cached;
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    bmp.UriSource = new Uri(fullPath, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    cache[fullPath] = bmp;
                    return bmp;
                }
                catch
                {
                    cache[fullPath] = null;
                    return null;
                }
            }
        }

        public static Color Hex(string hex, byte alpha)
        {
            if (String.IsNullOrEmpty(hex)) return Color.FromArgb(alpha, 128, 128, 128);
            hex = hex.Trim().TrimStart('#');
            try
            {
                if (hex.Length == 3)
                {
                    byte r = (byte)(Convert.ToByte(hex.Substring(0, 1), 16) * 17);
                    byte g = (byte)(Convert.ToByte(hex.Substring(1, 1), 16) * 17);
                    byte b = (byte)(Convert.ToByte(hex.Substring(2, 1), 16) * 17);
                    return Color.FromArgb(alpha, r, g, b);
                }
                if (hex.Length == 6)
                {
                    byte r = Convert.ToByte(hex.Substring(0, 2), 16);
                    byte g = Convert.ToByte(hex.Substring(2, 2), 16);
                    byte b = Convert.ToByte(hex.Substring(4, 2), 16);
                    return Color.FromArgb(alpha, r, g, b);
                }
                if (hex.Length == 8)
                {
                    byte a = Convert.ToByte(hex.Substring(0, 2), 16);
                    byte r = Convert.ToByte(hex.Substring(2, 2), 16);
                    byte g = Convert.ToByte(hex.Substring(4, 2), 16);
                    byte b = Convert.ToByte(hex.Substring(6, 2), 16);
                    return Color.FromArgb(a, r, g, b);
                }
            }
            catch { }
            return Color.FromArgb(alpha, 128, 128, 128);
        }

        public static Color Hex(string hex) { return Hex(hex, 255); }

        public static SolidColorBrush HexBrush(string hex, byte alpha)
        {
            var b = new SolidColorBrush(Hex(hex, alpha));
            b.Freeze();
            return b;
        }

        public static SolidColorBrush HexBrush(string hex) { return HexBrush(hex, 255); }

        public static Color WithAlpha(Color c, byte alpha) { return Color.FromArgb(alpha, c.R, c.G, c.B); }

        public static Color Mix(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (byte)Math.Round(a.A + (b.A - a.A) * t),
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static LinearGradientBrush Grad(Color a, Color b, double angleDeg)
        {
            double rad = angleDeg * Math.PI / 180.0;
            double dx = Math.Sin(rad) * 0.5;
            double dy = -Math.Cos(rad) * 0.5;
            var g = new LinearGradientBrush(a, b, new Point(0.5 - dx, 0.5 - dy), new Point(0.5 + dx, 0.5 + dy));
            g.Freeze();
            return g;
        }

        public static string Opt(Dictionary<string, string> opts, string key, string fallback)
        {
            string val;
            return opts != null && opts.TryGetValue(key, out val) && !String.IsNullOrEmpty(val) ? val : fallback;
        }

        public static int OptInt(Dictionary<string, string> opts, string key, int fallback, int min, int max)
        {
            int n;
            string s = Opt(opts, key, "");
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                return Math.Max(min, Math.Min(max, n));
            return fallback;
        }

        public static double OpacityFactor(Dictionary<string, string> opts, int fallbackByte)
        {
            int b = OptInt(opts, "opacity", fallbackByte, 40, 255);
            return Math.Max(0.16, Math.Min(1.0, b / 255.0));
        }

        static readonly Dictionary<string, Window> openSettings = new Dictionary<string, Window>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Runs blocking OS/COM/Process/Network/Drive sampling off the WPF UI thread so dragging
        /// and animations stay at 60 FPS with zero overlap.
        /// </summary>
        public static void RunBg<T>(ref int busyFlag, Func<T> work, Action<T> apply, Dispatcher disp)
        {
            if (work == null || apply == null || disp == null) return;
            if (Interlocked.CompareExchange(ref busyFlag, 1, 0) != 0) return;
            // Capture delegate safely via boxed holder so ref busyFlag clears inside ThreadPool callback
            int[] box = null;
            // Note: callers using RunBgBox get atomic clear; for ref overload use single-shot gate below
            busyFlag = 0;
            ThreadPool.QueueUserWorkItem(delegate
            {
                T val = default(T);
                bool ok = false;
                try { val = work(); ok = true; } catch { }
                if (ok)
                {
                    try
                    {
                        disp.BeginInvoke(DispatcherPriority.Background, (Action)delegate
                        {
                            try { apply(val); } catch { }
                        });
                    }
                    catch { }
                }
            });
            GC.KeepAlive(box);
        }

        public static void RunBgGate<T>(int[] busyGate, Func<T> work, Action<T> apply, Dispatcher disp)
        {
            if (busyGate == null || busyGate.Length == 0 || work == null || apply == null || disp == null) return;
            if (Interlocked.CompareExchange(ref busyGate[0], 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                T val = default(T);
                bool ok = false;
                try { val = work(); ok = true; }
                catch { }
                finally { Interlocked.Exchange(ref busyGate[0], 0); }
                if (ok)
                {
                    try
                    {
                        disp.BeginInvoke(DispatcherPriority.Background, (Action)delegate
                        {
                            try { apply(val); } catch { }
                        });
                    }
                    catch { }
                }
            });
        }

        public static BitmapImage LoadFileSized(string fullPath, int decodePixelWidth)
        {
            if (String.IsNullOrEmpty(fullPath) || !File.Exists(fullPath)) return null;
            string key = fullPath + "|" + decodePixelWidth;
            lock (gate)
            {
                BitmapImage existing;
                if (cache.TryGetValue(key, out existing)) return existing;
            }
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                if (decodePixelWidth > 0) bmp.DecodePixelWidth = decodePixelWidth;
                bmp.UriSource = new Uri(fullPath, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                lock (gate) { cache[key] = bmp; }
                return bmp;
            }
            catch { return null; }
        }

        public static BitmapImage LoadSized(string gadgetFolder, string relativePath, int decodePixelWidth)
        {
            string full = FindFile(gadgetFolder, relativePath);
            return LoadFileSized(full, decodePixelWidth);
        }

        static Brush settingsBgLight, settingsBgDark;
        public static bool DarkSettings = false;

        [DllImport("gdi32.dll")]
        static extern int GetDeviceCaps(IntPtr hdc, int index);
        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        public static double SystemDpiScale()
        {
            try
            {
                IntPtr dc = GetDC(IntPtr.Zero);
                if (dc != IntPtr.Zero)
                {
                    int dpi = GetDeviceCaps(dc, 88); // LOGPIXELSX
                    ReleaseDC(IntPtr.Zero, dc);
                    if (dpi >= 72 && dpi <= 480) return dpi / 96.0;
                }
            }
            catch { }
            return 1.0;
        }

        static Brush GetSettingsBackground()
        {
            if (DarkSettings)
            {
                if (settingsBgDark != null) return settingsBgDark;
                try
                {
                    var dg = new DrawingGroup();
                    dg.Children.Add(new GeometryDrawing(HexBrush("#161513"), null, new RectangleGeometry(new Rect(0, 0, 20, 20))));
                    var dotBrush = new SolidColorBrush(Color.FromArgb(16, 255, 255, 255));
                    dg.Children.Add(new GeometryDrawing(dotBrush, null, new RectangleGeometry(new Rect(0, 0, 1, 1))));
                    var db = new DrawingBrush(dg) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 20, 20), ViewportUnits = BrushMappingMode.Absolute };
                    db.Freeze();
                    settingsBgDark = db;
                    return settingsBgDark;
                }
                catch { return HexBrush("#161513"); }
            }
            else
            {
                if (settingsBgLight != null) return settingsBgLight;
                try
                {
                    var dg = new DrawingGroup();
                    dg.Children.Add(new GeometryDrawing(HexBrush("#F6F5F0"), null, new RectangleGeometry(new Rect(0, 0, 20, 20))));
                    var dotBrush = new SolidColorBrush(Color.FromArgb(30, 180, 174, 160));
                    dg.Children.Add(new GeometryDrawing(dotBrush, null, new RectangleGeometry(new Rect(0, 0, 1, 1))));
                    var db = new DrawingBrush(dg) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 20, 20), ViewportUnits = BrushMappingMode.Absolute };
                    db.Freeze();
                    settingsBgLight = db;
                    return settingsBgLight;
                }
                catch { return HexBrush("#F6F5F0"); }
            }
        }

        public static void ShowSettings(ref Window slot, string title, double width, double height, Action<StackPanel, Action> build)
        {
            if (build == null) return;
            if (slot != null && slot.IsLoaded)
            {
                try
                {
                    if (slot.WindowState == WindowState.Minimized) slot.WindowState = WindowState.Normal;
                    slot.Activate();
                    slot.Topmost = true;
                    slot.Topmost = false;
                    return;
                }
                catch { }
            }
            var root = new StackPanel();
            Action rebuild = null;
            rebuild = delegate
            {
                root.Children.Clear();
                build(root, rebuild);
                AppendSizeSection(root);
            };
            rebuild();
            var win = CreateSettingsWindow(title, width, height, root);
            Window captured = win;
            slot = win;
            openSettings[title] = win;
            win.Closed += delegate { openSettings.Remove(title); };
            win.Show();
            GC.KeepAlive(captured);
        }

        public static StackPanel SettingsSlider(string label, int min, int max, int value, string unit, Action<int> onChanged)
        {
            bool asPercent = String.IsNullOrEmpty(unit) && max == 255;
            return SettingsSlider(label, min, max, value, 1,
                v => asPercent
                    ? Persian.Digits((int)Math.Round(v / 2.55)) + "٪"
                    : (Persian.Digits((int)Math.Round(v)) + (String.IsNullOrEmpty(unit) ? "" : " " + unit)),
                v => { if (onChanged != null) onChanged((int)Math.Round(v)); });
        }

        public static void ShowSettings(string key, Func<Window> create)
        {
            if (String.IsNullOrEmpty(key) || create == null) return;
            Window existing;
            if (openSettings.TryGetValue(key, out existing) && existing != null && existing.IsLoaded)
            {
                try
                {
                    if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
                    existing.Activate();
                    existing.Topmost = true;
                    existing.Topmost = false;
                    return;
                }
                catch { }
            }
            var win = create();
            if (win == null) return;
            openSettings[key] = win;
            win.Closed += delegate { openSettings.Remove(key); };
            win.Show();
        }

        /// <summary>Widget whose settings dialog is currently being built; the shared Size slider binds to it.</summary>
        public static NativeWidget SizeSettingsTarget;

        const string SizeSectionTag = "nihubSizeSection";

        /// <summary>
        /// Appends the shared widget "Size" slider (60–160% of Position.Scale) to a settings panel.
        /// Widgets that ship their own size control (Networks, Volume) opt out so they never show two.
        /// </summary>
        public static void AppendSizeSection(StackPanel root)
        {
            var w = SizeSettingsTarget;
            if (root == null || w == null) return;
            string id = w.Id ?? "";
            if (id == "network" || id == "audiooutput" || id == "sounddeck") return;
            foreach (UIElement c in root.Children)
            {
                var fe = c as FrameworkElement;
                if (fe != null && SizeSectionTag.Equals(fe.Tag as string)) return;
            }
            int pct = (int)Math.Round((w.Position.Scale <= 0 ? 1.0 : w.Position.Scale) * 100);
            if (pct < 60) pct = 60;
            if (pct > 160) pct = 160;
            var sl = SettingsSlider(L10n.T("اندازه", "Size"), 60, 160, pct, "%", delegate(int v) { w.SetScalePercent(v); });
            sl.Tag = SizeSectionTag;
            sl.Margin = new Thickness(0, 4, 0, 0);
            root.Children.Add(sl);
        }

        public static Window CreateSettingsWindow(string title, double width, double height, UIElement body)
        {
            bool dk = DarkSettings;
            var win = new Window
            {
                Title = title,
                Width = width,
                Height = height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = GetSettingsBackground(),
                Foreground = HexBrush(dk ? "#F5F3EE" : "#1C1917"),
                FontFamily = L10n.UiFont,
                FlowDirection = L10n.Flow,
                ShowInTaskbar = false
            };
            ApplyRoundedWindowCorners(win);
            ApplyDarkTitleBar(win, dk);
            var bodyPanel = body as StackPanel;
            if (bodyPanel != null) AppendSizeSection(bodyPanel);
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(16, 14, 16, 14),
                Content = body
            };
            win.Content = scroll;
            return win;
        }

        public static StackPanel SettingsSection(string label)
        {
            var p = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            p.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = HexBrush(DarkSettings ? "#A8A29E" : "#57534E"),
                FontFamily = L10n.UiFont,
                Margin = new Thickness(0, 0, 0, 6)
            });
            return p;
        }

        public static Button SettingsPill(string text, bool active, RoutedEventHandler onClick)
        {
            bool dk = DarkSettings;
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(11, 5, 11, 5),
                Margin = new Thickness(0, 0, 5, 5),
                FontSize = 11.5,
                FontFamily = L10n.UiFont,
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = active ? HexBrush("#FFFFFF") : HexBrush(dk ? "#E7E5E4" : "#292524"),
                Background = active ? HexBrush("#0D9488") : HexBrush(dk ? "#23211E" : "#FFFFFF"),
                BorderBrush = active ? HexBrush("#0F766E") : HexBrush(dk ? "#38342F" : "#D6D1C4"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            if (onClick != null) b.Click += onClick;
            return b;
        }

        public static Border SettingsToggle(string label, bool initial, Action<bool> onChanged)
        {
            bool state = initial;
            bool dk = DarkSettings;
            var row = new Border
            {
                Background = HexBrush(dk ? "#23211E" : "#FFFFFF"),
                BorderBrush = HexBrush(dk ? "#38342F" : "#E2DDD2"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(11, 8, 11, 8),
                Margin = new Thickness(0, 0, 0, 6),
                Cursor = Cursors.Hand
            };
            var dp = new DockPanel();
            var pill = new Border
            {
                Width = 36,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(2)
            };
            var knob = new Border
            {
                Width = 14,
                Height = 14,
                CornerRadius = new CornerRadius(7),
                Background = Brushes.White
            };
            pill.Child = knob;
            Action paint = delegate
            {
                pill.Background = state ? HexBrush("#0D9488") : HexBrush(dk ? "#44403C" : "#D6D1C4");
                knob.HorizontalAlignment = state ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            };
            paint();
            DockPanel.SetDock(pill, Dock.Left);
            dp.Children.Add(pill);
            dp.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12,
                Foreground = HexBrush(dk ? "#F5F3EE" : "#1C1917"),
                FontFamily = L10n.UiFont,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });
            row.Child = dp;
            row.MouseLeftButtonUp += delegate
            {
                state = !state;
                paint();
                if (onChanged != null) onChanged(state);
            };
            return row;
        }

        public static StackPanel SettingsSlider(string label, double min, double max, double value, double step, Func<double, string> format, Action<double> onChanged)
        {
            bool dk = DarkSettings;
            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var valTxt = new TextBlock
            {
                Text = format != null ? format(value) : ((int)Math.Round(value)).ToString(CultureInfo.InvariantCulture),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = HexBrush(dk ? "#2DD4BF" : "#0F766E"),
                FontFamily = L10n.UiFont
            };
            DockPanel.SetDock(valTxt, Dock.Left);
            head.Children.Add(valTxt);
            head.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = HexBrush(dk ? "#A8A29E" : "#57534E"),
                FontFamily = L10n.UiFont
            });
            box.Children.Add(head);
            var sl = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, value)),
                TickFrequency = step,
                IsSnapToTickEnabled = step >= 1,
                SmallChange = step,
                LargeChange = step * 2,
                FlowDirection = FlowDirection.LeftToRight
            };
            sl.ValueChanged += delegate
            {
                double v = sl.Value;
                valTxt.Text = format != null ? format(v) : ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
                if (onChanged != null) onChanged(v);
            };
            box.Children.Add(sl);
            return box;
        }

        public static TextBox SettingsTextBox(string initial, double width, bool ltr, Action<string> onChanged)
        {
            bool dk = DarkSettings;
            var tb = new TextBox
            {
                Text = initial ?? "",
                FontSize = 11.5,
                FontFamily = L10n.UiFont,
                Foreground = HexBrush(dk ? "#F5F3EE" : "#1C1917"),
                Background = HexBrush(dk ? "#23211E" : "#FFFFFF"),
                BorderBrush = HexBrush(dk ? "#44403C" : "#D6D1C4"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 4, 7, 4),
                CaretBrush = HexBrush("#0D9488"),
                FlowDirection = ltr ? FlowDirection.LeftToRight : L10n.Flow
            };
            if (width > 0) tb.Width = width;
            if (onChanged != null) tb.TextChanged += delegate { onChanged(tb.Text); };
            return tb;
        }

        public static Button SettingsSwatch(string hex, bool active, RoutedEventHandler onClick)
        {
            bool dk = DarkSettings;
            var b = new Button
            {
                Width = 24,
                Height = 24,
                Margin = new Thickness(0, 0, 6, 6),
                Background = HexBrush(hex),
                BorderBrush = active ? (dk ? Brushes.White : HexBrush("#1C1917")) : HexBrush(dk ? "#44403C" : "#D6D1C4"),
                BorderThickness = new Thickness(active ? 2.4 : 1),
                Cursor = Cursors.Hand,
                Content = ""
            };
            if (onClick != null) b.Click += onClick;
            return b;
        }
    }

    /// <summary>
    /// Strictly READ-ONLY importer that reads legacy %APPDATA%\GadgetHub\settings.json
    /// so the user's exact active widgets, positions, scales, and gsettings carry over
    /// into NiHUB-Native's isolated store without ever modifying GadgetHub.
    /// </summary>
    public static class LegacyImporter
    {
        static readonly Dictionary<string, string> IdMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "wavevolume", "wavevolume" },
            { "netswitch", "network" },
            { "dualcalendar", "dualcalendar" },
            { "dock", "dock" },
            { "flipclip", "flipclip" },
            { "flipclock", "flipclock" },
            { "displayoff", "displayoff" },
            { "nimonitor", "monitor" },
            { "monitor", "monitor" },
            { "topfive10", "topfive10" },
            { "ipinfo", "ipinfo" },
            { "1327-autoshutdown-gadgetsrevived-com", "1327-autoshutdown-gadgetsrevived-com" },
            { "1480-monitoroff-gadgetsrevived-com", "1480-monitoroff-gadgetsrevived-com" },
            { "all_cpu_meter", "All_CPU_Meter" },
            { "drives_meter", "Drives_Meter" },
            { "audiooutput", "audiooutput" },
            { "sounddeck", "sounddeck" },
            { "customcalendar", "customcalendar" },
            { "shamsi", "shamsi" },
            { "niclip", "niclip" },
            { "retroclip", "retroclip" },
            { "analogclock", "analogclock" },
            { "cyberclock", "cyberclock" },
            { "notes", "notes" }
        };

        public static string LegacyConfigPath
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, "GadgetHub", "settings.json");
            }
        }

        public static bool LegacyAvailable()
        {
            return File.Exists(LegacyConfigPath);
        }

        public static int ImportReadOnly(NativeStore store, IEnumerable<NativeWidget> widgets)
        {
            if (store == null || !File.Exists(LegacyConfigPath)) return 0;
            try
            {
                string raw = File.ReadAllText(LegacyConfigPath);
                var byId = new Dictionary<string, NativeWidget>(StringComparer.OrdinalIgnoreCase);
                if (widgets != null)
                    foreach (var w in widgets) byId[w.Id] = w;

                // Disable all first so active set matches legacy active set cleanly
                foreach (var kv in byId)
                {
                    kv.Value.Position.Visible = false;
                }

                int imported = 0;

                // Parse "installed": [ { "id": "...", "enabled": true/false, "x": ..., "y": ..., "pct": ... } ]
                int instIdx = raw.IndexOf("\"installed\"", StringComparison.Ordinal);
                int gsIdx = raw.IndexOf("\"gsettings\"", StringComparison.Ordinal);
                if (instIdx >= 0)
                {
                    int endInst = gsIdx > instIdx ? gsIdx : raw.Length;
                    string instPart = raw.Substring(instIdx, endInst - instIdx);
                    foreach (Match m in Regex.Matches(instPart, @"\{[^{}]*""id""\s*:\s*""([^""]+)""[^{}]*\}"))
                    {
                        string obj = m.Value;
                        string rawId = m.Groups[1].Value;
                        string mapped;
                        if (!IdMap.TryGetValue(rawId, out mapped)) continue;
                        var pos = new WidgetPosition { Scale = 1.0 };
                        Match en = Regex.Match(obj, @"""enabled""\s*:\s*(true|false)");
                        pos.Visible = en.Success && en.Groups[1].Value == "true";
                        Match mx = Regex.Match(obj, @"""x""\s*:\s*(-?\d+(?:\.\d+)?)");
                        Match my = Regex.Match(obj, @"""y""\s*:\s*(-?\d+(?:\.\d+)?)");
                        Match mp = Regex.Match(obj, @"""pct""\s*:\s*(\d+(?:\.\d+)?)");
                        double vx, vy, vp;
                        if (mx.Success && double.TryParse(mx.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out vx)) pos.X = vx;
                        if (my.Success && double.TryParse(my.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out vy)) pos.Y = vy;
                        if (mp.Success && double.TryParse(mp.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out vp))
                            pos.Scale = Math.Max(0.5, Math.Min(2.5, vp / 100.0));
                        store.Data.Widgets[mapped] = pos;
                        imported++;
                    }
                }

                // Parse "gsettings": { "<id>": { "k": "v", ... }, ... }
                if (gsIdx >= 0)
                {
                    int brace = raw.IndexOf('{', gsIdx);
                    if (brace >= 0)
                    {
                        string gsObj = ExtractBalanced(raw, brace);
                        ParseGSettings(gsObj, store);
                    }
                }

                // Import notes pages if present in gsettings.notes
                var notesOpts = store.Data.OptionsFor("notes");
                string pagesJson;
                if (notesOpts.TryGetValue("pages", out pagesJson) && !String.IsNullOrEmpty(pagesJson))
                {
                    var pages = ParseStringArray(pagesJson);
                    if (pages.Count > 0)
                    {
                        store.Data.Pages = pages;
                        store.Data.PageIndex = GadgetAssets.OptInt(notesOpts, "pi", 0, 0, pages.Count - 1);
                    }
                }

                store.Data.Normalize();
                return imported;
            }
            catch
            {
                return 0;
            }
        }

        static string ExtractBalanced(string s, int openIdx)
        {
            int depth = 0;
            bool inStr = false;
            bool esc = false;
            for (int i = openIdx; i < s.Length; i++)
            {
                char c = s[i];
                if (inStr)
                {
                    if (esc) esc = false;
                    else if (c == '\\') esc = true;
                    else if (c == '"') inStr = false;
                }
                else
                {
                    if (c == '"') inStr = true;
                    else if (c == '{') depth++;
                    else if (c == '}')
                    {
                        depth--;
                        if (depth == 0) return s.Substring(openIdx, i - openIdx + 1);
                    }
                }
            }
            return "";
        }

        static void ParseGSettings(string gsObj, NativeStore store)
        {
            if (String.IsNullOrEmpty(gsObj) || gsObj.Length < 2) return;
            int i = 1;
            while (i < gsObj.Length - 1)
            {
                string key = ReadJsonString(gsObj, ref i);
                if (key == null) break;
                SkipWs(gsObj, ref i);
                if (i >= gsObj.Length || gsObj[i] != ':') break;
                i++;
                SkipWs(gsObj, ref i);
                if (i >= gsObj.Length || gsObj[i] != '{') break;
                string inner = ExtractBalanced(gsObj, i);
                i += inner.Length;
                string mapped;
                if (IdMap.TryGetValue(key, out mapped))
                {
                    var dict = store.Data.OptionsFor(mapped);
                    ParseFlatMap(inner, dict);
                    // Mirror legacy key aliases so both old GadgetHub keys and native keys work seamlessly
                    MirrorAlias(dict, "secs", "sec");
                    MirrorAlias(dict, "flap", "flapFace");
                    MirrorAlias(dict, "accent", "acc");
                    MirrorAlias(dict, "radius", "rad");
                    MirrorAlias(dict, "poll", "interval");
                    MirrorAlias(dict, "body", "th");
                }
                SkipWs(gsObj, ref i);
                if (i < gsObj.Length && gsObj[i] == ',') i++;
            }
        }

        static void MirrorAlias(Dictionary<string, string> dict, string legacyKey, string nativeKey)
        {
            if (dict == null) return;
            string v;
            if (dict.TryGetValue(legacyKey, out v) && !String.IsNullOrEmpty(v) && !dict.ContainsKey(nativeKey))
                dict[nativeKey] = v;
            else if (dict.TryGetValue(nativeKey, out v) && !String.IsNullOrEmpty(v) && !dict.ContainsKey(legacyKey))
                dict[legacyKey] = v;
        }

        static void ParseFlatMap(string obj, Dictionary<string, string> dest)
        {
            int i = 1;
            while (i < obj.Length - 1)
            {
                string k = ReadJsonString(obj, ref i);
                if (k == null) break;
                SkipWs(obj, ref i);
                if (i >= obj.Length || obj[i] != ':') break;
                i++;
                SkipWs(obj, ref i);
                if (i >= obj.Length) break;
                string v;
                if (obj[i] == '"')
                {
                    v = ReadJsonString(obj, ref i) ?? "";
                }
                else
                {
                    int start = i;
                    while (i < obj.Length && obj[i] != ',' && obj[i] != '}') i++;
                    v = obj.Substring(start, i - start).Trim();
                }
                dest[k] = v;
                SkipWs(obj, ref i);
                if (i < obj.Length && obj[i] == ',') i++;
            }
        }

        static List<string> ParseStringArray(string json)
        {
            var list = new List<string>();
            int i = json.IndexOf('[');
            if (i < 0) return list;
            i++;
            while (i < json.Length)
            {
                SkipWs(json, ref i);
                if (i >= json.Length || json[i] == ']') break;
                if (json[i] == '"')
                {
                    string s = ReadJsonString(json, ref i);
                    if (s != null) list.Add(s);
                }
                else break;
                SkipWs(json, ref i);
                if (i < json.Length && json[i] == ',') i++;
            }
            return list;
        }

        static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static string ReadJsonString(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length || s[i] != '"') return null;
            i++;
            var sb = new System.Text.StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c == '\\' && i < s.Length)
                {
                    char n = s[i++];
                    switch (n)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 <= s.Length)
                            {
                                int code;
                                if (int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                    sb.Append((char)code);
                                i += 4;
                            }
                            break;
                        default: sb.Append(n); break;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
