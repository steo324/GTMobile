# GT Rennen Mobile

Rundstreckenrennen für Android-Handys und Windows-PCs gegen KI-Gegner und Freunde im selben WLAN: 45 Autos in 10 Klassen, 10 Sponsoren-Lackierungen, Lackwerkstatt mit freien Farben und 9 Lackarten (Metallic, Perleffekt, Flip-Flop, Matt, Chrom, Carbon …), 7 Strecken, Felder mit bis zu 60 Gegnern, Mehrklassenrennen, freie Fahrt in offener Welt, Stadt mit Highway, eigene Highway-Karte mit dichtem Verkehr und Punkten für knappes Vorbeifahren, Replay für jedes Rennen, Rennen bei Tag, Abendsonne und Nacht.
Schadensmodell mit Totalschaden: Hauben, Türen, Kotflügel und Räder reißen ab, Scheiben splittern, darunter kommen Motor und Rohbau zum Vorschein. Wer versetzt trifft, wird herumgeschleudert, abgerissene Teile fliegen mit dem Schwung weiter. Fangzäune auf den Ovalen.
Steuerung: Handy neigen oder Lenktasten (im Menü umschaltbar), Gas/Bremse als Touch-Felder. Drift-Taste, Größe und Sichtbarkeit der Tasten einstellbar.
Am PC: Lenkrad mit Force Feedback (DirectInput, z. B. Moza R5), Xbox- und PlayStation-Gamepads oder Tastatur, Belegung im Spiel unter „Steuerung“. Download: `GTRennen-Windows.zip` im neuesten Release, entpacken, `GTRennen.exe` starten.
Unity 6000.0.85f2. Bauen: `sh Tools/build_android.sh` → `Builds/Android/GTMobile.apk`. Windows: `bash Tools/build_and_test.sh nur-build`, dann `bash Tools/pc_paket.sh` → `Builds/GTRennen-Windows.zip`.

## Strecken

| Strecke | Länge | Quelle | Lizenz |
|---|---|---|---|
| Waldring, Bergring, Küstenring, Superoval, Kurzoval | 4,1 / 3,4 / 3,2 / 4,0 / 1,3 km | erfunden | – |
| Spa | 7,0 km | Verlauf: [bacinger/f1-circuits](https://github.com/bacinger/f1-circuits), © Tomislav Bacinger | MIT |
| Nordschleife | 20,8 km | Verlauf: © [OpenStreetMap](https://www.openstreetmap.org/copyright)-Mitwirkende, geglättet | ODbL 1.0 |

Geländehöhen von Spa und Nordschleife: EU-DEM, erzeugt mit Mitteln der Europäischen Union (Copernicus), über opentopodata.org, geglättet.
Die Streckendaten stehen in `Assets/GT/Scripts/StreckenDaten.cs`; der Nordschleifen-Teil bleibt unter der ODbL. Fahrbahnbreite, Curbs, Auslauf,
Gebäude und Bepflanzung sind vereinfacht und nicht nachgebaut. Das Spiel hat keine Verbindung zu den Betreibern der Rennstrecken.

## Automodelle und Lizenzen

| Auto | Quelle | Lizenz |
|---|---|---|
| Porsche 911 GT3 R (auch die vereinfachte Fassung `Porsche992_KI`) | "porsche_992_gt3_r" von MattDoesBlender (sketchfab.com/MattDoesBlender), verändert | CC-BY-NC-SA-4.0, nur nicht-kommerziell |
| Porsche 963 (`P963`) | [Porsche 963 LMDh Hypercar](https://sketchfab.com/3d-models/porsche-963-lmdh-hypercar-d786aa263a804254aa92543dda11dba0) von kilianhoffmann13, vereinfacht und verändert (Lackierung, Logos und Schriftzüge entfernt) | CC-BY 4.0 |
| Concept H | [Car Concept](https://github.com/KhronosGroup/glTF-Sample-Assets/tree/main/Models/CarConcept), © 2024 Darmstadt Graphics Group GmbH, Modell und Texturen Eric Chadwick, vereinfacht und verändert, Logos entfernt | CC-BY 4.0 |
| Falke 200 | [Sigil '07](https://sketchfab.com/models/22abe5284d4c4b55920b8462eb24a8c1) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Mieze | wie Falke 200 (Sigil '07), zum Katzenauto umgebaut (`mieze()`) | CC-BY 4.0 |
| Brisa Roadster | [Roadster '00](https://sketchfab.com/models/82fd2008ce304df688ec4dfcd42d41ce) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Bronco Sixty-Nine | [Palomino Special '67](https://sketchfab.com/models/8419d645064e4b1699d970375e1c3cc7) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Bronco Stripe R | [Duke '69](https://sketchfab.com/models/46fed79f600c4fc69e060991f9e3e4f9) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Kestrel RS4 | [Tozzo '98 Tuned](https://sketchfab.com/models/766fd3dd48a949a4817a918bed05604d) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Tenno M | [NFR '90](https://sketchfab.com/models/776078e51fbe4ec9addbe45ba13e1aad) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Kaito R | [JDM Sport '99](https://sketchfab.com/models/6dd4ae19c454414d9eed2bc524515d78) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Falke Cup | [Asti Stradale '89](https://sketchfab.com/models/97b15b067111443ebe05840137b49c65) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Regent TC | [Kiri '94 Racemod](https://sketchfab.com/models/64d5d6f074a84717ac6d764f35c95285) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Vento GTS | [Saba V12 '95](https://sketchfab.com/models/3ab977050c334c13b6abb5de078b4957) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Aurora 67 LM | [Maureen '67](https://sketchfab.com/models/e9abc7cb4713498ab04edd9678c44998) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Ghepardo 12 | [Cheetah '84](https://sketchfab.com/models/c967ab4abbc54ae4b7933fd81a86c99c) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Hachiko GT | [Tiara GT '83 Tuned](https://sketchfab.com/models/59a0eaaa2af144b2956957e7032d0221) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Knirps 67 | [Lasley '67](https://sketchfab.com/models/1269720ec7b84c899eac77c1d325141e) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Phönix V8 | [Phoenix '93](https://sketchfab.com/models/7830ba793e894d90bd613cac24e20516) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Raiko Evo | [Thunderbolt '96](https://sketchfab.com/models/25a4ff2002834ec1b4441c57ecd7ca9f) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Stella S | [Stinger '96](https://sketchfab.com/models/a9832fee5393460baf1675fade6f2f25) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Strega 70 | [APX '70](https://sketchfab.com/models/28ef95f2c0ef41a697b90c071fd4b25c) von Daniel Zhabotinsky, verändert (Embleme und Kennzeichen entfernt) | CC-BY 4.0 |
| Sponsoren-Lackierungen | eigene Grafiken mit erfundenen Marken (`Tools/sponsoren/bauen.sh`) | – |
| GT3- und GT4-Umbauten: Titan, Vento, Kaiju, Habicht, Stinger GT4, Tozzo GT4, Palomino GT4, Ghepardo GT4 | umgebaut aus Phoenix '93, Saba V12 '95, JDM Sport '99, NFR '90, Stinger '96, Tozzo '98 Tuned, Palomino Special '67, Cheetah '84 von Daniel Zhabotinsky (Links oben) | CC-BY 4.0 |
| Nova GT3 | umgebaut aus "Car Concept" (c) 2024 Darmstadt Graphics Group GmbH, Eric Chadwick | CC-BY 4.0 |
| Isar GT3, Cinghiale GT3, Neckar GT3-R, Kea GT3 | eigene Modelle (`Tools/blender/gt3.py`) | – |
| Aero P2, Orca P2-07, Lynx P2 Evo, Kometa LMH, Halcyon V-GTP, Raijin 9, Nordwind LMDh, Monoposto F, Kater Maunz, Flauschi LMH | eigene Modelle (`Tools/blender/build_cars.py`) | – |

## Landschaft

| Teil | Quelle | Lizenz |
|---|---|---|
| Bäume und Büsche | [Low Poly Forest Tree Pack](https://sketchfab.com/3d-models/low-poly-forest-tree-pack-5ff5a51e74324845a4e4905f182dfb2b) von 99.Miles, verändert (zerlegt, umbenannt, umgefärbt) | CC-BY 4.0 |
| Steine | [Lowpoly Rocks - Free Download](https://sketchfab.com/3d-models/lowpoly-rocks-free-download-c5da5675001f4bec9ecfbc8343453417) von Loïc Norgeot, verändert (vereinfacht) | CC-BY 4.0 |
| Straße, Wiese, Waldboden, Kies, Fels, Beton, Gras, Wolken | selbst erzeugt (`Assets/GT/Editor/NaturBuild.cs`, Shader) | – |

## Innenräume

| Teil | Quelle | Lizenz |
|---|---|---|
| Lenkräder, Sitze, Instrumente, Schalter, Displays | eigene Modelle (`Tools/blender/innen.py`); Schalen der Kabinen aus den oben genannten Automodellen | wie das jeweilige Auto |
| Leder, Alcantara, Carbon, Metall, Kunststoff, Teppich, Gurt | selbst erzeugt (`Tools/blender/innen_texturen.py`) | – |
| Zeichen der Displays (`Zeichen.png`) | Schrift [Inter](https://rsms.me/inter/), The Inter Project Authors | SIL Open Font License 1.1 |

## Gegner (0.31)

KI-Stärke 70 bis 120 % (100 % = Ideallinienzeit), Fahrstil „Fair“, „Hart“ oder „Wild“. Die Gegner greifen an, verteidigen und machen Fehler. Sie lernen aus eigenen Abflügen und aus gültigen Runden des Spielers (abschaltbar, Daten bleiben auf dem Gerät).
