#!/bin/bash
# Packt Builds/GT (nur das Spiel, keine Testdateien) nach Builds/GTRennen-Windows.zip
cd "$(dirname "$0")/.." || exit 1
P=Builds/pc_paket; rm -rf "$P" Builds/GTRennen-Windows.zip; mkdir -p "$P"
cp -r Builds/GT/{GTRennen.exe,GTRennen_Data,MonoBleedingEdge,D3D12,UnityPlayer.dll,UnityCrashHandler64.exe} "$P"/ || exit 1
cp README.md "$P/Lizenzen.md"
cat > "$P/LIESMICH.txt" <<'T'
GT RENNEN fuer Windows

Starten: GTRennen.exe
Beim ersten Start warnt Windows ("Der Computer wurde durch Windows geschuetzt"), weil das Spiel
nicht signiert ist: "Weitere Informationen" und dann "Trotzdem ausfuehren".

Den ganzen Ordner entpacken und an einen Ort legen, an dem du schreiben darfst (z. B. Desktop oder
Dokumente, nicht "Programme"). Dann kann sich das Spiel selbst aktualisieren.

Lenkrad, Gamepad und Tastatur stellst du im Spiel unter "Steuerung" ein.
Lizenzen aller Modelle: Lizenzen.md. Das Porsche-911-Modell und einige andere duerfen nur nicht-kommerziell genutzt werden.
T
sed -i 's/$/\r/' "$P/LIESMICH.txt"
# tar von Windows schreibt normale Schraegstriche (PowerShell nicht, manche Entpacker stolpern darueber)
(cd "$P" && /c/Windows/System32/tar.exe -a -c -f ../GTRennen-Windows.zip *) || exit 1
rm -rf "$P"; ls -la Builds/GTRennen-Windows.zip
