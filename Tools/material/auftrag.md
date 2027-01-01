# Materialien fuer alle Autos

Regel: gemalt werden nur schlichte Materialien, nie "eine Auto-Textur". Wo sie hinkommen, entscheidet die Maske am Modell
(Kanten und Ecken, `Assets/GT/Editor/MaskenBau.cs`) und der Shader `GT/Lack`.

| Datei und Kanal | Was | Farbe (RGB, sRGB) | Echte Groesse |
|---|---|---|---|
| Abnutzung R | Lackabplatzer: Steinschlag 1 bis 8 mm und ausgefranste Flecken, hell platzt zuerst | Grundierung 128 125 120, Stahl 108 108 110 | 0,5 x 0,5 m |
| Abnutzung G | feine, kurze, unterbrochene Kratzer in alle Richtungen | Lack heller, matt | 0,5 x 0,5 m |
| Abnutzung B | Staub in Flecken, nie gleichmaessig | 133 116 92 | 1,5 x 1,5 m |
| Abnutzung A | Laufspuren von oben nach unten | wie Staub, dunkler | 1,0 x 1,0 m |
| Stoffe R | blanker, benutzter Stahl: Helligkeit | 108 108 110 | 0,5 x 0,5 m |
| Stoffe G | derselbe Stahl: Glanz | - | 0,5 x 0,5 m |
| Stoffe B | Gummi: Koernung und Abrieb | 46 45 44 | 0,25 x 0,25 m |
| Stoffe A | genarbter Kunststoff | 30 30 31 | 0,15 x 0,15 m |

Jedes Bild kachelt an allen vier Seiten, hat kein Licht, keinen Schatten, keine Schrift und keinen Fleck, der als Wiederholung auffaellt.
`material.py` erzeugt und prueft sie (Bild um die Haelfte verschieben, Naht messen) und schreibt `vorschau.png`.

Gelernte Regeln: Staub immer in Flecken, der Lack scheint durch. Abnutzung nie gleichmaessig, manche Kanten bleiben heil.
In Menue, Garage und am Start sind die Autos sauber.
