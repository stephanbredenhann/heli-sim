; Windows set-up wizard. Installs for the current user, so no administrator password is needed.
; Built by build_installers.sh:  makensis -DVERSION=0.1.0 -DROOT=/path/to/heli-sim -DOUT=file.exe heli-sim.nsi
Unicode true
!include MUI2.nsh
!include x64.nsh
!include WinVer.nsh
!include FileFunc.nsh
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\HeliSim"
Name "Heli Sim"
OutFile "${OUT}"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\Heli Sim"
InstallDirRegKey HKCU "Software\HeliSim" "Folder"
SetCompressor /SOLID lzma
SetCompressorDictSize 32
BrandingText "Heli Sim ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey ProductName "Heli Sim"
VIAddVersionKey FileDescription "Heli Sim set-up"
VIAddVersionKey FileVersion "${VERSION}"
VIAddVersionKey ProductVersion "${VERSION}"
VIAddVersionKey LegalCopyright ""

!define MUI_ICON "${ROOT}/installer/icon.ico"
!define MUI_UNICON "${ROOT}/installer/icon.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "${ART}/side.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "${ART}/side.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "${ART}/head.bmp"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "Install Heli Sim"
!define MUI_WELCOMEPAGE_TEXT "Fly six T-Rex helicopters and two FPV racing drones, with the keyboard or a RadioMaster radio over USB.$\r$\n$\r$\nThis puts Heli Sim on your computer for your own Windows account. You don't need an administrator password.$\r$\n$\r$\nIf Heli Sim is open, close it first."
!define MUI_COMPONENTSPAGE_SMALLDESC
!define MUI_FINISHPAGE_RUN "$INSTDIR\HeliSim.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Start Heli Sim"
!define MUI_FINISHPAGE_TITLE "Heli Sim is ready"
!define MUI_FINISHPAGE_TEXT "Find it in the Start menu under Heli Sim.$\r$\n$\r$\nTo use a radio, plug it in with a USB data cable, choose USB Joystick (HID) on the radio, then open the Radio page in the sim."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_COMPONENTS
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

!macro CLOSED un
Function ${un}StillOpen ; a running game keeps its file locked
  again: IfFileExists "$INSTDIR\HeliSim.exe" 0 done
  ClearErrors
  FileOpen $0 "$INSTDIR\HeliSim.exe" a
  IfErrors 0 free
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Heli Sim is still open. Close it, then choose Retry." /SD IDCANCEL IDRETRY again
  Abort "Heli Sim was still open."
  free: FileClose $0
  done:
FunctionEnd
!macroend
!insertmacro CLOSED ""
!insertmacro CLOSED "un."

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Heli Sim needs a 64-bit version of Windows." /SD IDOK
    Abort
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP "Heli Sim needs Windows 10 or newer." /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

Section "Heli Sim (required)" Main
  SectionIn RO
  Call StillOpen
  RMDir /r "$LOCALAPPDATA\data_HeliSim_windows_x86_64" ; program files the game unpacks for itself on first start
  SetOutPath "$INSTDIR"
  File "${ROOT}/build/windows/HeliSim.exe"
  File /oname=README.txt "${ART}/README.txt"
  SetOutPath "$INSTDIR\licenses"
  File "${ROOT}/assets/licenses/*.*"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "Software\HeliSim" "Folder" "$INSTDIR"
  WriteRegStr HKCU "${KEY}" "DisplayName" "Heli Sim"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\HeliSim.exe"
  WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${KEY}" "EstimatedSize" $0
SectionEnd
Section "Start menu shortcut" Start
  CreateShortcut "$SMPROGRAMS\Heli Sim.lnk" "$INSTDIR\HeliSim.exe"
SectionEnd
Section "Desktop shortcut" Desk
  CreateShortcut "$DESKTOP\Heli Sim.lnk" "$INSTDIR\HeliSim.exe"
SectionEnd
!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${Main} "The simulator, the manual and the licences."
  !insertmacro MUI_DESCRIPTION_TEXT ${Start} "Start Heli Sim from the Start menu."
  !insertmacro MUI_DESCRIPTION_TEXT ${Desk} "Start Heli Sim from the desktop."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "un.Heli Sim" UnMain
  SectionIn RO
  Call un.StillOpen
  RMDir /r "$LOCALAPPDATA\data_HeliSim_windows_x86_64"
  Delete "$INSTDIR\HeliSim.exe"
  Delete "$INSTDIR\README.txt"
  Delete "$INSTDIR\licenses\BarlowCondensed-OFL.txt"
  Delete "$INSTDIR\licenses\EdgeTX.md"
  Delete "$INSTDIR\licenses\field.md"
  Delete "$INSTDIR\licenses\GPL-2.0-only.txt"
  RMDir "$INSTDIR\licenses"
  Delete "$SMPROGRAMS\Heli Sim.lnk"
  Delete "$DESKTOP\Heli Sim.lnk"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR" ; only if nothing else is in it
  DeleteRegKey HKCU "${KEY}"
  DeleteRegKey HKCU "Software\HeliSim"
SectionEnd
Section /o "un.My settings, radio set-up and best laps" UnData
  RMDir /r "$APPDATA\Godot\app_userdata\Heli Sim"
SectionEnd
!insertmacro MUI_UNFUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${UnMain} "Removes the simulator and its shortcuts."
  !insertmacro MUI_DESCRIPTION_TEXT ${UnData} "Leave this off if you might install Heli Sim again."
!insertmacro MUI_UNFUNCTION_DESCRIPTION_END
