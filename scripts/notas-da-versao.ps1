<# .SYNOPSIS Extrai de docs/HISTORICO.md as notas da versão atual. Falha se a versão não estiver descrita. #>
param([Parameter(Mandatory)][string]$Versao, [Parameter(Mandatory)][string]$Saida)
$ErrorActionPreference = 'Stop'
$t = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\docs\HISTORICO.md')) -replace "`r", ''
$m = [regex]::Match($t, "(?ms)^## $([regex]::Escape($Versao))\n(.+?)(?=^## |\z)")
if (-not $m.Success -or -not $m.Groups[1].Value.Trim()) { throw "docs/HISTORICO.md não descreve a versão $Versao." }
[IO.File]::WriteAllText($Saida, (($m.Groups[1].Value.Trim() -replace '(?m)^- ', '• ') + "`n"))
