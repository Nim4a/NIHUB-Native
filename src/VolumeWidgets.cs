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
        Window settingsWin;

        public override string Id { get { return detailed ? "sounddeck" : "audiooutput"; } }
        public override string Title { get { return detailed ? "SoundDeck" : "AudioOutput"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return detailed ? new Size(312, 108) : new Size(210, 104); } }
        protected override int DefaultRow { get { return detailed ? 15 : 14; } }

        string Folder { get { return detailed ? "SoundDeck.gadget" : "AudioOutput.gadget"; } }
        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", detailed ? "dark" : "dark"); } }
        string AccentKey { get { return GadgetAssets.Opt(Opts, "accent", "cyan"); } }
        int RadiusVal { get { return GadgetAssets.OptInt(Opts, "radius", 12, 0, 22); } }
        int StepVal { get { return GadgetAssets.OptInt(Opts, "step", 5, 1, 20); } }
        bool ShowMic { get { return GadgetAssets.Opt(Opts, "showMic", "1") != "0"; } }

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
            Refresh();
            WhileVisible(TimeSpan.FromMilliseconds(900), Refresh);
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
                {
                    bgImg.Clip = new RectangleGeometry(new Rect(0, 0, BaseSize.Width, BaseSize.Height), RadiusVal, RadiusVal);
                    fallbackBg.Background = GadgetAssets.HexBrush("#14171e", 235);
                }
                else bgImg.Clip = null;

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
                if (aoTh == "grain")
                    bgImg.Clip = new RectangleGeometry(new Rect(0, 0, BaseSize.Width, BaseSize.Height), RadiusVal, RadiusVal);
                else bgImg.Clip = null;

                string iconTh = isLight ? "light" : "dark";
                spkImg.Source = GadgetAssets.Load(Folder, "images/spk_" + iconTh + ".png") ?? GadgetAssets.Load(Folder, "images/spk_dark.png");
                int ai = Math.Max(0, Array.IndexOf(SdAccents, acc));
                fillClip.Background = GadgetAssets.HexBrush(SdAccentHex[ai]);
            }

            devNameTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#f1f5f9");
            devSubTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#475569" : "#94a3b8");
            volTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#f1f5f9");
            rootCanvas.Opacity = GadgetAssets.OpacityFactor(Opts, 255);
        }

        void Refresh()
        {
            int pct = Audio.GetPercent();
            bool muted = Audio.Muted;
            string acc = AccentKey;
            if (Array.IndexOf(SdAccents, acc) < 0) acc = "cyan";

            devNameTxt.Text = Audio.ShortDeviceName();
            devSubTxt.Text = Audio.DeviceSubName();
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
                    bool hasMic = CoreAudio.HasMic();
                    bool mm = hasMic && CoreAudio.GetMicMute();
                    micImg.Opacity = hasMic ? 1.0 : 0.35;
                    micImg.Source = GadgetAssets.Load(Folder, mm ? "images/micmute.png" : "images/a_mic_" + acc + ".png")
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

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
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
                    wpTh.Children.Add(GadgetAssets.SettingsPill(thNames[i], ThemeKey == k, delegate { Opts["theme"] = k; ScheduleSave(); ApplySkin(); Refresh(); rebuildTh(); }));
                }
            };
            rebuildTh();
            secTh.Children.Add(wpTh);
            root.Children.Add(secTh);

            var secAcc = GadgetAssets.SettingsSection("رنگ لهجه");
            var wpAcc = new WrapPanel();
            Action rebuildAcc = null;
            rebuildAcc = delegate
            {
                wpAcc.Children.Clear();
                for (int i = 0; i < SdAccents.Length; i++)
                {
                    string k = SdAccents[i];
                    bool sel = AccentKey == k;
                    var b = new Button
                    {
                        Width = 26, Height = 26, Margin = new Thickness(0, 0, 6, 6),
                        Background = GadgetAssets.HexBrush(SdAccentHex[i]),
                        BorderBrush = sel ? Brushes.White : GadgetAssets.HexBrush("#ffffff", 70),
                        BorderThickness = new Thickness(sel ? 2.5 : 1),
                        Cursor = Cursors.Hand, ToolTip = k
                    };
                    b.Click += delegate { Opts["accent"] = k; ScheduleSave(); ApplySkin(); Refresh(); rebuildAcc(); };
                    wpAcc.Children.Add(b);
                }
            };
            rebuildAcc();
            secAcc.Children.Add(wpAcc);
            root.Children.Add(secAcc);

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

            if (detailed)
            {
                var cbMic = new CheckBox { Content = "نمایش دکمه میکروفون", IsChecked = ShowMic, Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 10) };
                cbMic.Click += delegate { Opts["showMic"] = cbMic.IsChecked == true ? "1" : "0"; ScheduleSave(); ApplySkin(); Refresh(); };
                root.Children.Add(cbMic);
            }

            var secOp = GadgetAssets.SettingsSection("شفافیت");
            var opSl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 255, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            opSl.ValueChanged += delegate { Opts["opacity"] = ((int)opSl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            secOp.Children.Add(opSl);
            root.Children.Add(secOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات " + Title, 320, 380, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }

    /// <summary>
    /// Exact native recreation of WaveVolume.gadget (268x96):
    /// - Themes: dark, glass (liquid glass sheen + radial accent wash + prismatic border), light, texture (real texture2.png!)
    /// - Header: real Windows audio device short name, 23x23 animated circular mute button (turns RED #e5484d with diagonal slash when muted!), bold %
    /// - Canvas: exact WaveVolume Gaussian bell equalizer bars (14..44 bars) with smooth ripple, click/drag + scroll wheel + 12 accents!
    /// </summary>
    public sealed class WaveWidget : UtilityWidget
    {
        sealed class AccDef
        {
            public string Key, Name, A, B;
            public AccDef(string k, string n, string a, string b) { Key = k; Name = n; A = a; B = b; }
        }

        static readonly AccDef[] Accents = {
            new AccDef("teal", "سبزآبی", "#14b8a6", "#5eead4"),
            new AccDef("cyan", "فیروزه‌ای", "#06b6d4", "#67e8f9"),
            new AccDef("blue", "آبی", "#3b82f6", "#93c5fd"),
            new AccDef("sky", "آبی آسمانی", "#0ea5e9", "#7dd3fc"),
            new AccDef("indigo", "نیلی", "#6366f1", "#a5b4fc"),
            new AccDef("violet", "بنفش", "#8b5cf6", "#c4b5fd"),
            new AccDef("pink", "صورتی", "#ec4899", "#f9a8d4"),
            new AccDef("rose", "رز", "#f43f5e", "#fda4af"),
            new AccDef("amber", "کهربایی", "#f59e0b", "#fcd34d"),
            new AccDef("gold", "طلایی", "#eab308", "#fde047"),
            new AccDef("emerald", "زمردی", "#10b981", "#6ee7b7"),
            new AccDef("mint", "نعنایی", "#22c55e", "#86efac")
        };

        static readonly string[] Themes = { "dark", "glass", "light", "texture" };
        static readonly string[] ThemeNames = { "تیره", "شیشه‌ای", "روشن", "بافت‌دار" };

        public override string Id { get { return "wavevolume"; } }
        public override string Title { get { return "موج صدا"; } }
        public override string Category { get { return "tools"; } }
        public override bool HasSettings { get { return true; } }
        protected override bool OwnSurface { get { return true; } }
        protected override Size BaseSize { get { return new Size(268, 96); } }
        protected override int DefaultRow { get { return 16; } }

        Border card, frameBorder, washLayer, sheenLayer, headScrim, muteBtn;
        Image texImg;
        TextBlock devTxt, pctTxt;
        System.Windows.Shapes.Path spkPath, w1Path, w2Path, slashPath;
        Canvas waveCanvas;
        readonly List<Rectangle> bars = new List<Rectangle>();
        Ellipse thumbGlow;
        double dispVol = 50;
        double tickPhase;
        bool dragging;
        int lastVol = -1;
        bool lastMuted;
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string ThemeKey { get { return GadgetAssets.Opt(Opts, "theme", "glass"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "acc", "sky"); } }
        int BarCount { get { return GadgetAssets.OptInt(Opts, "bars", 34, 14, 44); } }
        int RadVal { get { return GadgetAssets.OptInt(Opts, "rad", 12, 6, 22); } }
        int WashVal { get { return GadgetAssets.OptInt(Opts, "wash", 3, 0, 3); } }
        int FrameVal { get { return GadgetAssets.OptInt(Opts, "frame", 1, 0, 3); } }
        int StepVal { get { return GadgetAssets.OptInt(Opts, "step", 5, 1, 20); } }

        AccDef CurrentAcc()
        {
            string k = AccKey;
            foreach (var a in Accents) if (a.Key == k) return a;
            return Accents[3]; // sky
        }

        public WaveWidget(NativeStore store) : base(store)
        {
            PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                Audio.SetPercent(Audio.GetPercent() + (e.Delta > 0 ? StepVal : -StepVal));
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
            var outer = new Grid { Width = 268, Height = 96, FlowDirection = FlowDirection.RightToLeft };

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
                Stretch = Stretch.UniformToFill,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            layers.Children.Add(texImg);

            // Accent color wash layer (for glass/dark/light)
            washLayer = new Border { IsHitTestVisible = false };
            layers.Children.Add(washLayer);

            // Top glass sheen highlight
            sheenLayer = new Border
            {
                IsHitTestVisible = false,
                Background = new LinearGradientBrush(
                    Color.FromArgb(72, 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255),
                    new Point(0.5, 0), new Point(0.5, 0.45))
            };
            layers.Children.Add(sheenLayer);

            // Header scrim for crisp contrast on glass
            headScrim = new Border
            {
                Height = 32,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
                Background = new LinearGradientBrush(
                    Color.FromArgb(148, 4, 8, 16),
                    Color.FromArgb(0, 4, 8, 16), 90)
            };
            layers.Children.Add(headScrim);

            // Content: Header (device name + 23x23 mute button + %) + Wave Canvas
            var dock = new DockPanel { LastChildFill = true, Margin = new Thickness(12, 7, 12, 7) };

            var head = new DockPanel { Height = 24, Margin = new Thickness(0, 0, 0, 2) };

            // Right-to-Left: Dock.Left is visual RIGHT (device name), Dock.Right is visual LEFT (mute + pct)
            var rightGroup = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                FlowDirection = FlowDirection.LeftToRight
            };

            // 23x23 circular mute button right next to percentage (exact learn-taste #183/#184!)
            muteBtn = new Border
            {
                Width = 23, Height = 23,
                CornerRadius = new CornerRadius(11.5),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 6, 0),
                ToolTip = "بی‌صدا / وصل صدا"
            };
            var iconCanvas = new Canvas { Width = 15, Height = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            spkPath = new System.Windows.Shapes.Path { Data = Geometry.Parse("M2,5.5 L4.8,5.5 L8.2,2.8 L8.2,12.2 L4.8,9.5 L2,9.5 Z") };
            w1Path = new System.Windows.Shapes.Path { Data = Geometry.Parse("M10,5.2 Q11.8,7.5 10,9.8"), StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            w2Path = new System.Windows.Shapes.Path { Data = Geometry.Parse("M11.7,3.4 Q14.4,7.5 11.7,11.6"), StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            slashPath = new System.Windows.Shapes.Path { Data = Geometry.Parse("M2.2,2.2 L12.8,12.8"), StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Visibility = Visibility.Collapsed };
            iconCanvas.Children.Add(spkPath);
            iconCanvas.Children.Add(w1Path);
            iconCanvas.Children.Add(w2Path);
            iconCanvas.Children.Add(slashPath);
            muteBtn.Child = iconCanvas;
            muteBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            muteBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Audio.ToggleMute(); SyncAudio(); };
            rightGroup.Children.Add(muteBtn);

            pctTxt = new TextBlock
            {
                FontFamily = Theme.Font,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 36,
                TextAlignment = TextAlignment.Right
            };
            rightGroup.Children.Add(pctTxt);
            DockPanel.SetDock(rightGroup, Dock.Right);
            head.Children.Add(rightGroup);

            devTxt = new TextBlock
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                FlowDirection = FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(6, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            devTxt.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenDeviceMenu(); };
            head.Children.Add(devTxt);

            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            waveCanvas = new Canvas
            {
                Height = 54,
                Background = Brushes.Transparent,
                ClipToBounds = true,
                Cursor = Cursors.Hand,
                FlowDirection = FlowDirection.LeftToRight
            };
            WireWaveInput();
            dock.Children.Add(waveCanvas);

            layers.Children.Add(dock);

            frameBorder = new Border
            {
                CornerRadius = new CornerRadius(RadVal),
                BorderThickness = new Thickness(1.2),
                IsHitTestVisible = false
            };
            layers.Children.Add(frameBorder);

            card.Child = layers;
            outer.Children.Add(card);

            RebuildBars();
            ApplySkin();
            dispVol = Audio.GetPercent();
            SyncAudio();

            var anim = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
            anim.Tick += delegate { if (IsVisible) AnimateWave(); };
            IsVisibleChanged += delegate { if (IsVisible) { SyncAudio(); anim.Start(); } else anim.Stop(); };
            Closed += delegate { anim.Stop(); };
            anim.Start();
            WhileVisible(TimeSpan.FromMilliseconds(850), SyncAudio);
            return outer;
        }

        void WireWaveInput()
        {
            Action<MouseEventArgs> setFromMouse = delegate(MouseEventArgs e)
            {
                double w = waveCanvas.ActualWidth > 10 ? waveCanvas.ActualWidth : 244;
                Point p = e.GetPosition(waveCanvas);
                int pct = (int)Math.Round(Math.Max(0, Math.Min(1, p.X / w)) * 100);
                Audio.SetPercent(pct);
                dispVol = pct;
                SyncAudio();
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
            thumbGlow = new Ellipse { Width = 36, Height = 36, IsHitTestVisible = false, Opacity = 0.25 };
            waveCanvas.Children.Add(thumbGlow);

            int n = BarCount;
            double w = 244;
            double step = w / n;
            double bw = Math.Max(2.2, Math.Min(6.5, step * 0.56));
            for (int i = 0; i < n; i++)
            {
                var r = new Rectangle { Width = bw, Height = 8, RadiusX = bw / 2, RadiusY = bw / 2, IsHitTestVisible = false };
                Canvas.SetLeft(r, i * step + (step - bw) / 2);
                Canvas.SetTop(r, 23);
                waveCanvas.Children.Add(r);
                bars.Add(r);
            }
        }

        void ApplySkin()
        {
            string th = ThemeKey;
            var acc = CurrentAcc();
            Color ca = GadgetAssets.Hex(acc.A);
            Color cb = GadgetAssets.Hex(acc.B);
            bool isLight = th == "light";
            double op = GadgetAssets.OpacityFactor(Opts, 235);

            card.CornerRadius = new CornerRadius(RadVal);
            frameBorder.CornerRadius = new CornerRadius(RadVal);
            card.Opacity = op;

            texImg.Visibility = th == "texture" ? Visibility.Visible : Visibility.Collapsed;
            sheenLayer.Visibility = (th == "glass" || th == "dark") ? Visibility.Visible : Visibility.Collapsed;
            headScrim.Visibility = th == "glass" ? Visibility.Visible : Visibility.Collapsed;

            if (th == "glass")
            {
                card.Background = GadgetAssets.Grad(Color.FromArgb(142, 22, 30, 44), Color.FromArgb(118, 12, 18, 28), 165);
            }
            else if (th == "light")
            {
                card.Background = GadgetAssets.Grad(GadgetAssets.Hex("#f7f4ee"), GadgetAssets.Hex("#eae5dc"), 165);
            }
            else if (th == "texture")
            {
                card.Background = GadgetAssets.HexBrush("#161922");
            }
            else
            {
                card.Background = GadgetAssets.Grad(GadgetAssets.Hex("#181f2c"), GadgetAssets.Hex("#0d121b"), 165);
            }

            // Color wash intensity (0..3)
            byte washA = (byte)(WashVal == 0 ? 0 : WashVal == 1 ? 30 : WashVal == 2 ? 56 : 86);
            if (washA > 0)
            {
                var rg = new RadialGradientBrush(GadgetAssets.WithAlpha(ca, washA), Color.FromArgb(0, ca.R, ca.G, ca.B))
                {
                    Center = new Point(0.28, 0.78),
                    GradientOrigin = new Point(0.28, 0.78),
                    RadiusX = 0.85,
                    RadiusY = 0.95
                };
                washLayer.Background = rg;
            }
            else washLayer.Background = Brushes.Transparent;

            // Frame style (0=none, 1=subtle, 2=accent glow, 3=prismatic glass)
            if (FrameVal == 0)
                frameBorder.BorderBrush = Brushes.Transparent;
            else if (FrameVal == 1)
                frameBorder.BorderBrush = isLight ? GadgetAssets.HexBrush("#0f172a", 30) : GadgetAssets.HexBrush("#ffffff", 48);
            else if (FrameVal == 2)
                frameBorder.BorderBrush = new SolidColorBrush(GadgetAssets.WithAlpha(cb, 150));
            else
                frameBorder.BorderBrush = GadgetAssets.Grad(GadgetAssets.WithAlpha(cb, 190), Color.FromArgb(140, 255, 255, 255), 135);

            var textBrush = GadgetAssets.HexBrush(isLight ? "#101828" : "#f8fafc");
            devTxt.Foreground = GadgetAssets.HexBrush(isLight ? "#334155" : "#e2e8f0");
            pctTxt.Foreground = textBrush;
            if (!isLight)
            {
                var sh = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 1, Opacity = 0.7, Color = Colors.Black };
                devTxt.Effect = sh;
                pctTxt.Effect = sh;
            }
            else
            {
                devTxt.Effect = null;
                pctTxt.Effect = null;
            }

            thumbGlow.Fill = new RadialGradientBrush(GadgetAssets.WithAlpha(cb, 180), Color.FromArgb(0, ca.R, ca.G, ca.B));
            UpdateMuteButtonVisual(Audio.Muted);
        }

        void UpdateMuteButtonVisual(bool muted)
        {
            var acc = CurrentAcc();
            Color ca = GadgetAssets.Hex(acc.A);
            Color cb = GadgetAssets.Hex(acc.B);
            if (muted)
            {
                Color red = GadgetAssets.Hex("#e5484d");
                muteBtn.Background = new SolidColorBrush(Color.FromArgb(56, red.R, red.G, red.B));
                muteBtn.BorderBrush = new SolidColorBrush(red);
                spkPath.Fill = new SolidColorBrush(red);
                w1Path.Visibility = Visibility.Collapsed;
                w2Path.Visibility = Visibility.Collapsed;
                slashPath.Visibility = Visibility.Visible;
                slashPath.Stroke = new SolidColorBrush(red);
            }
            else
            {
                muteBtn.Background = new SolidColorBrush(Color.FromArgb(40, ca.R, ca.G, ca.B));
                muteBtn.BorderBrush = new SolidColorBrush(Color.FromArgb(150, cb.R, cb.G, cb.B));
                var fg = ThemeKey == "light" ? new SolidColorBrush(ca) : new SolidColorBrush(cb);
                spkPath.Fill = fg;
                w1Path.Stroke = fg;
                w2Path.Stroke = fg;
                w1Path.Visibility = Visibility.Visible;
                w2Path.Visibility = Visibility.Visible;
                slashPath.Visibility = Visibility.Collapsed;
            }
        }

        void SyncAudio()
        {
            int vol = Audio.GetPercent();
            bool muted = Audio.Muted;
            string shortDev = Audio.ShortDeviceName();
            string fullDev = CoreAudio.Available() ? CoreAudio.GetDefaultOutputName() : shortDev;
            devTxt.Text = shortDev;
            devTxt.ToolTip = fullDev;
            if (vol != lastVol || muted != lastMuted)
            {
                lastVol = vol;
                lastMuted = muted;
                pctTxt.Text = muted ? "بی‌صدا" : Persian.Digits(vol) + "٪";
                UpdateMuteButtonVisual(muted);
            }
        }

        void AnimateWave()
        {
            tickPhase += 0.075;
            int target = Audio.Muted ? 0 : Audio.GetPercent();
            dispVol += (target - dispVol) * 0.25;
            double v = Math.Max(0, Math.Min(1, dispVol / 100.0));
            bool muted = Audio.Muted;
            bool isLight = ThemeKey == "light";
            var acc = CurrentAcc();
            Color ca = GadgetAssets.Hex(acc.A);
            Color cb = GadgetAssets.Hex(acc.B);
            float peak = (!muted && CoreAudio.Available()) ? CoreAudio.GetPeak() : 0f;

            double H = 54, mid = H / 2.0, maxH = H * 0.84;
            int n = bars.Count;
            var activeGrad = GadgetAssets.Grad(cb, ca, 180);
            var inactiveBrush = GadgetAssets.HexBrush(isLight ? "#0f172a" : "#ffffff", (byte)(isLight ? 42 : 44));
            var mutedBrush = GadgetAssets.HexBrush("#e5484d", 90);

            Canvas.SetLeft(thumbGlow, v * 244 - 18);
            Canvas.SetTop(thumbGlow, mid - 18);
            thumbGlow.Opacity = muted ? 0 : 0.34;

            for (int i = 0; i < n; i++)
            {
                double u = n > 1 ? (double)i / (n - 1) : 0;
                double d = Math.Abs(u - v);
                // Exact WaveVolume app.js Gaussian peak around volume thumb + gentle ambient ripple
                double bell = Math.Exp(-(d * d) / 0.055);
                double ripple = 0.5 + 0.5 * Math.Sin(tickPhase - u * 7.2);
                double baseH = 0.16 + 0.12 * ripple + peak * 0.32 * (0.4 + 0.6 * ripple);
                double hNorm = muted ? 0.14 : Math.Min(1.0, baseH + bell * (0.62 + 0.14 * Math.Sin(tickPhase * 1.4)) * (0.28 + 0.72 * v));
                double bh = Math.Max(4.0, hNorm * maxH);
                Rectangle bar = bars[i];
                bar.Height = bh;
                Canvas.SetTop(bar, mid - bh / 2.0);
                if (muted) bar.Fill = mutedBrush;
                else if (u <= v + 0.015) bar.Fill = activeGrad;
                else bar.Fill = inactiveBrush;
            }
        }

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();

            var secTh = GadgetAssets.SettingsSection("پوسته");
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

            var secAcc = GadgetAssets.SettingsSection("رنگ موج");
            var wpAcc = new WrapPanel();
            Action rAcc = null;
            rAcc = delegate
            {
                wpAcc.Children.Clear();
                foreach (var a in Accents)
                {
                    var ca = a;
                    bool sel = AccKey == ca.Key;
                    var b = new Button
                    {
                        Width = 26, Height = 26, Margin = new Thickness(0, 0, 6, 6),
                        Background = GadgetAssets.Grad(GadgetAssets.Hex(ca.A), GadgetAssets.Hex(ca.B), 135),
                        BorderBrush = sel ? Brushes.White : GadgetAssets.HexBrush("#ffffff", 70),
                        BorderThickness = new Thickness(sel ? 2.5 : 1),
                        Cursor = Cursors.Hand, ToolTip = ca.Name
                    };
                    b.Click += delegate { Opts["acc"] = ca.Key; ScheduleSave(); ApplySkin(); rAcc(); };
                    wpAcc.Children.Add(b);
                }
            };
            rAcc();
            secAcc.Children.Add(wpAcc);
            root.Children.Add(secAcc);

            var secWash = GadgetAssets.SettingsSection("ته‌رنگ شیشه (Wash)");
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

            var secFrame = GadgetAssets.SettingsSection("قاب دور کارت");
            var wpFrame = new WrapPanel();
            string[] fNames = { "بدون قاب", "ظریف", "درخشش لهجه", "شیشه منشوری" };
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

            var secBars = GadgetAssets.SettingsSection("تعداد ستون‌های موج");
            var wpBars = new WrapPanel();
            Action rBars = null;
            rBars = delegate
            {
                wpBars.Children.Clear();
                foreach (int bc in new[] { 14, 20, 26, 34, 44 })
                {
                    int c = bc;
                    wpBars.Children.Add(GadgetAssets.SettingsPill(Persian.Digits(c), BarCount == c, delegate { Opts["bars"] = c.ToString(CultureInfo.InvariantCulture); ScheduleSave(); RebuildBars(); rBars(); }));
                }
            };
            rBars();
            secBars.Children.Add(wpBars);
            root.Children.Add(secBars);

            var secRad = GadgetAssets.SettingsSection("گردی گوشه و شفافیت");
            var radSl = new Slider { Minimum = 6, Maximum = 22, Value = RadVal, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 6) };
            radSl.ValueChanged += delegate { Opts["rad"] = ((int)radSl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            var opSl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 235, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            opSl.ValueChanged += delegate { Opts["opacity"] = ((int)opSl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            secRad.Children.Add(radSl);
            secRad.Children.Add(opSl);
            root.Children.Add(secRad);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات موج صدا", 340, 470, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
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
        Window settingsWin;

        Dictionary<string, string> Opts { get { return Store.Data.OptionsFor(Id); } }
        string BgKey { get { return GadgetAssets.Opt(Opts, "bg", "dark"); } }
        string AccKey { get { return GadgetAssets.Opt(Opts, "acc", "amber"); } }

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
            ClipItem[] items = ClipboardHub.SnapshotItems();
            countTxt.Text = Persian.Digits(items.Length);

            if (items.Length == 0)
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
                    var bmp = GadgetAssets.LoadPath(captured.ImagePath);
                    var sp = new StackPanel();
                    if (bmp != null)
                    {
                        var img = new Image { Source = bmp, MaxHeight = 44, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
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

        public override void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible) { settingsWin.Activate(); return; }
            var root = new StackPanel();
            var sBg = GadgetAssets.SettingsSection("پوسته");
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
                    bool sel = AccKey == k;
                    var b = new Button
                    {
                        Width = 26, Height = 26, Margin = new Thickness(0, 0, 6, 6),
                        Background = GadgetAssets.HexBrush(AccHex[i]),
                        BorderBrush = sel ? Brushes.White : GadgetAssets.HexBrush("#ffffff", 70),
                        BorderThickness = new Thickness(sel ? 2.5 : 1), Cursor = Cursors.Hand
                    };
                    b.Click += delegate { Opts["acc"] = k; ScheduleSave(); ApplySkin(); Render(); rAcc(); };
                    wpAcc.Children.Add(b);
                }
            };
            rAcc();
            sAcc.Children.Add(wpAcc);
            root.Children.Add(sAcc);

            var sOp = GadgetAssets.SettingsSection("شفافیت");
            var sl = new Slider { Minimum = 60, Maximum = 255, Value = GadgetAssets.OptInt(Opts, "opacity", 240, 60, 255), FlowDirection = FlowDirection.LeftToRight };
            sl.ValueChanged += delegate { Opts["opacity"] = ((int)sl.Value).ToString(CultureInfo.InvariantCulture); ScheduleSave(); ApplySkin(); };
            sOp.Children.Add(sl);
            root.Children.Add(sOp);

            settingsWin = GadgetAssets.CreateSettingsWindow("تنظیمات NiClip", 330, 380, root);
            settingsWin.Closed += delegate { settingsWin = null; };
            settingsWin.Show();
        }
    }
}
