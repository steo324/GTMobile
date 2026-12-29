using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Lackwerkstatt in der Fahrzeugauswahl: Lackart, freie Farben und Regler; das Auto links zeigt jede Aenderung sofort.</summary>
    public partial class RaceGame
    {
        Lackwahl lackAn, pickLack, studioLack;      // auf der Strecke, in der Auswahl, gerade in der Vorschau
        bool lackOffen, perlTab; int lackZug;       // lackZug: welcher Regler gezogen wird
        float fH, fS, fV; Color32 fStand; bool fBereit;
        Texture2D svBild, tonBild; float svTon = -1;

        static Lackwahl LackVon(string id) => Lackwahl.Lies(PlayerPrefs.GetString("gt.lack." + id, ""));

        static readonly Color32[] Schnell =
        {
            new Color32(245, 245, 245, 255), new Color32(168, 174, 182, 255), new Color32(62, 66, 72, 255), new Color32(8, 8, 10, 255), new Color32(196, 10, 22, 255), new Color32(255, 92, 0, 255),
            new Color32(255, 200, 0, 255), new Color32(20, 120, 40, 255), new Color32(0, 160, 160, 255), new Color32(10, 60, 190, 255), new Color32(90, 20, 160, 255), new Color32(235, 60, 140, 255),
        };

        Color32 LackFarbe() => perlTab ? pickLack.perlfarbe : pickLack.eigen ? pickLack.farbe : (Color32)CarSpawner.LiveryColor(pickId, pickLivery);

        void SetzFarbe(Color c)
        {
            if (perlTab) pickLack.perlfarbe = c; else { pickLack.farbe = c; pickLack.eigen = true; }
            fStand = c; fBereit = true; lastTouch = Time.unscaledTime;
        }

        /// <summary>true, solange der Finger auf dieser Flaeche zieht; p = Lage 0..1.</summary>
        bool Zug(int nr, Rect r, out Vector2 p)
        {
            var ev = Event.current; p = new Vector2(Mathf.Clamp01((ev.mousePosition.x - r.x) / r.width), Mathf.Clamp01((ev.mousePosition.y - r.y) / r.height));
            if (ev.type == EventType.MouseDown && new Rect(r.x - 12, r.y - 6, r.width + 24, r.height + 12).Contains(ev.mousePosition)) { lackZug = nr; ev.Use(); return true; }
            if (ev.type == EventType.MouseDrag && lackZug == nr) { ev.Use(); return true; }
            return false;
        }

        void Regler(int nr, Rect r, string name, string links, string rechts, ref byte wert)
        {
            GUI.Label(new Rect(r.x, r.y, 170, r.height), name, cName);
            var b = new Rect(r.x + 180, r.y + 10, r.width - 180 - 112, 34); bool neu = Zug(nr, b, out var p);
            if (neu) { byte v = (byte)Mathf.RoundToInt(p.x * 100); if (pickLack.art == 0) { pickLack.Waehle(1, LackFarbe0()); } wert = v; lastTouch = Time.unscaledTime; }
            var bahn = new Rect(b.x, b.center.y - 6, b.width, 12); Rund(bahn, new Color(0.05f, 0.055f, 0.065f), 6);
            if (wert > 0) Rund(new Rect(bahn.x, bahn.y, Mathf.Max(12, bahn.width * wert / 100f), 12), Accent, 6);
            Rund(new Rect(b.x + b.width * wert / 100f - 17, b.center.y - 17, 34, 34), Color.white, 17);
            GUI.Label(new Rect(b.x, r.y + 42, 200, 24), links, new GUIStyle(cSub) { fontSize = 16 }); GUI.Label(new Rect(b.xMax - 200, r.y + 42, 200, 24), rechts, new GUIStyle(cSub) { fontSize = 16, alignment = TextAnchor.MiddleRight });
            GUI.Label(new Rect(r.xMax - 74, r.y, 74, r.height), wert + " %", new GUIStyle(cName) { fontSize = 22, alignment = TextAnchor.MiddleRight });
        }
        Color LackFarbe0() => pickLack.eigen ? (Color)pickLack.farbe : CarSpawner.LiveryColor(pickId, pickLivery);

        void FarbBilder()
        {
            if (!tonBild)
            {
                tonBild = new Texture2D(128, 1, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                for (int i = 0; i < 128; i++) tonBild.SetPixel(i, 0, Color.HSVToRGB(i / 127f * 0.9999f, 1, 1)); tonBild.Apply();
            }
            if (!svBild) { svBild = new Texture2D(48, 32, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; svTon = -1; }
            if (Mathf.Abs(svTon - fH) < 0.001f) return; svTon = fH; var px = new Color[48 * 32];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 48; x++) px[y * 48 + x] = Color.HSVToRGB(fH, x / 47f, y / 31f);
            svBild.SetPixels(px); svBild.Apply();
        }

        void LackSeite(float W, float H)
        {
            var ev = Event.current; Fill(new Rect(0, 0, W, H), new Color(0.055f, 0.06f, 0.075f));
            float x0 = safeL + 24, x1 = W - safeR - 24; Fill(new Rect(0, 0, W, 92), Panel);
            GUI.Label(new Rect(x0, 0, 700, 90), "LACKWERKSTATT", cTitle); Rund(new Rect(x0, 78, 92, 6), Accent, 3);
            GUI.Label(new Rect(x0 + 380, 4, 500, 90), CarSpecs.Get(pickId).name, cSub);
            var kn = new GUIStyle(btn) { fixedHeight = 74, fontSize = 26, margin = new RectOffset() };
            if (GUI.Button(new Rect(x1 - 220, 8, 220, 74), "✓  Fertig", kn)) { lackOffen = false; lackZug = 0; return; }
            if (GUI.Button(new Rect(x1 - 460, 8, 224, 74), "Original", kn)) { pickLack = default; perlTab = false; fBereit = false; lastTouch = Time.unscaledTime; }

            // Vorschau
            float top = 112, rw = Mathf.Clamp((x1 - x0) * 0.42f, 760, 980); var pv = new Rect(x0, top, x1 - x0 - rw - 20, H - top - 20);
            Rund(pv, new Color(0.075f, 0.082f, 0.10f), 18);
            if (studioRt && ev.type == EventType.Repaint)
            {
                float a = (float)studioRt.width / studioRt.height, h = Mathf.Min(pv.height, pv.width / a * 1.12f); var bild = new Rect(pv.x, pv.center.y - h / 2, pv.width, h);
                GUI.DrawTexture(bild, studioRt, ScaleMode.ScaleAndCrop, false, 0, Color.white, 0, h > pv.height - 4 ? 18 : 0);
            }
            GUI.Label(new Rect(pv.x + 18, pv.yMax - 40, 400, 28), "ziehen zum Drehen", new GUIStyle(cSub) { fontSize = 17 });
            if (ev.type == EventType.MouseDown && pv.Contains(ev.mousePosition)) { spinDrag = true; ev.Use(); }
            if (ev.type == EventType.MouseDrag && spinDrag) { yaw += ev.delta.x * 0.4f; lastTouch = Time.unscaledTime; ev.Use(); }
            if (ev.rawType == EventType.MouseUp) { spinDrag = false; lackZug = 0; }

            // Lackarten
            var r = new Rect(x1 - rw, top, rw, H - top - 20); Rund(r, Panel, 18); float x = r.x + 22, w = r.width - 44, y = r.y + 12;
            GUI.Label(new Rect(x, y, w, 28), "LACKART", cHead); y += 34; float bw = (w - 4 * 8) / 5;
            for (int i = 0; i < Lackwahl.Arten.Length; i++)
            {
                var q = new Rect(x + i % 5 * (bw + 8), y + i / 5 * 68, bw, 60); bool an = pickLack.art == i; Rund(q, an ? Accent : Tile, 14);
                var st = new GUIStyle(cBtn) { fontSize = 21, alignment = TextAnchor.MiddleCenter }; if (an) st.normal.textColor = Color.black; GUI.Label(q, Lackwahl.Arten[i].name, st);
                if (Tap(q)) { pickLack.Waehle(i, LackFarbe0()); if (i == 0) perlTab = false; fBereit = false; lastTouch = Time.unscaledTime; }
            }
            y += 68 * 2 + 8;

            // Farben
            float tw = (w - 8) / 2;
            for (int i = 0; i < 2; i++)
            {
                var q = new Rect(x + i * (tw + 8), y, tw, 56); bool an = perlTab == (i == 1); Rund(q, an ? new Color(0.21f, 0.20f, 0.15f) : Tile, 14); if (an) Rund(q, Accent, 14, 3);
                var f = i == 1 ? (Color)pickLack.perlfarbe : LackFarbe0(); f.a = 1; if (i == 1 && pickLack.art == 0) f = Color.gray;
                Rund(new Rect(q.x + 14, q.y + 12, 32, 32), f, 10); GUI.Label(new Rect(q.x + 58, q.y, tw - 60, 56), i == 0 ? "Grundfarbe" : "Perlfarbe", cBtn);
                if (Tap(q)) { perlTab = i == 1; if (perlTab && pickLack.art == 0) pickLack.Waehle(3, LackFarbe0()); fBereit = false; }
            }
            y += 68;
            var jetzt = LackFarbe();
            if (!fBereit || jetzt.r != fStand.r || jetzt.g != fStand.g || jetzt.b != fStand.b) { Color.RGBToHSV(jetzt, out var h, out fS, out fV); if (fS > 0.01f && fV > 0.01f) fH = h; fStand = jetzt; fBereit = true; }
            FarbBilder();
            float unten = 60 + 14 + 52 + 14 + 3 * 72, hoch = Mathf.Clamp(r.yMax - y - unten - 10, 120, 330);
            var sv = new Rect(x, y, w, hoch); if (Zug(1, sv, out var p)) { fS = p.x; fV = 1 - p.y; SetzFarbe(Color.HSVToRGB(fH, fS, fV)); }
            if (ev.type == EventType.Repaint) GUI.DrawTexture(sv, svBild, ScaleMode.StretchToFill, false, 0, Color.white, 0, 12);
            var kp = new Vector2(sv.x + fS * sv.width, sv.y + (1 - fV) * sv.height); Rund(new Rect(kp.x - 19, kp.y - 19, 38, 38), Color.black, 19, 7); Rund(new Rect(kp.x - 17, kp.y - 17, 34, 34), Color.white, 17, 4); y += hoch + 14;
            var ht = new Rect(x, y, w, 46); if (Zug(2, ht, out p)) { fH = p.x * 0.9999f; if (fS < 0.05f) fS = 0.85f; if (fV < 0.05f) fV = 0.8f; SetzFarbe(Color.HSVToRGB(fH, fS, fV)); }
            if (ev.type == EventType.Repaint) GUI.DrawTexture(ht, tonBild, ScaleMode.StretchToFill, false, 0, Color.white, 0, 12);
            Rund(new Rect(ht.x + fH * w - 11, ht.y - 5, 22, 56), Color.black, 9, 7); Rund(new Rect(ht.x + fH * w - 9, ht.y - 3, 18, 52), Color.white, 8, 4); y += 60;
            float sw = (w - 11 * 6) / 12f;
            for (int i = 0; i < 12; i++) { var q = new Rect(x + i * (sw + 6), y, sw, 50); Rund(q, Schnell[i], 10); Rund(q, new Color(1, 1, 1, 0.18f), 10, 2); if (Tap(q)) { SetzFarbe((Color)Schnell[i]); fBereit = false; } }
            y += 64;

            Regler(3, new Rect(x, y, w, 54), "Glanz", "matt", "spiegelnd", ref pickLack.glanz); y += 72;
            Regler(4, new Rect(x, y, w, 54), "Metallic", "ohne", "viele Flocken", ref pickLack.metall); y += 72;
            Regler(5, new Rect(x, y, w, 54), "Perleffekt", "ohne", "Farbe kippt", ref pickLack.perl);
        }

        // ---------- Pruefung ----------
        IEnumerator LackSeitenBild(string dir)
        {
            var alt = pickLack; lackOffen = true; pickLack = default; pickLack.farbe = new Color32(20, 60, 200, 255); pickLack.eigen = true; pickLack.Waehle(4, Color.blue); fBereit = false; lastTouch = Time.unscaledTime + 5;
            for (int i = 0; i < 6; i++) yield return null;
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "lackwerkstatt.png")); yield return null; yield return null;
            foreach (int a in new[] { 2, 3, 5, 6, 7, 8, 9 })
            {
                pickLack.farbe = Schnell[a == 8 ? 0 : a == 9 ? 2 : a == 7 ? 7 : a == 3 ? 8 : 4]; pickLack.Waehle(a, Color.blue); fBereit = false; for (int i = 0; i < 4; i++) yield return null;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"lackwerkstatt_{a}.png")); yield return null; yield return null;
            }
            pickLack = alt; lackOffen = false; fBereit = false; lastTouch = 0; yield return null;
        }

        /// <summary>Alle Lackarten in vier Farben (shots/lackarten_*.png); prueft Speichern, Uebertragen, Zuruecksetzen und ob jedes Auto den Lack annimmt.</summary>
        bool LackartenBild(string nur, string dir, RenderTexture rt)
        {
            bool ok = true; void Muss(bool b, string t) { if (!b) { ok = false; Debug.LogError("Lack: " + t); } }
            var farben = new[] { new Color32(196, 10, 22, 255), new Color32(10, 60, 190, 255), new Color32(235, 235, 238, 255), new Color32(12, 12, 14, 255) };
            umwelt.StudioSofort(); Shader.SetGlobalVector("_GTSpiegelW", new Vector4(0, 1, 0, 0)); int n = Lackwahl.Arten.Length; var t = new Texture2D(560 * 5, 345 * 8, TextureFormat.RGB24, false);
            for (int f = 0; f < 4; f++) for (int i = 0; i < n; i++)
            {
                var l = new Lackwahl { farbe = farben[f], eigen = true }; l.Waehle(i, Color.white);
                Muss(Lackwahl.Lies(l.ToString()).Gleich(l) && !l.Leer, $"Speichern {i}: {l}");
                var s = new System.IO.MemoryStream(); l.Schreib(new System.IO.BinaryWriter(s)); s.Position = 0; Muss(Lackwahl.Lies(new System.IO.BinaryReader(s)).Gleich(l) && s.Position == s.Length, $"Uebertragen {i}");
                ShowInStudio(nur, 0, l); RenderStudio(rt, 35f); RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 560, 345), 560 * (i % 5), 345 * (7 - f * 2 - i / 5)); RenderTexture.active = null;
            }
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"lackarten_{nur}.png"), t.EncodeToPNG()); Destroy(t);
            // Kosten: Auto gross im Bild, je Lackart 150 Bilder in Handyaufloesung
            var gross = new RenderTexture(2340, 1080, 24) { antiAliasing = 2 }; var punkt = new Texture2D(1, 1, TextureFormat.RGB24, false); var zeit = new System.Text.StringBuilder(); float normal = 0, max = 0; studioCam.fieldOfView = 17;
            for (int i = -1; i < n; i++)
            {
                var l = new Lackwahl { farbe = farben[0], eigen = true }; l.Waehle(Mathf.Max(0, i), Color.white); ShowInStudio(nur, 0, l); float beste = 1e9f;
                for (int k = 0; k < 3; k++)
                {
                    void Fertig() { RenderTexture.active = gross; punkt.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null; }
                    RenderStudio(gross, 35f); Fertig(); float t0 = Time.realtimeSinceStartup; for (int j = 0; j < 50; j++) RenderStudio(gross, 35f); Fertig(); beste = Mathf.Min(beste, (Time.realtimeSinceStartup - t0) * 20);
                }
                if (i < 0) continue; if (i == 0) normal = beste; max = Mathf.Max(max, beste); zeit.Append($"{Lackwahl.Arten[i].name} {beste:0.00}  ");
            }
            studioCam.fieldOfView = 30; studioCam.targetTexture = null; gross.Release(); Destroy(punkt); Debug.Log($"[Lack] ms je Bild: {zeit}"); Muss(max < normal + 1.0f, $"zu langsam: {max:0.00} statt {normal:0.00} ms");
            foreach (var kaputt in new[] { null, "", "zz", "ff646400010000000000zz", "ff64640001000000000000", new string('f', 22) }) Muss(Lackwahl.Lies(kaputt).Leer, "Unsinn angenommen: " + kaputt);
            var blau = new Lackwahl { farbe = farben[1], eigen = true }; blau.Waehle(7, Color.white);
            foreach (var c in CarSpecs.All) foreach (int liv in new[] { 0, Sponsoren.Erste })
            {
                Lackwahl leer = default; ShowInStudio(c.id, liv); var m = studioCar.GetComponent<CarModel>(); var alt = Werte(m); int k = blau.Auf(m); var an = Werte(m); leer.Auf(m); var zur = Werte(m);
                Muss(k > 0 && an != alt && an.Contains("LACKART"), $"{c.id}/{liv} nimmt den Lack nicht an"); Muss(zur == alt, $"{c.id}/{liv} nicht zurueckgesetzt"); if (liv == 0) studioKey = "";
            }
            Debug.Log($"[Lack] {CarSpecs.All.Length} Autos, {n} Lackarten geprueft: {(ok ? "OK" : "FEHLER")}"); return ok;
        }
        static string Werte(CarModel m)
        {
            var b = new System.Text.StringBuilder(); var da = new HashSet<Material>();
            foreach (var r in m.GetComponentsInChildren<Renderer>(true)) foreach (var x in r.sharedMaterials) if (x && x.shader.name == "GT/Lack" && da.Add(x)) b.Append($"{x.name} {x.GetColor("_Color")} {x.GetFloat("_Metallic"):0.00} {x.GetFloat("_Glossiness"):0.00} {(x.IsKeywordEnabled("LACKART") ? "LACKART" : "")};");
            return b.ToString();
        }
    }
}
