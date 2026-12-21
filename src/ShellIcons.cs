using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NiHubNative
{
    public sealed class DockEntry
    {
        public string Label;
        public string Path;
        public string Arguments;
    }

    /// <summary>
    /// Extracts high-resolution shell icons (ExtraLarge/Jumbo via SHGetImageList, fallback SHGetFileInfo)
    /// and discovers real Desktop shortcuts for the Magnetic Dock widget.
    /// </summary>
    public static class ShellIcons
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }

        const uint SHGFI_ICON = 0x100;
        const uint SHGFI_LARGEICON = 0x0;
        const uint SHGFI_SYSICONINDEX = 0x4000;
        const uint SHGFI_USEFILEATTRIBUTES = 0x10;
        const uint FILE_ATTRIBUTE_NORMAL = 0x80;
        const int SHIL_EXTRALARGE = 2; // 48x48
        const int SHIL_JUMBO = 4;      // 256x256
        static readonly Guid IID_IImageList = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr SHGetFileInfo(string path, uint attributes, ref SHFILEINFO info, uint size, uint flags);

        [DllImport("shell32.dll")]
        static extern int SHGetImageList(int iImageList, ref Guid riid, out IntPtr ppv);

        [DllImport("comctl32.dll")]
        static extern IntPtr ImageList_GetIcon(IntPtr himl, int i, uint flags);

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);

        static readonly Dictionary<string, ImageSource> cache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        static readonly object gate = new object();

        public static ImageSource Extract(string path)
        {
            if (String.IsNullOrEmpty(path)) return null;
            string expanded = Environment.ExpandEnvironmentVariables(path);
            lock (gate)
            {
                ImageSource cached;
                if (cache.TryGetValue(expanded, out cached)) return cached;
                ImageSource result = ExtractUncached(expanded);
                cache[expanded] = result;
                return result;
            }
        }

        static ImageSource FromHIcon(IntPtr hIcon)
        {
            if (hIcon == IntPtr.Zero) return null;
            try
            {
                ImageSource source = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally { DestroyIcon(hIcon); }
        }

        static ImageSource ExtractUncached(string path)
        {
            try
            {
                bool exists = File.Exists(path) || Directory.Exists(path);
                string resolved = exists ? path : ResolveOnPath(path);
                if (resolved != null) { path = resolved; exists = true; }

                // First try highest-resolution 256x256 Jumbo shell image list icon, then 48x48 ExtraLarge.
                var idxInfo = new SHFILEINFO();
                uint idxFlags = SHGFI_SYSICONINDEX | (exists ? 0u : SHGFI_USEFILEATTRIBUTES);
                IntPtr res = SHGetFileInfo(path, FILE_ATTRIBUTE_NORMAL, ref idxInfo, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), idxFlags);
                if (res != IntPtr.Zero)
                {
                    foreach (int sizeKind in new int[] { SHIL_JUMBO, SHIL_EXTRALARGE })
                    {
                        Guid iid = IID_IImageList;
                        IntPtr himl = IntPtr.Zero;
                        if (SHGetImageList(sizeKind, ref iid, out himl) == 0 && himl != IntPtr.Zero)
                        {
                            try
                            {
                                IntPtr h = ImageList_GetIcon(himl, idxInfo.iIcon, 0);
                                ImageSource src = FromHIcon(h);
                                if (src != null) return src;
                            }
                            finally
                            {
                                try { Marshal.Release(himl); } catch { }
                            }
                        }
                    }
                }

                // Fallback: standard SHGFI_LARGEICON.
                var info = new SHFILEINFO();
                uint flags = SHGFI_ICON | SHGFI_LARGEICON | (exists ? 0u : SHGFI_USEFILEATTRIBUTES);
                IntPtr result = SHGetFileInfo(path, FILE_ATTRIBUTE_NORMAL, ref info, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), flags);
                if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
                return FromHIcon(info.hIcon);
            }
            catch (Exception) { return null; }
        }

        static string ResolveOnPath(string name)
        {
            if (String.IsNullOrEmpty(name) || name.IndexOf(':') >= 0) return null;
            string[] dirs = {
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.SystemX86)
            };
            foreach (string d in dirs)
            {
                if (String.IsNullOrEmpty(d)) continue;
                string full = Path.Combine(d, name);
                if (File.Exists(full)) return full;
            }
            return null;
        }

        public static List<DockEntry> DiscoverDesktopShortcuts(int maxItems)
        {
            var found = new List<DockEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] roots = {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };
            foreach (string root in roots)
            {
                if (String.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                try
                {
                    var files = Directory.GetFiles(root)
                        .Where(f =>
                        {
                            string ext = Path.GetExtension(f);
                            return ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase)
                                || ext.Equals(".url", StringComparison.OrdinalIgnoreCase)
                                || ext.Equals(".exe", StringComparison.OrdinalIgnoreCase);
                        })
                        .OrderBy(f => Path.GetFileNameWithoutExtension(f), StringComparer.OrdinalIgnoreCase);
                    foreach (string file in files)
                    {
                        string label = Path.GetFileNameWithoutExtension(file);
                        if (String.IsNullOrEmpty(label) || seen.Contains(label)) continue;
                        seen.Add(label);
                        found.Add(new DockEntry { Label = label, Path = file, Arguments = "" });
                        if (found.Count >= maxItems) return found;
                    }
                }
                catch (Exception) { }
            }
            return found;
        }

        public static List<DockEntry> DefaultSystemEntries()
        {
            return new List<DockEntry>
            {
                new DockEntry { Label = "فایل‌ها", Path = "explorer.exe", Arguments = "" },
                new DockEntry { Label = "ماشین‌حساب", Path = "calc.exe", Arguments = "" },
                new DockEntry { Label = "دفترچه یادداشت", Path = "notepad.exe", Arguments = "" },
                new DockEntry { Label = "پاورشل", Path = "powershell.exe", Arguments = "" },
                new DockEntry { Label = "مدیریت وظایف", Path = "taskmgr.exe", Arguments = "" },
                new DockEntry { Label = "تنظیمات ویندوز", Path = "ms-settings:", Arguments = "" }
            };
        }
    }
}
