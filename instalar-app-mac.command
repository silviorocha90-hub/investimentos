#!/bin/bash
set -euo pipefail
[[ "$(uname -s)" == Darwin ]] || { echo 'Instalador exclusivo para macOS.' >&2; exit 1; }
ROOT="$(cd "$(dirname "$0")" && pwd)"
APP="$HOME/Applications/Aportiva.app"
ICON="$ROOT/scripts/mac/Aportiva.icns"
[[ -f "$ICON" ]] || { echo 'Ícone não encontrado. Atualize o repositório antes de instalar.' >&2; exit 1; }
mkdir -p "$HOME/Applications"
if [[ ! -e "$APP" ]]; then
  /usr/bin/osacompile -o "$APP" "$ROOT/scripts/mac/Aportiva.applescript"
elif [[ ! -f "$APP/Contents/Resources/iniciador.txt" ]]; then
  echo 'Existe outro aplicativo chamado Aportiva.app. Renomeie-o antes de instalar.' >&2
  exit 1
fi
printf '%s' "$ROOT/iniciar-local.command" > "$APP/Contents/Resources/iniciador.txt"
cp "$ICON" "$APP/Contents/Resources/Aportiva.icns"
/usr/libexec/PlistBuddy -c 'Set :CFBundleIconFile Aportiva.icns' "$APP/Contents/Info.plist" || \
  /usr/libexec/PlistBuddy -c 'Add :CFBundleIconFile string Aportiva.icns' "$APP/Contents/Info.plist"
# Alterar recursos invalida a assinatura anterior do applet. Assina localmente.
/usr/bin/codesign --force --sign - "$APP"
touch "$APP"
printf '\nAplicativo instalado/atualizado com o logo em %s\nArraste-o para o Dock para abrir com um clique.\n' "$APP"
/usr/bin/open -R "$APP"
