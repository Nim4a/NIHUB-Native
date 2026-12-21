using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NiHubNative
{
    public sealed class ClipItem
    {
        public string Text;
        public string ImagePath;
        public bool IsImage { get { return !String.IsNullOrEmpty(ImagePath); } }
        public bool Pinned;
        public string Key { get { return IsImage ? ("IMG:" + ImagePath) : (Text ?? ""); } }
    }

    /// <summary>
    /// Shared, disk-persisted TEXT + IMAGE clipboard history with pin support used by
    /// FlipClip, NiClip, and RetroClip. Pinned items always stay at top and survive Clear()/Trim().
    /// </summary>
    public static class ClipboardHub
    {
        [DataContract]
        sealed class EntryData
        {
            [DataMember] public string Text;
            [DataMember] public string ImagePath;
            [DataMember] public bool Pinned;
        }

        [DataContract]
        sealed class Payload
        {
            [DataMember] public List<string> Items = new List<string>();
            [DataMember] public List<string> Pinned = new List<string>();
            [DataMember] public List<EntryData> Entries = new List<EntryData>();
        }

        static readonly List<ClipItem> items = new List<ClipItem>();
        static readonly object gate = new object();
        static string filePath;
        static string imgDir;
        static string lastText = "";
        static string lastImageHash = "";
        static uint lastSeq = 0;
        static bool loaded;

        [DllImport("user32.dll")]
        static extern uint GetClipboardSequenceNumber();

        public const int MaxItems = 60;

        public static List<ClipItem> Snapshot(int limit, bool includeImages)
        {
            var result = new List<ClipItem>();
            lock (gate)
            {
                for (int i = 0; i < items.Count && result.Count < Math.Max(1, limit); i++)
                {
                    if (!includeImages && items[i].IsImage) continue;
                    result.Add(items[i]);
                }
            }
            return result;
        }

        public static event Action Changed;

        public static void Initialize(NativeStore store)
        {
            if (store == null) return;
            lock (gate)
            {
                string target = Path.Combine(store.Root, "clipboard-history.json");
                if (loaded && String.Equals(filePath, target, StringComparison.OrdinalIgnoreCase)) return;
                filePath = target;
                imgDir = Path.Combine(store.Root, "clip-images");
                loaded = true;
                items.Clear();
                lastText = "";
                lastImageHash = "";
                LoadLocked();
            }
        }

        static void LoadLocked()
        {
            try
            {
                if (!File.Exists(filePath)) return;
                using (var stream = File.OpenRead(filePath))
                {
                    var data = (Payload)new DataContractJsonSerializer(typeof(Payload)).ReadObject(stream);
                    if (data == null) return;
                    if (data.Entries != null && data.Entries.Count > 0)
                    {
                        foreach (var e in data.Entries)
                        {
                            if (e == null) continue;
                            if (!String.IsNullOrEmpty(e.ImagePath))
                            {
                                if (File.Exists(e.ImagePath))
                                    items.Add(new ClipItem { Text = e.Text ?? "تصویر", ImagePath = e.ImagePath, Pinned = e.Pinned });
                            }
                            else if (!String.IsNullOrEmpty(e.Text))
                            {
                                items.Add(new ClipItem { Text = e.Text, Pinned = e.Pinned });
                            }
                        }
                    }
                    else
                    {
                        var pinSet = new HashSet<string>(StringComparer.Ordinal);
                        if (data.Pinned != null)
                            foreach (string p in data.Pinned) if (!String.IsNullOrEmpty(p)) pinSet.Add(p);
                        if (data.Items != null)
                            foreach (string s in data.Items)
                                if (!String.IsNullOrEmpty(s))
                                    items.Add(new ClipItem { Text = s, Pinned = pinSet.Contains(s) });
                    }
                    SortLocked();
                    TrimLocked();
                }
            }
            catch (Exception) { }
        }

        static void SortLocked()
        {
            var top = new List<ClipItem>();
            var rest = new List<ClipItem>();
            foreach (var it in items)
            {
                if (it.Pinned) top.Add(it);
                else rest.Add(it);
            }
            items.Clear();
            items.AddRange(top);
            items.AddRange(rest);
        }

        static void TrimLocked()
        {
            for (int i = items.Count - 1; i >= 0 && items.Count > MaxItems; i--)
            {
                if (!items[i].Pinned) items.RemoveAt(i);
            }
        }

        static void SaveLocked()
        {
            if (String.IsNullOrEmpty(filePath)) return;
            try
            {
                string dir = Path.GetDirectoryName(filePath);
                if (!String.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var payload = new Payload();
                foreach (var it in items)
                {
                    payload.Entries.Add(new EntryData { Text = it.Text, ImagePath = it.ImagePath, Pinned = it.Pinned });
                    if (!it.IsImage && !String.IsNullOrEmpty(it.Text))
                    {
                        payload.Items.Add(it.Text);
                        if (it.Pinned) payload.Pinned.Add(it.Text);
                    }
                }
                string temp = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    new DataContractJsonSerializer(typeof(Payload)).WriteObject(stream, payload);
                    stream.Flush(true);
                }
                if (File.Exists(filePath)) File.Replace(temp, filePath, null);
                else File.Move(temp, filePath);
            }
            catch (Exception) { }
        }

        public static ClipItem[] SnapshotItems()
        {
            lock (gate)
            {
                var arr = new ClipItem[items.Count];
                for (int i = 0; i < items.Count; i++)
                    arr[i] = new ClipItem { Text = items[i].Text, ImagePath = items[i].ImagePath, Pinned = items[i].Pinned };
                return arr;
            }
        }

        public static string[] Snapshot()
        {
            lock (gate)
            {
                var res = new List<string>(items.Count);
                foreach (var it in items) res.Add(it.Text ?? "");
                return res.ToArray();
            }
        }

        public static bool IsPinned(string keyOrText)
        {
            lock (gate)
            {
                var found = FindLocked(keyOrText);
                return found != null && found.Pinned;
            }
        }

        static ClipItem FindLocked(string keyOrText)
        {
            if (String.IsNullOrEmpty(keyOrText)) return null;
            foreach (var it in items)
                if (it.Key == keyOrText || it.Text == keyOrText) return it;
            return null;
        }

        public static void TogglePin(string keyOrText)
        {
            if (String.IsNullOrEmpty(keyOrText)) return;
            lock (gate)
            {
                var found = FindLocked(keyOrText);
                if (found == null) return;
                found.Pinned = !found.Pinned;
                SortLocked();
                SaveLocked();
            }
            RaiseChanged();
        }

        public static void Poll()
        {
            // Fast 10ns Win32 sequence check: zero clipboard open, zero bitmap allocation, zero PNG encoding when unchanged!
            uint seq = 0;
            try { seq = GetClipboardSequenceNumber(); } catch { }
            if (seq != 0 && seq == lastSeq) return;
            lastSeq = seq;

            // Check image first
            try
            {
                if (Clipboard.ContainsImage())
                {
                    BitmapSource img = Clipboard.GetImage();
                    if (img != null && img.PixelWidth > 0 && img.PixelHeight > 0)
                    {
                        byte[] pngBytes;
                        using (var ms = new MemoryStream())
                        {
                            var enc = new PngBitmapEncoder();
                            enc.Frames.Add(BitmapFrame.Create(img));
                            enc.Save(ms);
                            pngBytes = ms.ToArray();
                        }
                        string hash;
                        using (var sha = SHA256.Create())
                        {
                            byte[] h = sha.ComputeHash(pngBytes);
                            hash = BitConverter.ToString(h).Replace("-", "").Substring(0, 16).ToLowerInvariant();
                        }
                        bool changed = false;
                        lock (gate)
                        {
                            if (hash != lastImageHash)
                            {
                                lastImageHash = hash;
                                if (!String.IsNullOrEmpty(imgDir))
                                {
                                    Directory.CreateDirectory(imgDir);
                                    string path = Path.Combine(imgDir, hash + ".png");
                                    if (!File.Exists(path)) File.WriteAllBytes(path, pngBytes);
                                    string label = "تصویر " + img.PixelWidth + "×" + img.PixelHeight;
                                    bool wasPinned = false;
                                    for (int i = items.Count - 1; i >= 0; i--)
                                    {
                                        if (String.Equals(items[i].ImagePath, path, StringComparison.OrdinalIgnoreCase))
                                        {
                                            wasPinned = items[i].Pinned;
                                            items.RemoveAt(i);
                                        }
                                    }
                                    items.Insert(0, new ClipItem { Text = label, ImagePath = path, Pinned = wasPinned });
                                    SortLocked();
                                    TrimLocked();
                                    SaveLocked();
                                    changed = true;
                                }
                            }
                        }
                        if (changed) RaiseChanged();
                        return;
                    }
                }
            }
            catch (Exception) { }

            string text;
            try
            {
                if (!Clipboard.ContainsText()) return;
                text = Clipboard.GetText().Trim();
            }
            catch (Exception) { return; }
            if (text.Length == 0) return;
            bool textChanged = false;
            lock (gate)
            {
                if (text == lastText) return;
                lastText = text;
                string stored = text.Length > 400 ? text.Substring(0, 400) + "…" : text;
                bool wasPinned = false;
                for (int i = items.Count - 1; i >= 0; i--)
                {
                    if (!items[i].IsImage && (items[i].Text == text || items[i].Text == stored))
                    {
                        wasPinned = items[i].Pinned;
                        items.RemoveAt(i);
                    }
                }
                items.Insert(0, new ClipItem { Text = stored, Pinned = wasPinned });
                SortLocked();
                TrimLocked();
                SaveLocked();
                textChanged = true;
            }
            if (textChanged) RaiseChanged();
        }

        public static void Add(string value)
        {
            if (String.IsNullOrEmpty(value)) return;
            string clean = value.Trim();
            if (clean.Length == 0) return;
            lock (gate)
            {
                string stored = clean.Length > 400 ? clean.Substring(0, 400) + "…" : clean;
                bool wasPinned = false;
                for (int i = items.Count - 1; i >= 0; i--)
                {
                    if (!items[i].IsImage && (items[i].Text == clean || items[i].Text == stored))
                    {
                        wasPinned = items[i].Pinned;
                        items.RemoveAt(i);
                    }
                }
                items.Insert(0, new ClipItem { Text = stored, Pinned = wasPinned });
                SortLocked();
                TrimLocked();
                SaveLocked();
            }
            RaiseChanged();
        }

        /// <summary>Clears ONLY unpinned items — pinned items are preserved (learn-taste rule).</summary>
        public static void Clear()
        {
            lock (gate)
            {
                items.RemoveAll(it => !it.Pinned);
                lastText = "";
                lastImageHash = "";
                SaveLocked();
            }
            RaiseChanged();
        }

        public static void Remove(string keyOrText)
        {
            bool changed = false;
            lock (gate)
            {
                var found = FindLocked(keyOrText);
                if (found != null)
                {
                    items.Remove(found);
                    SaveLocked();
                    changed = true;
                }
            }
            if (changed) RaiseChanged();
        }

        public static void Copy(string text)
        {
            if (String.IsNullOrEmpty(text)) return;
            lock (gate) { lastText = text; }
            try { Clipboard.SetText(text); } catch (Exception) { }
        }

        public static void CopyItem(ClipItem item)
        {
            if (item == null) return;
            if (item.IsImage)
            {
                try
                {
                    var bmp = GadgetAssets.LoadPath(item.ImagePath);
                    if (bmp != null)
                    {
                        string hash = Path.GetFileNameWithoutExtension(item.ImagePath);
                        lock (gate) { lastImageHash = hash; }
                        Clipboard.SetImage(bmp);
                    }
                }
                catch { }
            }
            else Copy(item.Text);
        }

        static void RaiseChanged()
        {
            var handler = Changed;
            if (handler != null) handler();
        }
    }
}
