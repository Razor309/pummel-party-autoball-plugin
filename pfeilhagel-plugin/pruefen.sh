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
bin=tests/bin; root="$(cygpath -w "$PWD")"; pids=(); mkdir -p $bin/lauf $bin/andere
parts=(bewegung "pfeile haeuser ablauf nachrichten netzweg" "toene ansicht" "duell2" "duell4" "duell8" bots2 bots4 bots8 netz0 netz50 netz100 netz150)
for p in "${parts[@]}"; do dotnet $bin/Release/net10.0/Pfeilhagel.Tests.dll $p > "$bin/lauf/${p%% *}.log" 2>&1 & pids+=($!); done
# Die anderen Plugins als Kopie, damit ihre Dateien nicht gesperrt sind.
others=()
for o in sideswipe-plugin/src/Plugin/bin/Release/net472/Sideswipe slapparty-plugin/src/Plugin/bin/Release/net472/SlapParty haxball-plugin/src/Plugin/bin/Release/net472/Scheibenkick; do
  f="$bin/andere/${o##*/}.Plugin.dll"; [ -f "../$o.Plugin.dll" ] && cp "../$o.Plugin.dll" "$f"; others+=("$root\\${f//\//\\}"); done
log=$bin/lauf/spiel.log
timeout 60 tests/MonoHost/bin/Release/net10.0/MonoHost.exe "$GAME" "$root\\tests\\PatchCheck\\bin\\Release\\net472\\PatchCheck.exe" "$GAME" "$root\\src\\Plugin\\bin\\Release\\net472\\Pfeilhagel.Plugin.dll" "${others[@]}" > $log 2>&1 & pids+=($!)
for p in "${pids[@]}"; do wait "$p" || fail=1; done
echo "== Rechenkern"; for p in "${parts[@]}"; do cat "$bin/lauf/${p%% *}.log"; done
echo; echo "== Eingriffe ins Spiel (in der Laufzeit des Spiels)"
grep -aE '^(ok|FEHLER|AUSNAHME|Alle|[0-9]+ Pruef)' $log   # Meldungen "cant resolve internal call" sind ohne Unity normal
exit $fail
