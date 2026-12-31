# Recuperar a interface original do Windows

O Nexo Dock não encerra o Explorer, não remove componentes e não altera arquivos do sistema. No modo de substituição ele apenas **oculta** a barra de tarefas. Reiniciar o Explorer ou o computador já a recria.

## O que acontece sozinho

| Situação | Resposta |
|---|---|
| Você fecha o Nexo Dock | Ele mostra a barra e devolve a opção de ocultação automática ao valor anterior |
| Ele falha ou é encerrado à força | `NexoDock.Recovery.exe`, um processo separado, restaura a barra e reabre a dock |
| Ele congela | O mesmo processo percebe em cerca de 20 segundos, encerra, restaura e reabre |
| Ele falha várias vezes em 5 minutos | Na 3ª e na 4ª falha abre em modo seguro, sem substituir nada; na 5ª, não reabre |
| O computador desliga de repente | O Windows recria a barra ao iniciar; a dock desfaz qualquer resíduo se o modo não estiver mais ativo |
| O processo de recuperação é encerrado | A dock inicia outro |

## O que você pode fazer, do mais simples ao mais completo

1. **Ctrl + Alt + Shift + R.** Mostra a barra e desliga a substituição.
2. **Menu Iniciar → Nexo Dock → Restaurar interface do Windows.** Funciona mesmo com a dock travada.
3. **Script independente.** Abra a pasta de instalação (`%LocalAppData%\Programs\Nexo Dock`) e execute `Restaurar-Windows.cmd`. Ele não depende do Nexo Dock: encerra a dock, remove o início automático e reinicia o Explorer.
4. **Manual, pelo Gerenciador de Tarefas.** Ctrl + Shift + Esc → finalize primeiro `NexoDock.Recovery.exe`, depois `NexoDock.exe` → selecione **Windows Explorer** → **Reiniciar**.
5. **Modo de segurança do Windows.** Os programas de início automático do usuário não são carregados; desinstale o Nexo Dock por **Configurações → Aplicativos**.

Se a barra voltar, mas continuar recolhendo, desligue **Configurações → Personalização → Barra de tarefas → Ocultar automaticamente a barra de tarefas**.

## Configurações danificadas

O arquivo ilegível é preservado com outro nome e o backup mais recente é usado. Para começar do zero, feche a dock e renomeie `%LocalAppData%\NexoDock`.

## Onde tudo é gravado

| Local | Conteúdo |
|---|---|
| `%LocalAppData%\Programs\Nexo Dock` | Programa |
| `%LocalAppData%\NexoDock` | Configurações, backups, cache de ícones e registros |
| `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, valor `NexoDock` | Início automático |
| `%LocalAppData%\NexoDock\integracao-windows.json` | Estado original da barra; existe só enquanto ela está substituída |
