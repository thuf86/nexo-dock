; Instalador do Nexo Dock (Inno Setup 7, 64 bits). Compile com scripts\compilar.ps1 ou scripts/compilar.sh.
; Instala somente para o usuário atual, sem privilégios de administrador.
;
; Instalação silenciosa: Nexo-Dock-Setup.exe /VERYSILENT [/TEMA=nexo-dark|nexo-light|...|auto] [/POSICAO=Bottom|Top|Left|Right]
;                        [/SUBSTITUIR=1] [/INICIAR=0]
#ifndef Versao
  #define Versao "1.4.0"
#endif

[Setup]
AppId={{6E0D3C1B-4A52-4F0B-9B53-2C7D1E8A9F47}
AppName=Nexo Dock
AppVersion={#Versao}
AppVerName=Nexo Dock {#Versao}
AppPublisher=Nexo Dock
VersionInfoVersion={#Versao}
VersionInfoDescription=Instalador do Nexo Dock
DefaultDirName={autopf}\Nexo Dock
DisableProgramGroupPage=yes
DisableDirPage=auto
DisableWelcomePage=no
PrivilegesRequired=lowest
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename=Nexo-Dock-Setup
SetupIconFile=..\assets\nexodock.ico
UninstallDisplayIcon={app}\NexoDock.exe
UninstallDisplayName=Nexo Dock
WizardStyle=modern
WizardImageFile=lateral-164.png,lateral-328.png
WizardSmallImageFile=logo-55.png,logo-110.png,logo-138.png
Compression=lzma2/ultra64
SolidCompression=yes
CloseApplications=no
SetupLogging=yes

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "iniciar"; Description: "Iniciar o Nexo Dock junto com o Windows"
Name: "areadetrabalho"; Description: "Criar atalho na área de trabalho"; Flags: unchecked

[InstallDelete]
Type: files; Name: "{app}\*.dll"

[Files]
Source: "..\dist\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb,portatil.txt,Dados"

[Icons]
Name: "{autoprograms}\Nexo Dock\Nexo Dock"; Filename: "{app}\NexoDock.exe"
Name: "{autoprograms}\Nexo Dock\Configurações do Nexo Dock"; Filename: "{app}\NexoDock.exe"; Parameters: "--configuracoes"
Name: "{autoprograms}\Nexo Dock\Restaurar interface do Windows"; Filename: "{app}\NexoDock.Recovery.exe"; Comment: "Devolve a barra de tarefas e o menu Iniciar originais"
Name: "{autoprograms}\Nexo Dock\Manual do Nexo Dock"; Filename: "{sys}\notepad.exe"; Parameters: """{app}\MANUAL.md"""
Name: "{autodesktop}\Nexo Dock"; Filename: "{app}\NexoDock.exe"; Tasks: areadetrabalho

[Run]
Filename: "{app}\NexoDock.exe"; Parameters: "{code:ParametrosIniciais}"; StatusMsg: "Aplicando suas escolhas..."; Flags: runhidden waituntilterminated
Filename: "{app}\NexoDock.exe"; Description: "Abrir o Nexo Dock"; Flags: nowait postinstall skipifsilent
; Atualização silenciosa: reabre a dock se ela estava em uso.
Filename: "{app}\NexoDock.exe"; Flags: nowait; Check: ReabrirDock

[UninstallRun]
; Encerra a dock, devolve a barra de tarefas original e remove a inicialização automática.
Filename: "{app}\NexoDock.Recovery.exe"; Parameters: "--desinstalar"; RunOnceId: "RestaurarWindows"; Flags: runhidden waituntilterminated

[Code]
var
  PaginaTema, PaginaPosicao, PaginaBarra: TInputOptionWizardPage;
  JaConfigurado, EstavaAberta: Boolean;

function PastaDados: String;
begin
  Result := ExpandConstant('{localappdata}\NexoDock');
end;

procedure InitializeWizard;
begin
  JaConfigurado := FileExists(PastaDados + '\configuracoes.json');

  PaginaTema := CreateInputOptionPage(wpSelectTasks, 'Tema', 'Escolha a aparência inicial.',
    'Você pode trocar ou personalizar o tema a qualquer momento nas configurações.', True, False);
  PaginaTema.Add('Seguir o Windows (claro ou escuro)');
  PaginaTema.Add('Nexo Dark: grafite elegante');
  PaginaTema.Add('Nexo Light: claro e minimalista');
  PaginaTema.Add('Nexo Glass: vidro translúcido com desfoque');
  PaginaTema.Add('Nexo Minimal: discreto, sem moldura');
  PaginaTema.Add('Nexo Neon: iluminação e destaques coloridos');
  PaginaTema.Add('Nexo Classic: sólido e convencional');
  PaginaTema.SelectedValueIndex := 1;

  PaginaPosicao := CreateInputOptionPage(PaginaTema.ID, 'Posição da dock', 'Em qual lado da tela a dock deve ficar?', '', True, False);
  PaginaPosicao.Add('Inferior');
  PaginaPosicao.Add('Superior');
  PaginaPosicao.Add('Esquerda');
  PaginaPosicao.Add('Direita');
  PaginaPosicao.SelectedValueIndex := 0;

  PaginaBarra := CreateInputOptionPage(PaginaPosicao.ID, 'Barra de tarefas do Windows', 'O Nexo Dock pode funcionar junto com a barra original ou no lugar dela.',
    'Ao substituir, a barra do Windows fica oculta enquanto o Nexo Dock estiver aberto e a tecla Windows abre o Nexo Launcher. ' +
    'Nada é removido do sistema: ao sair ou desinstalar, tudo volta ao normal.' + #13#10#13#10 +
    'Em uma emergência, pressione Ctrl+Alt+Shift+R ou use o atalho "Restaurar interface do Windows" no menu Iniciar.', False, False);
  PaginaBarra.Add('Substituir a barra de tarefas e o menu Iniciar');
end;

{ Em uma atualização, as escolhas do usuário já existem e são mantidas. }
function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := JaConfigurado and ((PageID = PaginaTema.ID) or (PageID = PaginaPosicao.ID) or (PageID = PaginaBarra.ID) or (PageID = wpSelectTasks));
end;

function Tema: String;
begin
  case PaginaTema.SelectedValueIndex of
    0: Result := 'auto';
    2: Result := 'nexo-light';
    3: Result := 'nexo-glass';
    4: Result := 'nexo-minimal';
    5: Result := 'nexo-neon';
    6: Result := 'nexo-classic';
  else
    Result := 'nexo-dark';
  end;
end;

function Posicao: String;
begin
  case PaginaPosicao.SelectedValueIndex of
    1: Result := 'Top';
    2: Result := 'Left';
    3: Result := 'Right';
  else
    Result := 'Bottom';
  end;
end;

function Bit(Valor: Boolean): String;
begin
  if Valor then Result := '1' else Result := '0';
end;

function ParametrosIniciais(Param: String): String;
begin
  Result := '--configurar';
  if JaConfigurado then begin
    { Atualização: nada muda, exceto o que for pedido explicitamente na linha de comando. }
    if ExpandConstant('{param:TEMA}') <> '' then Result := Result + ' --tema=' + ExpandConstant('{param:TEMA}');
    if ExpandConstant('{param:POSICAO}') <> '' then Result := Result + ' --posicao=' + ExpandConstant('{param:POSICAO}');
    if ExpandConstant('{param:SUBSTITUIR}') <> '' then Result := Result + ' --substituir=' + ExpandConstant('{param:SUBSTITUIR}');
    if ExpandConstant('{param:INICIAR}') <> '' then Result := Result + ' --iniciar=' + ExpandConstant('{param:INICIAR}');
    exit;
  end;
  Result := Result + ' --tema=' + ExpandConstant('{param:TEMA|' + Tema + '}');
  Result := Result + ' --posicao=' + ExpandConstant('{param:POSICAO|' + Posicao + '}');
  Result := Result + ' --substituir=' + ExpandConstant('{param:SUBSTITUIR|' + Bit(PaginaBarra.Values[0]) + '}');
  Result := Result + ' --iniciar=' + ExpandConstant('{param:INICIAR|' + Bit(WizardIsTaskSelected('iniciar')) + '}');
  { As perguntas do assistente inicial já foram respondidas aqui; em modo silencioso ele aparece na primeira abertura. }
  if not WizardSilent then Result := Result + ' --assistente=0';
end;

function ReabrirDock: Boolean;
begin
  Result := WizardSilent and EstavaAberta;
end;

{ Fecha uma versão em execução pelo caminho normal, que restaura a barra de tarefas. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Codigo, Tentativas: Integer;
begin
  Result := '';
  if not CheckForMutexes('Local\NexoDock.Instancia') then exit;
  EstavaAberta := True;
  if FileExists(ExpandConstant('{app}\NexoDock.exe')) then
    Exec(ExpandConstant('{app}\NexoDock.exe'), '--sair', '', SW_HIDE, ewWaitUntilTerminated, Codigo);
  Tentativas := 0;
  while CheckForMutexes('Local\NexoDock.Instancia') and (Tentativas < 40) do begin
    Sleep(250);
    Tentativas := Tentativas + 1;
  end;
  if CheckForMutexes('Local\NexoDock.Instancia') then
    Result := 'O Nexo Dock está aberto e não pôde ser encerrado. Feche-o em Configurações > Sobre > Sair e tente novamente.'
  else
    Sleep(1000); { o processo de recuperação termina logo depois da dock }
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and DirExists(PastaDados) and not UninstallSilent then
    if MsgBox('Remover também suas configurações, temas, perfis e backups do Nexo Dock?' + #13#10#13#10 + 'Escolha "Não" para mantê-los em caso de uma nova instalação.',
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(PastaDados, True, True, True);
end;
