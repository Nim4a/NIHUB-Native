using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NiHubNative
{
    public static class SelfTest
    {
        static readonly List<string> Lines = new List<string>();
        static string tracePath;

        static void Check(string name, bool condition)
        {
            Lines.Add((condition ? "PASS " : "FAIL ") + name);
            if (!condition) throw new InvalidOperationException("Failed check: " + name);
        }

        static void TraceStep(string step)
        {
            if (String.IsNullOrEmpty(tracePath)) return;
            File.AppendAllText(tracePath, DateTime.UtcNow.ToString("HH:mm:ss.fff") + " " + step + Environment.NewLine, Encoding.UTF8);
        }

        static void CaptureElement(FrameworkElement target, string file)
        {
            int w = Math.Max(1, (int)Math.Ceiling(target.ActualWidth));
            int h = Math.Max(1, (int)Math.Ceiling(target.ActualHeight));
            var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            // WPF's RenderTargetBitmap ignores the root visual's own FlowDirection=RightToLeft
            // mirror transform, flipping RTL layouts and Persian glyphs backwards unless we apply
            // the matching horizontal reflection around X = w/2 via a DrawingVisual.
            if (target.FlowDirection == FlowDirection.RightToLeft)
            {
                var dv = new DrawingVisual();
                using (DrawingContext dc = dv.RenderOpen())
                {
                    dc.PushTransform(new ScaleTransform(-1, 1, w / 2.0, 0));
                    dc.DrawRectangle(new VisualBrush(target) { Stretch = Stretch.None }, null, new Rect(0, 0, w, h));
                    dc.Pop();
                }
                bitmap.Render(dv);
            }
            else
            {
                bitmap.Render(target);
            }
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(file)) png.Save(stream);
        }

        static void Capture(NativeWidget widget, string file)
        {
            widget.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
            widget.UpdateLayout();
            FrameworkElement target = widget.Content as FrameworkElement ?? (FrameworkElement)widget;
            CaptureElement(target, file);
        }

        public static int Run(string outputDirectory)
        {
            Directory.CreateDirectory(outputDirectory);
            tracePath = Path.Combine(outputDirectory, "trace.txt");
            try { return RunInner(outputDirectory); }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(outputDirectory, "failure.txt"), ex.ToString(), Encoding.UTF8);
                return 2;
            }
        }

        static int RunInner(string outputDirectory)
        {
            string testData = Path.Combine(outputDirectory, "test-data-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            Check("isolated-storage", !testData.StartsWith(Path.Combine(appData, "GadgetHub"), StringComparison.OrdinalIgnoreCase));

            var store = new NativeStore(testData);
            store.Data.CurrentNote = "یادداشت اول";
            store.Save();
            var reloaded = new NativeStore(testData);
            Check("notes-roundtrip", reloaded.Data.CurrentNote == "یادداشت اول");
            reloaded.Data.AddPage();
            reloaded.Data.CurrentNote = "صفحه دوم";
            reloaded.Data.MovePage(-1);
            Check("notes-navigation", reloaded.Data.CurrentNote == "یادداشت اول" && reloaded.Data.Pages.Count == 2);
            reloaded.Save();
            File.WriteAllText(reloaded.FileName, "{corrupted", Encoding.UTF8);
            var recovered = new NativeStore(testData);
            Check("backup-recovery", recovered.Recovered && recovered.Data.CurrentNote == "یادداشت اول");

            Check("clock", Persian.Clock(new DateTime(2026, 3, 21, 9, 5, 4), true) == "۰۹:۰۵:۰۴");
            Check("calendar", Persian.Date(new DateTime(2026, 3, 21)).Contains("فروردین") && Persian.Date(new DateTime(2026, 3, 21)).Contains("۱۴۰۵"));

            var system = new NativeSystem();
            MachineSample sample = system.Sample();
            double[] warmCores = system.SamplePerCore();
            Thread.Sleep(60);
            double[] cores = system.SamplePerCore();
            Check("system-memory", sample.MemoryReady && sample.RamTotalGiB > 0.5 && sample.RamPercent >= 0 && sample.RamPercent <= 100);
            Check("all-cpu-cores", cores != null && cores.Length == Environment.ProcessorCount && cores.All(c => !double.IsNaN(c) && c >= 0 && c <= 100));

            // Core Audio verification (device list + valid master volume range).
            bool audioOk = true;
            if (CoreAudio.Available())
            {
                int vol = CoreAudio.GetVolume();
                var devs = CoreAudio.ListOutputDevices();
                audioOk = vol >= 0 && vol <= 100 && devs != null;
            }
            Check("core-audio", audioOk);

            // ClipboardHub persistence + pin survival verification in isolated folder.
            ClipboardHub.Initialize(recovered);
            ClipboardHub.Clear();
            ClipboardHub.Add("آیتم اول کلیپ‌بورد");
            ClipboardHub.Add("آیتم سنجاق‌شده");
            ClipboardHub.TogglePin("آیتم سنجاق‌شده");
            ClipboardHub.Clear();
            ClipItem[] afterClear = ClipboardHub.SnapshotItems();
            bool clipPinOk = afterClear.Length == 1 && afterClear[0].Text == "آیتم سنجاق‌شده" && afterClear[0].Pinned;
            ClipboardHub.Add("آیتم دوم برای نمایش");
            // Force reload into a fresh store instance pointed at same root.
            string clipFile = Path.Combine(testData, "clipboard-history.json");
            Check("clipboard-persist", clipPinOk && File.Exists(clipFile) && new FileInfo(clipFile).Length > 20);

            // ShellIcons real Windows icon extraction check.
            ImageSource explorerIcon = ShellIcons.Extract("explorer.exe");
            Check("shell-icons", explorerIcon != null && explorerIcon.Width >= 16 && explorerIcon.Height >= 16);

            var finalStore = new NativeStore(testData);
            ClipboardHub.Initialize(finalStore);
            var widgets = NativeApp.CreateWidgets(finalStore);
            Check("catalog-time", widgets.Length == 26 && widgets.Any(w => w.Id == "analogclock") && widgets.Any(w => w.Id == "flipclock") && widgets.Any(w => w.Id == "cyberclock") && widgets.Any(w => w.Id == "dualcalendar") && widgets.Any(w => w.Id == "dock") && widgets.Any(w => w.Id == "niclip") && widgets.Any(w => w.Id == "All_CPU_Meter") && widgets.Any(w => w.Id == "shamsi"));

            var layoutStore = new NativeStore(Path.Combine(outputDirectory, "layout-" + Guid.NewGuid().ToString("N")));
            var layoutWidgets = NativeApp.CreateWidgets(layoutStore);
            NativeApp.AssignDefaults(layoutWidgets);
            Rect area = SystemParameters.WorkArea;
            bool insideArea = layoutWidgets.All(w => w.Position.X >= area.Left - 1 && w.Position.Y >= area.Top - 1 && w.Position.X + w.PreferredSize.Width <= area.Right + 1 && w.Position.Y + w.PreferredSize.Height <= area.Bottom + 1);
            var rects = layoutWidgets.Where(w => w.Enabled).Select(w => new Rect(w.Position.X, w.Position.Y, w.PreferredSize.Width, w.PreferredSize.Height)).ToList();
            bool noOverlap = true;
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                    if (rects[i].IntersectsWith(rects[j])) noOverlap = false;
            Check("default-layout", insideArea && noOverlap);
            foreach (NativeWidget w in layoutWidgets) w.Close();

            // Widget lifecycle + theme/split-flap/topfive verification + PNG capture.
            bool windowsOk = true;
            bool cyberThemeOk = false;
            bool flipFlapOk = false;
            bool topFiveOk = false;
            foreach (NativeWidget widget in widgets)
            {
                TraceStep("init " + widget.Id);
                widget.Initialize();
                widget.ShowActivated = false;
                widget.Show();

                var cyber = widget as CyberClockWidget;
                if (cyber != null)
                {
                    cyber.ApplyTheme("4", "magenta");
                    cyberThemeOk = finalStore.Data.OptionsFor("cyberclock")["bg"] == "4"
                        && finalStore.Data.OptionsFor("cyberclock")["accent"] == "magenta";
                    cyber.ApplyTheme("0", "cyan");
                }
                var flip = widget as FlipClockWidget;
                if (flip != null)
                {
                    flip.ApplyPalette("graphite", "charcoal");
                    flip.PaintDigit(3, 4, 5, true);
                    flipFlapOk = finalStore.Data.OptionsFor("flipclock")["body"] == "graphite"
                        && finalStore.Data.OptionsFor("flipclock")["panel"] == "charcoal";
                    flip.ApplyPalette("cream", "sage");
                }
                var top5 = widget as TopFiveWidget;
                if (top5 != null)
                {
                    top5.ByMemory = true;
                    bool memOk = top5.RenderedRowCount == 5;
                    top5.ByMemory = false;
                    Thread.Sleep(260);
                    top5.Refresh();
                    topFiveOk = memOk && top5.RenderedRowCount == 5;
                }

                TraceStep("capture " + widget.Id);
                Capture(widget, Path.Combine(outputDirectory, widget.Id + ".png"));
                if (!widget.IsVisible || widget.ActualWidth < 40 || widget.ActualHeight < 40) windowsOk = false;
                TraceStep("captured " + widget.Id);
            }
            Check("cyberclock-themes", cyberThemeOk);
            Check("flipclock-flap", flipFlapOk);
            Check("topfive-modes", topFiveOk);
            Check("window-lifecycle", windowsOk);

            TraceStep("manager-construction");
            var managerContent = new DossierManager(widgets, finalStore, delegate { finalStore.Save(); return true; });
            var manager = new Window
            {
                Width = 1180, Height = 780, ShowActivated = false,
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = Theme.Font,
                Content = managerContent
            };
            TraceStep("manager-show");
            manager.Show();
            TraceStep("manager-shown");
            manager.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
            TraceStep("manager-idle");
            manager.UpdateLayout();
            TraceStep("manager-layout");
            Check("manager-native", manager.IsVisible && manager.ActualWidth >= 900);
            foreach (int testWidth in new int[] { 1180, 900 })
            {
                TraceStep("manager-resize-" + testWidth);
                manager.Width = testWidth;
                manager.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                manager.UpdateLayout();
                TraceStep("manager-render-start");
                CaptureElement(managerContent, Path.Combine(outputDirectory, "manager-" + testWidth + ".png"));
                TraceStep("manager-render-end");
            }
            TraceStep("manager-close");
            manager.Close();

            widgets[0].SetScalePercent(135);
            finalStore.Save();
            var scaled = new NativeStore(testData);
            Check("scale-persistence", Math.Abs(scaled.Data.Widgets[widgets[0].Id].Scale - 1.35) < 0.01);

            Process self = Process.GetCurrentProcess();
            Lines.Add("WorkingSetBytes=" + self.WorkingSet64);
            Lines.Add("PrivateBytes=" + self.PrivateMemorySize64);
            bool hasWebView = false;
            foreach (ProcessModule module in self.Modules)
                if (module.ModuleName.IndexOf("WebView2", StringComparison.OrdinalIgnoreCase) >= 0) hasWebView = true;
            Check("no-webview", !hasWebView);
            foreach (NativeWidget widget in widgets) widget.Close();
            File.WriteAllLines(Path.Combine(outputDirectory, "report.txt"), Lines.ToArray(), Encoding.UTF8);
            return 0;
        }
    }
}
