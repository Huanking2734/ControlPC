
#define MyAppName "ControlPC"
#define MyAppVersion "0.3.0"

[Setup]
AppId={{A72B3E61-6F24-4D88-9B32-CC9B45A12030}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
DefaultDirName={autopf}\ControlPC
DefaultGroupName=ControlPC
OutputDir=Instalador
OutputBaseFilename=ControlPC-Setup-0.3.0
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "WindowsAgent\bin\Release\net10.0-windows\win-x64\publish\*"; DestDir: "{app}\Agent"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "ControlPC.Desktop\bin\Release\net10.0-windows\win-x64\publish\*"; DestDir: "{app}\Desktop"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{group}\ControlPC Desktop"; Filename: "{app}\Desktop\ControlPC.Desktop.exe"
Name: "{autodesktop}\ControlPC"; Filename: "{app}\Desktop\ControlPC.Desktop.exe"

[Code]
var
  CodigoResultado: Integer;

procedure CurStepChanged(CurStep: TSetupStep);
var
  RutaAgente: string;
  Parametros: string;
begin
  if CurStep = ssPostInstall then
  begin
    RutaAgente := ExpandConstant('{app}\Agent\ControlPC.Agent.exe');

    Parametros := 'create ControlPC binPath= "' + RutaAgente +
      '" start= auto DisplayName= "ControlPC Agent"';

    if not Exec(ExpandConstant('{sys}\sc.exe'), Parametros, '', SW_HIDE,
      ewWaitUntilTerminated, CodigoResultado) then
      RaiseException('No se pudo crear el servicio ControlPC.');

    if CodigoResultado <> 0 then
      RaiseException('No se pudo registrar el servicio. Codigo: ' +
        IntToStr(CodigoResultado));

    if not Exec(ExpandConstant('{sys}\netsh.exe'),
      'advfirewall firewall add rule name="ControlPC Agent 5055" dir=in action=allow protocol=TCP localport=5055 remoteip=localsubnet profile=private',
      '', SW_HIDE, ewWaitUntilTerminated, CodigoResultado) then
      RaiseException('No se pudo configurar el firewall.');

    if CodigoResultado <> 0 then
      RaiseException('Error al configurar el firewall.');

    Exec(ExpandConstant('{sys}\sc.exe'), 'start ControlPC', '', SW_HIDE,
      ewWaitUntilTerminated, CodigoResultado);
  end;
end;
