; Instalador do Analisador LoL — criado por Guilherme Silvestrini (github.com/devsilvver)
; Compilar: ISCC.exe AnalisadorLoL.iss  (gera Saida\AnalisadorLoL-Instalador-<versão>.exe)

#define AppName "Analisador LoL"
#ifndef AppVersion
  #define AppVersion "1.6.2"
#endif
#define Author "Guilherme Silvestrini"
#define AuthorUrl "https://github.com/devsilvver"
#define AppExe "AnalisadorLoL.exe"
; Atualização automática: o app roda este instalador com /VERYSILENT /ESPERAR=<pid do app> /ABRIR=janela|bandeja.
; Compilar com /DTeste gera um instalador só para testes (outro AppId, outra trava, sem início com o Windows nem atalhos),
; que nunca mexe no app de verdade do PC.
#ifdef Teste
  #undef AppName
  #define AppName "Analisador LoL (teste)"
  #define AppId "{{6C1F3B7A-2E4D-4F1B-9A7E-8D3C5B2A1F91}"
  #define Mutex "AnalisadorLoL_instancia_unica_demo"
  #define OutName "AnalisadorLoL-Teste-" + AppVersion
#else
  #define AppId "{{6C1F3B7A-2E4D-4F1B-9A7E-8D3C5B2A1F90}"
  #define Mutex "AnalisadorLoL_instancia_unica"
  #define OutName "AnalisadorLoL-Instalador-" + AppVersion
#endif

[Setup]
AppId={#AppId}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#Author}
AppPublisherURL={#AuthorUrl}
AppSupportURL={#AuthorUrl}
AppCopyright=© 2026 {#Author}
AppComments=Assistente leve para League of Legends — criado por {#Author}
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#Author}
VersionInfoCopyright=© 2026 {#Author}
VersionInfoDescription=Instalador do {#AppName} — criado por {#Author}
VersionInfoProductName={#AppName}
; Instala só para o usuário: não pede administrador
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=yes
DisableWelcomePage=no
InfoBeforeFile=creditos.txt
SetupIconFile=..\assets\icone.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName} (por {#Author})
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir=Saida
OutputBaseFilename={#OutName}
; Se o programa estiver aberto, o instalador pede para fechá-lo
AppMutex={#Mutex}
CloseApplications=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Messages]
ptbr.WelcomeLabel1=Bem-vindo ao instalador do [name]
ptbr.WelcomeLabel2=Este assistente vai instalar o [name/ver] no seu computador.%n%nCriado por Guilherme Silvestrini%ngithub.com/devsilvver%n%nUm assistente leve para League of Legends: sugestões de campeões, counters, runas, builds e informações da partida em tempo real.
ptbr.FinishedHeadingLabel=Instalação concluída
ptbr.FinishedLabel=O [name] foi instalado.%n%nEle fica na bandeja do Windows (perto do relógio) e o Ctrl+X mostra ou esconde o programa durante o jogo.%n%nCriado por Guilherme Silvestrini — github.com/devsilvver%nBom jogo!
ptbr.InfoBeforeLabel=Sobre o programa e os créditos:
ptbr.InfoBeforeClickLabel=Quando estiver pronto, clique em Avançar.

#ifndef Teste
[Tasks]
Name: "desktopicon"; Description: "Criar um atalho na área de trabalho"; GroupDescription: "Atalhos:"
#endif

[Files]
Source: "app\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "creditos.txt"; DestDir: "{app}"; DestName: "Créditos.txt"; Flags: ignoreversion

#ifndef Teste
[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "Criado por {#Author}"
Name: "{group}\Créditos"; Filename: "{app}\Créditos.txt"
Name: "{group}\Desinstalar o {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon; Comment: "Criado por {#Author}"

[Registry]
#endif

#ifndef Teste
; Inicia com o Windows, já escondido na bandeja (dá para desligar em Ajustes). Sai ao desinstalar.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "AnalisadorLoL"; ValueData: """{app}\{#AppExe}"" --bandeja"; Flags: uninsdeletevalue
#endif

[Run]
Filename: "{app}\{#AppExe}"; Description: "Abrir o {#AppName} agora"; Flags: nowait postinstall skipifsilent
; Atualização automática (silenciosa): reabre o app já na versão nova, na janela ou escondido na bandeja
Filename: "{app}\{#AppExe}"; Parameters: "--atualizado"; Flags: nowait; Check: AbrirDepois('janela')
Filename: "{app}\{#AppExe}"; Parameters: "--atualizado --bandeja"; Flags: nowait; Check: AbrirDepois('bandeja')

#ifndef Teste
[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM {#AppExe} /F"; Flags: runhidden; RunOnceId: "FecharAnalisador"
#endif

[Code]
// Atualização automática: espera o app (que chamou o instalador) terminar de fechar antes de trocar o executável.
function OpenProcess(Access: Cardinal; Inherit: Boolean; Pid: Cardinal): THandle; external 'OpenProcess@kernel32.dll stdcall';
function WaitForSingleObject(Handle: THandle; Ms: Cardinal): Cardinal; external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean; external 'CloseHandle@kernel32.dll stdcall';

function InitializeSetup: Boolean;
var Pid: Integer; H: THandle;
begin
  Result := True;
  Pid := StrToIntDef(ExpandConstant('{param:ESPERAR|0}'), 0);
  if Pid > 0 then
  begin
    H := OpenProcess($00100000 { SYNCHRONIZE }, False, Pid);
    if H <> 0 then
    begin
      WaitForSingleObject(H, 30000);
      CloseHandle(H);
    end;
  end;
end;

function AbrirDepois(Modo: String): Boolean;
begin
  Result := WizardSilent and (CompareText(ExpandConstant('{param:ABRIR|}'), Modo) = 0);
end;

// O programa usa o Microsoft Edge WebView2 (já vem no Windows 10/11 atualizado). Se faltar, oferece o download oficial.
function WebView2Instalado: Boolean;
var v: String;
begin
  Result := RegQueryStringValue(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', v)
         or RegQueryStringValue(HKCU, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', v);
  Result := Result and (v <> '') and (v <> '0.0.0.0');
end;

procedure CurStepChanged(CurStep: TSetupStep);
var Erro: Integer;
begin
  if (CurStep = ssPostInstall) and (not WebView2Instalado) and (not WizardSilent) then
    if MsgBox('O Analisador LoL precisa do Microsoft Edge WebView2, que não foi encontrado neste computador.' + #13#10#13#10 +
              'Deseja abrir a página oficial da Microsoft para baixá-lo?', mbConfirmation, MB_YESNO) = IDYES then
      ShellExec('open', 'https://go.microsoft.com/fwlink/p/?LinkId=2124703', '', '', SW_SHOWNORMAL, ewNoWait, Erro);
end;
