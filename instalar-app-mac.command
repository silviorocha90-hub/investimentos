#!/bin/bash
set -euo pipefail
[[ "$(uname -s)" == Darwin ]] || { echo 'Instalador exclusivo para macOS.' >&2; exit 1; }
ROOT="$(cd "$(dirname "$0")" && pwd)"
APP="$HOME/Applications/Aportiva.app"
if [[ -e "$APP" ]]; then
  printf 'O aplicativo já existe em %s. Abra-o pelo Finder.\n' "$APP"
  exit 0
fi
mkdir -p "$HOME/Applications"
/usr/bin/osacompile -o "$APP" "$ROOT/scripts/mac/Aportiva.applescript"
printf '%s' "$ROOT/iniciar-local.command" > "$APP/Contents/Resources/iniciador.txt"
printf '\nAplicativo criado em %s\nArraste-o para o Dock para abrir com um clique.\n' "$APP"
/usr/bin/open -R "$APP"
