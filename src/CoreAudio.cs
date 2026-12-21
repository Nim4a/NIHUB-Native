using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace NiHubNative
{
    public sealed class AudioDeviceInfo
    {
        public string Id;
        public string Name;
        public bool IsDefault;
    }

    /// <summary>
    /// Windows Core Audio (WASAPI) interop for playback/capture volume, mute,
    /// peak metering, output device enumeration, and default output switching.
    /// Pure COM interop — zero external dependencies.
    /// </summary>
    public static class CoreAudio
    {
        static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        static readonly Guid CLSID_PolicyConfigClient = new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
        static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        static readonly Guid IID_IAudioMeterInformation = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");

        static readonly PROPERTYKEY PKEY_Device_FriendlyName = new PROPERTYKEY
        {
            fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
            pid = 14
        };

        const int eRender = 0;
        const int eCapture = 1;
        const int eConsole = 0;
        const int eMultimedia = 1;
        const int eCommunications = 2;
        const int DEVICE_STATE_ACTIVE = 1;
        const int STGM_READ = 0;
        const int CLSCTX_ALL = 23;
        const ushort VT_LPWSTR = 31;

        [StructLayout(LayoutKind.Sequential)]
        struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PROPVARIANT
        {
            public ushort vt;
            public ushort wReserved1;
            public ushort wReserved2;
            public ushort wReserved3;
            public IntPtr p;
            public IntPtr p2;
        }

        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PROPVARIANT pvar);

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
            int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
            int RegisterEndpointNotificationCallback(IntPtr client);
            int UnregisterEndpointNotificationCallback(IntPtr client);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            int GetCount(out uint count);
            int Item(uint index, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            int OpenPropertyStore(int access, out IPropertyStore properties);
            int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            int GetState(out int state);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            int GetCount(out uint count);
            int GetAt(uint index, out PROPERTYKEY key);
            int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
            int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
            int Commit();
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr notify);
            int UnregisterControlChangeNotify(IntPtr notify);
            int GetChannelCount(out int count);
            int SetMasterVolumeLevel(float levelDb, ref Guid context);
            int SetMasterVolumeLevelScalar(float level, ref Guid context);
            int GetMasterVolumeLevel(out float levelDb);
            int GetMasterVolumeLevelScalar(out float level);
            int SetChannelVolumeLevel(int channel, float levelDb, ref Guid context);
            int SetChannelVolumeLevelScalar(int channel, float level, ref Guid context);
            int GetChannelVolumeLevel(int channel, out float levelDb);
            int GetChannelVolumeLevelScalar(int channel, out float level);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
            int GetVolumeStepInfo(out int step, out int stepCount);
            int VolumeStepUp(ref Guid context);
            int VolumeStepDown(ref Guid context);
            int QueryHardwareSupport(out int mask);
            int GetVolumeRange(out float minDb, out float maxDb, out float incrementDb);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioMeterInformation
        {
            int GetPeakValue(out float peak);
            int GetMeteringChannelCount(out int count);
            int GetChannelsPeakValues(int count, [Out] float[] peaks);
            int QueryHardwareSupport(out int mask);
        }

        // Undocumented stable Windows Vista-11 PolicyConfig interface for switching default output device.
        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            int GetMixFormat(string id, out IntPtr format);
            int GetDeviceFormat(string id, int def, out IntPtr format);
            int ResetDeviceFormat(string id);
            int SetDeviceFormat(string id, IntPtr endpointFormat, IntPtr mixFormat);
            int GetProcessingPeriod(string id, int def, out long defPeriod, out long minPeriod);
            int SetProcessingPeriod(string id, ref long period);
            int GetShareMode(string id, out IntPtr mode);
            int SetShareMode(string id, IntPtr mode);
            int GetPropertyValue(string id, ref PROPERTYKEY key, out PROPVARIANT value);
            int SetPropertyValue(string id, ref PROPERTYKEY key, ref PROPVARIANT value);
            int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
            int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.Bool)] bool visible);
        }

        static void Release(object com)
        {
            if (com != null && Marshal.IsComObject(com))
            {
                try { Marshal.ReleaseComObject(com); } catch (Exception) { }
            }
        }

        static IMMDeviceEnumerator CreateEnumerator()
        {
            try { return (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator)); }
            catch (Exception) { return null; }
        }

        static IAudioEndpointVolume OpenEndpoint(int dataFlow)
        {
            IMMDeviceEnumerator enumerator = CreateEnumerator();
            if (enumerator == null) return null;
            IMMDevice device = null;
            try
            {
                if (enumerator.GetDefaultAudioEndpoint(dataFlow, eConsole, out device) != 0 || device == null) return null;
                object iface;
                Guid iid = IID_IAudioEndpointVolume;
                if (device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out iface) != 0 || iface == null) return null;
                return iface as IAudioEndpointVolume;
            }
            catch (Exception) { return null; }
            finally { Release(device); Release(enumerator); }
        }

        static string ReadFriendlyName(IMMDevice device)
        {
            IPropertyStore props = null;
            try
            {
                if (device.OpenPropertyStore(STGM_READ, out props) != 0 || props == null) return "";
                PROPERTYKEY key = PKEY_Device_FriendlyName;
                PROPVARIANT val;
                if (props.GetValue(ref key, out val) != 0) return "";
                try
                {
                    if (val.vt == VT_LPWSTR && val.p != IntPtr.Zero)
                        return Marshal.PtrToStringUni(val.p) ?? "";
                    return "";
                }
                finally { PropVariantClear(ref val); }
            }
            catch (Exception) { return ""; }
            finally { Release(props); }
        }

        public static bool Available()
        {
            var ep = OpenEndpoint(eRender);
            if (ep == null) return false;
            Release(ep);
            return true;
        }

        public static bool HasMic()
        {
            var ep = OpenEndpoint(eCapture);
            if (ep == null) return false;
            Release(ep);
            return true;
        }

        public static int GetVolume() { return ReadVolume(eRender); }
        public static void SetVolume(int percent) { WriteVolume(eRender, percent); }
        public static bool GetMute() { return ReadMute(eRender); }
        public static void SetMute(bool mute) { WriteMute(eRender, mute); }

        public static int GetMicVolume() { return ReadVolume(eCapture); }
        public static void SetMicVolume(int percent) { WriteVolume(eCapture, percent); }
        public static bool GetMicMute() { return ReadMute(eCapture); }
        public static void SetMicMute(bool mute) { WriteMute(eCapture, mute); }

        static int ReadVolume(int flow)
        {
            var ep = OpenEndpoint(flow);
            if (ep == null) return 0;
            try
            {
                float scalar;
                if (ep.GetMasterVolumeLevelScalar(out scalar) != 0) return 0;
                return (int)Math.Round(Math.Max(0, Math.Min(1, scalar)) * 100.0);
            }
            finally { Release(ep); }
        }

        public sealed class OutputSnapshot
        {
            public bool Available;
            public int Volume;
            public bool Muted;
            public string DeviceName = "";
            public bool HasMic;
            public bool MicMuted;
            public bool IncludesMic;
        }

        static readonly object SnapLock = new object();
        static DateTime snapUtc = DateTime.MinValue;
        static OutputSnapshot cachedSnap;

        public static void InvalidateSnapshot()
        {
            lock (SnapLock) { snapUtc = DateTime.MinValue; }
        }

        /// <summary>
        /// Single COM enumerator pass reading volume, mute, device friendly name (and optional mic mute),
        /// shared across all audio widgets via a 750ms cache. Eliminates 15 COM activations/sec!
        /// </summary>
        public static OutputSnapshot GetOutputSnapshot(bool includeMic)
        {
            lock (SnapLock)
            {
                if (cachedSnap != null && (DateTime.UtcNow - snapUtc).TotalMilliseconds < 750 && (!includeMic || cachedSnap.IncludesMic))
                    return cachedSnap;
            }
            var snap = new OutputSnapshot { IncludesMic = includeMic };
            IMMDeviceEnumerator enumerator = CreateEnumerator();
            if (enumerator != null)
            {
                IMMDevice renderDev = null;
                IAudioEndpointVolume renderEp = null;
                IMMDevice micDev = null;
                IAudioEndpointVolume micEp = null;
                try
                {
                    if (enumerator.GetDefaultAudioEndpoint(eRender, eConsole, out renderDev) == 0 && renderDev != null)
                    {
                        snap.DeviceName = ReadFriendlyName(renderDev);
                        object iface;
                        Guid iid = IID_IAudioEndpointVolume;
                        if (renderDev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out iface) == 0 && iface != null)
                        {
                            renderEp = iface as IAudioEndpointVolume;
                            if (renderEp != null)
                            {
                                snap.Available = true;
                                float scalar;
                                if (renderEp.GetMasterVolumeLevelScalar(out scalar) == 0)
                                    snap.Volume = (int)Math.Round(Math.Max(0, Math.Min(1, scalar)) * 100.0);
                                bool mute;
                                if (renderEp.GetMute(out mute) == 0)
                                    snap.Muted = mute;
                            }
                        }
                    }
                    if (includeMic && enumerator.GetDefaultAudioEndpoint(eCapture, eConsole, out micDev) == 0 && micDev != null)
                    {
                        object mIface;
                        Guid iid = IID_IAudioEndpointVolume;
                        if (micDev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out mIface) == 0 && mIface != null)
                        {
                            micEp = mIface as IAudioEndpointVolume;
                            if (micEp != null)
                            {
                                snap.HasMic = true;
                                bool mm;
                                if (micEp.GetMute(out mm) == 0) snap.MicMuted = mm;
                            }
                        }
                    }
                }
                catch { }
                finally
                {
                    Release(micEp); Release(micDev);
                    Release(renderEp); Release(renderDev);
                    Release(enumerator);
                }
            }
            lock (SnapLock)
            {
                cachedSnap = snap;
                snapUtc = DateTime.UtcNow;
            }
            return snap;
        }

        static void WriteVolume(int flow, int percent)
        {
            InvalidateSnapshot();
            var ep = OpenEndpoint(flow);
            if (ep == null) return;
            try
            {
                Guid ctx = Guid.Empty;
                ep.SetMasterVolumeLevelScalar((float)(Math.Max(0, Math.Min(100, percent)) / 100.0), ref ctx);
            }
            finally { Release(ep); }
        }

        static bool ReadMute(int flow)
        {
            var ep = OpenEndpoint(flow);
            if (ep == null) return false;
            try
            {
                bool mute;
                return ep.GetMute(out mute) == 0 && mute;
            }
            finally { Release(ep); }
        }

        static void WriteMute(int flow, bool mute)
        {
            InvalidateSnapshot();
            var ep = OpenEndpoint(flow);
            if (ep == null) return;
            try
            {
                Guid ctx = Guid.Empty;
                ep.SetMute(mute, ref ctx);
            }
            finally { Release(ep); }
        }

        public static string GetDefaultOutputName() { return ReadDefaultName(eRender); }
        public static string GetDefaultMicName() { return ReadDefaultName(eCapture); }

        static string ReadDefaultName(int flow)
        {
            IMMDeviceEnumerator enumerator = CreateEnumerator();
            if (enumerator == null) return "";
            IMMDevice device = null;
            try
            {
                if (enumerator.GetDefaultAudioEndpoint(flow, eConsole, out device) != 0 || device == null) return "";
                return ReadFriendlyName(device);
            }
            catch (Exception) { return ""; }
            finally { Release(device); Release(enumerator); }
        }

        public static List<AudioDeviceInfo> ListOutputDevices()
        {
            var list = new List<AudioDeviceInfo>();
            IMMDeviceEnumerator enumerator = CreateEnumerator();
            if (enumerator == null) return list;
            IMMDevice defDevice = null;
            IMMDeviceCollection collection = null;
            try
            {
                string defaultId = "";
                if (enumerator.GetDefaultAudioEndpoint(eRender, eConsole, out defDevice) == 0 && defDevice != null)
                {
                    defDevice.GetId(out defaultId);
                }
                if (enumerator.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out collection) != 0 || collection == null)
                    return list;
                uint count;
                collection.GetCount(out count);
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice dev = null;
                    try
                    {
                        if (collection.Item(i, out dev) != 0 || dev == null) continue;
                        string id;
                        dev.GetId(out id);
                        string name = ReadFriendlyName(dev);
                        if (String.IsNullOrEmpty(name)) name = "خروجی صدا " + Persian.Digits(i + 1);
                        list.Add(new AudioDeviceInfo
                        {
                            Id = id ?? "",
                            Name = name,
                            IsDefault = !String.IsNullOrEmpty(defaultId) && String.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase)
                        });
                    }
                    finally { Release(dev); }
                }
            }
            catch (Exception) { }
            finally { Release(collection); Release(defDevice); Release(enumerator); }
            return list;
        }

        public static bool SetDefaultOutputDevice(string deviceId)
        {
            InvalidateSnapshot();
            if (String.IsNullOrEmpty(deviceId)) return false;
            IPolicyConfig policy = null;
            try
            {
                policy = (IPolicyConfig)Activator.CreateInstance(Type.GetTypeFromCLSID(CLSID_PolicyConfigClient));
                if (policy == null) return false;
                int hr0 = policy.SetDefaultEndpoint(deviceId, eConsole);
                policy.SetDefaultEndpoint(deviceId, eMultimedia);
                policy.SetDefaultEndpoint(deviceId, eCommunications);
                return hr0 == 0;
            }
            catch (Exception) { return false; }
            finally { Release(policy); }
        }

        /// <summary>Peak output level 0..1 across all channels for live waveform rendering.</summary>
        public static float GetPeak()
        {
            IMMDeviceEnumerator enumerator = CreateEnumerator();
            if (enumerator == null) return 0f;
            IMMDevice device = null;
            IAudioMeterInformation meter = null;
            try
            {
                if (enumerator.GetDefaultAudioEndpoint(eRender, eConsole, out device) != 0 || device == null) return 0f;
                object iface;
                Guid iid = IID_IAudioMeterInformation;
                if (device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out iface) != 0 || iface == null) return 0f;
                meter = iface as IAudioMeterInformation;
                if (meter == null) return 0f;
                float peak;
                if (meter.GetPeakValue(out peak) != 0) return 0f;
                return Math.Max(0f, Math.Min(1f, peak));
            }
            catch (Exception) { return 0f; }
            finally { Release(meter); Release(device); Release(enumerator); }
        }
    }
}
