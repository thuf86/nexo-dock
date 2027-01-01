# Relatório de desempenho

**Leia antes:** estes números foram medidos em um contêiner Linux com Wine 9, 4 processadores virtuais e **sem GPU** (o WPF desenhou tudo por software, nível 0). Eles não representam um computador com Windows. Servem como limite pessimista para a animação e para achar regressões. Nenhuma meta é declarada como atingida no Windows real: para medir no seu computador, use o comando do fim da página.

Data: 31/12/2026. Compilação Release, sem outra carga na máquina.

## Comparação 1.4.0 e 1.6.0 no Windows real

Medida em 01/01/2027 no GitHub Actions (Windows Server 2025, sem GPU), com `scripts/medir-desempenho.ps1`, duas execuções. CPU em % de um núcleo.

| Medida | 1.4.0 | 1.6.0 |
|---|---|---|
| Memória privada em repouso | 43 e 44 MB | 35 e 34 MB |
| Memória privada depois de usar o launcher | 61 e 61 MB | 51 e 47 MB |
| CPU com uma janela mudando de título 10 vezes por segundo | 18,1 e 17,6 % | 0,5 e 1,3 % |
| CPU em repouso | 0,23 e 0,39 % | 0,31 e 1,09 % |
| Abertura | 498 e 744 ms | 490 e 770 ms |

O ganho está na memória e no trabalho causado por outros programas. A abertura não mudou. Em repouso a 1.6.0 não melhorou e ficou um pouco acima nas duas execuções; falta investigar se é variação da máquina.

## Resultados

| Medida | Resultado | Como foi medido |
|---|---|---|
| Inicialização até a dock pronta | 2,0 / 2,1 / 2,3 s | três aberturas seguidas, linha "Pronto em" do registro |
| Animação de ampliação, média | 50,8 / 51,2 / 52,1 quadros/s | três varreduras de 4 s com o ponteiro simulado |
| Intervalo entre quadros, percentil 95 | 28,7 a 30,0 ms | mesmas varreduras |
| Trabalho da dock por quadro | média 0,29 a 0,36 ms; percentil 95 de 0,61 a 0,91 ms | tempo gasto no código da dock, sem a composição |
| CPU em repouso | 0,37 / 0,37 / 1,87 % de um núcleo | 8 s sem interação, três vezes |
| CPU em repouso, medida externa | 1,0 % de um núcleo | contadores do sistema durante 10 s |
| Memória da dock | 264 MB residentes, 224 MB exclusivos do processo | `smaps_rollup` |
| Memória do processo de recuperação | 55 MB residentes, 28 MB exclusivos | `smaps_rollup` |

## Leitura

- **60 quadros/s não foram atingidos neste ambiente.** O código da dock usa menos de 1 ms dos 16,7 ms disponíveis por quadro; o restante é a composição por software. A expectativa é melhor com GPU, mas isso ainda precisa ser medido.
- **A memória é o ponto mais fraco.** O executável leva o .NET e o WPF consigo, o que dispensa instalar o .NET e custa memória. Parte dos 224 MB são páginas de código que o Wine copia e o Windows normalmente compartilha.
- **Em repouso não há laço de desenho.** A dock só recebe quadros enquanto algo se move; os widgets são atualizados por temporizador.

## Medir no seu computador

```
NexoDock.exe --diagnostico --testar-barra
```

Feche o Nexo Dock antes. O teste leva cerca de 25 s, oculta e restaura a barra de tarefas uma vez e grava `logs\diagnostico.md` na pasta de dados (`%LocalAppData%\NexoDock` ou `Dados`, na versão portátil). Sem `--testar-barra`, a barra não é tocada. O mesmo diagnóstico está em Configurações → Sobre.
