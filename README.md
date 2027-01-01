# GT Rennen Mobile

Rundstreckenrennen für Android-Handys und Windows-PCs gegen KI-Gegner und Freunde im selben WLAN: 69 Autos in 15 Klassen (GT3 bis Hypercar, Formel, Oval-Formel, Stock Car, Elektro-Formel, Klassik-Formel, Rallye), Meisterschaft mit 9 Rennserien und Punktetabelle, 10 Sponsoren-Lackierungen, Lackwerkstatt mit freien Farben und 9 Lackarten (Metallic, Perleffekt, Flip-Flop, Matt, Chrom, Carbon …), 7 Strecken, Felder mit bis zu 60 Gegnern, Mehrklassenrennen, freie Fahrt in offener Welt, Stadt mit Highway, eigene Highway-Karte mit dichtem Verkehr und Punkten für knappes Vorbeifahren, Replay für jedes Rennen, Rennen bei Tag, Abendsonne und Nacht.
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
| Bison SC (`Bison`) | [Dodge Charger NASCAR 43](https://sketchfab.com/3d-models/dodge-charger-nascar-43-4fa656a53ecc419d9fa59a5d30254925) von [toddeppe](https://sketchfab.com/toddeppe), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Kondor Aero (`Kondor`) | [Plymouth Super Bird](https://sketchfab.com/3d-models/plymouth-super-bird-c8bbfde0f0d54ed1ab989f89dae1396e) von [toddeppe](https://sketchfab.com/toddeppe), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Kojote 70 (`Kojote`) | [Plymouth Road Runner 71](https://sketchfab.com/3d-models/plymouth-road-runner-71-6c445908197f407d91a8d79f25498981) von [toddeppe](https://sketchfab.com/toddeppe), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Stachel 63 (`Stachel`) | [Corvette_64](https://sketchfab.com/3d-models/corvette-64-ac3773185a0445c1b9e96de845cbb92f) von [toddeppe](https://sketchfab.com/toddeppe), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Sperber Mach 71 (`Sperber`) | [Falcon](https://sketchfab.com/3d-models/falcon-a050bffccdba4f959ffe0b968fef3c33) von [toddeppe](https://sketchfab.com/toddeppe), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Tornado SC (`Tornado`) | [NASCAR 2016 Toyota Camry](https://sketchfab.com/3d-models/nascar-2016-toyota-camry-bce1e1bde2de445589a8f226bd92922c) von [3dautosports.com](https://sketchfab.com/3dautosports), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY-NC 4.0, nur nicht-kommerziell |
| Taifun SC (`Taifun`) | [2018 NASCAR Camaro](https://sketchfab.com/3d-models/2018-nascar-camaro-cb243928ff814a6e92bef555e95e7a21) von [3dautosports.com](https://sketchfab.com/3dautosports), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY-NC 4.0, nur nicht-kommerziell |
| Short-Track LM (`Kurzoval`) | [Latemodel Stockcar Lefthander chassis](https://sketchfab.com/3d-models/latemodel-stockcar-lefthander-chassis-914df516af25436c82a75680c86eef50) von [3dautosports.com](https://sketchfab.com/3dautosports), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY-NC 4.0, nur nicht-kommerziell |
| Vollgas OV-1 (`Vollgas`) | [Fictional American Formula Oval](https://sketchfab.com/3d-models/fictional-american-formula-oval-d158463844f44f6595644b3ce3ea68f7) von [CarlosCG31](https://sketchfab.com/CarlosCG31), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Argon F13 (`Argon`) | [F1 Mercedes W13 Concept](https://sketchfab.com/3d-models/f1-mercedes-w13-concept-b9e85594aec847f78883343d67ee97fb) von [Nick Broad](https://sketchfab.com/nickbroad), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Neon F21 (`Neon`) | [Formula 1 Car Midpoly](https://sketchfab.com/3d-models/formula-1-car-midpoly-ca91852b29bb435d8d0278d9131aa775) von [LWDream](https://sketchfab.com/LWDream), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Onyx F22 (`Onyx`) | [F1 2022 {FREE!!}](https://sketchfab.com/3d-models/f1-2022-free-013c9e89d2244e37924031dfe4ccf4c3) von [3dblenderlol](https://sketchfab.com/3dblenderlol), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Volt E2 (`Volt`) | [Formula E  [Jaguar I Type-4]](https://sketchfab.com/3d-models/formula-e-jaguar-i-type-4-c722e175f91240a88eec2d777b6d503f) von [3dblenderlol](https://sketchfab.com/3dblenderlol), vereinfacht, umgefärbt, Logos und Startnummern entfernt; Lenkrad von [chladomj](https://skfb.ly/6X66N), Bremsen von [vladivpg](https://skfb.ly/6Xy8o), beide CC-BY 4.0 | CC-BY 4.0 |
| Senator 89 (`Senator`) | [McLaren MP4/5 // Formula 1](https://sketchfab.com/3d-models/mclaren-mp45-formula-1-3059d4532ecd48ca8da41e1cac971f22) von [dark_igorek](https://sketchfab.com/dark_igorek), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Goldrausch 68 (`Goldrausch`) | [Formula 1 // Lotus 49c](https://sketchfab.com/3d-models/formula-1-lotus-49c-d08e707e8d4442469f3bfacd5d5d3441) von [dark_igorek](https://sketchfab.com/dark_igorek), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Scarlatto 04 (`Scarlatto`) | [Formula F204 Ultimate](https://sketchfab.com/3d-models/formula-f204-ultimate-5966b4bde89847d18f53125b7f162ea2) von [CarlosCG31](https://sketchfab.com/CarlosCG31), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Alpino 4WD (`Alpino`) | [FREE Lancia Delta HF Integrale evo 2](https://sketchfab.com/3d-models/free-lancia-delta-hf-integrale-evo-2-85614131e0dc4613a948472aaa935fc7) von [TARANTULA](https://sketchfab.com/begemot.988888), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Nordlicht Turbo (`Nordlicht`) | [1980 Audi Ur Quattro](https://sketchfab.com/3d-models/1980-audi-ur-quattro-b9ccdd8ddc154ee99ab153794042fd07) von [Robert Doman](https://sketchfab.com/RDoman), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Fiora 1600 (`Fiora`) | [Lancia Fulvia rallye](https://sketchfab.com/3d-models/lancia-fulvia-rallye-5f02ef9e0daf481aba8c8b51216c0a6b) von [Floppy](https://sketchfab.com/fastolfe), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY-NC 4.0, nur nicht-kommerziell |
| Taiga 13 (`Taiga`) | [VAZ-2108 Rally](https://sketchfab.com/3d-models/vaz-2108-rally-4b78b2265ed2493d847c7f368a6b4e5b) von [matthew0451](https://sketchfab.com/matthew0451), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY-NC 4.0, nur nicht-kommerziell |
| Zenturio LM (`Zenturio`) | [AUDI R18](https://sketchfab.com/3d-models/audi-r18-3a5f4938e662429b8633120aa62805a4) von [Godheim](https://sketchfab.com/Godheim), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Mamba GT3 (`Mamba`) | [Race Car 01](https://sketchfab.com/3d-models/race-car-01-7243b4952d4341ff96d2c5a9ff431238) von [toddeppe](https://sketchfab.com/toddeppe), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Keiler GT3 (`Keiler`) | [TVR Sagaris Race Car](https://sketchfab.com/3d-models/tvr-sagaris-race-car-7eb55e5cf66b4bcba501df893cdfba6f) von [toddeppe](https://sketchfab.com/toddeppe), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
| Voltaro GT3 (`Voltaro`) | [Tesla Roadster GT3](https://sketchfab.com/3d-models/tesla-roadster-gt3-2df2ef8514e74d61a43f8e450263f688) von [toddeppe](https://sketchfab.com/toddeppe), vereinfacht, umgefärbt, Logos und Startnummern entfernt | CC-BY 4.0 |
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
| Citrin V8, Isar GT3, Cinghiale GT3, Neckar GT3-R, Kea GT3, Aero P2, Orca P2-07, Lynx P2 Evo, Kometa LMH, Halcyon V-GTP, Raijin 9, Nordwind LMDh, Monoposto F, Kater Maunz, Flauschi LMH | eigene Modelle, aus Formeln berechnet (`Tools/formauto`) | – |

## Landschaft

| Teil | Quelle | Lizenz |
|---|---|---|
| Bäume und Büsche | [Low Poly Forest Tree Pack](https://sketchfab.com/3d-models/low-poly-forest-tree-pack-5ff5a51e74324845a4e4905f182dfb2b) von 99.Miles, verändert (zerlegt, umbenannt, umgefärbt) | CC-BY 4.0 |
| Steine | [Lowpoly Rocks - Free Download](https://sketchfab.com/3d-models/lowpoly-rocks-free-download-c5da5675001f4bec9ecfbc8343453417) von Loïc Norgeot, verändert (vereinfacht) | CC-BY 4.0 |
| Straße, Wiese, Waldboden, Kies, Fels, Beton, Gras, Wolken | selbst erzeugt (`Assets/GT/Editor/NaturBuild.cs`, Shader) | – |

## Lack, Schmutz und Prüfung der eigenen Autos (0.45)

- `Tools/material/material.py` erzeugt die nahtlosen Materialbilder (Abplatzer, Kratzer, Staub, Streifen, Stahl, Gummi, Kunststoff) nach der Liste in `Tools/material/auftrag.md` und prüft sie auf Nähte.
- `MaskenBau.cs` misst beim Bauen die Kanten und Ecken jedes Autos. Der Lack platzt zuerst an Kanten ab, Staub sammelt sich in Ecken. `Schmutz.cs` lässt beides beim Fahren wachsen.
- Ablauf nach dem Formen eines eigenen Autos (`Tools/formauto`): `serie.py`, `halten.py`, `pruefen.py` (schwebende, schneidende und flackernde Teile, Maße, Seitengleichheit; `-selbsttest` prüft das Skript selbst), `streifen.py` (Spiegelstreifen zeigen Dellen).

## Innenräume

| Teil | Quelle | Lizenz |
|---|---|---|
| Lenkräder, Sitze, Instrumente, Schalter, Displays | eigene Modelle (`Tools/blender/innen.py`); Schalen der Kabinen aus den oben genannten Automodellen | wie das jeweilige Auto |
| Leder, Alcantara, Carbon, Metall, Kunststoff, Teppich, Gurt | selbst erzeugt (`Tools/blender/innen_texturen.py`) | – |
| Zeichen der Displays (`Zeichen.png`) | Schrift [Inter](https://rsms.me/inter/), The Inter Project Authors | SIL Open Font License 1.1 |

## Gegner (0.31)

KI-Stärke 70 bis 120 % (100 % = Ideallinienzeit), Fahrstil „Fair“, „Hart“ oder „Wild“. Die Gegner greifen an, verteidigen und machen Fehler. Sie lernen aus eigenen Abflügen und aus gültigen Runden des Spielers (abschaltbar, Daten bleiben auf dem Gerät).

## Aufnahmen

Von freesound.org, geschnitten, entrauscht und in der Tonhöhe verändert (Skripte in `Tools/ton`).

| Klang | Quelle | Lizenz |
|---|---|---|
| Porsche 911 | jerry.berumen, freesound.org/s/772802 | CC BY 4.0 |
| V6 am Auspuff | EvanBoyerman, freesound.org/s/754775 | CC BY 4.0 |
| Ferrari 355 | enginemusic, freesound.org/s/43484 | CC BY 3.0 |
| Maserati GranTurismo | myeclecticself, freesound.org/s/585215 | CC0 |
| V6-Formelwagen | Ears68, freesound.org/s/185152 | CC0 |
| Fehlzündungen | modusmogulus, freesound.org/s/797835 | CC0 |
| Reifen | audible-edge, freesound.org/s/71739 und /s/71740 | CC0 |
| Kies | seth-m, freesound.org/s/341069 | CC0 |
| Unfälle | squareal /s/237375, magnuswaker /s/592388, dslrguide /s/321482 | CC0 |
| Leitplanke | Pól, freesound.org/s/385939 | CC0 |
| NASCAR-Motor | enginemusic, freesound.org/s/43485 | CC BY 3.0 |
| Rallyeauto (Vier- und Fünfzylinder) | efksound, freesound.org/s/193679 | CC BY 3.0 |
| Gangwechsel | qubodup, freesound.org/s/157451 | CC BY 4.0 |
| Sportwagen (V10) | florianreichelt, freesound.org/s/457560 | CC0 |
| Lamborghini (V12) | cheesepuff, freesound.org/s/112075 | CC0 |
| Toyota Supra (Reihensechser) | editboy23, freesound.org/s/496171 | CC0 |
| V8 mit Kompressor | Ears68, freesound.org/s/213976 | CC0 |
| Turbo | EwanPenman11, freesound.org/s/659544 | CC0 |
| Rüttelstreifen | bsumusictech, freesound.org/s/62652 | CC0 |
| Publikum | FoolBoyMedia, freesound.org/s/397434 | CC0 |
| Boxencrew | Bobby Beck, freesound.org/s/32267 | CC0 |
