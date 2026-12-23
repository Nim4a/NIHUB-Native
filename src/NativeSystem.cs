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
        public string Kind;   // "wifi", "eth", "tunnel", "bluetooth"
        public bool AdminEnabled;
        public bool Up;
        public int Signal;    // -1 if N/A, 0..100 for Wi-Fi
        public string IPv4;
    }

    public sealed class BluetoothStatusInfo
    {
        public bool Present;
        public bool Enabled;
        public string ConnectedName;
        public int ConnectedCount;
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

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhOpenQuery(string dataSource, IntPtr userData, out IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhAddEnglishCounterW(IntPtr query, string fullCounterPath, IntPtr userData, out IntPtr counter);

        [DllImport("pdh.dll")]
        static extern uint PdhCollectQueryData(IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bufferSize, out uint itemCount, IntPtr itemBuffer);

        [DllImport("pdh.dll")]
        static extern uint PdhCloseQuery(IntPtr query);

        [StructLayout(LayoutKind.Sequential)]
        struct PdhFmtCounterValue
        {
            public uint CStatus;
            public double DoubleValue;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PdhFmtCounterValueItem
        {
            public IntPtr SzName;
            public PdhFmtCounterValue FmtValue;
        }

        const uint PDH_FMT_DOUBLE = 0x00000200;
        const uint PDH_MORE_DATA = 0x800007D2;
        IntPtr gpuQuery = IntPtr.Zero;
        IntPtr gpuCounter = IntPtr.Zero;
        bool gpuReady;

        public double SampleGpuPercent()
        {
            try
            {
                if (gpuQuery == IntPtr.Zero)
                {
                    if (PdhOpenQuery(null, IntPtr.Zero, out gpuQuery) != 0) { gpuQuery = IntPtr.Zero; return -1; }
                    if (PdhAddEnglishCounterW(gpuQuery, @"\GPU Engine(*engtype_3D)\Utilization Percentage", IntPtr.Zero, out gpuCounter) != 0)
                    {
                        PdhCloseQuery(gpuQuery);
                        gpuQuery = IntPtr.Zero;
                        gpuCounter = IntPtr.Zero;
                        return -1;
                    }
                    PdhCollectQueryData(gpuQuery);
                    gpuReady = true;
                    return 0;
                }
                if (!gpuReady) return -1;
                if (PdhCollectQueryData(gpuQuery) != 0) return -1;
                uint bufSize = 0, count = 0;
                uint rc = PdhGetFormattedCounterArrayW(gpuCounter, PDH_FMT_DOUBLE, ref bufSize, out count, IntPtr.Zero);
                if (rc != PDH_MORE_DATA || bufSize == 0 || count == 0) return 0;
                IntPtr buf = Marshal.AllocHGlobal((int)bufSize);
                try
                {
                    rc = PdhGetFormattedCounterArrayW(gpuCounter, PDH_FMT_DOUBLE, ref bufSize, out count, buf);
                    if (rc != 0) return -1;
                    double total = 0;
                    int stride = Marshal.SizeOf(typeof(PdhFmtCounterValueItem));
                    for (int i = 0; i < (int)count; i++)
                    {
                        var item = (PdhFmtCounterValueItem)Marshal.PtrToStructure(new IntPtr(buf.ToInt64() + (long)i * stride), typeof(PdhFmtCounterValueItem));
                        if (item.FmtValue.CStatus == 0 && !double.IsNaN(item.FmtValue.DoubleValue) && !double.IsInfinity(item.FmtValue.DoubleValue))
                            total += item.FmtValue.DoubleValue;
                    }
                    return Math.Max(0, Math.Min(100, total));
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch { return -1; }
        }

        ~NativeSystem()
        {
            if (gpuQuery != IntPtr.Zero) { try { PdhCloseQuery(gpuQuery); } catch { } gpuQuery = IntPtr.Zero; }
        }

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

        const int SystemProcessInformationClass = 5;
        const int SystemProcessorPerformanceInformationClass = 8;
        const int STATUS_INFO_LENGTH_MISMATCH = unchecked((int)0xC0000004);

        [StructLayout(LayoutKind.Sequential)]
        struct SystemProcessInformation
        {
            public uint NextEntryOffset;
            public uint NumberOfThreads;
            public long WorkingSetPrivateSize;
            public uint HardFaultCount;
            public uint NumberOfThreadsHighWatermark;
            public ulong CycleTime;
            public long CreateTime;
            public long UserTime;
            public long KernelTime;
            public ushort ImageNameLength;
            public ushort ImageNameMaxLength;
            public IntPtr ImageNameBuffer;
            public int BasePriority;
            public IntPtr UniqueProcessId;
            public IntPtr InheritedFromUniqueProcessId;
            public uint HandleCount;
            public uint SessionId;
            public IntPtr UniqueProcessKey;
            public IntPtr PeakVirtualSize;
            public IntPtr VirtualSize;
            public uint PageFaultCount;
            public IntPtr PeakWorkingSetSize;
            public IntPtr WorkingSetSize;
        }

        public struct ProcRaw
        {
            public int Pid;
            public string Name;
            public long CpuTicks; // 100ns units (KernelTime + UserTime)
            public double MemMiB;
        }

        /// <summary>
        /// Zero-exception, single-syscall process list via NtQuerySystemInformation(SystemProcessInformation).
        /// ~0.4ms for 250 processes vs 50ms + 80 Win32Exceptions with Process.GetProcesses()!
        /// </summary>
        public static List<ProcRaw> SampleProcesses()
        {
            var list = new List<ProcRaw>(192);
            int size = 512 * 1024;
            IntPtr buf = IntPtr.Zero;
            try
            {
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    buf = Marshal.AllocHGlobal(size);
                    int needed;
                    int status = NtQuerySystemInformation(SystemProcessInformationClass, buf, size, out needed);
                    if (status == STATUS_INFO_LENGTH_MISMATCH)
                    {
                        Marshal.FreeHGlobal(buf);
                        buf = IntPtr.Zero;
                        size = Math.Max(size * 2, needed + 65536);
                        continue;
                    }
                    if (status != 0) return list;

                    long baseAddr = buf.ToInt64();
                    long offset = 0;
                    int safety = 0;
                    while (safety++ < 8192)
                    {
                        var spi = (SystemProcessInformation)Marshal.PtrToStructure(new IntPtr(baseAddr + offset), typeof(SystemProcessInformation));
                        int pid = unchecked((int)spi.UniqueProcessId.ToInt64());
                        if (pid != 0)
                        {
                            string name = "";
                            if (spi.ImageNameLength > 0 && spi.ImageNameBuffer != IntPtr.Zero)
                            {
                                name = Marshal.PtrToStringUni(spi.ImageNameBuffer, spi.ImageNameLength / 2) ?? "";
                                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                                    name = name.Substring(0, name.Length - 4);
                            }
                            else if (pid == 4) name = "System";

                            if (name.Length > 0)
                            {
                                list.Add(new ProcRaw
                                {
                                    Pid = pid,
                                    Name = name,
                                    CpuTicks = spi.KernelTime + spi.UserTime,
                                    MemMiB = spi.WorkingSetSize.ToInt64() / 1048576.0
                                });
                            }
                        }
                        if (spi.NextEntryOffset == 0) break;
                        offset += spi.NextEntryOffset;
                        if (offset >= size) break;
                    }
                    return list;
                }
            }
            catch { }
            finally { if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf); }
            return list;
        }

        long oldIdle, oldKernel, oldUser;
        bool initialized;
        long[] prevCoreIdle;
        long[] prevCoreTotal;
        long prevRx, prevTx;
        DateTime prevNetUtc;

        [DllImport("iphlpapi.dll")]
        static extern uint GetIfTable2(out IntPtr table);
        [DllImport("iphlpapi.dll")]
        static extern void FreeMibTable(IntPtr table);

        /// <summary>Field offsets from MIB_IF_ROW2 (netioapi.h); a table row is 1352 bytes, rows start at +8.</summary>
        [StructLayout(LayoutKind.Explicit)]
        struct MibIfRow2
        {
            [FieldOffset(1128)] public uint Type;
            [FieldOffset(1152)] public byte Flags;
            [FieldOffset(1156)] public uint OperStatus;
            [FieldOffset(1208)] public ulong InOctets;
            [FieldOffset(1256)] public ulong OutOctets;
        }
        const int MibIfRow2Size = 1352;

        /// <summary>
        /// Sums received/sent octets over every Up, non-loopback, non-filter interface straight from the
        /// IP Helper MIB table. .NET's NetworkInterface.GetAllNetworkInterfaces() costs 100-150 ms CPU per
        /// call on this box; this path is ~0.1 ms and feeds the monitor's 1 s network rate.
        /// Rows flagged FilterInterface (WFP/QoS/Npcap shims) duplicate their parent adapter's counters,
        /// so they are skipped; octets are 64-bit, no wrapping.
        /// </summary>
        void ReadIfTableOctets(ref long rx, ref long tx)
        {
            IntPtr table;
            if (GetIfTable2(out table) != 0 || table == IntPtr.Zero) return;
            try
            {
                int rows = Marshal.ReadInt32(table);
                long baseAddr = table.ToInt64() + 8;
                long sumIn = 0, sumOut = 0;
                for (int i = 0; i < rows; i++)
                {
                    var row = (MibIfRow2)Marshal.PtrToStructure(new IntPtr(baseAddr + (long)i * MibIfRow2Size), typeof(MibIfRow2));
                    if ((row.Flags & 0x02) != 0) continue;      // FilterInterface -> duplicate of parent adapter
                    if (row.OperStatus != 1) continue;          // IfOperStatusUp
                    if (row.Type == 24) continue;               // IF_TYPE_SOFTWARE_LOOPBACK
                    unchecked
                    {
                        sumIn += (long)row.InOctets;
                        sumOut += (long)row.OutOctets;
                    }
                }
                rx = sumIn;
                tx = sumOut;
            }
            finally { FreeMibTable(table); }
        }

        public double[] SamplePerCore()
        {
            int count = Environment.ProcessorCount;
            int itemSize = Marshal.SizeOf(typeof(SystemProcessorPerformanceInformation));
            int bufSize = count * itemSize;
            IntPtr buffer = IntPtr.Zero;
            try
            {
                buffer = Marshal.AllocHGlobal(bufSize);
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
            finally { if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer); }
        }

        public MachineSample Sample() { return Sample(true); }

        public MachineSample Sample(bool includeNet)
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
            if (includeNet)
            {
                try
                {
                    long rx = 0, tx = 0;
                    ReadIfTableOctets(ref rx, ref tx);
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
            }
            return sample;
        }

        // ---- NIC metadata cache: NetworkInterface enumeration is expensive (100-150 ms), so the
        //      description/type/IPv4 lookup used by the Networks widget is cached for 45 s ----
        sealed class NicMeta
        {
            public string Name, Desc, IPv4;
            public NetworkInterfaceType Type;
            public bool Up;
        }
        static readonly object NicCacheLock = new object();
        static List<NicMeta> nicMetas;
        static DateTime nicMetasUtc = DateTime.MinValue;

        internal static void InvalidateNicCache()
        {
            lock (NicCacheLock) { nicMetas = null; }
        }

        static List<NicMeta> GetNicMetas()
        {
            lock (NicCacheLock)
            {
                if (nicMetas != null && (DateTime.UtcNow - nicMetasUtc).TotalSeconds < 45) return nicMetas;
                var list = new List<NicMeta>();
                try
                {
                    foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                        string n = ni.Name ?? "";
                        if (n.Length == 0) continue;
                        var m = new NicMeta
                        {
                            Name = n,
                            Desc = (ni.Description ?? "").ToLowerInvariant(),
                            Type = ni.NetworkInterfaceType,
                            Up = ni.OperationalStatus == OperationalStatus.Up
                        };
                        try
                        {
                            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                            {
                                if (ua.Address.AddressFamily == AddressFamily.InterNetwork) { m.IPv4 = ua.Address.ToString(); break; }
                            }
                        }
                        catch { }
                        list.Add(m);
                    }
                }
                catch { }
                nicMetas = list;
                nicMetasUtc = DateTime.UtcNow;
                return nicMetas;
            }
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

        static readonly object NetshCacheLock = new object();
        static DateTime netshCacheUtc = DateTime.MinValue;
        static string cachedNetshIf = "";
        static Dictionary<string, int> cachedWifiSignals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        static void GetNetshCached(out string netshIf, out Dictionary<string, int> wifiSignals)
        {
            lock (NetshCacheLock)
            {
                if ((DateTime.UtcNow - netshCacheUtc).TotalSeconds < 10.0 && !String.IsNullOrEmpty(cachedNetshIf))
                {
                    netshIf = cachedNetshIf;
                    wifiSignals = cachedWifiSignals;
                    return;
                }
            }
            string freshIf = RunQuiet("netsh.exe", "interface show interface", 2500);
            var freshWifi = ReadWifiSignals();
            lock (NetshCacheLock)
            {
                cachedNetshIf = freshIf;
                cachedWifiSignals = freshWifi;
                netshCacheUtc = DateTime.UtcNow;
                netshIf = freshIf;
                wifiSignals = freshWifi;
            }
        }

        public static void InvalidateNetshCache()
        {
            lock (NetshCacheLock) { netshCacheUtc = DateTime.MinValue; cachedNetshIf = ""; }
        }

        public static List<NetAdapterInfo> ListNetworkAdapters()
        {
            var result = new List<NetAdapterInfo>();
            string netsh;
            Dictionary<string, int> wifiSignals;
            GetNetshCached(out netsh, out wifiSignals);

            // Fast in-process IPv4 + description lookup from NetworkInterface
            var ipByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var descByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var typeByName = new Dictionary<string, NetworkInterfaceType>(StringComparer.OrdinalIgnoreCase);
            foreach (NicMeta nm in GetNicMetas())
            {
                descByName[nm.Name] = nm.Desc;
                typeByName[nm.Name] = nm.Type;
                if (!String.IsNullOrEmpty(nm.IPv4)) ipByName[nm.Name] = nm.IPv4;
            }

            // Primary source of truth: exact `netsh interface show interface` table (matches gadget-hub/src/win.rs!)
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!String.IsNullOrEmpty(netsh))
            {
                foreach (string rawLine in netsh.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var m = Regex.Match(rawLine.Trim(), @"^(Enabled|Disabled)\s+(Connected|Disconnected)\s+(\S+)\s+(.+)$", RegexOptions.IgnoreCase);
                    if (!m.Success) continue;
                    bool admin = m.Groups[1].Value.Equals("Enabled", StringComparison.OrdinalIgnoreCase);
                    bool conn = m.Groups[2].Value.Equals("Connected", StringComparison.OrdinalIgnoreCase);
                    string typeCol = m.Groups[3].Value.ToLowerInvariant();
                    string ifName = m.Groups[4].Value.Trim();
                    string lower = ifName.ToLowerInvariant();
                    if (lower.Contains("loopback") || typeCol.Contains("loopback")) continue;

                    string desc;
                    descByName.TryGetValue(ifName, out desc);
                    desc = desc ?? "";
                    NetworkInterfaceType niType;
                    bool hasType = typeByName.TryGetValue(ifName, out niType);

                    bool isWifi = wifiSignals.ContainsKey(ifName)
                        || (hasType && niType == NetworkInterfaceType.Wireless80211)
                        || lower.Contains("wi-fi") || lower.Contains("wifi")
                        || lower.Contains("wlan") || lower.Contains("wireless");

                    string kind;
                    if (isWifi) kind = "wifi";
                    else if ((hasType && niType == NetworkInterfaceType.Tunnel)
                        || lower.Contains("tunnel") || lower.Contains("tap")
                        || lower.Contains("singbox") || lower.Contains("tailscale")
                        || lower.Contains("vpn") || lower.Contains("wireguard")
                        || lower.Contains("novalink") || lower.Contains("wintun")
                        || typeCol.Contains("internal")
                        || desc.Contains("tun") || desc.Contains("wireguard")
                        || desc.Contains("vpn") || desc.Contains("wintun")
                        || desc.Contains("sing") || desc.Contains("tap"))
                        kind = "tunnel";
                    else kind = "eth";

                    int sig = -1;
                    int s;
                    if (wifiSignals.TryGetValue(ifName, out s)) sig = s;
                    string ip;
                    ipByName.TryGetValue(ifName, out ip);

                    seen.Add(ifName);
                    result.Add(new NetAdapterInfo
                    {
                        Name = ifName,
                        Kind = kind,
                        AdminEnabled = admin,
                        Up = admin && conn,
                        Signal = sig,
                        IPv4 = (admin && conn) ? (ip ?? "") : ""
                    });
                }
            }

            // Fallback if netsh returned empty
            if (result.Count == 0)
            {
                try
                {
                    foreach (NicMeta nm in GetNicMetas())
                    {
                        string desc = nm.Desc;
                        string name = nm.Name;
                        if (desc.Contains("pseudo") || desc.Contains("kernel debug") || desc.Contains("teredo") || desc.Contains("isatap")) continue;
                        string kind = (nm.Type == NetworkInterfaceType.Wireless80211 || name.IndexOf("wi-fi", StringComparison.OrdinalIgnoreCase) >= 0)
                            ? "wifi"
                            : (nm.Type == NetworkInterfaceType.Tunnel || desc.Contains("tun") || desc.Contains("vpn") || desc.Contains("tap") ? "tunnel" : "eth");
                        string ip;
                        ipByName.TryGetValue(name, out ip);
                        int sig = -1; int s; if (wifiSignals.TryGetValue(name, out s)) sig = s;
                        result.Add(new NetAdapterInfo { Name = name, Kind = kind, AdminEnabled = true, Up = nm.Up, Signal = sig, IPv4 = ip ?? "" });
                    }
                }
                catch { }
            }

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
            string err;
            return SetAdapterEnabled(name, enable, out err);
        }

        // ---- Bluetooth Radio status + instant toggle (WinRT Radio via reflection, zero WinMD build dep; bthprops.cpl for connected devices) ----
        [StructLayout(LayoutKind.Sequential)]
        struct BluetoothFindRadioParams { public uint dwSize; }

        [StructLayout(LayoutKind.Sequential)]
        struct BluetoothDeviceSearchParams
        {
            public uint dwSize;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnAuthenticated;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnUnknown;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool fIssueInquiry;
            public byte cTimeoutMultiplier;
            public IntPtr hRadio;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SystemTimeBt
        {
            public ushort wYear, wMonth, wDayOfWeek, wDay, wHour, wMinute, wSecond, wMilliseconds;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct BluetoothDeviceInfo
        {
            public uint dwSize;
            public ulong Address;
            public uint ulClassofDevice;
            [MarshalAs(UnmanagedType.Bool)] public bool fConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool fRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool fAuthenticated;
            public SystemTimeBt stLastSeen;
            public SystemTimeBt stLastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
            public string szName;
        }

        [DllImport("bthprops.cpl", SetLastError = true)]
        static extern IntPtr BluetoothFindFirstRadio(ref BluetoothFindRadioParams pbtfrp, out IntPtr phRadio);

        [DllImport("bthprops.cpl", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool BluetoothFindRadioClose(IntPtr hFind);

        [DllImport("bthprops.cpl", SetLastError = true)]
        static extern IntPtr BluetoothFindFirstDevice(ref BluetoothDeviceSearchParams pbtsp, ref BluetoothDeviceInfo pbtdi);

        [DllImport("bthprops.cpl", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool BluetoothFindNextDevice(IntPtr hFind, ref BluetoothDeviceInfo pbtdi);

        [DllImport("bthprops.cpl", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool BluetoothFindDeviceClose(IntPtr hFind);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool CloseHandle(IntPtr hObject);

        static readonly object BtCacheLock = new object();
        static DateTime btCacheUtc = DateTime.MinValue;
        static BluetoothStatusInfo cachedBtStatus = null;

        public static void InvalidateBluetoothCache()
        {
            lock (BtCacheLock) { btCacheUtc = DateTime.MinValue; cachedBtStatus = null; }
        }

        static object AwaitWinRt(System.Reflection.MethodInfo method, object target, object[] args, int timeoutMs)
        {
            if (method == null) return null;
            object op = method.Invoke(target, args);
            if (op == null) return null;
            Type retIf = method.ReturnType;
            System.Reflection.PropertyInfo pStatus = null;
            foreach (Type it in retIf.GetInterfaces())
            {
                pStatus = it.GetProperty("Status");
                if (pStatus != null) break;
            }
            int waited = 0;
            while (waited < timeoutMs && pStatus != null)
            {
                object st = pStatus.GetValue(op, null);
                if (st == null || !String.Equals(st.ToString(), "Started", StringComparison.Ordinal)) break;
                System.Threading.Thread.Sleep(15);
                waited += 15;
            }
            var mRes = retIf.GetMethod("GetResults");
            return mRes != null ? mRes.Invoke(op, null) : null;
        }

        static bool TryQueryBluetoothRadioWinRt(out bool present, out bool enabled)
        {
            present = false;
            enabled = false;
            try
            {
                Type radioType = Type.GetType("Windows.Devices.Radios.Radio, Windows.Devices, ContentType=WindowsRuntime");
                if (radioType == null) return false;
                var mGet = radioType.GetMethod("GetRadiosAsync", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var list = AwaitWinRt(mGet, null, null, 2000) as System.Collections.IEnumerable;
                if (list == null) return false;
                var pKind = radioType.GetProperty("Kind");
                var pState = radioType.GetProperty("State");
                foreach (object r in list)
                {
                    if (r == null) continue;
                    string kind = Convert.ToString(pKind.GetValue(r, null));
                    if (!String.Equals(kind, "Bluetooth", StringComparison.OrdinalIgnoreCase)) continue;
                    present = true;
                    string st = Convert.ToString(pState.GetValue(r, null));
                    if (String.Equals(st, "On", StringComparison.OrdinalIgnoreCase)) enabled = true;
                    return true;
                }
                return true;
            }
            catch { return false; }
        }

        static void QueryConnectedBluetoothDevices(out string firstName, out int count)
        {
            firstName = "";
            count = 0;
            try
            {
                var dp = new BluetoothDeviceSearchParams
                {
                    dwSize = (uint)Marshal.SizeOf(typeof(BluetoothDeviceSearchParams)),
                    fReturnAuthenticated = true,
                    fReturnRemembered = true,
                    fReturnConnected = true,
                    fReturnUnknown = false,
                    fIssueInquiry = false,
                    cTimeoutMultiplier = 0,
                    hRadio = IntPtr.Zero
                };
                var di = new BluetoothDeviceInfo { dwSize = (uint)Marshal.SizeOf(typeof(BluetoothDeviceInfo)) };
                IntPtr hFind = BluetoothFindFirstDevice(ref dp, ref di);
                if (hFind == IntPtr.Zero) return;
                try
                {
                    do
                    {
                        if (!di.fConnected) continue;
                        count++;
                        if (String.IsNullOrEmpty(firstName) && !String.IsNullOrEmpty(di.szName))
                            firstName = di.szName.Trim();
                    } while (BluetoothFindNextDevice(hFind, ref di));
                }
                finally { BluetoothFindDeviceClose(hFind); }
            }
            catch { }
        }

        public static BluetoothStatusInfo GetBluetoothStatus()
        {
            lock (BtCacheLock)
            {
                if (cachedBtStatus != null && (DateTime.UtcNow - btCacheUtc).TotalSeconds < 2.0)
                    return cachedBtStatus;
            }

            bool present = false;
            bool enabled = false;
            if (!TryQueryBluetoothRadioWinRt(out present, out enabled))
            {
                try
                {
                    var rp = new BluetoothFindRadioParams { dwSize = (uint)Marshal.SizeOf(typeof(BluetoothFindRadioParams)) };
                    IntPtr hRadio;
                    IntPtr hFind = BluetoothFindFirstRadio(ref rp, out hRadio);
                    if (hFind != IntPtr.Zero)
                    {
                        present = true;
                        enabled = true;
                        if (hRadio != IntPtr.Zero) CloseHandle(hRadio);
                        BluetoothFindRadioClose(hFind);
                    }
                }
                catch { }
            }

            string connName = "";
            int connCount = 0;
            if (present && enabled)
                QueryConnectedBluetoothDevices(out connName, out connCount);

            var info = new BluetoothStatusInfo
            {
                Present = present,
                Enabled = enabled,
                ConnectedName = connName,
                ConnectedCount = connCount
            };
            lock (BtCacheLock)
            {
                cachedBtStatus = info;
                btCacheUtc = DateTime.UtcNow;
            }
            return info;
        }

        public static bool SetBluetoothEnabled(bool enable, out string error)
        {
            error = "";
            InvalidateBluetoothCache();
            try
            {
                Type radioType = Type.GetType("Windows.Devices.Radios.Radio, Windows.Devices, ContentType=WindowsRuntime");
                Type stateType = Type.GetType("Windows.Devices.Radios.RadioState, Windows.Devices, ContentType=WindowsRuntime");
                if (radioType == null || stateType == null)
                {
                    error = L10n.T("رابط کنترل بلوتوث ویندوز در دسترس نیست", "Windows Bluetooth radio API unavailable");
                    return false;
                }
                var mReq = radioType.GetMethod("RequestAccessAsync", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                object acc = AwaitWinRt(mReq, null, null, 2500);
                if (acc != null && !String.Equals(acc.ToString(), "Allowed", StringComparison.OrdinalIgnoreCase))
                {
                    error = L10n.T("دسترسی تغییر وضعیت بلوتوث مجاز نیست (" + acc + ")", "Bluetooth radio access denied (" + acc + ")");
                    return false;
                }
                var mGet = radioType.GetMethod("GetRadiosAsync", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var list = AwaitWinRt(mGet, null, null, 2500) as System.Collections.IEnumerable;
                if (list == null)
                {
                    error = L10n.T("رادیوی بلوتوث پیدا نشد", "No Bluetooth radio found");
                    return false;
                }
                var pKind = radioType.GetProperty("Kind");
                var mSet = radioType.GetMethod("SetStateAsync", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                object targetState = Enum.Parse(stateType, enable ? "On" : "Off");
                foreach (object r in list)
                {
                    if (r == null) continue;
                    string kind = Convert.ToString(pKind.GetValue(r, null));
                    if (!String.Equals(kind, "Bluetooth", StringComparison.OrdinalIgnoreCase)) continue;
                    object res = AwaitWinRt(mSet, r, new object[] { targetState }, 4000);
                    InvalidateBluetoothCache();
                    if (res != null && String.Equals(res.ToString(), "Allowed", StringComparison.OrdinalIgnoreCase))
                        return true;
                    error = L10n.T("تغییر وضعیت بلوتوث ناموفق بود (" + Convert.ToString(res) + ")", "Bluetooth toggle failed (" + Convert.ToString(res) + ")");
                    return false;
                }
                error = L10n.T("آداپتور بلوتوث پیدا نشد", "No Bluetooth adapter found");
                return false;
            }
            catch (Exception ex)
            {
                error = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return false;
            }
        }

        public static bool SetAdapterEnabled(string name, bool enable, out string error)
        {
            error = "";
            InvalidateNetshCache();
            if (String.IsNullOrEmpty(name)) { error = "Empty adapter name"; return false; }
            string cleanName = name.Replace("\"", "");
            string state = enable ? "enabled" : "disabled";
            string args = "interface set interface name=\"" + cleanName + "\" admin=" + state;
            try
            {
                var psi = new ProcessStartInfo("netsh.exe", args)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        string o1 = p.StandardOutput.ReadToEnd();
                        string e1 = p.StandardError.ReadToEnd();
                        p.WaitForExit(5000);
                        if (p.ExitCode == 0)
                        {
                            InvalidateNetshCache();
                            return true;
                        }
                        error = (o1 + " " + e1).Trim();
                    }
                }
                // Retry elevated (UAC) and WAIT for completion so status refreshes reliably
                var elev = new ProcessStartInfo("netsh.exe", args)
                {
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (var ep = Process.Start(elev))
                {
                    if (ep != null)
                    {
                        ep.WaitForExit(15000);
                        InvalidateNetshCache();
                        if (ep.ExitCode == 0) { error = ""; return true; }
                        error = L10n.T("تغییر وضعیت آداپتور ناموفق بود (کد " + ep.ExitCode + ")", "Toggle failed (exit " + ep.ExitCode + ")");
                        return false;
                    }
                }
                return false;
            }
            catch (System.ComponentModel.Win32Exception wex)
            {
                if (wex.NativeErrorCode == 1223)
                    error = L10n.T("مجوز مدیر سیستم (UAC) لغو شد", "Administrator permission (UAC) was cancelled");
                else
                    error = wex.Message;
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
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
