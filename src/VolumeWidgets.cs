using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NiHubNative
{
    public static class Audio
    {
        [DllImport("winmm.dll")]
        static extern int waveOutGetVolume(IntPtr device, out uint volume);
        [DllImport("winmm.dll")]
        static extern int waveOutSetVolume(IntPtr device, uint volume);

        public static int GetPercent()
        {
            if (CoreAudio.Available()) return CoreAudio.GetVolume();
            uint raw;
            if (waveOutGetVolume(IntPtr.Zero, out raw) != 0) return 0;
            uint left = raw & 0xFFFF;
            return (int)Math.Round(left / 65535.0 * 100.0);
        }

        public static void SetPercent(int percent)
        {
            int clamped = Math.Max(0, Math.Min(100, percent));
            if (CoreAudio.Available()) { CoreAudio.SetVolume(clamped); return; }
            uint channel = (uint)Math.Round(clamped / 100.0 * 65535.0);
            waveOutSetVolume(IntPtr.Zero, channel | (channel << 16));
        }

        public static bool Muted
        {
            get { return CoreAudio.Available() && CoreAudio.GetMute(); }
        }

        public static void ToggleMute()
        {
            if (CoreAudio.Available()) CoreAudio.SetMute(!CoreAudio.GetMute());
        }

        public static string ShortDeviceName()
        {
            string raw = CoreAudio.Available() ? CoreAudio.GetDefaultOutputName() : "";
            if (String.IsNullOrEmpty(raw)) return "خروجی صدا";
            int p = raw.IndexOf(" (", StringComparison.Ordinal);
            return p > 0 ? raw.Substring(0, p).Trim() : raw.Trim();
        }

        public static string DeviceSubName()
        {
            string raw = CoreAudio.Available() ? CoreAudio.GetDefaultOutputName() : "";
            if (String.IsNullOrEmpty(raw)) return "";
            int p = raw.IndexOf(" (", StringComparison.Ordinal);
            if (p < 0) return "";
            return raw.Substring(p + 2).TrimEnd(')', ' ');
        }
    }

    /// <summary>
    /// Exact native recreation of SoundDeck.gadget (312x108) and AudioOutput.gadget (210x104)
    /// using the real bundled PNG skins (bg_<theme>_<size>_<radius>.png, ic_speaker, a_mic_*, track/fill/knob).
    /// </summary>
    public sealed class VolumeWidget : UtilityWidget
    {
        static readonly string[] SdThemes = { "dark", "midnight", "black", "light", "glass", "grain" };
        static readonly string[] SdThemeNames = { "تیره", "نیمه‌شب", "سیاه", "روشن", "شیشه‌ای", "بافت‌دار" };
        static readonly string[] AoThemes = { "dark", "black", "light", "glass", "grain" };
        static readonly string[] AoThemeNames = { "تیره", "سیاه", "روشن", "شیشه‌ای", "بافت‌دار" };
        static readonly string[] SdAccents = { "cyan", "sky", "indigo", "purple", "pink", "emerald", "amber", "red", "white", "slate" };
        static readonly string[] SdAccentHex = { "#22d3ee", "#38bdf8", "#818cf8", "#a78bfa", "#f472b6", "#34d399", "#fbbf24", "#f87171", "#f8fafc", "#94a3b8" };
        static readonly int[] Radii = { 0, 8, 12, 18 };

        readonly bool detailed;
        Image bgImg, spkImg, micImg, volIconImg, trackImg, fillImg, knobImg, chevImg;
        Border fillClip, fallbackBg;
        TextBlock devNameTxt, devSubTxt, volTxt;
        Canvas rootCanvas;
        Border barHit;
        bool dragging;
        DispatcherTimer pollTimer;
        readonly int[] bgGate = new int[1];

        sealed class AudioSnap
        {
            public int Pct;
            public bool Muted, HasMic, MicMuted;
            public string ShortName, SubName;
        }
        string lastAppliedSig;

        public override string Id { get { return detailed ? "sounddeck" : "audiooutput"; } }
        public override string Title { get { return detailed ? "SoundDeck" : "AudioOutput"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return detailed ? new Size(312, 108) : new Size(210, 104); } }
        protected override int DefaultRow { get { return detailed ? 15 : 14; } }

        string Folder { get { return detailed ? "SoundDeck.gadget" : "AudioOutput.gadget"; } }
        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "dark"); } }
        string AccentKey { get { return GadgetAssets.Opt(Opts, "accent", "cyan"); } }
        string BorderKey { get { return GadgetAssets.Opt(Opts, "border", "default"); } }
        string SizeKey { get { return GadgetAssets.Opt(Opts, "size", "medium"); } }
        int RadiusVal { get { return GadgetAssets.OptInt(Opts, "radius", 12, 0, 22); } }
        int StepVal { get { return GadgetAssets.OptInt(Opts, "step", 5, 1, 20); } }
        int PollSec { get { return GadgetAssets.OptInt(Opts, "poll", 2, 1, 10); } }
        bool ShowMic { get { return GadgetAssets.Opt(Opts, "showMic", "1") != "0"; } }
        bool RestoreVol { get { return GadgetAssets.Opt(Opts, "restore", "0") == "1"; } }

        public VolumeWidget(NativeStore store, bool detailed) : base(store)
        {
            this.detailed = detailed;
            PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                Audio.SetPercent(Audio.GetPercent() + (e.Delta > 0 ? StepVal : -StepVal));
                Refresh();
                e.Handled = true;
            };
        }

        protected override void PopulateContextMenu(ContextMenu menu)
        {
            menu.Items.Add(MenuOption("انتخاب دستگاه خروجی صدا…", OpenDeviceMenu));
            menu.Items.Add(MenuOption("بی‌صدا / وصل صدا", delegate { Audio.ToggleMute(); Refresh(); }));
            if (detailed)
                menu.Items.Add(MenuOption("بی‌صدا / وصل میکروفون", delegate { if (CoreAudio.HasMic()) { CoreAudio.SetMicMute(!CoreAudio.GetMicMute()); Refresh(); } }));
            menu.Items.Add(MenuOption("باز کردن میکسر صدا (sndvol)", delegate { try { Process.Start("sndvol.exe"); } catch { } }));
        }

        protected override UIElement BuildContent()
        {
            double w = BaseSize.Width, h = BaseSize.Height;
            rootCanvas = new Canvas { Width = w, Height = h, FlowDirection = FlowDirection.LeftToRight, ClipToBounds = true };

            fallbackBg = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(12) };
            rootCanvas.Children.Add(fallbackBg);

            bgImg = new Image { Width = w, Height = h, Stretch = Stretch.Fill, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(bgImg, BitmapScalingMode.HighQuality);
            rootCanvas.Children.Add(bgImg);

            if (detailed) BuildSoundDeckLayout();
            else BuildAudioOutputLayout();

            ApplySkin();
            RefreshNow();
            pollTimer = WhileVisible(TimeSpan.FromSeconds(PollSec), RefreshAsync);
            return rootCanvas;
        }

        void BuildSoundDeckLayout()
        {
            // SoundDeck 312x108 exact layout: left speaker icon, device name + subtitle, chevron, mic btn, bottom volume bar
            spkImg = new Image { Width = 34, Height = 34, Stretch = Stretch.Uniform, Cursor = Cursors.Hand, ToolTip = "کلیک برای انتخاب دستگاه صدا" };
            RenderOptions.SetBitmapScalingMode(spkImg, BitmapScalingMode.HighQuality);
            spkImg.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenDeviceMenu(); };
            Canvas.SetLeft(spkImg, 14); Canvas.SetTop(spkImg, 15);
            rootCanvas.Children.Add(spkImg);

            var devHit = new StackPanel { Width = 178, Cursor = Cursors.Hand, ToolTip = "کلیک برای تغییر دستگاه خروجی صدا" };
            devNameTxt = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            devSubTxt = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 10.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) };
            devHit.Children.Add(devNameTxt);
            devHit.Children.Add(devSubTxt);
            devHit.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenDeviceMenu(); };
            Canvas.SetLeft(devHit, 56); Canvas.SetTop(devHit, 16);
            rootCanvas.Children.Add(devHit);

            chevImg = new Image { Width = 14, Height = 14, Stretch = Stretch.Uniform, Cursor = Cursors.Hand, ToolTip = "انتخاب دستگاه" };
            chevImg.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenDeviceMenu(); };
            Canvas.SetLeft(chevImg, 240); Canvas.SetTop(chevImg, 26);
            rootCanvas.Children.Add(chevImg);

            micImg = new Image { Width = 28, Height = 28, Stretch = Stretch.Uniform, Cursor = Cursors.Hand, ToolTip = "بی‌صدا / وصل میکروفون" };
            RenderOptions.SetBitmapScalingMode(micImg, BitmapScalingMode.HighQuality);
            micImg.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (CoreAudio.HasMic()) { CoreAudio.SetMicMute(!CoreAudio.GetMicMute()); Refresh(); }
            };
            Canvas.SetLeft(micImg, 268); Canvas.SetTop(micImg, 18);
            rootCanvas.Children.Add(micImg);

            // Bottom volume bar (y=68)
            volIconImg = new Image { Width = 22, Height = 22, Stretch = Stretch.Uniform, Cursor = Cursors.Hand, ToolTip = "بی‌صدا / وصل صدا" };
            volIconImg.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Audio.ToggleMute(); Refresh(); };
            Canvas.SetLeft(volIconImg, 15); Canvas.SetTop(volIconImg, 68);
            rootCanvas.Children.Add(volIconImg);

            const double barX = 46, barY = 76, barW = 212, barH = 7;
            trackImg = new Image { Width = barW, Height = barH, Stretch = Stretch.Fill, IsHitTestVisible = false };
            Canvas.SetLeft(trackImg, barX); Canvas.SetTop(trackImg, barY);
            rootCanvas.Children.Add(trackImg);

            fillImg = new Image { Width = barW, Height = barH, Stretch = Stretch.Fill, IsHitTestVisible = false };
            fillClip = new Border { Width = barW, Height = barH, ClipToBounds = true, Child = fillImg, IsHitTestVisible = false };
            Canvas.SetLeft(fillClip, barX); Canvas.SetTop(fillClip, barY);
            rootCanvas.Children.Add(fillClip);

            knobImg = new Image { Width = 16, Height = 16, Stretch = Stretch.Uniform, IsHitTestVisible = false };
            Canvas.SetLeft(knobImg, barX); Canvas.SetTop(knobImg, barY - 4.5);
            rootCanvas.Children.Add(knobImg);

            barHit = new Border { Width = barW, Height = 26, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            WireBarDrag(barHit, barW);
            Canvas.SetLeft(barHit, barX); Canvas.SetTop(barHit, barY - 9);
            rootCanvas.Children.Add(barHit);

            volTxt = new TextBlock { Width = 42, FontFamily = new FontFamily("Segoe UI"), FontSize = 12.5, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Right };
            Canvas.SetLeft(volTxt, 258); Canvas.SetTop(volTxt, 70);
            rootCanvas.Children.Add(volTxt);
        }

        void BuildAudioOutputLayout()
        {
            // AudioOutput 210x104 exact layout: top speaker icon + device name, bottom mute icon + track + %
            spkImg = new Image { Width = 28, Height = 28, Stretch = Stretch.Uniform, Cursor = Cursors.Hand, ToolTip = "انتخاب دستگاه خروجی صدا" };
            RenderOptions.SetBitmapScalingMode(spkImg, BitmapScalingMode.HighQuality);
            spkImg.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenDeviceMenu(); };
            Canvas.SetLeft(spkImg, 13); Canvas.SetTop(spkImg, 14);
            rootCanvas.Children.Add(spkImg);

            var devHit = new StackPanel { Width = 148, Cursor = Cursors.Hand, ToolTip = "کلیک برای تغییر دستگاه خروجی صدا" };
            devNameTxt = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            devSubTxt = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontSize = 10, TextTrimming = TextTrimming.CharacterEllipsis };
            devHit.Children.Add(devNameTxt);
            devHit.Children.Add(devSubTxt);
            devHit.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenDeviceMenu(); };
            Canvas.SetLeft(devHit, 48); Canvas.SetTop(devHit, 13);
            rootCanvas.Children.Add(devHit);

            volIconImg = new Image { Width = 22, Height = 22, Stretch = Stretch.Uniform, Cursor = Cursors.Hand, ToolTip = "بی‌صدا / وصل صدا" };
            volIconImg.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Audio.ToggleMute(); Refresh(); };
            Canvas.SetLeft(volIconImg, 14); Canvas.SetTop(volIconImg, 64);
            rootCanvas.Children.Add(volIconImg);

            const double barX = 43, barY = 72, barW = 118, barH = 7;
            var trackBorder = new Border { Width = barW, Height = barH, CornerRadius = new CornerRadius(3.5), Background = GadgetAssets.HexBrush("#ffffff", 42), IsHitTestVisible = false };
            Canvas.SetLeft(trackBorder, barX); Canvas.SetTop(trackBorder, barY);
            rootCanvas.Children.Add(trackBorder);

            fillClip = new Border { Width = 60, Height = barH, CornerRadius = new CornerRadius(3.5), Background = GadgetAssets.HexBrush("#38bdf8"), IsHitTestVisible = false };
            Canvas.SetLeft(fillClip, barX); Canvas.SetTop(fillClip, barY);
            rootCanvas.Children.Add(fillClip);

            barHit = new Border { Width = barW, Height = 24, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            WireBarDrag(barHit, barW);
            Canvas.SetLeft(barHit, barX); Canvas.SetTop(barHit, barY - 8);
            rootCanvas.Children.Add(barHit);

            volTxt = new TextBlock { Width = 36, FontFamily = new FontFamily("Segoe UI"), FontSize = 11.5, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Right };
            Canvas.SetLeft(volTxt, 162); Canvas.SetTop(volTxt, 67);
            rootCanvas.Children.Add(volTxt);
        }

        void WireBarDrag(Border hit, double barW)
        {
            Action<MouseEventArgs> setAt = delegate(MouseEventArgs e)
            {
                Point p = e.GetPosition(hit);
                int pct = (int)Math.Round(Math.Max(0, Math.Min(1, p.X / barW)) * 100);
                Audio.SetPercent(pct);
                Refresh();
            };
            hit.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                dragging = true;
                hit.CaptureMouse();
                setAt(e);
            };
            hit.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!dragging) return;
                e.Handled = true;
                setAt(e);
            };
            hit.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!dragging) return;
                e.Handled = true;
                dragging = false;
                hit.ReleaseMouseCapture();
            };
        }

        int NearestRadius(int r)
        {
            int best = 12, diff = 999;
            foreach (int c in Radii) if (Math.Abs(c - r) < diff) { diff = Math.Abs(c - r); best = c; }
            return best;
        }

        void ApplySkin()
        {
            string th = ThemeKey;
            int nr = NearestRadius(RadiusVal);
            string acc = AccentKey;
            if (Array.IndexOf(SdAccents, acc) < 0) acc = "cyan";
            bool isLight = th == "light";

            if (detailed)
            {
                BitmapImage bg = null;
                if (th == "grain")
                    bg = GadgetAssets.Load("WaveVolume.gadget", "images/texture2.png") ?? GadgetAssets.Load(Folder, "images/bg_dark_medium_" + nr + ".png");
                else
                    bg = GadgetAssets.Load(Folder, "images/bg_" + th + "_medium_" + nr + ".png") ?? GadgetAssets.Load(Folder, "images/bg_dark_medium_12.png");
                bgImg.Source = bg;
                fallbackBg.CornerRadius = new CornerRadius(RadiusVal);
                fallbackBg.Background = bg != null ? Brushes.Transparent : GadgetAssets.HexBrush(isLight ? "#f1f5f9" : "#151923", 230);
                if (th == "grain")
                    fallbackBg.Background = GadgetAssets.HexBrush("#14171e", 235);
                GadgetAssets.SetRoundClip(rootCanvas, RadiusVal);
                GadgetAssets.SetRoundClip(bgImg, RadiusVal);

                spkImg.Source = GadgetAssets.Load(Folder, "images/ic_speaker.png");
                chevImg.Source = GadgetAssets.Load(Folder, "images/a_chevron_" + acc + ".png");
                trackImg.Source = GadgetAssets.Load(Folder, "images/track.png");
                fillImg.Source = GadgetAssets.Load(Folder, "images/fill_" + acc + ".png");
                knobImg.Source = GadgetAssets.Load(Folder, "images/knob_" + acc + ".png");
                micImg.Visibility = ShowMic ? Visibility.Visible : Visibility.Collapsed;
            }
            else
            {
                string aoTh = th == "midnight" ? "dark" : th;
                BitmapImage bg = null;
                if (aoTh == "grain")
                    bg = GadgetAssets.Load("WaveVolume.gadget", "images/texture2.png");
                else
                    bg = GadgetAssets.Load(Folder, "images/bg_" + aoTh + "_medium_" + nr + ".png") ?? GadgetAssets.Load(Folder, "images/bg_dark_medium_12.png");
                bgImg.Source = bg;
                fallbackBg.CornerRadius = new CornerRadius(RadiusVal);
                fallbackBg.Background = bg != null ? Brushes.Transparent : GadgetAssets.HexBrush(isLight ? "#f1f5f9" : "#151923", 230);
                GadgetAssets.SetRoundClip(rootCanvas, RadiusVal);
                GadgetAssets.SetRoundClip(bgImg, RadiusVal);

                string iconTh = isLight ? "light" : "dark";
                spkImg.Source = GadgetAssets.Load(Folder, "images/spk_" + iconTh + ".png") ?? GadgetAssets.Load(Folder, "images/spk_dark.png");
                int ai = Math.Max(0, Array.IndexOf(SdAccents, acc));
                fillClip.Background = GadgetAssets.HexBrush(SdAccentHex[ai]);
            }

            if (!detailed && BorderKey != "default")
            {
                int bi = Array.IndexOf(SdAccents, BorderKey);
                if (bi >= 0)
                {
                    fallbackBg.BorderBrush = GadgetAssets.HexBrush(SdAccentHex[bi]);
                    fallbackBg.BorderThickness = new Thickness(1.5);
                }
            }
            else
            {
                fallbackBg.BorderBrush = Brushes.Transparent;
                fallbackBg.BorderThickness = new Thickness(0);
            }

            devNameTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#f1f5f9");
            devSubTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#475569" : "#94a3b8");
            volTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#f1f5f9");
            rootCanvas.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
            lastAppliedSig = null;
        }

        AudioSnap ReadSnap()
        {
            var c = CoreAudio.GetOutputSnapshot(detailed && ShowMic);
            string full = c.DeviceName ?? "";
            int p = full.IndexOf(" (", StringComparison.Ordinal);
            string sh = String.IsNullOrEmpty(full) ? "خروجی صدا" : (p > 0 ? full.Substring(0, p).Trim() : full.Trim());
            string sub = "";
            if (p > 0)
            {
                int q = full.LastIndexOf(')');
                sub = q > p ? full.Substring(p + 2, q - p - 2).Trim() : full.Substring(p + 2).Trim();
            }
            return new AudioSnap
            {
                Pct = c.Available ? c.Volume : Audio.GetPercent(),
                Muted = c.Available ? c.Muted : Audio.Muted,
                ShortName = sh,
                SubName = sub,
                HasMic = c.HasMic,
                MicMuted = c.MicMuted
            };
        }

        void RefreshAsync()
        {
            if (dragging) return;
            GadgetAssets.RunBgGate(bgGate, ReadSnap, ApplySnap, Dispatcher);
        }

        void RefreshNow() { ApplySnap(ReadSnap()); }
        void Refresh() { RefreshNow(); }

        void ApplySnap(AudioSnap snap)
        {
            if (snap == null) return;
            int pct = snap.Pct;
            bool muted = snap.Muted;
            string acc = AccentKey;
            if (Array.IndexOf(SdAccents, acc) < 0) acc = "cyan";

            string sig = pct + "|" + muted + "|" + snap.ShortName + "|" + snap.SubName + "|" + snap.HasMic + "|" + snap.MicMuted + "|" + acc + "|" + ThemeKey;
            if (sig == lastAppliedSig) return;
            lastAppliedSig = sig;

            devNameTxt.Text = snap.ShortName;
            devSubTxt.Text = snap.SubName;
            volTxt.Text = muted ? "MUTE" : pct.ToString(CultureInfo.InvariantCulture) + "%";

            if (detailed)
            {
                const double barX = 46, barW = 212;
                double frac = muted ? 0.0 : pct / 100.0;
                fillClip.Width = Math.Max(0, barW * frac);
                Canvas.SetLeft(knobImg, barX + Math.Max(0, Math.Min(barW - 14, barW * frac - 7)));

                string vIcon = muted ? "images/volmute.png"
                    : pct >= 55 ? "images/a_volhi_" + acc + ".png"
                    : pct > 0 ? "images/a_vollo_" + acc + ".png" : "images/volmute.png";
                volIconImg.Source = GadgetAssets.Load(Folder, vIcon) ?? GadgetAssets.Load(Folder, "images/a_volhi_cyan.png");

                if (micImg != null && ShowMic)
                {
                    micImg.Opacity = snap.HasMic ? 1.0 : 0.35;
                    micImg.Source = GadgetAssets.Load(Folder, snap.MicMuted ? "images/micmute.png" : "images/a_mic_" + acc + ".png")
                        ?? GadgetAssets.Load(Folder, "images/a_mic_cyan.png");
                }
            }
            else
            {
                const double barW = 118;
                fillClip.Width = muted ? 0 : Math.Max(0, barW * pct / 100.0);
                string iconTh = ThemeKey == "light" ? "light" : "dark";
                volIconImg.Source = GadgetAssets.Load(Folder, muted ? ("images/mu_" + iconTh + ".png") : ("images/spk_" + iconTh + ".png"))
                    ?? GadgetAssets.Load(Folder, "images/spk_dark.png");
            }
        }

        void OpenDeviceMenu()
        {
            var devices = CoreAudio.ListOutputDevices();
            var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft, FontFamily = Theme.Font };
            if (devices.Count == 0)
                menu.Items.Add(new MenuItem { Header = "دستگاه خروجی فعالی پیدا نشد", IsEnabled = false });
            else
            {
                foreach (AudioDeviceInfo dev in devices)
                {
                    AudioDeviceInfo captured = dev;
                    var item = new MenuItem
                    {
                        Header = (captured.IsDefault ? "✓  " : "    ") + captured.Name,
                        FontWeight = captured.IsDefault ? FontWeights.Bold : FontWeights.Normal
                    };
                    item.Click += delegate { CoreAudio.SetDefaultOutputDevice(captured.Id); Refresh(); };
                    menu.Items.Add(item);
                }
            }
            menu.PlacementTarget = spkImg;
            menu.IsOpen = true;
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();
                string[] thKeys = detailed ? SdThemes : AoThemes;
                string[] thNames = detailed ? SdThemeNames : AoThemeNames;

                var secTh = GadgetAssets.SettingsSection("پوسته");
                var wpTh = new WrapPanel();
                Action rebuildTh = null;
                rebuildTh = delegate
                {
                    wpTh.Children.Clear();
                    for (int i = 0; i < thKeys.Length; i++)
                    {
                        string k = thKeys[i];
                        wpTh.Children.Add(GadgetAssets.SettingsPill(thNames[i], ThemeKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); RefreshNow(); rebuildTh(); }));
                    }
                };
                rebuildTh();
                secTh.Children.Add(wpTh);
                root.Children.Add(secTh);

                var secAcc = GadgetAssets.SettingsSection(detailed ? "رنگ لهجه" : "رنگ نوار صدا");
                var wpAcc = new WrapPanel();
                Action rebuildAcc = null;
                rebuildAcc = delegate
                {
                    wpAcc.Children.Clear();
                    for (int i = 0; i < SdAccents.Length; i++)
                    {
                        string k = SdAccents[i];
                        wpAcc.Children.Add(GadgetAssets.SettingsSwatch(SdAccentHex[i], AccentKey == k, delegate { Opts["accent"] = k; ScheduleSave(); ApplySkin(); RefreshNow(); rebuildAcc(); }));
                    }
                };
                rebuildAcc();
                secAcc.Children.Add(wpAcc);
                root.Children.Add(secAcc);

                if (!detailed)
                {
                    var secBd = GadgetAssets.SettingsSection("رنگ کادر دور کارت");
                    var wpBd = new WrapPanel();
                    Action rBd = null;
                    rBd = delegate
                    {
                        wpBd.Children.Clear();
                        wpBd.Children.Add(GadgetAssets.SettingsPill("پیش‌فرض", BorderKey == "default", delegate { Opts["border"] = "default"; ScheduleSave(); ApplySkin(); rBd(); }));
                        for (int i = 0; i < SdAccents.Length; i++)
                        {
                            string k = SdAccents[i];
                            wpBd.Children.Add(GadgetAssets.SettingsSwatch(SdAccentHex[i], BorderKey == k, delegate { Opts["border"] = k; ScheduleSave(); ApplySkin(); rBd(); }));
                        }
                    };
                    rBd();
                    secBd.Children.Add(wpBd);
                    root.Children.Add(secBd);
                }

                var secSz = GadgetAssets.SettingsSection("اندازه ویجت");
                var wpSz = new WrapPanel();
                string[] szK = { "small", "medium", "large" };
                string[] szN = { "کوچک (۸۰٪)", "متوسط (۱۰۰٪)", "بزرگ (۱۲۵٪)" };
                int[] szPct = { 80, 100, 125 };
                Action rSz = null;
                rSz = delegate
                {
                    wpSz.Children.Clear();
                    for (int i = 0; i < szK.Length; i++)
                    {
                        string k = szK[i];
                        int p = szPct[i];
                        wpSz.Children.Add(GadgetAssets.SettingsPill(szN[i], SizeKey == k, delegate { Opts["size"] = k; SetScalePercent(p); rSz(); }));
                    }
                };
                rSz();
                secSz.Children.Add(wpSz);
                root.Children.Add(secSz);

                var secRad = GadgetAssets.SettingsSection("گردی گوشه");
                var wpRad = new WrapPanel();
                Action rebuildRad = null;
                rebuildRad = delegate
                {
                    wpRad.Children.Clear();
                    foreach (int r in Radii)
                    {
                        int cr = r;
                        wpRad.Children.Add(GadgetAssets.SettingsPill(Persian.Digits(cr), NearestRadius(RadiusVal) == cr, delegate { Opts["radius"] = cr.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); rebuildRad(); }));
                    }
                };
                rebuildRad();
                secRad.Children.Add(wpRad);
                root.Children.Add(secRad);

                var secStep = GadgetAssets.SettingsSection("گام تغییر صدا با چرخ ماوس");
                var wpStep = new WrapPanel();
                Action rStep = null;
                rStep = delegate
                {
                    wpStep.Children.Clear();
                    foreach (int st in new[] { 1, 2, 5, 10 })
                    {
                        int cs = st;
                        wpStep.Children.Add(GadgetAssets.SettingsPill(Persian.Digits(cs) + "٪", StepVal == cs, delegate { Opts["step"] = cs.ToString(CultureInfo.InvariantCulture); ScheduleSave(); rStep(); }));
                    }
                };
                rStep();
                secStep.Children.Add(wpStep);
                root.Children.Add(secStep);

                if (detailed)
                {
                    root.Children.Add(GadgetAssets.SettingsToggle("نمایش دکمه میکروفون", ShowMic, on => { Opts["showMic"] = on ? "1" : "0"; ScheduleSave(); ApplySkin(); RefreshNow(); }));
                    root.Children.Add(GadgetAssets.SettingsToggle("بازیابی خودکار ولوم هنگام تغییر دستگاه", RestoreVol, on => { Opts["restore"] = on ? "1" : "0"; ScheduleSave(); }));
                }
                else
                {
                    root.Children.Add(GadgetAssets.SettingsSlider("فاصله تازه‌سازی خودکار (ثانیه)", 1, 10, PollSec, 1,
                        v => Persian.Digits((int)Math.Round(v)) + " ثانیه",
                        v => { int s = (int)Math.Round(v); Opts["poll"] = s.ToString(CultureInfo.InvariantCulture); if (pollTimer != null) pollTimer.Interval = TimeSpan.FromSeconds(s); ScheduleSave(); }));
                }

                root.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), 5,
                    v => Persian.Digits((int)Math.Round(v / 2.55)) + "٪",
                    v => { Opts["opacity"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                return GadgetAssets.CreateSettingsWindow("تنظیمات " + Title, 360, 520, root);
            });
        }
    }

    /// <summary>
    /// Exact 1:1 native recreation of WaveVolume.gadget (268x96 base, auto-expands with global font scale):
    /// - Exact header order (#head RTL): % far left | 23x23 circular mute button right of % | device name on right
    /// - Exact liquid glass layers (frosted 145deg glaze, dual sky+pink aurora orbs, top specular, inner white bevel, prismatic frame)
    /// - Exact cfg.js 12 RGB accents + exact app.js bar width/gap & full-height Gaussian bell crest + 28px vertical halo!
    /// </summary>
    public sealed class WaveWidget : UtilityWidget
    {
        sealed class AccDef
        {
            public string Key, Name, Hex;
            public AccDef(string k, string n, string hex) { Key = k; Name = n; Hex = hex; }
        }

        // Exact 12 accents from WaveVolume.gadget/cfg.js
        static readonly AccDef[] Accents = {
            new AccDef("teal",    "فیروزه‌ای",    "#4dd0c8"),
            new AccDef("green",   "سبز",         "#76d68a"),
            new AccDef("lime",    "لیمویی",      "#bedc50"),
            new AccDef("sky",     "آبی آسمانی",  "#78c8ff"),
            new AccDef("blue",    "آبی",         "#3ca0ff"),
            new AccDef("violet",  "بنفش",        "#8b7bf7"),
            new AccDef("magenta", "ارغوانی",     "#dc69eb"),
            new AccDef("rose",    "رز",          "#f08aa8"),
            new AccDef("crimson", "قرمز",        "#eb5a5f"),
            new AccDef("orange",  "نارنجی",      "#ff8c46"),
            new AccDef("amber",   "کهربایی",     "#ffcd69"),
            new AccDef("ice",     "یخی",         "#aff5eb")
        };

        static readonly string[] Themes = { "dark", "glass", "light", "texture" };
        static readonly string[] ThemeNames = { "تیره", "شیشه‌ای", "روشن", "بافت" };

        public override string Id { get { return "wavevolume"; } }
        public override string Title { get { return "موج صدا"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(268, dynamicHeight); } }
        protected override int DefaultRow { get { return 16; } }

        double dynamicHeight = 96;
        Grid outerGrid;
        Border card, glassGlaze, glassBevel, frameBorder, washLayer, washLayer2, auroraBlue, auroraPink, sheenTop, sheenBot, headScrim, muteBtn;
        Image texImg;
        TextBlock devTxt, pctTxt;
        System.Windows.Shapes.Path spkPath, w1Path, w2Path, slashPath;
        Canvas waveCanvas;
        readonly List<Rectangle> bars = new List<Rectangle>();
        Rectangle thumbHalo;
        double barW = 7.2, barGap = 2.4;
        double dispVol = 50;
        int cachedVol = 50;
        bool cachedMuted;
        double tickPhase;
        bool dragging;
        int lastVol = -1;
        bool lastMuted;
        DispatcherTimer animTimer;
        Brush cachedActiveGrad, cachedInactiveBrush, cachedMutedBrush;
        Effect cachedPeakGlow, cachedTextShadow;
        readonly int[] bgGate = new int[1];

        sealed class WaveSnap
        {
            public int Vol;
            public bool Muted;
            public string ShortDev, FullDev;
        }

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "glass"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "acc", "sky"); } }
        int BarCount { get { return GadgetAssets.OptInt(Opts, "bars", 26, 14, 44); } }
        int RadVal { get { return GadgetAssets.OptInt(Opts, "rad", 14, 6, 26); } }
        int WashVal { get { return GadgetAssets.OptInt(Opts, "wash", 1, 0, 3); } }
        int FrameVal { get { return GadgetAssets.OptInt(Opts, "frame", 1, 0, 3); } }
        int StepVal { get { return GadgetAssets.OptInt(Opts, "step", 1, 1, 20); } }
        bool TickSound { get { return GadgetAssets.Opt(Opts, "tick", "0") == "1"; } }

        internal TextBlock PercentElement { get { return pctTxt; } }
        internal Border MuteButtonElement { get { return muteBtn; } }

        AccDef CurrentAcc()
        {
            string k = AccKey;
            if (k == "cyan") k = "teal";
            else if (k == "emerald" || k == "mint") k = "green";
            else if (k == "indigo") k = "violet";
            else if (k == "pink") k = "magenta";
            else if (k == "gold") k = "amber";
            else if (k == "red") k = "crimson";
            foreach (var a in Accents) if (a.Key == k) return a;
            return Accents[3]; // sky (#78c8ff)
        }

        public WaveWidget(NativeStore store) : base(store)
        {
            PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                int step = Math.Max(1, StepVal) * 2;
                Audio.SetPercent(Audio.GetPercent() + (e.Delta > 0 ? step : -step));
                SyncAudio();
                e.Handled = true;
            };
        }

        protected override void PopulateContextMenu(ContextMenu menu)
        {
            menu.Items.Add(MenuOption("بی‌صدا / وصل صدا", delegate { Audio.ToggleMute(); SyncAudio(); }));
            menu.Items.Add(MenuOption("انتخاب دستگاه خروجی صدا…", OpenDeviceMenu));
        }

        void OpenDeviceMenu()
        {
            var devices = CoreAudio.ListOutputDevices();
            var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft, FontFamily = Theme.Font };
            foreach (AudioDeviceInfo dev in devices)
            {
                AudioDeviceInfo captured = dev;
                var item = new MenuItem { Header = (captured.IsDefault ? "✓  " : "    ") + captured.Name };
                item.Click += delegate { CoreAudio.SetDefaultOutputDevice(captured.Id); SyncAudio(); };
                menu.Items.Add(item);
            }
            menu.PlacementTarget = devTxt;
            menu.IsOpen = true;
        }

        protected override UIElement BuildContent()
        {
            outerGrid = new Grid { Width = 268, Height = 96, FlowDirection = FlowDirection.RightToLeft };

            card = new Border
            {
                Width = 268, Height = 96,
                CornerRadius = new CornerRadius(RadVal),
                ClipToBounds = true
            };

            var layers = new Grid();

            // Texture layer (for texture theme)
            texImg = new Image
            {
                Source = GadgetAssets.Load("WaveVolume.gadget", "images/texture2.png"),
                Stretch = Stretch.Fill,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            layers.Children.Add(texImg);

            // Frosted diagonal glass glaze (exact WaveVolume.gadget body.glass 145deg highlight layer)
            var glazeGrad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            glazeGrad.GradientStops.Add(new GradientStop(Color.FromArgb(48, 255, 255, 255), 0.0));
            glazeGrad.GradientStops.Add(new GradientStop(Color.FromArgb(14, 255, 255, 255), 0.46));
            glazeGrad.GradientStops.Add(new GradientStop(Color.FromArgb(28, 170, 210, 255), 1.0));
            glazeGrad.Freeze();
            glassGlaze = new Border { IsHitTestVisible = false, Background = glazeGrad };
            layers.Children.Add(glassGlaze);

            // Accent color wash layers (dual corner radial glows matching WaveVolume.gadget #wash)
            washLayer = new Border { IsHitTestVisible = false };
            layers.Children.Add(washLayer);
            washLayer2 = new Border { IsHitTestVisible = false };
            layers.Children.Add(washLayer2);

            // Liquid glass dual inner aurora blobs (exact WaveVolume.gadget #aurora::before sky + #aurora::after rose-pink)
            auroraBlue = new Border
            {
                IsHitTestVisible = false,
                Background = new RadialGradientBrush(Color.FromArgb(105, 120, 210, 255), Color.FromArgb(0, 120, 210, 255))
                {
                    Center = new Point(0.28, 0.34),
                    GradientOrigin = new Point(0.28, 0.34),
                    RadiusX = 0.62,
                    RadiusY = 0.86
                }
            };
            layers.Children.Add(auroraBlue);

            auroraPink = new Border
            {
                IsHitTestVisible = false,
                Background = new RadialGradientBrush(Color.FromArgb(84, 255, 140, 200), Color.FromArgb(0, 255, 140, 200))
                {
                    Center = new Point(0.76, 0.66),
                    GradientOrigin = new Point(0.76, 0.66),
                    RadiusX = 0.64,
                    RadiusY = 0.86
                }
            };
            layers.Children.Add(auroraPink);

            // Top-left white glass specular + bottom-right blue rim (exact WaveVolume.gadget body.glass radial gradients)
            sheenTop = new Border
            {
                IsHitTestVisible = false,
                Background = new RadialGradientBrush(Color.FromArgb(102, 255, 255, 255), Color.FromArgb(0, 255, 255, 255))
                {
                    Center = new Point(0.16, -0.10),
                    GradientOrigin = new Point(0.16, -0.10),
                    RadiusX = 0.80,
                    RadiusY = 0.68
                }
            };
            layers.Children.Add(sheenTop);

            sheenBot = new Border
            {
                IsHitTestVisible = false,
                Background = new RadialGradientBrush(Color.FromArgb(56, 120, 190, 255), Color.FromArgb(0, 120, 190, 255))
                {
                    Center = new Point(1.08, 1.12),
                    GradientOrigin = new Point(1.08, 1.12),
                    RadiusX = 0.68,
                    RadiusY = 0.62
                }
            };
            layers.Children.Add(sheenBot);

            // Exact WaveVolume.gadget #head subtle top scrim pill behind header
            headScrim = new Border
            {
                Height = 20,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(4, 6, 4, 0),
                CornerRadius = new CornerRadius(9),
                IsHitTestVisible = false,
                Background = new LinearGradientBrush(
                    Color.FromArgb(160, 4, 6, 10),
                    Color.FromArgb(14, 4, 6, 10), 90)
            };
            layers.Children.Add(headScrim);

            // Content: Exact WaveVolume.gadget #head order (visual LEFT -> RIGHT): % | 23x23 mute circle | device name (right)
            var dock = new DockPanel { LastChildFill = true, Margin = new Thickness(9, 6, 9, 5) };

            var head = new Grid { MinHeight = 23, Margin = new Thickness(0, 0, 0, 3), FlowDirection = FlowDirection.LeftToRight };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var sh = new DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1, Direction = 270, Opacity = 0.72 };
            sh.Freeze();
            cachedTextShadow = sh;

            // Col 0 (visual FAR LEFT): Volume % (#val)
            pctTxt = new TextBlock
            {
                FontFamily = Theme.Font,
                FontSize = 13.5,
                FontWeight = FontWeights.ExtraBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(1, 0, 5, 0)
            };
            Grid.SetColumn(pctTxt, 0);
            head.Children.Add(pctTxt);

            // Col 1 (IMMEDIATELY RIGHT OF %): 23x23 circular mute button (#mute)
            muteBtn = new Border
            {
                Width = 23, Height = 23,
                CornerRadius = new CornerRadius(11.5),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                ToolTip = L10n.T("بی‌صدا / باصدا", "Mute / Unmute")
            };
            var iconCanvas = new Canvas { Width = 14, Height = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            spkPath = new System.Windows.Shapes.Path { Data = Geometry.Parse("M1.8,5.3 L4.4,5.3 L7.6,2.6 L7.6,11.4 L4.4,8.7 L1.8,8.7 Z") };
            w1Path = new System.Windows.Shapes.Path { Data = Geometry.Parse("M9.4,5.0 Q11.1,7.0 9.4,9.0"), StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            w2Path = new System.Windows.Shapes.Path { Data = Geometry.Parse("M11.0,3.2 Q13.5,7.0 11.0,10.8"), StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            slashPath = new System.Windows.Shapes.Path { Data = Geometry.Parse("M2.0,2.0 L12.0,12.0"), StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Visibility = Visibility.Collapsed };
            iconCanvas.Children.Add(spkPath);
            iconCanvas.Children.Add(w1Path);
            iconCanvas.Children.Add(w2Path);
            iconCanvas.Children.Add(slashPath);
            muteBtn.Child = iconCanvas;
            muteBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            muteBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Audio.ToggleMute(); SyncAudio(); };
            Grid.SetColumn(muteBtn, 1);
            head.Children.Add(muteBtn);

            // Col 2 (visual FAR RIGHT): Device short name (#ttl)
            devTxt = new TextBlock
            {
                FontFamily = Theme.Font,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                FlowDirection = FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Right,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(4, 0, 1, 0),
                Cursor = Cursors.Hand
            };
            devTxt.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenDeviceMenu(); };
            Grid.SetColumn(devTxt, 2);
            head.Children.Add(devTxt);

            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            waveCanvas = new Canvas
            {
                Width = 250,
                Height = 56,
                Background = Brushes.Transparent,
                ClipToBounds = true,
                Cursor = Cursors.SizeWE,
                FlowDirection = FlowDirection.LeftToRight
            };
            WireWaveInput();
            dock.Children.Add(waveCanvas);

            layers.Children.Add(dock);

            // Inner white glass edge bevel (exact inset 0 1px 0 rgba(255,255,255,.62) + side/bottom highlight)
            var bevelBrush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            bevelBrush.GradientStops.Add(new GradientStop(Color.FromArgb(158, 255, 255, 255), 0.0));
            bevelBrush.GradientStops.Add(new GradientStop(Color.FromArgb(66, 255, 255, 255), 0.35));
            bevelBrush.GradientStops.Add(new GradientStop(Color.FromArgb(52, 255, 255, 255), 1.0));
            bevelBrush.Freeze();
            glassBevel = new Border
            {
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1),
                BorderBrush = bevelBrush,
                Margin = new Thickness(1),
                IsHitTestVisible = false
            };
            layers.Children.Add(glassBevel);

            frameBorder = new Border
            {
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1.2),
                IsHitTestVisible = false
            };
            layers.Children.Add(frameBorder);

            card.Child = layers;
            outerGrid.Children.Add(card);

            RebuildBars();
            ApplySkin();
            cachedVol = Audio.GetPercent();
            cachedMuted = Audio.Muted;
            dispVol = cachedMuted ? 0 : cachedVol;
            SyncAudioNow();
            AnimateWave();

            // Demand-driven animation timer: runs ONLY during drag or volume transition -> 0.00% idle CPU!
            animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            animTimer.Tick += delegate
            {
                if (!IsVisible) { animTimer.Stop(); return; }
                AnimateWave();
                int target = cachedMuted ? 0 : cachedVol;
                if (!dragging && Math.Abs(dispVol - target) < 0.25)
                {
                    dispVol = target;
                    AnimateWave();
                    animTimer.Stop();
                }
            };
            IsVisibleChanged += delegate { if (IsVisible) SyncAudioAsync(); else animTimer.Stop(); };
            Closed += delegate { animTimer.Stop(); };
            WhileVisible(TimeSpan.FromMilliseconds(1800), SyncAudioAsync);
            return outerGrid;
        }

        protected override void OnGlobalFontScaleChanged()
        {
            if (card == null || outerGrid == null) return;
            double f = Math.Max(1.0, GlobalFontFactor);
            double newH = Math.Round(96.0 + (f - 1.0) * 18.0);
            if (Math.Abs(newH - dynamicHeight) > 0.5)
            {
                dynamicHeight = newH;
                outerGrid.Height = dynamicHeight;
                card.Height = dynamicHeight;
                ApplyScale();
                GadgetAssets.SetRoundClip(card, RadVal);
            }
        }

        void EnsureAnim()
        {
            if (animTimer != null && !animTimer.IsEnabled && IsVisible) animTimer.Start();
        }

        void WireWaveInput()
        {
            Action<MouseEventArgs> setFromMouse = delegate(MouseEventArgs e)
            {
                double w = waveCanvas.ActualWidth > 10 ? waveCanvas.ActualWidth : 250;
                Point p = e.GetPosition(waveCanvas);
                int step = Math.Max(1, StepVal);
                int raw = (int)Math.Round(Math.Max(0, Math.Min(1, p.X / w)) * 100);
                int pct = Math.Max(0, Math.Min(100, (int)Math.Round(raw / (double)step) * step));
                if (pct != cachedVol)
                {
                    if (TickSound && Math.Abs(pct - cachedVol) >= 4)
                    {
                        try { System.Media.SystemSounds.Beep.Play(); } catch { }
                    }
                    Audio.SetPercent(pct);
                    cachedVol = pct;
                    cachedMuted = false;
                    dispVol = pct;
                    SyncAudioNow();
                    AnimateWave();
                }
            };
            waveCanvas.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                dragging = true;
                waveCanvas.CaptureMouse();
                setFromMouse(e);
            };
            waveCanvas.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!dragging) return;
                e.Handled = true;
                setFromMouse(e);
            };
            waveCanvas.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!dragging) return;
                e.Handled = true;
                dragging = false;
                waveCanvas.ReleaseMouseCapture();
            };
        }

        void RebuildBars()
        {
            waveCanvas.Children.Clear();
            bars.Clear();

            // Exact WaveVolume.gadget/app.js:148-154 vertical 28px soft halo band
            thumbHalo = new Rectangle { Width = 28, Height = 53, IsHitTestVisible = false };
            Canvas.SetTop(thumbHalo, 2);
            waveCanvas.Children.Add(thumbHalo);

            // Exact WaveVolume.gadget/app.js:97-103 bar width & gap formula
            const double W = 250.0;
            int n = Math.Max(8, Math.Min(64, BarCount));
            barGap = n > 34 ? 1.6 : 2.4;
            barW = (W - 2.0 - barGap * (n - 1)) / n;
            if (barW < 1.2)
            {
                barW = 1.2;
                barGap = Math.Max(0.8, (W - 2.0 - barW * n) / (n - 1));
            }
            double rad = Math.Min(barW / 2.0, 2.4);

            for (int i = 0; i < n; i++)
            {
                var r = new Rectangle { Width = barW, Height = 9, RadiusX = rad, RadiusY = rad, IsHitTestVisible = false };
                Canvas.SetLeft(r, 1.0 + i * (barW + barGap));
                Canvas.SetTop(r, 24);
                waveCanvas.Children.Add(r);
                bars.Add(r);
            }
        }

        void ApplySkin()
        {
            string th = ThemeKey;
            var acc = CurrentAcc();
            Color c = GadgetAssets.Hex(acc.Hex);
            bool isLight = th == "light";
            bool isGlass = th == "glass";
            double op = GadgetAssets.OpacityFactor(Opts, 235);

            card.CornerRadius = new CornerRadius(RadVal);
            glassBevel.CornerRadius = new CornerRadius(Math.Max(0, RadVal - 1));
            frameBorder.CornerRadius = new CornerRadius(RadVal);
            GadgetAssets.SetRoundClip(card, RadVal);
            card.Opacity = 1.0;

            texImg.Visibility = th == "texture" ? Visibility.Visible : Visibility.Collapsed;
            texImg.Opacity = th == "texture" ? 0.78 : 0;
            glassGlaze.Visibility = isGlass ? Visibility.Visible : Visibility.Collapsed;
            glassBevel.Visibility = isGlass ? Visibility.Visible : Visibility.Collapsed;
            auroraBlue.Visibility = isGlass ? Visibility.Visible : Visibility.Collapsed;
            auroraPink.Visibility = isGlass ? Visibility.Visible : Visibility.Collapsed;
            sheenTop.Visibility = isGlass ? Visibility.Visible : Visibility.Collapsed;
            sheenBot.Visibility = isGlass ? Visibility.Visible : Visibility.Collapsed;
            headScrim.Visibility = Visibility.Visible;

            if (isGlass)
            {
                // Exact WaveVolume.gadget body.glass #card: translucent liquid glass (rgba 10,14,20 .52 -> .40)
                byte a1 = (byte)Math.Max(55, Math.Min(170, Math.Round(124 * op)));
                byte a2 = (byte)Math.Max(42, Math.Min(145, Math.Round(96 * op)));
                card.Background = GadgetAssets.Grad(Color.FromArgb(a1, 10, 14, 20), Color.FromArgb(a2, 10, 14, 20), 180);
                headScrim.Background = new LinearGradientBrush(Color.FromArgb(165, 4, 6, 10), Color.FromArgb(14, 4, 6, 10), 90);
            }
            else if (isLight)
            {
                byte al = (byte)Math.Max(140, Math.Min(255, Math.Round(248 * op)));
                card.Background = GadgetAssets.Grad(Color.FromArgb(al, 247, 244, 238), Color.FromArgb(al, 234, 229, 220), 180);
                headScrim.Background = new LinearGradientBrush(Color.FromArgb(158, 255, 255, 255), Color.FromArgb(40, 255, 255, 255), 90);
            }
            else if (th == "texture")
            {
                card.Background = new SolidColorBrush(Color.FromArgb(190, 16, 20, 28));
                headScrim.Background = new LinearGradientBrush(Color.FromArgb(170, 4, 6, 10), Color.FromArgb(15, 4, 6, 10), 90);
            }
            else
            {
                byte ad1 = (byte)Math.Max(120, Math.Min(245, Math.Round(237 * op)));
                byte ad2 = (byte)Math.Max(120, Math.Min(248, Math.Round(242 * op)));
                card.Background = GadgetAssets.Grad(Color.FromArgb(ad1, 30, 34, 44), Color.FromArgb(ad2, 15, 18, 25), 180);
                headScrim.Background = new LinearGradientBrush(Color.FromArgb(128, 6, 9, 14), Color.FromArgb(30, 6, 9, 14), 90);
            }

            // Exact WaveVolume.gadget/app.js:70 #wash opacity levels: [0, .10, .18, .28]
            byte washA = (byte)(WashVal == 0 ? 0 : WashVal == 1 ? 26 : WashVal == 2 ? 46 : 72);
            if (washA > 0)
            {
                washLayer.Background = new RadialGradientBrush(GadgetAssets.WithAlpha(c, washA), Color.FromArgb(0, c.R, c.G, c.B))
                {
                    Center = new Point(0.14, -0.12),
                    GradientOrigin = new Point(0.14, -0.12),
                    RadiusX = 0.85,
                    RadiusY = 0.90
                };
                washLayer2.Background = new RadialGradientBrush(GadgetAssets.WithAlpha(c, (byte)(washA * 0.80)), Color.FromArgb(0, c.R, c.G, c.B))
                {
                    Center = new Point(1.12, 1.18),
                    GradientOrigin = new Point(1.12, 1.18),
                    RadiusX = 0.78,
                    RadiusY = 0.84
                };
            }
            else
            {
                washLayer.Background = Brushes.Transparent;
                washLayer2.Background = Brushes.Transparent;
            }

            // Exact WaveVolume.gadget/app.css:89-100 & app.js:76 frameBorder:
            // Prismatic rainbow frame ONLY on glass theme when FrameVal > 0!
            if (isGlass && FrameVal > 0)
            {
                byte fa = FrameVal >= 3 ? (byte)242 : FrameVal == 2 ? (byte)215 : (byte)135;
                var prism = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                prism.GradientStops.Add(new GradientStop(Color.FromArgb(fa, 255, 90, 150), 0.00));
                prism.GradientStops.Add(new GradientStop(Color.FromArgb(fa, 255, 196, 90), 0.20));
                prism.GradientStops.Add(new GradientStop(Color.FromArgb(fa, 120, 255, 200), 0.44));
                prism.GradientStops.Add(new GradientStop(Color.FromArgb(fa, 90, 170, 255), 0.66));
                prism.GradientStops.Add(new GradientStop(Color.FromArgb(fa, 180, 120, 255), 0.86));
                prism.GradientStops.Add(new GradientStop(Color.FromArgb(fa, 255, 90, 150), 1.00));
                prism.Freeze();
                frameBorder.BorderThickness = new Thickness(FrameVal >= 3 ? 2.4 : FrameVal == 2 ? 1.6 : 1.2);
                frameBorder.BorderBrush = prism;
            }
            else if (isGlass)
            {
                frameBorder.BorderThickness = new Thickness(1.0);
                frameBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(77, 255, 255, 255));
            }
            else if (isLight)
            {
                frameBorder.BorderThickness = new Thickness(1.0);
                frameBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(41, 60, 50, 35));
            }
            else
            {
                frameBorder.BorderThickness = new Thickness(1.0);
                frameBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(th == "texture" ? (byte)41 : (byte)18, 255, 255, 255));
            }

            devTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#3d372c" : "#f2f7fb");
            pctTxt.Foreground = new SolidColorBrush(c);
            devTxt.Effect = isLight ? null : cachedTextShadow;
            pctTxt.Effect = isLight ? null : cachedTextShadow;

            // Exact WaveVolume.gadget/app.js:134-142 active bar gradient (rgb -> rgba .55) + dim/muted fills
            cachedActiveGrad = GadgetAssets.Grad(c, Color.FromArgb(140, c.R, c.G, c.B), 180);
            cachedInactiveBrush = isLight
                ? new SolidColorBrush(Color.FromArgb(76, 70, 62, 50))
                : new SolidColorBrush(Color.FromArgb(56, 255, 255, 255));
            cachedMutedBrush = isLight
                ? new SolidColorBrush(Color.FromArgb(72, 120, 60, 60))
                : new SolidColorBrush(Color.FromArgb(77, 224, 122, 122));

            var pkGlow = new DropShadowEffect { Color = c, BlurRadius = 9, ShadowDepth = 0, Opacity = 0.72 };
            pkGlow.Freeze();
            cachedPeakGlow = pkGlow;

            var haloGrad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            haloGrad.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 0.0));
            haloGrad.GradientStops.Add(new GradientStop(Color.FromArgb(68, c.R, c.G, c.B), 0.5));
            haloGrad.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1.0));
            haloGrad.Freeze();
            thumbHalo.Fill = haloGrad;

            UpdateMuteButtonVisual(cachedMuted);
            if (bars.Count > 0) AnimateWave();
        }

        void UpdateMuteButtonVisual(bool muted)
        {
            var acc = CurrentAcc();
            Color ca = GadgetAssets.Hex(acc.Hex);
            if (muted)
            {
                // Exact WaveVolume.gadget .mu-in:checked ~ .mu-face: solid crimson circle (#E5484D) + crisp white speaker + slash!
                Color red = GadgetAssets.Hex("#E5484D");
                muteBtn.Background = new SolidColorBrush(red);
                muteBtn.BorderBrush = new SolidColorBrush(Color.FromArgb(88, 255, 255, 255));
                spkPath.Fill = Brushes.White;
                w1Path.Visibility = Visibility.Collapsed;
                w2Path.Visibility = Visibility.Collapsed;
                slashPath.Visibility = Visibility.Visible;
                slashPath.Stroke = Brushes.White;
            }
            else
            {
                // Exact WaveVolume.gadget .mu-face: solid accent circle + crisp white speaker & waves!
                muteBtn.Background = new SolidColorBrush(ca);
                muteBtn.BorderBrush = new SolidColorBrush(Color.FromArgb(72, 255, 255, 255));
                spkPath.Fill = Brushes.White;
                w1Path.Stroke = Brushes.White;
                w2Path.Stroke = Brushes.White;
                w1Path.Visibility = Visibility.Visible;
                w2Path.Visibility = Visibility.Visible;
                slashPath.Visibility = Visibility.Collapsed;
            }
        }

        WaveSnap ReadWaveSnap()
        {
            var c = CoreAudio.GetOutputSnapshot(false);
            string full = c.DeviceName ?? "";
            int p = full.IndexOf(" (", StringComparison.Ordinal);
            string sh = String.IsNullOrEmpty(full) ? "موج صدا" : (p > 0 ? full.Substring(0, p).Trim() : full.Trim());
            return new WaveSnap
            {
                Vol = c.Available ? c.Volume : Audio.GetPercent(),
                Muted = c.Available ? c.Muted : Audio.Muted,
                ShortDev = sh,
                FullDev = String.IsNullOrEmpty(full) ? sh : full
            };
        }

        void SyncAudioAsync()
        {
            if (dragging) return;
            GadgetAssets.RunBgGate(bgGate, ReadWaveSnap, ApplyWaveSnap, Dispatcher);
        }

        void SyncAudioNow() { ApplyWaveSnap(ReadWaveSnap()); }
        void SyncAudio() { SyncAudioNow(); }

        void ApplyWaveSnap(WaveSnap s)
        {
            if (s == null) return;
            cachedVol = s.Vol;
            cachedMuted = s.Muted;
            if (devTxt.Text != s.ShortDev)
            {
                devTxt.Text = s.ShortDev;
                devTxt.ToolTip = s.FullDev;
            }
            if (s.Vol != lastVol || s.Muted != lastMuted)
            {
                lastVol = s.Vol;
                lastMuted = s.Muted;
                pctTxt.Text = s.Muted ? L10n.T("بی‌صدا", "Muted") : L10n.Num(s.Vol) + (L10n.IsEn ? "%" : "٪");
                UpdateMuteButtonVisual(s.Muted);
                EnsureAnim();
            }
        }

        public override void RefreshLocalization()
        {
            base.RefreshLocalization();
            lastVol = -1;
            if (pctTxt != null) pctTxt.Text = cachedMuted ? L10n.T("بی‌صدا", "Muted") : L10n.Num(cachedVol) + (L10n.IsEn ? "%" : "٪");
            if (muteBtn != null) muteBtn.ToolTip = L10n.T("بی‌صدا / باصدا", "Mute / Unmute");
        }

        void AnimateWave()
        {
            tickPhase += 0.055;
            int target = cachedMuted ? 0 : cachedVol;
            dispVol += (target - dispVol) * 0.34;
            double p = Math.Max(0, Math.Min(1, dispVol / 100.0));
            bool muted = cachedMuted;

            // Exact WaveVolume.gadget/app.js:101-154 bar heights & vertical halo
            const double TOP = 2.0, H0 = 53.0;
            int n = bars.Count;
            var activeGrad = cachedActiveGrad ?? GadgetAssets.HexBrush("#78c8ff");
            var inactiveBrush = cachedInactiveBrush ?? GadgetAssets.HexBrush("#ffffff", 56);
            var mutedBrush = cachedMutedBrush ?? GadgetAssets.HexBrush("#e07a7a", 77);

            double px = 1.0 + Math.Max(0, n - 1) * (barW + barGap) * p + barW / 2.0;
            Canvas.SetLeft(thumbHalo, px - 14.0);
            thumbHalo.Opacity = muted ? 0.35 : 1.0;

            for (int i = 0; i < n; i++)
            {
                double u = n <= 1 ? 1.0 : (double)i / (n - 1);
                double d = u - p;
                double env = Math.Exp(-(d * d) / 0.085);
                double bh = H0 * (0.17 + 0.83 * env);
                double rip = Math.Sin(tickPhase - u * 7.2) * H0 * 0.055 * Math.Exp(-Math.Abs(d) * 1.7);
                bh += (muted ? rip * 0.35 : rip);
                bh = Math.Max(3.0, Math.Min(H0, bh));

                Rectangle bar = bars[i];
                bar.Height = bh;
                Canvas.SetTop(bar, TOP + (H0 - bh) / 2.0);
                bool on = u <= p + 0.0001 && !muted;
                if (on)
                {
                    bar.Fill = activeGrad;
                    bar.Effect = Math.Abs(d) < 0.06 ? cachedPeakGlow : null;
                }
                else
                {
                    bar.Fill = muted ? mutedBrush : inactiveBrush;
                    bar.Effect = null;
                }
            }
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();

                var secTh = GadgetAssets.SettingsSection("تم");
                var wpTh = new WrapPanel();
                Action rTh = null;
                rTh = delegate
                {
                    wpTh.Children.Clear();
                    for (int i = 0; i < Themes.Length; i++)
                    {
                        string k = Themes[i];
                        wpTh.Children.Add(GadgetAssets.SettingsPill(ThemeNames[i], ThemeKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); rTh(); }));
                    }
                };
                rTh();
                secTh.Children.Add(wpTh);
                root.Children.Add(secTh);

                var secWash = GadgetAssets.SettingsSection("هالهٔ رنگی");
                var wpWash = new WrapPanel();
                string[] wNames = { "خاموش", "ملایم", "متوسط", "پررنگ" };
                Action rWash = null;
                rWash = delegate
                {
                    wpWash.Children.Clear();
                    for (int i = 0; i <= 3; i++)
                    {
                        int ci = i;
                        wpWash.Children.Add(GadgetAssets.SettingsPill(wNames[i], WashVal == ci, delegate { Opts["wash"] = ci.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); rWash(); }));
                    }
                };
                rWash();
                secWash.Children.Add(wpWash);
                root.Children.Add(secWash);

                var secAcc = GadgetAssets.SettingsSection("لهجه");
                var wpAcc = new WrapPanel();
                Action rAcc = null;
                rAcc = delegate
                {
                    wpAcc.Children.Clear();
                    foreach (var a in Accents)
                    {
                        var ca = a;
                        wpAcc.Children.Add(GadgetAssets.SettingsSwatch(ca.Hex, AccKey == ca.Key, delegate { Opts["acc"] = ca.Key; ScheduleSave(); ApplySkin(); rAcc(); }));
                    }
                };
                rAcc();
                secAcc.Children.Add(wpAcc);
                root.Children.Add(secAcc);

                var secFrame = GadgetAssets.SettingsSection("فریم دورِ کارت");
                var wpFrame = new WrapPanel();
                string[] fNames = { "خاموش", "نازک", "متوسط", "پررنگ" };
                Action rFrame = null;
                rFrame = delegate
                {
                    wpFrame.Children.Clear();
                    for (int i = 0; i <= 3; i++)
                    {
                        int ci = i;
                        wpFrame.Children.Add(GadgetAssets.SettingsPill(fNames[i], FrameVal == ci, delegate { Opts["frame"] = ci.ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); rFrame(); }));
                    }
                };
                rFrame();
                secFrame.Children.Add(wpFrame);
                root.Children.Add(secFrame);

                var secBars = GadgetAssets.SettingsSection("تعداد ستون‌ها");
                var wpBars = new WrapPanel();
                Action rBars = null;
                rBars = delegate
                {
                    wpBars.Children.Clear();
                    foreach (int bc in new[] { 14, 20, 26, 34, 44 })
                    {
                        int c = bc;
                        wpBars.Children.Add(GadgetAssets.SettingsPill(Persian.Digits(c), BarCount == c, delegate { Opts["bars"] = c.ToString(CultureInfo.InvariantCulture); ScheduleSave(); RebuildBars(); AnimateWave(); rBars(); }));
                    }
                };
                rBars();
                secBars.Children.Add(wpBars);
                root.Children.Add(secBars);

                var secStep = GadgetAssets.SettingsSection("گام تغییر صدا (٪)");
                var wpStep = new WrapPanel();
                Action rStep = null;
                rStep = delegate
                {
                    wpStep.Children.Clear();
                    foreach (int st in new[] { 1, 2, 5, 10 })
                    {
                        int cs = st;
                        wpStep.Children.Add(GadgetAssets.SettingsPill(Persian.Digits(cs) + "٪", StepVal == cs, delegate { Opts["step"] = cs.ToString(CultureInfo.InvariantCulture); ScheduleSave(); rStep(); }));
                    }
                };
                rStep();
                secStep.Children.Add(wpStep);
                root.Children.Add(secStep);

                root.Children.Add(GadgetAssets.SettingsToggle("صدای تیک هنگام کشیدن", TickSound, on => { Opts["tick"] = on ? "1" : "0"; ScheduleSave(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("گردی گوشه", 6, 22, RadVal, 1,
                    v => Persian.Digits((int)Math.Round(v)) + " px",
                    v => { Opts["rad"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 235, 60, 255), 5,
                    v => Persian.Digits((int)Math.Round(v / 2.55)) + "٪",
                    v => { Opts["opacity"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                return GadgetAssets.CreateSettingsWindow("تنظیمات موج صدا", 360, 580, root);
            });
        }
    }

    /// <summary>
    /// Exact native recreation of NiClip.gadget (136x296 default, resizable via cw/rows):
    /// 10 themes (5 dark + 5 light), 12 accents, top 3px accent stripe, IMAGE thumbnails + TEXT,
    /// hover pin/del edge buttons, 2-step arm-to-clear (never deletes pinned!).
    /// </summary>
    public sealed class ClipWidget : UtilityWidget
    {
        sealed class ThDef
        {
            public string Key, Name, Bg, Card, Ink, Muted, Border;
            public bool Light;
            public ThDef(string k, string n, string bg, string card, string ink, string muted, string bd, bool lt)
            { Key = k; Name = n; Bg = bg; Card = card; Ink = ink; Muted = muted; Border = bd; Light = lt; }
        }

        static readonly ThDef[] Themes = {
            new ThDef("dark", "تیره", "#141821", "#1e2433", "#f1f5f9", "#94a3b8", "#2d3548", false),
            new ThDef("midnight", "نیمه‌شب", "#0c111d", "#161d2e", "#f1f5f9", "#8ea0bd", "#253048", false),
            new ThDef("charcoal", "زغالی", "#18181b", "#242429", "#fafafa", "#a1a1aa", "#33333a", false),
            new ThDef("slate", "سربی", "#1e2532", "#293344", "#f8fafc", "#9fb0c8", "#3a465c", false),
            new ThDef("navy", "سرمه‌ای", "#0f1b2e", "#192944", "#eff6ff", "#93a9c8", "#273e63", false),
            new ThDef("cream", "کرم", "#f5efe2", "#fffdf7", "#231f18", "#746854", "#dfd5c0", true),
            new ThDef("paper", "کاغذی", "#f6f7f9", "#ffffff", "#181d25", "#64748b", "#dce2ec", true),
            new ThDef("mint", "نعنایی", "#eaf5f0", "#f8fdfb", "#132920", "#4b7163", "#c8e3d7", true),
            new ThDef("sky", "آسمانی", "#eaf3fb", "#f8fbff", "#132436", "#506c88", "#c8dcf0", true),
            new ThDef("rose", "گلی", "#f9eef1", "#fff9fa", "#2d161d", "#7d5561", "#ebd0d8", true)
        };

        static readonly string[] AccKeys = { "amber", "teal", "cyan", "sky", "indigo", "violet", "pink", "rose", "emerald", "lime", "orange", "slate" };
        static readonly string[] AccHex = { "#f59e0b", "#14b8a6", "#06b6d4", "#0ea5e9", "#6366f1", "#8b5cf6", "#ec4899", "#f43f5e", "#10b981", "#84cc16", "#f97316", "#64748b" };

        public override string Id { get { return "niclip"; } }
        public override string Title { get { return "کلیپ‌بورد"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(GadgetAssets.OptInt(Opts, "cw", 176, 130, 320), 296); } }
        protected override int DefaultRow { get { return 17; } }

        Border shell, topStripe;
        TextBlock titleTxt, countTxt, clearBtnTxt;
        Border clearBtn;
        StackPanel list;
        Action handler;
        bool clearArmed;
        DispatcherTimer armTimer;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string BgKey { get { return GadgetAssets.Opt(Opts, "bg", "dark"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "acc", "amber"); } }
        int CardW { get { return GadgetAssets.OptInt(Opts, "cw", 176, 136, 300); } }
        int HistLimit { get { return GadgetAssets.OptInt(Opts, "hist", 24, 6, 50); } }
        bool ShowImages { get { return GadgetAssets.Opt(Opts, "img", "1") != "0"; } }

        ThDef CurrentTheme()
        {
            string k = BgKey;
            foreach (var t in Themes) if (t.Key == k) return t;
            return Themes[0];
        }

        Color CurrentAccent()
        {
            int i = Array.IndexOf(AccKeys, AccKey);
            return GadgetAssets.Hex(i >= 0 ? AccHex[i] : AccHex[0]);
        }

        public ClipWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            ClipboardHub.Initialize(Store);
            shell = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), ClipToBounds = true };
            var dock = new DockPanel { LastChildFill = true };

            topStripe = new Border { Height = 3 };
            DockPanel.SetDock(topStripe, Dock.Top);
            dock.Children.Add(topStripe);

            var head = new DockPanel { Margin = new Thickness(9, 7, 9, 5) };
            clearBtn = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 2, 6, 2), Cursor = Cursors.Hand, ToolTip = "پاک کردن غیرسنجاق‌شده‌ها (دو بار کلیک)" };
            clearBtnTxt = new TextBlock { Text = "پاک", FontFamily = Theme.Font, FontSize = 10, FontWeight = FontWeights.SemiBold };
            clearBtn.Child = clearBtnTxt;
            clearBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (!clearArmed)
                {
                    clearArmed = true;
                    clearBtnTxt.Text = "مطمئن؟";
                    clearBtn.Background = GadgetAssets.HexBrush("#dc2626");
                    clearBtnTxt.Foreground = Brushes.White;
                    if (armTimer == null)
                    {
                        armTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
                        armTimer.Tick += delegate { armTimer.Stop(); clearArmed = false; ApplySkin(); };
                    }
                    armTimer.Stop();
                    armTimer.Start();
                }
                else
                {
                    clearArmed = false;
                    if (armTimer != null) armTimer.Stop();
                    ClipboardHub.Clear();
                    ApplySkin();
                }
            };
            DockPanel.SetDock(clearBtn, Dock.Right);
            head.Children.Add(clearBtn);

            countTxt = new TextBlock { FontFamily = Theme.Font, FontSize = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            DockPanel.SetDock(countTxt, Dock.Right);
            head.Children.Add(countTxt);

            titleTxt = new TextBlock { Text = "کلیپ‌بورد", FontFamily = Theme.Font, FontSize = 11.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            head.Children.Add(titleTxt);

            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            list = new StackPanel { Margin = new Thickness(7, 0, 7, 7) };
            var sv = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            dock.Children.Add(sv);
            shell.Child = dock;

            handler = delegate { Dispatcher.BeginInvoke(new Action(Render)); };
            ClipboardHub.Changed += handler;
            Closed += delegate { ClipboardHub.Changed -= handler; };
            ApplySkin();
            ClipboardHub.Poll();
            Render();
            WhileVisible(TimeSpan.FromMilliseconds(900), ClipboardHub.Poll);
            return shell;
        }

        void ApplySkin()
        {
            var th = CurrentTheme();
            Color acc = CurrentAccent();
            shell.Background = GadgetAssets.HexBrush(th.Bg);
            shell.BorderBrush = GadgetAssets.HexBrush(th.Border);
            GadgetAssets.SetRoundClip(shell, 12);
            shell.Opacity = GadgetAssets.OpacityFactor(Opts, 240);
            topStripe.Background = new SolidColorBrush(acc);
            titleTxt.Foreground = GadgetAssets.HexBrush(th.Ink);
            countTxt.Foreground = GadgetAssets.HexBrush(th.Muted);
            if (!clearArmed)
            {
                clearBtnTxt.Text = "پاک";
                clearBtn.Background = GadgetAssets.HexBrush(th.Card);
                clearBtnTxt.Foreground = GadgetAssets.HexBrush(th.Muted);
            }
        }

        void Render()
        {
            list.Children.Clear();
            var th = CurrentTheme();
            Color acc = CurrentAccent();
            var items = ClipboardHub.Snapshot(HistLimit, ShowImages);
            countTxt.Text = Persian.Digits(items.Count);

            if (items.Count == 0)
            {
                list.Children.Add(new TextBlock
                {
                    Text = "هنوز چیزی کپی نشده",
                    FontFamily = Theme.Font, FontSize = 10.5,
                    Foreground = GadgetAssets.HexBrush(th.Muted),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 24, 0, 0)
                });
                return;
            }

            foreach (ClipItem item in items)
            {
                ClipItem captured = item;
                var grid = new DockPanel();

                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var pin = new TextBlock
                {
                    Text = captured.Pinned ? "★" : "☆",
                    FontSize = 11.5, Cursor = Cursors.Hand,
                    Foreground = captured.Pinned ? new SolidColorBrush(acc) : GadgetAssets.HexBrush(th.Muted),
                    Margin = new Thickness(2, 0, 2, 0), ToolTip = "سنجاق"
                };
                pin.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ClipboardHub.TogglePin(captured.Key); };
                var del = new TextBlock
                {
                    Text = "×", FontSize = 12, Cursor = Cursors.Hand,
                    Foreground = GadgetAssets.HexBrush(th.Muted),
                    Margin = new Thickness(2, 0, 0, 0), ToolTip = "حذف"
                };
                del.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ClipboardHub.Remove(captured.Key); };
                btns.Children.Add(pin);
                btns.Children.Add(del);
                DockPanel.SetDock(btns, Dock.Right);
                grid.Children.Add(btns);

                if (captured.IsImage)
                {
                    var bmp = GadgetAssets.LoadFileSized(captured.ImagePath, 110);
                    var sp = new StackPanel();
                    if (bmp != null)
                    {
                        var img = new Image { Source = bmp, MaxHeight = 44, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.Linear);
                        sp.Children.Add(img);
                    }
                    sp.Children.Add(new TextBlock { Text = captured.Text ?? "تصویر", FontSize = 9.5, Foreground = GadgetAssets.HexBrush(th.Muted), FontFamily = Theme.Font });
                    grid.Children.Add(sp);
                }
                else
                {
                    grid.Children.Add(new TextBlock
                    {
                        Text = (captured.Text ?? "").Replace("\r", " ").Replace("\n", " "),
                        FontFamily = Theme.Font, FontSize = 10.5,
                        FontWeight = captured.Pinned ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = GadgetAssets.HexBrush(th.Ink),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        TextWrapping = TextWrapping.NoWrap,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }

                var card = new Border
                {
                    Background = GadgetAssets.HexBrush(th.Card),
                    BorderBrush = captured.Pinned ? new SolidColorBrush(acc) : GadgetAssets.HexBrush(th.Border),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(7, 5, 7, 5),
                    Margin = new Thickness(0, 0, 0, 4),
                    Cursor = Cursors.Hand,
                    ToolTip = captured.Text,
                    Child = grid
                };
                card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    ClipboardHub.CopyItem(captured);
                    card.BorderBrush = new SolidColorBrush(acc);
                };
                list.Children.Add(card);
            }
        }

        protected override void OpenSettingsCore()
        {
            GadgetAssets.ShowSettings(Id, delegate
            {
                var root = new StackPanel();
                var sBg = GadgetAssets.SettingsSection("پوسته (۱۰ تم)");
                var wpBg = new WrapPanel();
                Action rBg = null;
                rBg = delegate
                {
                    wpBg.Children.Clear();
                    foreach (var t in Themes)
                    {
                        var ct = t;
                        wpBg.Children.Add(GadgetAssets.SettingsPill(ct.Name, BgKey == ct.Key, delegate { Opts["bg"] = ct.Key; ScheduleSave(); ApplySkin(); Render(); rBg(); }));
                    }
                };
                rBg();
                sBg.Children.Add(wpBg);
                root.Children.Add(sBg);

                var sAcc = GadgetAssets.SettingsSection("رنگ لهجه");
                var wpAcc = new WrapPanel();
                Action rAcc = null;
                rAcc = delegate
                {
                    wpAcc.Children.Clear();
                    for (int i = 0; i < AccKeys.Length; i++)
                    {
                        string k = AccKeys[i];
                        wpAcc.Children.Add(GadgetAssets.SettingsSwatch(AccHex[i], AccKey == k, delegate { Opts["acc"] = k; ScheduleSave(); ApplySkin(); Render(); rAcc(); }));
                    }
                };
                rAcc();
                sAcc.Children.Add(wpAcc);
                root.Children.Add(sAcc);

                root.Children.Add(GadgetAssets.SettingsToggle("ثبت عکس‌های کلیپ‌بورد", ShowImages, on => { Opts["img"] = on ? "1" : "0"; ScheduleSave(); Render(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("عرض ویجت (پیکسل)", 136, 300, CardW, 4,
                    v => Persian.Digits((int)Math.Round(v)) + " px",
                    v => { Opts["cw"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplyScale(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("سقف تاریخچه", 6, 50, HistLimit, 2,
                    v => Persian.Digits((int)Math.Round(v)) + " مورد",
                    v => { Opts["hist"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); Render(); }));

                root.Children.Add(GadgetAssets.SettingsSlider("شفافیت", 60, 255, GadgetAssets.OptInt(Opts, "opacity", 240, 60, 255), 5,
                    v => Persian.Digits((int)Math.Round(v / 2.55)) + "٪",
                    v => { Opts["opacity"] = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); }));

                return GadgetAssets.CreateSettingsWindow("تنظیمات NiClip", 350, 500, root);
            });
        }
    }
}
