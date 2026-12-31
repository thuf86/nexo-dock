<#
.SYNOPSIS
  Compila o Nexo Dock no Windows: testes, publicação, versão portátil e instalador.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\compilar.ps1
.NOTES
  Requer o SDK do .NET 10 e, para o instalador, o Inno Setup 7 (64 bits).
  Para assinar, informe -Certificado com a impressão digital de um certificado instalado.
#>
param([switch]$SemTestes, [string]$Certificado = '')
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$versao = ([xml](Get-Content Directory.Build.props)).Project.PropertyGroup[0].Version
function Executar([string]$exe, [string[]]$argumentos) { & $exe @argumentos; if ($LASTEXITCODE -ne 0) { throw "$exe falhou ($LASTEXITCODE)." } }
function Assinar([string[]]$arquivos) {
  if (-not $Certificado) { return }
  $signtool = (Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" | Sort-Object FullName | Select-Object -Last 1).FullName
  if (-not $signtool) { throw 'signtool.exe não encontrado (instale o Windows SDK).' }
  Executar $signtool (@('sign','/sha1',$Certificado,'/fd','SHA256','/tr','http://timestamp.digicert.com','/td','SHA256') + $arquivos)
}

foreach ($p in 'dist\app','dist\portatil') { if (Test-Path $p) { Remove-Item $p -Recurse -Force } }
New-Item dist -ItemType Directory -Force | Out-Null

if (-not $SemTestes) { Executar dotnet @('test','tests\NexoDock.Core.Tests','-c','Release','--nologo') }
Executar dotnet @('publish','src\NexoDock.App','-c','Release','-o','dist\app','--nologo')
Executar dotnet @('publish','src\NexoDock.Recovery','-c','Release','-o','dist\app','--nologo')
Copy-Item docs\licencas dist\app\licencas -Recurse
Copy-Item scripts\Restaurar-Windows.cmd, docs\MANUAL.md, docs\RECUPERACAO.md dist\app
Assinar @('dist\app\NexoDock.exe','dist\app\NexoDock.dll','dist\app\NexoDock.Recovery.exe','dist\app\NexoDock.Recovery.dll')

New-Item dist\portatil -ItemType Directory | Out-Null
Copy-Item dist\app 'dist\portatil\Nexo Dock' -Recurse
Copy-Item installer\portatil.txt 'dist\portatil\Nexo Dock'
Compress-Archive 'dist\portatil\Nexo Dock' dist\Nexo-Dock-Portatil.zip -Force
Remove-Item dist\portatil -Recurse -Force
if (Test-Path dist\Nexo-Dock-Setup.exe) { Remove-Item dist\Nexo-Dock-Setup.exe }

$iscc = @($env:ISCC, "$env:ProgramFiles\Inno Setup 7\ISCC.exe", "$env:LocalAppData\Programs\Inno Setup 7\ISCC.exe") | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if ($iscc) { Executar $iscc @('/Qp', "/DVersao=$versao", 'installer\NexoDock.iss'); Assinar @('dist\Nexo-Dock-Setup.exe') }
else { Write-Warning 'Inno Setup 7 não encontrado: instalador não gerado. https://jrsoftware.org/isdl.php' }

Get-ChildItem dist\Nexo-Dock-* | ForEach-Object { "{0}  {1}" -f (Get-FileHash $_ -Algorithm SHA256).Hash.ToLower(), $_.Name } | Tee-Object dist\SHA256SUMS.txt
