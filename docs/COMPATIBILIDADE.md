# Relatório de compatibilidade

## Sistemas

| Sistema | Situação |
|---|---|
| Windows 11 x64 | Previsto. **Ainda não testado em Windows real** |
| Windows 10 x64, versão 1809 (17763) ou mais nova | Previsto. **Ainda não testado em Windows real** |
| Windows em ARM64 | Só por emulação x64 do Windows 11; não testado |
| Windows de 32 bits, 8.1 ou anterior | Não compatível; o instalador recusa |

O desenvolvimento ocorreu sem acesso a um computador com Windows. Todos os testes de interface foram feitos em Wine 9, que se apresenta como Windows 10 (19043) e reimplementa as mesmas APIs. Isso exercita o código do Nexo Dock, mas não prova o comportamento do Explorer, do compositor (DWM) e dos aplicativos da Microsoft Store. A lista do que falta conferir está em [VALIDACAO.md](VALIDACAO.md).

## Limitações do Windows e a alternativa adotada

| Recurso | Limitação | O que o Nexo Dock faz |
|---|---|---|
| Ícones da bandeja de outros programas | Não há API pública para hospedá-los em outro processo | O item "Bandeja do sistema" mostra a barra original por alguns segundos e a oculta quando você termina |
| Remover a barra de tarefas | Não há API; encerrar o Explorer quebraria a área de trabalho | A barra é ocultada e colocada em ocultação automática; o estado original é gravado antes e devolvido depois |
| Central de notificações | Não há API para ler as notificações de todos os programas sem pacote e permissão especiais | O widget abre a central do próprio Windows |
| Desfoque da dock | A função usada (`SetWindowCompositionAttribute`) não é documentada | Se falhar ou sumir, a dock usa fundo translúcido sem desfoque |
| Intensidade do desfoque | O Windows não oferece ajuste contínuo | Dois níveis |
| Miniaturas de janelas | Dependem do DWM; janelas minimizadas podem não ter imagem atual | Mostra o ícone quando não há miniatura |
| Tecla Windows | Exige um gancho de teclado, que o Windows pode remover se demorar a responder; não age sobre programas elevados em primeiro plano | O gancho só trata a tecla sozinha; Win+E, Win+L e as demais combinações passam direto. Também há atalho configurável |
| Arrastar arquivos | O Windows bloqueia o arraste de programas elevados para programas comuns | Use "Adicionar aplicativo" no menu |
| Mídia | Só aparecem programas que publicam controles no Windows | Sem isso, os botões enviam as teclas multimídia |
| Pesquisa de arquivos | Depende do serviço Windows Search | Sem ele, pesquisa direto nas pastas do usuário |
| Jogos em tela cheia exclusiva | Nenhuma janela comum aparece por cima | A dock se oculta em qualquer tela cheia |
| Programas elevados | O Windows não deixa um programa comum controlar janelas de administrador | Podem não responder a minimizar ou fechar pela dock |

## Avisos de segurança do Windows

O instalador e o executável **não têm assinatura digital**, porque isso exige um certificado comprado em nome do fabricante. O SmartScreen provavelmente mostrará "O Windows protegeu o computador" na primeira execução, e antivírus podem estranhar o gancho de teclado. `scripts/compilar.ps1 -Certificado` assina os arquivos quando houver um certificado.
