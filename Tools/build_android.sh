#!/bin/sh
# Baut die Android-APK (Batch) nach Builds/Android/GTMobile.apk. Braucht "Android Build Support" im Unity Hub.
L="$TEMP/gtm_android.log"
"/c/Program Files/Unity/Hub/Editor/6000.0.85f2/Editor/Unity.exe" -batchmode -quit -projectPath "$(pwd -W)" -buildTarget Android -executeMethod GT.EditorTools.BuildAndroid.Build -logFile "$L"
echo "exit=$?"
grep -E "error CS|BUILD|Android Build Support" "$L" | sort -u
