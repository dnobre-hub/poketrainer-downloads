#ifndef ReleaseDir
#define ReleaseDir "..\release-publico-poketrainer-v2"
#endif
#ifndef MyAppVersion
#define MyAppVersion "2.0.0"
#endif
[Setup]
AppId={{5A398145-B25A-4A4D-91B7-6DA92A9D837C}
AppName=POKETRAINER
AppVersion={#MyAppVersion}
AppVerName=POKETRAINER V2
AppPublisher=POKETRAINER
AppComments=Hub para PokeIdle e lives
DefaultDirName={autopf}\POKETRAINER
DefaultGroupName=POKETRAINER
UninstallDisplayIcon={app}\SUPER_POKEIDLE.exe
OutputDir=Output
OutputBaseFilename=POKETRAINER_Setup
AppMutex=Local\SUPER_POKEIDLE.Desktop
Compression=lzma2
SolidCompression=yes
WizardStyle=modern dark includetitlebar
WizardImageFile=assets\poketrainer-wizard.png
WizardImageBackColor=#21151B
WizardSmallImageFile=assets\poketrainer-small.png
WizardSmallImageBackColor=#21151B
SetupIconFile=..\POKETRAINER.ico
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UsePreviousPrivileges=yes
UsePreviousAppDir=yes
DisableWelcomePage=no
DisableDirPage=no
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
[Tasks]
Name: "desktopicon"; Description: "Criar atalho do POKETRAINER na area de trabalho"; GroupDescription: "Atalhos:"; Flags: unchecked
[Files]
Source: "prerequisites\MicrosoftEdgeWebview2Setup.exe"; Flags: dontcopy
Source: "{#ReleaseDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb,license.spk,*.pem,*.key,*.pfx,*.p12,issued.csv,spk-activation-helper.exe,backend\*,GPokefarm.Api.*,appsettings*.json,*.bak*,SUPER_POKEIDLE_License_Manager*"
[InstallDelete]
Type: files; Name: "{autoprograms}\SUPER POKEIDLE.lnk"
Type: files; Name: "{autodesktop}\SUPER POKEIDLE.lnk"
[Icons]
Name: "{autoprograms}\POKETRAINER"; Filename: "{app}\SUPER_POKEIDLE.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\POKETRAINER"; Filename: "{app}\SUPER_POKEIDLE.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\SUPER_POKEIDLE.exe"; Description: "Abrir POKETRAINER"; Flags: nowait postinstall skipifsilent
[Code]
function ValidRuntimeVersion(Root: Integer): Boolean;
var Version: String;
begin
  Result := RegQueryStringValue(Root, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0');
end;
function HasWebView2: Boolean;
begin
  Result := ValidRuntimeVersion(HKLM32) or ValidRuntimeVersion(HKCU32) or ValidRuntimeVersion(HKLM64) or ValidRuntimeVersion(HKCU64);
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
var RuntimeInstaller: String; ResultCode: Integer;
begin
  Result := '';
  if HasWebView2 then Exit;
  WizardForm.StatusLabel.Caption := 'Instalando Microsoft Edge WebView2 Runtime...';
  ExtractTemporaryFile('MicrosoftEdgeWebview2Setup.exe');
  RuntimeInstaller := ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe');
  if not Exec(RuntimeInstaller, '/silent /install', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin Result := 'Nao foi possivel iniciar o WebView2. Confira sua conexao.'; Exit; end;
  if not HasWebView2 then Result := 'O WebView2 Runtime nao foi instalado. Confira a internet e as permissoes do Windows.';
end;
