#!/usr/bin/env bash
# Compila o Nexo Dock no Linux/macOS: testes, publicação, versão portátil e instalador.
# Uso: scripts/compilar.sh [--sem-testes]
# Para gerar o instalador, defina ISCC com o comando do Inno Setup 7 (ex.: ISCC="wine64 /opt/inno7/ISCC.exe").
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
versao=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
rm -rf dist/app dist/portatil; mkdir -p dist

[ "${1:-}" = "--sem-testes" ] || dotnet test tests/NexoDock.Core.Tests -c Release --nologo
dotnet publish src/NexoDock.App -c Release -o dist/app --nologo
dotnet publish src/NexoDock.Recovery -c Release -o dist/app --nologo
cp -r docs/licencas dist/app/licencas
cp scripts/Restaurar-Windows.cmd docs/MANUAL.md docs/RECUPERACAO.md dist/app/

mkdir -p dist/portatil && cp -r dist/app "dist/portatil/Nexo Dock"
cp installer/portatil.txt "dist/portatil/Nexo Dock/"
rm -f dist/Nexo-Dock-Portatil.zip
(cd dist/portatil && python3 -c 'import shutil; shutil.make_archive("../Nexo-Dock-Portatil","zip",".")')
rm -rf dist/portatil

if [ -n "${ISCC:-}" ]; then
  $ISCC /Qp "/DVersao=$versao" installer/NexoDock.iss
else
  echo "ISCC não definido: instalador não gerado."
fi
(cd dist && sha256sum Nexo-Dock-* > SHA256SUMS.txt && cat SHA256SUMS.txt)
