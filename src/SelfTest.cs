using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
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

        static bool HasVisualDescendant<T>(DependencyObject root) where T : DependencyObject
        {
            if (root == null) return false;
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T || HasVisualDescendant<T>(child)) return true;
            }
            return false;
        }

        static bool ContainsText(DependencyObject root, string needle)
        {
            if (root == null) return false;
            var tb = root as TextBlock;
            if (tb != null && !string.IsNullOrEmpty(tb.Text) && tb.Text.IndexOf(needle, StringComparison.Ordinal) >= 0) return true;
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
                if (ContainsText(VisualTreeHelper.GetChild(root, i), needle)) return true;
            return false;
        }

        static double FirstTextBlockFontSize(NativeWidget w)
        {
            if (w == null || w.Content == null) return -1;
            return FindFirstTextBlockFontSize(w.Content as DependencyObject);
        }

        static double FindFirstTextBlockFontSize(DependencyObject node)
        {
            if (node == null) return -1;
            var tb = node as TextBlock;
            if (tb != null && tb.FontSize > 0) return tb.FontSize;
            if (node is Visual || node is System.Windows.Media.Media3D.Visual3D)
            {
                int vc = VisualTreeHelper.GetChildrenCount(node);
                for (int i = 0; i < vc; i++)
                {
                    double r = FindFirstTextBlockFontSize(VisualTreeHelper.GetChild(node, i));
                    if (r > 0) return r;
                }
            }
            foreach (object child in LogicalTreeHelper.GetChildren(node))
            {
                var d = child as DependencyObject;
                if (d != null)
                {
                    double r = FindFirstTextBlockFontSize(d);
                    if (r > 0) return r;
                }
            }
            return -1;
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
            Check("catalog-time", widgets.Length == 28 && widgets.Any(w => w.Id == "braunclock") && widgets.Any(w => w.Id == "analogclock") && widgets.Any(w => w.Id == "flipclock") && widgets.Any(w => w.Id == "cyberclock") && widgets.Any(w => w.Id == "dualcalendar") && widgets.Any(w => w.Id == "dock") && widgets.Any(w => w.Id == "niclip") && widgets.Any(w => w.Id == "All_CPU_Meter") && widgets.Any(w => w.Id == "shamsi") && widgets.Any(w => w.Id == "driveactivity"));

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
            bool braunAssetsOk = false;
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
                var braun = widget as BraunClockWidget;
                if (braun != null)
                {
                    braunAssetsOk = braun.FaceImage != null && braun.FaceImage.Source != null
                        && braun.HourImage != null && braun.HourImage.Source != null
                        && braun.MinuteImage != null && braun.MinuteImage.Source != null;
                    if (braun.SecondRotTransform != null && (Math.Abs(braun.SecondRotTransform.CenterX - 98.0) > 0.01 || Math.Abs(braun.SecondRotTransform.CenterY - 98.0) > 0.01))
                        TraceStep("braun second-hand pivot is off-centre");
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
                if (widget is NetworkWidget)
                {
                    // Allow background adapter query to populate rows before PNG capture
                    for (int wait = 0; wait < 20; wait++)
                    {
                        Thread.Sleep(60);
                        widget.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                    }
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

            var dualCal = widgets.OfType<DualCalendarWidget>().FirstOrDefault();
            Check("dualcalendar-present", dualCal != null && dualCal.HasSettings && File.Exists(Path.Combine(outputDirectory, "dualcalendar.png"))
                && dualCal.TopSeparatorElement != null && dualCal.TopSeparatorElement.Text == "·"
                && dualCal.ShamsiTagElement != null && dualCal.ShamsiTagElement.Text == "شمسی"
                && dualCal.GregorianTagElement != null && dualCal.GregorianTagElement.Text == "میلادی");
            bool dualEdgeLeftOk = false;
            if (dualCal != null && dualCal.ShamsiEdgeElement != null && dualCal.ShamsiHalfElement != null)
            {
                // The Shamsi (green) accent strip must sit on the box's visual LEFT edge
                var edgePos = dualCal.ShamsiEdgeElement.TranslatePoint(new Point(0, 0), dualCal.ShamsiHalfElement);
                // TranslatePoint reports the mirrored (RTL) local X, so convert to visual X first
                double halfW = dualCal.ShamsiHalfElement.ActualWidth;
                double visualX = halfW - edgePos.X - dualCal.ShamsiEdgeElement.ActualWidth;
                dualEdgeLeftOk = visualX < halfW / 2.0;
                TraceStep("dualcalendar edge x=" + edgePos.X.ToString("0.0") + " halfW=" + dualCal.ShamsiHalfElement.ActualWidth.ToString("0.0"));
            }
            Check("dualcalendar-shamsi-edge-left", dualEdgeLeftOk);
            bool dualDateOk = false;
            if (dualCal != null)
            {
                DateTime now0 = DateTime.Now;
                var pc0 = new System.Globalization.PersianCalendar();
                string expS = Persian.Digits(pc0.GetDayOfMonth(now0)) + "/" + Persian.Digits(pc0.GetMonth(now0)) + "/" + Persian.Digits(pc0.GetYear(now0));
                string expG = now0.Day.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" + now0.Month.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" + now0.Year.ToString(System.Globalization.CultureInfo.InvariantCulture);
                dualDateOk = dualCal.ShamsiDateText == expS && dualCal.GregorianDateText == expG;
                TraceStep("dualcalendar numeric dates s=" + dualCal.ShamsiDateText + " g=" + dualCal.GregorianDateText);
            }
            Check("dualcalendar-numeric-date", dualDateOk);
            var waveVol = widgets.OfType<WaveWidget>().FirstOrDefault();
            bool waveHeaderOrderOk = false;
            if (waveVol != null && waveVol.PercentElement != null && waveVol.MuteButtonElement != null)
            {
                var pPct = waveVol.PercentElement.TranslatePoint(new Point(0, 0), waveVol);
                var pMut = waveVol.MuteButtonElement.TranslatePoint(new Point(0, 0), waveVol);
                waveHeaderOrderOk = pPct.X < pMut.X; // % on far left, mute button immediately to its right (exact WaveVolume.gadget)
            }
            Check("wavevolume-header-order", waveHeaderOrderOk);
            if (dualCal != null)
            {
                dualCal.Position.X = 5200;
                dualCal.Position.Y = 2400;
                dualCal.ShowWidget();
                dualCal.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                Check("offscreen-clamp", dualCal.Left < 4000 && dualCal.Top < 2000 && dualCal.IsVisible);
            }
            var netList = NativeSystem.ListNetworkAdapters();
            Check("network-adapters", netList != null && netList.Count > 0);
            var netW = widgets.OfType<NetworkWidget>().FirstOrDefault();
            Check("network-no-scroll", netW != null && !HasVisualDescendant<ScrollViewer>(netW));
            bool netClean = netW != null && !ContainsText(netW, "وصل") && !ContainsText(netW, "خاموش");
            Check("network-no-status-words", netClean);
            var btStatus = NativeSystem.GetBluetoothStatus();
            bool btTopOk = false;
            bool btOffVisibleOk = false;
            if (netW != null && btStatus != null)
            {
                if (btStatus.Present)
                {
                    btTopOk = netW.BluetoothRowElement != null
                        && netW.RowsContainer != null
                        && netW.RowsContainer.Children.Count > 0
                        && ReferenceEquals(netW.RowsContainer.Children[0], netW.BluetoothRowElement)
                        && !NativeWidget.IsDragSurface(netW.BluetoothRowElement);
                    // Also verify turning Bluetooth OFF still keeps the row at index 0 even when FilterOff is off
                    var savedBt = btStatus;
                    netW.ApplyBluetoothForTest(new BluetoothStatusInfo { Present = true, Enabled = false, ConnectedName = "", ConnectedCount = 0 });
                    btOffVisibleOk = netW.BluetoothRowElement != null
                        && netW.RowsContainer.Children.Count > 0
                        && ReferenceEquals(netW.RowsContainer.Children[0], netW.BluetoothRowElement);
                    netW.ApplyBluetoothForTest(savedBt);
                }
                else
                {
                    // Even on a machine without Bluetooth hardware, injected status must place Bluetooth row on top
                    netW.ApplyBluetoothForTest(new BluetoothStatusInfo { Present = true, Enabled = true, ConnectedName = "TestBT", ConnectedCount = 1 });
                    btTopOk = netW.BluetoothRowElement != null
                        && netW.RowsContainer != null
                        && netW.RowsContainer.Children.Count > 0
                        && ReferenceEquals(netW.RowsContainer.Children[0], netW.BluetoothRowElement);
                    netW.ApplyBluetoothForTest(new BluetoothStatusInfo { Present = true, Enabled = false, ConnectedName = "", ConnectedCount = 0 });
                    btOffVisibleOk = netW.BluetoothRowElement != null && ReferenceEquals(netW.RowsContainer.Children[0], netW.BluetoothRowElement);
                    netW.ApplyBluetoothForTest(btStatus);
                }
            }
            Check("network-bluetooth-top", btTopOk && btOffVisibleOk);
            bool netFit115 = false;
            string netFitDiag = "";
            if (netW != null)
            {
                // Regression: at the live 115% font scale the card must fit EVERY visible row (no bottom cut)
                finalStore.Data.WidgetFontScale = 115;
                foreach (var w in widgets) w.ApplyGlobalFontScale();
                netW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                netW.UpdateLayout();
                int rowN = netW.RowsContainer.Children.Count;
                var lastRow = rowN > 0 ? (FrameworkElement)netW.RowsContainer.Children[rowN - 1] : null;
                double lastBottom = lastRow != null ? lastRow.TranslatePoint(new Point(lastRow.ActualWidth, lastRow.ActualHeight), netW).Y : 0;
                var panelBottom = netW.RowsContainer.TranslatePoint(new Point(netW.RowsContainer.ActualWidth, netW.RowsContainer.ActualHeight), netW).Y;
                netFitDiag = "115: actualH=" + netW.ActualHeight.ToString("0.0")
                    + " rows=" + rowN + " lastRowBottom=" + lastBottom.ToString("0.0")
                    + " panelBottom=" + panelBottom.ToString("0.0");
                // Height must follow the content, at 100% AND at a reduced widget scale (live bug: 81% cut the last row)
                bool fit100 = rowN > 0 && netW.ActualHeight >= panelBottom - 0.5 && lastBottom <= netW.ActualHeight - 0.5;
                netW.SetScalePercent(81);
                netW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                netW.UpdateLayout();
                var panelBottom81 = netW.RowsContainer.TranslatePoint(new Point(netW.RowsContainer.ActualWidth, netW.RowsContainer.ActualHeight), netW).Y;
                var lastRow81 = rowN > 0 ? (FrameworkElement)netW.RowsContainer.Children[rowN - 1] : null;
                double lastBottom81 = lastRow81 != null ? lastRow81.TranslatePoint(new Point(lastRow81.ActualWidth, lastRow81.ActualHeight), netW).Y : 0;
                bool fit81 = rowN > 0 && netW.ActualHeight >= panelBottom81 - 0.5 && lastBottom81 <= netW.ActualHeight - 0.5;
                TraceStep("network-fit " + netFitDiag + " | 81%: actualH=" + netW.ActualHeight.ToString("0.0") + " lastRowBottom=" + lastBottom81.ToString("0.0") + " panelBottom=" + panelBottom81.ToString("0.0"));
                Capture(netW, Path.Combine(outputDirectory, "network-font115.png"));
                netW.SetScalePercent(100);
                netW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                netW.UpdateLayout();
                netFit115 = fit100 && fit81;
                finalStore.Data.WidgetFontScale = 100;
                foreach (var w in widgets) w.ApplyGlobalFontScale();
                netW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                netW.UpdateLayout();
            }
            {
                // Every widget settings dialog gets the shared Size slider (idempotent, binds to Position.Scale)
                var szClock = widgets.FirstOrDefault(w => w.Id == "clock");
                var szPanel = new StackPanel();
                bool szOk = false;
                if (szClock != null)
                {
                    GadgetAssets.SizeSettingsTarget = szClock;
                    GadgetAssets.AppendSizeSection(szPanel);
                    GadgetAssets.AppendSizeSection(szPanel);   // must not duplicate on rebuild
                    GadgetAssets.SizeSettingsTarget = null;
                    szOk = szPanel.Children.Count == 1 && ContainsText(szPanel, "اندازه");
                    double before = szClock.Position.Scale <= 0 ? 1.0 : szClock.Position.Scale;
                    szClock.SetScalePercent(120);
                    bool szScaled = Math.Abs(szClock.Position.Scale - 1.2) < 0.001 && szClock.Width > 0;
                    szClock.SetScalePercent((int)Math.Round(before * 100));
                    szOk = szOk && szScaled;
                }
                Check("settings-size-slider-all-widgets", szOk);
            }
            Check("network-fits-all-rows-115", netFit115);
            if (netW != null)
            {
                var netSetStack = new StackPanel { Margin = new Thickness(14) };
                netW.BuildSettingsContent(netSetStack, delegate { });
                var netSetWin = new Window
                {
                    Width = 320, Height = 580, ShowActivated = false,
                    FlowDirection = FlowDirection.RightToLeft,
                    Background = GadgetAssets.HexBrush("#F7F6F3"),
                    Content = new ScrollViewer { Content = netSetStack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
                };
                netSetWin.Left = -2600; netSetWin.Top = 60;
                netSetWin.Show();
                netSetWin.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                netSetWin.UpdateLayout();
                CaptureElement(netSetWin.Content as FrameworkElement, Path.Combine(outputDirectory, "network-settings.png"));
                var netSetSv = netSetWin.Content as ScrollViewer;
                if (netSetSv != null)
                {
                    netSetSv.ScrollToEnd();
                    netSetWin.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                    CaptureElement(netSetSv, Path.Combine(outputDirectory, "network-settings-bottom.png"));
                }
                Check("network-settings-size-slider", ContainsText(netSetWin.Content as DependencyObject, "اندازه"));
                netSetWin.Close();
            }
            Check("default-light-mode", !finalStore.Data.DarkMode);

            var doffW = widgets.OfType<DisplayOffWidget>().FirstOrDefault();
            bool doffOk = false;
            if (doffW != null)
            {
                bool notDragPwr = !NativeWidget.IsDragSurface(doffW.PowerButtonElement);
                bool notDragChip = !NativeWidget.IsDragSurface(doffW.FirstChipElement);
                doffW.TriggerChip(5);
                bool started = doffW.HasActiveTimer;
                doffW.TriggerChip(5);
                bool stopped = !doffW.HasActiveTimer;
                doffOk = notDragPwr && notDragChip && started && stopped;
            }
            Check("displayoff-buttons-clickable", doffOk);

            var ipW = widgets.OfType<IpInfoWidget>().FirstOrDefault();
            bool ipBtnOk = false;
            if (ipW != null)
            {
                var run = new System.Windows.Documents.Run("کپی");
                var tb = new TextBlock(); tb.Inlines.Add(run);
                var bdr = new Border { Cursor = System.Windows.Input.Cursors.Hand, Child = tb };
                bool runSafe = !NativeWidget.IsDragSurface(run);
                ipBtnOk = runSafe
                    && !NativeWidget.IsDragSurface(ipW.CopyButtonElement)
                    && !NativeWidget.IsDragSurface(ipW.RefreshButtonElement)
                    && !NativeWidget.IsDragSurface(ipW.DetailsButtonElement);
            }
            Check("ipinfo-buttons-clickable", ipBtnOk);

            var top5W = widgets.OfType<TopFiveWidget>().FirstOrDefault();
            bool top5BgOnly = false;
            if (top5W != null)
            {
                var tOpts = finalStore.Data.OptionsFor("topfive10");
                string prevOp = tOpts.ContainsKey("opacity") ? tOpts["opacity"] : "255";
                tOpts["opacity"] = "75";
                top5W.ApplySkin();
                top5BgOnly = top5W.BgOpacityValue < 0.35 && top5W.RootOpacityValue > 0.99 && top5W.RowsOpacityValue > 0.99;
                top5W.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                top5W.UpdateLayout();
                Capture(top5W, Path.Combine(outputDirectory, "topfive10-transparent.png"));
                tOpts["opacity"] = prevOp;
                top5W.ApplySkin();
            }
            Check("topfive-bg-only-opacity", top5BgOnly);
            bool top5HotOk = false;
            if (top5W != null)
            {
                // Usage-heavy rows must turn red: CPU >= 50% and RAM >= 1 GiB
                top5W.ApplyRowsForTest(false, new[] { "hot.exe", "idle.exe" }, new double[] { 72, 4 });
                bool hotCpu = top5W.RowIsHot(0) && !top5W.RowIsHot(1);
                top5W.ApplyRowsForTest(true, new[] { "big.exe", "small.exe" }, new double[] { 2048, 100 });
                bool hotMem = top5W.RowIsHot(0) && !top5W.RowIsHot(1);
                top5W.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                top5W.UpdateLayout();
                Capture(top5W, Path.Combine(outputDirectory, "topfive10-hot.png"));
                top5HotOk = hotCpu && hotMem;
                top5W.Refresh();
            }
            Check("topfive-hot-row-red", top5HotOk);
            bool braunSecOk = false;
            {
                var bw = widgets.FirstOrDefault(w => w.Id == "braunclock") as BraunClockWidget;
                if (bw != null)
                {
                    bw.Opts["sec"] = "1";
                    bw.ApplySkin();
                    bw.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                    bw.UpdateLayout();
                    bw.SetSecondForTest(270);
                    bw.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                    bw.UpdateLayout();
                    Capture(bw, Path.Combine(outputDirectory, "braunclock-second.png"));
                    braunSecOk = Math.Abs(bw.SecondRotTransform.CenterX - 98.0) < 0.01 && Math.Abs(bw.SecondRotTransform.CenterY - 98.0) < 0.01 && bw.SecondRotTransform.Angle == 270.0;
                    bw.Opts["sec"] = "0";
                    bw.ApplySkin();
                }
            }
            Check("braunclock-second-pivot", braunSecOk);
            Check("braunclock-assets", braunAssetsOk);

            var asr = widgets.OfType<AutoShutdownWidget>().FirstOrDefault();
            var monW = widgets.OfType<MonitorWidget>().FirstOrDefault();
            if (monW != null)
            {
                var monOpts = finalStore.Data.OptionsFor("monitor");
                string prevGpu = monOpts.ContainsKey("mod_gpu") ? monOpts["mod_gpu"] : "0";
                monOpts["mod_gpu"] = "1";
                monW.RefreshLocalization();
                monW.RecomputeHeight();
                // Trigger ApplySkin via public Refresh or update layout directly
                var mi = typeof(MonitorWidget).GetMethod("ApplySkin", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (mi != null) mi.Invoke(monW, null);
                monW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                monW.UpdateLayout();
                double monH = monW.Height;
                Check("monitor-gpu-no-clip", monH >= 260 && monW.ActualHeight >= 260);
                Capture(monW, Path.Combine(outputDirectory, "monitor-gpu.png"));
                monOpts["mod_gpu"] = prevGpu;
                if (mi != null) mi.Invoke(monW, null);
            }
            bool monTempOk = false;
            if (monW != null && monW.TempCardElement != null)
            {
                var monOpts = finalStore.Data.OptionsFor("monitor");
                string prevTemp = monOpts.ContainsKey("mod_temp") ? monOpts["mod_temp"] : "1";
                monOpts["mod_temp"] = "1";
                monW.RefreshForTest();
                monW.RecomputeHeight();
                bool cpuTemp = monW.SampleTempSyncForTest();
                monW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                monW.UpdateLayout();
                string tt = monW.TempValuesText;
                double tempTop = monW.TempCardElement.TranslatePoint(new Point(0, 0), monW).Y;
                double netTop = monW.NetCardElement.TranslatePoint(new Point(0, 0), monW).Y;
                double tempH = monW.TempCardElement.ActualHeight, ramH = monW.RamCardElement.ActualHeight;
                monW.SetTempForTest(0, 95);
                string hotHex = monW.TempCellColorHex(0);
                monW.SetTempForTest(0, 40);
                string coolHex = monW.TempCellColorHex(0);
                bool redWhenOver = hotHex == "#FFEF4444" && coolHex == "#FF10B981";
                TraceStep("monitor temp texts=" + tt + " tempTop=" + tempTop.ToString("0.0") + " netTop=" + netTop.ToString("0.0") + " tempH=" + tempH.ToString("0.0") + " ramH=" + ramH.ToString("0.0") + " hot=" + hotHex + " cool=" + coolHex);
                monTempOk = cpuTemp && tt.Contains("°") && monW.TempCardElement.Visibility == Visibility.Visible
                    && tempTop > netTop && Math.Abs(tempH - ramH) <= 4.0 && redWhenOver;
                Check("monitor-temp-card", monTempOk);
                Capture(monW, Path.Combine(outputDirectory, "monitor-temp.png"));
                monOpts["mod_temp"] = prevTemp;
                monW.RefreshForTest();
            }
            bool monValueScaleOk = false;
            if (monW != null)
            {
                var monOpts = finalStore.Data.OptionsFor("monitor");
                string prevVs = monOpts.ContainsKey("vscale") ? monOpts["vscale"] : null;
                monOpts["vscale"] = "100";
                monW.SetValueScaleForTest(100);
                monW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                monW.UpdateLayout();
                double smallCpu = monW.CpuValueFontSize, smallTemp = monW.TempValueFontSize, titleFs = monW.TitleFontSize, smallH = monW.Height;
                double smallCardH = monW.CardActualHeightForTest, smallValH = monW.CpuValueHeightForTest;
                double smallDyn = monW.DynamicHeightForTest, smallDes = monW.CardDesiredHeight;
                monOpts["vscale"] = "140";
                monW.SetValueScaleForTest(140);
                monW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                monW.UpdateLayout();
                double bigCpu = monW.CpuValueFontSize, bigTemp = monW.TempValueFontSize, bigH = monW.Height;
                double bigCardH = monW.CardActualHeightForTest, bigValH = monW.CpuValueHeightForTest;
                Capture(monW, Path.Combine(outputDirectory, "monitor-values140.png"));
                TraceStep("monitor values cpu " + smallCpu.ToString("0.0") + "->" + bigCpu.ToString("0.0") + " temp " + smallTemp.ToString("0.0") + "->" + bigTemp.ToString("0.0") + " title " + titleFs.ToString("0.0") + " h " + smallH.ToString("0.0") + "->" + bigH.ToString("0.0") + " dyn " + monW.DynamicHeightForTest.ToString("0.0") + " cardDesired " + monW.CardDesiredHeight.ToString("0.0") + " actual " + monW.ActualHeight.ToString("0.0") + " cardActual " + smallCardH.ToString("0.0") + "->" + bigCardH.ToString("0.0") + " valH " + smallValH.ToString("0.0") + "->" + bigValH.ToString("0.0") + " smallDyn " + smallDyn.ToString("0.0") + " smallDes " + smallDes.ToString("0.0"));
                monValueScaleOk = Math.Abs(smallCpu - 11.5) < 0.01 && Math.Abs(bigCpu - 16.1) < 0.01
                    && Math.Abs(smallTemp - 12.5) < 0.01 && Math.Abs(bigTemp - 17.5) < 0.01
                    && Math.Abs(titleFs - 12.0) < 0.01 && bigH > smallH + 4;
                Check("monitor-value-scale", monValueScaleOk);
                if (prevVs == null) monOpts.Remove("vscale"); else monOpts["vscale"] = prevVs;
                monW.ApplyValueTypography();
                Check("monitor-value-scale-restore", Math.Abs(monW.CpuValueFontSize - 14.95) < 0.01);

                // Regression: a scaled widget (LayoutTransform 74%) measuring in parent coords collapsed
                // the card height and cut off the bottom rows (temperature card).
                double baseDyn = monW.DynamicHeightForTest;
                monW.SetScalePercent(74);
                monW.RefreshForTest();
                double dyn74 = monW.DynamicHeightForTest;
                double h74 = monW.Height;
                monW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                monW.UpdateLayout();
                TraceStep("monitor scaled74 dyn " + baseDyn.ToString("0.0") + "->" + dyn74.ToString("0.0") + " H=" + h74.ToString("0.0") + " expected=" + Math.Round(dyn74 * 0.74).ToString("0.0"));
                Check("monitor-scaled-height", Math.Abs(dyn74 - baseDyn) < 2.5 && Math.Abs(h74 - Math.Round(dyn74 * 0.74)) < 1.0);
                monW.SetScalePercent(100);
                monW.RefreshForTest();
            }
            var drvW = widgets.OfType<DrivesActivityWidget>().FirstOrDefault();
            bool drvOk = false;
            if (drvW != null)
            {
                drvW.SampleSyncForTest();
                System.Threading.Thread.Sleep(350);
                int n = drvW.SampleSyncForTest();
                drvW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                drvW.UpdateLayout();
                string busyC = drvW.BusyTextFor("C:");
                Capture(drvW, Path.Combine(outputDirectory, "driveactivity-live.png"));
                TraceStep("driveactivity rows=" + n + " C=" + busyC + " colors " + DrivesActivityWidget.BusyColorHex(30) + "/" + DrivesActivityWidget.BusyColorHex(70) + "/" + DrivesActivityWidget.BusyColorHex(95));
                drvOk = n >= 1 && drvW.HasSettings && drvW.RowCount >= 1 && busyC != null && busyC.Contains("٪")
                    && DrivesActivityWidget.BusyColorHex(30) == "#FF0EA5E9"
                    && DrivesActivityWidget.BusyColorHex(70) == "#FFF59E0B"
                    && DrivesActivityWidget.BusyColorHex(95) == "#FFEF4444"
                    && File.Exists(Path.Combine(outputDirectory, "driveactivity.png"));
            }
            Check("driveactivity-widget", drvOk);
            bool asrSetOk = false;
            if (asr != null)
            {
                var asrWin = asr.BuildSettingsWindow();
                asrWin.Left = -2400;
                asrWin.Top = 60;
                asrWin.Show();
                asrWin.UpdateLayout();
                asrWin.Dispatcher.Invoke(DispatcherPriority.Render, new Action(delegate { }));
                var asrRoot = asrWin.Content as FrameworkElement;
                if (asrRoot != null) CaptureElement(asrRoot, Path.Combine(outputDirectory, "autoshutdown-settings.png"));
                asrSetOk = asrWin.ActualWidth >= 200 && asrWin.ActualHeight >= 460 && File.Exists(Path.Combine(outputDirectory, "autoshutdown-settings.png"));
                asrWin.Close();
            }
            Check("autoshutdown-settings-classic", asrSetOk);

            var dockW = widgets.OfType<DockWidget>().FirstOrDefault();
            bool dockHoldGateOk = false;
            bool dockReorderOk = false;
            bool dockTrashDeleteOk = false;
            bool dockCancelRestoreOk = false;
            if (dockW != null && dockW.ItemCount >= 3)
            {
                var origLabels = dockW.ItemLabels;
                var origCount = dockW.ItemCount;
                Point p0 = dockW.GetSlotCenterForTest(0);
                Point p2 = dockW.GetSlotCenterForTest(2);

                // 1) 2-second hold gate: < 2000ms must NOT arm drag; moving > 10px before 2s cancels hold; >= 2000ms arms drag
                dockW.BeginIconHoldForTest(0, p0);
                dockW.TickHoldAt(1200);
                bool midHoldState = dockW.IsHolding && !dockW.IsDragActive && dockW.HoldProgress > 0.45 && dockW.HoldProgress < 0.70;
                dockW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                dockW.UpdateLayout();
                Capture(dockW, Path.Combine(outputDirectory, "dock-hold-progress.png"));

                // Moving > 10px before 2s must cancel hold without arming drag
                dockW.MoveIconPointer(new Point(p0.X + 16, p0.Y));
                bool cancelledOnMove = !dockW.IsHolding && !dockW.IsDragActive;

                // Fresh hold to full 2000ms arms drag pickup + creates floating ghost window
                dockW.BeginIconHoldForTest(0, p0);
                dockW.TickHoldAt(1900);
                bool notArmedAt1900 = dockW.IsHolding && !dockW.IsDragActive;
                dockW.TickHoldAt(DockWidget.HoldDurationMs);
                bool armedAt2000 = !dockW.IsHolding && dockW.IsDragActive && dockW.HasActiveGhostWindow;
                dockHoldGateOk = DockWidget.HoldDurationMs == 2000 && midHoldState && cancelledOnMove && notArmedAt1900 && armedAt2000;

                // 2) Cancel during active drag restores original order cleanly and closes ghost
                dockW.MoveIconPointer(p2);
                bool swappedDuringDrag = dockW.ItemLabels.Length == origCount && dockW.ItemLabels[2] == origLabels[0];
                dockW.CancelIconInteraction();
                dockCancelRestoreOk = swappedDuringDrag && !dockW.IsDragActive && !dockW.HasActiveGhostWindow && dockW.ItemLabels[0] == origLabels[0];

                // 3) Reorder after 2s hold and drop inside bar commits new order
                dockW.BeginIconHoldForTest(0, p0);
                dockW.TickHoldAt(DockWidget.HoldDurationMs);
                dockW.MoveIconPointer(p2);
                dockW.EndIconInteraction(p2, true);
                string persistedOrder = finalStore.Data.OptionsFor("dock").ContainsKey("items") ? finalStore.Data.OptionsFor("dock")["items"] : "";
                dockReorderOk = !dockW.IsDragActive
                    && !dockW.HasActiveGhostWindow
                    && dockW.ItemCount == origCount
                    && dockW.ItemLabels[2] == origLabels[0]
                    && dockW.ItemLabels[0] == origLabels[1]
                    && persistedOrder.IndexOf(origLabels[1], StringComparison.Ordinal) < persistedOrder.IndexOf(origLabels[0], StringComparison.Ordinal);

                // 4) Drag outside on ALL 4 sides enters trash mode, releasing deletes item
                Point curP0 = dockW.GetSlotCenterForTest(0);
                string victimLabel = dockW.ItemLabels[0];
                dockW.BeginIconHoldForTest(0, curP0);
                dockW.TickHoldAt(DockWidget.HoldDurationMs);
                dockW.MoveIconPointer(new Point(curP0.X, -60));
                bool trashTop = dockW.IsTrashMode;
                dockW.MoveIconPointer(new Point(curP0.X, dockW.IconLayerHeight + 60));
                bool trashBottom = dockW.IsTrashMode;
                dockW.MoveIconPointer(new Point(-60, curP0.Y));
                bool trashLeft = dockW.IsTrashMode;
                dockW.MoveIconPointer(new Point(dockW.IconLayerWidth + 60, curP0.Y));
                bool trashRight = dockW.IsTrashMode;
                dockW.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                dockW.UpdateLayout();
                Capture(dockW, Path.Combine(outputDirectory, "dock-trash-mode.png"));
                dockW.EndIconInteraction(new Point(dockW.IconLayerWidth + 60, curP0.Y), true);
                dockTrashDeleteOk = trashTop && trashBottom && trashLeft && trashRight
                    && !dockW.IsDragActive && !dockW.IsTrashMode && !dockW.HasActiveGhostWindow
                    && dockW.ItemCount == origCount - 1
                    && !dockW.ItemLabels.Contains(victimLabel);
            }
            Check("dock-hold-2s-gate", dockHoldGateOk);
            Check("dock-hold-cancel-restores", dockCancelRestoreOk);
            Check("dock-hold-reorder", dockReorderOk);
            Check("dock-hold-drag-out-delete", dockTrashDeleteOk);

            int badMenus = 0;
            foreach (NativeWidget w in widgets)
            {
                var cm = w.ContextMenu;
                if (cm == null) { badMenus++; continue; }
                bool hasCloseSingle = false;
                bool hasBareQuit = false;
                foreach (object item in cm.Items)
                {
                    var mi = item as System.Windows.Controls.MenuItem;
                    if (mi == null) continue;
                    string hdr = (mi.Header ?? "").ToString().Trim();
                    if (hdr == "بستن این ویجت") hasCloseSingle = true;
                    if (hdr == "خروج") hasBareQuit = true;
                }
                if (!hasCloseSingle || hasBareQuit) badMenus++;
            }
            Check("context-menu-close-single", badMenus == 0);

            widgets[0].CloseWidget();
            widgets[0].Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
            Check("close-single-isolated", !widgets[0].IsVisible && !widgets[0].Enabled && widgets[1].IsVisible);
            widgets[0].ShowWidget();
            widgets[0].Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));

            var opaqueCorners = new List<string>();
            foreach (NativeWidget w in widgets)
            {
                string pngPath = Path.Combine(outputDirectory, w.Id + ".png");
                if (!File.Exists(pngPath)) continue;
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(pngPath);
                bmp.EndInit();
                int bw = bmp.PixelWidth, bh = bmp.PixelHeight;
                int stride = bw * 4;
                byte[] px = new byte[stride * bh];
                bmp.CopyPixels(px, stride, 0);
                int aTL = px[3];
                int aTR = px[(bw - 1) * 4 + 3];
                int aBL = px[(bh - 1) * stride + 3];
                int aBR = px[(bh - 1) * stride + (bw - 1) * 4 + 3];
                if (aTL > 0 || aTR > 0 || aBL > 0 || aBR > 0)
                    opaqueCorners.Add(w.Id + "(" + aTL + "," + aTR + "," + aBL + "," + aBR + ")");
            }
            if (opaqueCorners.Count > 0) Lines.Add("OpaqueCorners=" + string.Join("; ", opaqueCorners.ToArray()));
            Check("transparent-rounded-corners", opaqueCorners.Count == 0);

            TraceStep("manager-construction");
            finalStore.Data.DarkMode = true;
            var managerContent = new DossierManager(widgets, finalStore, delegate { finalStore.Save(); return true; });
            var manager = new Window
            {
                Width = 1080, Height = 670, ShowActivated = false,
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
            CaptureElement(managerContent, Path.Combine(outputDirectory, "manager-1080.png"));
            foreach (int testWidth in new int[] { 1180, 900 })
            {
                TraceStep("manager-resize-" + testWidth);
                manager.Width = testWidth;
                manager.Height = testWidth >= 1000 ? 670 : 600;
                manager.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                manager.UpdateLayout();
                TraceStep("manager-render-start");
                CaptureElement(managerContent, Path.Combine(outputDirectory, "manager-" + testWidth + ".png"));
                TraceStep("manager-render-end");
            }
            TraceStep("manager-close");
            manager.Close();

            finalStore.Data.DarkMode = false;
            var lightContent = new DossierManager(widgets, finalStore, delegate { finalStore.Save(); return true; });
            var lightWin = new Window
            {
                Width = 1258, Height = 752, ShowActivated = false,
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = Theme.Font,
                Content = lightContent
            };
            lightWin.Show();
            lightWin.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
            lightWin.UpdateLayout();
            var cg = lightContent.CardGridElement;
            var vp = lightContent.ViewportElement;
            bool fullSpan = false;
            if (cg != null && vp != null && cg.Children.Count >= cg.Columns && cg.Columns >= 2)
            {
                double gridW = cg.ActualWidth;
                double vpW = vp.ViewportWidth;
                fullSpan = vpW > 200 && gridW >= vpW - 40 && lightContent.LanguageToggleButton != null;
            }
            Check("manager-no-empty-column", fullSpan);
            CaptureElement(lightContent, Path.Combine(outputDirectory, "manager-light.png"));
            lightWin.Close();

            // Verify English LTR bilingual mode too!
            L10n.Lang = "en";
            finalStore.Data.Language = "en";
            var enContent = new DossierManager(widgets, finalStore, delegate { finalStore.Save(); return true; });
            var enWin = new Window
            {
                Width = 1080, Height = 670, ShowActivated = false,
                FlowDirection = L10n.Flow,
                FontFamily = L10n.UiFont,
                Content = enContent
            };
            enWin.Show();
            enWin.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
            enWin.UpdateLayout();
            CaptureElement(enContent, Path.Combine(outputDirectory, "manager-light-en.png"));
            bool enRendered = enContent.FlowDirection == FlowDirection.LeftToRight
                && ContainsText(enContent, "All Widgets")
                && ContainsText(enContent, "Language: EN");
            enWin.Close();
            Check("bilingual-en-ltr", L10n.IsEn && L10n.Flow == FlowDirection.LeftToRight && enRendered);
            L10n.Lang = "fa";
            finalStore.Data.Language = "fa";
            finalStore.Data.DarkMode = false;

            // Verify global widget font scale affects multiple widget types cleanly, auto-expands Monitor & DualCalendar without clipping, & reverts with zero drift
            var monForFont = widgets.OfType<MonitorWidget>().FirstOrDefault();
            var dualForFont = widgets.OfType<DualCalendarWidget>().FirstOrDefault();
            double monBaseH = monForFont != null ? monForFont.Height : 0;
            double dualBaseH = dualForFont != null ? dualForFont.Height : 0;
            double clockBaseFs = FirstTextBlockFontSize(widgets.FirstOrDefault(w => w.Id == "clock"));
            double ipBaseFs = FirstTextBlockFontSize(widgets.FirstOrDefault(w => w.Id == "ipinfo"));
            double topBaseFs = FirstTextBlockFontSize(widgets.FirstOrDefault(w => w.Id == "topfive10"));
            double netBaseFs = FirstTextBlockFontSize(widgets.FirstOrDefault(w => w.Id == "network"));
            finalStore.Data.WidgetFontScale = 130;
            foreach (var w in widgets) w.ApplyGlobalFontScale();
            if (monForFont != null)
            {
                monForFont.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                Capture(monForFont, Path.Combine(outputDirectory, "monitor-font130.png"));
            }
            if (dualForFont != null)
            {
                dualForFont.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
                Capture(dualForFont, Path.Combine(outputDirectory, "dualcalendar-font130.png"));
            }
            double mon130H = monForFont != null ? monForFont.Height : 0;
            double dual130H = dualForFont != null ? dualForFont.Height : 0;
            double clockUp = FirstTextBlockFontSize(widgets.FirstOrDefault(w => w.Id == "clock"));
            double ipUp = FirstTextBlockFontSize(widgets.FirstOrDefault(w => w.Id == "ipinfo"));
            double topUp = FirstTextBlockFontSize(widgets.FirstOrDefault(w => w.Id == "topfive10"));
            double netUp = FirstTextBlockFontSize(widgets.FirstOrDefault(w => w.Id == "network"));
            finalStore.Data.WidgetFontScale = 100;
            foreach (var w in widgets) w.ApplyGlobalFontScale();
            double clockBack = FirstTextBlockFontSize(widgets.FirstOrDefault(w => w.Id == "clock"));
            double ipBack = FirstTextBlockFontSize(widgets.FirstOrDefault(w => w.Id == "ipinfo"));
            bool globalFontOk = clockBaseFs > 0 && ipBaseFs > 0 && topBaseFs > 0 && netBaseFs > 0
                && clockUp > clockBaseFs * 1.25 && ipUp > ipBaseFs * 1.25
                && topUp > topBaseFs * 1.25 && netUp > netBaseFs * 1.25
                && Math.Abs(clockBack - clockBaseFs) < 0.05 && Math.Abs(ipBack - ipBaseFs) < 0.05;
            TraceStep("gfs clock " + clockBaseFs.ToString("0.00") + "->" + clockUp.ToString("0.00") + " ip " + ipBaseFs.ToString("0.00") + "->" + ipUp.ToString("0.00") + " top " + topBaseFs.ToString("0.00") + "->" + topUp.ToString("0.00") + " net " + netBaseFs.ToString("0.00") + "->" + netUp.ToString("0.00") + " back " + clockBack.ToString("0.00") + "/" + ipBack.ToString("0.00"));
            Check("global-widget-font-scale", globalFontOk);
            Check("monitor-font-scale-no-clip", monForFont != null && mon130H > monBaseH + 10);
            Check("dualcalendar-font-scale-no-clip", dualForFont != null && dual130H > dualBaseH + 15);

            // Capture manager Settings & Layout tab to verify global font slider label
            var prefsMgr = new DossierManager(widgets, finalStore, delegate { finalStore.Save(); return true; });
            var prefsWin = new Window
            {
                Width = 1080, Height = 670, ShowActivated = false,
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = Theme.Font,
                Content = prefsMgr
            };
            prefsWin.Show();
            prefsMgr.SelectNav("prefs");
            prefsWin.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
            prefsWin.UpdateLayout();
            Check("prefs-global-font-label", ContainsText(prefsMgr, "اندازهٔ فونت همهٔ ویجت‌ها"));
            CaptureElement(prefsMgr, Path.Combine(outputDirectory, "manager-prefs.png"));
            prefsWin.Close();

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
