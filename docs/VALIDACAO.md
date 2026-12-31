# Validação

## Já verificado

Ambiente: Wine 9, renderização por software, 31/12/2026. Testes automáticos: `dotnet test tests/NexoDock.Core.Tests`, 98 aprovados.

| Área | Verificado |
|---|---|
| Instalador | Todas as páginas, escolha de tema, posição e substituição, atalhos, início automático, abertura ao concluir |
| Atualização | Instalação silenciosa sobre a versão aberta, mantendo as configurações |
| Desinstalação | Com a dock aberta e a barra oculta: barra volta; programa, atalhos e registro são removidos |
| Início automático | Sessão encerrada à força e aberta de novo: a dock volta sozinha pelo registro |
| Falhas | Processo morto: barra visível em cerca de 1 s e dock reaberta. Dock congelada: barra em 15 a 17 s. Processo de recuperação morto: recriado. Falhas repetidas: modo seguro e, na quinta, a dock fica fechada com a barra visível |
| Restauração | Saída normal (3 de 3), atalho de emergência, restaurador avulso |
| Barra recriada | Aviso `TaskbarCreated` simulado: a barra volta a ser ocultada |
| Bandeja | Barra aparece, permanece com o ponteiro sobre ela e some depois |
| Tela | 100% e 150%, troca de resolução, dois monitores, tela cheia |
| Dock | Quatro lados, modos, seis temas, arrastar, agrupar e remover, ocultação automática e inteligente |
| Outros | Lupa de pesquisa, ligar e desligar itens da dock, atualização da 1.0.0 para a 1.1.0, launcher, tecla Windows, 12 seções de configurações, perfis, backup e restauração, versão portátil sem escrita no registro |

A verificação achou e corrigiu, entre outros, quatro defeitos de recuperação: a barra era ocultada de novo logo após uma saída normal, a exibição da bandeja sofria do mesmo problema, uma saída normal podia ser confundida com falha, e encerrar a dock com o assistente inicial aberto contava como resposta.

### Atualização

| Onde | Verificado |
|---|---|
| Windows real (GitHub Actions, Windows Server, a cada envio) | 98 testes, incluindo a assinatura ECDSA; instalação da versão anterior e atualização por cima com a barra substituída; configurações, início automático e instância única mantidos; versão danificada desfeita e anterior reaberta; barra devolvida ao sair; botão da interface |
| Wine, com um servidor local no lugar do GitHub | Sem atualização, versão nova, recusar, cancelar no meio, progresso, sem conexão, GitHub fora do ar, manifesto ausente, ilegível ou adulterado (endereço ou notas), download interrompido, arquivo corrompido, atualização completa pela instalada e pela portátil |

O Wine não implementa ECDSA: ali, a assinatura foi conferida por um verificador só de teste, que não faz parte do produto. Disco cheio foi verificado apenas pela mensagem, em teste automático.

## Falta verificar em Windows real

Faça primeiro em um computador de teste ou máquina virtual, com um ponto de restauração.

- [ ] Instalar no Windows 10 e no 11; anotar os avisos do SmartScreen e do antivírus
- [ ] `NexoDock.exe --diagnostico --testar-barra` e guardar o relatório
- [ ] Ativar a substituição e **reiniciar o computador**; a dock deve abrir e a barra ficar oculta
- [ ] Desligar com a substituição ativa, remover o início automático e ligar: a barra deve aparecer
- [ ] Encerrar `NexoDock.exe` no Gerenciador de Tarefas: a barra deve voltar
- [ ] Reiniciar o Explorer pelo Gerenciador de Tarefas: a dock continua e a barra some de novo
- [ ] Desconectar e reconectar um monitor com a dock aberta; misturar escalas diferentes
- [ ] Vídeo e jogo em tela cheia, inclusive exclusiva
- [ ] Tema Glass: desfoque atrás da dock; miniaturas ao vivo das janelas
- [ ] Aplicativos da Microsoft Store: ícone, nome, fixar e abrir
- [ ] Win sozinha, Win+E, Win+L, Win+D, Win+Shift+S
- [ ] Widgets de volume, bateria, rede e mídia com equipamento real
- [ ] Arrastar um atalho e um arquivo da área de trabalho para a dock
- [ ] Suspender e retomar; bloquear e desbloquear
- [ ] Atalho de emergência Ctrl+Alt+Shift+R
- [ ] Desinstalar com a dock ativa: a barra deve voltar no estado original

Se algo der errado com a barra, siga [RECUPERACAO.md](RECUPERACAO.md).
