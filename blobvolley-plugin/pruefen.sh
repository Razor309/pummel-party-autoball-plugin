#!/bin/bash
# Baut alles und prueft es ohne das Spiel. Aendert nichts im Spielordner.
# Gebaut wird nach bin/pruefen. Erst  bash pruefen.sh --melden  legt die gepruefte DLL dorthin, wo der Hauptchat sie abholt.
# Aufruf in Git Bash:  bash pruefen.sh   (nur Tests, deren Name ein Wort enthaelt:  bash pruefen.sh Netz)
cd "$(dirname "$0")" || exit 1
GAME="${GAMEDIR:-C:\\Program Files (x86)\\Steam\\steamapps\\common\\Pummel Party}"
fail=0
new=src/Plugin/bin/pruefen ready=src/Plugin/bin/Release/net472; melden=0; [ "$1" = --melden ] && { melden=1; shift; }
build() { ( cd "$1" && dotnet build -c Release -v q --nologo "-p:GameDir=$GAME" $2 > build.log 2>&1 || { echo "BAUFEHLER in $1"; grep -E 'error' build.log | sort -u | head -20; exit 1; } ); }
pids=(); for p in src/Plugin tests tests/PatchCheck tests/MonoHost; do build "$p" "$([ $p = src/Plugin ] && echo "-o bin/pruefen")" & pids+=($!); done
for p in "${pids[@]}"; do wait "$p" || fail=1; done
grep -hE 'warning' src/Plugin/build.log tests/build.log | sort -u | head
[ $fail = 0 ] || exit 1

# Beide Teile haengen nicht voneinander ab und laufen gleichzeitig.
core=tests/bin/lauf.log; log=tests/PatchCheck/bin/lauf.log; root="$(cygpath -w "$PWD")"; others="$(cygpath -w "$PWD/..")"
dotnet tests/bin/Release/net10.0/BlobVolley.Tests.dll "$@" > "$core" 2>&1 & a=$!
timeout 60 tests/MonoHost/bin/Release/net10.0/MonoHost.exe "$GAME" "$root\\tests\\PatchCheck\\bin\\Release\\net472\\PatchCheck.exe" "$GAME" "$root\\src\\Plugin\\bin\\pruefen\\BlobVolley.Plugin.dll" "$others\\sideswipe-plugin\\src\\Plugin\\bin\\Release\\net472\\Sideswipe.Plugin.dll" "$others\\slapparty-plugin\\src\\Plugin\\bin\\Release\\net472\\SlapParty.Plugin.dll" > "$log" 2>&1 & b=$!
wait $a || fail=1; wait $b || fail=1
echo "== Rechenkern"; cat "$core"
echo; echo "== Eingriffe ins Spiel (in der Laufzeit des Spiels)"
grep -aE '^(ok|FEHLER|AUSNAHME|Alle|[0-9]+ Pruef)' "$log"   # Meldungen "cant resolve internal call" sind ohne Unity normal
# Die gemeldete DLL aendert sich nur auf Wunsch und nur, wenn alles bestanden ist.
if [ $melden = 1 ] && [ $fail = 0 ] && [ $# = 0 ]; then mkdir -p $ready && cp $new/BlobVolley.Plugin.dll $ready/ && echo && echo "Zum Testen bereit: $ready/BlobVolley.Plugin.dll $(sha256sum < $ready/BlobVolley.Plugin.dll | cut -c1-16)"; fi
exit $fail
