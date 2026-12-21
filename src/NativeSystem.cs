using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace NiHubNative
{
    public static class Persian
    {
        static readonly string[] Months = { "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };
        static readonly string[] WeekDays = { "یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه", "شنبه" };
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

        public static string WeekDayName(DateTime time) { return WeekDays[(int)time.DayOfWeek]; }
        public static string WeekdayName(DayOfWeek day) { return WeekDays[(int)day]; }
        public static string MonthName(DateTime time) { return Months[Calendar.GetMonth(time) - 1]; }
        public static string MonthName(int month) { return Months[Math.Max(0, Math.Min(11, month - 1))]; }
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
        public double PageUsedGiB;
        public double PageTotalGiB;
        public double NetRxBps;
        public double NetTxBps;
        public bool CpuReady;
        public bool MemoryReady;
    }

    public sealed class NetAdapterInfo
    {
        public string Name;
        public string Kind;   // "wifi", "eth", "tunnel"
        public bool AdminEnabled;
        public bool Up;
        public int Signal;    // -1 if N/A, 0..100 for Wi-Fi
        public string IPv4;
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

        [StructLayout(LayoutKind.Sequential)]
        struct SystemProcessorPerformanceInformation
        {
            public long IdleTime;
            public long KernelTime;
            public long UserTime;
            public long DpcTime;
            public long InterruptTime;
            public uint InterruptCount;
        }

        [DllImport("ntdll.dll")]
        static extern int NtQuerySystemInformation(int infoClass, IntPtr buffer, int length, out int returnLength);

        const int SystemProcessorPerformanceInformationClass = 8;

        long oldIdle, oldKernel, oldUser;
        bool initialized;
        long[] prevCoreIdle;
        long[] prevCoreTotal;
        long prevRx, prevTx;
        DateTime prevNetUtc;

        public double[] SamplePerCore()
        {
            int count = Math.Max(1, Environment.ProcessorCount);
            int itemSize = Marshal.SizeOf(typeof(SystemProcessorPerformanceInformation));
            int bufSize = itemSize * count;
            IntPtr buffer = Marshal.AllocHGlobal(bufSize);
            try
            {
                int returned;
                int status = NtQuerySystemInformation(SystemProcessorPerformanceInformationClass, buffer, bufSize, out returned);
                if (status != 0 || returned < itemSize) return null;
                int actual = Math.Min(count, returned / itemSize);
                double[] result = new double[actual];
                long[] curIdle = new long[actual];
                long[] curTotal = new long[actual];
                for (int i = 0; i < actual; i++)
                {
                    IntPtr ptr = new IntPtr(buffer.ToInt64() + i * itemSize);
                    var info = (SystemProcessorPerformanceInformation)Marshal.PtrToStructure(ptr, typeof(SystemProcessorPerformanceInformation));
                    curIdle[i] = info.IdleTime;
                    curTotal[i] = info.KernelTime + info.UserTime;
                    if (prevCoreIdle != null && i < prevCoreIdle.Length)
                    {
                        long dt = curTotal[i] - prevCoreTotal[i];
                        long di = curIdle[i] - prevCoreIdle[i];
                        if (dt > 0 && di >= 0 && di <= dt)
                            result[i] = Math.Max(0.0, Math.Min(100.0, 100.0 * (dt - di) / dt));
                    }
                }
                bool hadPrev = prevCoreIdle != null;
                prevCoreIdle = curIdle;
                prevCoreTotal = curTotal;
                return hadPrev ? result : null;
            }
            catch (Exception) { return null; }
            finally { Marshal.FreeHGlobal(buffer); }
        }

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
                sample.PageTotalGiB = memory.TotalPageFile / 1073741824.0;
                sample.PageUsedGiB = memory.AvailablePageFile <= memory.TotalPageFile
                    ? (memory.TotalPageFile - memory.AvailablePageFile) / 1073741824.0 : 0;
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
            try
            {
                long rx = 0, tx = 0;
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var stats = ni.GetIPv4Statistics();
                    rx += stats.BytesReceived;
                    tx += stats.BytesSent;
                }
                DateTime now = DateTime.UtcNow;
                if (prevNetUtc != DateTime.MinValue)
                {
                    double dt = (now - prevNetUtc).TotalSeconds;
                    if (dt > 0.15)
                    {
                        sample.NetRxBps = Math.Max(0, (rx - prevRx) / dt);
                        sample.NetTxBps = Math.Max(0, (tx - prevTx) / dt);
                    }
                }
                prevRx = rx;
                prevTx = tx;
                prevNetUtc = now;
            }
            catch { }
            return sample;
        }

        public static string CpuBrandName()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    string name = key != null ? Convert.ToString(key.GetValue("ProcessorNameString")) : "";
                    if (!String.IsNullOrEmpty(name)) return Regex.Replace(name.Trim(), @"\s+", " ");
                }
            }
            catch { }
            return "Processor";
        }

        public static List<NetAdapterInfo> ListNetworkAdapters()
        {
            var result = new List<NetAdapterInfo>();
            var wifiSignals = ReadWifiSignals();
            var byName = new Dictionary<string, NetAdapterInfo>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    string desc = (ni.Description ?? "").ToLowerInvariant();
                    string name = ni.Name ?? "";
                    if (desc.Contains("pseudo") || desc.Contains("kernel debug") || desc.Contains("teredo") || desc.Contains("isatap")) continue;
                    string kind = "eth";
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || name.IndexOf("wi-fi", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("wifi", StringComparison.OrdinalIgnoreCase) >= 0)
                        kind = "wifi";
                    else if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel || desc.Contains("tun") || desc.Contains("wireguard") || desc.Contains("vpn") || desc.Contains("wintun") || desc.Contains("sing") || desc.Contains("tap"))
                        kind = "tunnel";
                    string ip = "";
                    try
                    {
                        foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                            if (ua.Address.AddressFamily == AddressFamily.InterNetwork) { ip = ua.Address.ToString(); break; }
                    }
                    catch { }
                    int sig = -1;
                    int s;
                    if (wifiSignals.TryGetValue(name, out s)) sig = s;
                    var info = new NetAdapterInfo
                    {
                        Name = name,
                        Kind = kind,
                        AdminEnabled = true,
                        Up = ni.OperationalStatus == OperationalStatus.Up,
                        Signal = sig,
                        IPv4 = ip
                    };
                    byName[name] = info;
                    result.Add(info);
                }
                // Merge administratively disabled interfaces from `netsh interface show interface`
                string netsh = RunQuiet("netsh.exe", "interface show interface", 2000);
                if (!String.IsNullOrEmpty(netsh))
                {
                    foreach (string rawLine in netsh.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var m = Regex.Match(rawLine.Trim(), @"^(Enabled|Disabled)\s+(Connected|Disconnected)\s+\S+\s+(.+)$", RegexOptions.IgnoreCase);
                        if (!m.Success) continue;
                        bool admin = m.Groups[1].Value.Equals("Enabled", StringComparison.OrdinalIgnoreCase);
                        bool conn = m.Groups[2].Value.Equals("Connected", StringComparison.OrdinalIgnoreCase);
                        string ifName = m.Groups[3].Value.Trim();
                        NetAdapterInfo existing;
                        if (byName.TryGetValue(ifName, out existing))
                        {
                            existing.AdminEnabled = admin;
                            existing.Up = conn;
                        }
                        else
                        {
                            string k = ifName.IndexOf("wi-fi", StringComparison.OrdinalIgnoreCase) >= 0 || ifName.IndexOf("wifi", StringComparison.OrdinalIgnoreCase) >= 0 ? "wifi"
                                : (ifName.IndexOf("vpn", StringComparison.OrdinalIgnoreCase) >= 0 || ifName.IndexOf("tun", StringComparison.OrdinalIgnoreCase) >= 0 ? "tunnel" : "eth");
                            var added = new NetAdapterInfo { Name = ifName, Kind = k, AdminEnabled = admin, Up = conn, Signal = -1, IPv4 = "" };
                            byName[ifName] = added;
                            result.Add(added);
                        }
                    }
                }
            }
            catch { }
            result.Sort((a, b) =>
            {
                int sa = (a.Up ? 0 : a.AdminEnabled ? 1 : 2) * 10 + (a.Kind == "wifi" ? 0 : a.Kind == "eth" ? 1 : 2);
                int sb = (b.Up ? 0 : b.AdminEnabled ? 1 : 2) * 10 + (b.Kind == "wifi" ? 0 : b.Kind == "eth" ? 1 : 2);
                int c = sa.CompareTo(sb);
                return c != 0 ? c : StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            });
            return result;
        }

        static Dictionary<string, int> ReadWifiSignals()
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            string outp = RunQuiet("netsh.exe", "wlan show interfaces", 1500);
            if (String.IsNullOrEmpty(outp)) return map;
            string cur = null;
            foreach (string line in outp.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var mn = Regex.Match(line, @"^\s*Name\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                if (mn.Success) { cur = mn.Groups[1].Value.Trim(); continue; }
                var ms = Regex.Match(line, @"^\s*Signal\s*:\s*(\d+)\s*%", RegexOptions.IgnoreCase);
                if (ms.Success && cur != null)
                {
                    int pct;
                    if (int.TryParse(ms.Groups[1].Value, out pct)) map[cur] = pct;
                }
            }
            return map;
        }

        public static bool SetAdapterEnabled(string name, bool enable)
        {
            if (String.IsNullOrEmpty(name)) return false;
            try
            {
                string state = enable ? "enabled" : "disabled";
                var psi = new ProcessStartInfo("netsh.exe", "interface set interface name=\"" + name.Replace("\"", "") + "\" admin=" + state)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                using (var p = Process.Start(psi))
                {
                    if (p != null) { p.WaitForExit(4000); if (p.ExitCode == 0) return true; }
                }
                // Retry elevated if UAC is required
                var elev = new ProcessStartInfo("netsh.exe", "interface set interface name=\"" + name.Replace("\"", "") + "\" admin=" + state)
                {
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(elev);
                return true;
            }
            catch { return false; }
        }

        static string RunQuiet(string exe, string args, int timeoutMs)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return "";
                    string txt = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(timeoutMs);
                    return txt;
                }
            }
            catch { return ""; }
        }
    }
}
