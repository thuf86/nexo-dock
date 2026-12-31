; Instalador do Nexo Dock (Inno Setup 7, 64 bits). Compile com scripts\compilar.ps1 ou scripts/compilar.sh.
; Instala somente para o usuário atual, sem privilégios de administrador.
;
; Instalação silenciosa: Nexo-Dock-Setup.exe /VERYSILENT [/TEMA=nexo-dark|nexo-light|...|auto] [/POSICAO=Bottom|Top|Left|Right]
;                        [/SUBSTITUIR=1] [/INICIAR=0]
; Atualização pedida pelo aplicativo: /SILENT /ATUALIZAR=1 [/PORTATIL=1 /DIR=pasta]. A versão anterior é guardada e volta se algo falhar.
#ifndef Versao
  #define Versao "1.5.0"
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
Uninstallable=not Portatil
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
Name: "{autoprograms}\Nexo Dock\Nexo Dock"; Filename: "{app}\NexoDock.exe"; Check: not Portatil
Name: "{autoprograms}\Nexo Dock\Configurações do Nexo Dock"; Filename: "{app}\NexoDock.exe"; Parameters: "--configuracoes"; Check: not Portatil
Name: "{autoprograms}\Nexo Dock\Restaurar interface do Windows"; Filename: "{app}\NexoDock.Recovery.exe"; Comment: "Devolve a barra de tarefas e o menu Iniciar originais"; Check: not Portatil
Name: "{autoprograms}\Nexo Dock\Manual do Nexo Dock"; Filename: "{sys}\notepad.exe"; Parameters: """{app}\MANUAL.md"""; Check: not Portatil
Name: "{autodesktop}\Nexo Dock"; Filename: "{app}\NexoDock.exe"; Tasks: areadetrabalho; Check: not Portatil

[Run]
Filename: "{app}\NexoDock.exe"; Description: "Abrir o Nexo Dock"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Encerra a dock, devolve a barra de tarefas original e remove a inicialização automática.
Filename: "{app}\NexoDock.Recovery.exe"; Parameters: "--desinstalar"; RunOnceId: "RestaurarWindows"; Flags: runhidden waituntilterminated

[Code]
var
  PaginaTema, PaginaPosicao, PaginaBarra: TInputOptionWizardPage;
  JaConfigurado, EstavaAberta, Concluida: Boolean;
  Pasta, Copia, VersaoAnterior: String;

const
  ChaveDesinstalar = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E0D3C1B-4A52-4F0B-9B53-2C7D1E8A9F47}_is1';

function Portatil: Boolean;
begin
  Result := ExpandConstant('{param:PORTATIL|0}') = '1';
end;

{ A 1.4.0 e anteriores não enviam /ATUALIZAR; são reconhecidas pela pasta em que baixam o instalador. }
function PedidaPeloAplicativo: Boolean;
begin
  Result := (ExpandConstant('{param:ATUALIZAR|0}') = '1') or (Pos('NexoDockAtualizacao', ExpandConstant('{srcexe}')) > 0);
end;

function PastaDados: String;
begin
  Result := ExpandConstant('{localappdata}\NexoDock');
end;

function SetEnvironmentVariable(Nome, Valor: String): Boolean;
external 'SetEnvironmentVariableW@kernel32.dll stdcall';

function SetErrorMode(Modo: LongWord): LongWord;
external 'SetErrorMode@kernel32.dll stdcall';

{ Um programa danificado deve apenas devolver um erro ao instalador, sem abrir janelas do .NET ou do Windows. }
function InitializeSetup: Boolean;
begin
  SetEnvironmentVariable('DOTNET_DISABLE_GUI_ERRORS', '1');
  SetErrorMode(3); { SEM_FAILCRITICALERRORS e SEM_NOGPFAULTERRORBOX, herdados pelos programas iniciados aqui }
  Result := True;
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

function ParametrosIniciais: String;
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

{ Antivírus e indexadores seguram arquivos por instantes: insiste por até 10 s em cada um. }
function CopiarArquivo(Origem, Destino: String): Boolean;
var
  Tentativas: Integer;
begin
  Tentativas := 0;
  Result := CopyFile(Origem, Destino, False);
  while not Result and (Tentativas < 20) do begin
    Sleep(500);
    Tentativas := Tentativas + 1;
    Result := CopyFile(Origem, Destino, False);
  end;
  if not Result then Log('Não foi possível copiar ' + Origem);
end;

function CopiarPasta(Origem, Destino: String; Insistir: Boolean): Boolean;
var
  Item: TFindRec;
begin
  Result := ForceDirectories(Destino);
  if Result and FindFirst(Origem + '\*', Item) then
    try
      repeat
        if (Item.Name = '.') or (Item.Name = '..') then continue;
        if Item.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then begin
          { Os dados da versão portátil não são tocados pela atualização. }
          if CompareText(Item.Name, 'Dados') <> 0 then
            Result := CopiarPasta(Origem + '\' + Item.Name, Destino + '\' + Item.Name, Insistir) and Result;
        end else
          Result := CopiarArquivo(Origem + '\' + Item.Name, Destino + '\' + Item.Name) and Result;
      until not (Result or Insistir) or not FindNext(Item);
    finally
      FindClose(Item);
    end;
end;

{ O programa novo precisa abrir e gravar um arquivo. Há um prazo: uma versão que trava não pode prender o instalador. }
function InstalacaoFunciona: Boolean;
var
  Codigo, Tentativas: Integer;
  Prova: String;
begin
  Prova := ExpandConstant('{tmp}\prova.txt');
  Result := Exec(Pasta + '\NexoDock.exe', '--verificar-instalacao="' + Prova + '"', Pasta, SW_HIDE, ewNoWait, Codigo);
  Tentativas := 0;
  while Result and not FileExists(Prova) and (Tentativas < 360) do begin
    Sleep(250);
    Tentativas := Tentativas + 1;
  end;
  Result := Result and FileExists(Prova);
  if Result then begin
    Log('O programa instalado abriu corretamente.');
    Sleep(500);
  end else begin
    Log('O programa instalado não abriu no prazo.');
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM NexoDock.exe', '', SW_HIDE, ewWaitUntilTerminated, Codigo);
    Sleep(1000);
  end;
end;

procedure VoltarVersaoAnterior;
begin
  if Copia = '' then exit;
  Log('Restaurando a versão anterior de ' + Copia);
  if not CopiarPasta(Copia, Pasta, True) then begin
    { A cópia é mantida: ainda pode ser usada manualmente. }
    Log('A versão anterior não pôde ser restaurada por completo.');
    Copia := '';
    exit;
  end;
  if (VersaoAnterior <> '') and not Portatil then
    RegWriteStringValue(HKCU, ChaveDesinstalar, 'DisplayVersion', VersaoAnterior);
  DelTree(Copia, True, True, True);
  Copia := '';
end;

{ Primeiro a prova de que o programa abre; só então as escolhas do usuário são gravadas por ele. }
procedure CurStepChanged(CurStep: TSetupStep);
var
  Codigo: Integer;
begin
  if CurStep <> ssPostInstall then exit;
  Concluida := InstalacaoFunciona;
  if Concluida then begin
    if not Portatil then
      Exec(Pasta + '\NexoDock.exe', ParametrosIniciais, Pasta, SW_HIDE, ewWaitUntilTerminated, Codigo);
    exit;
  end;
  VoltarVersaoAnterior;
  if not WizardSilent then
    MsgBox('A nova versão não pôde ser iniciada. A versão anterior, se havia uma, foi restaurada.', mbError, MB_OK);
end;

{ Último passo, com sucesso, falha ou cancelamento: a dock que estava em uso sempre volta. }
procedure DeinitializeSetup;
var
  Codigo: Integer;
  Aviso: String;
begin
  if Pasta = '' then exit; { nada chegou a ser alterado }
  if not Concluida then VoltarVersaoAnterior;
  if Copia <> '' then DelTree(Copia, True, True, True);
  if not (EstavaAberta or PedidaPeloAplicativo) or not (WizardSilent or not Concluida) then exit;
  if Concluida then Aviso := '--atualizado' else Aviso := '--atualizacao-falhou';
  if FileExists(Pasta + '\NexoDock.exe') then
    Exec(Pasta + '\NexoDock.exe', Aviso, Pasta, SW_SHOWNORMAL, ewNoWait, Codigo);
end;

{ Fecha uma versão em execução pelo caminho normal, que restaura a barra de tarefas. }
function FecharDock: String;
var
  Codigo, Tentativas: Integer;
begin
  Result := '';
  if CheckForMutexes('Local\NexoDock.Instancia') then begin
    EstavaAberta := True;
    if FileExists(ExpandConstant('{app}\NexoDock.exe')) then
      Exec(ExpandConstant('{app}\NexoDock.exe'), '--sair', '', SW_HIDE, ewWaitUntilTerminated, Codigo);
    Tentativas := 0;
    while CheckForMutexes('Local\NexoDock.Instancia') and (Tentativas < 40) do begin
      Sleep(250);
      Tentativas := Tentativas + 1;
    end;
    if CheckForMutexes('Local\NexoDock.Instancia') then begin
      Result := 'O Nexo Dock está aberto e não pôde ser encerrado. Feche-o em Configurações > Sobre > Sair e tente novamente.';
      exit;
    end;
  end;
  if EstavaAberta or PedidaPeloAplicativo then
    Sleep(1500); { o processo de recuperação termina logo depois da dock }
end;

{ Fecha a dock e guarda a versão instalada antes de qualquer arquivo ser trocado. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := FecharDock;
  if Result <> '' then exit;
  Pasta := ExpandConstant('{app}');
  if not FileExists(Pasta + '\NexoDock.exe') then exit;
  RegQueryStringValue(HKCU, ChaveDesinstalar, 'DisplayVersion', VersaoAnterior);
  if Portatil then Copia := Pasta + '\Dados\versao-anterior' else Copia := PastaDados + '\versao-anterior';
  DelTree(Copia, True, True, True);
  if not CopiarPasta(Pasta, Copia, False) then begin
    DelTree(Copia, True, True, True);
    Copia := '';
    Result := 'Não há espaço em disco para guardar a versão atual. Libere espaço e tente novamente.';
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and DirExists(PastaDados) and not UninstallSilent then
    if MsgBox('Remover também suas configurações, temas, perfis e backups do Nexo Dock?' + #13#10#13#10 + 'Escolha "Não" para mantê-los em caso de uma nova instalação.',
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(PastaDados, True, True, True);
end;
