using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace NiHubNative
{
    public static class Persian
    {
        static readonly string[] Months = { "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };
        static readonly string[] WeekDays = { "یکشنبه", "دوشنبه", "سهشنبه", "چهارشنبه", "پنجشنبه", "جمعه", "شنبه" };
        static readonly PersianCalendar Calendar = new PersianCalendar();

        public static string Digits(object value)
        {
            string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            char[] chars = text.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (chars[i] >= '0' && chars[i] <= '9') chars[i] = (char)('۰' + chars[i] - '0');
            return new string(chars);
        }

        public static string Clock(DateTime time, bool seconds)
        {
            return Digits(time.ToString(seconds ? "HH:mm:ss" : "HH:mm", CultureInfo.InvariantCulture));
        }

        public static string Date(DateTime time)
        {
            return WeekDays[(int)time.DayOfWeek] + "، " + Digits(Calendar.GetDayOfMonth(time)) + " " + Months[Calendar.GetMonth(time) - 1] + " " + Digits(Calendar.GetYear(time));
        }

        public static string MonthTitle(DateTime time)
        {
            return Months[Calendar.GetMonth(time) - 1] + " " + Digits(Calendar.GetYear(time));
        }

        public static int Day(DateTime time) { return Calendar.GetDayOfMonth(time); }
        public static int Year(DateTime time) { return Calendar.GetYear(time); }
        public static int Month(DateTime time) { return Calendar.GetMonth(time); }
        public static int MonthLength(DateTime time) { return Calendar.GetDaysInMonth(Year(time), Month(time)); }
        public static DateTime MoveMonth(DateTime time, int delta) { return Calendar.AddMonths(time, delta); }
        public static int FirstColumn(DateTime time)
        {
            DateTime first = time.Date.AddDays(1 - Day(time));
            return ((int)first.DayOfWeek + 1) % 7;
        }
    }

    public sealed class MachineSample
    {
        public double CpuPercent;
        public double RamPercent;
        public double RamUsedGiB;
        public double RamTotalGiB;
        public bool CpuReady;
        public bool MemoryReady;
    }

    public sealed class NativeSystem
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus
        {
            public uint Length;
            public uint Load;
            public ulong TotalPhysical;
            public ulong AvailablePhysical;
            public ulong TotalPageFile;
            public ulong AvailablePageFile;
            public ulong TotalVirtual;
            public ulong AvailableVirtual;
            public ulong AvailableExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        long oldIdle, oldKernel, oldUser;
        bool initialized;

        public MachineSample Sample()
        {
            MachineSample sample = new MachineSample();
            MemoryStatus memory = new MemoryStatus();
            memory.Length = (uint)Marshal.SizeOf(typeof(MemoryStatus));
            if (GlobalMemoryStatusEx(ref memory) && memory.TotalPhysical > 0 && memory.AvailablePhysical <= memory.TotalPhysical)
            {
                sample.RamTotalGiB = memory.TotalPhysical / 1073741824.0;
                sample.RamUsedGiB = (memory.TotalPhysical - memory.AvailablePhysical) / 1073741824.0;
                sample.RamPercent = 100.0 * sample.RamUsedGiB / sample.RamTotalGiB;
                sample.MemoryReady = true;
            }
            long idle, kernel, user;
            if (GetSystemTimes(out idle, out kernel, out user))
            {
                long total = (kernel - oldKernel) + (user - oldUser);
                long unused = idle - oldIdle;
                if (initialized && total > 0 && unused >= 0 && unused <= total)
                {
                    sample.CpuPercent = 100.0 * (total - unused) / total;
                    sample.CpuReady = true;
                }
                oldIdle = idle;
                oldKernel = kernel;
                oldUser = user;
                initialized = true;
            }
            return sample;
        }
    }
}
