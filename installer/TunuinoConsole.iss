; Tunuino Windows setup (Inno Setup 6)
; Example: iscc /DAppSource="C:\\tunuino-stage" /DAppVersion="0.1.0" installer\\TunuinoConsole.iss
#ifndef AppSource
  #error AppSource must point to the deployed Windows application directory
#endif
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

#define AppName "Tunuino"
#define AppExe "Tunuino.exe"

[Setup]
AppId={{CC404250-4B12-4680-8864-31BF9C14CB86}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Tunuino
DefaultDirName={localappdata}\Programs\Tunuino
DefaultGroupName=Tunuino
OutputDir=output
OutputBaseFilename=Tunuino-Setup-{#AppVersion}
Compression=zip
SolidCompression=yes
WizardStyle=modern dark
DisableWelcomePage=no
LicenseFile=..\LICENSE
; Setup always uses English, independently of the Console language.
UsePreviousLanguage=no
ShowLanguageDialog=no
PrivilegesRequired=lowest
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\Console\Assets\tunuino.ico
DisableProgramGroupPage=no
SetupLogging=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel1=Welcome to Tunuino
WelcomeLabel2=Setup will install Tunuino {#AppVersion} on your computer.%n%nPlease close Tunuino before continuing. Your device firmware will not be changed by this installation.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\Firmware\Tunuino-Proteus-0.1.5.firmware"; DestDir: "{app}\Firmware"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "assets\setup-panel.bmp"; Flags: dontcopy
Source: "{#AppSource}\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppSource}\{#AppExe}.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppSource}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Console\Assets\tunuino.ico"; DestDir: "{app}"; DestName: "Tunuino-Desktop.ico"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"; IconFilename: "{app}\Tunuino-Desktop.ico"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; IconFilename: "{app}\Tunuino-Desktop.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent


[Code]
var
  SetupBanner: TBitmapImage;

procedure InitializeWizard;
begin
  if WizardSilent then Exit;
  ExtractTemporaryFile('setup-panel.bmp');
  WizardForm.WizardBitmapImage.Visible := False;
  SetupBanner := TBitmapImage.Create(WizardForm);
  SetupBanner.Parent := WizardForm.WizardBitmapImage.Parent;
  SetupBanner.Bitmap.LoadFromFile(ExpandConstant('{tmp}\setup-panel.bmp'));
  SetupBanner.Stretch := True;
end;

procedure CurPageChanged(CurPageID: Integer);
var
  Margin, W, H: Integer;
begin
  if WizardSilent or (CurPageID <> wpWelcome) then Exit;
  Margin := ScaleX(18);
  W := WizardForm.WelcomePage.ClientWidth - 2 * Margin;
  H := (W * 164) div 760;
  SetupBanner.SetBounds(Margin, ScaleY(14), W, H);
  WizardForm.WelcomeLabel1.AutoSize := False;
  WizardForm.WelcomeLabel1.SetBounds(Margin, SetupBanner.Top + H + ScaleY(14), W, ScaleY(32));
  WizardForm.WelcomeLabel2.AutoSize := False;
  WizardForm.WelcomeLabel2.SetBounds(Margin, WizardForm.WelcomeLabel1.Top + WizardForm.WelcomeLabel1.Height,
    W, WizardForm.WelcomePage.ClientHeight - WizardForm.WelcomeLabel1.Top - WizardForm.WelcomeLabel1.Height - ScaleY(4));
end;
