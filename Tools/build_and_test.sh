#!/bin/sh
# Baut das Spiel (Batch) und startet den Selbsttest. Aufruf: sh Tools/build_and_test.sh [nur-build]
L="$TEMP/gtm_build.log"
"/c/Program Files/Unity/Hub/Editor/6000.0.85f2/Editor/Unity.exe" -batchmode -quit -projectPath "$(pwd -W)" -executeMethod GT.EditorTools.BuildGame.BuildWindows -logFile "$L"
grep -E "error CS|BUILD|\[Auto\]" "$L" | sort -u
[ "$1" = "nur-build" ] && exit 0
cd "Builds/${GT_OUT:-GT}" && rm -f selftest.txt && timeout 1800 ./GTRennen.exe -batchmode -nographics -selftest -mobile -logFile selftest.log; echo "exit=$?"; cat selftest.txt
