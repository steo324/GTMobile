# GT Rennen Mobile

Rundstreckenrennen fürs Android-Handy gegen KI-Gegner und Freunde im selben WLAN: 16 Autos in 8 Klassen, drei erfundene Strecken.
Steuerung: Handy neigen oder Lenktasten (im Menü umschaltbar), Gas/Bremse als Touch-Felder.
Unity 6000.0.85f2. Bauen: `sh Tools/build_android.sh` → `Builds/Android/GTMobile.apk`.

## Automodelle und Lizenzen

| Auto | Quelle | Lizenz |
|---|---|---|
| Porsche 911 GT3 R (auch die vereinfachte Fassung `Porsche992_KI`) | "porsche_992_gt3_r" von MattDoesBlender (sketchfab.com/MattDoesBlender), verändert | CC-BY-NC-SA-4.0, nur nicht-kommerziell |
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
| Aero P2, Monoposto F, Kater Maunz | eigene Modelle (`Tools/blender/build_cars.py`) | – |

## Landschaft

| Teil | Quelle | Lizenz |
|---|---|---|
| Bäume und Büsche | [Low Poly Forest Tree Pack](https://sketchfab.com/3d-models/low-poly-forest-tree-pack-5ff5a51e74324845a4e4905f182dfb2b) von 99.Miles, verändert (zerlegt, umbenannt, umgefärbt) | CC-BY 4.0 |
| Steine | [Lowpoly Rocks - Free Download](https://sketchfab.com/3d-models/lowpoly-rocks-free-download-c5da5675001f4bec9ecfbc8343453417) von Loïc Norgeot, verändert (vereinfacht) | CC-BY 4.0 |
| Straße, Wiese, Waldboden, Kies, Fels, Beton, Gras, Wolken | selbst erzeugt (`Assets/GT/Editor/NaturBuild.cs`, Shader) | – |
