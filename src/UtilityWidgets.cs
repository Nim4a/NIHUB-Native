using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace NiHubNative
{
    public abstract class UtilityWidget : NativeWidget
    {
        protected UtilityWidget(NativeStore store) : base(store) { }

        protected static TextBlock L(string value, double size, Brush color, bool bold)
        {
            return Theme.Label(value, size, color, bold);
        }

        protected static Button Flat(string caption, Action click)
        {
            var button = Theme.IconButton(caption, caption, 30, delegate { click(); });
            button.Width = Double.NaN;
            button.Padding = new Thickness(9, 0, 9, 0);
            button.MinWidth = 34;
            button.FontSize = 12;
            button.Foreground = Theme.Text;
            button.Content = caption;
            return button;
        }
    }

    public sealed class TopFiveWidget : UtilityWidget
    {
        public override string Id { get { return "topfive10"; } }
        public override string Title { get { return "Top 5"; } }
        protected override Size BaseSize { get { return new Size(196, 176); } }
        protected override int DefaultRow { get { return 10; } }
        readonly StackPanel rows = new StackPanel();
        readonly Dictionary<int, TimeSpan> previous = new Dictionary<int, TimeSpan>();
        DateTime previousStamp = DateTime.MinValue;
        bool byMemory;

        public TopFiveWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            rows.Margin = new Thickness(0, 6, 0, 0);
            var head = new DockPanel();
            var toggle = Flat("", delegate { byMemory = !byMemory; Refresh(); });
            toggle.MinWidth = 46;
            toggle.Height = 24;
            toggle.FontSize = 10.5;
            toggle.Click += delegate { };
            DockPanel.SetDock(toggle, Dock.Left);
            head.Children.Add(toggle);
            head.Children.Add(L("Top 5", 12, Theme.Muted, true));
            var stack = new StackPanel();
            stack.Children.Add(head);
            stack.Children.Add(rows);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(3), Refresh);
            return stack;
        }

        void Refresh()
        {
            if (rows.Parent == null) return;
            DateTime now = DateTime.UtcNow;
            double seconds = previousStamp == DateTime.MinValue ? 0 : (now - previousStamp).TotalSeconds;
            Process[] all;
            try { all = Process.GetProcesses(); } catch (Exception) { return; }
            var scored = new List<KeyValuePair<Process, double>>();
            var reading = new Dictionary<int, TimeSpan>();
            foreach (Process process in all)
            {
                try
                {
                    if (process.Id == 0) continue;
                    string title = process.ProcessName;
                    TimeSpan cpu = process.TotalProcessorTime;
                    reading[process.Id] = cpu;
                    double value = seconds > 0 ? Math.Max(0, (cpu - (previous.ContainsKey(process.Id) ? previous[process.Id] : cpu)).TotalSeconds) / seconds / Environment.ProcessorCount * 100.0 : process.WorkingSet64;
                    scored.Add(new KeyValuePair<Process, double>(process, value));
                }
                catch (Exception) { }
            }
            previousStamp = now;
            previous.Clear();
            foreach (var pair in reading) previous[pair.Key] = pair.Value;
            var top = scored.OrderByDescending(p => p.Value).Take(5).ToList();
            rows.Children.Clear();
            double peak = top.Count > 0 ? Math.Max(1, top.Max(p => p.Value)) : 1;
            foreach (var pair in top)
            {
                string name = pair.Key.ProcessName;
                var row = new StackPanel { Margin = new Thickness(0, 0, 0, 5) };
                var line = new DockPanel();
                var valueText = byMemory ? Persian.Digits(Math.Round(pair.Key.WorkingSet64 / 1048576.0, 1).ToString("0.0", CultureInfo.InvariantCulture)) + " مگ" : Persian.Digits(Math.Round(pair.Value, 1).ToString("0.0", CultureInfo.InvariantCulture)) + "٪";
                var caption = L(name, 11, Theme.Text, false);
                caption.Width = 96;
                caption.TextTrimming = TextTrimming.CharacterEllipsis;
                var value = L(valueText, 10.5, Theme.Muted, false);
                DockPanel.SetDock(caption, Dock.Right);
                line.Children.Add(caption);
                line.Children.Add(value);
                row.Children.Add(line);
                double ratio = byMemory ? pair.Value / Math.Max(1, top.Max(p => p.Key.WorkingSet64)) : pair.Value / peak;
                var meter = new Meter(ratio, ratio > 0.8 ? Theme.BadColor : ratio > 0.5 ? Theme.Accent2Color : Theme.GoodColor, 3);
                var wrap = new Border { Margin = new Thickness(0, 3, 0, 0), Child = meter };
                row.Children.Add(wrap);
                rows.Children.Add(row);
            }
            foreach (var pair in scored) { try { pair.Key.Dispose(); } catch (Exception) { } }
        }
    }

    public sealed class IpInfoWidget : UtilityWidget
    {
        public override string Id { get { return "ipinfo"; } }
        public override string Title { get { return "IP Info"; } }
        protected override Size BaseSize { get { return new Size(272, 124); } }
        protected override int DefaultRow { get { return 11; } }
        TextBlock external;
        TextBlock local;

        public IpInfoWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel();
            stack.Children.Add(L("IP Info", 12, Theme.Muted, true));
            external = L("…", 19, Theme.Text, true);
            external.Margin = new Thickness(0, 4, 0, 0);
            external.FlowDirection = FlowDirection.LeftToRight;
            external.HorizontalAlignment = HorizontalAlignment.Right;
            stack.Children.Add(external);
            local = L("", 11.5, Theme.Muted, false);
            local.Margin = new Thickness(0, 6, 0, 0);
            local.FlowDirection = FlowDirection.LeftToRight;
            local.HorizontalAlignment = HorizontalAlignment.Right;
            local.TextTrimming = TextTrimming.None;
            local.TextWrapping = TextWrapping.Wrap;
            stack.Children.Add(local);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(30), Refresh);
            return stack;
        }

        void Refresh()
        {
            local.Text = String.Join("  ·  ", Dns.GetHostAddresses(Dns.GetHostName()).Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).Select(a => a.ToString()).ToArray());
            var worker = new Thread(delegate()
            {
                string value = "—";
                try
                {
                    var request = (HttpWebRequest)WebRequest.Create("https://api.ipify.org");
                    request.Timeout = 5000;
                    request.UserAgent = "curl/8.0";
                    using (var response = request.GetResponse())
                    using (var reader = new StreamReader(response.GetResponseStream()))
                        value = reader.ReadToEnd().Trim();
                }
                catch (Exception) { }
                Dispatcher.BeginInvoke(new Action(delegate { if (!String.IsNullOrEmpty(value)) external.Text = value; }));
            });
            worker.IsBackground = true;
            worker.Start();
        }
    }

    public sealed class DisplayOffWidget : UtilityWidget
    {
        public override string Id { get { return "displayoff"; } }
        public override string Title { get { return "Display Off"; } }
        protected override Size BaseSize { get { return new Size(150, 104); } }
        protected override int DefaultRow { get { return 12; } }
        const uint WM_SYSCOMMAND = 0x0112;
        static readonly IntPtr HWND_BROADCAST = (IntPtr)0xFFFF;
        const int SC_MONITORPOWER = 0xF170;

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr parameters, IntPtr mode);

        public DisplayOffWidget(NativeStore store) : base(store) { }

        public static void TurnOff()
        {
            SendMessage(HWND_BROADCAST, WM_SYSCOMMAND, (IntPtr)SC_MONITORPOWER, (IntPtr)2);
        }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var button = new Button { Content = "خاموش کردن نمایشگر", FontFamily = Theme.Font, FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = Theme.Text, Background = Theme.Accent, BorderThickness = new Thickness(0), Height = 40, Cursor = Cursors.Hand, ToolTip = "خاموش کردن نمایشگر" };
            button.Click += delegate { TurnOff(); };
            stack.Children.Add(button);
            var note = L("برای بیدار شدن، موس یا کیبورد را حرکت بده", 10.5, Theme.Muted, false);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 7, 0, 0);
            note.TextAlignment = TextAlignment.Center;
            stack.Children.Add(note);
            return stack;
        }
    }

    public sealed class AutoShutdownWidget : UtilityWidget
    {
        public override string Id { get { return "1327-autoshutdown-gadgetsrevived-com"; } }
        public override string Title { get { return "AutoShutdown"; } }
        protected override Size BaseSize { get { return new Size(214, 118); } }
        protected override int DefaultRow { get { return 13; } }
        TextBlock state;

        public AutoShutdownWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel();
            stack.Children.Add(L("AutoShutdown", 12, Theme.Muted, true));
            state = L("خارج نشدن زمانبندی نشده", 11.5, Theme.Text, false);
            state.Margin = new Thickness(0, 5, 0, 7);
            stack.Children.Add(state);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (int minutes in new int[] { 15, 30, 60 })
            {
                int captured = minutes;
                var button = Flat(Persian.Digits(minutes) + " د", delegate { schedule(captured); });
                button.Margin = new Thickness(0, 0, 5, 0);
                button.ToolTip = "خاموش کردن رایانه پس از " + Persian.Digits(minutes) + " دقیقه";
                row.Children.Add(button);
            }
            var cancel = Flat("لغو", delegate { Cancel(); });
            cancel.ToolTip = "لغو خاموش شدن زمانبندی‌شده";
            row.Children.Add(cancel);
            stack.Children.Add(row);
            return stack;
        }

        void schedule(int minutes)
        {
            try
            {
                Process.Start(new ProcessStartInfo("shutdown.exe", "/s /t " + (minutes * 60)) { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
                state.Text = "خاموش شدن در " + Persian.Digits(minutes) + " دقیقه";
                WhileVisible(TimeSpan.FromSeconds(20), ShowRemaining);
            }
            catch (Exception ex) { state.Text = "زمانبندی ناموفق: " + ex.Message; }
        }

        void Cancel()
        {
            try
            {
                Process.Start(new ProcessStartInfo("shutdown.exe", "/a") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
                state.Text = "زمانبندی لغو شد";
            }
            catch (Exception ex) { state.Text = "لغو ناموفق: " + ex.Message; }
        }

        void ShowRemaining()
        {
            try
            {
                var process = Process.Start(new ProcessStartInfo("shutdown.exe", "/query") { CreateNoWindow = true, RedirectStandardOutput = true, UseShellExecute = false });
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                if (output.IndexOf("Not", StringComparison.OrdinalIgnoreCase) >= 0 || output.IndexOf("Get", StringComparison.OrdinalIgnoreCase) >= 0 && output.IndexOf("shutdown", StringComparison.OrdinalIgnoreCase) < 0) state.Text = "خاموش شدن زمانبندی نشده";
            }
            catch (Exception) { }
        }
    }
}
