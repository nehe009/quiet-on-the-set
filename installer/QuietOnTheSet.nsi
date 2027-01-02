Target amd64-unicode
RequestExecutionLevel admin
SetCompressor /SOLID lzma

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "WinVer.nsh"
!include "x64.nsh"

!define APP_NAME "Quiet on the Set"
!define APP_EXE "QuietOnTheSetUI.exe"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietOnTheSet"
!define SERVICE_KEY "SYSTEM\CurrentControlSet\Services\QuietOnTheSetManaged"
!define RUN_KEY "Software\Microsoft\Windows\CurrentVersion\Run"

Name "${APP_NAME} ${APP_VERSION}"
OutFile "${INSTALLER_EXE}"
InstallDir "$PROGRAMFILES64\${APP_NAME}"
VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey "ProductName" "${APP_NAME}"
VIAddVersionKey "CompanyName" "Quiet on the Set contributors"
VIAddVersionKey "FileDescription" "${APP_NAME} Setup for Windows x64"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "LegalCopyright" "Copyright (c) 2016 Troy Larson and Quiet on the Set contributors"

!define MUI_ICON "..\QuietOnTheSetUI\Resources\VolumeLimit.ico"
!define MUI_UNICON "${MUI_ICON}"
!define MUI_LANGDLL_REGISTRY_ROOT HKLM
!define MUI_LANGDLL_REGISTRY_KEY "${UNINSTALL_KEY}"
!define MUI_LANGDLL_REGISTRY_VALUENAME "InstallerLanguage"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Spanish"

LangString AppComponent ${LANG_ENGLISH} "Quiet on the Set (includes .NET)"
LangString AppComponent ${LANG_SPANISH} "Quiet on the Set (incluye .NET)"
LangString DesktopShortcut ${LANG_ENGLISH} "Desktop shortcut"
LangString DesktopShortcut ${LANG_SPANISH} "Acceso directo en el escritorio"
LangString UnsupportedWindows ${LANG_ENGLISH} "Windows 10 22H2 or Windows 11 on an x64 PC is required."
LangString UnsupportedWindows ${LANG_SPANISH} "Se requiere Windows 10 22H2 o Windows 11 en un equipo x64."
LangString CloseRunningApp ${LANG_ENGLISH} "Use Exit in Quiet on the Set before continuing. If the managed service from this copy is running, stop or uninstall it first."
LangString CloseRunningApp ${LANG_SPANISH} "Usa Salir en Quiet on the Set antes de continuar. Si el servicio administrado de esta copia está activo, detenlo o desinstálalo primero."
LangString StopServiceFailed ${LANG_ENGLISH} "Could not remove the managed service. Uninstall it from Quiet on the Set before removing this copy."
LangString StopServiceFailed ${LANG_SPANISH} "No se pudo quitar el servicio administrado. Desinstálalo desde Quiet on the Set antes de quitar esta copia."

Function .onInit
    SetRegView 64
    SetShellVarContext all
    StrCpy $INSTDIR "$PROGRAMFILES64\${APP_NAME}"
    ${IfNot} ${Silent}
        !insertmacro MUI_LANGDLL_DISPLAY
    ${EndIf}
    ${IfNot} ${IsNativeAMD64}
    ${OrIfNot} ${AtLeastBuild} 19045
        MessageBox MB_OK|MB_ICONSTOP "$(UnsupportedWindows)" /SD IDOK
        Abort
    ${EndIf}
FunctionEnd

Section "$(AppComponent)"
    SectionIn RO
    Call RequireStoppedApplication
    SetOutPath "$INSTDIR"
    File /r "${PAYLOAD_DIR}/*"
    File /oname=LICENSE.txt "..\LICENSE"
    File "..\MODO-ADMINISTRADO.md"
    File "..\DIAGNOSTICO-WINDOWS.md"
    File "..\Diagnostico-System.ps1"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortcut "$SMPROGRAMS\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayName" "${APP_NAME}"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "Publisher" "Quiet on the Set contributors"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE},0"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKLM "${UNINSTALL_KEY}" "UninstallString" '$\"$INSTDIR\Uninstall.exe$\"'
    WriteRegDWORD HKLM "${UNINSTALL_KEY}" "NoModify" 1
    WriteRegDWORD HKLM "${UNINSTALL_KEY}" "NoRepair" 1
SectionEnd

Section /o "$(DesktopShortcut)"
    CreateShortcut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}"
SectionEnd

!macro DefineRequireStoppedApplication Prefix
Function ${Prefix}RequireStoppedApplication
    IfFileExists "$INSTDIR\${APP_EXE}" 0 done
    System::Call 'kernel32::CreateFileW(w "$INSTDIR\${APP_EXE}", i 0x40000000, i 7, p 0, i 3, i 0, p 0) p .r0'
    StrCmp $0 -1 unavailable
    System::Call 'kernel32::CloseHandle(p r0)'
    Goto done
    unavailable:
    MessageBox MB_OK|MB_ICONSTOP "$(CloseRunningApp)" /SD IDOK
    Abort
    done:
FunctionEnd
!macroend

!insertmacro DefineRequireStoppedApplication ""
!insertmacro DefineRequireStoppedApplication "un."

Function un.onInit
    SetRegView 64
    SetShellVarContext all
    ${If} $INSTDIR != "$PROGRAMFILES64\${APP_NAME}"
        Abort
    ${EndIf}
    !insertmacro MUI_UNGETLANGUAGE
FunctionEnd

Section "Uninstall"
    ReadRegStr $0 HKLM "${SERVICE_KEY}" "ImagePath"
    ${If} $0 == '$\"$INSTDIR\${APP_EXE}$\" --managed-service'
        ClearErrors
        ExecWait '$\"$INSTDIR\${APP_EXE}$\" --manage-audio-service Uninstall' $1
        ${If} ${Errors}
        ${OrIf} $1 != 0
            MessageBox MB_OK|MB_ICONSTOP "$(StopServiceFailed)" /SD IDOK
            Abort
        ${EndIf}
    ${EndIf}
    Call un.RequireStoppedApplication

    ReadRegStr $0 HKCU "${RUN_KEY}" "QuietOnTheSet"
    ${If} $0 == '$\"$INSTDIR\${APP_EXE}$\"'
    ${OrIf} $0 == "$INSTDIR\${APP_EXE}"
        DeleteRegValue HKCU "${RUN_KEY}" "QuietOnTheSet"
    ${EndIf}
    Delete "$SMPROGRAMS\${APP_NAME}.lnk"
    Delete "$DESKTOP\${APP_NAME}.lnk"
    !include "${UNINSTALL_MANIFEST}"
    Delete "$INSTDIR\LICENSE.txt"
    Delete "$INSTDIR\MODO-ADMINISTRADO.md"
    Delete "$INSTDIR\DIAGNOSTICO-WINDOWS.md"
    Delete "$INSTDIR\Diagnostico-System.ps1"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
    DeleteRegKey HKLM "${UNINSTALL_KEY}"
SectionEnd
