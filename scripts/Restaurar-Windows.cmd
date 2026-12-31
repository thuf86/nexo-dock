@echo off
rem Recuperacao manual do Nexo Dock. Funciona mesmo sem o aplicativo: usa apenas comandos do Windows.
rem Nao exige administrador e nao altera arquivos do sistema.
title Restaurar a interface do Windows
echo Encerrando o Nexo Dock...
taskkill /im NexoDock.Recovery.exe /f >nul 2>&1
taskkill /im NexoDock.exe /f >nul 2>&1
echo Desligando a inicializacao automatica do Nexo Dock...
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v NexoDock /f >nul 2>&1
echo Reiniciando o Explorer, que recria a barra de tarefas original...
taskkill /im explorer.exe /f >nul 2>&1
ping -n 3 127.0.0.1 >nul
start "" "%SystemRoot%\explorer.exe"
echo.
echo Pronto. Se a barra continuar recolhida, abra Configuracoes ^> Personalizacao ^> Barra de tarefas
echo e desligue "Ocultar automaticamente a barra de tarefas".
if /i not "%~1"=="/silencioso" pause
