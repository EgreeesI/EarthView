; Inno Setup 6 - EarthView installer (called by build.ps1)
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif
#ifndef AppVersion
  #define AppVersion "1.5.0"
#endif
#ifndef OutDir
  #define OutDir "..\dist"
#endif

[Setup]
AppId={{6B0E7D52-3C1A-4E59-9A0F-EA27F1C0B7E1}
AppName=EarthView
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
AppVerName=EarthView {#AppVersion}
AppPublisher=Igor Sopon
AppPublisherURL=https://github.com/EgreeesI/EarthView
AppSupportURL=https://github.com/EgreeesI/EarthView/issues
AppComments=Real-time Earth globe with sunlight and live clouds
LicenseFile=..\LICENSE
DefaultDirName={autopf}\EarthView
DefaultGroupName=EarthView
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#OutDir}
OutputBaseFilename=EarthView-{#AppVersion}-Setup
SetupIconFile=..\src\EarthView\Assets\earthview.ico
UninstallDisplayIcon={app}\EarthView.exe
Compression=lzma2/ultra64
SolidCompression=yes
LZMAUseSeparateProcess=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
DisableProgramGroupPage=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "slovak"; MessagesFile: "compiler:Languages\Slovak.isl"

[CustomMessages]
english.AutostartTask=Start EarthView as a live wallpaper when Windows starts
slovak.AutostartTask=Spustiť EarthView ako živú tapetu pri štarte Windows
english.MoreOptions=Additional options:
slovak.MoreOptions=Ďalšie možnosti:
english.WallpaperShortcut=EarthView - live wallpaper
slovak.WallpaperShortcut=EarthView - živá tapeta

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "autostart"; Description: "{cm:AutostartTask}"; GroupDescription: "{cm:MoreOptions}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\EarthView"; Filename: "{app}\EarthView.exe"
Name: "{group}\{cm:WallpaperShortcut}"; Filename: "{app}\EarthView.exe"; Parameters: "--wallpaper"
Name: "{autodesktop}\EarthView"; Filename: "{app}\EarthView.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "EarthView"; \
  ValueData: """{app}\EarthView.exe"" --wallpaper"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\EarthView.exe"; Description: "{cm:LaunchProgram,EarthView}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "taskkill.exe"; Parameters: "/IM EarthView.exe /F"; Flags: runhidden; RunOnceId: "KillEarthView"

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\EarthView"
