#!/bin/bash
# Baut alles und prueft es ohne das Spiel. Aendert nichts im Spielordner.
# Aufruf in Git Bash:  bash pruefen.sh
cd "$(dirname "$0")" || exit 1
GAME="${GAMEDIR:-C:\\Program Files (x86)\\Steam\\steamapps\\common\\Pummel Party}"
fail=0
build() { ( cd "$1" && dotnet build -c Release -v q --nologo "-p:GameDir=$GAME" > build.log 2>&1 || { echo "BAUFEHLER in $1"; grep -E 'error' build.log | sort -u | head; exit 1; } ); }
pids=(); for p in src/Plugin tests tests/PatchCheck tests/MonoHost; do build "$p" & pids+=($!); done
for p in "${pids[@]}"; do wait "$p" || fail=1; done
[ $fail = 0 ] || exit 1

# Die Teile haengen nicht voneinander ab und laufen gleichzeitig.
core=tests/bin/lauf.log; log=tests/PatchCheck/bin/lauf.log; root="$(cygpath -w "$PWD")"
dotnet tests/bin/Release/net10.0/Sideswipe.Tests.dll "ohne=Partien" > "$core" 2>&1 & a=$!
dotnet tests/bin/Release/net10.0/Sideswipe.Tests.dll "nur=Partien" > "$core.2" 2>&1 & c=$!
timeout 60 tests/MonoHost/bin/Release/net10.0/MonoHost.exe "$GAME" "$root\\tests\\PatchCheck\\bin\\Release\\net472\\PatchCheck.exe" "$GAME" "$root\\src\\Plugin\\bin\\Release\\net472\\Sideswipe.Plugin.dll" "$(cygpath -w "$PWD/..")\\slapparty-plugin\\src\\Plugin\\bin\\Release\\net472\\SlapParty.Plugin.dll" > "$log" 2>&1 & b=$!
wait $a || fail=1; wait $c || fail=1; wait $b || fail=1
echo "== Rechenkern"; cat "$core" "$core.2"
echo; echo "== Eingriffe ins Spiel (in der Laufzeit des Spiels)"
grep -aE '^(ok|FEHLER|AUSNAHME|Alle|[0-9]+ Pruef)' "$log"   # Meldungen "cant resolve internal call" sind ohne Unity normal
exit $fail
