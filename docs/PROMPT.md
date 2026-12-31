# Prompt do projeto

Texto original que deu início ao Nexo Dock. Ajustes pedidos depois estão no [histórico](HISTORICO.md).

---

## 1. Objetivo

Desenvolva um aplicativo desktop profissional chamado Nexo Dock para Windows 10 e Windows 11, inspirado na experiência de docks de sistemas Linux, especialmente Ubuntu e GNOME, utilizando uma identidade visual original, moderna e sofisticada.

O aplicativo deverá funcionar como uma alternativa à barra de tarefas e ao menu Iniciar do Windows, oferecendo organização de aplicativos, gerenciamento de janelas, atalhos personalizados e uma experiência visual fluida.

Atue como arquiteto de software, engenheiro Windows, especialista em UI/UX e desenvolvedor desktop sênior.

Não desenvolva apenas um protótipo visual. Entregue um aplicativo funcional, instalável e preparado para uso cotidiano.

## 2. Arquitetura tecnológica

Utilize preferencialmente:

- C# com .NET LTS.
- WPF para a interface desktop.
- Win32 API para integração com o Windows.
- Arquitetura MVVM.
- Windows Composition API ou mecanismos equivalentes para efeitos visuais.
- JSON ou SQLite para armazenamento local.
- Inno Setup para geração do instalador EXE.

Priorize desempenho, estabilidade, baixo consumo de memória e integração nativa. Evite Electron e dependências desnecessariamente pesadas.

Avalie a compatibilidade das APIs utilizadas com Windows 10 e 11 antes da implementação.

## 3. Dock principal

Crie uma dock flutuante com suporte a:

- Ícones de aplicativos.
- Programas executáveis.
- Pastas.
- Arquivos.
- URLs.
- Aplicativos da Microsoft Store.
- Atalhos de rede.
- Comandos personalizados.
- Separadores.
- Grupos de aplicativos.
- Indicadores de aplicativos em execução.
- Aplicativos recentes.
- Lixeira.
- Central de aplicativos.

Permita adicionar itens arrastando executáveis, arquivos, pastas e atalhos diretamente para a dock.

Permita reorganizar os ícones por drag and drop, com animações durante a movimentação.

## 4. Posicionamento

A dock deverá poder ser posicionada em qualquer lado da tela:

- Superior.
- Inferior.
- Esquerdo.
- Direito.

Disponibilize configurações de alinhamento:

- Início.
- Centro.
- Final.
- Ocupação total da largura ou altura disponível.

Permita definir a distância das bordas, o espaçamento e o comportamento conforme a resolução do monitor.

Ofereça suporte a múltiplos monitores e, opcionalmente, docks independentes em cada monitor.

## 5. Animações

Implemente animações elegantes e aceleradas por hardware sempre que possível.

Recursos:

- Ampliação progressiva dos ícones ao passar o mouse.
- Efeito de aproximação dos ícones vizinhos.
- Animação de abertura de aplicativos.
- Efeito de salto ao iniciar um programa.
- Transição suave durante a reorganização.
- Entrada e saída da dock.
- Fade-in e fade-out.
- Animações dos grupos.
- Indicadores animados de aplicativos ativos.
- Transições suaves entre temas.

Disponibilize níveis de animação:

- Desativado.
- Suave.
- Padrão.
- Dinâmico.

Respeite as configurações de acessibilidade e redução de movimento do Windows.

## 6. Integração com o Windows

Na instalação, habilite o modo de substituição da barra de tarefas e do acesso convencional ao menu Iniciar, mediante confirmação apresentada ao usuário.

O Nexo Dock deverá:

- Iniciar automaticamente com o Windows.
- Ocultar a barra de tarefas original quando o modo de substituição estiver ativo.
- Disponibilizar seu próprio lançador de aplicativos.
- Exibir os programas em execução.
- Identificar a janela em primeiro plano.
- Alternar entre janelas.
- Minimizar e restaurar aplicativos.
- Permitir fechar janelas.
- Exibir miniaturas das janelas abertas quando tecnicamente viável.

Utilize mecanismos suportados ou abordagens reversíveis e compatíveis com o sistema operacional.

Não encerre permanentemente o Explorer.exe.
Não remova componentes do Windows.
Não modifique arquivos protegidos do sistema.
Não desabilite recursos essenciais de recuperação.

Implemente um mecanismo de recuperação que restaure a barra de tarefas caso o Nexo Dock seja encerrado, apresente falhas ou seja desinstalado.

Crie um atalho de emergência para restaurar a interface original do Windows.

## 7. Central de aplicativos — Nexo Launcher

Crie uma central própria de aplicativos, acionada por um ícone exclusivo do Nexo Dock.

Funcionalidades:

- Pesquisa instantânea.
- Aplicativos instalados.
- Aplicativos favoritos.
- Aplicativos recentes.
- Categorias automáticas.
- Categorias personalizadas.
- Pesquisa de arquivos e pastas.
- Acesso às configurações do sistema.
- Bloquear sessão.
- Suspender.
- Reiniciar.
- Desligar.

Disponibilize dois modos de apresentação:

- Painel compacto.
- Tela expandida com grade de aplicativos.

Inclua navegação completa por teclado.

## 8. Personalização visual

Crie uma central de configurações moderna e organizada.

O usuário deverá poder alterar:

- Tamanho dos ícones.
- Espaçamento.
- Largura e altura da dock.
- Transparência.
- Opacidade.
- Intensidade do desfoque.
- Arredondamento das bordas.
- Cor do fundo.
- Cor de destaque.
- Sombras.
- Bordas.
- Posicionamento.
- Alinhamento.
- Magnificação dos ícones.
- Velocidade das animações.
- Efeitos de abertura.
- Estilo dos indicadores.
- Ícones individuais.

Todas as alterações devem ser apresentadas em tempo real, sem necessidade de reiniciar o aplicativo.

## 9. Temas

Disponibilize inicialmente:

- Nexo Dark — tema principal, grafite e elegante.
- Nexo Light — tema claro e minimalista.
- Nexo Glass — efeito de vidro e transparência.
- Nexo Minimal — interface discreta.
- Nexo Neon — iluminação e destaques coloridos.
- Nexo Classic — visual sólido e convencional.
- Tema personalizado.

Inclua uma opção para acompanhar automaticamente o tema do Windows.

Permita salvar, duplicar, importar e exportar temas personalizados.

Não reproduza exatamente interfaces proprietárias ou utilize marcas e recursos gráficos de terceiros sem autorização.

## 10. Modos de exibição

Implemente:

- Sempre visível.
- Ocultação automática.
- Ocultação inteligente quando uma janela ocupar seu espaço.
- Exibição ao aproximar o mouse da borda.
- Ocultação em jogos e aplicativos em tela cheia.
- Modo compacto.
- Modo expandido.

Permita configurar o tempo de resposta de cada comportamento.

## 11. Grupos inteligentes

Permita criar grupos e categorias de atalhos.

Exemplos:

- Redes.
- Servidores.
- Acessos remotos.
- Desenvolvimento.
- Segurança.
- Inteligência artificial.
- Ferramentas administrativas.
- Produtividade.

Ao selecionar um grupo, apresente um painel flutuante com os aplicativos associados.

Permita definir nome, ícone, cor, ordem e comportamento de abertura do grupo.

## 12. Menu de contexto

Ao clicar com o botão direito sobre um aplicativo, apresente opções compatíveis com o item:

- Abrir.
- Abrir nova janela.
- Executar como administrador.
- Fixar na dock.
- Desafixar.
- Alterar ícone.
- Renomear.
- Abrir localização do arquivo.
- Adicionar a um grupo.
- Gerenciar janelas abertas.
- Fechar aplicativo.

Não exija privilégios administrativos para a execução normal do Nexo Dock.

## 13. Widgets

Implemente widgets opcionais e modulares:

- Relógio.
- Calendário.
- Bateria.
- Volume.
- Conectividade de rede.
- Utilização da CPU.
- Utilização da memória RAM.
- Espaço em disco.
- Controle de mídia.
- Área de transferência.
- Notificações compatíveis com as APIs do Windows.

Permita adicionar, remover, reorganizar e personalizar cada widget individualmente.

## 14. Perfis de utilização

Permita criar diferentes configurações de dock.

Exemplos:

- Trabalho.
- Desenvolvimento.
- Segurança.
- Uso pessoal.
- Jogos.

Cada perfil poderá ter seus próprios aplicativos, grupos, temas, posição e widgets.

Permita alternar rapidamente entre os perfis.

## 15. Central de configurações

Organize o painel administrativo nas seguintes seções:

- Geral.
- Aparência.
- Posicionamento.
- Animações.
- Aplicativos.
- Grupos.
- Widgets.
- Monitores.
- Perfis.
- Atalhos de teclado.
- Backup e restauração.
- Atualizações.
- Sobre.

Adote uma interface limpa, moderna e consistente, com excelente hierarquia visual e suporte a temas claro e escuro.

## 16. Desempenho e estabilidade

Estabeleça como metas:

- Inicialização rápida.
- Baixo consumo de CPU em repouso.
- Consumo de memória reduzido.
- Animações fluidas, preferencialmente a 60 FPS.
- Carregamento assíncrono dos ícones.
- Cache de recursos.
- Recuperação automática de falhas.
- Compatibilidade com diferentes escalas DPI.
- Suporte a resoluções Full HD, Quad HD e 4K.

Realize medições reais de desempenho. Não declare metas atingidas sem testes.

## 17. Privacidade e segurança

- Funcionamento totalmente local.
- Nenhuma conta obrigatória.
- Nenhuma publicidade.
- Nenhuma telemetria obrigatória.
- Nenhuma transmissão de informações pessoais.
- Validação dos caminhos e comandos cadastrados.
- Confirmação para operações administrativas.
- Logs locais de diagnóstico.
- Backup das configurações.
- Atualizações verificadas antes da instalação.

## 18. Instalação

Gere um instalador profissional chamado:

Nexo-Dock-Setup.exe

O instalador deverá oferecer:

- Instalação simplificada.
- Inicialização automática com o Windows.
- Assistente de configuração inicial.
- Seleção de tema.
- Seleção da posição da dock.
- Ativação opcional do modo de substituição da barra de tarefas.
- Criação de atalhos.
- Desinstalação completa.
- Restauração da interface original do Windows.

Disponibilize também uma versão portátil, deixando as alterações de integração com o Windows desativadas por padrão.

## 19. Identidade visual

Crie uma identidade exclusiva para o Nexo Dock.

Diretrizes:

- Estética tecnológica premium.
- Logotipo original.
- Ícone minimalista.
- Tipografia moderna.
- Excelente contraste.
- Elementos arredondados.
- Transparência equilibrada.
- Microinterações refinadas.
- Visual profissional sem excesso de informações.

Crie os ícones necessários para o aplicativo, incluindo o arquivo ICO em múltiplas resoluções.

Interface integralmente em português do Brasil.

## 20. Etapas de desenvolvimento

Execute o projeto nas seguintes fases:

## 1. Planejamento e arquitetura.
## 2. Implementação da dock funcional.
## 3. Gerenciamento de atalhos e aplicativos.
## 4. Integração segura com o Windows.
## 5. Gerenciamento de janelas.
## 6. Implementação do Nexo Launcher.
## 7. Temas e animações.
## 8. Grupos e perfis.
## 9. Widgets.
## 10. Testes de compatibilidade e recuperação.
## 11. Otimização de desempenho.
## 12. Geração do instalador.

Valide cada etapa antes de prosseguir.

## 21. Entregáveis obrigatórios

- Código-fonte completo.
- Projeto compilável.
- Instalador EXE.
- Versão portátil.
- Logotipo e ícones.
- README em português.
- Documentação da arquitetura.
- Manual de utilização.
- Scripts de compilação.
- Testes automatizados.
- Relatório de desempenho.
- Relatório de compatibilidade.
- Procedimento de recuperação do Windows.

## 22. Critérios finais

Não entregue botões sem funcionalidade, recursos simulados ou interfaces meramente ilustrativas.

Teste especificamente a instalação, reinicialização do Windows, falhas inesperadas, troca de monitores, aplicativos em tela cheia, restauração da barra de tarefas e desinstalação.

Caso alguma funcionalidade apresente limitações nas APIs do Windows, documente a limitação e implemente a alternativa mais estável e segura.

Desenvolva o Nexo Dock como um produto profissional, modular, extensível e preparado para futuras atualizações.

Inicie o desenvolvimento.
