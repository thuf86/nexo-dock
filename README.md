# Nexo Dock

Dock para Windows 10 e 11 com launcher próprio, widgets, grupos, perfis e temas. Pode funcionar junto com a barra de tarefas ou no lugar dela, sempre de forma reversível.

![Nexo Dock na área de trabalho](docs/imagens/ampliacao-ao-passar-o-mouse.png)

## Começar

| Quero | Arquivo |
|---|---|
| Instalar | [`Nexo-Dock-Setup.exe`](https://github.com/thuf86/nexo-dock/releases/latest/download/Nexo-Dock-Setup.exe) (sem administrador) |
| Usar sem instalar | [`Nexo-Dock-Portatil.zip`](https://github.com/thuf86/nexo-dock/releases/latest/download/Nexo-Dock-Portatil.zip) |
| Aprender a usar | [Manual](docs/MANUAL.md) |
| Voltar à interface original do Windows | [Recuperação](docs/RECUPERACAO.md) ou **Ctrl + Alt + Shift + R** |

Requisitos: Windows 10 versão 1809 ou mais novo, ou Windows 11, de 64 bits (x64). O .NET já vem incluído.

## Recursos

- Dock nos quatro lados, com ampliação, reordenação, indicadores e miniaturas
- Some quando um programa ocupa a tela cheia e volta com o mouse na borda
- Separadores manuais ou automáticos, e opção de mostrar só os ícones
- Nexo Launcher com busca de aplicativos, arquivos e configurações, em painel compacto ou tela inteira
- Lupa que pesquisa os programas instalados; lupa, logotipo, relógio, áudio e demais itens podem ser ligados e desligados
- 12 widgets, grupos com painel próprio, 5 modelos de perfil, 6 temas e temas personalizados
- Vários monitores, DPI por monitor, uso completo pelo teclado e respeito ao movimento reduzido
- Processo separado que restaura o Windows se a dock falhar ou congelar
- Sem conta, anúncios ou telemetria

## Telas

| Pesquisa de programas | Nexo Launcher |
|---|---|
| ![Pesquisa](docs/imagens/pesquisa-de-programas.png) | ![Launcher](docs/imagens/launcher.png) |

| Configurações: Geral | Configurações: Aparência |
|---|---|
| ![Geral](docs/imagens/configuracoes/01-geral.png) | ![Aparência](docs/imagens/configuracoes/02-aparencia.png) |

![Tema Nexo Neon](docs/imagens/temas/neon.png)
![Tema Nexo Light](docs/imagens/temas/light.png)
![Só os ícones](docs/imagens/temas/so-os-icones.png)

Todas as telas, temas e páginas de configuração: [Capturas de tela](docs/CAPTURAS.md).

## Compilar

No Windows, com o [SDK do .NET 10](https://dotnet.microsoft.com/download) e o [Inno Setup 7](https://jrsoftware.org/isdl.php):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\compilar.ps1
```

O resultado fica em `dist`: instalador, versão portátil e hashes. No Linux use `scripts/compilar.sh`. Para abrir no Visual Studio, use `NexoDock.slnx`. Para rodar só os testes: `dotnet test tests/NexoDock.Core.Tests`.

Para assinar os executáveis, passe `-Certificado <impressão digital>` ao script.

## Atualizações

No aplicativo: **Configurações → Sobre → Verificar atualizações**. O Nexo Dock consulta as [Releases](https://github.com/thuf86/nexo-dock/releases) deste repositório, confere a assinatura ECDSA P-256 e o SHA-256, instala e reabre. Se a nova versão não abrir, a anterior volta sozinha.

Para publicar uma versão, veja [Publicar](docs/PUBLICAR.md): basta aumentar o número, descrever as mudanças e criar a tag. O GitHub Actions testa, compila, assina e publica.

## Documentos

- [Prompt original do projeto](docs/PROMPT.md)
- [Publicar uma versão](docs/PUBLICAR.md)
- [Histórico de versões](docs/HISTORICO.md)
- [Manual do usuário](docs/MANUAL.md)
- [Procedimento de recuperação](docs/RECUPERACAO.md)
- [Padrões do projeto](docs/PADROES.md)
- [Arquitetura](docs/ARQUITETURA.md)
- [Relatório de desempenho](docs/DESEMPENHO.md)
- [Relatório de compatibilidade e limitações](docs/COMPATIBILIDADE.md)
- [Roteiro de validação no Windows](docs/VALIDACAO.md)

## Licença

O Nexo Dock pertence a [thuf86](https://github.com/thuf86) e pode ser usado, copiado e modificado por qualquer pessoa, desde que o aviso de autoria seja mantido. **Não é permitido vendê-lo**, nem vender produtos ou serviços cujo valor venha principalmente dele. É fornecido sem garantia. Veja a [licença](LICENSE): MIT com a condição Commons Clause.

As peças de terceiros listadas abaixo seguem as próprias licenças.

## Licenças de terceiros

Fonte Inter (SIL OFL 1.1), ícones Lucide (ISC) e .NET (MIT). Textos em `docs/licencas`.
