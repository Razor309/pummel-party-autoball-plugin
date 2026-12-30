#!/bin/bash
# Schneller Lauf nur des Rechenkerns, Teile gleichzeitig:  bash t.sh [teile]
cd "$(dirname "$0")/tests" && dotnet build -c Release -v q --nologo 2>&1 | grep -E "error" | sed 's/ \[C:.*//;s/.*pfeilhagel-plugin.//' | sort -u | head -20
D=bin/Release/net10.0/Pfeilhagel.Tests.dll; mkdir -p bin/lauf; [ "$1" = wo ] && { X=wo; shift; }
for p in "$@"; do dotnet $D $p $X > bin/lauf/$p.log 2>&1 & done; wait
for p in "$@"; do cat bin/lauf/$p.log; done
