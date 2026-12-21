using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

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
            window.SourceInitialized += delegate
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

        public static Window CreateSettingsWindow(string title, double width, double height, UIElement body)
        {
            var win = new Window
            {
                Title = title,
                Width = width,
                Height = height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = HexBrush("#151923"),
                Foreground = HexBrush("#f1f5f9"),
                FontFamily = Theme.Font,
                FlowDirection = FlowDirection.RightToLeft,
                ShowInTaskbar = false
            };
            ApplyRoundedWindowCorners(win);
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
            var p = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            p.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = HexBrush("#94a3b8"),
                Margin = new Thickness(0, 0, 0, 5)
            });
            return p;
        }

        public static Button SettingsPill(string text, bool active, RoutedEventHandler onClick)
        {
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 5, 5),
                FontSize = 11.5,
                FontFamily = Theme.Font,
                Foreground = active ? HexBrush("#ffffff") : HexBrush("#cbd5e1"),
                Background = active ? HexBrush("#2563eb") : HexBrush("#232938"),
                BorderBrush = active ? HexBrush("#60a5fa") : HexBrush("#334155"),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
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
            { "nimonitor", "nimonitor" },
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
                }
                SkipWs(gsObj, ref i);
                if (i < gsObj.Length && gsObj[i] == ',') i++;
            }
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
