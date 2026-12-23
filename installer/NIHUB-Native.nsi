; NIHUB Native — Windows Installer (NSIS)
; Build: powershell -ExecutionPolicy Bypass -File installer\build-release.ps1
; Output: installer\out\NIHUB-Native-Setup-<version>.exe

Unicode true
SetCompressor /SOLID lzma

!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"
!include "WinVer.nsh"
!include "x64.nsh"

!define APP_NAME    "NIHUB Native"
!define APP_PUB     "Nim4a"
!define APP_URL     "https://github.com/Nim4a/NIHUB-Native"
!define APP_EXE     "NiHUB.Native.exe"
!define UNINST_KEY  "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_NAME}"
!define APP_REG_KEY "Software\${APP_NAME}"

!ifndef VERSION
  !define VERSION "1.1.1"
!endif
!ifndef STAGE
  !define STAGE "${__FILEDIR__}\stage"
!endif
!ifndef OUTDIR
  !define OUTDIR "${__FILEDIR__}\out"
!endif

Name "${APP_NAME} ${VERSION}"
OutFile "${OUTDIR}\NIHUB-Native-Setup-${VERSION}.exe"
BrandingText "${APP_NAME} — Native Desktop Widgets for Windows"

; Per-user install: no UAC prompt, writable install folder by default
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\${APP_NAME}"
InstallDirRegKey HKCU "${APP_REG_KEY}" "InstallDir"

VIProductVersion "1.1.1.0"
VIAddVersionKey "ProductName"     "${APP_NAME}"
VIAddVersionKey "FileDescription" "NIHUB Native Setup"
VIAddVersionKey "CompanyName"     "${APP_PUB}"
VIAddVersionKey "FileVersion"     "${VERSION}"
VIAddVersionKey "ProductVersion"  "${VERSION}"
VIAddVersionKey "LegalCopyright"  "MIT License — Copyright (c) 2026 Nim4a"

!define MUI_ICON   "${STAGE}\hub.ico"
!define MUI_UNICON "${STAGE}\hub.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "اجرای NIHUB Native همین حالا"
!define MUI_FINISHPAGE_LINK "صفحهٔ پروژه در GitHub"
!define MUI_FINISHPAGE_LINK_LOCATION "${APP_URL}"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${STAGE}\LICENSE"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Farsi"

Function .onInit
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "NIHUB Native به ویندوز ۱۰ یا بالاتر نیاز دارد."
    Abort
  ${EndIf}
  SetShellVarContext current
FunctionEnd

Function un.onInit
  SetShellVarContext current
FunctionEnd

; ---------- Install ----------
Section "NIHUB Native (اجباری)" SEC_MAIN
  SectionIn RO

  ; Stop any running instance cleanly before replacing files
  InitPluginsDir
  File "/oname=$PLUGINSDIR\stophub.ps1" "stophub.ps1"
  nsExec::ExecToLog 'powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "$PLUGINSDIR\stophub.ps1" "$INSTDIR\${APP_EXE}"'
  Pop $0

  ; Clean previous binary/assets & stale registry entries (preserve user's data/ folder)
  DeleteRegKey HKCU "${UNINST_KEY}"
  Delete "$INSTDIR\${APP_EXE}.old"
  Delete "$INSTDIR\${APP_EXE}"
  ; A still-running (or elevated) instance locks the exe: Windows refuses Delete but ALLOWS Rename on
  ; the same volume, so move the locked binary aside, schedule it for deletion on reboot and keep
  ; installing. Without this the installer aborts with "Error opening file for writing".
  ${If} ${FileExists} "$INSTDIR\${APP_EXE}"
    Rename "$INSTDIR\${APP_EXE}" "$INSTDIR\${APP_EXE}.old"
    Delete /REBOOTOK "$INSTDIR\${APP_EXE}.old"
  ${EndIf}
  Delete "$INSTDIR\LibreHardwareMonitorLib.dll"
  ${If} ${FileExists} "$INSTDIR\LibreHardwareMonitorLib.dll"
    Rename "$INSTDIR\LibreHardwareMonitorLib.dll" "$INSTDIR\LibreHardwareMonitorLib.dll.old"
    Delete /REBOOTOK "$INSTDIR\LibreHardwareMonitorLib.dll.old"
  ${EndIf}
  Delete "$INSTDIR\HidSharp.dll"
  ${If} ${FileExists} "$INSTDIR\HidSharp.dll"
    Rename "$INSTDIR\HidSharp.dll" "$INSTDIR\HidSharp.dll.old"
    Delete /REBOOTOK "$INSTDIR\HidSharp.dll.old"
  ${EndIf}
  Delete "$INSTDIR\hub.ico"
  Delete "$INSTDIR\hub.png"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\README.md"
  RMDir /r "$INSTDIR\fonts"
  RMDir /r "$INSTDIR\assets"

  SetOutPath "$INSTDIR"
  SetOverwrite on
  File "${STAGE}\${APP_EXE}"
  File "${STAGE}\LibreHardwareMonitorLib.dll"
  File "${STAGE}\HidSharp.dll"
  File "${STAGE}\hub.ico"
  File "${STAGE}\hub.png"
  File "${STAGE}\LICENSE"
  File "${STAGE}\README.md"

  SetOutPath "$INSTDIR\fonts"
  File /r "${STAGE}\fonts\*.*"

  SetOutPath "$INSTDIR\assets\gadgets"
  File /r "${STAGE}\assets\gadgets\*.*"

  ; Compute installed size in KB for Add/Remove Programs
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  IntFmt $0 "0x%08X" $0

  WriteRegStr   HKCU "${UNINST_KEY}" "DisplayName"          "${APP_NAME}"
  WriteRegStr   HKCU "${UNINST_KEY}" "DisplayVersion"       "${VERSION}"
  WriteRegStr   HKCU "${UNINST_KEY}" "Publisher"            "${APP_PUB}"
  WriteRegStr   HKCU "${UNINST_KEY}" "URLInfoAbout"         "${APP_URL}"
  WriteRegStr   HKCU "${UNINST_KEY}" "DisplayIcon"          "$INSTDIR\${APP_EXE},0"
  WriteRegStr   HKCU "${UNINST_KEY}" "InstallLocation"      "$INSTDIR"
  WriteRegStr   HKCU "${UNINST_KEY}" "UninstallString"      '"$INSTDIR\uninst.exe"'
  WriteRegStr   HKCU "${UNINST_KEY}" "QuietUninstallString" '"$INSTDIR\uninst.exe" /S'
  WriteRegDWORD HKCU "${UNINST_KEY}" "EstimatedSize"        "$0"
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoModify"             1
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoRepair"             1
  WriteRegStr   HKCU "${APP_REG_KEY}" "InstallDir"          "$INSTDIR"

  WriteUninstaller "$INSTDIR\uninst.exe"
SectionEnd

Section "میان‌بر منوی شروع" SEC_SM
  CreateDirectory "$SMPROGRAMS\${APP_NAME}"
  ; Direct exe shortcuts (no .bat wrapper, icon resolved from embedded PE resource)
  CreateShortcut "$SMPROGRAMS\${APP_NAME}\NIHUB Native.lnk" "$INSTDIR\${APP_EXE}"
  CreateShortcut "$SMPROGRAMS\${APP_NAME}\حذف NIHUB Native.lnk" "$INSTDIR\uninst.exe"
SectionEnd

Section "میان‌بر روی دسکتاپ" SEC_DESK
  CreateShortcut "$DESKTOP\NIHUB Native.lnk" "$INSTDIR\${APP_EXE}"
SectionEnd

Section /o "اجرای خودکار با ویندوز (در سینی سیستم)" SEC_RUN
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${APP_NAME}" '"$INSTDIR\${APP_EXE}" --tray'
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SEC_MAIN} "موتور بومی WPF و هر ۲۷ ویجت دسکتاپ (بدون نیاز به WebView2)."
  !insertmacro MUI_DESCRIPTION_TEXT ${SEC_SM}   "میان‌بر اجرا و حذف در منوی شروع."
  !insertmacro MUI_DESCRIPTION_TEXT ${SEC_DESK} "میان‌بر مستقیم روی دسکتاپ."
  !insertmacro MUI_DESCRIPTION_TEXT ${SEC_RUN}  "NIHUB Native هنگام ورود به ویندوز بی‌صدا در سینی سیستم اجرا شود."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

; ---------- Uninstall ----------
Section "Uninstall"
  InitPluginsDir
  File "/oname=$PLUGINSDIR\stophub.ps1" "stophub.ps1"
  nsExec::ExecToLog 'powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "$PLUGINSDIR\stophub.ps1" "$INSTDIR\${APP_EXE}"'
  Pop $0
  Sleep 300

  Delete "$INSTDIR\${APP_EXE}"
  Delete "$INSTDIR\LibreHardwareMonitorLib.dll"
  Delete "$INSTDIR\HidSharp.dll"
  Delete "$INSTDIR\uninst.exe"
  Delete "$INSTDIR\hub.ico"
  Delete "$INSTDIR\hub.png"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\README.md"
  RMDir /r "$INSTDIR\fonts"
  RMDir /r "$INSTDIR\assets"

  Delete "$SMPROGRAMS\${APP_NAME}\NIHUB Native.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\حذف NIHUB Native.lnk"
  RMDir  "$SMPROGRAMS\${APP_NAME}"
  Delete "$DESKTOP\NIHUB Native.lnk"

  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${APP_NAME}"
  DeleteRegKey   HKCU "${UNINST_KEY}"
  DeleteRegKey   HKCU "${APP_REG_KEY}"

  ; Keep user settings/data on silent uninstall; ask interactively otherwise
  IfSilent keepdata
  MessageBox MB_YESNO|MB_ICONQUESTION \
    "تنظیمات و یادداشت‌های شخصی شما در «$INSTDIR\data» باقی بماند؟$\r$\n$\r$\n«خیر» = پاک شود." \
    IDYES keepdata
  RMDir /r "$INSTDIR\data"
  RMDir /r "$APPDATA\${APP_NAME}"
keepdata:
  RMDir "$INSTDIR"
SectionEnd
