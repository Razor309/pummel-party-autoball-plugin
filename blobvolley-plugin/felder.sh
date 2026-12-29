#!/bin/bash
# Bots spielen alle Aufstellungen, zum Beispiel:  bash felder.sh runden=300 Half4=16 nur=4-4
cd "$(dirname "$0")/tests" || exit 1
dotnet build -c Release -v q --nologo > build.log 2>&1 || { echo "BAUFEHLER"; grep -E 'error' build.log | sort -u | head; exit 1; }
dotnet bin/Release/net10.0/BlobVolley.Tests.dll felder "$@"
