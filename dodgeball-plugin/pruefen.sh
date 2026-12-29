#!/bin/bash
# Baut alles und prueft es ohne das Spiel. Aendert nichts im Spielordner.
# Aufruf in Git Bash:  bash pruefen.sh   (nur einzelne Tests des Rechenkerns: Namen anhaengen)
cd "$(dirname "$0")" || exit 1
GAME="${GAMEDIR:-C:\\Program Files (x86)\\Steam\\steamapps\\common\\Pummel Party}"
build() { ( cd "$1" && dotnet build -c Release -v q --nologo "-p:GameDir=$GAME" > build.log 2>&1 || { echo "BAUFEHLER in $1"; grep -E 'error' build.log | sort -u | head; exit 1; } ); }
run() { timeout 110 dotnet tests/bin/Release/net10.0/Dodgeball.Tests.dll "$@"; }
[ $# -gt 0 ] && { build tests && run "$@"; exit $?; }

fail=0; pids=(); for p in src/Plugin tests tests/PatchCheck tests/MonoHost; do build "$p" & pids+=($!); done
for p in "${pids[@]}"; do wait "$p" || fail=1; done
[ $fail = 0 ] || exit 1

# Kopien der anderen Plugins, damit deren Ordner nicht gesperrt sind, waehrend dort gebaut wird.
rm -rf tests/PatchCheck/bin/andere; mkdir -p tests/PatchCheck/bin/andere; root="$(cygpath -w "$PWD")"; others=()
for d in sideswipe-plugin/src/Plugin/bin/Release/net472/Sideswipe.Plugin.dll slapparty-plugin/src/Plugin/bin/Release/net472/SlapParty.Plugin.dll; do
  cp "../$d" tests/PatchCheck/bin/andere/ 2>/dev/null && others+=("$root\\tests\\PatchCheck\\bin\\andere\\$(basename "$d")"); done

# Alles Folgende haengt nicht voneinander ab. Die langen Tests spielen ganze Runden und laufen neben den kurzen her.
pids=(); long=(SameSkillAtEveryPing NoRocketGetsLost TwoRocketsOnline BotRounds BotSkills)
for t in kurz "${long[@]}"; do run "$t" > "tests/bin/$t.log" 2>&1 & pids+=($!); done
log=tests/PatchCheck/bin/lauf.log
timeout 60 tests/MonoHost/bin/Release/net10.0/MonoHost.exe "$GAME" "$root\\tests\\PatchCheck\\bin\\Release\\net472\\PatchCheck.exe" "$GAME" "$root\\src\\Plugin\\bin\\Release\\net472\\Dodgeball.Plugin.dll" "${others[@]}" > "$log" 2>&1 & pids+=($!)
for p in "${pids[@]}"; do wait "$p" || fail=1; done
echo "== Rechenkern"; for t in kurz "${long[@]}"; do grep -v '^Alle Tests' "tests/bin/$t.log"; done
echo; echo "== Eingriffe ins Spiel (in der Laufzeit des Spiels)"
grep -aE '^(ok|FEHLER|AUSNAHME|Alle|[0-9]+ Pruef)' "$log"   # Meldungen "cant resolve internal call" sind ohne Unity normal
echo; [ $fail = 0 ] && echo "Alle Tests bestanden." || echo "FEHLGESCHLAGEN"
exit $fail
