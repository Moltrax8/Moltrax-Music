Unicode True
ManifestDPIAware true
RequestExecutionLevel user
Name "Moltrax Music"
OutFile "..\dist\Moltrax-Music-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\Moltrax Music"
BrandingText "Moltrax Music"
SetCompressor /SOLID lzma
SetCompressorDictSize 8
ShowInstDetails show
ShowUninstDetails show
VIProductVersion "1.0.0.0"
VIAddVersionKey "ProductName" "Moltrax Music"
VIAddVersionKey "FileDescription" "Moltrax Music for Windows"
VIAddVersionKey "CompanyName" "Moltrax Music"
VIAddVersionKey "FileVersion" "1.0.0.0"
VIAddVersionKey "LegalCopyright" "Copyright 2026 Moltrax Music contributors"

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!define APPKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MoltraxMusicDesktop"
!define MUI_ICON "..\assets\music.ico"
!define MUI_UNICON "..\assets\music.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "Install Moltrax Music"
!define MUI_WELCOMEPAGE_TEXT "Show Spotify for Windows on your own website.$\r$\n$\r$\nSetup installs the app for this Windows account and creates a Start menu shortcut. You choose when to run it.$\r$\n$\r$\nThe app asks before sharing listening activity. Connecting a new website requires a Cloudflare account and Node.js 24 LTS."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\MoltraxMusic.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Open Moltrax Music"
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "Uninstalling removes the app and its local pairing. Your Cloudflare receiver and recent tracks stay online. To remove the public tracks, cancel and use Clear shared songs and pause in the app before uninstalling."
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

!macro RequireClosed
  System::Call 'kernel32::OpenMutexW(i 0x100000,i 0,w "Local\MoltraxMusic.Desktop.v1") p .r0'
  ${If} $0 != 0
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_ICONEXCLAMATION|MB_OK "Exit Moltrax Music from the notification area, then retry." /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
!macroend

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "This version needs 64-bit Windows." /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
  SetRegView 64
  ReadRegStr $0 HKLM "SOFTWARE\Microsoft\Windows NT\CurrentVersion" "CurrentBuildNumber"
  ${If} $0 < 19041
    MessageBox MB_OK|MB_ICONSTOP "Windows 10 build 19041 or newer is required." /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
  SetShellVarContext current
  !insertmacro RequireClosed
FunctionEnd

Function un.onInit
  SetShellVarContext current
  SetRegView 64
  !insertmacro RequireClosed
FunctionEnd

Section "Moltrax Music"
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\Moltrax Music"
  IfFileExists "$INSTDIR\MoltraxMusic.exe" 0 known
  ReadRegStr $0 HKCU "${APPKEY}" "InstallLocation"
  StrCmp $0 "$INSTDIR" known
    MessageBox MB_ICONSTOP|MB_OK "An unrelated executable already exists at $INSTDIR. Setup will leave it untouched." /SD IDOK
    SetErrorLevel 5
    Abort
  known:
  SetOutPath "$INSTDIR"
  File /oname=Music.staged "..\out\windows\MoltraxMusic.exe"
  File "..\LICENSE"
  File "..\out\windows\NOTICE.txt"
  File "..\out\windows\Quick start.txt"
  IfFileExists "$INSTDIR\MoltraxMusic.exe" 0 install
  ClearErrors
  Rename "$INSTDIR\MoltraxMusic.exe" "$INSTDIR\Music.previous"
  IfErrors failed
  install:
  ClearErrors
  Rename "$INSTDIR\Music.staged" "$INSTDIR\MoltraxMusic.exe"
  IfErrors rollback
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  IfErrors rollback
  CreateShortcut "$SMPROGRAMS\Moltrax Music.lnk" "$INSTDIR\MoltraxMusic.exe"
  WriteRegStr HKCU "${APPKEY}" "DisplayName" "Moltrax Music"
  WriteRegStr HKCU "${APPKEY}" "DisplayVersion" "1.0.0"
  WriteRegStr HKCU "${APPKEY}" "Publisher" "Moltrax Music"
  WriteRegStr HKCU "${APPKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${APPKEY}" "DisplayIcon" "$INSTDIR\MoltraxMusic.exe"
  WriteRegStr HKCU "${APPKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${APPKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${APPKEY}" "NoRepair" 1
  Delete "$INSTDIR\Music.previous"
  Goto done
  rollback:
  Delete "$INSTDIR\MoltraxMusic.exe"
  Rename "$INSTDIR\Music.previous" "$INSTDIR\MoltraxMusic.exe"
  failed:
  Delete "$INSTDIR\Music.staged"
  MessageBox MB_ICONSTOP|MB_OK "Could not update Moltrax Music. Check that the app has exited." /SD IDOK
  SetErrorLevel 6
  Abort
  done:
SectionEnd

Section "Uninstall"
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\Moltrax Music"
  SetOutPath "$TEMP"
  ClearErrors
  Delete "$INSTDIR\MoltraxMusic.exe"
  IfErrors 0 +4
    MessageBox MB_ICONEXCLAMATION|MB_OK "Close the app and try again." /SD IDOK
    SetErrorLevel 2
    Abort
  Delete "$SMPROGRAMS\Moltrax Music.lnk"
  DeleteRegKey HKCU "${APPKEY}"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\Quick start.txt"
  Delete "$INSTDIR\NOTICE.txt"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$LOCALAPPDATA\MoltraxMusicDesktop\setup.bin"
  Delete "$LOCALAPPDATA\MoltraxMusicDesktop\connection.bin"
  Delete "$LOCALAPPDATA\MoltraxMusicDesktop\setup.bin.tmp"
  Delete "$LOCALAPPDATA\MoltraxMusicDesktop\connection.bin.tmp"
  RMDir "$LOCALAPPDATA\MoltraxMusicDesktop"
SectionEnd
