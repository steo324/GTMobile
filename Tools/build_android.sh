#!/bin/sh
# Baut die Android-APK (Batch) nach Builds/Android/GTMobile.apk. Braucht "Android Build Support" im Unity Hub.
L="$TEMP/gtm_android.log"
"/c/Program Files/Unity/Hub/Editor/6000.0.85f2/Editor/Unity.exe" -batchmode -quit -projectPath "$(pwd -W)" -buildTarget Android -executeMethod GT.EditorTools.BuildAndroid.Build -logFile "$L"
R=$?; echo "exit=$R"
[ "$R" = 0 ] || { grep -m3 -iE "fatal|another Unity|error" "$L"; echo "BAU FEHLGESCHLAGEN: die alte APK liegt noch da, nicht veroeffentlichen"; exit 1; }
grep -E "error CS|BUILD|Android Build Support" "$L" | sort -u
if grep -q "Shader error" "$L"; then grep "Shader error" "$L" | sort -u; echo "SHADERFEHLER: nicht veroeffentlichen"; exit 1; fi
# Unity entfernt "unbenutzte" Klassen: ohne TerrainCollider faellt man auf dem Handy durch die Wiese (am PC nicht zu sehen)
for k in TerrainCollider MeshCollider BoxCollider CapsuleCollider Rigidbody; do grep -q "RegisterUnityClass<$k>(" Library/Bee/artifacts/Android/il2cppOutput/UnityClassRegistration.cpp || { echo "KLASSE FEHLT IM BAU: $k (Assets/GT/link.xml), nicht veroeffentlichen"; exit 1; }; done; echo "KLASSEN OK"
# Updates im Spiel klappen nur, wenn jede Version gleich signiert ist (Schluessel: ~/.android/debug.keystore)
A="/c/Program Files/Unity/Hub/Editor/6000.0.85f2/Editor/Data/PlaybackEngines/AndroidPlayer"
C=$("$A/OpenJDK/bin/java" -jar "$A/SDK/build-tools/36.0.0/lib/apksigner.jar" verify --print-certs Builds/Android/GTMobile.apk | grep -m1 "SHA-256" | sed 's/.*: //')
[ "$C" = 824912ce50e57746722d3747ef4f50061474cb9e7ed1ce393db02e9f592122c8 ] && echo "SIGNATUR OK" || { echo "SIGNATUR FALSCH ($C): nicht veroeffentlichen, Handys lehnen das Update ab"; exit 1; }
