# CLAUDE.md

Unity-Projekt "GT Rennen Mobile" (Ballistik Studios): Rundstrecken-Rennspiel fürs Android-Handy.
Unity 6000.0.85f2, Built-in Render Pipeline. Öffentliches Repo (seit 2026-12-27, nichts Privates einchecken): https://github.com/steo324/GTMobile
Technik (Strecken, Fahrphysik, KI, Automodell) stammt aus dem PC-Spiel steo324/GT3, ohne Lenkrad/FFB.

## Git-Workflow (immer einhalten, ohne Nachfrage)

- Immer auf `main` arbeiten – keine Branches, keine Worktrees, keine Pull Requests.
- Vor jeder neuen Task: `git pull origin main`.
- Nach jeder abgeschlossenen Änderung: committen und `git push origin main`.
- Git: `C:\Program Files\Git\cmd\git.exe`, GitHub CLI: `C:\Program Files\GitHub CLI\gh.exe`.

## Bauen und testen

- Für Batch-Builds muss der Unity Hub laufen (Lizenz).
- Android: `sh Tools/build_android.sh` → `Builds/Android/GTMobile.apk` (IL2CPP, ARM64, Android 8+).
  Braucht im Unity Hub das Modul "Android Build Support" mit OpenJDK und Android SDK & NDK.
  Aufs Handy: APK kopieren und installieren (Installation aus unbekannten Quellen erlauben) oder `adb install -r`.
- Selbsttest am PC: `bash Tools/build_and_test.sh` baut `Builds/GT/GTRennen.exe` und fährt mit `-selftest -mobile`
  (Handy-Physik 120 Hz) KI-Rennen auf allen Strecken + Fahrtests. Ergebnis `Builds/GT/selftest.txt`, Exitcode 0 = OK.
- Automodell: `Assets/GT/CarModels/Porsche992.glb` (glTFast) → `CarModels.RunAll` erzeugt `Resources/Cars/` (nicht versioniert).
  Lizenz CC-BY-NC-SA-4.0 (MattDoesBlender) – nur nicht-kommerziell, Nennung im Hilfe-Menü. Nicht in einen Store stellen.

- Grafiktest mit Fenster: `Builds/GT/GTRennen.exe -selftest -part grafik -mobile [-track n] [-grafik 0..3] -out g.txt`
  (Kennzahlen, Bildzeit je Stufe, Bilder in `shots/g_*`). `GT_VULKAN=1 GT_OUT=Test` baut mit Vulkan/OpenGL wie auf dem Handy
  (`-force-glcore` für OpenGL). Nach jeder Shader-Änderung beides ansehen.

## Landschaft und Grafik

- Reine Optik: Bei `-nographics` entsteht nichts davon (`Landschaft.Moeglich`), Physik und Geländehöhen kennen sie nicht.
- `Editor/NaturBuild.cs` erzeugt beim Bauen `Resources/Natur` (nicht versioniert): PBR-Texturen (`_a` Farbe + Rauheit, `_n` Normale xy,
  AO, Höhe), 3D-Rauschen, Netze. Texturen nur neu, wenn `Stand` erhöht wird. Rohmodelle `Assets/GT/Natur` aus `Tools/blender/build_nature.py`
  (Sketchfab-Originale liegen nicht im Repo).
- `Landschaft.cs`: Karten über die ganze Strecke (`_GTKarte`: Höhe, Abstand zum Asphalt, Kies/bebaut, Baumbestand), Bepflanzung nach Regeln
  (`RenderMeshInstanced`), Gras komplett im Shader (`Halm`, `RenderPrimitivesIndexed`), globale Beleuchtung beim Laden per Burst
  (`_GTGI0/_GTGI1`: Himmelssicht, zwei Rückwürfe, Fernschatten).
- `Umwelt.cs`: Sonne, volumetrische Wolken (`Wolken.shader`, eine von 64 Kacheln je Schritt, zwei Himmel überblendet), Wolkenschatten,
  Umgebungslicht der Autos am Ort des Spielers, Spiegelung. `Grafik`: Stufen Niedrig bis Ultra, am Handy automatisch sparsamer unter 48 fps.
- `Strahlen.cs` + `Strahlen.shader`: volumetrisches Licht ab Stufe Mittel. Eigene Sonnenkarte der Bäume (nur neu, wenn die Kamera 20 m weiter ist),
  Raster im Sichtkegel (Scheiben als Atlas, erst Zellen, dann aufsummiert); gelesen in `GTStrahl.cginc` ohne Tiefentextur. Autos lesen es nicht.
- Neue Shader in `BuildGame.ShaderRefs()` eintragen, Beleuchtung aus `Shaders/GTLicht.cginc` nehmen.

## Aufbau

- Alles zur Laufzeit (`RaceGame` in `Assets/GT/GT.unity`), Menü/HUD per IMGUI, auf Höhe 1080 skaliert.
- `RaceInput`: Touch-Felder (GAS, BREMSE, ◀ ▶, +/−, ↺, CAM, II) mit Mehrfinger-Erkennung; Lenken per Neigen
  (`Input.acceleration`, Querneigung atan2(x, −y), Mitte kalibrierbar) oder per Lenktasten, im Menü "Steuerung" umschaltbar.
  `RaceGame.Controls` zeichnet dieselben Rechtecke (`ZoneRect`). Am PC: Maus = Finger, Tastatur WASD.
- Handy-Modus (`Application.isMobilePlatform` oder `-mobile`): Physik 120 Hz, 60 fps, Gelände 513².
- Strecken `Tracks.All` → `TrackBuilder`; `RaceCar` Fahrphysik; `AiDriver` KI auf der Ideallinie.
- Echte Strecken (`berge`): Punkte in `StreckenDaten.cs` (x/z Dezimeter, Höhe Zentimeter; grober gerundet entstehen Wellen im Tempoprofil).
  Kuppen, Senken und Steigung zählen im `SpeedProfile`, das Gelände folgt grob den Fahrbahnhöhen. Quellen/Lizenzen stehen in der README.
- Überhöhung: `Track.tan` aus `TrackDef.bank`/`bankRadius`; Punkte auf der Fahrbahn immer mit `Track.Punkt(i, seitlich)` holen, nie `center + right * x`.
  Ovale: `Tracks.Oval(...)`, `oval = -1` setzt die Mauer direkt an die Außenbahn.
- Ab 4000 Punkten (8 km, Nordschleife) andere Wege: Landschaftskarte 1024², Punktblöcke statt Vollsuche, Mauern in Stücken, Wald nur bis 210 m.
- Streckenliste geändert = `NetSession.Proto` erhöhen (Index geht übers Netz). `testRunden`/`runden` je Strecke im `TrackDef`.

## KI, grosse Felder, Freie Fahrt

- KI-Stärke: `RaceGame.Ki.cs` `KiStaerke` (Reifen `RaceCar.kiGrip`, Tempoprofil mit eigenem mu/Bremse, `AiDriver.kraft`). Messen: `-part ki -car X -track N -werte 0.8,1,1.1 [-spur]`;
  jede Stufe muss schneller sein, ohne Reset. Regeln am Streckenrand immer relativ zur Ideallinie rechnen, sonst lupft die KI auf jeder Geraden.
- KI-Autos werden nie zurückgesetzt (Wunsch des Users, 2026-12): sie rangieren sich frei oder fallen aus (`AiDriver.Ausfall`, `Racer.Aus`, übers Netz `finishTime` = −1).
  Nur das Auto des Spielers (`rettung`, Autopilot/Auslaufrunde) wird automatisch zurückgesetzt. Verkeilte KI-Autos in Feldern über 12 fahren kurz durch andere KI-Autos (`Geist`).
- Felder: höchstens 25 Gegner auf Rundkursen, 60 auf Ovalen und in Mehrklassenrennen (`MaxGegner`). `Feld.cs` zeigt nur die nächsten Autos voll, sonst grobe Netze aus `Editor/FernBau.cs`
  (`CarModel.fern`, Shader `GT/Fern`). Kräfte eines Autos werden gesammelt und in einem Aufruf übergeben. Halber Physiktakt für ferne Autos wurde probiert: KI fährt damit schlecht.
- `FahrTakt.cs`: bei über 12 Autos rechnen KI-Autos gemeinsam (Federungsstrahlen als `RaycastCommand`, `RaceCar.Rechnen` auf Nebenkernen). In `Rechnen` keine Unity-Objekte
  anfassen (kein `rb`, `transform`, `Time`). Vergleich: `-part ruckler -gegner 60 -einzeln`. `Pruefen` rettet Autos mit NaN, der Selbsttest wertet das als Fehler.
- Zeichenaufrufe sind auf dem Handy der Engpass (`ruckler` zeigt sie): heile Autos werfen Schatten über das grobe Netz, `Feld.MaxVoll` volle Modelle, `Grafik.Sparen` regelt im Rennen nach.
- Bewegungsunschärfe am Rand ist auf Wunsch des Users aus (`Nachbild.Unschaerfe`, Schalter im Menü).
- Android entfernt unbenutzte Unity-Klassen (bis 0.24 fehlte `TerrainCollider`: man fiel durch die Wiese). Zur Laufzeit erzeugte Komponenten in `Assets/GT/link.xml` eintragen und in
  `Tools/build_android.sh` prüfen. Die ganze Karte prüft `-part boden`.
- Freie Fahrt (`mode == 2`, zur Laufzeit `frei`): `Tracks.Frei` steht nicht in `Tracks.All`; Welt in `TrackBuilder.Frei.cs`, Ablauf in `RaceGame.Frei.cs`. Verkehr fährt auf `Track.Spur(gegen)`.
  Baumstämme sind nur um den Spieler herum fest (`Landschaft.Staemme`). Aktuelle Strecke immer über `Strecke` holen.
- Tests: `Tools/build_and_test.sh nur-test feld`, Bilder `-part feldbild -was feld|frei` (mit Fenster, `shots/n_*`), Bildzeiten `-part ruckler -gegner 60` bzw. `-frei`.

## Autos und Klassen

- `CarSpec.cs`: technische Daten aller Autos (`CarSpecs.All`) und Klassen. `RaceCar.ApplySpec` macht daraus Fahrwerk, Motor, Getriebe,
  Bremsen, Aero (relativ zum GT3: dessen Daten ergeben genau die alten Grundwerte). `CarSpec.Profile` = Tempoprofil je Auto für KI,
  Bremshilfe, Ideallinie. Gegner fahren Autos derselben Klasse. Rekorde je Auto (`best.sc.<Strecke>.<Auto>`, GT3 ohne Zusatz).
- Modelle: `Tools/blender/build_cars.py` (Blender 5.2, Quellen in `Tools/blender/quellen`) → `Assets/GT/CarModels/*.glb`:
  `blender -b --factory-startup -P Tools/blender/build_cars.py -- Tools/blender/quellen <Ausgabe> [id ...]`, danach die .glb kopieren.
  Vorne = −Y, Räder `WHEEL_xx`, Lenkrad `STEER_HR`, Lack-Material `Lack`. Für `Porsche992_KI` muss Porsche992.glb im Ausgabeordner liegen.
- `P963` (Porsche 963): `p963()` in build_cars.py, Original als `quellen/kilian/porsche_963_lmdh_hypercar.glb` (nicht im Repo). Genesis GMR-001, Peugeot 9X8 und Alpine A480 von Sketchfab wurden 2026-12-28 geprüft und nicht übernommen: Daten aus fremden Spielen bzw. Mods, Lizenz des Hochladers nicht belastbar.
- `Mieze` ist ein eigenes Katzenauto auf Basis des Falke 200 (keine geschützte Figur).
- `Maunz` (Kater Maunz) ist ein eigener Katerkopf auf Rädern; Fenster nur von innen sichtbar (`fenster`). `Flauschi` ist ein eigenes Katzen-Hypercar, nur für den Spieler.
- GT3/GT4-Umbauten: `gt()` baut sie aus den vorhandenen Straßenautos in `Assets/GT/CarModels` (Tabellen `GT3`, `GT4`). Radius und Länge aus der Blender-Ausgabe in `CarModels.Cars` eintragen.
- Eigene Autos (`Citrin`, `Isar`, `Cinghiale`, `Neckar`, `Kea`, `Kometa`, `Halcyon`, `Raijin`, `Nordwind`, `Orca`, `Lynx`, `Prototyp`, `Formel`, `Maunz`, `Flauschi`) entstehen aus Formeln in `Tools/formauto`: `wagen.py` = Baukasten
  (Abstandsfunktion aus Kurven und Listen für Lufteinlässe, Scheiben, Leuchten, Flügel), `autos.py` = je Auto eine Funktion, `serie.py <Name>|alle` rechnet die Netze (`netze/<Name>.npz`, nicht versioniert, ≈35 s je Auto; `qem.dll` vorher mit `qem.bat` bauen)
  und druckt die Zeile für `Lichter.Orte`. `schau.py` macht Vorschaubilder. Danach `build_cars.py` (`formwagen.py` setzt Cockpit, Käfig, Lenkrad ein) und `<id>_Innen` neu bauen, Länge und Radius in `CarModels.Cars` eintragen.
  Über jedem Rad muss Blech bleiben (`blech`, `decke`, `radlauf`; Wunsch des Users). Neue Autos künftig so bauen, nach Referenzbildern, aber ohne Marken, Logos und exakte Kopien.
- Innenräume: `Tools/blender/innen.py` (wird von build_cars.py eingebunden, Tabelle `INNEN`: Art, Anzeige, Akzentfarbe) baut `<id>_Innen.glb` aus dem fertigen `<id>.glb` → `Assets/GT/CarModels/Innen/`. Nach Änderungen an einem Auto auch den Innenraum neu bauen. `Editor/CockpitBau.cs` macht daraus Prefabs (Material `I_<Textur>_<Farbe>`, Shader `GT/Innen`, Texturen aus `innen_texturen.py`), `Scripts/Cockpit.cs` hängt sie nur ans Auto des Spielers, dreht Lenkrad und Zeiger und füttert `GT/Anzeige` (Displays, Zifferblätter). Test mit Fenster: `-selftest -part cockpit -cars A,B [-nacht]`, Bilder `shots/ck_*.png`.
- Fertige Modelle anderer Autoren (0.36, 24 Autos): `Tools/blender/fremd.py`, Tabelle `FREMD` ordnet Teile per Namensregel zu (Lack, Rad, Lenkrad, Innenraum …). Farben kommen aus der Originaltextur auf
  schlichte Materialien, dadurch verschwinden Logos und Startnummern. Aus denselben Quellen entsteht `<id>_Innen`. Originale liegen in `Tools/blender/quellen/<ordner>/` (nicht versioniert, Links in der README).
  Vor dem Einbau Herkunft prüfen: Knoten- und Materialnamen wie `_LODA`, `_CPIT`, `Tex_0185_0.dds`, `kers_*` deuten auf Spieldateien oder Mods hin, solche Modelle nicht verwenden.
- Einsitzer erkennt der Code über `CarSpec.Offen` (Klassen formel, indy, klassik, elektro), Elektroautos über `strom` (anderer Motorklang).
- Ton: `CarAudio.cs` (Tonthread, Klasse `Klang` ohne Unity-Objekte), `Motorklang.cs` (berechnete Zündfolgen je Bauart plus Aufnahme, Zuordnung in `AufnahmeVon`), `Tonlager.cs` (liest `Resources/Ton/*.bytes`). Die Dateien entstehen mit `node Tools/ton/schleifen.js <Ziel>` und `geraeusche.js` aus 44,1-kHz-Mono-WAVs in `Tools/roh` (nicht im Repo, Quellen in der README). Test `-part ton`, mit `-wav <Ordner>` je Auto eine Hörprobe.
- Der Unity Hub ist eine Windows-App (MSIX). Nach einem PC-Neustart startet Unity ihn beim ersten Batch-Bau selbst, dieser erste Bau scheitert aber noch ohne Lizenz; dann einfach wiederholen.
- Meisterschaft: `RaceGame.Serie.cs` (`Serien`: Klasse, Gegner, Kalender). Stand je Serie in `gt.saison.<id>`. Test `-part serie`, mit `-bild <Ordner>` im Fenster auch Bilder.
- Achtzehn Autos stammen von Daniel Zhabotinsky (`zhab()` im Skript). Die Originale (.glb, 2k) liegen nicht im Repo: Links in der README, Download nur mit
  Sketchfab-Anmeldung, Ablage als `quellen/zhab/<name>_-_low_poly_model.glb`. Alle teilen sich dieselben Texturen: nur Kompakt, Sport und KompaktCup
  enthalten Bilder, `CarModels.common` verteilt die Materialien (`UCB_*`, `RB1c_*`) nach Namen. Diese drei müssen in `Cars` zuerst stehen.
- `CarSpec.t100` ist die im Fahrtest gemessene 0–100-Zeit; nach Änderungen an Motor oder Grip neu eintragen.
- Sponsoren-Lackierungen (Nummern 12–21): `Sponsoren.cs` (Farben, Muster), Muster rechnet `GT/Lack` aus der Lage am Auto, Logos und Startnummern liegen in
  `Resources/Sponsoren` (gezeichnet von `Tools/sponsoren/bauen.sh` mit Edge). Nur erfundene Marken. Pruefbilder: `GTRennen.exe -selftest -mobile -part lack -car <id>`
  → `shots/lack_<id>.png`, `lack_autos.png`. Gegner in Rennklassen fahren immer mit Sponsoren (`CarSpawner.KiLivery`).
- `Porsche992_KI` = Gegner-Fassung mit 36k statt 488k Dreiecken, teilt sich Materialien mit dem Original (`matsFrom`).
- Neues Auto: Modell + Eintrag in `CarModels.Cars` + Eintrag in `CarSpecs.All` + Lampenplätze in `Lichter.Orte`.
- `RaceGame.Cars.cs`: Fahrzeugauswahl (Filter, Kacheln, drehbare Vorschau). Vorschau rendert eine eigene Kamera 1500 m über der Strecke;
  solange die Seite offen ist, zeichnet die Hauptkamera nichts.

## Simcade

- `RaceCar.Simcade.cs`: nur Spielerauto (`simcade`): mehr Grip, sanfter Abriss, Lenkung auf nutzbaren Einschlag skaliert,
  Stabilisierung ab 8° Schwimmwinkel, Windschatten. KI fährt immer die Simulationsphysik (Lenkung darauf abgestimmt).
- `RaceGame.Simcade.cs`: Fahrmodell-Auswahl, Bremshilfe (aus/leicht/stark), Auto-Gas, farbige Ideallinie. Rekorde je Fahrmodell getrennt (`best.sc.*`).
- Tests laufen parallel: `bash Tools/build_and_test.sh [alles|nur-build|nur-test] [rennen|simcade|fahrtest|crash|kamera|netz]`, Ergebnisse `Builds/GT/selftest_*.txt`.
  86 Läufe (Rennen je Klasse, Daumen-, Fahr- und Crashtest je Auto, Kamera, Mehrspieler), höchstens 9 gleichzeitig (`GT_JOBS`), rund 2 min.
  "Daumen-Test" = grober Tastenfahrer mit Auto-Gas und starker Bremshilfe muss jede Strecke schaffen.
- Ruckler messen: `GTRennen.exe -selftest -mobile -part ruckler` (ohne -batchmode, `RaceGame.Ruckler.cs`): laengstes Bild beim Fahren, in der Haarnadel und bei drei Unfaellen.
  Regeln daraus: `CarDamage.Warm()` bereitet alles beim Laden vor, Blech wird auf Nebenthreads gerechnet und ueber mehrere Bilder hochgeladen,
  Truemmerteile liegen als Reserve bereit, die Sonnenkarte haengt nur vom Kameraort ab und entsteht in 6 Schritten.
- Bilder: `GTRennen.exe -screenshots -menuonly -mobile` (Fahrzeugauswahl, alle Autos in 3 Kameras, Menüs, Ideallinie).
- Releases: `gh release create vX --repo steo324/GTMobile Builds/Android/GTMobile.apk`.

## Schadensmodell

- `DamageLattice.cs`: Knoten-Streben-Gitter (5×4×11 Knoten) in Autokoordinaten, per Burst gerechnet. Ein Aufprall drückt eine Ebene ins Gitter, Streben
  verformen sich über der Streckgrenze bleibend, die Fahrgastzelle ist verankert. Rechnet nur 0,5 s nach einem Treffer. `Skin` zieht das Blech nach.
- `CarDamage.cs`: Kollisionen auswerten, Kratzer in die Schadenskarte zeichnen (`MapUV` muss zu `Shaders/Lack.shader` passen), Stoßflächen verkleinern,
  Folgen fürs Fahren (`dmgPower`, `dmgAero`, `toe`). Stufen `sc.damage`: Aus, Nur Optik, Normal, Hart. `AiDriver.Place` repariert.
- `CrashFx.cs`: Funken, Splitter, Qualm, Geräusche. Speicher und Schadens-Material entstehen erst beim ersten Treffer.
- Bilder: `GTRennen.exe -screenshots -crash -car Mieze -mobile` → `shots/crash_*.png`.

## Updates im Spiel

- `GameUpdater.cs` fragt `releases/latest` auf GitHub ab, vergleicht die letzte Zahl der Version (yyMMddHH), lädt die APK, prüft Größe und SHA-256
  (`digest` von GitHub) und übergibt an `Assets/Plugins/Android/AppUpdater.java` (PackageInstaller). Menüseite: `RaceGame.Update.cs`.
- Jedes Release braucht deshalb: Tag `v<bundleVersion>`, genau eine `.apk`, kein Entwurf/Prerelease, verständliche Notizen (stehen im Spiel unter "Das ist neu").
- Signaturschlüssel ist `~/.android/debug.keystore` auf dem Bau-PC. Geht er verloren, müssen alle neu installieren. Nicht einchecken. `build_android.sh` prüft die Signatur.
- Test (lädt die echte APK, nicht Teil der Standardläufe): `GTRennen.exe -batchmode -nographics -selftest -mobile -part update -out u.txt`.

## Nacht und Lichter
- `Umwelt.Zeit(bool)` schaltet Tag/Nacht (Menü „Tageszeit“, `-nacht`); die Fahrzeugauswahl bleibt immer im Tageslicht (`StudioSofort`).
- Rückleuchten: `Lichter.Glas` schneidet die Glasflächen (Materialien `Lights_and_Glass*`, `Ruecklicht`, `*Emissive*_Rear`) aus dem Autonetz und legt
  `Ruecklicht.shader` darüber; nur rote Texturstellen leuchten. Bilder aller Autos: `-part nacht -ruecklicht` (Tag), dazu `-nurnacht`.
- `Lichter.cs`: `Lichter` je Auto (Tabelle `Orte`, Scheinwerfer gehen bei Treffern kaputt), `Lichtanlage` gibt höchstens 8 Lampen und 6 Masten
  als globale Shaderwerte weiter (`GTLampen` in `GTLicht.cginc`, `GTKegel` in `GTStrahl.cginc`). Lampen werfen keine Schatten.
- Lichtkegel: `Strahlen.shader`, ab Stufe Mittel. Flutlicht der Masten ist in `Landschaft.Flutlicht` eingebacken.
- Test: `GTRennen.exe -selftest -part nacht -mobile -track 0 -grafik 2` (braucht Grafik, nicht `-nographics`); `-lampen` macht Bilder der Lampen aller Autos.

## Fahrgefühl
- `Gefuehl.cs`: liest Curbs, Wiese, Stöße, Schalten vom eigenen Auto und speist Kamerawackeln (`CarCamera`), Ton (`CarAudio`) und Vibration (`Ruettler`, nur Android).
  Die Rippen der Curbs selbst sind Physik (`RaceCar.Suspension`). Berechtigung VIBRATE kommt durch den Verweis auf `Handheld.Vibrate`.
- `Nachbild`: Kontrast, dunkle Ecken, Tempounschärfe ab Stufe Mittel. Im Cockpit fast ohne Unschärfe.

## Kamera

- `RaceInput.UpdateLook`: Finger, die neben den Touch-Feldern aufsetzen, liefern `Look`/`Zoom` (PC: rechte Maustaste, Mausrad). `CarCamera.Look` wendet sie an.
- Sitz: `CarModels.SeatHeight` misst beim Bauen das Dach über dem Fahrerauge (`CarModel.roof`) und setzt das Auge bis 9 cm höher; `CarCamera.Eye` begrenzt
  die Sitzverstellung am Dach. Menüseite: `RaceGame.Camera.cs`.

## Abreissbare Teile

- `CarDamage.Parts.cs`: Stoßstangen, Haube, Klappe, Flügel, Spiegel, Türen (Porsche) haben eine Haltekraft (`limit`, m/s Aufprall). Unter 45 % hängen sie
  schief, bei 0 reißen sie ab und liegen als `Debris` (Layer 2, höchstens 24 auf dem Handy, 45 s) auf der Strecke. RESET setzt alles zurück. Höchstens ein Teil reißt je Physikschritt ab.
- `Editor/TeileBau.cs`: schneidet beim Autobau Zonen in das Karosserienetz (`CarModel.zonen`: Scheiben, Haube, Motorhaube, Kotflügel, Türen; `+Haube`/`+Klappe`
  = Blech, das mit einem vorhandenen Teil verschwindet) und baut den `Rohbau` darunter (Motor nach Zylinderzahl, Kühler, Federbeine, Tank, Türrahmen).
  Autos mit eigenem Motor im Modell stehen in `Eigen`, Frontmotoren in `Vorn`. Der Rohbau ist erst sichtbar, wenn etwas fehlt (`ZeigeRohbau`).
  Zonen-Dreiecke: Index + Untermesh << `CarModel.Bit`. Ausblenden schreibt nur den betroffenen Indexabschnitt neu (`Umschalten`), nie das ganze Netz.
- `CarDamage.Total.cs`: Rahmen, Motor und Räder haben Haltekraft; ist eins am Ende, ist das Auto `kaputt` und fährt nicht mehr. `RaceGame.Total.cs`: Folgen im
  Rennen (KI fällt aus, Spieler RESET, bei „Hart" Rennende) und `Bergen` (Wracks räumen). `LostMask` geht übers Netz (uint) → bei Änderung `Proto` erhöhen.
- `CarDamage.Schleudern.cs`: Restenergie nach Stößen über 5 m/s: Eckentreffer drehen das Auto weg, `RaceCar.schleuder` nimmt kurz Grip und Stabilisierung. Die Zusatzenergie ist
  auf 30 % der Stoßenergie gedeckelt. Abgerissene Teile nehmen Impuls vom Auto mit. Test `-part schleuder` (Vergleich ohne: `-ohnerest`).
- Bilder aller Autos ohne Hauben/Türen: `-part motor` (braucht ein Fenster) → `shots/motor_*.png`.

## Fangzaun

- Ovale: außen reicht die Fahrbahn bis unter die Mauer, die weiße Linie liegt am Mauerfuß, kein Rasen, kein Track Limit (Wunsch des Users, 2026-12). Streckenbreite je Seite
  über `Track.Rand` abfragen, nicht über `halfWidth`; die KI fährt weiter innerhalb von `halfWidth`. `-part zaun` prüft auch 10 s Wandfahrt (`shots/zaun*d.png`).
- `TrackBuilder.Zaun.cs` + `Shaders/Zaun.shader`: nur auf Ovalen, Netz, Pfosten und Kollision (Layer 2). Test `-part zaun` (braucht ein Fenster) schleudert
  12 Autos mit bis zu 200 km/h dagegen → `shots/zaun*.png`.
- Quelle der Teile: Knoten `TEIL_<Name>` aus `build_cars.py`; Spiegel und Porsche-Flügel löst `CarModels.FindPieces` nach Lage und Größe heraus.

## Mehrspieler im WLAN

- `NetSession.cs`: UDP Port 47777, ein Gerät ist Gastgeber und verteilt alles (Suche per Rundruf, sonst Adresse eintippen). Kein Server, kein Internetspiel.
  Alles wird laufend wiederholt (Lobby 4×/s, Autos 30×/s). Bei geändertem Paketaufbau `Proto` erhöhen. Eingehende Daten immer prüfen (`F`, `V`, `Clean`).
- `RaceGame.Net.cs`: Lobby, Ablauf, Namensschilder. Jeder rechnet sein eigenes Auto samt Schaden, der Gastgeber die KI. Fremde Autos: `RaceCar.remote` (`RemoteDrive`).
- Test: `Tools/build_and_test.sh nur-test netz` startet drei Spiele auf 127.0.0.1 (Echtzeit, 8 % Paketverlust, rund 3 min) und vergleicht die Zielzeiten.

## Oberfläche, Drift-Taste, Effekte (0.27)

- `RaceGame.Oberflaeche.cs`: Menü mit Seitenleiste (`Reiter`), Startleiste, Streckenkacheln, Touch-Felder, Tacho. Flächen mit `Rund`/`Feld`, Überschriften mit `Kopf`, Symbole aus `Symbole.cs` (selbst gerechnet, keine Bilddateien).
- Lage der Touch-Felder nur in `RaceInput.ZoneRaw(zone, Breite)`; `-part drift` prüft 120 Anordnungen auf Überlappung.
- Drift-Taste: `RaceCar.Simcade.cs` (`driftIn`, `DriftHalten`): weniger Grip hinten, Lenkung gibt den Winkel vor (bis 42 Grad), Loslassen stabilisiert. Gilt in beiden Fahrmodellen, nur für das Spielerauto. Test `-part drift` (alle Autos).
- `Teilchen.cs` + `Teilchen.shader`/`Spur.shader`: Qualm, Staub, Funken, Feuer und Reifenspuren laufen auf der Grafikkarte (Ringspeicher, ein Zeichenaufruf je Art). Ohne StructuredBuffer im Eckenschritt (`Teilchen.Geht`) bleiben die alten Partikelsysteme, dann ohne Spuren. `Lichtfaden`: TrailRenderer (Rücklicht nachts, Flügelwirbel). Bilder: `-part effekte -grafik 2` (braucht ein Fenster) → `shots/fx_*.png`.

## Stadt & Highway (0.28)

- Zweite freie Welt `Tracks.FreiStadt` (`stadt = true`), gewählt über `freiKarte` (0 Landstraße, 1 Stadt). Tests müssen `freiKarte` selbst setzen, sonst gilt die gespeicherte Wahl.
- `TrackBuilder.Stadt.cs`: `Stadtplan` (Raster, Blöcke, Ringe) und Bau von Häusern, Laternen, Mittelwand, Brücken, Tunnel, Schildern. `TrackBuilder.Park` ist der ebene Platz der geladenen Welt (Stuntpark oder ganze Stadt).
- `Haus.shader`: eine Fassade für alles, die Art steht in uv2.y (0–3 Häuser, 4 Beton, 5 Dach, 6 Gehweg, 7 Markierung, 8 Lampe, 9 Schild, 10 Blinklicht, 11 Tunnel). Räume hinter den Fenstern werden im Shader gerechnet, Reichweite `_GTRaum` je Grafikstufe.
- `Landschaft.StadtKarte`: Häuser stehen als `y = 1000 + Höhe` in der Beleuchtungskarte.
- Verkehr: `Bahn` (6 Highway-Spuren, 3 Ringstraßen in beide Richtungen; die Ringe kreuzen sich absichtlich nicht). `Track.minLat` hält die KI rechts der Mittelwand. Häuser liegen auf Ebene 10, die Kamera weicht ihnen aus.
- Tests: `-part stadt`, `-part boden -stadt`, `-part ruckler -frei -stadt`; Bilder `-part stadtbild` (Fenster) → `shots/st_*.png`.

## Innenräume, Lack, Licht (0.29)
- `Tools/blender/innen_detail.py` (von build_cars.py nach innen.py geladen): Türtafeln per Strahl an die Hülle geschmiegt, Käfig am Dach, Konsole, Pedale, Lichtleisten; `verfeinern` rundet, `backen` schreibt Punktfarben (R Verdeckung, G Himmel, B Lichtleisten), die `Innen.shader` auswertet.
- `Klarlack.An` tauscht nach dem Lackieren Lack → `GT/Lack` und Fenster → `GT/Scheibe` (Namen in `IstGlas`). Beide holen die Spiegelung aus `GTSpiegel.cginc`: Himmel aus der Sonde (nur Himmel, `cullingMask 0`), davor Wald, Häuser, Boden als Strahl über `_GTKarte`. `_GTSpiegelW`: x Schritte (sinkt mit `Grafik.Sparen`), y Fahrzeugauswahl mit Lichtwannen. Ab 60 m nur Himmel.
- Scheinwerfer: `Lichter.Glas(…, front)` schneidet das Glas aus dem Modell, `Scheinwerfer.shader` rechnet das Innenleben (_Stil 0 Linsen, 1 Spiegel mit Riffelglas, 2 LED-Raster). Liste `Renner` fährt auch am Tag mit Licht. Prüfbilder: `-part nacht -ruecklicht -vorn [-nurnacht] [-abend] -cars A,B`.
- Tageszeit: `nacht`, `abend` (PlayerPrefs gt.nacht 0/1/2, im Netz ein Byte). Lichtschein (Bloom) in `Nachbild` ab Stufe Hoch.
- `Bremsen.cs`: gelochte, glühende Scheiben und Sättel, nur bis 35 m.

## Fahrstil der KI und Lernen (0.30)

- `AiDriver.Taktik.cs`: Charakter je Fahrer (`wild` = Härte des Feldes aus dem Menü, `mut`, `ruhe`), Angriffe (0 innen, 1 außen, 2 Konter, 3 Finte), eine Abwehrbewegung je Kurve,
  Tagesform, Fahrfehler (0 zu spät gebremst, 1 zu früh, 2 Scheitel verpasst, 3 verschaltet, 4 Zucker). `wild = 0` = altes Verhalten (Autopilot, Verkehr, freie Fahrt).
- Bremsen gegen Massenunfälle, nicht wegnehmen: Geduld nach dem Start (`seitStart`), im Pulk (`dicht`) und bei langsamen Autos voraus (`unfall`); auf Ovalen über 180 km/h kein Extratempo (`sanft`). Rücksicht im Zweikampf:
  `freieBahn`, Zurückstecken in der Kurve, in schnellen Kurven nahe der Ideallinie, Verbremsen nur ohne Auto davor. Ohne das wurde das Spielerauto 7-mal in 10 Rennen abgeräumt (vorher 0).
  Nach Änderungen beides vergleichen: `-track 0 -car Porsche992 -stil -1` gegen `-stil 1`, je 5 Läufe, „Reset Du“ und „Ausfall“ zählen.
- `Lernen.cs`: Linie und Tempo aus gültigen Runden des Spielers, dazu Erfolgsquote der Angriffe je 120 m (auch Überholungen des Spielers, `SpielerBeobachten`). Nur lokal in
  `persistentDataPath/lernen`, nichts davon verlassen lassen. Tempo wirkt nur nach oben (höchstens 3,5 %), außer die gelernte Linie ist enger als die Ideallinie (`Enge`); wo KI-Autos von der Bahn kommen, wird es zurückgenommen (`halt`). Im Mehrspieler aus.
  Selbsttests lesen und schreiben die Daten nicht (`NurSpeicher`).
- Rennen haben im Spiel einen zufälligen Startwert, im Selbsttest einen festen. Messen: `-part wild -track N -car X -gegner G -stil -1,0,1,2 [-saat S] [-ohnelernen]` (−1 = alte KI).
  Ausfälle schwanken stark: immer mehrere Saaten vergleichen. Menübild: `-part feldbild -was fahrstil`.
- Die KI lernt auch ohne Runden des Spielers aus eigenen Abflügen (Wunsch des Users): `AiDriver.Lehre` → `Lernen.Abflug/Sauber/Vorsicht`, je 120 m höchstens 7 % langsamer, für alle Autos der Strecke
  gemeinsam. Nur echte Abflüge zählen (über 2,5 m neben der Bahn); mit Kurbs als Fehler wurde das Feld grundlos langsam. Messen: `-part selbst -track 0 -car P963 -rennen 5`.
- Massenunfälle auf dem Superoval: `gefahr` ist die gelbe Flagge (Sicht 260 m, langsames Auto voraus gemessen am Solltempo an dessen Stelle). Ohne sie 14 statt 2 Ausfälle in 8 Rennen
  (`-part wild -track 5 -gegner 25`, 8 Saaten). Auf Ovalen über 180 km/h keine Fahrfehler mit einem Auto dicht dahinter.

## KI schneller (0.31)

- Auslöser: Video des Users (P963, Superoval, 60 Gegner, von P31 auf P1). Seine Runde 46,4 s; Maßstab für 100 %: KI allein 44,96 s (`-part ki -car P963 -track 5`).
- Skala: 90 % = frühere 100 %, 100 % = Ideallinienzeit, bis 120 % (`KiStaerke`, darüber Abflüge). „Wild“ rechnet 4 % dazu. Lernen vergleicht mit 90 %, damit alte Lerndaten passen.
- `offen` in `AiDriver`: wo das Profil am Endtempo liegt, bleibt das Gas ganz offen; dort bremsen weder die Untersteuer- noch die Randregel, solange die Vorderreifen Reserve haben.
- Start: `StartSpur` fächert das Feld auf. Beschleunigende Autos sind keine gelbe Flagge. Messen: `-part wild -track 5 -car P963 -gegner 60 -feldspur`
  (erste Runde von P30: vorher 1:09, danach 0:56 bis 1:10, je nach Zwischenfall).

## Highway, Replay, Streckendetails (0.32)

- Freie Karten (`freiKarte`): 0 Landstraße, 1 Stadt, 2 Highway (Vorgabe). Highway: `TrackBuilder.Autobahn.cs` (Welt), `RaceGame.Autobahn.cs` (Verkehrsfenster um den Spieler, Dichte, Punkte, Rekord `gt.highway`).
  Name und Logo von „No Hesi“ nicht verwenden. Prüfen: `-part highway`, Bilder `-part highwaybild`.
- Replay: `RaceGame.Replay.cs`, 20 Hz, Ringspeicher 40 MB, Schäden als Ereignisse. Beim Wiederherstellen `rStill`/`CrashFx.Still` setzen, sonst nimmt die Wiedergabe ihre eigenen Treffer auf (Endlosschleife).
  Nach dem Springen rechnet `CarDamage.Sofort` die Verformung zu Ende. Streckenkameras auf Highway und Stadt am Fahrbahnrand, sonst stehen sie in der Lärmschutzwand.
  Prüfen: `-part replay -track N` oder `-karte N`, mit `-bilder` im Fenster.
- Streckendetails: `TrackBuilder.Details.cs` (Boxen, Tribünen, Banden, Dörfer, Stadtmöbel), Bausteine in `TrackBuilder.Teile.cs`. Menschen liegen auf Ebene 11 und werden je Stufe nur bis 160–700 m gezeichnet (`LeuteWeite`).
  Prüfen im Fenster: `-part details -track N` oder `-karte N` (nichts auf der Fahrbahn, Bildzeit mit und ohne).
- Matter Lack auf dem Handy: Android nutzt die Unity-Stufe „Medium“, dort waren Echtzeit-Reflexionssonden aus. `Grafik.Anwenden` schaltet sie ein. Am PC nachstellen mit `-screen-quality Medium`; Grafikfehler vom Handy immer zuerst so prüfen.

## Flauschi LMH (0.33)

- Katzen-Hypercar auf Wunsch des Users nach einem Hello-Kitty-Auto: eigene Figur (keine geschützte), `Tools/blender/flauschi.py` auf Basis von `lmp()`. Ansicht von vorn: `SICHT=1.6,-7.4,1.7`.
- `CarSpec.nurSpieler`: solche Autos fährt die KI nie. Gegner und Verkehr immer über `CarSpecs.FuerKi` auswählen, nicht `InClass`. Geprüft in `-part kamera`.
- `MOD=<Ordner>` lässt `build_cars.py` Innenräume aus Modellen außerhalb von `Assets` bauen.

## Lackwerkstatt (0.34)

- `Lackwahl.cs`: Lackart, Glanz, Metallic, Perleffekt, zwei freie Farben. Kommt **zusätzlich** zur Lackierungsnummer (`livery`), gilt also auch für Sponsoren-Autos. Gespeichert je Auto als `gt.lack.<id>` (22 Hex-Zeichen), im Mehrspieler 11 Bytes je Spieler (`Proto` 11).
- Der Shader `GT/Lack` rechnet das nur mit Schlüsselwort `LACKART`; KI-Autos laufen ohne und kosten nichts extra. `Lackwahl.Auf(model)` immer nach `Klarlack.An` aufrufen; bei leerer Wahl stellt es den Werkslack wieder her.
- Seite: `RaceGame.Lack.cs`. Prüfen im Fenster: `-selftest -part lack -car <id>` (Tafel `lackarten_<id>.png`, Speichern, Übertragen, alle Autos, Kosten); auf der Strecke: `-screenshots -menuonly -car <id> -lack <22 Zeichen>`.

## PC-Version (0.35)

- Jedes Release enthält **zwei** Dateien: `GTMobile.apk` und `GTRennen-Windows.zip` (Endung `-Windows.zip` sucht der Updater). Beide Baue brauchen dieselbe Nummer: vorher `export GT_STAMP=$(date +%y%m%d%H)`, sonst bietet das Spiel sein eigenes Update an. Versionsnummer nur noch in `BuildGame.Version`. Paket: `bash Tools/pc_paket.sh` nach dem PC-Bau.
- Eingabe: `Geraete.cs` (`Treiber`: DirectInput über `Native/MozaFFB.cpp` → `Native\build.bat`, XInput, Mauszeiger), `RaceInput.Pc.cs` (Belegung, Quelle = zuletzt benutztes Gerät, Zuweisen, Ein-/Ausstecken), `Kraft.cs` (Force Feedback, je Auto auf `Bezug` normiert), `RaceGame.Pc.cs` (Seite „Steuerung“, Menü mit dem Gamepad).
- Die PC-Version teilt sich die PlayerPrefs mit dem GT3-Projekt (gleicher Firmen- und Produktname). Beim ersten Start übernimmt sie dessen Lenkrad-Belegung (`gt.mapping.v1`, `ffb.*`), schreibt aber eigene Schlüssel (`gtm.mapping.v1`, `gtm.ffb.*`).
- Pedale zählen erst, wenn sie einmal losgelassen gemeldet wurden: Vor der ersten Meldung steht die Achse in der Mitte, das wäre halbes Gas. Am unbenutzten Lenkrad und ohne Fokus nie eine Kraft stehen lassen.
- Update am PC: `GameUpdater.Pc.cs` entpackt nach `<Spiel>/update_neu`, startet die neue exe mit `-einspielen <pid>`; die legt das Alte beiseite, kopiert sich an die Stelle und nimmt bei Fehlern alles zurück. Dem Helfer kein `-logFile` geben, das neue Spiel erbt die Datei und der Ordner bleibt gesperrt.
- Felder von MonoBehaviours nie nur im Player (`#if`) anlegen: Unity bricht den Bau ab („script class layout is incompatible“). Dann `[NonSerialized]` und in die gemeinsame Datei.
- Prüfen: `-part eingabe` (nachgebaute Geräte, läuft in der Testreihe mit), `-screenshots -pcbild` (Bilder `pc_*.png`), `-selftest -part einspielen -zip <Datei>` in einer **Kopie** des Spielordners. Läufe `pc_*` der Testreihe fahren mit 200 Hz ohne `-mobile`.
