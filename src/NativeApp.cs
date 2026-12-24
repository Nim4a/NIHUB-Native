using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace NiHubNative
{
    public static class NativeApp
    {
        static Application app;
        static NativeStore store;
        static Window manager;
        static DossierManager managerView;
        static Forms.NotifyIcon tray;
        static Mutex instance;
        static EventWaitHandle quitEvent;
        static EventWaitHandle showEvent;
        static bool quitting;
        static readonly List<NativeWidget> widgets = new List<NativeWidget>();
        static readonly string root = AppDomain.CurrentDomain.BaseDirectory;

        const string MutexName = "Local\\NiHUB.Native.v2";
        const string QuitEventName = "Local\\NiHUB.Native.v2.Quit";
        const string ShowEventName = "Local\\NiHUB.Native.v2.Show";

        static void SignalNamedEvent(string name)
        {
            try
            {
                using (var ev = EventWaitHandle.OpenExisting(name)) ev.Set();
            }
            catch { }
        }

        public static string ResolveDataDir(string appRoot)
        {
            string local = Path.Combine(appRoot, "data");
            try
            {
                Directory.CreateDirectory(local);
                string probe = Path.Combine(local, ".write-probe-" + Process.GetCurrentProcess().Id);
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return local;
            }
            catch
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string fallback = Path.Combine(appData, "NIHUB Native");
                Directory.CreateDirectory(fallback);
                return fallback;
            }
        }

        static void StartIpcListener()
        {
            quitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEventName);
            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            var handles = new WaitHandle[] { quitEvent, showEvent };
            var listener = new Thread(delegate()
            {
                while (!quitting)
                {
                    int idx;
                    try { idx = WaitHandle.WaitAny(handles, 1000); }
                    catch { break; }
                    if (idx == 0)
                    {
                        try { if (app != null) app.Dispatcher.BeginInvoke(new Action(Quit)); } catch { }
                        break;
                    }
                    if (idx == 1)
                    {
                        try { if (app != null) app.Dispatcher.BeginInvoke(new Action(ShowManager)); } catch { }
                    }
                }
            });
            listener.IsBackground = true;
            listener.Start();
        }

        [STAThread]
        public static int Main(string[] args)
        {
            bool testing = args.Length == 2 && args[0] == "--self-test";
            bool wantQuit = Array.Exists(args, delegate(string a) { return string.Equals(a, "--quit", StringComparison.OrdinalIgnoreCase); });
            bool startInTray = Array.Exists(args, delegate(string a) { return string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase); });
            if (wantQuit)
            {
                SignalNamedEvent(QuitEventName);
                return 0;
            }
            try
            {
                if (!testing)
                {
                    bool created;
                    instance = new Mutex(true, MutexName, out created);
                    if (!created)
                    {
                        if (!startInTray) SignalNamedEvent(ShowEventName);
                        return 0;
                    }
                }
                app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Theme.InitFonts(root);
                if (testing) return SelfTest.Run(args[1]);
                StartIpcListener();
                store = new NativeStore(ResolveDataDir(root));
                L10n.Lang = store.Data.Language;
                Theme.IsDark = store.Data.DarkMode;
                GadgetAssets.DarkSettings = store.Data.DarkMode;
                bool firstRun = !File.Exists(store.FileName);
                ClipboardHub.Initialize(store);
                widgets.AddRange(CreateWidgets(store));
                if (firstRun)
                {
                    int imported = LegacyImporter.ImportReadOnly(store, widgets);
                    if (imported > 0) store.Save();
                }
                AssignDefaults(widgets);
                foreach (NativeWidget widget in widgets) widget.Initialize();
                CreateTray();
                foreach (NativeWidget widget in widgets) if (widget.Enabled) widget.ShowWidget();
                if (!startInTray) ShowManager();
                app.SessionEnding += delegate { SaveAll(); };
                app.Exit += delegate
                {
                    quitting = true;
                    if (tray != null) { tray.Visible = false; tray.Dispose(); }
                    if (quitEvent != null) { try { quitEvent.Set(); quitEvent.Dispose(); } catch { } }
                    if (showEvent != null) { try { showEvent.Dispose(); } catch { } }
                };
                return app.Run();
            }
            catch (Exception ex)
            {
                if (testing) File.WriteAllText(Path.Combine(args[1], "failure.txt"), ex.ToString());
                else MessageBox.Show(ex.Message, "NiHUB Native", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
            finally { if (instance != null) instance.Dispose(); }
        }

        public static NativeWidget[] CreateWidgets(NativeStore source)
        {
            return new NativeWidget[]
            {
                new ClockWidget(source),
                new CalendarWidget(source),
                new MonitorWidget(source),
                new NotesWidget(source),
                new NetworkWidget(source),
                new DiskWidget(source),
                new AnalogClockWidget(source),
                new FlipClockWidget(source),
                new CyberClockWidget(source),
                new DualCalendarWidget(source),
                new TopFiveWidget(source),
                new IpInfoWidget(source),
                new DisplayOffWidget(source),
                new AutoShutdownWidget(source),
                new VolumeWidget(source, false),
                new VolumeWidget(source, true),
                new WaveWidget(source),
                new ClipWidget(source),
                new AllCpuWidget(source),
                new DrivesWidget(source),
                new ShamsiCalendarWidget(source),
                new GregorianCalendarWidget(source),
                new MonitorOffWidget(source),
                new FlipClipWidget(source),
                new RetroClipWidget(source),
                new BraunClockWidget(source),
                new DockWidget(source),
                new DrivesActivityWidget(source)
            };
        }


        public static void AssignDefaults(IList<NativeWidget> list)
        {
            Rect area = SystemParameters.WorkArea;
            const double gap = 10, margin = 14;
            double columnRight = area.Right - margin;
            double y = area.Top + margin;
            double columnWidth = 0;
            foreach (NativeWidget widget in list.OrderBy(w => w.Order))
            {
                WidgetPosition position = widget.Position;
                if (position.X != 0 || position.Y != 0) continue;
                Size size = widget.PreferredSize;
                if (size.Width > area.Width - margin * 2) size.Width = area.Width - margin * 2;
                if (size.Height > area.Height - margin * 2) size.Height = area.Height - margin * 2;
                if (y + size.Height > area.Bottom - margin && y > area.Top + margin)
                {
                    columnRight -= columnWidth + gap;
                    y = area.Top + margin;
                    columnWidth = 0;
                }
                if (columnRight - size.Width < area.Left + margin)
                {
                    columnRight = area.Right - margin;
                    y = area.Top + margin;
                    columnWidth = 0;
                }
                position.X = Math.Round(Math.Max(area.Left + margin, columnRight - size.Width));
                position.Y = Math.Round(Math.Min(y, area.Bottom - margin - size.Height));
                y = position.Y + size.Height + gap;
                columnWidth = Math.Max(columnWidth, size.Width);
            }
        }

        static void CreateTray()
        {
            tray = new Forms.NotifyIcon();
            string icon = Path.Combine(root, "hub.ico");
            tray.Icon = File.Exists(icon) ? new System.Drawing.Icon(icon) : System.Drawing.SystemIcons.Application;
            tray.Text = "NiHUB Native";
            RebuildTrayMenu();
            tray.DoubleClick += delegate { ShowManager(); };
            tray.Visible = true;
        }

        public static void RebuildTrayMenu()
        {
            if (tray == null) return;
            var menu = new Forms.ContextMenuStrip { RightToLeft = L10n.IsEn ? Forms.RightToLeft.No : Forms.RightToLeft.Yes };
            menu.Items.Add(L10n.T("مدیریت ویجت‌ها", "Manage Widgets"), null, delegate { ShowManager(); });
            menu.Items.Add(L10n.T("نمایش همه", "Show All"), null, delegate { SetAllWidgets(true); });
            menu.Items.Add(L10n.T("بستن همهٔ ویجت‌ها", "Hide All Widgets"), null, delegate { SetAllWidgets(false); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(L10n.T("خروج کامل از NiHUB", "Quit NiHUB Completely"), null, delegate { Quit(); });
            tray.ContextMenuStrip = menu;
        }

        public static void ApplyLanguage(string lang)
        {
            L10n.Lang = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "fa";
            if (store != null && store.Data != null)
            {
                store.Data.Language = L10n.Lang;
                SaveAll();
            }
            RebuildTrayMenu();
            foreach (NativeWidget w in widgets) w.RefreshLocalization();
            if (manager != null)
            {
                manager.Title = L10n.T("NiHUB — مرکز کنترل ویجت‌ها", "NiHUB — Widget Control Center");
                manager.FlowDirection = L10n.Flow;
                manager.FontFamily = L10n.UiFont;
            }
            if (managerView != null) managerView.ApplyLanguageRefresh();
        }

        public static void SetAllWidgets(bool visible)
        {
            foreach (NativeWidget widget in widgets)
            {
                widget.Enabled = visible;
                if (visible) widget.ShowWidget(); else widget.Hide();
            }
            SaveAll();
            if (managerView != null) managerView.SyncAllWidgets();
        }

        public static void ArrangeActiveWidgets()
        {
            foreach (NativeWidget widget in widgets)
            {
                if (!widget.Enabled) continue;
                widget.Position.X = 0;
                widget.Position.Y = 0;
            }
            AssignDefaults(widgets.Where(w => w.Enabled).ToList());
            foreach (NativeWidget widget in widgets)
            {
                if (!widget.Enabled) continue;
                widget.Left = widget.Position.X;
                widget.Top = widget.Position.Y;
            }
            SaveAll();
        }

        public static void BringAllOnScreen()
        {
            double dpi = GadgetAssets.SystemDpiScale();
            Rect primary = SystemParameters.WorkArea;
            foreach (NativeWidget widget in widgets)
            {
                if (!widget.Enabled) continue;
                double w = widget.ActualWidth > 0 ? widget.ActualWidth : widget.PreferredSize.Width;
                double h = widget.ActualHeight > 0 ? widget.ActualHeight : widget.PreferredSize.Height;
                Rect target = primary;
                double cx = widget.Left + w / 2.0, cy = widget.Top + h / 2.0;
                double bestDist = double.MaxValue;
                foreach (var screen in Forms.Screen.AllScreens)
                {
                    var b = screen.WorkingArea;
                    var dipRect = new Rect(b.X / dpi, b.Y / dpi, b.Width / dpi, b.Height / dpi);
                    double nx = Math.Max(dipRect.Left, Math.Min(cx, dipRect.Right));
                    double ny = Math.Max(dipRect.Top, Math.Min(cy, dipRect.Bottom));
                    double d = (cx - nx) * (cx - nx) + (cy - ny) * (cy - ny);
                    if (d < bestDist) { bestDist = d; target = dipRect; }
                }
                double x = Math.Max(target.Left + 8, Math.Min(target.Right - Math.Min(w, target.Width) - 8, widget.Left));
                double y = Math.Max(target.Top + 8, Math.Min(target.Bottom - Math.Min(h, target.Height) - 8, widget.Top));
                widget.Left = Math.Round(x);
                widget.Top = Math.Round(y);
                widget.Position.X = widget.Left;
                widget.Position.Y = widget.Top;
            }
            SaveAll();
        }

        public static void NotifyWidgetChanged(NativeWidget widget)
        {
            if (managerView != null)
                managerView.SyncWidget(widget);
        }

        public static void ApplyManagerTheme(bool dark)
        {
            Theme.IsDark = dark;
            GadgetAssets.DarkSettings = dark;
            if (manager == null) return;
            manager.Background = Theme.Brush(dark ? Color.FromRgb(20, 19, 18) : Color.FromRgb(246, 245, 240));
            manager.Foreground = Theme.Brush(dark ? Color.FromRgb(245, 243, 238) : Color.FromRgb(28, 25, 23));
            GadgetAssets.ApplyDarkTitleBar(manager, dark);
        }

        static bool SaveAll()
        {
            try
            {
                foreach (NativeWidget widget in widgets) widget.SavePositionNow();
                store.Save();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("ذخیره انجام نشد.\n" + ex.Message, "NiHUB Native", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        public static void Quit()
        {
            if (quitting || !SaveAll()) return;
            quitting = true;
            app.Shutdown();
        }

        public static void ShowManager()
        {
            bool dark = store != null && store.Data != null ? store.Data.DarkMode : false;
            Theme.IsDark = dark;
            GadgetAssets.DarkSettings = dark;
            if (manager == null)
            {
                manager = new Window
                {
                    Title = L10n.T("NiHUB — مرکز کنترل ویجت‌ها", "NiHUB — Widget Control Center"),
                    Width = 1080, Height = 670, MinWidth = 840, MinHeight = 540,
                    Background = Theme.Brush(dark ? Color.FromRgb(20, 19, 18) : Color.FromRgb(246, 245, 240)),
                    Foreground = Theme.Brush(dark ? Color.FromRgb(245, 243, 238) : Color.FromRgb(28, 25, 23)),
                    FontFamily = L10n.UiFont, FlowDirection = L10n.Flow,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen
                };
                GadgetAssets.ApplyRoundedWindowCorners(manager);
                GadgetAssets.ApplyDarkTitleBar(manager, dark);
                manager.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
                {
                    if (!quitting) { e.Cancel = true; manager.Hide(); }
                };
            }
            if (managerView == null)
            {
                managerView = new DossierManager(widgets, store, SaveAll);
                manager.Content = managerView;
            }
            else
            {
                managerView.SyncAllWidgets();
            }
            ApplyManagerTheme(dark);
            manager.Show();
            manager.WindowState = WindowState.Normal;
            manager.Activate();
        }
    }
}
