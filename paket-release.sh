#!/bin/bash
# Veröffentlicht ein Plugin-Paket als neuestes GitHub-Release. Ab dann lädt es der Installationsassistent bei jedem Mitspieler.
# Aufruf: bash paket-release.sh ../../weitergabe/Minigame-Plugins-<Datum>.zip [--ausfuehren]. Ohne --ausfuehren nur prüfen.
set -euo pipefail
repo=Razor309/pummel-party-autoball-plugin
zip="$1"; name="$(basename "$zip" .zip)"; tag="paket-${name#Minigame-Plugins-}"
[[ "$name" =~ ^Minigame-Plugins-[0-9]{4}-[0-9]{2}-[0-9]{2}(-[0-9]+)?$ ]] || { echo "Kein fertiges Paket: $name"; exit 1; }
info="$(unzip -p "$zip" BepInEx/plugins/Minigame-Plugins.txt | tr -d '\r' | sed '1s/^\xEF\xBB\xBF//')"
grep -q '^Dateien:$' <<<"$info" || { echo 'Paket ohne Dateiliste, mit paket-alle.py neu packen.'; exit 1; }
t="$(mktemp -d)"; trap 'rm -rf "$t"' EXIT
cp "$zip" "$t/Minigame-Plugins.zip"  # fester Name, damit die Adresse im Installer gleich bleibt
sed '/^Dateien:$/,$d' <<<"$info" > "$t/text.md"
echo "$tag"; cat "$t/text.md"
[ "${2:-}" = --ausfuehren ] || { echo 'Nur geprüft, nichts veröffentlicht.'; exit 0; }
gh release create "$tag" "$(cygpath -m "$t")/Minigame-Plugins.zip" -R "$repo" --target main --latest --title "$name" --notes-file "$(cygpath -m "$t")/text.md"
