# Nexo Dock: memória do projeto

Dock para Windows 10/11 que pode substituir a barra de tarefas e o menu Iniciar, sempre de forma reversível. Leia antes de mudar qualquer coisa. Responda e escreva a interface em português do Brasil.

## Situação

Atualizado em 01/01/2027. Confira antes de confiar: [Releases](https://github.com/thuf86/nexo-dock/releases) e [Actions](https://github.com/thuf86/nexo-dock/actions).

- **1.4.0**: última versão distribuída, na `main` (código e `instalador/Nexo-Dock-Setup.exe`).
- **1.5.0**: atualização com um clique pelo GitHub. Pronta na branch `atualizacoes-github`, **ainda não publicada**. O fluxo do GitHub Actions passou inteiro no Windows real.
- **1.6.0**: destaque no ícone dos aplicativos abertos, ícones mais nítidos, botão Restaurar configurações padrão e menos trabalho em segundo plano. Pronta na branch `destaque-aplicativos-abertos`, que já inclui a 1.5.0, **ainda não publicada**. O instalador de teste sai em Actions → Artifacts.
- A `main` ainda não tem o workflow, o `docs/PUBLICAR.md` nem o botão novo: tudo isso está na branch.

### Para publicar a 1.6.0 (leva a 1.5.0 junto), nesta ordem

1. O dono cadastra o segredo `NEXO_DOCK_UPDATE_PRIVATE_KEY` em Settings → Secrets and variables → Actions. O Claude não consegue ver nem criar segredos; peça a confirmação.
2. Levar `destaque-aplicativos-abertos` para a `main`. Este arquivo existe nas duas: mantenha a versão mais nova.
3. Criar e enviar a tag `v1.6.0` e acompanhar os três trabalhos: `compilar`, `publicar` e `confirmar`.
4. Conferir o manifesto em `releases/latest/download/atualizacao.json` e o resultado de `confirmar`, que atualiza a 1.4.0 pelo botão com o download real. **Essa parte nunca rodou**, porque depende da primeira Release.
5. Atualizar esta seção e apagar a branch.

Quem tem a 1.4.0 precisa instalar a 1.5.0 uma vez pelo instalador; depois basta o botão. Na 1.5.0 o instalador sai da pasta `instalador/` e passa a ficar nas Releases.

Mudanças por versão: `docs/HISTORICO.md`. Pedido original: `docs/PROMPT.md`.

## Padrões obrigatórios

**A cada construção nova, siga [`docs/PADROES.md`](docs/PADROES.md)**: interface, textos, código, testes e publicação iguais aos que já existem. Leia esse arquivo antes de escrever código. Resumo: reutilizar as peças prontas, opções em Configurações, português simples, cores só pelos recursos `Nx.*`, teste de verdade antes de dizer que está pronto e memória atualizada no fim.

## Regras do dono do projeto

- Não encerrar o Explorer de forma permanente, não remover nem alterar partes protegidas do Windows e não exigir administrador.
- Nada de botões sem função, recursos simulados ou metas declaradas sem medição.
- Tudo local: sem conta, anúncios ou telemetria. A única conexão é a atualização, quando a pessoa clica.
- Opções ficam em **Configurações**, não na dock nem no menu dela.
- Tudo o que aparece na dock (logotipo, lupa, relógio, áudio, separadores) pode ser ligado ou desligado.
- Em tela cheia ou maximizado a dock some, aparece com o mouse na borda e volta quando o programa fecha.
- Atualizações: só o botão "Verificar atualizações", em Configurações → Sobre. Sem campos de endereço, canais ou tela própria.
- Atualizar nunca pode apagar preferências.
- Não publicar neste repositório nada de outras versões do produto, nem capturas do computador pessoal do dono sem autorização. O repositório é público.
- Licença: MIT com Commons Clause. Pode usar e modificar, não pode vender. Não chamar de "open source".

## Código

.NET 10, WPF, Inno Setup 7. Detalhes em `docs/ARQUITETURA.md`.

| Pasta | Conteúdo |
|---|---|
| `src/NexoDock.Core` | Regras sem Windows, testáveis em qualquer sistema |
| `src/NexoDock.Windows` | Win32: barra de tarefas, janelas, ícones, monitores |
| `src/NexoDock.App` | Interface; `Services/Nx.cs` liga tudo |
| `src/NexoDock.Recovery` | Processo separado que devolve a barra se a dock falhar |
| `installer/NexoDock.iss` | Instalador, cópia da versão anterior e volta automática |

- Configurações em `%LocalAppData%\NexoDock\configuracoes.json`, com `CurrentSchema = 4`. Ao mudar o formato, aumente o número e escreva a migração em `SettingsStore.cs`.
- Atualização: `UpdateFlow` → `Updater` → `UpdateVerifier`. Não mude o conteúdo coberto por `Signature`: versões antigas dependem dele.

## Compilar, testar e publicar

- Testes: `dotnet test tests/NexoDock.Core.Tests`
- Windows: `scripts/compilar.ps1`. Linux: `scripts/compilar.sh`.
- Todo envio roda em um Windows real no GitHub Actions: testes, atualização da versão anterior, volta após falha e clique no botão. Só tag `vX.Y.Z` ou "Run workflow" publica.
- Publicar: `docs/PUBLICAR.md`. Versão em `Directory.Build.props`, notas em `docs/HISTORICO.md`.

## Chave de atualização

A chave privada original fica com o dono e no segredo do GitHub. Nunca coloque no repositório, em logs ou no chat, e nunca troque o par: quem já usa o programa deixaria de receber atualizações.

## Aprendizados

- O Wine serve para telas e fluxo, mas não implementa ECDSA, não avisa maximização e desenha errado com área de trabalho virtual. Para fotos, use sem ela e com um compositor (picom).
- `PollObstruction` consulta a cada 600 ms porque nem toda maximização gera aviso.
- Espere a dock terminar antes de reabri-la: a segunda instância só avisa a primeira e sai.
- No instalador, a ordem importa: primeiro provar que o programa novo abre (`--verificar-instalacao`), depois gravar escolhas. A prova tem prazo de 90 s.
- A restauração da versão anterior insiste em cada arquivo ocupado, porque antivírus e depuradores os seguram por instantes.
- A 1.4.0 só é reconhecida pelo instalador novo por causa da pasta temporária `NexoDockAtualizacao*`. Não mude esse nome.
- Caminhos com `\` dentro de um zip se comportam de modo diferente no Linux e no Windows. Confie no resultado do Windows.

- Ícones: o Windows pode devolver imagens sem alfa pré-multiplicado, o que deixa pontos claros nas bordas. Tudo passa por `IconOptics` (Core), que corrige, reduz e equilibra o tamanho. Mudou a preparação, aumente `CacheVersion` em `IconService`.
- Eventos de janela chegam sem parar (títulos de navegador e música). `Relayout` só redesenha se a dock mudou de tamanho ou lugar; não volte a invalidar tudo ali.
- `scripts/testar-destaque.ps1` e `scripts/medir-desempenho.ps1` rodam no GitHub Actions; fotos e tabela ficam no artefato `fotos`.

## Ideias e pendências

- Decisão do dono: incluir ou não as duas capturas do Windows dele, que mostram programas instalados.
- Testar a atualização com o disco realmente cheio; até agora só a mensagem foi conferida.
- Conferir em computadores reais a lista de `docs/VALIDACAO.md` (reinício, vários monitores, jogos em tela cheia, Microsoft Store).
- Assinatura digital do instalador, para reduzir o aviso do SmartScreen (`compilar.ps1 -Certificado`).
- CPU em repouso: na 1.6.0 ficou um pouco acima da 1.4.0 (`docs/DESEMPENHO.md`). Repetir a medida com mais tempo antes de concluir.
- Ícones, próximos passos: buscar a versão grande de ícones antigos de baixa resolução.
- Reduzir o tamanho do instalador, hoje com cerca de 56 MB.

## Como manter esta memória

Ao terminar uma melhoria, atualize a situação, as pendências e os aprendizados. O repositório é público: nada de e-mails, chaves, senhas ou dados do computador do dono.
