# Nexo Dock: memória do projeto

Dock para Windows 10/11 que pode substituir a barra de tarefas e o menu Iniciar, sempre de forma reversível. Leia antes de mudar qualquer coisa. Responda e escreva a interface em português do Brasil.

## Situação

- **1.4.0** foi a última versão distribuída antes das Releases (instalador no commit `98b1fb6`).
- **1.5.0**: atualização com um clique pelo GitHub. Desenvolvida e testada na branch `atualizacoes-github`. Para saber se já saiu, veja as [Releases](https://github.com/thuf86/nexo-dock/releases). Se não saiu, falta: cadastrar o segredo `NEXO_DOCK_UPDATE_PRIVATE_KEY`, levar a branch para a `main` e criar a tag `v1.5.0`.
- Quem tem a 1.4.0 precisa instalar a 1.5.0 uma vez pelo instalador; depois basta o botão.

Atualize esta seção a cada versão. Mudanças por versão: `docs/HISTORICO.md`. Pedido original: `docs/PROMPT.md`.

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

- Configurações em `%LocalAppData%\NexoDock\configuracoes.json`, com `CurrentSchema = 3`. Ao mudar o formato, aumente o número e escreva a migração em `SettingsStore.cs`.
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
- Caminhos com `\` dentro de um zip se comportam de modo diferente no Linux e no Windows. Confie no resultado do Windows.

## Ideias e pendências

- Conferir em computadores reais a lista de `docs/VALIDACAO.md` (reinício, vários monitores, jogos em tela cheia, Microsoft Store).
- Assinatura digital do instalador, para reduzir o aviso do SmartScreen (`compilar.ps1 -Certificado`).
- Reduzir o tamanho do instalador, hoje com cerca de 56 MB.
