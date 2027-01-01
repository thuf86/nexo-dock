<#
.SYNOPSIS
  Abre a dock instalada, abre programas de verdade e confere na tela se o ícone do programa aberto recebe o destaque.
  Guarda as fotos da dock na pasta indicada, para conferência visual.
.NOTES
  Altera a instalação do Nexo Dock do usuário atual. Só roda em máquinas descartáveis, como as do GitHub Actions.
#>
param([Parameter(Mandatory)][string]$Instalador, [Parameter(Mandatory)][string]$Saida)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'Este teste altera a instalação do usuário e só roda no GitHub Actions (variável CI).' }
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
$app = "$env:LocalAppData\Programs\Nexo Dock"; $dados = "$env:LocalAppData\NexoDock"; $cfg = "$dados\configuracoes.json"
New-Item $Saida -ItemType Directory -Force | Out-Null
function Sair { if (Test-Path "$app\NexoDock.exe") { Start-Process "$app\NexoDock.exe" '--sair' -Wait }; Start-Sleep 3; Get-Process NexoDock -ErrorAction SilentlyContinue | Stop-Process -Force }
function Foto($nome, $cor) {
  $t = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds; $h = 150
  $b = [System.Drawing.Bitmap]::new($t.Width, $h); $g = [System.Drawing.Graphics]::FromImage($b); $g.CopyFromScreen(0, $t.Height - $h, 0, 0, $b.Size); $g.Dispose()
  $b.Save("$Saida\$nome.png"); $n = 0
  for ($y = 40; $y -lt $h; $y++) { for ($x = 0; $x -lt $t.Width; $x++) { $p = $b.GetPixel($x, $y); if ([Math]::Abs($p.R - $cor.R) + [Math]::Abs($p.G - $cor.G) + [Math]::Abs($p.B - $cor.B) -lt 40) { $n++ } } }
  $b.Dispose(); Write-Host "$nome`: $n pontos na cor de destaque"; $n
}
try {
  $p = Start-Process $Instalador '/VERYSILENT /SUPPRESSMSGBOXES /TEMA=nexo-dark /SUBSTITUIR=1 /INICIAR=0' -PassThru -Wait; if ($p.ExitCode) { throw 'O instalador falhou.' }
  foreach ($x in @(@('nexo-dark', '#4FD1C5'), @('nexo-light', '#0F766E'))) {
    Sair; $cor = [System.Drawing.ColorTranslator]::FromHtml($x[1])
    $j = Get-Content $cfg -Raw -Encoding utf8 | ConvertFrom-Json; $j.FirstRunDone = $true; foreach ($q in $j.Profiles) { $q.ThemeId = $x[0] }; $j | ConvertTo-Json -Depth 40 | Set-Content $cfg -Encoding utf8
    (New-Object -ComObject Shell.Application).MinimizeAll(); Start-Process "$app\NexoDock.exe"; Start-Sleep 12
    $antes = Foto "$($x[0])-fechados" $cor
    $a = Start-Process charmap -PassThru; Start-Sleep 2; $b = Start-Process notepad -PassThru; Start-Sleep 5; Get-Process | Where-Object MainWindowTitle | ForEach-Object { Write-Host "Janela: $($_.ProcessName) | $($_.MainWindowTitle)" }
    $depois = Foto "$($x[0])-abertos" $cor
    $a, $b | Stop-Process -Force -ErrorAction SilentlyContinue
    if ($depois -lt $antes + 60) { Get-Content "$dados\logs\nexodock.log" -Tail 25 -Encoding utf8 | Write-Host; throw "FALHOU: o destaque não apareceu no tema $($x[0])." }; Write-Host "OK  destaque visível no tema $($x[0])"
  }
  if (Select-String -Path "$dados\logs\nexodock.log" -Pattern 'ERRO|Exception' -Quiet) { Get-Content "$dados\logs\nexodock.log" -Tail 40 -Encoding utf8 | Write-Host }
} finally { Sair }
