#!/bin/sh
# Baut den PC-Testplayer und startet den Selbsttest parallel: sh Tools/build_and_test.sh [alles|nur-build|nur-test] [rennen|simcade|fahrtest]
L="$TEMP/gtm_build.log"
if [ "$1" != "nur-test" ]; then
  "/c/Program Files/Unity/Hub/Editor/6000.0.85f2/Editor/Unity.exe" -batchmode -quit -projectPath "$(pwd -W)" -executeMethod GT.EditorTools.BuildGame.BuildWindows -logFile "$L"
  rc=$?
  grep -E "error CS|BUILD|\[Auto\]" "$L" | sort -u
  [ $rc -ne 0 ] && exit $rc
fi
[ "$1" = "nur-build" ] && exit 0
cd "Builds/${GT_OUT:-GT}" || exit 1
rm -f selftest_*.txt selftest_*.rc
run() { n=$1; shift; timeout 900 ./GTRennen.exe -batchmode -nographics -selftest -mobile "$@" -out "selftest_$n.txt" -logFile "selftest_$n.log" >/dev/null 2>&1; echo $? > "selftest_$n.rc"; }
T="$2"   # optional nur ein Teil: rennen | simcade | fahrtest
[ "${T:-rennen}" = rennen ] && { run rennen0 -track 0 & run rennen1 -track 1 & run rennen2 -track 2 & }
[ "${T:-simcade}" = simcade ] && { run simcade0 -part simcade -track 0 & run simcade1 -part simcade -track 1 & run simcade2 -part simcade -track 2 & }
[ "${T:-fahrtest}" = fahrtest ] && { run fahrtest -part drive & }
wait
bad=0
for f in selftest_*.rc; do n=${f%.rc}; echo "== $n exit=$(cat $f)"; [ "$(cat $f)" = 0 ] || bad=1; grep -vE "^      .* Runde [0-9]+:|t=[0-9]+ s:" "$n.txt"; done
echo "GESAMT: $([ $bad = 0 ] && echo OK || echo FEHLER)"
exit $bad
