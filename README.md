<div align="center">

# NIHUB Native

**میزبان بومی و سبکِ ویجت‌های دسکتاپ ویندوز — ۲۸ ویجت آماده، بدون WebView2، بدون Electron**

[![Release](https://img.shields.io/github/v/release/Nim4a/NIHUB-Native?style=flat-square)](https://github.com/Nim4a/NIHUB-Native/releases)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D6?style=flat-square)](#)
[![Built with](https://img.shields.io/badge/WPF-.NET%20Framework%204.x-512BD4?style=flat-square)](#)
[![License](https://img.shields.io/github/license/Nim4a/NIHUB-Native?style=flat-square)](LICENSE)

<img src="screenshots/manager.png" width="760" alt="NIHUB Native Control Center (Persian)">

</div>

---

## فارسی

**NIHUB Native** بازنویسی کامل و بومیِ [NiHUB](https://github.com/Nim4a/NiHUB) روی **WPF / .NET Framework** است — بدون نیاز به `WebView2 Runtime`، بدون پردازش‌های مرورگر، با مصرف حافظهٔ بسیار پایین (~۵۰ مگابایت در اجرای عادی) و اجرای آنی روی ویندوز ۱۰ و ۱۱.

### ویژگی‌ها

- **صفر وابستگی به WebView2 / Chromium**: تک‌پردازهٔ بومی ویندوز با `.NET` داخلی خودِ ویندوز و مصرف رم ناچیز.
- **۲۸ ویجت بومی آماده**: بازسازی دقیق ویجت‌های تقویم شمسی/میلادی، ساعت‌های کلاسیک و مدرن، مانیتورینگ سیستم، کنترل صدا، تاریخچهٔ کلیپ‌بورد، داک آیکن‌ها و ابزارهای کاربردی.
- **پنل مدیریت دوزبانه (فارسی RTL / انگلیسی LTR)**: جست‌وجو، دسته‌بندی، فعال/غیرفعال‌سازی، چیدمان خودکار، تم روشن و تیره، و **کنترل سراسری سایز فونت همهٔ ویجت‌ها (۷۵٪ تا ۱۶۰٪)** بدون بریدگی متن.
- **شفافیت واقعی گوشه‌های گرد**: پس‌زمینهٔ شفاف و شیشه‌ای بدون تغییر شفافیت متن‌ها.
- **سازگار با تنظیمات نسخهٔ قبلی**: در اولین اجرا می‌تواند تنظیمات `NiHUB` قبلی را به‌صورت فقط-خواندنی وارد کند.
- **آیکن سینی سیستم + اجرای خودکار اختیاری با ویندوز** (`--tray`).

### نصب

**روش پیشنهادی — نصب‌کننده (Installer):**

1. از صفحهٔ [Releases](https://github.com/Nim4a/NIHUB-Native/releases) فایل **`NIHUB-Native-Setup-1.1.0.exe`** را دانلود و اجرا کن.
2. به‌صورت پیش‌فرض در `%LOCALAPPDATA%\Programs\NIHUB Native` نصب می‌شود (بدون نیاز به دسترسی ادمین؛ مسیر نصب قابل تغییر است) و میان‌بر منوی شروع، دسکتاپ و گزینهٔ اجرای خودکار با ویندوز دارد.
3. نیاز به نصب هیچ پیش‌نیاز جانبی (مثل WebView2) نیست.
4. حذف نصب از طریق `uninst.exe` یا «برنامه‌ها و ویژگی‌ها» انجام می‌شود و تنظیماتت در پوشهٔ `data` به انتخاب خودت حفظ یا پاک می‌شوند.

**روش پرتابل (بدون نصب):**

1. فایل **`NIHUB-Native-Portable-1.1.0.zip`** را از [Releases](https://github.com/Nim4a/NIHUB-Native/releases) دانلود و استخراج کن.
2. فایل `NiHUB.Native.exe` را اجرا کن (تنظیمات در پوشهٔ `data` کنار برنامه ذخیره می‌شوند).

### ویجت‌های همراه (۲۸ ویجت)

| دسته | ویجت‌ها |
|---|---|
| **زمان و تقویم** | تقویم دوتایی (`Dual Calendar`)، تقویم شمسی، تقویم میلادی، تقویم فشرده، `Flip Clock`، `Cyber Clock`، ساعت آنالوگ، ساعت دیجیتال، ساعت براون (`Braun Clock`) |
| **سیستم و شبکه** | مانیتور سیستم (CPU / RAM / GPU / شبکه + نوار دمای سیستم)، `All CPU Meter`، `Drives Meter`، فضای دیسک، ۵ پروسهٔ پرمصرف (`Top 5`)، شبکه (`NetSwitch`)، توپولوژی شبکه (`NETWORK//TOPOLOGY`)، `IP & Country` |
| **صدا و کلیپ‌بورد** | `WaveVolume` (موج صوتی شیشه‌ای)، `SoundDeck`، تغییر خروجی صدا (`AudioOutput`)، `AudioSwitch`، `NiClip`، `FlipClip`، `RetroClip` |
| **ابزار و داک** | داک مغناطیسی (`MagneticDock`)، یادداشت چندصفحه‌ای (`Notes`)، `AutoShutdown`، خاموش‌کردن نمایشگر (`DisplayOff` / `MonitorOff`) |

### تصاویر

<div align="center">
<img src="screenshots/dualcalendar.png" width="230" alt="تقویم دوتایی">
<img src="screenshots/wavevolume.png" width="250" alt="WaveVolume">
<img src="screenshots/monitor.png" width="200" alt="مانیتور سیستم">
<img src="screenshots/flipclock.png" width="200" alt="Flip Clock">
<img src="screenshots/cyberclock.png" width="200" alt="Cyber Clock">
<img src="screenshots/analogclock.png" width="160" alt="ساعت آنالوگ">
<img src="screenshots/sounddeck.png" width="220" alt="SoundDeck">
<img src="screenshots/all-cpu-meter.png" width="190" alt="All CPU Meter">
<img src="screenshots/shamsi.png" width="165" alt="تقویم شمسی">
<img src="screenshots/customcalendar.png" width="175" alt="تقویم میلادی">
<img src="screenshots/notes.png" width="190" alt="یادداشت">
<img src="screenshots/autoshutdown.png" width="210" alt="AutoShutdown">
<img src="screenshots/retroclip.png" width="165" alt="RetroClip">
<img src="screenshots/niclip.png" width="175" alt="NiClip">
<img src="screenshots/displayoff.png" width="150" alt="DisplayOff">
<img src="screenshots/nettopology.png" width="260" alt="Network Topology">
</div>

### ساخت از سورس

روی ویندوز ۱۰/۱۱ بدون نیاز به Visual Studio (با `csc.exe` داخلی `.NET Framework 4.x`):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\verify.ps1
.\target\NiHUB.Native.exe
```

برای ساخت اینستالر NSIS و بستهٔ پرتابل (نیازمند NSIS):

```powershell
powershell -ExecutionPolicy Bypass -File .\installer\build-release.ps1 -Version 1.1.0
```

---

## English

**NIHUB Native** is a pure-native **WPF / .NET Framework** rewrite of [NiHUB](https://github.com/Nim4a/NiHUB) — **28 built-in desktop widgets** in a single lightweight process with **zero WebView2 / Chromium / Electron dependencies**, ~50 MB RAM footprint in normal use, and instant launch on Windows 10/11 (x64).

<div align="center">
<img src="screenshots/manager-en.png" width="760" alt="NIHUB Native Control Center (English)">
</div>

### Highlights

- **Zero WebView2 Runtime**: native WPF hardware-accelerated rendering using Windows' built-in .NET Framework 4.x.
- **28 Built-in Widgets**: Dual Shamsi/Gregorian Calendar, Glass WaveVolume, Split-Flap FlipClock, CyberClock, Analog Clock, System Monitor (CPU/RAM/GPU/Net), All CPU Meter, Drives Meter, Top 5 Processes, NetSwitch, IP Info, Network Topology (NETWORK//TOPOLOGY card), Braun Clock, SoundDeck, AudioOutput, AudioSwitch, NiClip, FlipClip, RetroClip, MagneticDock, Multi-page Notes, AutoShutdown, DisplayOff, and more.
- **Bilingual Control Center (Persian RTL & English LTR)**: light & dark themes, search, category filters, per-widget scale + **global widget font scaling (75%–160%)**, tray menu, and optional `--tray` Windows autostart.
- **Clean Installer & Portable Build**: per-user NSIS installer (`%LOCALAPPDATA%\Programs\NIHUB Native`, no UAC prompt) with clean uninstaller, plus a zero-install Portable ZIP.

### Download & Install

- **Installer (recommended):** download **`NIHUB-Native-Setup-1.1.0.exe`** from [Releases](https://github.com/Nim4a/NIHUB-Native/releases).
- **Portable:** download **`NIHUB-Native-Portable-1.1.0.zip`**, extract anywhere, and run `NiHUB.Native.exe`.

### Build from Source

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\verify.ps1
```

### License

MIT — see [LICENSE](LICENSE). Bundled third-party gadget art assets under `assets/gadgets/` keep their original authors' copyrights and licenses.
