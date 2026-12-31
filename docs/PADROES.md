# Padrões do projeto

Valem para **toda** construção nova: tela, botão, recurso, script ou documento. Só fuja de um padrão se o dono pedir.

## Antes de começar

1. Leia `CLAUDE.md` e procure no código algo parecido. Reutilize a peça que existe em vez de criar outra.
2. Só acrescente biblioteca quando o .NET ou o Windows não resolverem.
3. Se o pedido for claro, execute. Pergunte apenas o que só o dono pode decidir.

## Interface

| Padrão | Valor |
|---|---|
| Fonte | Inter; 13 no texto, 24 no título da página, 14 no título de seção |
| Ícones | Lucide, em `Assets/Icons.xaml` |
| Cantos | 8 em botões e campos, 10 em cartões, 12 em menus, 16 em janelas de confirmação |
| Tema principal | Nexo Dark: fundo `#1A1D23`, superfície `#14161A`, cartão `#1D2026`, destaque `#4FD1C5` e `#7C8CFF` |
| Tema claro | Nexo Light: superfície `#F3F5F8`, cartão `#FFFFFF`, destaque `#0F766E` |

- Nunca escreva uma cor fixa na tela: use os recursos `Nx.*`, para funcionar nos seis temas e nos personalizados.
- Use as peças prontas: `Row`, `Toggle`, `Card`, `Line` e `Note` em `SettingsWindow`; `Ui.Button` e `Ui.Text`; `Dialogs.Create` e `Dialogs.Confirm`; `Toast.Show`.
- Um só botão principal (`Primary`) por grupo. `Danger` apenas para o que apaga ou encerra.
- Cada opção tem título curto e, se preciso, uma frase dizendo o que ela faz. O efeito aparece na hora, sem botão "Salvar".
- Toda opção nova fica em Configurações, na página que já trata do assunto. Página nova só se nenhuma servir.
- Telas limpas: nada técnico à vista. Detalhes vão para o log.
- Tudo funciona pelo teclado e respeita a redução de movimento do Windows.

## Textos

- Português do Brasil, simples e direto. Botões dizem a ação: "Verificar atualizações", "Agora não".
- Erros dizem o que houve e o que fazer, sem código: "Sem conexão com a internet. Verifique a rede e tente novamente."
- Ações que apagam algo pedem confirmação e criam um backup antes.

## Código

- Regra que não depende do Windows fica em `NexoDock.Core`, com teste. Win32 fica em `NexoDock.Windows`. Tela fica em `NexoDock.App`.
- Comentários em português e só para explicar o porquê.
- Preferência nova tem valor padrão que não muda o uso de quem já tem o programa. Mudou o formato, aumente `CurrentSchema` e migre.
- Trate apenas as falhas esperadas e registre com `Log`. Não esconda erro desconhecido.
- O que mexe no Windows precisa de caminho de volta, inclusive se o programa travar.
- Segurança: HTTPS, assinatura e SHA-256 conferidos antes de executar qualquer arquivo baixado. Nenhum segredo no código.

## Pronto significa

- [ ] O recurso funciona de verdade, sem botão ilustrativo
- [ ] Teste automático para a regra nova e todos os anteriores passando
- [ ] Testado em uso, inclusive cancelar, sem internet e falha no meio, quando fizer sentido
- [ ] Conferido no tema escuro e no claro
- [ ] Configurações existentes preservadas
- [ ] GitHub Actions aprovado no Windows real
- [ ] `docs/HISTORICO.md`, `docs/MANUAL.md`, capturas afetadas e `CLAUDE.md` atualizados
- [ ] Relato honesto do que foi testado, do que não foi e do que falta

## Versões e envios

- Correção `1.5.1`, novidade `1.6.0`, mudança incompatível `2.0.0`.
- Desenvolva em uma branch e leve para a `main` depois de aprovado. Publicação pela tag, conforme `docs/PUBLICAR.md`.
- Mensagem de envio curta, em português, dizendo o que muda para quem usa.
- Confira que nenhuma chave, senha, e-mail ou dado pessoal está no envio.
