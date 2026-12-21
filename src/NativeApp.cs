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
        static Forms.NotifyIcon tray;
        static Mutex instance;
        static bool quitting;
        static readonly List<NativeWidget> widgets = new List<NativeWidget>();
        static readonly string root = AppDomain.CurrentDomain.BaseDirectory;

        [STAThread]
        public static int Main(string[] args)
        {
            bool testing = args.Length == 2 && args[0] == "--self-test";
            try
            {
                if (!testing)
                {
                    bool created;
                    instance = new Mutex(true, "Local\\NiHUB.Native.v2", out created);
                    if (!created) return 0;
                }
                app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Theme.InitFonts(root);
                if (testing) return SelfTest.Run(args[1]);
                store = new NativeStore(Path.Combine(root, "data"));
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
                ShowManager();
                app.SessionEnding += delegate { SaveAll(); };
                app.Exit += delegate { if (tray != null) { tray.Visible = false; tray.Dispose(); } };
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
                new DockWidget(source)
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
            tray.Text = "NiHUB Native 2";
            var menu = new Forms.ContextMenuStrip { RightToLeft = Forms.RightToLeft.Yes };
            menu.Items.Add("مدیریت گجت‌ها", null, delegate { ShowManager(); });
            menu.Items.Add("نمایش همه", null, delegate { SetAll(true); });
            menu.Items.Add("پنهان کردن همه", null, delegate { SetAll(false); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("خروج", null, delegate { Quit(); });
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { ShowManager(); };
            tray.Visible = true;
        }

        static void SetAll(bool visible)
        {
            foreach (NativeWidget widget in widgets)
            {
                widget.Enabled = visible;
                if (visible) widget.ShowWidget(); else widget.Hide();
            }
            SaveAll();
            if (manager != null && manager.IsVisible) manager.Content = ManagerContent();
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
            if (manager == null)
            {
                manager = new Window
                {
                    Title = "NiHUB Native 2 — مدیریت گجت‌ها",
                    Width = 1180, Height = 780, MinWidth = 860, MinHeight = 560,
                    Background = Theme.Brush(Color.FromRgb(242,238,228)), Foreground = Theme.Brush(Color.FromRgb(27,24,18)),
                    FontFamily = Theme.Font, FlowDirection = FlowDirection.RightToLeft,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen
                };
                manager.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
                {
                    if (!quitting) { e.Cancel = true; manager.Hide(); }
                };
            }
            manager.Content = ManagerContent();
            manager.Show();
            manager.WindowState = WindowState.Normal;
            manager.Activate();
        }

        static UIElement ManagerContent()
        {
            return new DossierManager(widgets, store, SaveAll);
        }
    }
}
