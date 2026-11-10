
#define MyAppName "ControlPC"
#define MyAppVersion "0.3.1"
#define MyAppPublisher "ControlPC"

[Setup]
AppId={{A72B3E61-6F24-4D88-9B32-CC9B45A12030}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\ControlPC
DefaultGroupName=ControlPC
OutputDir=Instalador
OutputBaseFilename=ControlPC-Setup-0.3.1
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\Desktop\ControlPC.Desktop.exe

[Dirs]
Name: "{app}\Agent"
Name: "{app}\Desktop"

[Files]
Source: "WindowsAgent\bin\Release\net10.0-windows\win-x64\publish\*"; DestDir: "{app}\Agent"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "ControlPC.Desktop\bin\Release\net10.0-windows\win-x64\publish\*"; DestDir: "{app}\Desktop"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{group}\ControlPC Desktop"; Filename: "{app}\Desktop\ControlPC.Desktop.exe"
Name: "{autodesktop}\ControlPC"; Filename: "{app}\Desktop\ControlPC.Desktop.exe"

[Code]
var
  ResultCode: Integer;

procedure EjecutarComando(const Archivo, Parametros: string);
begin
  if not Exec(Archivo, Parametros, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    RaiseException('No se pudo ejecutar: ' + Archivo);

  if ResultCode <> 0 then
    RaiseException('Error al ejecutar ' + Archivo +
      '. Codigo: ' + IntToStr(ResultCode));
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  RutaAgente: string;
  Parametros: string;
  ServicioExiste: Boolean;
begin
  if CurStep = ssPostInstall then
  begin
    RutaAgente := ExpandConstant('{app}\Agent\ControlPC.Agent.exe');

    { Detener el servicio anterior si existe }
    Exec(ExpandConstant('{sys}\sc.exe'), 'stop ControlPC', '', SW_HIDE,
      ewWaitUntilTerminated, ResultCode);

    Sleep(2000);

    { Intentar actualizar el servicio existente }
    Parametros := 'config ControlPC binPath= "' + RutaAgente +
      '" start= auto DisplayName= "ControlPC Agent"';

    ServicioExiste := Exec(ExpandConstant('{sys}\sc.exe'), Parametros, '',
      SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);

    { Si no existe, crearlo }
    if not ServicioExiste then
    begin
      Parametros := 'create ControlPC binPath= "' + RutaAgente +
        '" start= auto DisplayName= "ControlPC Agent"';

      EjecutarComando(ExpandConstant('{sys}\sc.exe'), Parametros);
    end;

    { Configurar firewall }
    EjecutarComando(
      ExpandConstant('{sys}\netsh.exe'),
      'advfirewall firewall add rule name="ControlPC Agent 5055" dir=in action=allow protocol=TCP localport=5055 remoteip=localsubnet profile=private'
    );

    { Iniciar el servicio }
    EjecutarComando(ExpandConstant('{sys}\sc.exe'), 'start ControlPC');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Codigo: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    Exec(ExpandConstant('{sys}\sc.exe'), 'stop ControlPC', '', SW_HIDE,
      ewWaitUntilTerminated, Codigo);
    Sleep(2000);

    Exec(ExpandConstant('{sys}\sc.exe'), 'delete ControlPC', '', SW_HIDE,
      ewWaitUntilTerminated, Codigo);

    Exec(ExpandConstant('{sys}\netsh.exe'),
      'advfirewall firewall delete rule name="ControlPC Agent 5055"',
      '', SW_HIDE, ewWaitUntilTerminated, Codigo);
  end;
end;
