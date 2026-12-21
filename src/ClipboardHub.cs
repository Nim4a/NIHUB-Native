using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace NiHubNative
{
    public sealed class ClipItem
    {
        public string Text;
        public bool Pinned;
    }

    /// <summary>
    /// Shared, disk-persisted clipboard history with pin support used by all clipboard widgets.
    /// Pinned items stay at the top and survive Clear().
    /// </summary>
    public static class ClipboardHub
    {
        [DataContract]
        sealed class Payload
        {
            [DataMember] public List<string> Items = new List<string>();
            [DataMember] public List<string> Pinned = new List<string>();
        }

        static readonly List<string> items = new List<string>();
        static readonly HashSet<string> pinned = new HashSet<string>(StringComparer.Ordinal);
        static readonly object gate = new object();
        static string filePath;
        static string lastSeen = "";
        static bool loaded;

        public const int MaxItems = 24;

        public static event Action Changed;

        public static void Initialize(NativeStore store)
        {
            if (store == null) return;
            lock (gate)
            {
                string target = Path.Combine(store.Root, "clipboard-history.json");
                if (loaded && String.Equals(filePath, target, StringComparison.OrdinalIgnoreCase)) return;
                filePath = target;
                loaded = true;
                items.Clear();
                pinned.Clear();
                lastSeen = "";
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
                    if (data != null)
                    {
                        if (data.Pinned != null)
                            foreach (string p in data.Pinned)
                                if (!String.IsNullOrEmpty(p)) pinned.Add(p);
                        if (data.Items != null)
                            foreach (string s in data.Items)
                                if (!String.IsNullOrEmpty(s) && !items.Contains(s)) items.Add(s);
                        foreach (string p in pinned)
                            if (!items.Contains(p)) items.Insert(0, p);
                        SortLocked();
                        TrimLocked();
                    }
                }
            }
            catch (Exception) { /* corrupted history is non-fatal */ }
        }

        static void SortLocked()
        {
            var top = new List<string>();
            var rest = new List<string>();
            foreach (string s in items)
            {
                if (pinned.Contains(s)) top.Add(s);
                else rest.Add(s);
            }
            items.Clear();
            items.AddRange(top);
            items.AddRange(rest);
        }

        static void TrimLocked()
        {
            for (int i = items.Count - 1; i >= 0 && items.Count > MaxItems; i--)
            {
                if (!pinned.Contains(items[i])) items.RemoveAt(i);
            }
        }

        static void SaveLocked()
        {
            if (String.IsNullOrEmpty(filePath)) return;
            try
            {
                string dir = Path.GetDirectoryName(filePath);
                if (!String.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var payload = new Payload
                {
                    Items = new List<string>(items),
                    Pinned = new List<string>(pinned)
                };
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
                    arr[i] = new ClipItem { Text = items[i], Pinned = pinned.Contains(items[i]) };
                return arr;
            }
        }

        public static string[] Snapshot()
        {
            lock (gate) { return items.ToArray(); }
        }

        public static bool IsPinned(string value)
        {
            lock (gate) { return pinned.Contains(value); }
        }

        public static void TogglePin(string value)
        {
            if (String.IsNullOrEmpty(value)) return;
            lock (gate)
            {
                if (!items.Contains(value)) return;
                if (pinned.Contains(value)) pinned.Remove(value);
                else pinned.Add(value);
                SortLocked();
                SaveLocked();
            }
            RaiseChanged();
        }

        public static void Poll()
        {
            string text;
            try
            {
                if (!System.Windows.Clipboard.ContainsText()) return;
                text = System.Windows.Clipboard.GetText().Trim();
            }
            catch (Exception) { return; }
            if (text.Length == 0) return;
            bool changed = false;
            lock (gate)
            {
                if (text == lastSeen) return;
                lastSeen = text;
                string stored = text.Length > 400 ? text.Substring(0, 400) + "…" : text;
                items.Remove(text);
                items.Remove(stored);
                items.Insert(0, stored);
                SortLocked();
                TrimLocked();
                SaveLocked();
                changed = true;
            }
            if (changed) RaiseChanged();
        }

        public static void Add(string value)
        {
            if (String.IsNullOrEmpty(value)) return;
            string clean = value.Trim();
            if (clean.Length == 0) return;
            lock (gate)
            {
                string stored = clean.Length > 400 ? clean.Substring(0, 400) + "…" : clean;
                items.Remove(clean);
                items.Remove(stored);
                items.Insert(0, stored);
                SortLocked();
                TrimLocked();
                SaveLocked();
            }
            RaiseChanged();
        }

        /// <summary>Clears unpinned items; if none are unpinned, clears all.</summary>
        public static void Clear()
        {
            lock (gate)
            {
                int before = items.Count;
                items.RemoveAll(s => !pinned.Contains(s));
                if (items.Count == before && before > 0)
                {
                    items.Clear();
                    pinned.Clear();
                }
                lastSeen = "";
                SaveLocked();
            }
            RaiseChanged();
        }

        public static void Remove(string value)
        {
            bool changed;
            lock (gate)
            {
                pinned.Remove(value);
                changed = items.Remove(value);
                if (changed) SaveLocked();
            }
            if (changed) RaiseChanged();
        }

        public static void Copy(string value)
        {
            if (String.IsNullOrEmpty(value)) return;
            lock (gate) { lastSeen = value; }
            try { System.Windows.Clipboard.SetText(value); } catch (Exception) { }
        }

        static void RaiseChanged()
        {
            var handler = Changed;
            if (handler != null) handler();
        }
    }
}
