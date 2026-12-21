using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NiHubNative
{
    public static class SelfTest
    {
        static readonly List<string> results = new List<string>();
        static string directory;

        static void TraceStep(string name)
        {
            File.AppendAllText(Path.Combine(directory, "trace.txt"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + name + Environment.NewLine, Encoding.UTF8);
        }

        static void Check(string name, bool value)
        {
            results.Add((value ? "PASS " : "FAIL ") + name);
            File.WriteAllLines(Path.Combine(directory, "report.txt"), results.ToArray(), Encoding.UTF8);
            if (!value) throw new InvalidOperationException("Test failed: " + name);
        }

        static void Capture(NativeWidget widget)
        {
            widget.UpdateLayout();
            int width = (int)Math.Ceiling(widget.ActualWidth);
            int height = (int)Math.Ceiling(widget.ActualHeight);
            if (width <= 0 || height <= 0) throw new InvalidOperationException("Invalid widget dimensions: " + widget.Id);
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(widget);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(directory, widget.Id + ".png"))) encoder.Save(stream);
        }

        public static int Run(string output)
        {
            directory = Path.GetFullPath(output);
            Directory.CreateDirectory(directory);
            string dataDir = Path.Combine(directory, "test-data-" + Guid.NewGuid().ToString("N"));
            var store = new NativeStore(dataDir);
            Check("isolated-storage", store.Root == Path.GetFullPath(dataDir) && !File.Exists(store.FileName));

            store.Data.CurrentNote = "یادداشت اول\r\nمتن فارسی و English 123";
            store.Data.AddPage();
            store.Data.CurrentNote = "یادداشت دوم";
            store.Data.AddPage();
            store.Data.CurrentNote = "صفحه سوم";
            store.Save();
            var reopened = new NativeStore(dataDir);
            Check("notes-roundtrip", reopened.Data.Pages.Count == 3 && reopened.Data.PageIndex == 2 && reopened.Data.CurrentNote == "صفحه سوم" && reopened.Data.Pages[0] == "یادداشت اول\r\nمتن فارسی و English 123");

            bool navigation = !reopened.Data.MovePage(1) && reopened.Data.MovePage(-1) && reopened.Data.CurrentNote == "یادداشت دوم";
            reopened.Data.RemoveCurrentPage();
            navigation = navigation && reopened.Data.Pages.Count == 2 && reopened.Data.CurrentNote == "صفحه سوم" && reopened.Data.MovePage(-1) && !reopened.Data.MovePage(-1);
            Check("notes-navigation", navigation);

            reopened.Save();
            File.WriteAllText(reopened.FileName, "{invalid-test-data", Encoding.UTF8);
            var restored = new NativeStore(dataDir);
            bool recovered = restored.Recovered && restored.Data.Pages.Count == 3 && restored.Data.Pages[1] == "یادداشت دوم";
            restored.Save();
            var finalStore = new NativeStore(dataDir);
            Check("backup-recovery", recovered && finalStore.Data.Pages.Count == 3 && !finalStore.Recovered);

            DateTime reference = new DateTime(2024, 3, 20, 9, 5, 7);
            Check("clock", Persian.Clock(reference, false) == "۰۹:۰۵" && Persian.Clock(reference, true) == "۰۹:۰۵:۰۷");
            Check("calendar", Persian.Year(reference) == 1403 && Persian.Month(reference) == 1 && Persian.Day(reference) == 1 && Persian.FirstColumn(reference) == 4 && Persian.MonthLength(reference) == 31 && Persian.Month(Persian.MoveMonth(reference, -1)) == 12);

            var system = new NativeSystem();
            MachineSample sample = system.Sample();
            Check("system-memory", sample.MemoryReady && sample.RamTotalGiB > 0 && sample.RamUsedGiB >= 0 && sample.RamUsedGiB <= sample.RamTotalGiB && sample.RamPercent >= 0 && sample.RamPercent <= 100);

            NativeWidget[] widgets = NativeApp.CreateWidgets(finalStore);
            string[] required = { "clock", "calendar", "nimonitor", "notes", "network", "disk", "analogclock", "flipclock", "cyberclock", "dualcalendar", "topfive10", "ipinfo", "displayoff", "1327-autoshutdown-gadgetsrevived-com", "audiooutput", "sounddeck", "wavevolume", "niclip", "All_CPU_Meter", "Drives_Meter", "shamsi", "customcalendar", "1480-monitoroff-gadgetsrevived-com", "flipclip", "retroclip", "dock" };
            Check("catalog-time", required.All(id => widgets.Count(w => w.Id == id) == 1));
            Rect work = SystemParameters.WorkArea;
            bool inside = widgets.All(w => { WidgetPosition p = w.Position; Size s = w.PreferredSize; return p.X >= work.Left && p.Y >= work.Top && p.X + s.Width <= work.Right + 1 && p.Y + s.Height <= work.Bottom + 1; });
            Check("default-layout", inside);
            bool windowsOk = widgets.Select(w => w.Id).Distinct().Count() == widgets.Length;
            foreach (NativeWidget widget in widgets)
            {
                widget.Initialize();
                widget.ShowActivated = false;
                widget.ShowWidget();
                widget.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                windowsOk = windowsOk && widget.IsVisible && widget.ActualWidth > 100 && widget.ActualHeight > 50;
                Capture(widget);
                widget.Hide();
                windowsOk = windowsOk && !widget.IsVisible;
                widget.ShowWidget();
                windowsOk = windowsOk && widget.IsVisible;
            }
            Check("window-lifecycle", windowsOk);
            TraceStep("manager-construction");
            var manager = new Window
            {
                Width = 1180, Height = 780, ShowActivated = false,
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = Theme.Font,
                Content = new DossierManager(widgets, finalStore, delegate { finalStore.Save(); return true; })
            };
            TraceStep("manager-show");
            manager.Show();
            TraceStep("manager-shown");
            manager.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
            manager.UpdateLayout();
            TraceStep("manager-layout-complete");
            Check("manager-native", manager.Content is DossierManager && manager.ActualWidth >= 860);
            foreach (int testWidth in new int[] {1180, 900})
            {
                TraceStep("manager-width-" + testWidth);
                manager.Width = testWidth;
                manager.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                manager.UpdateLayout();
                var shot = new RenderTargetBitmap((int)Math.Ceiling(manager.ActualWidth), (int)Math.Ceiling(manager.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                TraceStep("manager-render-start");
                shot.Render(manager);
                TraceStep("manager-render-end");
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(shot));
                using (var stream = File.Create(Path.Combine(directory, "manager-" + testWidth + ".png"))) png.Save(stream);
            }
            var scaleWidget = widgets.First(w => w.Id == "notes");
            double originalWidth = scaleWidget.Width;
            scaleWidget.SetScalePercent(50);
            finalStore.Save();
            var savedScale = new NativeStore(dataDir);
            Check("scale-persistence", Math.Abs(savedScale.Data.Widgets["notes"].Scale - 0.5) < 0.001 && Math.Abs(scaleWidget.Width - originalWidth / 2) <= 1);
            scaleWidget.SetScalePercent(100);
            manager.Close();

            bool clean = !AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name.IndexOf("WebView", StringComparison.OrdinalIgnoreCase) >= 0 || a.GetName().Name.IndexOf("CefSharp", StringComparison.OrdinalIgnoreCase) >= 0);
            using (var process = Process.GetCurrentProcess())
            {
                foreach (ProcessModule module in process.Modules)
                {
                    string name = module.ModuleName.ToLowerInvariant();
                    if (name.Contains("webview2") || name.Contains("libcef")) clean = false;
                }
                process.Refresh();
                results.Add("WorkingSetBytes=" + process.WorkingSet64);
                results.Add("PrivateBytes=" + process.PrivateMemorySize64);
            }
            Check("no-webview", clean);
            foreach (NativeWidget widget in widgets) widget.Close();
            return 0;
        }
    }
}
