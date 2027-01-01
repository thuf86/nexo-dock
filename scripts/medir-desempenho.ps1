<#
.SYNOPSIS
  Mede a dock instalada do lado de fora (contadores do Windows) e grava uma linha por versão, para comparar versões na mesma máquina.
.NOTES
  Altera a instalação do Nexo Dock do usuário atual. Só roda em máquinas descartáveis, como as do GitHub Actions.
#>
param([Parameter(Mandatory)][string[]]$Instaladores, [Parameter(Mandatory)][string]$Saida)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'Este teste altera a instalação do usuário e só roda no GitHub Actions (variável CI).' }
$app = "$env:LocalAppData\Programs\Nexo Dock"; $dados = "$env:LocalAppData\NexoDock"; $cfg = "$dados\configuracoes.json"
New-Item (Split-Path $Saida) -ItemType Directory -Force | Out-Null
function Sair { if (Test-Path "$app\NexoDock.exe") { Start-Process "$app\NexoDock.exe" '--sair' -Wait }; Start-Sleep 3; Get-Process NexoDock -ErrorAction SilentlyContinue | Stop-Process -Force }
function Dock { Get-Process NexoDock | Sort-Object WorkingSet64 | Select-Object -Last 1 }
function Cpu([int]$s) { $a = (Dock).TotalProcessorTime.TotalMilliseconds; Start-Sleep $s; [Math]::Round(((Dock).TotalProcessorTime.TotalMilliseconds - $a) / ($s * 10), 2) }
function Mem { [Math]::Round((Dock).PrivateMemorySize64 / 1MB) }
$l = @('| Versão | Abertura (ms) | Memória em repouso (MB) | Memória após usar o launcher (MB) | CPU em repouso (%) | CPU com título mudando 10x/s (%) |', '|---|---|---|---|---|---|')
# Programa que muda o próprio título sem parar, como um navegador ou um tocador de música.
$titulo = 'Add-Type -AssemblyName System.Windows.Forms; $f = [System.Windows.Forms.Form]::new(); $f.Text = "0"; $t = [System.Windows.Forms.Timer]::new(); $t.Interval = 100; $script:n = 0; $t.add_Tick({ $script:n++; $f.Text = "Faixa $script:n" }); $t.Start(); [System.Windows.Forms.Application]::Run($f)'
$cod = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($titulo))
try {
  foreach ($i in $Instaladores) {
    Sair; if (Test-Path $dados) { Remove-Item $dados -Recurse -Force }
    $p = Start-Process $i '/VERYSILENT /SUPPRESSMSGBOXES /TEMA=nexo-dark /SUBSTITUIR=0 /INICIAR=0' -PassThru -Wait; if ($p.ExitCode) { throw 'O instalador falhou.' }
    Sair; $j = Get-Content $cfg -Raw -Encoding utf8 | ConvertFrom-Json; $j.FirstRunDone = $true; $j | ConvertTo-Json -Depth 40 | Set-Content $cfg -Encoding utf8
    Start-Process "$app\NexoDock.exe"; Start-Sleep 30; $mem = Mem; $cpu = Cpu 20
    Start-Process "$app\NexoDock.exe"; Start-Sleep 8; Start-Process "$app\NexoDock.exe"; Start-Sleep 20; $memL = Mem
    $f = Start-Process powershell "-NoProfile -WindowStyle Hidden -EncodedCommand $cod" -PassThru; Start-Sleep 6; $cpuT = Cpu 15; Stop-Process $f -Force
    $ab = (Select-String -Path "$dados\logs\nexodock.log" -Pattern 'Pronto em (\d+) ms' | Select-Object -Last 1).Matches[0].Groups[1].Value
    $l += "| $((Get-Item "$app\NexoDock.exe").VersionInfo.ProductVersion.Trim()) | $ab | $mem | $memL | $cpu | $cpuT |"; $l[-1] | Write-Host
  }
  $l | Set-Content $Saida -Encoding utf8; $l | Write-Host
} finally { Sair }
