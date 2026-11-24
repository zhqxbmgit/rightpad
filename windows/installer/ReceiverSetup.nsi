Unicode true
RequestExecutionLevel admin
ManifestDPIAware true
SetCompressor /SOLID lzma
SetDateSave off
ShowInstDetails show
ShowUninstDetails show

!include MUI2.nsh
!include LogicLib.nsh
!include WinVer.nsh
!include x64.nsh

!define PRODUCT "rightpad Receiver"
!define INSTALL_ROOT "$PROGRAMFILES64\${PRODUCT}"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\rightpad.Receiver.{6A323FC3-11CD-4F76-9B71-50EF0AE8F301}"
!define RECEIVER "$INSTDIR\app\Rightpad.Receiver.exe"
!define POWERSHELL "$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe"

Name "${PRODUCT} ${VERSION}"
OutFile "${SETUP_EXE}"
InstallDir "${INSTALL_ROOT}"
VIProductVersion "${VERSION}"
VIAddVersionKey /LANG=1033 "ProductName" "${PRODUCT}"
VIAddVersionKey /LANG=1033 "FileDescription" "${PRODUCT} Setup for Windows 11 x64"
VIAddVersionKey /LANG=1033 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1033 "LegalCopyright" "rightpad contributors"

!define MUI_WELCOMEPAGE_TEXT "Install rightpad Receiver for Windows 11 x64.$\r$\n$\r$\nInstall and activate a compatible Virtual HID driver and Broker separately. Close any installed rightpad Receiver from its tray menu before updating.$\r$\n$\r$\nAfter setup, open rightpad Receiver from Start. Connect the PC and phone to the same trusted LAN and use the Private network profile on the PC."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

Var SetupMutex

!macro Fail Message
    DetailPrint "${Message}"
    MessageBox MB_OK|MB_ICONSTOP "${Message}" /SD IDOK
    SetErrorLevel 1
    Abort
!macroend

!macro CheckDirectory Path
    System::Call 'kernel32::GetFileAttributesW(w "${Path}") i.r0'
    ${If} $0 != -1
        IntOp $0 $0 & 0x410 ; FILE_ATTRIBUTE_DIRECTORY | FILE_ATTRIBUTE_REPARSE_POINT
        ${If} $0 != 16
            !insertmacro Fail "Expected an ordinary directory at ${Path}."
        ${EndIf}
    ${EndIf}
!macroend

!macro Initialize
    SetRegView 64
    SetShellVarContext all
    StrCpy $INSTDIR "${INSTALL_ROOT}"
    System::Call 'kernel32::CreateMutexW(p 0, i 0, w "Global\RightpadSetup-6A323FC3-11CD-4F76-9B71-50EF0AE8F301") p.r0 ?e'
    Pop $1
    StrCpy $SetupMutex $0
    ${If} $SetupMutex P= 0
    ${OrIf} $1 = 183 ; ERROR_ALREADY_EXISTS
        !insertmacro Fail "Another rightpad installation or removal is in progress."
    ${EndIf}
    !insertmacro CheckDirectory "$INSTDIR"
    !insertmacro CheckDirectory "$INSTDIR\app"
    !insertmacro CheckDirectory "$INSTDIR\incoming"
    !insertmacro CheckDirectory "$INSTDIR\previous"
!macroend

Function .onInit
    ${IfNot} ${AtLeastWin11}
    ${OrIfNot} ${IsNativeAMD64}
        !insertmacro Fail "rightpad Receiver requires Windows 11 on an x64 PC."
    ${EndIf}
    !insertmacro Initialize
    ${If} ${FileExists} "$INSTDIR\."
        ReadRegStr $0 HKLM "${UNINSTALL_KEY}" "InstallLocation"
        ${If} $0 != $INSTDIR
            !insertmacro Fail "The installation folder is already in use by an unmanaged installation."
        ${EndIf}
    ${EndIf}
FunctionEnd

!macro RunPolicy Directory Action
    nsExec::ExecToStack '"${POWERSHELL}" -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "${Directory}\InstallerPolicy.ps1" -Action ${Action} -Receiver "${RECEIVER}"'
    Pop $0
    Pop $1
    DetailPrint "$1"
!macroend

Section "Install or repair"
    ; Work inside Program Files so the elevated helper is read from a protected directory.
    SetOutPath "$INSTDIR"
    ${If} ${FileExists} "$INSTDIR\previous\."
        ${IfNot} ${FileExists} "$INSTDIR\app\."
            ClearErrors
            Rename "$INSTDIR\previous" "$INSTDIR\app"
            ${If} ${Errors}
                !insertmacro Fail "Could not restore the previous application files."
            ${EndIf}
        ${Else}
            RMDir /r "$INSTDIR\previous"
        ${EndIf}
    ${EndIf}
    RMDir /r "$INSTDIR\incoming"
    ${If} ${FileExists} "$INSTDIR\incoming\."
        !insertmacro Fail "Could not clear the previous staging directory."
    ${EndIf}
    ClearErrors
    SetOutPath "$INSTDIR\incoming"
    SetOverwrite on
    File /r "${PAYLOAD}\*"
    SetOutPath "$INSTDIR"
    ${If} ${Errors}
        RMDir /r "$INSTDIR\incoming"
        SetOutPath "$PROGRAMFILES64"
        RMDir "$INSTDIR"
        !insertmacro Fail "Unable to stage the Receiver files. Check available disk space and retry."
    ${EndIf}

    ; Publish the uninstall entry and version only after the staged app and policy succeed.
    !insertmacro RunPolicy "$INSTDIR\incoming" "Install"
    ${If} $0 != "0"
        RMDir /r "$INSTDIR\incoming"
        SetOutPath "$PROGRAMFILES64"
        RMDir "$INSTDIR"
        !insertmacro Fail "Unable to complete rightpad Setup. $1"
    ${EndIf}

    ClearErrors
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayName" "${PRODUCT}"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayIcon" "${RECEIVER}"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "Publisher" "rightpad"
    WriteRegDWORD HKLM "${UNINSTALL_KEY}" "NoModify" 1
    WriteRegDWORD HKLM "${UNINSTALL_KEY}" "NoRepair" 1
    CreateShortCut "$SMPROGRAMS\${PRODUCT}.lnk" "${RECEIVER}"
    ${If} ${Errors}
        !insertmacro Fail "Could not register the application and its Start shortcut. Run Setup again."
    ${EndIf}

    RMDir /r "$INSTDIR\previous"
SectionEnd

Function un.onInit
    !insertmacro Initialize
    ReadRegStr $0 HKLM "${UNINSTALL_KEY}" "InstallLocation"
    ${If} $0 != $INSTDIR
        !insertmacro Fail "Cannot find the registered rightpad installation."
    ${EndIf}
FunctionEnd

Section "Uninstall"
    SetOutPath "$INSTDIR"
    ; Keep the helper available until policy cleanup has finished successfully.
    !insertmacro RunPolicy "$INSTDIR\app" "Uninstall"
    ${If} $0 != "0"
        !insertmacro Fail "Could not remove rightpad. Close its tray application and retry. $1"
    ${EndIf}
    ClearErrors
    ${If} ${FileExists} "$INSTDIR\incoming\."
        RMDir /r "$INSTDIR\incoming"
    ${EndIf}
    ${If} ${FileExists} "$INSTDIR\previous\."
        RMDir /r "$INSTDIR\previous"
    ${EndIf}
    ${If} ${FileExists} "$INSTDIR\app\."
        RMDir /r "$INSTDIR\app"
    ${EndIf}
    ${If} ${Errors}
        !insertmacro Fail "Could not remove all application files. Run Setup to repair and retry removal."
    ${EndIf}
    Delete "$SMPROGRAMS\${PRODUCT}.lnk"
    DeleteRegKey HKLM "${UNINSTALL_KEY}"
    Delete "$INSTDIR\Uninstall.exe"
    SetOutPath "$PROGRAMFILES64"
    RMDir "$INSTDIR"
SectionEnd
