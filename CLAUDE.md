# CLAUDE.md

Unity-Projekt "GT Rennen Mobile" (Ballistik Studios): Rundstrecken-Rennspiel fürs Android-Handy.
Unity 6000.0.85f2, Built-in Render Pipeline. Privates Repo: https://github.com/steo324/GTMobile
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
- Selbsttest am PC: `sh Tools/build_and_test.sh` baut `Builds/GT/GTRennen.exe` und fährt mit `-selftest -mobile`
  (Handy-Physik 120 Hz) KI-Rennen auf allen Strecken + Fahrtests. Ergebnis `Builds/GT/selftest.txt`, Exitcode 0 = OK.
- Automodell: `Assets/GT/CarModels/Porsche992.glb` (glTFast) → `CarModels.RunAll` erzeugt `Resources/Cars/` (nicht versioniert).
  Lizenz CC-BY-NC-SA-4.0 (MattDoesBlender) – nur nicht-kommerziell, Nennung im Hilfe-Menü. Nicht in einen Store stellen.

## Aufbau

- Alles zur Laufzeit (`RaceGame` in `Assets/GT/GT.unity`), Menü/HUD per IMGUI, auf Höhe 1080 skaliert.
- `RaceInput`: Touch-Felder (GAS, BREMSE, ◀ ▶, +/−, ↺, CAM, II) mit Mehrfinger-Erkennung; Lenken per Neigen
  (`Input.acceleration`, Querneigung atan2(x, −y), Mitte kalibrierbar) oder per Lenktasten, im Menü "Steuerung" umschaltbar.
  `RaceGame.Controls` zeichnet dieselben Rechtecke (`ZoneRect`). Am PC: Maus = Finger, Tastatur WASD.
- Handy-Modus (`Application.isMobilePlatform` oder `-mobile`): Physik 120 Hz, 60 fps, harte Schatten 70 m, Gelände 513².
- Strecken `Tracks.All` → `TrackBuilder`; `RaceCar` Fahrphysik; `AiDriver` KI auf der Ideallinie.
