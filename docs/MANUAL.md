# Manual do Nexo Dock

## Instalar

1. Execute `Nexo-Dock-Setup.exe`. Não é preciso ser administrador: a instalação vale só para o seu usuário.
2. Escolha início automático, tema, posição e, se quiser, a substituição da barra de tarefas (vem desmarcada).
3. Ao concluir, a dock abre.

O instalador ainda não tem assinatura digital de um certificado comercial. O SmartScreen pode mostrar "O Windows protegeu o computador"; confira o SHA-256 em `SHA256SUMS.txt` antes de escolher **Mais informações → Executar assim mesmo**.

**Versão portátil:** extraia `Nexo-Dock-Portatil.zip` em uma pasta em que você possa gravar e abra `NexoDock.exe`. As configurações ficam em `Dados`, ao lado do programa. A substituição da barra e o início automático vêm desligados.

## Usar a dock

| Ação | Resultado |
|---|---|
| Clique | Abre o aplicativo, alterna para a janela ou a minimiza se já estiver ativa |
| Clique em aplicativo com várias janelas | Mostra as miniaturas |
| Shift + clique ou botão do meio | Abre uma nova janela |
| Ctrl + Shift + clique | Abre como administrador (pede confirmação) |
| Botão direito | Menu do item: abrir, administrador, fixar, renomear, ícone, localização, grupo, janelas, fechar |
| Botão direito no fundo | Adicionar itens, perfil, configurações |
| Arrastar um ícone | Reordena; sobre um grupo, adiciona ao grupo; para longe da dock, remove |
| Arrastar um arquivo, pasta, atalho ou endereço até a dock | Fixa o item |
| Ctrl + arrastar um arquivo sobre um aplicativo | Abre o arquivo com ele |
| Arrastar um arquivo até a Lixeira | Move para a Lixeira do Windows |
| Roda do mouse | No volume, ajusta o som; em um aplicativo, alterna entre as janelas |

Uma moldura colorida em volta do ícone indica que o aplicativo está aberto; ela fica mais forte no aplicativo em uso. Para trocar por linha, pontos, pílula, brilho ou nenhum, use **Configurações → Aparência → Aplicativos abertos**.

## Atalhos de teclado

| Atalho padrão | Função |
|---|---|
| Ctrl + Alt + Espaço | Abrir o Nexo Launcher |
| Ctrl + Alt + D | Mostrar ou ocultar a dock |
| Ctrl + Alt + F | Usar a dock pelo teclado: setas navegam, Enter abre, tecla Menu mostra opções, Esc sai |
| Ctrl + Alt + P | Próximo perfil |
| Ctrl + Alt + N | Configurações |
| Ctrl + Alt + T | Mostrar a bandeja do Windows |
| **Ctrl + Alt + Shift + R** | **Restauração de emergência** |

Todos podem ser trocados em **Configurações → Atalhos de teclado**. Se outro programa já usar uma combinação, o Nexo Dock avisa.

## Pesquisar programas

Clique na lupa da dock e digite parte do nome: a lista mostra só os programas instalados. Setas escolhem, Enter abre, Esc limpa e depois fecha.

## Escolher o que aparece na dock

Em **Configurações → Itens e widgets**, ligue ou desligue a lupa, o logotipo do Nexo Launcher, os recentes, a Lixeira, o relógio (com ou sem data), o volume, a rede, a bandeja e os demais widgets. O mesmo está em **botão direito no relógio, na lupa ou em uma área vazia → Mostrar na dock**. Itens religados voltam ao lugar de costume.

Sem o logotipo, o Nexo Launcher continua disponível por Ctrl + Alt + Espaço, pela tecla Windows (se ligada) e pelo botão direito na lupa.

## Nexo Launcher

Comece a digitar: aplicativos, arquivos, pastas e páginas de configuração aparecem juntos. Setas escolhem, Enter abre, Ctrl + Enter abre como administrador, F11 alterna entre painel compacto e tela inteira, Esc limpa a busca e depois fecha. Um caminho ou endereço digitado também pode ser aberto.

Clique com o botão direito em um aplicativo para fixá-lo, marcá-lo como favorito ou colocá-lo em uma categoria sua. No rodapé ficam bloquear, suspender, reiniciar e desligar; os dois últimos pedem confirmação.

## Substituir a barra de tarefas

Em **Configurações → Geral**, ligue **Substituir a barra de tarefas** e confirme. Enquanto o Nexo Dock estiver aberto:

- a barra original fica oculta e o espaço dela é liberado;
- se você também ligar **Tecla Windows abre o Nexo Launcher**, a tecla sozinha abre o launcher; combinações como Win + E continuam iguais;
- os ícones da bandeja (perto do relógio) ficam no item **Bandeja do sistema**, que mostra a barra original por alguns instantes.

Para desfazer, desligue a opção, saia do Nexo Dock ou use o atalho de emergência. Veja `RECUPERACAO.md`.

## Personalizar

- **Geral:** entre outras, a opção **Ocultar automaticamente**: a dock some quando um programa é maximizado ou ocupa a tela cheia, aparece ao encostar o mouse na borda e volta quando ele é fechado, minimizado ou restaurado.
- **Aparência:** contorno da dock (fundo e borda, fundo sem borda ou **só os ícones**), seis temas de fábrica, cores, opacidade, desfoque, cantos, bordas, sombras e a forma de mostrar os aplicativos abertos. Ao editar um tema de fábrica, a mudança vai para um tema "Personalizado". Temas podem ser duplicados, importados e exportados.
- **Aplicativos:** itens fixados, ordem e separadores. Adicione um separador, remova um ou todos, ligue o **separador automático entre os ícones** e escolha se os aplicativos abertos ficam separados.
- **Tamanho e posição:** tamanho dos ícones, espessura e comprimento da dock, lado, alinhamento, margens, espaçamento, ampliação e modo compacto, padrão ou expandido.
- **Visibilidade:** ocultar em tela cheia (padrão), sempre visível, ocultar se uma janela cobrir a dock ou ocultar sempre. Encoste o ponteiro na borda para revelá-la.
- **Animações:** Desativado, Suave, Padrão ou Dinâmico. Se o Windows estiver com os efeitos de animação desligados, a dock respeita.
- **Grupos:** crie em **Configurações → Grupos**, com modelos prontos. Defina nome, cor, ícone e exibição em grade ou lista.
- **Widgets:** relógio, calendário, bateria, volume, rede, CPU, memória, disco, mídia, área de transferência, notificações e bandeja do sistema.
- **Monitores:** uma dock em um monitor, a mesma em todos, ou docks independentes.
- **Perfis:** cada um guarda aplicativos, grupos, widgets, tema e posição próprios.

As mudanças valem na hora.

## Backup

Um backup automático é criado por dia, e os sete mais recentes são mantidos. Em **Configurações → Backup e restauração** você cria, exporta, restaura ou recomeça do zero.

**Restaurar configurações padrão**, em **Configurações → Geral**, devolve tema, tamanhos, posição, efeitos, comportamento e atalhos ao padrão. Aplicativos fixados, grupos, widgets, perfis e temas criados continuam. Um backup é feito antes, e por ele você pode desfazer. Para apagar também o que você montou, use **Backup e restauração → Apagar tudo e recomeçar**.

## Atualizar

Abra **Configurações → Sobre** e clique em **Verificar atualizações**. Se houver uma versão nova, veja as melhorias e escolha **Atualizar agora**: o Nexo Dock baixa, instala e reabre sozinho, mantendo suas configurações. Um backup é criado antes.

Só são aceitas versões com assinatura e SHA-256 corretos. Se a nova versão não funcionar, a anterior volta automaticamente. A versão portátil se atualiza do mesmo jeito, na própria pasta.

Também é possível executar um instalador mais novo por cima.

## Privacidade

Tudo fica no computador. Não há conta, anúncios nem telemetria. A lista de recentes pode ser desligada e apagada. O histórico da área de transferência existe só na memória e some ao fechar. O único acesso à internet é a atualização, quando você clica no botão. Ele fala somente com o GitHub e não envia dados seus.

## Desinstalar

**Configurações do Windows → Aplicativos → Nexo Dock → Desinstalar.** A barra original volta, o início automático é removido e você escolhe se quer manter as configurações.

## Problemas comuns

| Situação | O que fazer |
|---|---|
| A barra do Windows sumiu | Ctrl + Alt + Shift + R, ou menu Iniciar → **Restaurar interface do Windows** |
| "Modo seguro" ao abrir | Houve falhas repetidas; as integrações ficaram desligadas. Veja os registros em **Sobre → Pasta de dados** |
| Um atalho não funciona | Outro programa já o usa; troque em **Atalhos de teclado** |
| Desfoque não aparece | Exige **Efeitos de transparência** ligados no Windows e um tema com fundo translúcido |
| Arrastar arquivos não funciona | O Windows bloqueia arrastar de um programa administrador para um comum |
| Quero enviar um diagnóstico | **Sobre → Relatório de diagnóstico** cria um arquivo local; nada é enviado |
