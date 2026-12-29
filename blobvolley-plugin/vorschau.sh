#!/bin/bash
# Vorschaubild der Mod aus den Bildern des Plugins, ohne das Spiel. Danach baut  node blobvolley.mjs  es in die Mod ein.
cd "$(dirname "$0")" || exit 1
raw=tests/bin/vorschau
( cd tests && dotnet build -c Release -v q --nologo > build.log 2>&1 ) || { grep error tests/build.log | sort -u | head; exit 1; }
dotnet tests/bin/Release/net10.0/BlobVolley.Tests.dll bild $raw > /dev/null && python ../../tools/titel.py $raw/titel.ppm ../../assets/out/vorschau_blobvolley.png "BLOB-VOLLEYBALL" "Zwei Teams, ein Ball, höchstens drei Berührungen"
