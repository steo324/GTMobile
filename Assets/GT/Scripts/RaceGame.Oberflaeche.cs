using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Aussehen von Menue und Anzeige: abgerundete Flaechen, Seitenleiste, Touch-Felder mit Symbolen, Tacho.</summary>
    public partial class RaceGame
    {
        static readonly Color Glas = new Color(0.035f, 0.045f, 0.06f, 0.58f), Grund = new Color(0.045f, 0.052f, 0.066f), Rahmen = new Color(1, 1, 1, 0.14f), Leise = new Color(0.82f, 0.85f, 0.90f);
        const float TachoB = 390, TachoH = 172;

        /// <summary>Abgerundete Flaeche; rand > 0 zeichnet nur den Umriss in dieser Dicke.</summary>
        static void Rund(Rect r, Color c, float radius = 16, float rand = 0) { if (Event.current.type == EventType.Repaint) GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, rand, radius); }
        static void Feld(Rect r, float radius = 16) { Rund(r, Glas, radius); Rund(r, Rahmen, radius, 1.5f); }
        static void Bild(Rect r, Texture t, Color c) { if (Event.current.type == EventType.Repaint) GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true, 0, c, 0, 0); }

        /// <summary>Dehnbares Bild einer abgerundeten Taste (Rand 18 Punkte).</summary>
        static Texture2D RundBild(Color c, Color rand, float radius = 15)
        {
            const int N = 48; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float a = Mathf.Abs(x + 0.5f - N / 2f) - N / 2f + radius, b = Mathf.Abs(y + 0.5f - N / 2f) - N / 2f + radius, d = new Vector2(Mathf.Max(a, 0), Mathf.Max(b, 0)).magnitude + Mathf.Min(Mathf.Max(a, b), 0) - radius;
                var p = Color.Lerp(c, rand, Mathf.Clamp01(d + 2.2f) * rand.a); p.a = Mathf.Max(c.a, rand.a) * Mathf.Clamp01(0.5f - d); px[y * N + x] = p;
            }
            t.SetPixels(px); t.Apply(false, true); return t;
        }

        GUIStyle kopfStil, tippStil;
        void TastenStil()
        {
            Texture2D aus = RundBild(new Color(0.135f, 0.15f, 0.18f, 1), new Color(1, 1, 1, 0.13f)), druck = RundBild(new Color(0.24f, 0.265f, 0.31f, 1), new Color(1, 1, 1, 0.3f)), an = RundBild(Accent, new Color(1, 1, 1, 0.2f));
            var rand = new RectOffset(18, 18, 18, 18); btn.border = rand;
            btn.normal.background = btn.hover.background = btn.focused.background = aus; btn.active.background = druck; btn.onNormal.background = btn.onHover.background = btn.onActive.background = btn.onFocused.background = an;
            btn.normal.textColor = btn.hover.textColor = btn.active.textColor = btn.focused.textColor = new Color(0.93f, 0.95f, 0.98f); btn.fontSize = 28;
            sliderStyle = null; kopfStil = new GUIStyle(GUI.skin.label) { fontSize = 23, fontStyle = FontStyle.Bold, margin = new RectOffset(8, 6, 22, 4) }; kopfStil.normal.textColor = Leise;
            tippStil = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true, margin = new RectOffset(8, 8, 4, 6) }; tippStil.normal.textColor = Leise;
            box.normal.background = RundBild(new Color(0.045f, 0.052f, 0.066f, 0.96f), new Color(1, 1, 1, 0.1f)); box.border = rand;
            var bar = GUI.skin.verticalScrollbar; bar.fixedWidth = 10; bar.normal.background = null; GUI.skin.verticalScrollbarThumb.fixedWidth = 8; GUI.skin.verticalScrollbarThumb.normal.background = MakeTex(new Color(1, 1, 1, 0.28f));
            GUI.skin.verticalScrollbarThumb.hover.background = GUI.skin.verticalScrollbarThumb.active.background = GUI.skin.verticalScrollbarThumb.normal.background;
        }

        void Kopf(string s) => GUILayout.Label(s, kopfStil);

        /// <summary>Schalter: Text links, Schiebeschalter rechts.</summary>
        bool Toggle(bool v, string text)
        {
            var inhalt = new GUIContent(text); var r = GUILayoutUtility.GetRect(inhalt, tog, GUILayout.ExpandWidth(true)); bool neu = GUI.Toggle(r, v, inhalt, tog);
            var s = new Rect(r.xMax - 108, r.center.y - 21, 84, 42); Rund(s, neu ? Accent : new Color(0.27f, 0.30f, 0.35f), 21); Rund(new Rect(neu ? s.xMax - 38 : s.x + 4, s.y + 4, 34, 34), neu ? new Color(0.1f, 0.1f, 0.1f) : new Color(0.8f, 0.83f, 0.88f), 17);
            return neu;
        }

        // ---------- Menue ----------
        static readonly (Page seite, string text, string bild)[] Reiter =
        {
            (Page.Main, "Fahren", "flagge"), (Page.Cars, "Autos", "auto"), (Page.Netz, "Mehrspieler", "leute"), (Page.Controls, "Steuerung", "lenkrad"),
            (Page.Options, "Optionen", "regler"), (Page.Kamera, "Kamera", "kamera"), (Page.Help, "Hilfe", "hilfe"), (Page.Update, "Update", "laden"),
        };
        Rect inhaltFeld;

        void Menu(float W, float H)
        {
            const float Leiste = 330, Fuss = 118; bool kam = page == Page.Kamera, haupt = page == Page.Main;
            float x0 = safeL + 24, x1 = W - safeR - 24;
            if (!kam) Fill(new Rect(0, 0, W, H), new Color(Grund.r, Grund.g, Grund.b, 0.90f)); else Fill(new Rect(0, 0, x0 + Leiste + 12, H), new Color(Grund.r, Grund.g, Grund.b, 0.90f));
            Seitenleiste(new Rect(x0, 0, Leiste, H));
            var area = new Rect(x0 + Leiste + 24, 24, x1 - x0 - Leiste - 24, H - 48 - (haupt ? Fuss : 0));
            if (kam) { area.width = Mathf.Min(760, W * 0.36f); camArea = new Rect(0, 0, area.xMax, H); }
            inhaltFeld = area;
            // Mit dem Finger scrollen: ziehen verschiebt den Inhalt (IMGUI kann das nicht selbst)
            var ev = Event.current;
            if (ev.type == EventType.MouseDown) { dragging = false; dragSum = 0; dragHier = area.Contains(ev.mousePosition); }
            if (ev.type == EventType.MouseDrag && dragHier)
            {
                // senkrechtes Ziehen scrollt (auch auf einer Taste begonnen), waagerechtes bleibt fuer Schieberegler
                if (Mathf.Abs(ev.delta.y) > Mathf.Abs(ev.delta.x)) dragSum += Mathf.Abs(ev.delta.y);
                if (!dragging && dragSum > 18f) { dragging = true; GUIUtility.hotControl = 0; }
                if (dragging) { scroll.y -= ev.delta.y; ev.Use(); }
            }
            // nach dem Ziehen keinen Klick ausloesen
            if (ev.type == EventType.MouseUp && dragging) { dragging = false; ev.Use(); }
            if (kam) GUILayout.BeginArea(area, box); else GUILayout.BeginArea(area);
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            switch (page)
            {
                case Page.Main: MainPage(); break;
                case Page.Controls: ControlsPage(); break;
                case Page.Options: OptionsPage(); break;
                case Page.Help: HelpPage(); break;
                case Page.Credits: CreditsPage(); break;
                case Page.Update: UpdatePage(); break;
                case Page.Kamera: KameraPage(); break;
                case Page.Netz: NetPage(); break;
            }
            GUILayout.Space(16);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (haupt && page == Page.Main) Startleiste(new Rect(area.x, H - Fuss - 12, area.width, Fuss - 12));
        }
        bool dragHier;

        void Seitenleiste(Rect r)
        {
            var t = Stil(big, TextAnchor.MiddleLeft, 46, FontStyle.BoldAndItalic); GUI.Label(new Rect(r.x + 6, 22, r.width, 58), "GT RENNEN", t);
            Rund(new Rect(r.x + 8, 84, 92, 6), Accent, 3);
            float y = 112, h = 96; bool netz = net != null;
            foreach (var (seite, text, bild) in Reiter)
            {
                if (netz && (seite == Page.Main || seite == Page.Cars || seite == Page.Update)) continue;      // im Mehrspieler regelt das die Lobby
                bool an = page == seite || seite == Page.Help && page == Page.Credits; var z = new Rect(r.x, y, r.width, h - 10); y += h;
                if (an) Rund(z, Accent, 18); else if (Event.current.type == EventType.Repaint && z.Contains(Event.current.mousePosition) && Input.GetMouseButton(0)) Rund(z, new Color(1, 1, 1, 0.12f), 18);
                var f = an ? new Color(0.08f, 0.08f, 0.09f) : new Color(0.88f, 0.90f, 0.94f); Bild(new Rect(z.x + 18, z.center.y - 25, 50, 50), Symbole.Hol(bild), f);
                var st = Stil(label, TextAnchor.MiddleLeft, 30, an ? FontStyle.Bold : FontStyle.Normal); st.normal.textColor = f; GUI.Label(new Rect(z.x + 88, z.y, z.width - 90, z.height), text, st); st.normal.textColor = Color.white;
                if (seite == Page.Update && updater.Available) Rund(new Rect(z.xMax - 40, z.center.y - 10, 20, 20), new Color(0.25f, 0.85f, 0.4f), 10);
                if (Tap(z) && !an) Oeffnen(seite);
            }
            if (Pc && Knopf(new Rect(r.x, 1080 - 132, r.width, 68), "Beenden", "zu", false)) { Verlassen(); Application.Quit(); }
            GUI.Label(new Rect(r.x + 8, 1080 - 48, r.width, 30), "Version " + Application.version, tippStil);
        }

        void Oeffnen(Page p)
        {
            Verlassen();
            if (p == Page.Cars) OpenCars(); else if (p == Page.Netz && net == null) OpenNet(); else Go(p);
            if (p == Page.Update && updater.step == GameUpdater.Step.Ruhe) updater.CheckNow();
        }

        /// <summary>Beim Seitenwechsel sichern, was auf der alten Seite eingestellt wurde.</summary>
        void Verlassen() { Lernen.Sichern(); if (page == Page.Controls) { input.Save(); if (kraft) kraft.Save(); } if (page == Page.Kamera) { cam.yaw = cam.pitch = 0; cam.Save(); } PlayerPrefs.Save(); }

        /// <summary>Grosse Taste mit Symbol. haupt = gelb.</summary>
        bool Knopf(Rect r, string text, string bild, bool haupt)
        {
            bool druck = Input.GetMouseButton(0) && r.Contains(Event.current.mousePosition); Rund(r, haupt ? (druck ? new Color(1f, 0.88f, 0.5f) : Accent) : druck ? new Color(0.27f, 0.30f, 0.35f) : new Color(0.16f, 0.18f, 0.215f), 20); if (!haupt) Rund(r, Rahmen, 20, 1.5f);
            var f = haupt ? new Color(0.07f, 0.07f, 0.08f) : Color.white; var st = Stil(label, TextAnchor.MiddleLeft, haupt ? 36 : 27, haupt ? FontStyle.BoldAndItalic : FontStyle.Bold); float b = st.CalcSize(new GUIContent(text)).x, s = haupt ? 46 : 38, x = r.center.x - (b + s + 16) / 2;
            Bild(new Rect(x, r.center.y - s / 2, s, s), Symbole.Hol(bild), f); st.normal.textColor = f; GUI.Label(new Rect(x + s + 16, r.y, b + 8, r.height), text, st); st.normal.textColor = Color.white; return Tap(r);
        }

        void Startleiste(Rect r)
        {
            float k = Mathf.Min(300, r.width * 0.24f);
            if (Knopf(new Rect(r.x, r.y, k, r.height), "Weiterfahren", "rechts", false)) menuOpen = false;
            if (Knopf(new Rect(r.x + k + 14, r.y, k, r.height), "Neustart", "reset", false)) { PlaceGrid(); menuOpen = false; }
            if (ReplayDa) { if (Knopf(new Rect(r.x + 2 * k + 28, r.y, 210, r.height), "Replay", "film", false)) { ReplayStart(); return; } r.x += 224; r.width -= 224; }
            if (serienSeite)
            {
                bool ende = saison != null && saison.lauf >= SerieVon(saison.serie).rennen.Length;
                if (Knopf(new Rect(r.x + 2 * k + 28, r.y, r.width - 2 * k - 28, r.height), ende ? "NEUE SAISON" : saison != null && saison.lauf > 0 ? "NÄCHSTES RENNEN" : "SAISON STARTEN", "start", true) && saison != null) { if (ende) SaisonNeu(); else SerieStarten(); }
                return;
            }
            if (Knopf(new Rect(r.x + 2 * k + 28, r.y, r.width - 2 * k - 28, r.height), mode == 0 ? "RENNEN STARTEN" : mode == 2 ? "LOSFAHREN" : "ZEITFAHREN STARTEN", "start", true)) Starten();
        }

        /// <summary>Drei grosse Karten fuer die Spielart.</summary>
        void ModusWahl()
        {
            Kopf("SPIELART"); var r = GUILayoutUtility.GetRect(100, 124, GUILayout.ExpandWidth(true)); float b = (r.width - 12 - 42) / 4;
            for (int i = 0; i < 4; i++)
            {
                var z = new Rect(r.x + 6 + i * (b + 14), r.y, b, 118); bool an = serienSeite ? i == 3 : mode == i; Rund(z, an ? Accent : new Color(0.135f, 0.15f, 0.18f), 18); var f = an ? new Color(0.08f, 0.08f, 0.09f) : Color.white;
                Bild(new Rect(z.x + 18, z.y + 34, 50, 50), Symbole.Hol(new[] { "flagge", "reset", "drift", "leute" }[i]), f);
                var st = Stil(label, TextAnchor.MiddleLeft, 29, FontStyle.Bold); st.normal.textColor = f; GUI.Label(new Rect(z.x + 84, z.y + 22, z.width - 88, 40), new[] { "Rennen", "Zeitfahren", "Freie Fahrt", "Meisterschaft" }[i], st); st.normal.textColor = Color.white;
                st = Stil(small, TextAnchor.MiddleLeft, 20); st.normal.textColor = an ? new Color(0.15f, 0.13f, 0.08f) : Leise; GUI.Label(new Rect(z.x + 84, z.y + 60, z.width - 88, 30), new[] { "gegen die KI", "gegen die Uhr", "offene Welt", "Saison mit Punkten" }[i], st); st.normal.textColor = Color.white;
                if (Tap(z)) { if (i == 3) { serienSeite = true; serienMeldung = null; mode = 0; serieAn = Mathf.Clamp(PlayerPrefs.GetInt("gt.serieAn", 0), 0, Serien.Length - 1); } else { SerieVerlassen(); mode = i; } scroll = Vector2.zero; }
            }
        }

        // ---------- Streckenkacheln ----------
        readonly Dictionary<string, Texture2D> umriss = new Dictionary<string, Texture2D>();
        Texture2D Umriss(TrackDef d)
        {
            if (umriss.TryGetValue(d.id, out var t) && t) return t;
            const int B = 200, H = 150; var p = d.pts; int n = p.Length; Vector2 lo = Vector2.one * 1e9f, hi = -lo; foreach (var q in p) { lo = Vector2.Min(lo, new Vector2(q.x, q.z)); hi = Vector2.Max(hi, new Vector2(q.x, q.z)); }
            float s = Mathf.Min((B - 24) / (hi.x - lo.x), (H - 24) / (hi.y - lo.y)); var m = (lo + hi) / 2; var a = new byte[B * H];
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = p[(i + n - 1) % n], p1 = p[i], p2 = p[(i + 1) % n], p3 = p[(i + 2) % n]; int st = Mathf.Max(2, Mathf.CeilToInt((p2 - p1).magnitude * s * 1.2f));
                for (int k = 0; k < st; k++)
                {
                    float u = k / (float)st; var c = 0.5f * (2 * p1 + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (3 * p1 - p0 - 3 * p2 + p3) * u * u * u); float fx = (c.x - m.x) * s + B / 2f, fy = (c.z - m.y) * s + H / 2f;
                    for (int y = (int)fy - 3; y <= fy + 4; y++) for (int x = (int)fx - 3; x <= fx + 4; x++) { if (x < 0 || y < 0 || x >= B || y >= H) continue; byte w = (byte)(255 * Mathf.Clamp01(3f - new Vector2(x - fx, y - fy).magnitude)); if (w > a[y * B + x]) a[y * B + x] = w; }
                }
            }
            var px = new Color32[B * H]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, a[i]); t = new Texture2D(B, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(px); t.Apply(true, true); return umriss[d.id] = t;
        }

        int StreckenWahl(int w)
        {
            const int Reihe = 4; const float Hoch = 132;
            for (int a = 0; a < Tracks.All.Length; a += Reihe)
            {
                var r = GUILayoutUtility.GetRect(100, Hoch + 12, GUILayout.ExpandWidth(true)); float b = (r.width - 12 - 14 * (Reihe - 1)) / Reihe;
                for (int i = a; i < Mathf.Min(a + Reihe, Tracks.All.Length); i++)
                {
                    var d = Tracks.All[i]; var z = new Rect(r.x + 6 + (i - a) * (b + 14), r.y, b, Hoch); bool an = w == i; Rund(z, an ? new Color(0.21f, 0.20f, 0.15f) : new Color(0.135f, 0.15f, 0.18f), 18); if (an) Rund(z, Accent, 18, 4);
                    Bild(new Rect(z.xMax - Mathf.Min(150, b * 0.5f) - 10, z.y + 12, Mathf.Min(150, b * 0.5f), Hoch - 24), Umriss(d), an ? Accent : new Color(1, 1, 1, 0.5f));
                    GUI.Label(new Rect(z.x + 16, z.y + 14, z.width - 20, 38), d.name, Stil(label, TextAnchor.MiddleLeft, 27, FontStyle.Bold)); var st = Stil(small, TextAnchor.MiddleLeft, 21); st.normal.textColor = Leise; GUI.Label(new Rect(z.x + 16, z.y + 54, z.width, 28), d.info.Split('·')[0].Trim(), st); st.normal.textColor = Color.white;
                    if (Tap(z)) w = i;
                }
            }
            return w;
        }

        // ---------- Touch-Felder ----------
        void Controls(float W, float H)
        {
            if (!input.touchAn) { PcHinweis(W, H); return; }
            float k = input.deckkraft;
            void Pad(RaceInput.Zone z, string bild, string text, Color c)
            {
                var r = input.ZoneRect(z); if (r.width <= 0) return; bool on = input.held[(int)z]; float rad = Mathf.Min(34, r.height * 0.24f);
                if (on) { r = new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6); Rund(r, new Color(c.r, c.g, c.b, 0.35f + 0.55f * k), rad); }
                else { Rund(r, new Color(0.03f, 0.04f, 0.055f, 0.12f + 0.62f * k), rad); Rund(r, new Color(c.r, c.g, c.b, 0.25f + 0.7f * k), rad, 3); }
                var f = on ? new Color(0.06f, 0.06f, 0.07f) : new Color(1, 1, 1, 0.45f + 0.55f * k); bool gross = r.height > 145 && text != null; float s = Mathf.Min(gross ? 104 : 62, r.height * 0.56f), y = r.center.y - s / 2 - (gross ? 20 : 0);
                if (!gross && text != null) { float b = 128; Bild(new Rect(r.center.x - (s + b) / 2, y, s, s), Symbole.Hol(bild), f); Schrift(new Rect(r.center.x - (s + b) / 2 + s + 12, r.y, b, r.height), text, f, TextAnchor.MiddleLeft); return; }
                Bild(new Rect(r.center.x - s / 2, y, s, s), Symbole.Hol(bild), f); if (gross) Schrift(new Rect(r.x, y + s + 6, r.width, 36), text, f, TextAnchor.MiddleCenter);
            }
            void Schrift(Rect r, string s, Color f, TextAnchor a) { var st = Stil(padStyle, a, 27, FontStyle.BoldAndItalic); st.normal.textColor = f; GUI.Label(r, s, st); st.normal.textColor = Color.white; }
            var blau = new Color(0.45f, 0.68f, 1f); var grau = new Color(0.85f, 0.88f, 0.92f);
            Pad(RaceInput.Zone.Gas, "gas", "GAS", new Color(0.36f, 0.92f, 0.47f));
            Pad(RaceInput.Zone.Brake, "bremse", "BREMSE", new Color(1f, 0.38f, 0.32f));
            Pad(RaceInput.Zone.Drift, "drift", "DRIFT", Accent);
            Pad(RaceInput.Zone.Left, "links", null, grau); Pad(RaceInput.Zone.Right, "rechts", null, grau);
            Pad(RaceInput.Zone.ShiftUp, "plus", null, blau); Pad(RaceInput.Zone.ShiftDown, "minus", null, blau);
            Pad(RaceInput.Zone.Menu, "pause", null, grau); Pad(RaceInput.Zone.Camera, "kamera", null, grau); Pad(RaceInput.Zone.Reset, "reset", null, grau);
            if (input.ctrl == RaceInput.Ctrl.Neigen && !InstrumenteSichtbar)
            {
                // Lenkanzeige ueber dem Tacho (im Cockpit zeigt es das Lenkrad)
                var r = new Rect(W / 2 - 170, H - TachoH - 48, 340, 14); Rund(r, new Color(0, 0, 0, 0.5f), 7); float s = Mathf.Clamp(input.Steer, -1, 1);
                Rund(new Rect(W / 2 + s * 152 - 18, r.y - 5, 36, 24), Accent, 12);
            }
        }

        // ---------- Tacho ----------
        void Tacho(float W, float H, RaceCar car)
        {
            var r = new Rect(W / 2 - TachoB / 2, H - TachoH - 16, TachoB, TachoH); Feld(r, 24);
            float n = car.rpm / car.limiterRpm; const int Z = 24; float b = (r.width - 40) / Z;
            for (int i = 0; i < Z; i++)
            {
                float f = (i + 0.5f) / Z; var c = f > 0.92f ? new Color(1f, 0.25f, 0.2f) : f > 0.78f ? Accent : new Color(0.45f, 0.92f, 0.55f); if (n > 0.965f) c = new Color(0.4f, 0.68f, 1f);
                float h = Mathf.Lerp(12, 24, f); Rund(new Rect(r.x + 20 + i * b, r.y + 38 - h, b - 4, h), f < n ? c : new Color(1, 1, 1, 0.14f), 3);
            }
            GUI.Label(new Rect(r.x + 20, r.y + 40, 190, 76), $"{car.speedKmh:0}", Stil(big, TextAnchor.MiddleRight, 70, FontStyle.BoldAndItalic)); GUI.Label(new Rect(r.x + 218, r.y + 74, 70, 30), "km/h", Stil(small, TextAnchor.MiddleLeft, 22));
            var g = new Rect(r.xMax - 98, r.y + 48, 78, 74); Rund(g, new Color(1, 1, 1, 0.12f), 14); GUI.Label(g, car.gear < 0 ? "R" : car.gear == 0 ? "N" : car.gear.ToString(), Stil(big, TextAnchor.MiddleCenter, 52, FontStyle.Bold));
            float y = r.yMax - 42; Lamp(new Rect(r.x + 20, y, 74, 28), "ABS", car.abs > 0, car.absActive); Lamp(new Rect(r.x + 102, y, 74, 28), car.tc > 0 ? $"TC {car.tc}" : "TC", car.tc > 0, car.tcActive);
            GUI.Label(new Rect(g.x - 10, y, g.width + 20, 28), car.automatic ? "Automatik" : "Hand", Stil(small, TextAnchor.MiddleCenter, 18));
        }

        void Lamp(Rect r, string s, bool enabled, bool active)
        {
            Rund(r, !enabled ? new Color(0.2f, 0.2f, 0.2f, 0.6f) : active ? new Color(1f, 0.65f, 0.1f, 0.95f) : new Color(0.13f, 0.42f, 0.2f, 0.85f), 9);
            GUI.Label(r, s, Stil(small, TextAnchor.MiddleCenter, 18, FontStyle.Bold));
        }
    }
}
