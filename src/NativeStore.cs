using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace NiHubNative
{
    [DataContract]
    public sealed class WidgetPosition
    {
        [DataMember] public double X;
        [DataMember] public double Y;
        [DataMember] public bool Visible;
        [DataMember] public bool Pinned;
        [DataMember] public double Scale = 1.0;
    }

    [DataContract]
    public sealed class NativeSettings
    {
        [DataMember] public int Version = 2;
        [DataMember] public List<string> Pages = new List<string> { "" };
        [DataMember] public int PageIndex;
        [DataMember] public Dictionary<string, WidgetPosition> Widgets = new Dictionary<string, WidgetPosition>();
        [DataMember] public bool ShowSeconds = false;
        [DataMember] public bool DarkMode = false;
        [DataMember] public string Language = "fa";
        [DataMember] public int NoteFontSize = 15;
        [DataMember] public int WidgetFontScale = 100;
        [DataMember] public Dictionary<string, Dictionary<string,string>> Options = new Dictionary<string, Dictionary<string,string>>();

        public Dictionary<string,string> OptionsFor(string id)
        {
            if (Options == null) Options = new Dictionary<string, Dictionary<string,string>>();
            Dictionary<string,string> values;
            if (!Options.TryGetValue(id, out values) || values == null)
            {
                values = new Dictionary<string,string>();
                Options[id] = values;
            }
            return values;
        }

        public void Normalize()
        {
            if (Pages == null) Pages = new List<string>();
            if (Pages.Count == 0) Pages.Add("");
            for (int i = 0; i < Pages.Count; i++)
                if (Pages[i] == null) Pages[i] = "";
            PageIndex = Math.Max(0, Math.Min(PageIndex, Pages.Count - 1));
            if (Widgets == null) Widgets = new Dictionary<string, WidgetPosition>();
            if (string.IsNullOrEmpty(Language) || (!Language.Equals("fa", StringComparison.OrdinalIgnoreCase) && !Language.Equals("en", StringComparison.OrdinalIgnoreCase)))
                Language = "fa";
            else
                Language = Language.ToLowerInvariant();
            NoteFontSize = Math.Max(11, Math.Min(28, NoteFontSize));
            if (WidgetFontScale == 0) WidgetFontScale = 100;
            WidgetFontScale = Math.Max(75, Math.Min(160, WidgetFontScale));
            foreach (WidgetPosition p in Widgets.Values)
            {
                if (p == null) continue;
                if (double.IsNaN(p.Scale) || double.IsInfinity(p.Scale) || p.Scale < 0.5 || p.Scale > 2.5) p.Scale = 1.0;
                if (double.IsNaN(p.X) || double.IsInfinity(p.X)) p.X = 0;
                if (double.IsNaN(p.Y) || double.IsInfinity(p.Y)) p.Y = 0;
            }
        }

        public string CurrentNote
        {
            get { return Pages[PageIndex]; }
            set { Pages[PageIndex] = value ?? ""; }
        }

        public void AddPage()
        {
            Pages.Insert(PageIndex + 1, "");
            PageIndex++;
        }

        public bool MovePage(int direction)
        {
            int next = PageIndex + Math.Sign(direction);
            if (next < 0 || next >= Pages.Count || next == PageIndex) return false;
            PageIndex = next;
            return true;
        }

        public void RemoveCurrentPage()
        {
            if (Pages.Count == 1) Pages[0] = "";
            else Pages.RemoveAt(PageIndex);
            PageIndex = Math.Min(PageIndex, Pages.Count - 1);
        }
    }

    public sealed class NativeStore
    {
        readonly object gate = new object();
        public readonly string Root;
        public readonly string FileName;
        public readonly string BackupName;
        public bool Recovered { get; private set; }
        public NativeSettings Data { get; private set; }

        public NativeStore(string directory)
        {
            Root = Path.GetFullPath(directory);
            Directory.CreateDirectory(Root);
            FileName = Path.Combine(Root, "native-settings.json");
            BackupName = FileName + ".bak";
            Load();
        }

        static NativeSettings Read(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            {
                var serializer = new DataContractJsonSerializer(typeof(NativeSettings));
                var data = (NativeSettings)serializer.ReadObject(stream);
                if (data == null || data.Version != 2) throw new InvalidDataException("Unsupported settings format");
                data.Normalize();
                return data;
            }
        }

        void Load()
        {
            if (!File.Exists(FileName) && !File.Exists(BackupName))
            {
                Data = new NativeSettings();
                return;
            }
            try { Data = Read(FileName); }
            catch (Exception first)
            {
                try
                {
                    Data = Read(BackupName);
                    Recovered = true;
                }
                catch (Exception second)
                {
                    throw new InvalidDataException("Neither settings file could be loaded. Existing files were preserved.", new AggregateException(first, second));
                }
            }
        }

        public void Save()
        {
            lock (gate)
            {
                Data.Normalize();
                string temp = FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        new DataContractJsonSerializer(typeof(NativeSettings)).WriteObject(stream, Data);
                        stream.Flush(true);
                    }
                    Read(temp);
                    if (File.Exists(FileName))
                    {
                        string backup = Recovered ? FileName + ".damaged-" + Guid.NewGuid().ToString("N") : BackupName;
                        File.Replace(temp, FileName, backup);
                    }
                    else File.Move(temp, FileName);
                    if (!File.Exists(BackupName)) File.Copy(FileName, BackupName, false);
                    Recovered = false;
                }
                finally
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
            }
        }
    }
}
