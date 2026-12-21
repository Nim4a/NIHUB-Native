using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NiHubNative
{
    /// <summary>
    /// Global bilingual Persian (fa, RTL) / English (en, LTR) localization helper.
    /// </summary>
    public static class L10n
    {
        public static string Lang = "fa";

        public static bool IsEn
        {
            get { return string.Equals(Lang, "en", StringComparison.OrdinalIgnoreCase); }
        }

        public static FlowDirection Flow
        {
            get { return IsEn ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; }
        }

        public static FontFamily UiFont
        {
            get { return IsEn ? new FontFamily("Segoe UI") : Theme.Font; }
        }

        public static string T(string fa, string en)
        {
            return IsEn ? en : fa;
        }

        public static string Num(int value)
        {
            return IsEn ? value.ToString(CultureInfo.InvariantCulture) : Persian.Digits(value);
        }

        public static string Num(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return IsEn ? text : Persian.Digits(text);
        }

        public static string WidgetTitle(string id, string fallbackFa)
        {
            if (!IsEn) return fallbackFa;
            switch (id ?? "")
            {
                case "dualcalendar": return "Dual Calendar";
                case "flipclock": return "Flip Clock";
                case "shamsi": return "Shamsi Calendar";
                case "customcalendar": return "Gregorian Calendar";
                case "analogclock": return "Analog Clock";
                case "cyberclock": return "Cyber Clock";
                case "clock": return "Digital Clock";
                case "calendar": return "Compact Calendar";
                case "monitor": return "System Monitor";
                case "All_CPU_Meter": return "All CPU Meter";
                case "topfive10": return "Top 5 Processes";
                case "Drives_Meter": return "Drives Meter";
                case "disks": return "Disk Space";
                case "network": return "Networks";
                case "ipinfo": return "IP & Country";
                case "wavevolume": return "Wave Volume";
                case "sounddeck": return "SoundDeck";
                case "audiooutput": return "Audio Output";
                case "flipclip": return "FlipClip";
                case "niclip": return "NiClip";
                case "retroclip": return "RetroClip";
                case "notes": return "Quick Notes";
                case "dock": return "Shortcut Dock";
                case "displayoff": return "Display Off";
                case "1480-monitoroff-gadgetsrevived-com": return "Monitor Off";
                case "1327-autoshutdown-gadgetsrevived-com": return "AutoShutdown";
                default: return fallbackFa;
            }
        }
    }
}
