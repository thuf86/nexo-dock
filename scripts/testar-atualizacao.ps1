<#
.SYNOPSIS
  Teste real de atualização no Windows: instala a versão anterior, abre a dock, atualiza por cima e confere o resultado.
  Com -Danificada (um instalador cujo programa não abre), confere também a volta automática à versão anterior.
.NOTES
  Altera a instalação do Nexo Dock do usuário atual. Só roda em máquinas descartáveis, como as do GitHub Actions.
#>
param([Parameter(Mandatory)][string]$Anterior, [Parameter(Mandatory)][string]$Nova, [Parameter(Mandatory)][string]$Versao, [string]$Danificada = '')
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'Este teste altera a instalação do usuário e só roda no GitHub Actions (variável CI).' }
$app = "$env:LocalAppData\Programs\Nexo Dock"; $dados = "$env:LocalAppData\NexoDock"; $cfg = "$dados\configuracoes.json"
Add-Type -Namespace T -Name U -MemberDefinition '[DllImport("user32",CharSet=CharSet.Unicode)] public static extern System.IntPtr FindWindow(string c,string n); [DllImport("user32")] public static extern bool IsWindowVisible(System.IntPtr h);'
function Barra { $h = [T.U]::FindWindow('Shell_TrayWnd', [NullString]::Value); if ($h -eq [IntPtr]::Zero) { return $false }; [T.U]::IsWindowVisible($h) }
function Docks { @(Get-Process NexoDock -ErrorAction SilentlyContinue) }
function Conferir($ok, $texto) { if (-not $ok) { throw "FALHOU: $texto" }; Write-Host "OK  $texto" }
function Esperar([scriptblock]$c, [int]$s = 40) { for ($i = 0; $i -lt $s * 4; $i++) { if (& $c) { return $true }; Start-Sleep -Milliseconds 250 }; $false }
function Resumo { $j = Get-Content $cfg -Raw -Encoding utf8 | ConvertFrom-Json; foreach ($x in 'Updates', 'Schema') { $j.PSObject.Properties.Remove($x) }; $j | ConvertTo-Json -Depth 40 -Compress }
function VersaoDe($arquivo) { (Get-Item $arquivo).VersionInfo.ProductVersion.Trim() }
function Rodar($exe, $argumentos) { $p = Start-Process $exe $argumentos -PassThru; $null = $p.Handle; if (-not $p.WaitForExit(240000)) { $p.Kill(); throw "$exe não terminou." }; $p.ExitCode }

try {
  $barra = Barra; Write-Host "Barra de tarefas do Windows visível antes do teste: $barra"
  Conferir ((Rodar $Anterior '/VERYSILENT /SUPPRESSMSGBOXES /TEMA=nexo-neon /POSICAO=Left /SUBSTITUIR=1 /INICIAR=1') -eq 0) 'versão anterior instalada'
  $antiga = VersaoDe "$app\NexoDock.exe"
  $j = Get-Content $cfg -Raw -Encoding utf8 | ConvertFrom-Json; $j.FirstRunDone = $true; $j | ConvertTo-Json -Depth 40 | Set-Content $cfg -Encoding utf8
  Start-Process "$app\NexoDock.exe"; Conferir (Esperar { (Docks).Count -eq 1 }) "dock $antiga aberta"; Start-Sleep 10
  if ($barra) { Conferir (Esperar { -not (Barra) } 15) 'barra de tarefas substituída pela dock' }
  $antes = Resumo; $id = (Docks)[0].Id

  # O mesmo comando usado pela 1.4.0, que baixa o instalador para uma pasta temporária com este nome.
  $dir = New-Item (Join-Path $env:TEMP 'NexoDockAtualizacaoTeste') -ItemType Directory -Force
  Copy-Item $Nova "$dir\Nexo-Dock-Setup.exe" -Force
  Conferir ((Rodar "$dir\Nexo-Dock-Setup.exe" "/SILENT /SUPPRESSMSGBOXES /LOG=`"$env:TEMP\atualizacao.log`"") -eq 0) 'instalador da atualização concluído'
  Conferir ((VersaoDe "$app\NexoDock.exe") -eq $Versao) "programa atualizado de $antiga para $Versao"
  $reg = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E0D3C1B-4A52-4F0B-9B53-2C7D1E8A9F47}_is1'
  Conferir ((Get-ItemProperty $reg).DisplayVersion -eq $Versao) 'versão registrada no Windows'
  Conferir (Esperar { $d = Docks; $d.Count -eq 1 -and $d[0].Id -ne $id }) 'dock reaberta sozinha'; Start-Sleep 8
  Conferir ((Docks).Count -eq 1) 'uma única instância'
  Conferir (Select-String -Path "$dados\logs\nexodock.log" -SimpleMatch "Nexo Dock $Versao iniciando" -Quiet) 'nova versão iniciada, segundo o log'
  Conferir ((Resumo) -ceq $antes) 'configurações preservadas'
  Conferir (@((Get-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run').GetValueNames() | Where-Object { $_ -match 'Nexo' }).Count -eq 1) 'inicialização automática preservada'
  if ($barra) { Conferir (-not (Barra)) 'barra continua substituída depois da atualização' }
  Conferir (-not (Test-Path "$dados\versao-anterior")) 'cópia da versão anterior removida'

  if ($Danificada) {
    $id = (Docks)[0].Id; $antes = Resumo
    $c = Rodar $Danificada "/SILENT /SUPPRESSMSGBOXES /ATUALIZAR=1 /LOG=`"$env:TEMP\atualizacao.log`""; Write-Host "Instalador danificado terminou com o código $c"
    Conferir ((VersaoDe "$app\NexoDock.exe") -eq $Versao -and (Get-ItemProperty $reg).DisplayVersion -eq $Versao) 'versão danificada desfeita: a anterior voltou'
    Conferir (Esperar { $d = Docks; $d.Count -eq 1 -and $d[0].Id -ne $id }) 'dock anterior reaberta depois da falha'; Start-Sleep 8
    Conferir (Select-String -Path "$dados\logs\nexodock.log" -SimpleMatch '--atualizacao-falhou' -Quiet) 'aviso de falha exibido'
    Conferir ((Resumo) -ceq $antes) 'configurações preservadas depois da falha'
  }

  $null = Rodar "$app\NexoDock.exe" '--sair'
  Conferir (Esperar { (Docks).Count -eq 0 } 15) 'dock encerrada'
  if ($barra) { Conferir (Esperar { Barra } 15) 'barra de tarefas do Windows devolvida' }
} catch {
  foreach ($f in "$env:TEMP\atualizacao.log", "$dados\logs\nexodock.log", "$dados\logs\recuperacao.log") { if (Test-Path $f) { Write-Host "--- $f"; Get-Content $f -Tail 40 -Encoding utf8 | Write-Host } }
  throw
} finally { Docks | Stop-Process -Force -ErrorAction SilentlyContinue }
