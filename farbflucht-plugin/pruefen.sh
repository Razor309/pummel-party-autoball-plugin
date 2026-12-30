#!/bin/bash
# Baut alles und prueft es ohne das Spiel. Aendert nichts im Spielordner.
# Aufruf in Git Bash:  bash pruefen.sh
cd "$(dirname "$0")" || exit 1
GAME="${GAMEDIR:-C:\\Program Files (x86)\\Steam\\steamapps\\common\\Pummel Party}"
fail=0
build() { ( cd "$1" && dotnet build -c Release -v q --nologo "-p:GameDir=$GAME" > build.log 2>&1 || { echo "BAUFEHLER in $1"; grep -E 'error' build.log | sort -u | head -20; exit 1; } ); }
pids=(); for p in src/Plugin tests tests/PatchCheck tests/MonoHost; do build "$p" & pids+=($!); done
for p in "${pids[@]}"; do wait "$p" || fail=1; done
[ $fail = 0 ] || exit 1

# Regeln und Bot-Rennen gleichzeitig, danach die beiden Zeitmessungen ohne diese Last.
root="$(cygpath -w "$PWD")"; log=tests/PatchCheck/bin/lauf.log
echo "== Rechenkern"; t=tests/bin/Release/net10.0/Farbflucht.Tests.dll; pids=()
for p in rest BotRaces OnlineRaces Hearing Outages; do dotnet $t $p > tests/bin/lauf-$p.log 2>&1 & pids+=($!); done
for p in "${pids[@]}"; do wait "$p" || fail=1; done
dotnet $t BotCost > tests/bin/lauf-BotCost.log 2>&1 & c=$!
# Die anderen Plugins als Kopie, damit ihre Dateien nicht gesperrt sind.
others=(); mkdir -p tests/bin/andere
for d in sideswipe slapparty dodgeball blobvolley haxball pfeilhagel vollschwung gungame; do
  f=$(ls ../$d-plugin/src/Plugin/bin/Release/net472/*.Plugin.dll 2>/dev/null | head -1); [ -n "$f" ] && cp "$f" "tests/bin/andere/$d.dll"; others+=("$root\\tests\\bin\\andere\\$d.dll"); done
timeout 60 tests/MonoHost/bin/Release/net10.0/MonoHost.exe "$GAME" "$root\\tests\\PatchCheck\\bin\\Release\\net472\\PatchCheck.exe" "$GAME" "$root\\src\\Plugin\\bin\\Release\\net472\\Farbflucht.Plugin.dll" "${others[@]}" > "$log" 2>&1 || fail=1
wait $c || fail=1; cat tests/bin/lauf-{rest,BotRaces,OnlineRaces,Hearing,Outages,BotCost}.log
echo; echo "== Eingriffe ins Spiel (in der Laufzeit des Spiels)"
grep -aE '^(ok|FEHLER|AUSNAHME|Alle|[0-9]+ Pruef)' "$log"   # Meldungen "cant resolve internal call" sind ohne Unity normal
exit $fail
