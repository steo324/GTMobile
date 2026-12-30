# Autos aus Formeln

Karosserie als glatte Abstandsfunktion (`form.py`), vernetzt mit `netz.py`/`bau.py`, Bilder im Studio mit `studio.py` (Blender, Cycles).
Ziel für neue Autos: Seiten-, Front-, Heck- und Draufsicht als Vorlage für Proportionen, Kurven in `form.py` anpassen, eigenes Design ohne Marken.

    <Blender>/5.2/python/bin/python.exe bau.py vor|mittel|fein [Teil,Teil]     # schreibt netze/
    blender -b --factory-startup -P studio.py -- fein <Ordner> vorn,seite,hinten 200 1920x1152
    blender -b --factory-startup -P studio.py -- fein <Ordner> hoch 90 900x1124 180     # Drehvideo als Einzelbilder

Noch offen: Vereinfachung (LOD), Innenraum und Umwandlung in das Autoformat des Spiels.
