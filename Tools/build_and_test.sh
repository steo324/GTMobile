#!/bin/bash
# Baut den PC-Testplayer und startet den Selbsttest parallel: bash Tools/build_and_test.sh [alles|nur-build|nur-test] [rennen|simcade|fahrtest|crash]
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
JOBS="${GT_JOBS:-9}"
T="$2"   # optional nur ein Teil: rennen | simcade | fahrtest | crash
ALL="Kompakt Mieze Maunz Roadster Tuner Mittelmotor Coupe Muscle MuscleS KompaktCup Limousine Sport Hyper Porsche992 Prototyp Formel"
# hoechstens JOBS Prozesse gleichzeitig
go() { while [ "$(jobs -rp | wc -l)" -ge "$JOBS" ]; do sleep 0.3; done; run "$@" & }
if [ "${T:-rennen}" = rennen ]; then
  for t in 0 1 2; do go rennen_Porsche992_$t -track $t -car Porsche992; done
  i=0; for c in Formel Prototyp Hyper Limousine Muscle Kompakt Coupe; do go rennen_${c}_$((i%3)) -track $((i%3)) -car $c; i=$((i+1)); done
fi
if [ "${T:-simcade}" = simcade ]; then i=1; for c in $ALL; do go simcade_${c}_$((i%3)) -part simcade -track $((i%3)) -car $c; i=$((i+1)); done; fi
if [ "${T:-fahrtest}" = fahrtest ]; then for c in $ALL; do go fahrtest_$c -part drive -car $c; done; fi
if [ -z "$T" ] || [ "$T" = kamera ]; then go kamera -part kamera; fi
if [ "${T:-crash}" = crash ]; then for c in $ALL; do go crash_$c -part crash -car $c; done; fi
wait
bad=0
for f in selftest_*.rc; do n=${f%.rc}; echo "== $n exit=$(cat $f)"; [ "$(cat $f)" = 0 ] || bad=1; grep -vE "^      .* Runde [0-9]+:|t=[0-9]+ s:" "$n.txt"; done
echo "GESAMT: $([ $bad = 0 ] && echo OK || echo FEHLER)"
exit $bad
