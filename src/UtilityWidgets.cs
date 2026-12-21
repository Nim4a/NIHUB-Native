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

    public sealed class TopFiveWidget : UtilityWidget
    {
        public override string Id { get { return "topfive10"; } }
        public override string Title { get { return "Top 5"; } }
        public override string Category { get { return "system"; } }
        protected override Size BaseSize { get { return new Size(236, 212); } }
        protected override int DefaultRow { get { return 10; } }
        readonly StackPanel rows = new StackPanel();
        readonly Dictionary<int, TimeSpan> previous = new Dictionary<int, TimeSpan>();
        DateTime previousStamp = DateTime.MinValue;
        Button toggle;
        bool byMemory;

        public TopFiveWidget(NativeStore store) : base(store) { }

        public bool ByMemory
        {
            get { return byMemory; }
            set { byMemory = value; UpdateToggleLabel(); Refresh(); }
        }

        public int RenderedRowCount { get { return rows.Children.Count; } }

        protected override UIElement BuildContent()
        {
            rows.Margin = new Thickness(0, 7, 0, 0);
            var head = new DockPanel();
            toggle = Flat("پردازنده", delegate { byMemory = !byMemory; UpdateToggleLabel(); Refresh(); });
            toggle.MinWidth = 68;
            toggle.Height = 24;
            toggle.FontSize = 10.5;
            toggle.ToolTip = "تغییر معیار مرتب‌سازی بین پردازنده و حافظه";
            // In WPF RightToLeft, Dock.Right is inline-end (visual LEFT).
            DockPanel.SetDock(toggle, Dock.Right);
            head.Children.Add(toggle);
            var title = L("Top 5", 12.5, Theme.Text, true);
            title.FlowDirection = FlowDirection.LeftToRight;
            title.HorizontalAlignment = HorizontalAlignment.Left;
            title.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(title);
            var stack = new StackPanel();
            stack.Children.Add(head);
            stack.Children.Add(rows);
            UpdateToggleLabel();
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(3), Refresh);
            return stack;
        }

        void UpdateToggleLabel()
        {
            if (toggle != null) toggle.Content = byMemory ? "حافظه ⇄" : "پردازنده ⇄";
        }

        sealed class ProcSample
        {
            public string Name;
            public double CpuPercent;
            public double MemoryMiB;
        }

        public void Refresh()
        {
            if (rows.Parent == null) return;
            DateTime now = DateTime.UtcNow;
            double seconds = previousStamp == DateTime.MinValue ? 0 : (now - previousStamp).TotalSeconds;
            Process[] all;
            try { all = Process.GetProcesses(); } catch (Exception) { return; }
            var samples = new List<ProcSample>();
            var reading = new Dictionary<int, TimeSpan>();
            foreach (Process process in all)
            {
                try
                {
                    if (process.Id == 0) continue;
                    string title = process.ProcessName;
                    double memMiB = process.WorkingSet64 / 1048576.0;
                    double cpuPct = 0;
                    try
                    {
                        TimeSpan cpu = process.TotalProcessorTime;
                        reading[process.Id] = cpu;
                        TimeSpan prevCpu;
                        if (seconds > 0.05 && previous.TryGetValue(process.Id, out prevCpu))
                        {
                            double delta = Math.Max(0, (cpu - prevCpu).TotalSeconds);
                            cpuPct = Math.Min(100.0, delta / seconds / Math.Max(1, Environment.ProcessorCount) * 100.0);
                        }
                    }
                    catch (Exception) { /* protected system process */ }
                    samples.Add(new ProcSample { Name = title, CpuPercent = cpuPct, MemoryMiB = memMiB });
                }
                catch (Exception) { }
                finally
                {
                    try { process.Dispose(); } catch (Exception) { }
                }
            }
            previousStamp = now;
            previous.Clear();
            foreach (var pair in reading) previous[pair.Key] = pair.Value;

            // On the very first CPU tick (no delta yet), sort by memory as a clean tie-breaker.
            bool useMem = byMemory || seconds <= 0.05;
            var top = (useMem
                ? samples.OrderByDescending(p => p.MemoryMiB)
                : samples.OrderByDescending(p => p.CpuPercent).ThenByDescending(p => p.MemoryMiB))
                .Take(5).ToList();

            rows.Children.Clear();
            double peak = top.Count > 0 ? Math.Max(1.0, top.Max(p => byMemory ? p.MemoryMiB : (seconds > 0.05 ? p.CpuPercent : p.MemoryMiB))) : 1.0;
            foreach (ProcSample item in top)
            {
                var row = new StackPanel { Margin = new Thickness(0, 0, 0, 5) };
                var line = new DockPanel();
                string valueText = (byMemory || seconds <= 0.05)
                    ? Persian.Digits(Math.Round(item.MemoryMiB, 0).ToString("0", CultureInfo.InvariantCulture)) + " مگ"
                    : Persian.Digits(Math.Round(item.CpuPercent, 1).ToString("0.0", CultureInfo.InvariantCulture)) + "٪";
                var value = L(valueText, 10.5, Theme.Muted, true);
                value.MinWidth = 48;
                value.TextAlignment = TextAlignment.Right;
                DockPanel.SetDock(value, Dock.Right);
                line.Children.Add(value);

                var caption = L(item.Name, 11.5, Theme.Text, false);
                caption.FlowDirection = FlowDirection.LeftToRight;
                caption.HorizontalAlignment = HorizontalAlignment.Left;
                caption.TextTrimming = TextTrimming.CharacterEllipsis;
                line.Children.Add(caption);

                row.Children.Add(line);
                double metric = byMemory ? item.MemoryMiB : (seconds > 0.05 ? item.CpuPercent : item.MemoryMiB);
                double ratio = Math.Max(0.05, Math.Min(1.0, metric / peak));
                var meter = new Meter(ratio, ratio > 0.8 ? Theme.BadColor : ratio > 0.5 ? Theme.Accent2Color : Theme.GoodColor, 3.5);
                row.Children.Add(new Border { Margin = new Thickness(0, 3, 0, 0), Child = meter });
                rows.Children.Add(row);
            }
        }
    }

    public sealed class IpInfoWidget : UtilityWidget
    {
        public override string Id { get { return "ipinfo"; } }
        public override string Title { get { return "IP Info"; } }
        public override string Category { get { return "system"; } }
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
        public override string Category { get { return "tools"; } }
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
        public override string Category { get { return "tools"; } }
        protected override Size BaseSize { get { return new Size(224, 120); } }
        protected override int DefaultRow { get { return 13; } }
        TextBlock state;
        DateTime? scheduledUtc;

        public AutoShutdownWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel();
            stack.Children.Add(L("AutoShutdown", 12, Theme.Muted, true));
            state = L("خاموش شدن زمان‌بندی نشده", 11.5, Theme.Text, false);
            state.Margin = new Thickness(0, 5, 0, 8);
            stack.Children.Add(state);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (int minutes in new int[] { 15, 30, 60 })
            {
                int captured = minutes;
                var button = Flat(Persian.Digits(minutes) + " د", delegate { Schedule(captured); });
                button.Margin = new Thickness(0, 0, 5, 0);
                button.ToolTip = "خاموش کردن رایانه پس از " + Persian.Digits(minutes) + " دقیقه";
                row.Children.Add(button);
            }
            var cancel = Flat("لغو", Cancel);
            cancel.ToolTip = "لغو خاموش شدن زمان‌بندی‌شده";
            row.Children.Add(cancel);
            stack.Children.Add(row);
            WhileVisible(TimeSpan.FromSeconds(1), UpdateCountdown);
            return stack;
        }

        void Schedule(int minutes)
        {
            try
            {
                // Cancel any existing schedule cleanly first, then set new timeout.
                var clear = Process.Start(new ProcessStartInfo("shutdown.exe", "/a") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
                if (clear != null) clear.WaitForExit(1000);
                Process.Start(new ProcessStartInfo("shutdown.exe", "/s /t " + (minutes * 60)) { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
                scheduledUtc = DateTime.UtcNow.AddMinutes(minutes);
                UpdateCountdown();
            }
            catch (Exception ex) { state.Text = "زمان‌بندی ناموفق: " + ex.Message; }
        }

        void Cancel()
        {
            try
            {
                Process.Start(new ProcessStartInfo("shutdown.exe", "/a") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
                scheduledUtc = null;
                state.Text = "زمان‌بندی لغو شد";
            }
            catch (Exception ex) { state.Text = "لغو ناموفق: " + ex.Message; }
        }

        void UpdateCountdown()
        {
            if (!scheduledUtc.HasValue) return;
            TimeSpan rem = scheduledUtc.Value - DateTime.UtcNow;
            if (rem.TotalSeconds <= 0)
            {
                scheduledUtc = null;
                state.Text = "در حال خاموش شدن…";
                return;
            }
            int mins = (int)rem.TotalMinutes;
            int secs = rem.Seconds;
            state.Text = "خاموش شدن تا " + Persian.Digits(mins) + " دقیقه و " + Persian.Digits(secs) + " ثانیه";
        }
    }
}
