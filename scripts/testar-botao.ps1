<#
.SYNOPSIS
  Usa a interface do aplicativo instalado como uma pessoa faria: abre as configurações, clica em verificar e atualiza pelo GitHub.
.PARAMETER Instalador  Versão que será instalada antes do teste.
.PARAMETER Versao      Versão publicada que deve ser instalada pelo botão. Sem ela, só confere a resposta do botão.
.NOTES
  Altera a instalação do Nexo Dock do usuário atual. Só roda em máquinas descartáveis, como as do GitHub Actions.
#>
param([Parameter(Mandatory)][string]$Instalador, [string]$Versao = '')
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'Este teste altera a instalação do usuário e só roda no GitHub Actions (variável CI).' }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [System.Windows.Automation.AutomationElement]; $T = [System.Windows.Automation.TreeScope]
$app = "$env:LocalAppData\Programs\Nexo Dock"; $dados = "$env:LocalAppData\NexoDock"; $cfg = "$dados\configuracoes.json"
function Conferir($ok, $texto) { if (-not $ok) { throw "FALHOU: $texto" }; Write-Host "OK  $texto" }
function VersaoInstalada { (Get-Item "$app\NexoDock.exe").VersionInfo.ProductVersion.Trim() }
function Docks { @(Get-Process NexoDock -ErrorAction SilentlyContinue) }
function Nomes($raiz) { $raiz.FindAll($T::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { try { $_.Current.Name } catch { } } | Where-Object { $_ } }
function Achar($raiz, [string]$padrao, [string]$tipo, [int]$s = 25) {
  for ($i = 0; $i -lt $s * 2; $i++) {
    $alvo = if ($raiz) { $raiz } else { $A::RootElement }; $onde = if ($raiz) { $T::Descendants } else { $T::Children }
    foreach ($e in $alvo.FindAll($onde, [System.Windows.Automation.Condition]::TrueCondition)) {
      try { if ($e.Current.Name -match $padrao -and (-not $tipo -or $e.Current.ControlType.ProgrammaticName -eq "ControlType.$tipo")) { return $e } } catch { }
    }
    Start-Sleep -Milliseconds 500
  }
  throw "Não encontrei na tela: $padrao"
}
function Clicar($e) { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Configuracoes([string]$secao) {
  Start-Process "$app\NexoDock.exe" '--configuracoes'
  $w = Achar $null '^Configurações do Nexo Dock$' 'Window' 40
  (Achar $w "^$secao$" 'ListItem').GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 1; $w
}
function Janela($w, $padrao) { try { Achar $w $padrao 'Window' 12 } catch { Achar $null $padrao 'Window' 12 } }

try {
  $p = Start-Process $Instalador '/VERYSILENT /SUPPRESSMSGBOXES /TEMA=nexo-dark /SUBSTITUIR=0 /INICIAR=0' -PassThru -Wait; Conferir ($p.ExitCode -eq 0) "instalada a versão $(VersaoInstalada)"
  $antiga = VersaoInstalada
  $j = Get-Content $cfg -Raw -Encoding utf8 | ConvertFrom-Json; $j.FirstRunDone = $true
  $legada = [version]$antiga -lt [version]'1.5.0'
  if ($legada) { $j.Updates.ManifestUrl = 'https://github.com/thuf86/nexo-dock/releases/latest/download/atualizacao.json' }
  $j | ConvertTo-Json -Depth 40 | Set-Content $cfg -Encoding utf8

  if ($Versao) {
    $w = Configuracoes $(if ($legada) { 'Atualizações' } else { 'Sobre' })
    Clicar (Achar $w $(if ($legada) { '^Verificar agora$' } else { '^Verificar atualizações$' }) 'Button')
    $d = Janela $w ([regex]::Escape("Versão $Versao dispon")); Write-Host "OK  o aplicativo encontrou a versão $Versao"
    Clicar (Achar $d $(if ($legada) { '^Baixar e instalar$' } else { '^Atualizar agora$' }) 'Button')
    $ok = $false; for ($i = 0; $i -lt 180 -and -not $ok; $i++) { Start-Sleep 1; $ok = (Test-Path "$app\NexoDock.exe") -and (VersaoInstalada) -eq $Versao -and (Docks).Count -eq 1 -and (Select-String -Path "$dados\logs\nexodock.log" -SimpleMatch "Nexo Dock $Versao iniciando" -Quiet) }
    Conferir $ok "atualizado de $antiga para $Versao pelo botão e reaberto sozinho"; Start-Sleep 8
  }
  $w = Configuracoes 'Sobre'
  Clicar (Achar $w '^Verificar atualizações$' 'Button')
  $r = (Achar $w '^(Você está utilizando a versão mais recente|Não foi possível|Sem conexão|O GitHub está|A atualização foi recusada)' '' 30).Current.Name
  Write-Host "Resposta do botão: $r"
  if ($Versao) { Conferir ($r -match 'versão mais recente') 'depois de atualizar, o botão informa que está na versão mais recente' }
  else { Conferir ($r -match 'versão mais recente|Não foi possível consultar') 'o botão consulta o GitHub e responde' }
  if (-not $Versao) {
  # Botão "Restaurar padrão": muda preferências no arquivo, clica como uma pessoa e confere o que voltou e o que ficou.
  Start-Process "$app\NexoDock.exe" '--sair' -Wait; Start-Sleep 4; Docks | Stop-Process -Force -ErrorAction SilentlyContinue
  $j = Get-Content $cfg -Raw -Encoding utf8 | ConvertFrom-Json; $q = $j.Profiles[0]; $itens = @($q.Docks[0].Items).Count
  $q.Name = 'Perfil do teste'; $q.ThemeId = 'nexo-neon'; $q.Docks[0].Layout.IconSize = 90; $j.Animation.Speed = 2; $j | ConvertTo-Json -Depth 40 | Set-Content $cfg -Encoding utf8
  Start-Process "$app\NexoDock.exe"; Start-Sleep 8
  $w = Configuracoes 'Geral'; Clicar (Achar $w '^Restaurar padrão$' 'Button')
  $d = Janela $w '^Restaurar configurações padrão'; Clicar (Achar $d '^Restaurar padrão$' 'Button'); Start-Sleep 5
  $j = Get-Content $cfg -Raw -Encoding utf8 | ConvertFrom-Json; $q = $j.Profiles[0]
  Conferir ($q.ThemeId -eq 'nexo-dark' -and $q.Docks[0].Layout.IconSize -eq 48 -and $j.Animation.Speed -eq 1) 'tema, tamanho e efeitos voltaram ao padrão pelo botão'
  Conferir ($q.Name -eq 'Perfil do teste' -and @($q.Docks[0].Items).Count -eq $itens) 'perfil e aplicativos fixados foram mantidos'
  Conferir (@(Get-ChildItem $dados -Recurse -Filter 'antes-do-padrao-*.nexobackup').Count -eq 1) 'backup criado antes de restaurar'
  }
} catch {
  foreach ($f in "$dados\logs\nexodock.log", "$dados\logs\atualizacao.log") { if (Test-Path $f) { Write-Host "--- $f"; Get-Content $f -Tail 40 -Encoding utf8 | Write-Host } }
  if ($w) { try { Write-Host 'Textos na janela:'; Nomes $w | Select-Object -First 60 | Write-Host } catch { } }
  throw
} finally { if (Test-Path "$app\NexoDock.exe") { Start-Process "$app\NexoDock.exe" '--sair' -Wait }; Start-Sleep 2; Docks | Stop-Process -Force -ErrorAction SilentlyContinue }
