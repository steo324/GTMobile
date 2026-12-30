using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Fahrzeugauswahl: links Filter (Klasse, Antrieb, Sortierung), in der Mitte Kacheln mit Vorschaubild, rechts das
    /// gewaehlte Auto drehbar in 3D mit Leistungsdaten und Lackierungen.
    /// </summary>
    public partial class RaceGame
    {
        string carId = "Porsche992";
        string pickId; int pickLivery;
        string filterClass = "", filterDrive = "";
        int sortBy;
        static readonly string[] SortNames = { "Klasse", "Leistung", "Gewicht", "Name" };
        static readonly string[] Drives = { "Front", "Heck", "Allrad" };
        readonly List<CarSpec> shown = new List<CarSpec>();
        readonly Dictionary<string, Texture2D> thumbs = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, float[]> stats = new Dictionary<string, float[]>();
        Vector2 gridScroll;
        float yaw = 215f, lastTouch;
        bool spinDrag, gridDrag;
        float gridSum;

        // Studio: eigene Kamera weit ueber der Strecke, zeichnet nur auf Anforderung in eine Textur
        GameObject studio, studioCar;
        Camera studioCam;
        RenderTexture studioRt;
        string studioKey = "";
        Coroutine thumbJob;
        int mainMask; bool mainHidden;

        static readonly Color Accent = new Color(1f, 0.78f, 0.2f), Panel = new Color(0.10f, 0.11f, 0.13f), Tile = new Color(0.16f, 0.175f, 0.20f);

        void LoadCar()
        {
            carId = CarSpecs.Get(PlayerPrefs.GetString("gt.car", "Porsche992")).id;
            livery = LiveryOf(carId); lackAn = LackVon(carId);
        }

        static int LiveryOf(string id) => Mathf.Clamp(PlayerPrefs.GetInt("gt.livery" + (id == "Porsche992" ? "" : "." + id), 0), 0, Sponsoren.Gesamt - 1);

        void SaveCar()
        {
            PlayerPrefs.SetString("gt.car", carId);
            PlayerPrefs.SetInt("gt.livery" + (carId == "Porsche992" ? "" : "." + carId), livery); PlayerPrefs.SetString("gt.lack." + carId, lackAn.ToString());
            PlayerPrefs.Save();
        }

        void OpenCars()
        {
            pickId = carId; pickLivery = livery; pickLack = lackAn; lackOffen = false;
            filterClass = filterDrive = ""; gridScroll = Vector2.zero;
            Go(Page.Cars);
        }

        // ---------- Studio ----------
        void BuildStudio()
        {
            studio = new GameObject("Studio");
            studio.transform.position = new Vector3(0, 1500f, 0);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(studio.transform, false);
            disc.transform.localPosition = new Vector3(0, -0.19f, 0);
            disc.transform.localScale = new Vector3(7.4f, 0.1f, 7.4f);
            disc.GetComponent<Renderer>().sharedMaterial = Mats.Paint(new Color(0.16f, 0.17f, 0.19f), 0.55f);
            var cg = new GameObject("Studiokamera");
            cg.transform.SetParent(studio.transform, false);
            studioCam = cg.AddComponent<Camera>();
            studioCam.enabled = false;
            studioCam.clearFlags = CameraClearFlags.SolidColor;
            studioCam.backgroundColor = new Color(0.075f, 0.082f, 0.10f);
            studioCam.nearClipPlane = 0.3f; studioCam.farClipPlane = 40f;
            studioCam.fieldOfView = 30f;
            studio.SetActive(false);
        }

        void ShowInStudio(string id, int liv, Lackwahl lack = default)
        {
            string key = id + "/" + liv;
            if (studioKey == key && studioCar) { if (!studioLack.Gleich(lack)) { lack.Auf(studioCar.GetComponent<CarModel>()); studioLack = lack; } return; }
            if (studioCar) DestroyImmediate(studioCar);
            studioCar = CarSpawner.BuildVisual(id, liv, studio.transform, lack);
            studioKey = key; studioLack = lack;
        }

        void RenderStudio(RenderTexture rt, float angle)
        {
            studio.SetActive(true);
            var dir = Quaternion.Euler(-11f, angle, 0) * Vector3.forward;
            float dist = 7.5f * Mathf.Max(1f, 1.62f / ((float)rt.width / rt.height));
            studioCam.transform.localPosition = new Vector3(0, 0.45f, 0) + dir * dist;
            studioCam.transform.localRotation = Quaternion.LookRotation(-dir);
            studioCam.targetTexture = rt;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            studioCam.Render();
            RenderSettings.fog = fog;
            studio.SetActive(false);
        }

        void MakeThumb(string id, int liv, Lackwahl lack)
        {
            var rt = RenderTexture.GetTemporary(480, 296, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            ShowInStudio(id, liv, lack);
            RenderStudio(rt, 215f - 180f);
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            if (!thumbs.TryGetValue(id, out var t) || !t) thumbs[id] = t = new Texture2D(480, 296, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 480, 296), 0, 0); t.Apply();
            RenderTexture.active = old;
            studioCam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
        }

        IEnumerator MakeThumbs()
        {
            umwelt.StudioSofort();   // sonst entsteht die erste Kachel noch im Licht der Strecke (nachts dunkel)
            foreach (var s in CarSpecs.All)
                if (!thumbs.ContainsKey(s.id)) { MakeThumb(s.id, LiveryOf(s.id), LackVon(s.id)); yield return null; }
            thumbJob = null;
        }

        /// <summary>Jeden Frame: Vorschau drehen, solange die Auswahl offen ist; sonst Studio abbauen.</summary>
        void UpdateStudio()
        {
            bool open = menuOpen && page == Page.Cars;
            var main = cam.GetComponent<Camera>();
            if (!open)
            {
                if (mainHidden) { main.cullingMask = mainMask; mainHidden = false; }
                if (studioCar) { DestroyImmediate(studioCar); studioKey = ""; }
                if (studioRt) { studioRt.Release(); Destroy(studioRt); studioRt = null; }
                return;
            }
            if (!mainHidden) { mainMask = main.cullingMask; main.cullingMask = 0; mainHidden = true; }   // Strecke dahinter nicht zeichnen
            if (!studio) BuildStudio();
            if (thumbJob == null && thumbs.Count < CarSpecs.All.Length) thumbJob = StartCoroutine(MakeThumbs());
            if (thumbJob != null) return;   // erst die Kacheln, dann die grosse Vorschau
            if (!studioRt) studioRt = new RenderTexture(1120, 690, 24) { antiAliasing = 4 };
            if (Time.unscaledTime - lastTouch > 2f) yaw += Time.unscaledDeltaTime * 14f;
            ShowInStudio(pickId, pickLivery, pickLack);
            RenderStudio(studioRt, yaw - 180f);
        }

        float[] StatsOf(CarSpec s)
        {
            if (!stats.TryGetValue(s.id, out var v))
                stats[s.id] = v = new[] { s.Ps, s.mass, s.VMax * 3.6f, s.t100, s.LatG };
            return v;
        }

        // ---------- Oberflaeche ----------
        GUIStyle cTitle, cName, cSub, cHead, cBtn, cTag, cWrap;
        void CarStyles()
        {
            if (cTitle != null) return;
            GUIStyle S(int size, FontStyle f, Color c, TextAnchor a = TextAnchor.MiddleLeft)
            {
                var s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = f, alignment = a, clipping = TextClipping.Clip, wordWrap = false };
                s.normal.textColor = c; return s;
            }
            var grey = new Color(0.86f, 0.88f, 0.92f);
            cTitle = S(38, FontStyle.Bold, Color.white);
            cName = S(25, FontStyle.Bold, Color.white);
            cSub = S(20, FontStyle.Normal, grey);
            cHead = S(19, FontStyle.Bold, grey);
            cBtn = S(24, FontStyle.Bold, Color.white);
            cTag = S(17, FontStyle.Bold, Color.black, TextAnchor.MiddleCenter);
            cWrap = S(21, FontStyle.Normal, new Color(0.80f, 0.82f, 0.86f), TextAnchor.UpperLeft); cWrap.wordWrap = true;
        }

        bool Tap(Rect r) => GUI.Button(r, GUIContent.none, GUIStyle.none);

        bool FilterRow(Rect r, string text, int count, bool on, Color dot)
        {
            Rund(r, on ? new Color(0.21f, 0.20f, 0.15f) : new Color(0.13f, 0.14f, 0.165f), 14); if (on) Rund(r, Accent, 14, 3);
            Rund(new Rect(r.x + 14, r.center.y - 7, 14, 14), dot, 7);
            GUI.Label(new Rect(r.x + 40, r.y, r.width - 70, r.height), text, cBtn);
            if (count >= 0) GUI.Label(new Rect(r.xMax - 50, r.y, 40, r.height), count.ToString(), new GUIStyle(cSub) { alignment = TextAnchor.MiddleRight });
            return Tap(r);
        }

        void Filter()
        {
            shown.Clear();
            foreach (var s in CarSpecs.All)
                if ((filterClass == "" || s.cls == filterClass) && (filterDrive == "" || s.DriveName == filterDrive)) shown.Add(s);
            if (sortBy == 1) shown.Sort((a, b) => b.kw.CompareTo(a.kw));
            if (sortBy == 2) shown.Sort((a, b) => a.mass.CompareTo(b.mass));
            if (sortBy == 3) shown.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        void CarsPage(float W, float H)
        {
            CarStyles();
            if (lackOffen) { LackSeite(W, H); return; }
            Filter();
            Fill(new Rect(0, 0, W, H), new Color(0.055f, 0.06f, 0.075f));
            float x0 = safeL + 24, x1 = W - safeR - 24;
            // Kopfzeile
            Fill(new Rect(0, 0, W, 92), Panel);

            GUI.Label(new Rect(x0, 0, 700, 90), "FAHRZEUGAUSWAHL", cTitle);
            GUI.Label(new Rect(x0 + 440, 4, 400, 90), $"{shown.Count} von {CarSpecs.All.Length} Fahrzeugen", cSub);
            if (GUI.Button(new Rect(x1 - 220, 8, 220, 74), "✕  Zurück", new GUIStyle(btn) { fixedHeight = 74, fontSize = 26, margin = new RectOffset() })) { Go(Page.Main); return; }
            Rund(new Rect(x0, 78, 92, 6), Accent, 3);

            float top = 112, leftW = 300, rightW = Mathf.Clamp((x1 - x0) * 0.32f, 560, 720);
            FilterPanel(new Rect(x0, top, leftW, H - top - 20));
            var grid = new Rect(x0 + leftW + 20, top, x1 - x0 - leftW - rightW - 40, H - top - 20);
            TileGrid(grid);
            Details(new Rect(x1 - rightW, top, rightW, H - top - 20));
        }

        void FilterPanel(Rect r)
        {
            float y = r.y;
            GUI.Label(new Rect(r.x, y, r.width, 28), "KLASSE", cHead); y += 32;
            float zh = Mathf.Clamp((r.height - 32 - 12 - 32 - 74 - 32 - 58) / (CarSpecs.Classes.Length + 1) - 4, 36, 58);      // alle Klassen sollen ohne Rollen auf den Schirm
            if (FilterRow(new Rect(r.x, y, r.width, zh), "Alle", CarSpecs.All.Length, filterClass == "", Color.gray)) { filterClass = ""; gridScroll = Vector2.zero; }
            y += zh + 4;
            foreach (var c in CarSpecs.Classes)
            {
                if (FilterRow(new Rect(r.x, y, r.width, zh), c.name, CarSpecs.InClass(c.id).Count, filterClass == c.id, c.color))
                { filterClass = filterClass == c.id ? "" : c.id; gridScroll = Vector2.zero; }
                y += zh + 4;
            }
            y += 12;
            GUI.Label(new Rect(r.x, y, r.width, 28), "ANTRIEB", cHead); y += 32;
            float w = (r.width - 12) / 3f;
            for (int i = 0; i < 3; i++)
            {
                var b = new Rect(r.x + i * (w + 6), y, w, 58);
                bool on = filterDrive == Drives[i];
                Rund(b, on ? Accent : new Color(0.13f, 0.14f, 0.165f), 14);
                var st = new GUIStyle(cBtn) { alignment = TextAnchor.MiddleCenter, fontSize = 22 };
                if (on) st.normal.textColor = Color.black;
                GUI.Label(b, Drives[i], st);
                if (Tap(b)) { filterDrive = on ? "" : Drives[i]; gridScroll = Vector2.zero; }
            }
            y += 74;
            GUI.Label(new Rect(r.x, y, r.width, 28), "SORTIEREN NACH", cHead); y += 32;
            if (FilterRow(new Rect(r.x, y, r.width, 58), SortNames[sortBy] + "  »", -1, false, Accent)) sortBy = (sortBy + 1) % SortNames.Length;
            y += 74;
            if (y + 58 <= r.yMax && shown.Count > 0 && FilterRow(new Rect(r.x, y, r.width, 58), "Zufälliges Auto", -1, false, Accent)) Pick(shown[Random.Range(0, shown.Count)]);
        }

        void Pick(CarSpec s) { pickId = s.id; pickLivery = s.id == carId ? livery : LiveryOf(s.id); pickLack = s.id == carId ? lackAn : LackVon(s.id); yaw = 215f; lastTouch = Time.unscaledTime; }

        void TileGrid(Rect r)
        {
            int cols = Mathf.Max(2, Mathf.FloorToInt((r.width + 14) / 300f));
            const float gap = 14;
            float tw = (r.width - gap * (cols - 1)) / cols, ih = tw * 0.617f, th = ih + 74;
            int rows = (shown.Count + cols - 1) / cols;
            float max = Mathf.Max(0, rows * (th + gap) - gap - r.height);
            // mit dem Finger oder Mausrad blaettern; nach dem Ziehen kein Antippen
            var ev = Event.current;
            bool inside = r.Contains(ev.mousePosition);
            if (ev.type == EventType.MouseDown) { gridDrag = false; gridSum = 0; }
            if (ev.type == EventType.MouseDrag && inside && !spinDrag)
            {
                gridSum += Mathf.Abs(ev.delta.y);
                if (!gridDrag && gridSum > 18f) { gridDrag = true; GUIUtility.hotControl = 0; }
                if (gridDrag) { gridScroll.y -= ev.delta.y; ev.Use(); }
            }
            if (ev.type == EventType.MouseUp && gridDrag) { gridDrag = false; ev.Use(); }
            if (ev.type == EventType.ScrollWheel && inside) { gridScroll.y += ev.delta.y * 30f; ev.Use(); }
            gridScroll.y = Mathf.Clamp(gridScroll.y, 0, max);

            GUI.BeginGroup(r);
            for (int i = 0; i < shown.Count; i++)
            {
                var s = shown[i];
                var c = CarSpecs.Class(s.cls);
                var t = new Rect(i % cols * (tw + gap), i / cols * (th + gap) - gridScroll.y, tw, th);
                if (t.yMax < 0 || t.y > r.height) continue;
                bool on = s.id == pickId;
                var inner = t; Rund(inner, Tile, 16);
                var img = new Rect(inner.x, inner.y, inner.width, inner.height - 70);
                if (thumbs.TryGetValue(s.id, out var tex) && tex) { if (ev.type == EventType.Repaint) GUI.DrawTexture(img, tex, ScaleMode.ScaleAndCrop, true, 0, Color.white, Vector4.zero, new Vector4(16, 16, 0, 0)); }
                else GUI.Label(img, "…", new GUIStyle(cTitle) { alignment = TextAnchor.MiddleCenter });
                Fill(new Rect(inner.x, img.yMax, inner.width, 4), c.color);
                float tagW = cTag.CalcSize(new GUIContent(c.name)).x + 18;
                if (on) Rund(t, Accent, 16, 4);
                Rund(new Rect(inner.x + 8, inner.y + 8, tagW, 28), c.color, 9);
                GUI.Label(new Rect(inner.x + 8, inner.y + 8, tagW, 28), c.name, cTag);
                if (s.id == carId)
                {
                    Rund(new Rect(inner.xMax - 86, inner.y + 8, 78, 28), Color.white, 9);
                    GUI.Label(new Rect(inner.xMax - 86, inner.y + 8, 78, 28), "AKTIV", cTag);
                }
                GUI.Label(new Rect(inner.x + 12, img.yMax + 6, inner.width - 16, 32), s.name, cName);
                GUI.Label(new Rect(inner.x + 12, img.yMax + 37, inner.width - 16, 28), $"{s.Ps} PS · {s.mass:0} kg · {s.DriveName}", cSub);
                if (Tap(t)) Pick(s);
            }
            if (shown.Count == 0) GUI.Label(new Rect(0, 60, r.width, 60), "Kein Auto passt zu diesen Filtern.", new GUIStyle(cName) { alignment = TextAnchor.MiddleCenter });
            GUI.EndGroup();
            if (max > 0)
            {
                float bh = r.height * r.height / (r.height + max);
                Fill(new Rect(r.xMax + 6, r.y + (r.height - bh) * gridScroll.y / max, 6, bh), new Color(1, 1, 1, 0.3f));
            }
        }

        void Details(Rect r)
        {
            var s = CarSpecs.Get(pickId);
            var c = CarSpecs.Class(s.cls);
            Rund(r, Panel, 18);
            // drehbare Vorschau
            var pv = new Rect(r.x, r.y, r.width, Mathf.Min(r.width * 0.616f, 380));
            if (studioRt) { if (Event.current.type == EventType.Repaint) GUI.DrawTexture(pv, studioRt, ScaleMode.ScaleAndCrop, false, 0, Color.white, Vector4.zero, new Vector4(18, 18, 0, 0)); }
            else Fill(pv, new Color(0.075f, 0.082f, 0.10f));
            var lk = new Rect(pv.xMax - 262, pv.y + 14, 248, 60);
            Rund(lk, pickLack.Leer ? new Color(0.16f, 0.175f, 0.20f, 0.92f) : Accent, 16); if (pickLack.Leer) Rund(lk, Accent, 16, 3);
            var ls = new GUIStyle(cBtn) { alignment = TextAnchor.MiddleCenter }; if (!pickLack.Leer) ls.normal.textColor = Color.black; GUI.Label(lk, "Lack anpassen", ls);
            if (Tap(lk)) { lackOffen = true; lackZug = 0; perlTab = false; lastTouch = Time.unscaledTime; }
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && pv.Contains(ev.mousePosition)) { spinDrag = true; ev.Use(); }
            if (ev.type == EventType.MouseDrag && spinDrag) { yaw += ev.delta.x * 0.4f; lastTouch = Time.unscaledTime; ev.Use(); }
            if (ev.rawType == EventType.MouseUp) spinDrag = false;
            GUI.Label(new Rect(pv.x + 14, pv.yMax - 32, 400, 28), "ziehen zum Drehen", new GUIStyle(cSub) { fontSize = 17 });

            float x = r.x + 22, w = r.width - 44, y = pv.yMax + 10;
            GUI.Label(new Rect(x, y, w, 44), s.name, new GUIStyle(cTitle) { fontSize = 34 });
            float tagW = cTag.CalcSize(new GUIContent(c.name)).x + 22;
            Rund(new Rect(r.xMax - 22 - tagW, y + 8, tagW, 30), c.color, 9);
            GUI.Label(new Rect(r.xMax - 22 - tagW, y + 8, tagW, 30), c.name, cTag);
            y += 46;
            float ih = cWrap.CalcHeight(new GUIContent(s.info), w);
            GUI.Label(new Rect(x, y, w, ih), s.info, cWrap); y += ih + 8;

            var v = StatsOf(s);
            void Row(string n, string val, float f)
            {
                GUI.Label(new Rect(x, y, 200, 32), n, cSub);
                Bar(new Rect(x + 190, y + 11, w - 190 - 130, 10), f, c.color);
                GUI.Label(new Rect(x + w - 120, y, 120, 32), val, new GUIStyle(cName) { fontSize = 21, alignment = TextAnchor.MiddleRight });
                y += 33;
            }
            Row("Leistung", $"{v[0]:0} PS", v[0] / 820f);
            Row("Gewicht", $"{v[1]:0} kg", v[1] / 1750f);
            Row("Spitze", $"{v[2]:0} km/h", v[2] / 360f);
            Row("0–100 km/h", $"{v[3]:0.0} s", 2.2f / v[3]);
            Row("Kurvengrip", $"{v[4]:0.0} g", v[4] / 3.2f);
            GUI.Label(new Rect(x, y, w, 32), $"{s.DriveName}antrieb · {s.gears} Gänge · {(s.strom ? "Elektromotor" : s.cyl + " Zylinder")} · bis {s.limiter:0} U/min", cSub); y += 38;

            // Lackierungen
            float sw = (w - 11 * 6) / 12f, sh = 46;
            for (int i = 0; i < 12; i++)
            {
                var q = new Rect(x + i * (sw + 6), y, sw, sh);
                Rund(q, CarSpawner.LiveryColor(s.id, i), 10); if (i == pickLivery) Rund(new Rect(q.x - 4, q.y - 4, q.width + 8, q.height + 8), Color.white, 13, 3);
                if (Tap(q)) { pickLivery = i; pickLack.eigen = false; lastTouch = Time.unscaledTime; }
            }
            y += sh + 12;
            // Sponsoren-Lackierungen: Kachel in den drei Farben, darunter der Name der gewaehlten
            int ns = Sponsoren.Alle.Length; sw = (w - (ns - 1) * 6) / ns;
            for (int i = 0; i < ns; i++)
            {
                var q = new Rect(x + i * (sw + 6), y, sw, sh); var d = Sponsoren.Alle[i]; int l = Sponsoren.Erste + i;
                if (l == pickLivery) Fill(new Rect(q.x - 4, q.y - 4, q.width + 8, q.height + 8), Color.white);
                Fill(q, d.a); Fill(new Rect(q.x, q.y + sh * 0.55f, sw, sh * 0.45f), d.b); Fill(new Rect(q.x, q.y + sh * 0.45f, sw, sh * 0.12f), d.c);
                if (Tap(q)) { pickLivery = l; pickLack.eigen = false; lastTouch = Time.unscaledTime; }
            }
            GUI.Label(new Rect(pv.xMax - 330, pv.yMax - 32, 316, 28), Sponsoren.Von(pickLivery)?.name ?? "", new GUIStyle(cSub) { fontSize = 19, alignment = TextAnchor.MiddleRight });

            var go = new Rect(x, r.yMax - 90, w, 74);
            bool same = pickId == carId && pickLivery == livery && pickLack.Gleich(lackAn);
            Rund(go, same ? new Color(0.45f, 0.40f, 0.25f) : Accent, 18);
            var gs = new GUIStyle(cTitle) { fontSize = 30, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter }; gs.normal.textColor = Color.black;
            GUI.Label(go, same ? "DIESES AUTO FÄHRST DU" : "AUSWÄHLEN", gs);
            if (Tap(go)) TakeCar();
        }

        void TakeCar()
        {
            if (pickId != carId || pickLivery != livery || !pickLack.Gleich(lackAn))
            {
                bool other = pickId != carId;
                if ((pickLivery != LiveryOf(pickId) || !pickLack.Gleich(LackVon(pickId))) && studio) MakeThumb(pickId, pickLivery, pickLack);
                carId = pickId; livery = pickLivery; lackAn = pickLack;
                SaveCar();
                mapMin = mapMax = Vector2.zero;
                BuildSession();   // neues Auto sofort auf die Strecke stellen
                if (other) Msg($"{CarSpecs.Get(carId).name} – {CarSpecs.Class(CarSpecs.Get(carId).cls).name}", 3f);
            }
            Go(Page.Main);
        }

        /// <summary>Kachel mit dem aktuellen Auto im Hauptmenue.</summary>
        void CarBanner()
        {
            CarStyles();
            var s = CarSpecs.Get(carId);
            var c = CarSpecs.Class(s.cls);
            Kopf("AUTO");
            var r = GUILayoutUtility.GetRect(100, 112, GUILayout.ExpandWidth(true));
            r = new Rect(r.x + 6, r.y, r.width - 12, 108);
            Rund(r, Tile, 18);
            if (thumbs.TryGetValue(carId, out var t) && t) { if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(r.x, r.y, 183, r.height), t, ScaleMode.ScaleAndCrop, true, 0, Color.white, Vector4.zero, new Vector4(18, 0, 0, 18)); }
            else Fill(new Rect(r.x + 30, r.y + 24, 130, 60), CarSpawner.LiveryColor(carId, livery));
            GUI.Label(new Rect(r.x + 206, r.y + 14, r.width - 520, 42), s.name, new GUIStyle(cTitle) { fontSize = 32 });
            GUI.Label(new Rect(r.x + 206, r.y + 58, r.width - 520, 32), $"{c.name} · {s.Ps} PS · {s.DriveName}antrieb", cSub);
            Rund(new Rect(r.x + 206, r.y + 95, 60, 5), c.color, 2);
            Rund(new Rect(r.xMax - 300, r.y + 16, 284, 76), Accent, 18);
            var bs = new GUIStyle(cBtn) { alignment = TextAnchor.MiddleCenter, fontSize = 26 }; bs.normal.textColor = Color.black;
            GUI.Label(new Rect(r.xMax - 300, r.y + 16, 284, 76), "Auto wechseln", bs);
            if (Tap(r)) OpenCars();
        }

        // ---------- Pruefbilder ----------
        /// <summary>-part lack [-car id]: alle Sponsoren-Lackierungen von zwei Seiten, dann jedes Auto mit einer davon (shots/lack_*.png).</summary>
        IEnumerator LackBilder(string nur, System.Action<bool> done)
        {
            string dir = System.IO.Path.Combine(Application.dataPath, "..", "shots"); System.IO.Directory.CreateDirectory(dir);
            if (!studio) BuildStudio(); umwelt.StudioSofort();
            var rt = new RenderTexture(560, 345, 24) { antiAliasing = 4 }; bool ok = true;
            void Tafel(string name, List<(string id, int liv, float w)> l, int sp)
            {
                int ze = (l.Count + sp - 1) / sp; var t = new Texture2D(560 * sp, 345 * ze, TextureFormat.RGB24, false);
                for (int i = 0; i < l.Count; i++)
                {
                    ShowInStudio(l[i].id, l[i].liv);
                    bool da = false; foreach (var r in studioCar.GetComponentsInChildren<Renderer>()) foreach (var m in r.sharedMaterials) da |= m && m.IsKeywordEnabled("SPONSOR") && m.GetTexture("_Aufkleber");
                    if (!da) { ok = false; Debug.LogError($"Lack: {l[i].id}/{l[i].liv} ohne Sponsoren-Lack"); }
                    RenderStudio(rt, l[i].w); RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 560, 345), 560 * (i % sp), 345 * (ze - 1 - i / sp)); RenderTexture.active = null;
                }
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name), t.EncodeToPNG()); Destroy(t);
            }
            var a = new List<(string, int, float)>();
            for (int i = 0; i < Sponsoren.Alle.Length; i++) { a.Add((nur, Sponsoren.Erste + i, 35f)); a.Add((nur, Sponsoren.Erste + i, 215f)); }
            Tafel($"lack_{nur}.png", a, 4); yield return null;
            a.Clear(); int k = 0;
            foreach (var s in CarSpecs.All) { a.Add((s.id, Sponsoren.Erste + k % 10, 35f)); a.Add((s.id, Sponsoren.Erste + k % 10, 160f)); k++; }
            Tafel("lack_autos.png", a, 6); yield return null;
            if (!LackartenBild(nur, dir, rt)) ok = false; yield return null;
            studioCam.targetTexture = null; rt.Release(); if (studioCar) DestroyImmediate(studioCar); studioKey = "";
            done(ok);
        }

        IEnumerator CarShots(string dir)
        {
            menuOpen = true;
            OpenCars();
            while (thumbs.Count < CarSpecs.All.Length || thumbJob != null) yield return null;
            int k = 0;
            foreach (var f in new[] { "", "", "strasse", "super", "formel" })
            {
                filterClass = f; Filter(); if (k == 0) yield return LackSeitenBild(dir);
                if (k > 0) Pick(shown[0]);
                gridScroll.y = k == 1 ? 9999 : 0;
                for (int i = 0; i < 6; i++) yield return null;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"autos_{k++}.png")); yield return null;
            }
            Go(Page.Main);
            for (int i = 0; i < 4; i++) yield return null;
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "menu_auto.png")); yield return null;
            menuOpen = false;
            string old = carId; lackAn = Lackwahl.Lies(Arg(System.Environment.GetCommandLineArgs(), "-lack"));      // -lack <22 Zeichen>: mit diesem Lack auf die Strecke
            mode = 0; opponents = 5;
            string nur = Arg(System.Environment.GetCommandLineArgs(), "-car");
            foreach (var s in CarSpecs.All)
            {
                if (nur != null && s.id != nur) continue;      // -screenshots -menuonly -car <id>: nur dieses Auto
                carId = s.id; livery = 0;
                BuildSession();
                foreach (var m in new[] { CarCamera.Mode.Verfolger, CarCamera.Mode.Motorhaube, CarCamera.Mode.Cockpit })
                {
                    cam.mode = m; cam.Snap();
                    for (int i = 0; i < 12; i++) yield return null;
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"auto_{s.id}_{m}.png")); yield return null;
                }
            }
            cam.mode = CarCamera.Mode.Verfolger;
            carId = old;
        }
    }
}
