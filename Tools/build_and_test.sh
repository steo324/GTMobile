#!/bin/bash
# Baut den PC-Testplayer und startet den Selbsttest parallel: bash Tools/build_and_test.sh [alles|nur-build|nur-test] [rennen|simcade|fahrtest|crash|kamera|netz|feld|ki]
L="$TEMP/gtm_build.log"
if [ "$1" != "nur-test" ]; then
  "/c/Program Files/Unity/Hub/Editor/6000.0.85f2/Editor/Unity.exe" -batchmode -quit -projectPath "$(pwd -W)" -executeMethod GT.EditorTools.BuildGame.BuildWindows -logFile "$L"
  rc=$?
  grep -E "error CS|BUILD|\[Auto\]" "$L" | sort -u
  [ $rc -ne 0 ] && exit $rc
  # Unity baut trotz Shaderfehlern weiter, der Effekt fehlt dann im Spiel
  if grep -q "ohne drehende Raeder" "$L"; then grep "ohne drehende Raeder" "$L" | sort -u; echo "RADFEHLER"; exit 1; fi
  if grep -q "Shader error" "$L"; then grep "Shader error" "$L" | sort -u; echo "SHADERFEHLER"; exit 1; fi
fi
[ "$1" = "nur-build" ] && exit 0
cd "Builds/${GT_OUT:-GT}" || exit 1
rm -f selftest_*.txt selftest_*.rc
# pc_...: wie am PC gespielt (200 Hz Physik), alles andere wie auf dem Handy
run() { n=$1; shift; M=-mobile; case $n in pc_*) M=;; esac; timeout 900 ./GTRennen.exe -batchmode -nographics -selftest $M "$@" -out "selftest_$n.txt" -logFile "selftest_$n.log" >/dev/null 2>&1; echo $? > "selftest_$n.rc"; }
JOBS="${GT_JOBS:-9}"
T="$2"   # optional nur ein Teil, z. B. rennen
ALL="Citrin Flauschi Kompakt Isar Cinghiale Neckar Kea Mieze Maunz Knirps Drift Roadster Tuner Mittelmotor Coupe Boxer Keil Muscle MuscleS Phoenix KompaktCup Limousine Rallye Sport Hyper Rosso Klassik Porsche992 Prototyp Formel P963 Kometa Halcyon Raijin Nordwind Orca Lynx Titan Zenit Kaiju Falke Nova BoxerGT4 TunerGT4 MuscleGT4 RossoGT4 Bison Kondor Kojote Stachel Sperber Tornado Taifun Kurzoval Vollgas Argon Neon Onyx Volt Senator Goldrausch Scarlatto Alpino Nordlicht Fiora Taiga Zenturio Mamba Keiler Voltaro"
# hoechstens JOBS Prozesse gleichzeitig
go() { while [ "$(jobs -rp | wc -l)" -ge "$JOBS" ]; do sleep 0.3; done; run "$@" & }
if [ "${T:-rennen}" = rennen ]; then
  for t in 4 3 5 6 0 1 2; do go rennen_Porsche992_$t -track $t -car Porsche992; done
  for x in P963:0 P963:3 P963:5 Kompakt:4 Prototyp:4 Formel:3 Knirps:3 Formel:5 Kompakt:5 Hyper:5 Muscle:6 Rallye:6 Kometa:4 Zenit:3 Raijin:5 BoxerGT4:0 Orca:1 Bison:5 Tornado:6 Vollgas:5 Vollgas:3 Volt:1 Senator:0 Alpino:1 Argon:3 Zenturio:4; do go rennen_${x%:*}_${x#*:} -track ${x#*:} -car ${x%:*}; done
  i=0; for c in Formel Prototyp Hyper Limousine Muscle Kompakt Coupe; do go rennen_${c}_$((i%3)) -track $((i%3)) -car $c; i=$((i+1)); done
fi
if [ "${T:-simcade}" = simcade ]; then
  for x in Porsche992:4 Maunz:4 Hyper:4 Porsche992:3 Muscle:3 Formel:3 Porsche992:5 Hyper:5 Knirps:5 Porsche992:6 Muscle:6 Prototyp:6 Halcyon:4 Kometa:3 Raijin:5 Titan:3; do go simcade_${x%:*}_${x#*:} -part simcade -track ${x#*:} -car ${x%:*}; done
  i=1; for c in $ALL; do go simcade_${c}_$((i%3)) -part simcade -track $((i%3)) -car $c; i=$((i+1)); done; fi
if [ "${T:-fahrtest}" = fahrtest ]; then for c in $ALL; do go fahrtest_$c -part drive -car $c; done; fi
if [ "${T:-pc}" = pc ]; then
  for x in Porsche992:0:12 P963:5:60 Kompakt:1:7 Formel:2:7 Orca:3:25; do IFS=: read c t g <<< "$x"; go pc_rennen_${c}_$t -car $c -track $t -gegner $g; done
  for c in Porsche992 Muscle Hyper Knirps; do go pc_simcade_$c -part simcade -track 0 -car $c; done
  for c in Porsche992 Kompakt P963; do go pc_crash_$c -part crash -car $c; done; go pc_frei -part frei -car Porsche992; go pc_drift -part drift
fi
# grosse Felder, Mehrklassenrennen, freie Fahrt
if [ "${T:-feld}" = feld ]; then
  for x in Porsche992:5:60:2 Muscle:6:60:3 Bison:5:40:2 Porsche992:0:25:1 Tuner:2:25:1; do IFS=: read c t g r <<< "$x"; go feld_${c}_$t -car $c -track $t -gegner $g -runden $r; done
  for x in Kometa:5:60:2 Orca:0:60:1 Porsche992:1:60:1; do IFS=: read c t g r <<< "$x"; go multi_${c}_$t -car $c -track $t -gegner $g -runden $r -multi; done
  for c in Porsche992 Kompakt Rallye; do go frei_$c -part frei -car $c; done
  for c in Porsche992 P963; do go boden_$c -part boden -car $c; done      # ganze Karte: nirgends durchfallen
  for c in Porsche992 Kompakt P963; do go stadt_$c -part stadt -car $c; done; go bodenstadt -part boden -car Porsche992 -stadt
  go highway -part highway -car Porsche992; go bodenhighway -part boden -car Porsche992 -highway
  for t in 0 3 5; do go replay_$t -part replay -track $t; done; for k in 0 1 2; do go replay_karte$k -part replay -karte $k; done; go replay_bruch -part replay -bruch -track 0
fi
if [ -z "$T" ] || [ "$T" = kamera ]; then go kamera -part kamera; go drift -part drift; go eingabe -part eingabe; go serie -part serie; go ton -part ton; go schmutz -part schmutz -car Citrin; fi
if [ -z "$T" ] || [ "$T" = ki ]; then for x in Prototyp:6:12 Porsche992:0:12 Kompakt:1:20 Formel:2:12 Porsche992:5:25 Porsche992:6:20 P963:0:12; do IFS=: read c t g <<< "$x"; go wild_${c}_$t -part wild -car $c -track $t -gegner $g -stil 1; done; fi      # Fahrstil und Lernen
# Mehrspieler: drei Spiele in Echtzeit auf einem PC (nur 127.0.0.1)
if [ -z "$T" ] || [ "$T" = netz ]; then
  run netz_host -part netz -role host -n 3 -name Gastgeber -car Kompakt & run netz_gast1 -part netz -role gast -name Gast1 -car Muscle & run netz_gast2 -part netz -role gast -name Gast2 -car Porsche992 &
fi
if [ "${T:-crash}" = crash ]; then for c in $ALL; do go crash_$c -part crash -car $c; done; for c in Porsche992 Muscle P963 Formel Knirps Maunz Kompakt Rallye; do go schleuder_$c -part schleuder -car $c; done; fi
wait
bad=0
for f in selftest_*.rc; do n=${f%.rc}; echo "== $n exit=$(cat $f)"; [ "$(cat $f)" = 0 ] || bad=1; grep -vE "^      .* Runde [0-9]+:|t=[0-9]+ s:" "$n.txt"; done
if [ -f selftest_netz_host.txt ]; then
  # alle drei muessen dieselben Zielzeiten sehen
  e() { grep NETZERGEBNIS "selftest_netz_$1.txt" | sort; }
  if [ -n "$(e host)" ] && [ "$(e host)" = "$(e gast1)" ] && [ "$(e host)" = "$(e gast2)" ]; then echo "NETZ: gleiche Ergebnisse"; else echo "NETZ: Ergebnisse verschieden -> FEHLER"; bad=1; fi
fi
echo "GESAMT: $([ $bad = 0 ] && echo OK || echo FEHLER)"
exit $bad
