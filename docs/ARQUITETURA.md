# Arquitetura

## Decisões

| Tema | Escolha | Motivo |
|---|---|---|
| Plataforma | .NET 10 LTS, C#, WPF, Win32 | Suporte longo, janelas translúcidas por pixel e acesso direto às APIs necessárias. WinUI 3 não oferece bem janelas em camadas sem moldura |
| Distribuição | Autocontida, x64, ReadyToRun | Não exige instalar o .NET e reduz a compilação na abertura |
| Dependências | Só `System.Data.OleDb` (Microsoft), para o índice do Windows Search | Superfície pequena de manutenção e segurança |
| Dados | JSON com gravação atômica | Volume pequeno, legível e fácil de exportar. SQLite não traria ganho |
| Instalador | Inno Setup 7, por usuário | Sem administrador, desinstalação completa |

## Projetos

```
src/NexoDock.Core       Regras sem Windows: modelos, layout, visibilidade, temas, busca, backup, atualização (testável em qualquer sistema)
src/NexoDock.Windows    Chamadas ao Windows: barra, monitores, janelas, atalhos, ícones, áudio, desfoque
src/NexoDock.App        Interface WPF: dock, launcher, widgets, configurações, assistente
src/NexoDock.Recovery   Processo de recuperação, sem WPF
tests/                  Testes de unidade do Core
installer/  scripts/    Instalador e compilação
```

`Core` não conhece as outras camadas; `Windows` depende de `Core`; `App` e `Recovery` dependem das duas.

## Como funciona

**Estado.** `AppSettings` é uma árvore observável. `GraphObserver` detecta qualquer mudança, a interface se atualiza na hora e a gravação ocorre com um pequeno atraso. Por isso nada exige reinício.

**Desenho da dock.** `DockSurface` é um único elemento com um `DrawingVisual` por item. Ampliar e mover altera só transformações; as imagens não são redesenhadas. O laço de animação se inscreve em `CompositionTarget.Rendering` apenas enquanto há movimento. `DockLayoutEngine`, em `Core`, calcula posições sem alocar memória por quadro.

**Janela.** A dock é uma janela em camadas dimensionada para o maior tamanho ampliado, então não é redimensionada durante a animação. O desfoque fica em outra janela, atrás, porque o Windows não o aplica a janelas em camadas.

**Visibilidade.** `VisibilityController` é uma máquina de estados pura (ponteiro, borda, sobreposição, tela cheia). A borda da tela tem uma faixa de 2 px que recebe o ponteiro, sem leitura contínua do mouse. Mudanças de janela chegam por `SetWinEventHook`.

**Substituição da barra.** O estado original é gravado em disco **antes** da mudança. Depois a barra é ocultada com `ShowWindow` e o espaço dela é liberado com `SHAppBarMessage`. Sem o processo de recuperação ativo, a substituição é recusada. Se o Explorer reiniciar, a mensagem `TaskbarCreated` refaz a operação.

**Tecla Windows.** Um gancho de teclado de baixo nível, em thread própria, reconhece a tecla pressionada sozinha e injeta uma tecla sem função para o menu Iniciar não abrir. O gancho morre com o processo.

**Recuperação.** `NexoDock.Recovery.exe --vigiar <pid>` espera a dock terminar, consulta a cada 5 s se ela congelou e, em falha, restaura a barra. A saída normal (inclusive logoff e desligamento) é avisada por um evento nomeado, porque o código de saída não distingue uma saída limpa de um encerramento forçado. `CrashLoopGuard` decide entre reabrir, abrir em modo seguro ou parar.

**Ícones.** Extraídos em uma thread própria, guardados em memória e em disco (PNG de 128 px), com chave que inclui tamanho e data do arquivo.

**Atualizações.** `UpdateFlow` (interface) → `Updater` (rede e disco) → `UpdateVerifier` (regras). O manifesto vem do endereço fixo `releases/latest/download/atualizacao.json` e é assinado com ECDSA P-256; a chave pública está embutida. `Signature` cobre versão, endereço e SHA-256, no formato aceito desde a 1.0.0; `NotesSignature` cobre também as notas. O instalador recebe `/SILENT /ATUALIZAR=1`, encerra a dock pelo caminho normal, guarda a versão atual em `versao-anterior`, troca os arquivos e executa `NexoDock.exe --verificar-instalacao`. Se ele não provar em 90 s que abriu, a cópia volta. Nos dois casos a dock é reaberta. A chave privada só existe no segredo do GitHub Actions.

## Segurança

- Manifesto `asInvoker`: a dock nunca pede elevação. Abrir algo como administrador usa o UAC e uma confirmação própria.
- `TargetValidator` verifica destinos, extensões executáveis em locais de rede e esquemas de endereço antes de abrir.
- Registros e backups são locais; os registros são limitados em tamanho.

## Estender

- **Widget:** novo valor em `WidgetKind`, entrada em `WidgetCatalog`, estado em `WidgetView.Update` e, se preciso, coleta em `WidgetData`.
- **Tema de fábrica:** nova definição em `ThemeCatalog`.
- **Migração:** `SettingsNormalizer` corrige limites e versões antigas; aumente `Schema` ao mudar o formato.

## Linha de comando

| Parâmetro | Função |
|---|---|
| `--configuracoes`, `--sair` | Fala com a instância aberta |
| `--modo-seguro` | Abre sem integrações |
| `--configurar --tema= --posicao= --iniciar= --substituir= --assistente=` | Grava escolhas e termina (usado pelo instalador) |
| `--diagnostico [--testar-barra]` | Executa o autoteste e grava `logs/diagnostico.md`; sai com 2 se algo falhar |
