using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NiHubNative
{
    public abstract class UtilityWidget : NativeWidget
    {
        protected UtilityWidget(NativeStore store) : base(store) { }
        protected override bool InitiallyVisible { get { return false; } }

        protected static TextBlock L(string value, double size, Brush color, bool bold)
        {
            return Theme.Label(value, size, color, bold);
        }

        protected static Button Flat(string caption, Action click)
        {
            var button = Theme.IconButton(caption, caption, 28, delegate { click(); });
            button.Width = Double.NaN;
            button.Padding = new Thickness(9, 0, 9, 0);
            button.MinWidth = 34;
            button.FontSize = 11.5;
            button.Foreground = Theme.Text;
            button.Background = Theme.CardAlt;
            button.BorderBrush = new SolidColorBrush(Color.FromArgb(56, 255, 255, 255));
            button.BorderThickness = new Thickness(1);
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.Content = caption;
            return button;
        }
    }

    /// <summary>
    /// Exact native recreation of TopFive10.gadget using the REAL PNG skin assets
    /// (orb/red/green/blue/purple _back_b.png + _back_b_.png + usage48.png) at 130x80 Viewbox scaled to 173x123!
    /// </summary>
    public sealed class TopFiveWidget : UtilityWidget
    {
        static readonly string[] BackKeys = { "orb", "red", "green", "blue", "purple" };
        static readonly string[] BackNames = { "سیاه", "قرمز", "سبز", "آبی", "بنفش" };

        public override string Id { get { return "topfive10"; } }
        public override string Title { get { return "Top 5"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(173, 123); } }
        protected override int DefaultRow { get { return 10; } }

        readonly Dictionary<int, TimeSpan> previous = new Dictionary<int, TimeSpan>();
        DateTime previousStamp = DateTime.MinValue;
        StackPanel rows;
        Image bgImg, iconImg;
        Grid rootGrid;
        DispatcherTimer pollTimer;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string BackKey { get { return GadgetAssets.Opt(Opts, "back", "purple"); } }
        int IntervalSec { get { return GadgetAssets.OptInt(Opts, "interval", 3, 1, 30); } }

        public bool ByMemory
        {
            get { return GadgetAssets.Opt(Opts, "mod", "0") == "1"; }
            set { Opts["mod"] = value ? "1" : "0"; ScheduleSave(); Refresh(); }
        }

        public int RenderedRowCount { get { return rows != null ? rows.Children.Count : 0; } }

        public TopFiveWidget(NativeStore store) : base(store) { }

        protected override void PopulateContextMenu(ContextMenu menu)
        {
            menu.Items.Add(MenuOption("حالت پردازنده (CPU)", delegate { ByMemory = false; }));
            menu.Items.Add(MenuOption("حالت حافظه (RAM)", delegate { ByMemory = true; }));
            menu.Items.Add(MenuOption("باز کردن Task Manager", delegate { try { Process.Start("taskmgr.exe"); } catch { } }));
        }

        protected override UIElement BuildContent()
        {
            rootGrid = new Grid { Width = 173, Height = 123, FlowDirection = FlowDirection.LeftToRight };
            var vb = new Viewbox { Stretch = Stretch.Fill };
            var canvas = new Canvas { Width = 130, Height = 80, ClipToBounds = true };

            bgImg = new Image { Width = 130, Height = 80, Stretch = Stretch.Fill, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(bgImg, BitmapScalingMode.HighQuality);
            canvas.Children.Add(bgImg);

            iconImg = new Image
            {
                Source = GadgetAssets.Load("TopFive10.gadget", "usage48.png"),
                Width = 11, Height = 11, Stretch = Stretch.Uniform,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(iconImg, 9); Canvas.SetTop(iconImg, 6.5);
            canvas.Children.Add(iconImg);

            var title = new TextBlock
            {
                Text = "Top 5",
                FontFamily = new FontFamily("Segoe UI, Arial"),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Cursor = Cursors.Hand,
                ToolTip = "کلیک برای جابجایی CPU / RAM · دوبار کلیک برای Task Manager"
            };
            title.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) { try { Process.Start("taskmgr.exe"); } catch { } return; }
                e.Handled = true;
                ByMemory = !ByMemory;
            };
            Canvas.SetLeft(title, 26); Canvas.SetTop(title, 5);
            canvas.Children.Add(title);

            rows = new StackPanel { Width = 116 };
            Canvas.SetLeft(rows, 7); Canvas.SetTop(rows, 19);
            canvas.Children.Add(rows);

            canvas.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) { try { Process.Start("taskmgr.exe"); } catch { } }
            };

            vb.Child = canvas;
            rootGrid.Children.Add(vb);

            ApplySkin();
            Refresh();
            pollTimer = WhileVisible(TimeSpan.FromSeconds(IntervalSec), Refresh);
            return rootGrid;
        }

        void ApplySkin()
        {
            string b = BackKey;
            if (Array.IndexOf(BackKeys, b) < 0) b = "purple";
            bgImg.Source = GadgetAssets.Load("TopFive10.gadget", b + "_back_b.png")
                ?? GadgetAssets.Load("TopFive10.gadget", "orb_back_b.png");
            rootGrid.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
            if (pollTimer != null) pollTimer.Interval = TimeSpan.FromSeconds(IntervalSec);
        }

        sealed class ProcSample { public string Name; public double Cpu; public double MemMiB; }

        public void Refresh()
        {
            if (rows == null) return;
            DateTime now = DateTime.UtcNow;
            double seconds = previousStamp == DateTime.MinValue ? 0 : (now - previousStamp).TotalSeconds;
            Process[] all;
            try { all = Process.GetProcesses(); } catch { return; }
            var samples = new List<ProcSample>();
            var reading = new Dictionary<int, TimeSpan>();
            foreach (Process p in all)
            {
                try
                {
                    if (p.Id == 0) continue;
                    double mem = p.WorkingSet64 / 1048576.0;
                    double cpu = 0;
                    try
                    {
                        TimeSpan t = p.TotalProcessorTime;
                        reading[p.Id] = t;
                        TimeSpan prev;
                        if (seconds > 0.05 && previous.TryGetValue(p.Id, out prev))
                            cpu = Math.Min(100.0, Math.Max(0, (t - prev).TotalSeconds) / seconds / Math.Max(1, Environment.ProcessorCount) * 100.0);
                    }
                    catch { }
                    samples.Add(new ProcSample { Name = p.ProcessName, Cpu = cpu, MemMiB = mem });
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
            previousStamp = now;
            previous.Clear();
            foreach (var kv in reading) previous[kv.Key] = kv.Value;

            bool memMode = ByMemory;
            bool sortByMem = memMode || seconds <= 0.05;
            var top = (sortByMem
                ? samples.OrderByDescending(x => x.MemMiB)
                : samples.OrderByDescending(x => x.Cpu).ThenByDescending(x => x.MemMiB))
                .Take(5).ToList();

            if (!memMode && seconds <= 0.05)
            {
                var quick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
                quick.Tick += delegate { quick.Stop(); Refresh(); };
                quick.Start();
            }

            rows.Children.Clear();
            foreach (ProcSample s in top)
            {
                var line = new DockPanel { Height = 10.6 };

                string valStr;
                if (memMode || seconds <= 0.05)
                    valStr = s.MemMiB >= 1024 ? (s.MemMiB / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + "G" : ((int)Math.Round(s.MemMiB)).ToString(CultureInfo.InvariantCulture) + "M";
                else
                    valStr = ((int)Math.Round(s.Cpu)).ToString(CultureInfo.InvariantCulture) + "%";

                var valTxt = new TextBlock
                {
                    Text = valStr,
                    FontFamily = new FontFamily("Segoe UI, Arial"),
                    FontSize = 7.6,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = GadgetAssets.HexBrush("#e2e8f0"),
                    Width = 28,
                    TextAlignment = TextAlignment.Right
                };
                DockPanel.SetDock(valTxt, Dock.Right);
                line.Children.Add(valTxt);

                var nameTxt = new TextBlock
                {
                    Text = s.Name,
                    FontFamily = new FontFamily("Segoe UI, Arial"),
                    FontSize = 7.6,
                    Foreground = Brushes.White,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                line.Children.Add(nameTxt);
                rows.Children.Add(line);
            }
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();
            var sMod = GadgetAssets.SettingsSection("معیار نمایش");
            var wpMod = new WrapPanel();
            Action rMod = null;
            rMod = delegate
            {
                wpMod.Children.Clear();
                wpMod.Children.Add(GadgetAssets.SettingsPill("پردازنده (CPU)", !ByMemory, delegate { ByMemory = false; rMod(); }));
                wpMod.Children.Add(GadgetAssets.SettingsPill("حافظه (RAM)", ByMemory, delegate { ByMemory = true; rMod(); }));
            };
            rMod();
            sMod.Children.Add(wpMod);
            root.Children.Add(sMod);

            var sBack = GadgetAssets.SettingsSection("پوسته پس‌زمینه");
            var wpBack = new WrapPanel();
            Action rBack = null;
            rBack = delegate
            {
                wpBack.Children.Clear();
                for (int i = 0; i < BackKeys.Length; i++)
                {
                    string k = BackKeys[i];
                    wpBack.Children.Add(GadgetAssets.SettingsPill(BackNames[i], BackKey == k, delegate { Opts["back"] = k; ScheduleSave(); ApplySkin(); rBack(); }));
                }
            };
            rBack();
            sBack.Children.Add(wpBack);
            root.Children.Add(sBack);

            var sInt = GadgetAssets.SettingsSection("بازه به‌روزرسانی (ثانیه)");
            var wpInt = new WrapPanel();
            Action rInt = null;
            rInt = delegate
            {
                wpInt.Children.Clear();
                foreach (int sec in new[] { 1, 2, 3, 5, 10 })
                {
                    int cs = sec;
                    wpInt.Children.Add(GadgetAssets.SettingsPill(Persian.Digits(cs) + " ث", IntervalSec == cs, delegate { Opts["interval"] = cs.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); rInt(); }));
                }
            };
            rInt();
            sInt.Children.Add(wpInt);
            root.Children.Add(sInt);

            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var sl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            sl.ValueChanged += delegate { Opts["opacity"] = ((int)sl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sOp.Children.Add(sl);
            root.Children.Add(sOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات Top 5", 310, 360, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of IP.Gadget (300x150):
    /// WHITE rounded card (#eef2fa outer, #ffffff inner, #c9d2e4 border),
    /// country flag PNG (flagcdn.com/w80/<cc>.png), Country Name + City/Region,
    /// dashed #f6f9ff IP box with big blue Consolas IP + "کپی" button,
    /// ISP/Org + IPv4 + "جزئیات" & "تازه‌سازی" buttons!
    /// </summary>
    public sealed class IpInfoWidget : UtilityWidget
    {
        public override string Id { get { return "ipinfo"; } }
        public override string Title { get { return "IP Info"; } }
        public override string Category { get { return "system"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(300, 150); } }
        protected override int DefaultRow { get { return 11; } }

        Border outerCard;
        Image flagImg;
        TextBlock flagFallback, countryTxt, cityTxt, ipTxt, orgTxt, copyTxt;
        string lastIp = "";
        string lastDetail = "";
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        int PollSec { get { return GadgetAssets.OptInt(Opts, "interval", 300, 30, 3600); } }

        public IpInfoWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            outerCard = new Border
            {
                Width = 300, Height = 150,
                Background = GadgetAssets.HexBrush("#eef2fa"),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(6),
                FlowDirection = FlowDirection.LeftToRight
            };
            var card = new Border
            {
                Background = Brushes.White,
                BorderBrush = GadgetAssets.HexBrush("#c9d2e4"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(10, 8, 10, 8)
            };

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Top row: Flag (left 52x38) + Country & City (right, RTL)
            var top = new DockPanel();
            var flagBox = new Border
            {
                Width = 52, Height = 36,
                CornerRadius = new CornerRadius(6),
                Background = GadgetAssets.HexBrush("#eef2fa"),
                BorderBrush = GadgetAssets.HexBrush("#d8e0ef"),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center
            };
            var fg = new Grid();
            flagFallback = new TextBlock { Text = "🌐", FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            flagImg = new Image { Width = 52, Height = 36, Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(flagImg, BitmapScalingMode.HighQuality);
            fg.Children.Add(flagFallback);
            fg.Children.Add(flagImg);
            flagBox.Child = fg;
            DockPanel.SetDock(flagBox, Dock.Left);
            top.Children.Add(flagBox);

            var geoStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
                FlowDirection = FlowDirection.RightToLeft
            };
            countryTxt = new TextBlock { Text = "در حال بررسی…", FontFamily = Theme.Font, FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = GadgetAssets.HexBrush("#162135"), TextTrimming = TextTrimming.CharacterEllipsis };
            cityTxt = new TextBlock { Text = "اتصال به شبکه", FontFamily = Theme.Font, FontSize = 11, Foreground = GadgetAssets.HexBrush("#5f6d85"), TextTrimming = TextTrimming.CharacterEllipsis };
            geoStack.Children.Add(countryTxt);
            geoStack.Children.Add(cityTxt);
            top.Children.Add(geoStack);
            Grid.SetRow(top, 0);
            grid.Children.Add(top);

            // Middle row: dashed #f6f9ff IP box with "کپی" button on left + big blue Consolas IP
            var ipBoxGrid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            ipBoxGrid.Children.Add(new Rectangle
            {
                RadiusX = 7, RadiusY = 7,
                Fill = GadgetAssets.HexBrush("#f6f9ff"),
                Stroke = GadgetAssets.HexBrush("#b9c3d8"),
                StrokeThickness = 1.1,
                StrokeDashArray = new DoubleCollection { 4, 2.5 }
            });
            var ipRow = new DockPanel { Margin = new Thickness(6, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var copyBtn = new Border
            {
                Background = GadgetAssets.HexBrush("#e7eefc"),
                BorderBrush = GadgetAssets.HexBrush("#c4d4f4"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 3, 8, 3),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            copyTxt = new TextBlock { Text = "کپی", FontFamily = Theme.Font, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = GadgetAssets.HexBrush("#1a56db") };
            copyBtn.Child = copyTxt;
            copyBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (!String.IsNullOrEmpty(lastIp))
                {
                    try { Clipboard.SetText(lastIp); } catch { }
                    copyTxt.Text = "کپی شد ✓";
                    var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                    t.Tick += delegate { t.Stop(); copyTxt.Text = "کپی"; };
                    t.Start();
                }
            };
            DockPanel.SetDock(copyBtn, Dock.Left);
            ipRow.Children.Add(copyBtn);

            ipTxt = new TextBlock
            {
                Text = "…",
                FontFamily = new FontFamily("Consolas, Segoe UI"),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = GadgetAssets.HexBrush("#1652c8"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            ipRow.Children.Add(ipTxt);
            ipBoxGrid.Children.Add(ipRow);
            Grid.SetRow(ipBoxGrid, 1);
            grid.Children.Add(ipBoxGrid);

            // Bottom row: Org/ISP left + "جزئیات" & "تازه‌سازی" buttons right
            var bot = new DockPanel { VerticalAlignment = VerticalAlignment.Bottom };
            var btns = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.RightToLeft };
            btns.Children.Add(SmallWhiteBtn("تازه‌سازی", delegate { Refresh(); }));
            var detBtn = SmallWhiteBtn("جزئیات", ShowDetails);
            detBtn.Margin = new Thickness(4, 0, 0, 0);
            btns.Children.Add(detBtn);
            DockPanel.SetDock(btns, Dock.Right);
            bot.Children.Add(btns);

            orgTxt = new TextBlock
            {
                Text = "IPv4",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10.5,
                Foreground = GadgetAssets.HexBrush("#5f6d85"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 6, 0)
            };
            bot.Children.Add(orgTxt);
            Grid.SetRow(bot, 2);
            grid.Children.Add(bot);

            card.Child = grid;
            outerCard.Child = card;
            outerCard.Opacity = GadgetAssets.OpacityFactor(Opts, 255);

            Refresh();
            WhileVisible(TimeSpan.FromSeconds(PollSec), Refresh);
            return outerCard;
        }

        static Border SmallWhiteBtn(string caption, Action click)
        {
            var b = new Border
            {
                Background = GadgetAssets.HexBrush("#f1f5fd"),
                BorderBrush = GadgetAssets.HexBrush("#cbd5e8"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 2.5, 7, 2.5),
                Cursor = Cursors.Hand
            };
            b.Child = new TextBlock { Text = caption, FontFamily = Theme.Font, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = GadgetAssets.HexBrush("#253655") };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return b;
        }

        void ShowDetails()
        {
            string localIps = String.Join(", ", Dns.GetHostAddresses(Dns.GetHostName()).Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).Select(a => a.ToString()).ToArray());
            string body = "آی‌پی عمومی: " + (String.IsNullOrEmpty(lastIp) ? "—" : lastIp)
                + "\nآی‌پی محلی: " + (String.IsNullOrEmpty(localIps) ? "—" : localIps)
                + "\nنام سیستم: " + Dns.GetHostName()
                + (String.IsNullOrEmpty(lastDetail) ? "" : "\n" + lastDetail);
            MessageBox.Show(this, body, "جزئیات IP Info", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        void Refresh()
        {
            // Show local IP immediately until external resolves
            if (String.IsNullOrEmpty(lastIp))
            {
                string local = Dns.GetHostAddresses(Dns.GetHostName()).Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).Select(a => a.ToString()).FirstOrDefault() ?? "…";
                ipTxt.Text = local;
            }
            var worker = new Thread(delegate()
            {
                string ip = "", country = "", cc = "", city = "", org = "";
                try
                {
                    string json = FetchText("http://ip-api.com/json/?fields=status,country,countryCode,regionName,city,isp,org,query", 4500);
                    if (!String.IsNullOrEmpty(json) && json.Contains("\"success\""))
                    {
                        ip = JsonStr(json, "query");
                        country = JsonStr(json, "country");
                        cc = JsonStr(json, "countryCode");
                        string c = JsonStr(json, "city"), r = JsonStr(json, "regionName");
                        city = !String.IsNullOrEmpty(c) && !String.IsNullOrEmpty(r) && c != r ? (c + "، " + r) : (!String.IsNullOrEmpty(c) ? c : r);
                        org = JsonStr(json, "isp");
                        if (String.IsNullOrEmpty(org)) org = JsonStr(json, "org");
                    }
                    if (String.IsNullOrEmpty(ip))
                    {
                        string j2 = FetchText("https://ipwho.is/", 4500);
                        if (!String.IsNullOrEmpty(j2) && j2.Contains("\"ip\""))
                        {
                            ip = JsonStr(j2, "ip");
                            country = JsonStr(j2, "country");
                            cc = JsonStr(j2, "country_code");
                            city = JsonStr(j2, "city");
                            org = JsonStr(j2, "isp");
                        }
                    }
                    if (String.IsNullOrEmpty(ip))
                    {
                        ip = FetchText("https://api.ipify.org", 4000).Trim();
                    }
                }
                catch { }

                BitmapImage flagBmp = null;
                if (!String.IsNullOrEmpty(cc) && cc.Length == 2)
                {
                    try
                    {
                        byte[] bytes = FetchBytes("https://flagcdn.com/w80/" + cc.ToLowerInvariant() + ".png", 4000);
                        if (bytes != null && bytes.Length > 100)
                        {
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.StreamSource = new MemoryStream(bytes);
                            bmp.EndInit();
                            bmp.Freeze();
                            flagBmp = bmp;
                        }
                    }
                    catch { }
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!String.IsNullOrEmpty(ip))
                    {
                        lastIp = ip;
                        ipTxt.Text = ip;
                    }
                    countryTxt.Text = !String.IsNullOrEmpty(country) ? country : "شبکه محلی";
                    cityTxt.Text = !String.IsNullOrEmpty(city) ? city : Dns.GetHostName();
                    orgTxt.Text = (!String.IsNullOrEmpty(org) ? org + " · " : "") + (ip.Contains(":") ? "IPv6" : "IPv4");
                    lastDetail = "کشور: " + country + " (" + cc + ")\nشهر: " + city + "\nسرویس‌دهنده: " + org;
                    if (flagBmp != null) { flagImg.Source = flagBmp; flagFallback.Visibility = Visibility.Collapsed; }
                }));
            });
            worker.IsBackground = true;
            worker.Start();
        }

        static string FetchText(string url, int timeoutMs)
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = timeoutMs;
                req.UserAgent = "NiHUB/2.0";
                using (var resp = req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream()))
                    return sr.ReadToEnd();
            }
            catch { return ""; }
        }

        static byte[] FetchBytes(string url, int timeoutMs)
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = timeoutMs;
                req.UserAgent = "NiHUB/2.0";
                using (var resp = req.GetResponse())
                using (var ms = new MemoryStream())
                {
                    resp.GetResponseStream().CopyTo(ms);
                    return ms.ToArray();
                }
            }
            catch { return null; }
        }

        static string JsonStr(string json, string key)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"])*)\"");
            return m.Success ? Regex.Unescape(m.Groups[1].Value) : "";
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();
            var sInt = GadgetAssets.SettingsSection("بازه بررسی خودکار");
            var wp = new WrapPanel();
            Action rInt = null;
            rInt = delegate
            {
                wp.Children.Clear();
                foreach (var pair in new[] { new KeyValuePair<string, int>("۱ دقیقه", 60), new KeyValuePair<string, int>("۵ دقیقه", 300), new KeyValuePair<string, int>("۱۵ دقیقه", 900) })
                {
                    int v = pair.Value;
                    wp.Children.Add(GadgetAssets.SettingsPill(pair.Key, PollSec == v, delegate { Opts["interval"] = v.ToString(CultureInfo.InvariantCulture); ScheduleSave(); rInt(); }));
                }
            };
            rInt();
            sInt.Children.Add(wp);
            root.Children.Add(sInt);

            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var sl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            sl.ValueChanged += delegate { Opts["opacity"] = ((int)sl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); outerCard.Opacity = GadgetAssets.OpacityFactor(Opts, 255); };
            sOp.Children.Add(sl);
            root.Children.Add(sOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات IP Info", 300, 240, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of DisplayOff.gadget (170x162):
    /// 5 themes (dark/black/slate/navy/light), 6 accents (red/amber/emerald/blue/violet/white),
    /// 66x66 circular power button + live SVG countdown progress ring, "Display off",
    /// "click to turn off" / live MM:SS countdown, and 4 timer chips (5m, 15m, 30m, 60m)!
    /// </summary>
    public sealed class DisplayOffWidget : UtilityWidget
    {
        static readonly string[] ThemeKeys = { "dark", "black", "slate", "navy", "light" };
        static readonly string[] ThemeNames = { "تیره", "مشکی", "سربی", "سرمه‌ای", "روشن" };
        static readonly string[] ThemeBg = { "#161922", "#090a0e", "#1e2533", "#101a2e", "#f5f5f7" };
        static readonly string[] AccKeys = { "red", "amber", "emerald", "blue", "violet", "white" };
        static readonly string[] AccHex = { "#ef4444", "#f59e0b", "#10b981", "#3b82f6", "#8b5cf6", "#e2e8f0" };

        public override string Id { get { return "displayoff"; } }
        public override string Title { get { return "Display Off"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(170, 162); } }
        protected override int DefaultRow { get { return 12; } }

        const uint WM_SYSCOMMAND = 0x0112;
        static readonly IntPtr HWND_BROADCAST = (IntPtr)0xFFFF;
        const int SC_MONITORPOWER = 0xF170;

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr parameters, IntPtr mode);

        Border card, powerBtn;
        System.Windows.Shapes.Path ringArc, powerIconArc, powerIconBar;
        Ellipse ringTrack;
        TextBlock labelTxt, subTxt;
        readonly List<Border> chips = new List<Border>();
        readonly List<TextBlock> chipTxts = new List<TextBlock>();
        readonly int[] chipMins = { 5, 15, 30, 60 };
        int totalSecs;
        DateTime? targetUtc;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "light"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "accent", "red"); } }
        int RadVal { get { return GadgetAssets.OptInt(Opts, "radius", 10, 0, 24); } }

        public DisplayOffWidget(NativeStore store) : base(store) { }

        public static void TurnOff()
        {
            SendMessage(HWND_BROADCAST, WM_SYSCOMMAND, (IntPtr)SC_MONITORPOWER, (IntPtr)2);
        }

        Color AccColor()
        {
            int i = Array.IndexOf(AccKeys, AccKey);
            return GadgetAssets.Hex(i >= 0 ? AccHex[i] : AccHex[0]);
        }

        protected override UIElement BuildContent()
        {
            card = new Border
            {
                Width = 170, Height = 162,
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1),
                FlowDirection = FlowDirection.LeftToRight
            };

            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            // 66x66 circular power button + progress ring
            var ringHost = new Grid { Width = 66, Height = 66, HorizontalAlignment = HorizontalAlignment.Center };
            powerBtn = new Border
            {
                Width = 58, Height = 58,
                CornerRadius = new CornerRadius(29),
                BorderThickness = new Thickness(1.2),
                Cursor = Cursors.Hand,
                ToolTip = "خاموش کردن نمایشگر (کلیک)"
            };
            var pwrCanvas = new Canvas { Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            powerIconArc = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 9,6.5 A 10,10 0 1 0 19,6.5"),
                StrokeThickness = 2.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            powerIconBar = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 14,3 L 14,13"),
                StrokeThickness = 2.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            pwrCanvas.Children.Add(powerIconArc);
            pwrCanvas.Children.Add(powerIconBar);
            powerBtn.Child = pwrCanvas;
            powerBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (targetUtc.HasValue) { targetUtc = null; UpdateTimerUi(); }
                else TurnOff();
            };

            var svg = new Canvas { Width = 66, Height = 66, IsHitTestVisible = false };
            ringTrack = new Ellipse { Width = 62, Height = 62, StrokeThickness = 2.5 };
            Canvas.SetLeft(ringTrack, 2); Canvas.SetTop(ringTrack, 2);
            svg.Children.Add(ringTrack);
            ringArc = new System.Windows.Shapes.Path { StrokeThickness = 2.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            svg.Children.Add(ringArc);

            ringHost.Children.Add(powerBtn);
            ringHost.Children.Add(svg);
            stack.Children.Add(ringHost);

            labelTxt = new TextBlock
            {
                Text = "Display off",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 7, 0, 0)
            };
            stack.Children.Add(labelTxt);

            subTxt = new TextBlock
            {
                Text = "click to turn off",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 9.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 8)
            };
            stack.Children.Add(subTxt);

            // 4 timer chips: 5m, 15m, 30m, 60m
            var chipRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            chips.Clear(); chipTxts.Clear();
            for (int i = 0; i < chipMins.Length; i++)
            {
                int mins = chipMins[i];
                var txt = new TextBlock { Text = mins + "m", FontFamily = new FontFamily("Segoe UI"), FontSize = 9.5, FontWeight = FontWeights.SemiBold };
                var ch = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(6.5, 2.5, 6.5, 2.5),
                    Margin = new Thickness(2.5, 0, 2.5, 0),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    Child = txt
                };
                ch.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    if (targetUtc.HasValue && totalSecs == mins * 60) { targetUtc = null; }
                    else { totalSecs = mins * 60; targetUtc = DateTime.UtcNow.AddSeconds(totalSecs); }
                    UpdateTimerUi();
                };
                chips.Add(ch);
                chipTxts.Add(txt);
                chipRow.Children.Add(ch);
            }
            stack.Children.Add(chipRow);

            card.Child = stack;
            ApplySkin();
            UpdateTimerUi();
            WhileVisible(TimeSpan.FromMilliseconds(500), UpdateTimerUi);
            return card;
        }

        void ApplySkin()
        {
            int ti = Math.Max(0, Array.IndexOf(ThemeKeys, ThemeKey));
            bool isLight = ThemeKey == "light";
            Color acc = AccColor();
            byte opByte = (byte)GadgetAssets.OptInt(Opts, "opacity", 190, 45, 255);

            Color bgC = GadgetAssets.Hex(ThemeBg[ti], opByte);
            card.Background = new SolidColorBrush(bgC);
            card.CornerRadius = new CornerRadius(RadVal);
            card.BorderBrush = isLight ? GadgetAssets.HexBrush("#0f172a", 28) : GadgetAssets.HexBrush("#ffffff", 28);

            powerBtn.Background = new SolidColorBrush(Color.FromArgb(isLight ? (byte)22 : (byte)32, acc.R, acc.G, acc.B));
            powerBtn.BorderBrush = new SolidColorBrush(Color.FromArgb(145, acc.R, acc.G, acc.B));
            powerIconArc.Stroke = new SolidColorBrush(acc);
            powerIconBar.Stroke = new SolidColorBrush(acc);
            ringTrack.Stroke = isLight ? GadgetAssets.HexBrush("#0f172a", 22) : GadgetAssets.HexBrush("#ffffff", 26);
            ringArc.Stroke = new SolidColorBrush(acc);

            labelTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#f1f5f9");
            subTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#475569" : "#94a3b8");

            for (int i = 0; i < chips.Count; i++)
            {
                bool active = targetUtc.HasValue && totalSecs == chipMins[i] * 60;
                chips[i].Background = active ? new SolidColorBrush(acc) : (isLight ? GadgetAssets.HexBrush("#0f172a", 16) : GadgetAssets.HexBrush("#ffffff", 18));
                chips[i].BorderBrush = active ? new SolidColorBrush(acc) : (isLight ? GadgetAssets.HexBrush("#0f172a", 26) : GadgetAssets.HexBrush("#ffffff", 28));
                chipTxts[i].Foreground = active ? Brushes.White : GadgetAssets.HexBrush(isLight ? "#334155" : "#cbd5e1");
            }
        }

        void UpdateTimerUi()
        {
            if (!targetUtc.HasValue)
            {
                subTxt.Text = "click to turn off";
                ringArc.Data = null;
                ApplySkin();
                return;
            }
            double rem = (targetUtc.Value - DateTime.UtcNow).TotalSeconds;
            if (rem <= 0)
            {
                targetUtc = null;
                ringArc.Data = null;
                subTxt.Text = "click to turn off";
                ApplySkin();
                TurnOff();
                return;
            }
            int mm = (int)(rem / 60);
            int ss = (int)(rem % 60);
            subTxt.Text = mm.ToString("00") + ":" + ss.ToString("00") + " · cancel";
            double frac = Math.Max(0.01, Math.Min(0.999, rem / Math.Max(1, totalSecs)));
            double angle = frac * 360.0;
            double rad = (angle - 90) * Math.PI / 180.0;
            double r = 31, cx = 33, cy = 33;
            double sx = cx, sy = cy - r;
            double ex = cx + r * Math.Cos(rad), ey = cy + r * Math.Sin(rad);
            var fig = new PathFigure { StartPoint = new Point(sx, sy) };
            fig.Segments.Add(new ArcSegment(new Point(ex, ey), new Size(r, r), 0, angle > 180, SweepDirection.Clockwise, true));
            var geom = new PathGeometry();
            geom.Figures.Add(fig);
            ringArc.Data = geom;
            ApplySkin();
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();
            var sTh = GadgetAssets.SettingsSection("پوسته");
            var wpTh = new WrapPanel();
            Action rTh = null;
            rTh = delegate
            {
                wpTh.Children.Clear();
                for (int i = 0; i < ThemeKeys.Length; i++)
                {
                    string k = ThemeKeys[i];
                    wpTh.Children.Add(GadgetAssets.SettingsPill(ThemeNames[i], ThemeKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); rTh(); }));
                }
            };
            rTh();
            sTh.Children.Add(wpTh);
            root.Children.Add(sTh);

            var sAcc = GadgetAssets.SettingsSection("رنگ دکمه");
            var wpAcc = new WrapPanel();
            Action rAcc = null;
            rAcc = delegate
            {
                wpAcc.Children.Clear();
                for (int i = 0; i < AccKeys.Length; i++)
                {
                    string k = AccKeys[i];
                    bool sel = AccKey == k;
                    var b = new Button
                    {
                        Width = 26, Height = 26, Margin = new Thickness(0, 0, 6, 6),
                        Background = GadgetAssets.HexBrush(AccHex[i]),
                        BorderBrush = sel ? Brushes.White : GadgetAssets.HexBrush("#ffffff", 70),
                        BorderThickness = new Thickness(sel ? 2.5 : 1), Cursor = Cursors.Hand
                    };
                    b.Click += delegate { Opts["accent"] = k; ScheduleSave(); ApplySkin(); rAcc(); };
                    wpAcc.Children.Add(b);
                }
            };
            rAcc();
            sAcc.Children.Add(wpAcc);
            root.Children.Add(sAcc);

            var sRad = GadgetAssets.SettingsSection("گردی گوشه و شفافیت");
            var slR = new Slider { Minimum = 0, Maximum = 24, Value = RadVal, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 6) };
            slR.ValueChanged += delegate { Opts["radius"] = ((int)slR.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            var slO = new Slider { Minimum = 45, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 190, 45, 255), FlowDirection = FlowDirection.LeftToRight };
            slO.ValueChanged += delegate { Opts["opacity"] = ((int)slO.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sRad.Children.Add(slR);
            sRad.Children.Add(slO);
            root.Children.Add(sRad);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات Display Off", 310, 350, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of 1327_autoshutdown_gadgetsrevived.com.gadget
    /// using ALL 41 REAL PNG skins (skins/back.png, back1..40.png), REAL button sprites
    /// (Five_H / Five_S / Six with Normal + Hover + Down PNGs!), status indicator PNGs, and timer!
    /// </summary>
    public sealed class AutoShutdownWidget : UtilityWidget
    {
        const string Folder = "1327_autoshutdown_gadgetsrevived.com.gadget";

        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

        public override string Id { get { return "1327-autoshutdown-gadgetsrevived-com"; } }
        public override string Title { get { return "AutoShutdown"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(241, 130); } }
        protected override int DefaultRow { get { return 13; } }

        Grid rootGrid;
        Image skinImg, statusImg;
        TextBlock atTxt, countTxt;
        StackPanel btnBar;
        DateTime? scheduledUtc;
        string scheduledAction = "shutdown";
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        int SkinIndex { get { return GadgetAssets.OptInt(Opts, "CurrSkin", 4, 0, 40); } }
        string ButtonSet { get { return GadgetAssets.Opt(Opts, "chkButton", "Five_H"); } }

        public AutoShutdownWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            rootGrid = new Grid { Width = 241, Height = 130, FlowDirection = FlowDirection.LeftToRight };
            var vb = new Viewbox { Stretch = Stretch.Fill };
            var canvas = new Canvas { Width = 130, Height = 70, ClipToBounds = true };

            skinImg = new Image { Width = 130, Height = 70, Stretch = Stretch.Fill, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(skinImg, BitmapScalingMode.HighQuality);
            canvas.Children.Add(skinImg);

            var under = new Image
            {
                Source = GadgetAssets.Load(Folder, "images/undercover.png"),
                Width = 111, Height = 19, Stretch = Stretch.Fill, IsHitTestVisible = false
            };
            Canvas.SetLeft(under, 9); Canvas.SetTop(under, 49);
            canvas.Children.Add(under);

            statusImg = new Image { Width = 20, Height = 20, Stretch = Stretch.Uniform, Cursor = Cursors.Hand, ToolTip = "کلیک برای زمان‌بندی / لغو" };
            statusImg.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (scheduledUtc.HasValue) CancelSchedule();
                else OpenSettings();
            };
            Canvas.SetLeft(statusImg, 8); Canvas.SetTop(statusImg, 10);
            canvas.Children.Add(statusImg);

            atTxt = new TextBlock
            {
                Text = "at: --:--",
                FontFamily = new FontFamily("Segoe UI, Tahoma"),
                FontSize = 8.5, FontWeight = FontWeights.SemiBold,
                Foreground = GadgetAssets.HexBrush("#CCFFFF")
            };
            Canvas.SetLeft(atTxt, 40); Canvas.SetTop(atTxt, 7);
            canvas.Children.Add(atTxt);

            countTxt = new TextBlock
            {
                Text = "No timer",
                FontFamily = new FontFamily("Consolas, Segoe UI"),
                FontSize = 10.5, FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            };
            Canvas.SetLeft(countTxt, 34); Canvas.SetTop(countTxt, 19);
            canvas.Children.Add(countTxt);

            btnBar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            Canvas.SetLeft(btnBar, 10); Canvas.SetTop(btnBar, 50);
            canvas.Children.Add(btnBar);

            vb.Child = canvas;
            rootGrid.Children.Add(vb);

            ApplySkin();
            BuildButtons();
            UpdateCountdown();
            WhileVisible(TimeSpan.FromSeconds(1), UpdateCountdown);
            return rootGrid;
        }

        void ApplySkin()
        {
            int sk = SkinIndex;
            string fn = sk == 0 ? "skins/back.png" : ("skins/back" + sk + ".png");
            skinImg.Source = GadgetAssets.Load(Folder, fn) ?? GadgetAssets.Load(Folder, "skins/back4.png");
            rootGrid.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
        }

        void BuildButtons()
        {
            btnBar.Children.Clear();
            string set = ButtonSet;
            if (set == "Six")
            {
                AddSpriteBtn("Shut", "خاموش کردن (Shutdown)", "6", 19, delegate { ConfirmAndRun("shutdown", "سیستم خاموش شود؟"); });
                AddSpriteBtn("Rest", "راه‌اندازی مجدد (Restart)", "6", 19, delegate { ConfirmAndRun("restart", "سیستم ریستارت شود؟"); });
                AddSpriteBtn("Suspend", "خواب (Sleep)", "6", 19, delegate { ConfirmAndRun("sleep", "سیستم به حالت Sleep برود؟"); });
                AddSpriteBtn("Hiber", "هایبرنیت (Hibernate)", "6", 19, delegate { ConfirmAndRun("hibernate", "سیستم به حالت Hibernate برود؟"); });
                AddSpriteBtn("Logoff", "خروج کاربر (Logoff)", "6", 19, delegate { ConfirmAndRun("logoff", "از حساب کاربری خارج شوید؟"); });
                AddSpriteBtn("Lock", "قفل صفحه (Lock)", "6", 19, delegate { LockWorkStation(); });
            }
            else if (set == "Five_S")
            {
                AddSpriteBtn("Shut", "خاموش کردن (Shutdown)", "5", 22.8, delegate { ConfirmAndRun("shutdown", "سیستم خاموش شود؟"); });
                AddSpriteBtn("Rest", "راه‌اندازی مجدد (Restart)", "5", 22.8, delegate { ConfirmAndRun("restart", "سیستم ریستارت شود؟"); });
                AddSpriteBtn("Suspend", "خواب (Sleep)", "5", 22.8, delegate { ConfirmAndRun("sleep", "سیستم به حالت Sleep برود؟"); });
                AddSpriteBtn("Logoff", "خروج کاربر (Logoff)", "5", 22.8, delegate { ConfirmAndRun("logoff", "از حساب کاربری خارج شوید؟"); });
                AddSpriteBtn("Lock", "قفل صفحه (Lock)", "5", 22.8, delegate { LockWorkStation(); });
            }
            else // Five_H default
            {
                AddSpriteBtn("Shut", "خاموش کردن (Shutdown)", "5", 22.8, delegate { ConfirmAndRun("shutdown", "سیستم خاموش شود؟"); });
                AddSpriteBtn("Rest", "راه‌اندازی مجدد (Restart)", "5", 22.8, delegate { ConfirmAndRun("restart", "سیستم ریستارت شود؟"); });
                AddSpriteBtn("Hiber", "هایبرنیت (Hibernate)", "5", 22.8, delegate { ConfirmAndRun("hibernate", "سیستم به حالت Hibernate برود؟"); });
                AddSpriteBtn("Logoff", "خروج کاربر (Logoff)", "5", 22.8, delegate { ConfirmAndRun("logoff", "از حساب کاربری خارج شوید؟"); });
                AddSpriteBtn("Lock", "قفل صفحه (Lock)", "5", 22.8, delegate { LockWorkStation(); });
            }
        }

        void AddSpriteBtn(string prefix, string tip, string mode, double w, Action click)
        {
            // Real PNGs in images/: e.g., Shut5b.png, Shut5bH.png, Shut5bD.png (or 6b)
            var norm = GadgetAssets.Load(Folder, "images/" + prefix + mode + "b.png") ?? GadgetAssets.Load(Folder, "images/" + prefix + "5b.png");
            var hov = GadgetAssets.Load(Folder, "images/" + prefix + mode + "bH.png") ?? norm;
            var down = GadgetAssets.Load(Folder, "images/" + prefix + mode + "bD.png") ?? hov;

            var img = new Image { Source = norm, Width = w, Height = 17, Stretch = Stretch.Fill, Cursor = Cursors.Hand, ToolTip = tip };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            img.MouseEnter += delegate { img.Source = hov; };
            img.MouseLeave += delegate { img.Source = norm; };
            img.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; img.Source = down; };
            img.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; img.Source = hov; click(); };
            btnBar.Children.Add(img);
        }

        void ConfirmAndRun(string action, string question)
        {
            if (MessageBox.Show(this, question, "AutoShutdown", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            ExecuteAction(action);
        }

        void ExecuteAction(string action)
        {
            try
            {
                switch (action)
                {
                    case "shutdown": Process.Start(new ProcessStartInfo("shutdown.exe", "/s /t 0") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden }); break;
                    case "restart": Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 0") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden }); break;
                    case "logoff": Process.Start(new ProcessStartInfo("shutdown.exe", "/l") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden }); break;
                    case "sleep": SetSuspendState(false, false, false); break;
                    case "hibernate": SetSuspendState(true, false, false); break;
                    case "lock": LockWorkStation(); break;
                }
            }
            catch { }
        }

        void ScheduleMinutes(int minutes, string action)
        {
            scheduledAction = action;
            scheduledUtc = DateTime.UtcNow.AddMinutes(minutes);
            UpdateCountdown();
        }

        void CancelSchedule()
        {
            scheduledUtc = null;
            try { Process.Start(new ProcessStartInfo("shutdown.exe", "/a") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden }); } catch { }
            UpdateCountdown();
        }

        void UpdateCountdown()
        {
            if (!scheduledUtc.HasValue)
            {
                atTxt.Text = "at: --:--";
                countTxt.Text = "Ready";
                statusImg.Source = GadgetAssets.Load(Folder, "images/nosetR.png") ?? GadgetAssets.Load(Folder, "images/clockR.png");
                return;
            }
            TimeSpan rem = scheduledUtc.Value - DateTime.UtcNow;
            if (rem.TotalSeconds <= 0)
            {
                string act = scheduledAction;
                scheduledUtc = null;
                UpdateCountdown();
                ExecuteAction(act);
                return;
            }
            atTxt.Text = "at: " + scheduledUtc.Value.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
            countTxt.Text = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", (int)rem.TotalHours, rem.Minutes, rem.Seconds);
            string icon = scheduledAction == "restart" ? "images/restartR.png"
                : scheduledAction == "hibernate" ? "images/hibernationR.png"
                : scheduledAction == "sleep" ? "images/sleepR.png"
                : scheduledAction == "logoff" ? "images/logoffR.png"
                : scheduledAction == "lock" ? "images/lockR.png"
                : "images/shutdownR.png";
            statusImg.Source = GadgetAssets.Load(Folder, icon) ?? GadgetAssets.Load(Folder, "images/nosetR.png");
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();

            var sTimer = GadgetAssets.SettingsSection("زمان‌بندی خاموشی سریع");
            var wpT = new WrapPanel();
            foreach (int m in new[] { 15, 30, 60, 120 })
            {
                int cm = m;
                wpT.Children.Add(GadgetAssets.SettingsPill(Persian.Digits(cm) + " دقیقه", false, delegate { ScheduleMinutes(cm, "shutdown"); }));
            }
            wpT.Children.Add(GadgetAssets.SettingsPill("لغو زمان‌بندی", false, delegate { CancelSchedule(); }));
            sTimer.Children.Add(wpT);
            root.Children.Add(sTimer);

            var sBtn = GadgetAssets.SettingsSection("چیدمان دکمه‌ها");
            var wpB = new WrapPanel();
            Action rBtn = null;
            rBtn = delegate
            {
                wpB.Children.Clear();
                wpB.Children.Add(GadgetAssets.SettingsPill("۵ دکمه (با Hibernate)", ButtonSet == "Five_H", delegate { Opts["chkButton"] = "Five_H"; ScheduleSave(); BuildButtons(); rBtn(); }));
                wpB.Children.Add(GadgetAssets.SettingsPill("۵ دکمه (با Sleep)", ButtonSet == "Five_S", delegate { Opts["chkButton"] = "Five_S"; ScheduleSave(); BuildButtons(); rBtn(); }));
                wpB.Children.Add(GadgetAssets.SettingsPill("۶ دکمه کامل", ButtonSet == "Six", delegate { Opts["chkButton"] = "Six"; ScheduleSave(); BuildButtons(); rBtn(); }));
            };
            rBtn();
            sBtn.Children.Add(wpB);
            root.Children.Add(sBtn);

            var sSkin = GadgetAssets.SettingsSection("پوسته (۴۱ اسکین اصلی)");
            var skinRow = new DockPanel();
            var lbl = new TextBlock { Text = "اسکین " + Persian.Digits(SkinIndex), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Foreground = Brushes.White };
            var slSkin = new Slider { Minimum = 0, Maximum = 40, IsSnapToTickEnabled = true, TickFrequency = 1, Value = SkinIndex, FlowDirection = FlowDirection.LeftToRight };
            slSkin.ValueChanged += delegate
            {
                int v = (int)slSkin.Value;
                Opts["CurrSkin"] = v.ToString(CultureInfo.InvariantCulture);
                lbl.Text = "اسکین " + Persian.Digits(v);
                ScheduleSave();
                ApplySkin();
            };
            DockPanel.SetDock(lbl, Dock.Left);
            skinRow.Children.Add(lbl);
            skinRow.Children.Add(slSkin);
            sSkin.Children.Add(skinRow);
            root.Children.Add(sSkin);

            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var slO = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            slO.ValueChanged += delegate { Opts["opacity"] = ((int)slO.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sOp.Children.Add(slO);
            root.Children.Add(sOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات AutoShutdown", 340, 390, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }
}
