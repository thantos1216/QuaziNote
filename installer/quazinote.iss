; QuaziNote installer script for Inno Setup 6.
;
; Prerequisite: publish the app first, the script packages whatever is in
; build\publish, so keep that folder in step with the commit being released:
;
;   dotnet publish src\QuaziNote\QuaziNote.csproj -c Release -r win-x64 ^
;       --self-contained true -o build\publish
;
; Build the installer:
;
;   iscc installer\quazinote.iss
;
; The result lands in installer\Output\QuaziNote-<version>-x64-setup.exe.
; The build is self-contained, so the installer carries the .NET runtime and the
; target machine needs no prerequisites.

#define AppName "QuaziNote"
#define AppVersion "1.3.2"
#define AppPublisher "Quazi"
#define PublishDir "..\build\publish"

[Setup]
; Stable identity: changing it would leave an orphan entry in "Programs and Features".
AppId={{CEC682B9-3DC1-4631-9995-7B9EC6FE155C}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\QuaziNote.exe

; x64 only: the published build carries x64 native WPF/DirectWrite binaries.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

; Machine-wide by default, per-user on request, which keeps unattended installs
; working on machines where the user cannot elevate.
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog commandline

; Ask the app to close instead of failing over locked files.
CloseApplications=yes
RestartApplications=no

OutputDir=Output
OutputBaseFilename={#AppName}-{#AppVersion}-x64-setup
SetupIconFile=..\src\QuaziNote\Assets\quazinote.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; Leaves a log behind for unattended installs, which is the only way to see what
; happened when nobody is watching the wizard.
SetupLogging=yes
ChangesAssociations=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Registry]
; Advertise an available handler; leave the user's default application choice intact.
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "QuaziNote"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\shell\open\command"; ValueType: string; ValueData: """{app}\QuaziNote.exe"" ""%1"""
Root: HKA; Subkey: "Software\Classes\QuaziNote.Text"; ValueType: string; ValueData: "QuaziNote document"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\QuaziNote.Text\DefaultIcon"; ValueType: string; ValueData: "{app}\QuaziNote.exe,0"
Root: HKA; Subkey: "Software\Classes\QuaziNote.Text\shell\open\command"; ValueType: string; ValueData: """{app}\QuaziNote.exe"" ""%1"""
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".txt"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.txt\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".log"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.log\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".md"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.md\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".markdown"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.markdown\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".mdown"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.mdown\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".mkd"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.mkd\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".csv"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.csv\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".json"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.json\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".xml"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.xml\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".yaml"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.yaml\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".yml"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.yml\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".ini"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.ini\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".cfg"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.cfg\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".py"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.py\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".pyw"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.pyw\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".js"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.js\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".mjs"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.mjs\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".cjs"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.cjs\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".jsx"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.jsx\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".html"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.html\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".htm"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.htm\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".xhtml"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.xhtml\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\QuaziNote.exe\SupportedTypes"; ValueType: string; ValueName: ".cs"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\.cs\OpenWithProgids"; ValueType: string; ValueName: "QuaziNote.Text"; ValueData: ""; Flags: uninsdeletevalue

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\QuaziNote.exe"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\QuaziNote.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\QuaziNote.exe"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; The app never writes inside {app} (settings live in %APPDATA%), so the folder
; is safe to remove and leaving a stray directory behind is the worse outcome.
Type: filesandordirs; Name: "{app}"
