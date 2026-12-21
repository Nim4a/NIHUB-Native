using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace NiHubNative
{
    public sealed class AllCpuWidget : UtilityWidget
    {
        public override string Id { get { return "All_CPU_Meter"; } }
        public override string Title { get { return "All CPU Meter"; } }
        protected override Size BaseSize { get { return new Size(230, 190); } }
        protected override int DefaultRow { get { return 18; } }
        readonly List<Meter> cores = new List<Meter>();
        readonly List<TextBlock> coreValues = new List<TextBlock>();
        Meter totalMeter;
        TextBlock totalValue;
        readonly NativeSystem system = new NativeSystem();

        public AllCpuWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel();
            stack.Children.Add(L("All CPU Meter", 12, Theme.Muted, true));
            totalValue = L("…", 26, Theme.Text, true);
            totalValue.Margin = new Thickness(0, 2, 0, 4);
            stack.Children.Add(totalValue);
            totalMeter = new Meter(0, Theme.Accent2Color, 6);
            stack.Children.Add(totalMeter);
            var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 0) };
            int count = Math.Min(Environment.ProcessorCount, 8);
            for (int i = 0; i < count; i++)
            {
                var cell = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
                var value = L("", 10.5, Theme.Muted, false);
                value.FlowDirection = FlowDirection.LeftToRight;
                cell.Children.Add(L("هسته " + Persian.Digits(i + 1), 10.5, Theme.Muted, false));
                var meter = new Meter(0, Theme.GoodColor, 4);
                cell.Children.Add(new Border { Margin = new Thickness(0, 3, 0, 2), Child = meter });
                cell.Children.Add(value);
                cores.Add(meter);
                coreValues.Add(value);
                grid.Children.Add(cell);
            }
            stack.Children.Add(grid);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(2), Refresh);
            return stack;
        }

        void Refresh()
        {
            MachineSample sample = system.Sample();
            int value = (int)Math.Round(sample.CpuPercent);
            totalValue.Text = Persian.Digits(value) + "٪";
            totalMeter.Set(sample.CpuPercent / 100.0, value > 80 ? Theme.BadColor : value > 50 ? Theme.Accent2Color : Theme.GoodColor);
            double[] perCore = null;
            try
            {
                if (PerformanceCounterCategory.Exists("Processor"))
                {
                    var category = new PerformanceCounterCategory("Processor");
                    string[] instances = category.GetInstanceNames().Where(n => n != "_Total").OrderBy(n => n.Length).ThenBy(n => n).ToArray();
                    if (instances.Length > 0)
                    {
                        perCore = new double[instances.Length];
                        for (int i = 0; i < instances.Length; i++)
                        {
                            using (var counter = new PerformanceCounter("Processor", "% Processor Time", instances[i], true))
                            {
                                counter.NextValue();
                                perCore[i] = counter.NextValue();
                            }
                        }
                    }
                }
            }
            catch (Exception) { perCore = null; }
            for (int i = 0; i < cores.Count; i++)
            {
                double coreValue = perCore != null && i < perCore.Length ? perCore[i] : sample.CpuPercent;
                cores[i].Set(coreValue / 100.0, coreValue > 80 ? Theme.BadColor : Theme.GoodColor);
                coreValues[i].Text = Persian.Digits((int)Math.Round(coreValue)) + "٪";
            }
        }
    }

    public sealed class DrivesWidget : UtilityWidget
    {
        public override string Id { get { return "Drives_Meter"; } }
        public override string Title { get { return "Drives Meter"; } }
        protected override Size BaseSize { get { return new Size(230, 132); } }
        protected override int DefaultRow { get { return 19; } }
        readonly StackPanel list = new StackPanel();

        public DrivesWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var stack = new StackPanel();
            stack.Children.Add(L("Drives Meter", 12, Theme.Muted, true));
            stack.Children.Add(new Border { Height = 6 });
            stack.Children.Add(list);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(20), Refresh);
            return stack;
        }

        void Refresh()
        {
            list.Children.Clear();
            var drives = new List<DriveInfo>();
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                try { if ((drive.DriveType == DriveType.Fixed || drive.DriveType == DriveType.Removable) && drive.IsReady && drive.TotalSize > 0) drives.Add(drive); }
                catch (IOException) { }
            }
            if (drives.Count == 0) { list.Children.Add(L("دیسکی یافت نشد", 11.5, Theme.Muted, false)); return; }
            foreach (DriveInfo drive in drives.Take(4))
            {
                double total = drive.TotalSize / 1073741824.0;
                double free = drive.TotalFreeSpace / 1073741824.0;
                double used = 1.0 - free / total;
                var block = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
                var head = new DockPanel();
                var caption = L(drive.Name.TrimEnd('\\') + "  " + drive.DriveFormat, 11.5, Theme.Text, true);
                DockPanel.SetDock(caption, Dock.Right);
                head.Children.Add(caption);
                head.Children.Add(L(Persian.Digits(free.ToString("0", CultureInfo.InvariantCulture)) + " از " + Persian.Digits(total.ToString("0", CultureInfo.InvariantCulture)) + " گیگ آزاد", 10.5, Theme.Muted, false));
                block.Children.Add(head);
                block.Children.Add(new Border { Margin = new Thickness(0, 4, 0, 0), Child = new Meter(used, used > 0.88 ? Theme.BadColor : used > 0.7 ? Theme.Accent2Color : Theme.GoodColor, 5) });
                list.Children.Add(block);
            }
        }
    }

    public abstract class MonthWidget : UtilityWidget
    {
        TextBlock title;
        UniformGrid days;
        DateTime cursor = DateTime.Now;
        protected abstract bool Jalali { get; }
        protected virtual Color AccentBrush { get { return Theme.AccentColor; } }

        protected MonthWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            title = L("", 14, Theme.Text, true);
            title.VerticalAlignment = VerticalAlignment.Center;
            title.HorizontalAlignment = HorizontalAlignment.Center;
            var prev = Theme.IconButton("›", "ماه قبل", 24, delegate { cursor = Move(-1); Build(); });
            var next = Theme.IconButton("‹", "ماه بعد", 24, delegate { cursor = Move(1); Build(); });
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(prev, 0); header.Children.Add(prev);
            Grid.SetColumn(title, 1); header.Children.Add(title);
            Grid.SetColumn(next, 2); header.Children.Add(next);
            var week = new UniformGrid { Columns = 7, Margin = new Thickness(0, 6, 0, 2) };
            string[] names = Jalali ? new string[] { "ش", "ی", "د", "س", "چ", "پ", "ج" } : new string[] { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };
            foreach (string name in names)
            {
                var label = L(name, 10.5, Theme.Muted, false);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                if (!Jalali) label.FlowDirection = FlowDirection.LeftToRight;
                week.Children.Add(label);
            }
            days = new UniformGrid { Columns = 7 };
            var stack = new StackPanel();
            stack.Children.Add(header);
            stack.Children.Add(week);
            stack.Children.Add(days);
            Build();
            WhileVisible(TimeSpan.FromMinutes(5), Build);
            return stack;
        }

        DateTime Move(int delta)
        {
            return Jalali ? Persian.MoveMonth(cursor, delta) : cursor.AddMonths(delta);
        }

        void Build()
        {
            title.Text = Jalali ? Persian.MonthTitle(cursor) : cursor.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
            if (!Jalali) title.FlowDirection = FlowDirection.LeftToRight;
            days.Children.Clear();
            int first, length;
            bool same;
            int today;
            if (Jalali)
            {
                first = Persian.FirstColumn(cursor);
                length = Persian.MonthLength(cursor);
                today = Persian.Day(DateTime.Now);
                same = Persian.Month(cursor) == Persian.Month(DateTime.Now) && Persian.Year(cursor) == Persian.Year(DateTime.Now);
            }
            else
            {
                DateTime start = new DateTime(cursor.Year, cursor.Month, 1);
                first = (int)start.DayOfWeek;
                length = DateTime.DaysInMonth(cursor.Year, cursor.Month);
                DateTime now = DateTime.Now;
                today = now.Day;
                same = now.Month == cursor.Month && now.Year == cursor.Year;
            }
            for (int i = 0; i < first; i++) days.Children.Add(new Border());
            for (int day = 1; day <= length; day++)
            {
                bool isToday = same && day == today;
                var label = L(Jalali ? Persian.Digits(day) : day.ToString(CultureInfo.InvariantCulture), 11.5, isToday ? Brushes.White : Theme.Text, isToday);
                if (!Jalali) label.FlowDirection = FlowDirection.LeftToRight;
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.VerticalAlignment = VerticalAlignment.Center;
                label.Margin = new Thickness(0, 2, 0, 2);
                if (isToday)
                    days.Children.Add(new Border { Background = new SolidColorBrush(AccentBrush), CornerRadius = new CornerRadius(10), Width = 21, Height = 21, Child = label });
                else days.Children.Add(label);
            }
        }
    }

    public sealed class ShamsiCalendarWidget : MonthWidget
    {
        public override string Id { get { return "shamsi"; } }
        public override string Title { get { return "تقویم شمسی"; } }
        protected override Size BaseSize { get { return new Size(176, 196); } }
        protected override int DefaultRow { get { return 20; } }
        protected override bool Jalali { get { return true; } }
        protected override Color AccentBrush { get { return Color.FromRgb(217, 119, 6); } }
        public ShamsiCalendarWidget(NativeStore store) : base(store) { }
    }

    public sealed class GregorianCalendarWidget : MonthWidget
    {
        public override string Id { get { return "customcalendar"; } }
        public override string Title { get { return "Calendar"; } }
        protected override Size BaseSize { get { return new Size(176, 196); } }
        protected override int DefaultRow { get { return 21; } }
        protected override bool Jalali { get { return false; } }
        protected override Color AccentBrush { get { return Color.FromRgb(56, 189, 248); } }
        public GregorianCalendarWidget(NativeStore store) : base(store) { }
    }
}
