#!/bin/bash
# Zeichnet alle Vorschauszenen nach tests/bin/bild
cd "$(dirname "$0")"; (cd tests && dotnet build -c Release -v q --nologo 2>&1 | grep error | sort -u | head -5); dotnet tests/bin/Release/net10.0/Pfeilhagel.Tests.dll bild tests/bin/bild && python vorschau.py tests/bin/bild
