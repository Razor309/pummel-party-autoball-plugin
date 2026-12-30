#!/bin/bash
# Baut alles und prueft es ohne das Spiel. Aendert nichts im Spielordner.
# Aufruf in Git Bash:  bash pruefen.sh   (nur einzelne Tests des Rechenkerns: Namen anhaengen)
cd "$(dirname "$0")" || exit 1
GAME="${GAMEDIR:-C:\\Program Files (x86)\\Steam\\steamapps\\common\\Pummel Party}"
build() { ( cd "$1" && dotnet build -c Release -v q --nologo "-p:GameDir=$GAME" > build.log 2>&1 || { echo "BAUFEHLER in $1"; grep -E 'error' build.log | sort -u | head; exit 1; } ); }
run() { timeout 110 dotnet tests/bin/Release/net10.0/GunGame.Tests.dll "$@"; }
[ $# -gt 0 ] && { build tests && run "$@"; exit $?; }

fail=0; pids=(); for p in src/Plugin tests tests/PatchCheck tests/MonoHost; do build "$p" & pids+=($!); done
for p in "${pids[@]}"; do wait "$p" || fail=1; done
[ $fail = 0 ] || exit 1

# Kopien der anderen Plugins, damit deren Ordner nicht gesperrt sind, waehrend dort gebaut wird. Die Ping-Anzeige hat keine eigene Nachricht.
rm -rf tests/PatchCheck/bin/andere; mkdir -p tests/PatchCheck/bin/andere; root="$(cygpath -w "$PWD")"; others=()
for d in ../*/src/Plugin/bin/Release/net472/*.Plugin.dll; do case "$d" in *gungame*|*pinganzeige*) continue;; esac
  cp "$d" tests/PatchCheck/bin/andere/ && others+=("$root\\tests\\PatchCheck\\bin\\andere\\$(basename "$d")"); done

log=tests/PatchCheck/bin/lauf.log
run > tests/bin/lauf.log 2>&1 & a=$!
timeout 100 tests/MonoHost/bin/Release/net10.0/MonoHost.exe "$GAME" "$root\\tests\\PatchCheck\\bin\\Release\\net472\\PatchCheck.exe" "$GAME" "$root\\src\\Plugin\\bin\\Release\\net472\\GunGame.Plugin.dll" "${others[@]}" > "$log" 2>&1 & b=$!
wait $a || fail=1; wait $b || fail=1
echo "== Rechenkern"; cat tests/bin/lauf.log
echo; echo "== Eingriffe ins Spiel (in der Laufzeit des Spiels)"
grep -aE '^(ok|FEHLER|AUSNAHME|Alle|[0-9]+ Pruef)' "$log"   # Meldungen "cant resolve internal call" sind ohne Unity normal
echo; [ $fail = 0 ] && echo "Alle Tests bestanden." || echo "FEHLGESCHLAGEN"
exit $fail
