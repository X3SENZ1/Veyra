#ifndef PayloadDir
  #error Specify /DPayloadDir=<path to extracted Windows release>
#endif
#ifndef WebViewBootstrapper
  #error Specify /DWebViewBootstrapper=<path to signed Microsoft bootstrapper>
#endif
#ifndef OutputFolder
  #define OutputFolder "output"
#endif

[Setup]
AppId={{A7A54B1C-1127-4DBB-9DB4-B6C9A88FE478}
AppName=Veyra VPN
AppVersion=3.1.0
AppPublisher=X3SENZ1
AppPublisherURL=https://github.com/X3SENZ1/Veyra
AppSupportURL=https://github.com/X3SENZ1/Veyra/issues
AppUpdatesURL=https://github.com/X3SENZ1/Veyra/releases
DefaultDirName={autopf}\Veyra
DefaultGroupName=Veyra
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\Veyra.exe
UsePreviousAppDir=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutputFolder}
OutputBaseFilename=Veyra-3.1.0-windows-x64-setup
SetupIconFile=..\icon.ico
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
VersionInfoCompany=X3SENZ1
VersionInfoDescription=Veyra VPN Setup
VersionInfoVersion=3.1.0.0

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "startmenuicon"; Description: "{cm:StartMenuShortcut}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#WebViewBootstrapper}"; DestName: "MicrosoftEdgeWebview2Setup.exe"; Flags: dontcopy
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Veyra VPN"; Filename: "{app}\Veyra.exe"; WorkingDir: "{app}"; Tasks: startmenuicon
Name: "{autodesktop}\Veyra VPN"; Filename: "{app}\Veyra.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Veyra.exe"; Description: "{cm:LaunchProgram,Veyra VPN}"; WorkingDir: "{app}"; Flags: postinstall nowait skipifsilent runasoriginaluser unchecked

[CustomMessages]
russian.StartMenuShortcut=Создать ярлык в меню «Пуск»
english.StartMenuShortcut=Create a Start menu shortcut
russian.WebViewError=Не удалось установить Microsoft Edge WebView2 Runtime. Проверьте подключение к интернету и повторите установку.
english.WebViewError=Microsoft Edge WebView2 Runtime could not be installed. Check your internet connection and retry setup.

[Code]
const
  WebViewKey = 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';

function HasWebView2At(Root: Integer): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(Root, WebViewKey, 'pv', Version);
  if Result then
    Result := (Trim(Version) <> '') and (Trim(Version) <> '0.0.0.0');
end;

function HasWebView2: Boolean;
begin
  Result := HasWebView2At(HKLM32) or HasWebView2At(HKCU);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ExitCode: Integer;
begin
  Result := '';
  if HasWebView2 then
    Exit;
  ExtractTemporaryFile('MicrosoftEdgeWebview2Setup.exe');
  if not Exec(ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe'),
    '/silent /install', '', SW_HIDE, ewWaitUntilTerminated, ExitCode) then
  begin
    Result := CustomMessage('WebViewError');
    Exit;
  end;
  if (ExitCode <> 0) or not HasWebView2 then
    Result := CustomMessage('WebViewError');
end;
