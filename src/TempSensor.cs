using System;
using System.Collections.Generic;
using LibreHardwareMonitor.Hardware;

namespace NiHubNative
{
    /// <summary>One temperature snapshot (Celsius). Ready=false when the sensor was not readable.</summary>
    public sealed class TempSample
    {
        public bool CpuReady, GpuReady, BoardReady;
        public double Cpu, Gpu, Board;
    }

    /// <summary>
    /// CPU / GPU / motherboard temperatures through LibreHardwareMonitorLib (MSR + SuperIO + NVAPI).
    /// Opens the driver once (needs admin); any failure degrades to "not ready" instead of throwing,
    /// and a missing LibreHardwareMonitorLib.dll beside the exe simply reports nothing.
    /// </summary>
    public sealed class TempSensor
    {
        Computer computer;
        IHardware cpuHw, gpuHw, mbHw;
        ISensor cpuSensor, gpuSensor, boardSensor;
        bool opened;
        DateTime failedAt = DateTime.MinValue;
        readonly object gate = new object();

        /// <summary>Last exception raised while opening the sensor library (diagnostics only).</summary>
        public static string LastError = "";

        static void Log(string s)
        {
            try
            {
                if (Environment.GetEnvironmentVariable("NIHUB_TEMP_LOG") == "1")
                    System.IO.File.AppendAllText("Z:\\hermes\\cache\\scratch\\nihub_temp.log", DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + "\r\n");
            }
            catch { }
        }

        void Open()
        {
            lock (gate)
            {
                if (opened) return;
                if (failedAt != DateTime.MinValue && (DateTime.UtcNow - failedAt).TotalSeconds < 20) return;
                try
                {
                    computer = new Computer
                    {
                        IsCpuEnabled = true,
                        IsGpuEnabled = true,
                        IsMotherboardEnabled = true,
                        IsControllerEnabled = true,
                        IsMemoryEnabled = false,
                        IsStorageEnabled = false,
                        IsNetworkEnabled = false
                    };
                    computer.Open();
                    opened = true;
                    foreach (IHardware h in computer.Hardware)
                    {
                        if (h.HardwareType == HardwareType.Cpu) cpuHw = h;
                        else if (h.HardwareType == HardwareType.GpuNvidia || h.HardwareType == HardwareType.GpuAmd || h.HardwareType == HardwareType.GpuIntel) gpuHw = h;
                        else if (h.HardwareType == HardwareType.Motherboard) mbHw = h;
                    }
                    // SuperIO / MSR sensors are created lazily on the first Update(), so populate before enumerating
                    if (cpuHw != null) cpuHw.Update();
                    if (gpuHw != null) gpuHw.Update();
                    if (mbHw != null)
                    {
                        mbHw.Update();
                        if (mbHw.SubHardware != null) foreach (IHardware sub in mbHw.SubHardware) sub.Update();
                    }
                    if (cpuHw != null)
                    {
                        ISensor coreMax = null;
                        foreach (ISensor s in cpuHw.Sensors)
                        {
                            if (s.SensorType != SensorType.Temperature) continue;
                            if (s.Name == "CPU Package") cpuSensor = s;
                            else if (s.Name == "Core Max") coreMax = s;
                        }
                        if (cpuSensor == null) cpuSensor = coreMax;
                    }
                    if (gpuHw != null)
                    {
                        foreach (ISensor s in gpuHw.Sensors)
                            if (s.SensorType == SensorType.Temperature && s.Name == "GPU Core") gpuSensor = s;
                    }
                    if (mbHw != null && mbHw.SubHardware != null)
                    {
                        foreach (IHardware sub in mbHw.SubHardware)
                        {
                            foreach (ISensor s in sub.Sensors)
                            {
                                if (s.SensorType != SensorType.Temperature) continue;
                                if (s.Name == "Motherboard" || s.Name == "System")
                                {
                                    if (boardSensor == null || s.Name == "Motherboard") boardSensor = s;
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    LastError = ex.GetType().Name + ": " + ex.Message;
                    Log("open failed: " + LastError);
                    try { if (computer != null) computer.Close(); } catch { }
                    computer = null;
                    cpuHw = gpuHw = mbHw = null;
                    opened = false;
                    failedAt = DateTime.UtcNow;
                    return;
                }
                failedAt = DateTime.MinValue;
                Log("opened cpu=" + (cpuHw != null) + " gpu=" + (gpuHw != null) + " mb=" + (mbHw != null));
            }
        }

        static double Read(ISensor s)
        {
            if (s == null) return double.NaN;
            try
            {
                float? v = s.Value;
                if (!v.HasValue || float.IsNaN(v.Value) || v.Value <= 0 || v.Value > 130) return double.NaN;
                return v.Value;
            }
            catch { return double.NaN; }
        }

        public TempSample Sample()
        {
            var r = new TempSample();
            try
            {
                Open();
                if (computer == null) return r;
                if (cpuHw != null)
                {
                    cpuHw.Update();
                    r.Cpu = Read(cpuSensor);
                    r.CpuReady = !double.IsNaN(r.Cpu);
                }
                if (gpuHw != null)
                {
                    gpuHw.Update();
                    r.Gpu = Read(gpuSensor);
                    r.GpuReady = !double.IsNaN(r.Gpu);
                }
                if (mbHw != null)
                {
                    mbHw.Update();
                    if (mbHw.SubHardware != null)
                        foreach (IHardware sub in mbHw.SubHardware) sub.Update();
                    r.Board = Read(boardSensor);
                    r.BoardReady = !double.IsNaN(r.Board);
                }
                Log("sample cpu=" + r.CpuReady + ":" + r.Cpu + " gpu=" + r.GpuReady + ":" + r.Gpu + " board=" + r.BoardReady + ":" + r.Board + " sensors cpu=" + (cpuSensor != null) + " gpu=" + (gpuSensor != null) + " board=" + (boardSensor != null));
            }
            catch (Exception ex)
            {
                LastError = ex.GetType().Name + ": " + ex.Message;
                Log("sample failed: " + LastError);
            }
            return r;
        }

        public void Dispose()
        {
            lock (gate)
            {
                try
                {
                    if (computer != null && opened) computer.Close();
                }
                catch { }
                computer = null;
                opened = false;
            }
        }
    }
}
