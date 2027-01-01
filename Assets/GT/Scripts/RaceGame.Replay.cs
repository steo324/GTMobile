using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Replay fuer jede Fahrt: 20-mal je Sekunde werden Lage, Tempo und Bedienung aller Autos gemerkt, dazu jeder Treffer. Beim Ansehen fahren dieselben Autos
    /// die Aufzeichnung nach (Tempo statt Kraefte), mit Streckenkameras oder den ueblichen Ansichten. Danach geht die Fahrt genau da weiter, wo sie stand.
    /// </summary>
    public partial class RaceGame
    {
        struct RPunkt { public float3 p; public half3 v; public half lenk; public short4 q; public ushort rpm; public byte gas, bremse, slip; public sbyte gang, blink; }
        struct short4 { public short x, y, z, w; public short4(Quaternion q) { x = (short)(q.x * 32767); y = (short)(q.y * 32767); z = (short)(q.z * 32767); w = (short)(q.w * 32767); } public Quaternion Q => new Quaternion(x / 32767f, y / 32767f, z / 32767f, w / 32767f).normalized; }
        class RBlock { public float[] t = new float[RLen]; public RPunkt[] p; public int n; }
        struct REreignis { public float t; public ushort auto; public byte art; public Vector3 p, n; public float dv; public bool breit; public uint weg; }   // art 0 Treffer, 1 Verluste, 2 repariert
        const int RLen = 200; const float RTakt = 0.05f; const int RSpeicher = 40 << 20;

        readonly List<RBlock> rBloecke = new List<RBlock>(); readonly List<REreignis> rEreignisse = new List<REreignis>(); readonly List<Racer> rAutos = new List<Racer>(); readonly List<uint> rWeg = new List<uint>(); readonly List<byte> rHeil = new List<byte>();
        float rZeit, rNaechst; bool rAn, rStill; public bool replayAn = true;

        void ReplayLeeren()
        {
            if (replay != null) ReplayEnde(false); foreach (var r in rAutos) if (r.car && r.car.damage) r.car.damage.OnTreffer = null;
            rBloecke.Clear(); rEreignisse.Clear(); rAutos.Clear(); rWeg.Clear(); rHeil.Clear(); rZeit = rNaechst = 0; rAn = false;
        }
        void ReplayBeginnen()
        {
            ReplayLeeren(); rAn = true; foreach (var r in racers) { int k = rAutos.Count; rAutos.Add(r); var d = r.car.damage; rWeg.Add(0); rHeil.Add(d ? d.repairs : (byte)0); if (d) d.OnTreffer = (p, n, dv, b) => { if (replay == null && rAn && !rStill) rEreignisse.Add(new REreignis { t = rZeit, auto = (ushort)k, p = p, n = n, dv = dv, breit = b }); }; }
        }
        bool ReplayDa => rBloecke.Count > 0 && REnde - RStart > 2f && (!netRace || racers.TrueForAll(r => r.finished || r.Aus));
        float RStart => rBloecke[0].t[0]; float REnde { get { var b = rBloecke[rBloecke.Count - 1]; return b.t[b.n - 1]; } }

        void FixedUpdate()
        {
            if (replay != null) { replay.zeit = Mathf.Min(REnde, replay.zeit + Time.fixedDeltaTime); return; }
            if (track == null || me == null || state == State.None || !replayAn) return; if (state == State.Countdown && lightsTimer < goTime - 3) return;
            if (!rAn) ReplayBeginnen(); rZeit += Time.fixedDeltaTime; if (rZeit < rNaechst) return; rNaechst = rZeit + RTakt - Time.fixedDeltaTime * 0.5f;
            int n = rAutos.Count; var b = rBloecke.Count > 0 ? rBloecke[rBloecke.Count - 1] : null;
            if (b == null || b.n == RLen)
            {
                // Speichergrenze: die aeltesten zehn Sekunden fallen heraus
                if ((rBloecke.Count + 1) * RLen * n * 40 > RSpeicher) { b = rBloecke[0]; rBloecke.RemoveAt(0); b.n = 0; } else b = new RBlock { p = new RPunkt[RLen * n] }; rBloecke.Add(b);
            }
            int o = b.n * n; b.t[b.n++] = rZeit;
            for (int i = 0; i < n; i++)
            {
                var c = rAutos[i].car; if (!c) continue; var rb = c.rb;
                b.p[o + i] = new RPunkt { p = rb.position, q = new short4(rb.rotation), v = new half3((float3)rb.linearVelocity), lenk = (half)c.steerAngle, rpm = (ushort)Mathf.Clamp(c.rpm, 0, 65000), gas = (byte)(Mathf.Clamp01(c.throttleIn) * 255), bremse = (byte)(Mathf.Clamp01(c.brakeIn) * 255), slip = (byte)Mathf.Clamp(c.avgSlip * 50, 0, 255), gang = (sbyte)c.gear, blink = (sbyte)c.blinkt };
                var d = c.damage; if (!d) continue; if (d.repairs != rHeil[i]) { rHeil[i] = d.repairs; rWeg[i] = 0; rEreignisse.Add(new REreignis { t = rZeit, auto = (ushort)i, art = 2 }); }
                uint w = d.LostMask; if (w != rWeg[i]) { rWeg[i] = w; rEreignisse.Add(new REreignis { t = rZeit, auto = (ushort)i, art = 1, weg = w }); }
            }
        }

        // ---------------- Ansehen ----------------
        class Merker { public Vector3 p, v, w; public Quaternion q; public float rpm, gas, bremse, lenk; public int gang, blink; public bool remote; public CarDamage.Stand schaden; }
        class Ansicht
        {
            public float zeit, tempo = 1, stand, begonnen, fest, hudZeit; public bool pause, zieht, tv = true, ausMenue; public int auto, ereignis; public Merker[] alt; public bool[] angefasst; public CarCamera.Mode kamAlt; public RaceCar kamAuto; public int tvNr = -1; public Vector3 tvOrt, blick; public float tvFov = 40;
        }
        Ansicht replay; static readonly float[] RTempi = { 0.25f, 0.5f, 1, 2, 4 };

        public void ReplayStart()
        {
            if (!ReplayDa || replay != null) return;
            var a = replay = new Ansicht { ausMenue = menuOpen, begonnen = Time.time, fest = Time.fixedDeltaTime, kamAlt = cam.mode, kamAuto = cam.car, alt = new Merker[rAutos.Count], angefasst = new bool[rAutos.Count], auto = Mathf.Max(0, rAutos.IndexOf(me)), hudZeit = Time.unscaledTime };
            menuOpen = false; input.lookBlock = Rect.zero; if (netRace || net != null) { mine.Clear(); foreach (var r in racers) if (!r.remote) mine.Add(Snapshot(r)); }
            for (int i = 0; i < rAutos.Count; i++)
            {
                var c = rAutos[i].car; if (!c) continue; var rb = c.rb; var d = c.damage;
                a.alt[i] = new Merker { p = rb.position, q = rb.rotation, v = rb.linearVelocity, w = rb.angularVelocity, rpm = c.rpm, gas = c.throttleIn, bremse = c.brakeIn, lenk = c.steerAngle, gang = c.gear, blink = c.blinkt, remote = d && d.remote, schaden = d ? d.Merken() : null };
                int k = i; c.abspiel = (x, dt) => ReplaySchritt(k, x, dt); rb.useGravity = false; rb.detectCollisions = false; if (rAutos[i].ai) rAutos[i].ai.enabled = false; if (d) d.remote = true;
            }
            Springen(RStart); cam.car = rAutos[a.auto].car; cam.Snap(); ReplayKamera();
        }

        /// <summary>zurueck: Autos wieder dahin stellen, wo die Fahrt unterbrochen wurde.</summary>
        void ReplayEnde(bool zurueck = true)
        {
            var a = replay; if (a == null) return; replay = null; Time.fixedDeltaTime = a.fest; Time.timeScale = 1; float dz = Time.time - a.begonnen;
            for (int i = 0; i < rAutos.Count; i++)
            {
                var c = rAutos[i].car; var m = a.alt[i]; if (!c || m == null) continue; var rb = c.rb; var d = c.damage; c.abspiel = null; rb.detectCollisions = true; rb.useGravity = true; if (rAutos[i].ai) rAutos[i].ai.enabled = true;
                if (zurueck)
                {
                    c.transform.SetPositionAndRotation(m.p, m.q); rb.position = m.p; rb.rotation = m.q; rb.linearVelocity = m.v; rb.angularVelocity = m.w; c.rpm = m.rpm; c.gear = m.gang; c.throttleIn = m.gas; c.brakeIn = m.bremse; c.steerAngle = m.lenk; c.blinkt = m.blink; foreach (var w in c.wheels) w.omega = Vector3.Dot(m.v, m.q * Vector3.forward) / c.wheelRadius;
                    if (d && a.angefasst[i]) { rStill = true; SchadenBis(i, float.MaxValue); rStill = false; d.Zurueck(m.schaden); }
                }
                if (d) d.remote = m.remote;
            }
            Physics.SyncTransforms(); cam.enabled = true; cam.mode = a.kamAlt; if (a.kamAuto) cam.car = a.kamAuto; cam.Snap(); if (!zurueck) return;
            // die Uhren standen, waehrend zugesehen wurde
            raceStart += dz; foreach (var r in racers) { r.lapStart += dz; if (r.cp.Count > 0) foreach (int k in new List<int>(r.cp.Keys)) r.cp[k] += dz; } vorher.Clear(); lauf.popZeit = 0; if (me.car.damage) me.car.damage.kontaktAuto = me.car.damage.kontaktWand = 0;
            menuOpen = a.ausMenue; if (menuOpen) Go(Page.Main);
        }

        bool RSuche(float t, out RBlock a, out int ia, out RBlock b, out int ib, out float u)
        {
            int lo = 0, hi = rBloecke.Count - 1; while (lo < hi) { int m = (lo + hi + 1) / 2; if (rBloecke[m].t[0] <= t) lo = m; else hi = m - 1; }
            a = b = rBloecke[lo]; int l = 0, h = a.n - 1; while (l < h) { int m = (l + h + 1) / 2; if (a.t[m] <= t) l = m; else h = m - 1; } ia = l; ib = l + 1; if (ib >= a.n) { if (lo + 1 < rBloecke.Count) { b = rBloecke[lo + 1]; ib = 0; } else ib = ia; }
            float dt = b.t[ib] - a.t[ia]; u = dt > 1e-5f ? Mathf.Clamp01((t - a.t[ia]) / dt) : 0; return true;
        }
        void RLage(int k, float t, out Vector3 p, out Quaternion q, out Vector3 v, out RPunkt s)
        {
            RSuche(t, out var a, out int ia, out var b, out int ib, out float u); int n = rAutos.Count; s = a.p[ia * n + k]; var e = b.p[ib * n + k]; Vector3 p0 = s.p, p1 = e.p, v0 = (float3)s.v, v1 = (float3)e.v; float dt = b.t[ib] - a.t[ia];
            if ((p1 - p0).magnitude > (v0.magnitude + v1.magnitude) * 0.5f * dt * 2 + 2.5f) { p = p0 + v0 * (u * dt); q = s.q.Q; v = v0; return; }       // versetzt: bis zum Sprung geradeaus
            float u2 = u * u, u3 = u2 * u; p = p0 * (2 * u3 - 3 * u2 + 1) + v0 * dt * (u3 - 2 * u2 + u) + p1 * (3 * u2 - 2 * u3) + v1 * dt * (u3 - u2); q = Quaternion.Slerp(s.q.Q, e.q.Q, u); v = Vector3.Lerp(v0, v1, u);
        }

        void ReplaySchritt(int k, RaceCar c, float dt)
        {
            RLage(k, Mathf.Min(REnde, replay.zeit + dt), out var p, out var q, out var v, out var s); var rb = c.rb; var d = p - rb.position;
            if (d.sqrMagnitude > 25 + (v * dt).sqrMagnitude * 4) { c.transform.SetPositionAndRotation(p, q); rb.position = p; rb.rotation = q; rb.linearVelocity = v; rb.angularVelocity = Vector3.zero; }
            else
            {
                rb.linearVelocity = d / dt; var r = q * Quaternion.Inverse(rb.rotation); if (r.w < 0) r = new Quaternion(-r.x, -r.y, -r.z, -r.w); r.ToAngleAxis(out float w, out var ax); rb.angularVelocity = w < 0.001f || !float.IsFinite(ax.x) ? Vector3.zero : ax * (w * Mathf.Deg2Rad / dt);
            }
            Bedienung(c, s);
        }
        static void Bedienung(RaceCar c, RPunkt s) { c.steerAngle = s.lenk; c.rpm = s.rpm; c.throttleIn = s.gas / 255f; c.brakeIn = s.bremse / 255f; c.gear = s.gang; c.avgSlip = s.slip / 50f; c.blinkt = s.blink; }

        /// <summary>An eine Stelle springen; der Schaden wird passend dazu neu aufgebaut.</summary>
        void Springen(float t, bool schaden = true)
        {
            var a = replay; t = Mathf.Clamp(t, RStart, REnde); a.zeit = t;
            for (int k = 0; k < rAutos.Count; k++) { var c = rAutos[k].car; if (!c) continue; RLage(k, t, out var p, out var q, out var v, out var s); c.transform.SetPositionAndRotation(p, q); c.rb.position = p; c.rb.rotation = q; c.rb.linearVelocity = v; c.rb.angularVelocity = Vector3.zero; Bedienung(c, s); }
            Physics.SyncTransforms(); if (schaden) SchadenStand(t); a.tvNr = -1;
        }
        void SchadenStand(float t)
        {
            // nur Autos anfassen, bei denen zwischen altem und neuem Stand etwas passiert ist
            var a = replay; float von = Mathf.Min(a.stand, t), bis = Mathf.Max(a.stand, t); if (a.stand == 0) { von = -1; bis = float.MaxValue; } var neu = new HashSet<int>(); foreach (var e in rEreignisse) if (e.t > von && e.t <= bis) neu.Add(e.auto);
            foreach (int k in neu) SchadenBis(k, t); a.ereignis = 0; while (a.ereignis < rEreignisse.Count && rEreignisse[a.ereignis].t <= t) a.ereignis++; a.stand = Mathf.Max(t, 1e-4f);
        }
        void SchadenBis(int k, float t)
        {
            var c = rAutos[k].car; if (!c || !c.damage) return; if (replay != null) replay.angefasst[k] = true; CrashFx.Still = true; int ab = 0; for (int i = 0; i < rEreignisse.Count && rEreignisse[i].t <= t; i++) if (rEreignisse[i].auto == k && rEreignisse[i].art == 2) ab = i + 1;
            c.damage.Repair(); int n = 0; for (int i = ab; i < rEreignisse.Count && rEreignisse[i].t <= t; i++) if (rEreignisse[i].auto == k) { Ereignis(rEreignisse[i]); if (++n % 6 == 0) c.damage.Sofort(); } if (n % 6 != 0) c.damage.Sofort(); CrashFx.Still = false;
        }
        void Ereignis(REreignis e)
        {
            var c = rAutos[e.auto].car; if (!c || !c.damage) return; if (replay != null) replay.angefasst[e.auto] = true;
            if (e.art == 0) c.damage.Impact(e.p, e.n, e.dv, e.breit); else if (e.art == 1) c.damage.Verlieren(e.weg); else c.damage.Repair();
        }

        void ReplayUpdate()
        {
            var a = replay; if (input.MenuTap) { ReplayEnde(); return; }
            bool zu = a.zeit >= REnde - 1e-3f; Time.timeScale = a.pause || a.zieht || zu ? 0 : a.tempo; Time.fixedDeltaTime = a.fest * Mathf.Max(1, a.tempo); gefuehl.pause = true; umwelt.studio = false; if (nachbild) nachbild.Stellen(0, true);
            while (a.ereignis < rEreignisse.Count && rEreignisse[a.ereignis].t <= a.zeit) Ereignis(rEreignisse[a.ereignis++]); if (!a.zieht) a.stand = Mathf.Max(a.zeit, 1e-4f);
            if (Input.GetKeyDown(KeyCode.Space)) RPause(); if (input.CameraNext) RKamera(); if (Input.GetMouseButtonDown(0)) a.hudZeit = Time.unscaledTime;
            var c = rAutos[a.auto].car; if (!c) { RAuto(1); c = rAutos[a.auto].car; } cam.car = c; if (!a.tv) cam.Look(input.Look, input.Zoom, input.Looking, Time.unscaledDeltaTime);
        }
        void RPause() { var a = replay; if (a.zeit >= REnde - 1e-3f) { Springen(RStart); a.pause = false; } else a.pause = !a.pause; }
        void RKamera()
        {
            // Streckenkamera, Verfolger, Weit; beim eigenen Auto auch Haube, Cockpit und Stossstange
            var a = replay; if (a.tv) { a.tv = false; cam.mode = CarCamera.Mode.Verfolger; } else if (cam.mode == CarCamera.Mode.Weit && !rAutos[a.auto].player || cam.mode == CarCamera.Mode.Stoßstange) a.tv = true; else cam.mode = cam.mode + 1; a.tvNr = -1; cam.enabled = !a.tv; cam.Snap();
        }
        void RAuto(int s)
        {
            var a = replay; var hier = rAutos[a.auto].car ? rAutos[a.auto].car.transform.position : Vector3.zero; for (int k = 1; k <= rAutos.Count; k++) { int i = ((a.auto + s * k) % rAutos.Count + rAutos.Count) % rAutos.Count; var c = rAutos[i].car; if (!c || rAutos[i].verkehr && (c.transform.position - hier).sqrMagnitude > 500 * 500) continue; a.auto = i; break; }
            if (!rAutos[a.auto].player && !a.tv && cam.mode > CarCamera.Mode.Weit) cam.mode = CarCamera.Mode.Verfolger; cam.car = rAutos[a.auto].car; cam.Snap(); a.tvNr = -1;
        }

        /// <summary>Kameraleute an der Strecke: alle 150 m einer, abwechselnd links und rechts, zoomt auf das Auto. Nach den Autos aufrufen.</summary>
        void ReplayKamera()
        {
            var a = replay; if (!a.tv) { cam.enabled = true; return; } var c = rAutos[a.auto].car; if (!c) return; var ziel = c.transform.position + Vector3.up * 0.6f; int i = track.Nearest(c.transform.position, rAutos[a.auto].idx, track.N); rAutos[a.auto].idx = i; float ab = Mathf.Abs(track.Lateral(c.transform.position, i));
            if (ab > track.halfWidth + 45) { cam.enabled = true; if (cam.mode > CarCamera.Mode.Weit) cam.mode = CarCamera.Mode.Weit; return; }
            cam.enabled = false; int m = Mathf.Max(20, Mathf.RoundToInt(150 / track.spacing)), nr = i / m; var ct = cam.transform; var k = cam.GetComponent<Camera>();
            if (nr != a.tvNr || (a.tvOrt - ziel).sqrMagnitude > 240 * 240)
            {
                a.tvNr = nr; bool wand = Autobahn || Stadt; int s = wand ? (track.Lateral(c.transform.position, i) < 0 ? -1 : 1) : nr % 2 == 0 ? 1 : -1, mi = track.Wrap(nr * m + m / 2); float lat = s * (wand ? track.halfWidth + 0.5f : Mathf.Min(track.wall[s < 0 ? 0 : 1][mi] - 0.8f, track.halfWidth + (frei ? 2.2f : 4.5f))); a.tvOrt = track.Punkt(mi, lat) + Vector3.up * (nr % 3 == 0 ? 5.5f : nr % 3 == 1 ? 1.6f : 3.2f); a.blick = ziel; a.tvFov = 0;
            }
            float dist = (ziel - a.tvOrt).magnitude, soll = Mathf.Clamp(2 * Mathf.Atan(3.6f / Mathf.Max(dist, 1)) * Mathf.Rad2Deg, 7, 62); a.tvFov = a.tvFov == 0 ? soll : Mathf.Lerp(a.tvFov, soll, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 4)); ct.position = a.tvOrt; ct.rotation = Quaternion.LookRotation(ziel - a.tvOrt); k.fieldOfView = a.tvFov; k.nearClipPlane = 0.3f;
        }

        void ReplayHud(float W, float H)
        {
            var a = replay; if (rAutos[a.auto].player && !a.tv) CockpitDaten(); bool da = a.pause || a.zieht || a.zeit >= REnde - 1e-3f || Time.unscaledTime - a.hudZeit < 5; var c = rAutos[a.auto].car; if (!c) return; float L = safeL + 24, R = W - safeR - 24;
            Rund(new Rect(L, 20, 150, 44), new Color(0.75f, 0.1f, 0.08f, 0.9f), 12); GUI.Label(new Rect(L, 20, 150, 44), a.tempo == 1 ? "REPLAY" : $"REPLAY {(a.tempo < 1 ? a.tempo == 0.25f ? "¼" : "½" : a.tempo.ToString("0"))}×", Stil(small, TextAnchor.MiddleCenter, 0, FontStyle.Bold));
            if (!da) return;
            // oben: Auto waehlen, Kamera, Schliessen
            float m = W / 2; Feld(new Rect(m - 300, 16, 600, 92)); GUI.Label(new Rect(m - 200, 20, 400, 46), rAutos[a.auto].name, Stil(mid, TextAnchor.MiddleCenter, 30)); GUI.Label(new Rect(m - 200, 64, 400, 34), $"{CarSpecs.Get(rAutos[a.auto].player ? carId : rAutos[a.auto].car.name)?.name ?? ""}  ·  {c.rb.linearVelocity.magnitude * 3.6f:0} km/h", Stil(small, TextAnchor.MiddleCenter, 22));
            if (RTaste(new Rect(m - 292, 24, 84, 76), "links")) RAuto(-1); if (RTaste(new Rect(m + 208, 24, 84, 76), "rechts")) RAuto(1);
            if (RTaste(new Rect(R - 200, 16, 92, 92), "kamera")) RKamera(); if (RTaste(new Rect(R - 92, 16, 92, 92), "zu")) { ReplayEnde(); return; }
            GUI.Label(new Rect(R - 420, 112, 420, 34), a.tv ? "Streckenkamera" : cam.mode.ToString(), Stil(small, TextAnchor.MiddleRight));
            // unten: Pause, Zeitleiste, Tempo
            float y = H - 190; Feld(new Rect(L, y, R - L, 166)); bool aus = a.pause || a.zeit >= REnde - 1e-3f; if (RTaste(new Rect(L + 16, y + 16, 110, 134), aus ? "start" : "pause")) { RPause(); a.hudZeit = Time.unscaledTime; }
            float x0 = L + 160, x1 = R - 30; var leiste = new Rect(x0, y + 44, x1 - x0, 12); float g = REnde - RStart, u = (a.zeit - RStart) / g; Rund(leiste, new Color(1, 1, 1, 0.22f), 6); Rund(new Rect(x0, leiste.y, Mathf.Max(12, leiste.width * u), 12), Accent, 6);
            if (Event.current.type == EventType.Repaint) foreach (var e in rEreignisse) if (e.art == 0 && e.dv > 4 && e.auto == a.auto && e.t >= RStart) Fill(new Rect(x0 + leiste.width * (e.t - RStart) / g - 2, leiste.y - 8, 4, 28), new Color(1, 0.3f, 0.2f)); Rund(new Rect(x0 + leiste.width * u - 17, leiste.y - 11, 34, 34), Color.white, 17);
            var griff = new Rect(x0 - 20, y, leiste.width + 40, 84); var ev = Event.current;
            if (ev.type == EventType.MouseDown && griff.Contains(ev.mousePosition)) { a.zieht = true; ev.Use(); }
            if (a.zieht && (ev.type == EventType.MouseDown || ev.type == EventType.Used || ev.type == EventType.MouseDrag)) { Springen(RStart + g * Mathf.Clamp01((ev.mousePosition.x - x0) / leiste.width), false); a.hudZeit = Time.unscaledTime; }
            if (a.zieht && (ev.rawType == EventType.MouseUp || !Input.GetMouseButton(0) && ev.type == EventType.Repaint)) { a.zieht = false; SchadenStand(a.zeit); a.hudZeit = Time.unscaledTime; }
            GUI.Label(new Rect(x0, y + 92, 300, 60), $"{RZ(a.zeit - RStart)} / {RZ(g)}", Stil(mid, TextAnchor.MiddleLeft, 28));
            for (int k = 0; k < RTempi.Length; k++) { var z = new Rect(x1 - (RTempi.Length - k) * 108, y + 88, 100, 64); bool an = a.tempo == RTempi[k]; Rund(z, an ? Accent : new Color(0.16f, 0.18f, 0.215f), 14); var st = Stil(label, TextAnchor.MiddleCenter, 26, FontStyle.Bold); st.normal.textColor = an ? new Color(0.08f, 0.08f, 0.09f) : Color.white; GUI.Label(z, new[] { "¼", "½", "1×", "2×", "4×" }[k], st); st.normal.textColor = Color.white; if (Tap(z)) { a.tempo = RTempi[k]; a.pause = false; a.hudZeit = Time.unscaledTime; } }
        }
        static string RZ(float s) => $"{(int)s / 60}:{(int)s % 60:00}";
        bool RTaste(Rect r, string bild) { Rund(r, new Color(0.16f, 0.18f, 0.215f, 0.92f), 18); float s = Mathf.Min(r.width, r.height) * 0.55f; Bild(new Rect(r.center.x - s / 2, r.center.y - s / 2, s, s), Symbole.Hol(bild), Color.white); return Tap(r); }

        // ---------------- Test ----------------
        /// <summary>"-part replay": Rennen mit Unfall aufzeichnen, ansehen, springen, beenden: Lage, Schaden und Uhr muessen danach genau stimmen. Mit "-bilder" (Fenster) auch Bilder.</summary>
        IEnumerator ReplayTest(string[] args, System.Action<bool> done)
        {
            bool ok = true; void T(string n, bool b, string s) { L($"  {(b ? "OK    " : "FEHLER")} {n}: {s}"); ok &= b; } int karte = int.TryParse(Arg(args, "-karte"), out int fk) ? fk : -1; bool bilder = System.Array.IndexOf(args, "-bilder") >= 0; string dir = Path.Combine(Application.dataPath, "..", "shots"); if (bilder) Directory.CreateDirectory(dir);
            int fehler = 0; Application.LogCallback cb = (m, s, t) => { if ((t == LogType.Error || t == LogType.Exception) && fehler++ < 5) L("    Meldung: " + m + " " + s); }; Application.logMessageReceived += cb;
            replayAn = true; mode = karte < 0 ? 0 : 2; if (karte >= 0) freiKarte = karte; trackIdx = int.TryParse(Arg(args, "-track"), out int ti) ? ti : 0; opponents = 9; laps = 2; mapMin = mapMax = Vector2.zero; autopilot = true; BuildSession(); while (state != State.Racing) yield return null; yield return new WaitForSeconds(6);
            // Spuren zum Vergleich mitschreiben, dazwischen ein Unfall
            var ort = new List<(float t, Vector3 p, Quaternion q)>(); var d = me.car.damage; float t0 = Time.time; bool schlag = false, bruch = System.Array.IndexOf(args, "-bruch") >= 0; float dvor = 0, masse = me.car.rb.mass;
            while (Time.time - t0 < 14) { yield return new WaitForFixedUpdate(); ort.Add((rZeit, me.car.rb.position, me.car.rb.rotation)); if (!schlag && Time.time - t0 > 5) { schlag = true; d.Impact(new Vector3(0.3f, 0.5f, 2.1f), Vector3.back, 13, false); if (bruch) d.Verlieren(3u << 30); } if (Time.time - t0 < 5) dvor = d.total; }
            L($"    Vorher: {me.car.speedKmh:0} km/h bei {me.idx * track.spacing:0} m, seitlich {track.Lateral(me.car.transform.position, me.idx):0.0} m, Sollinie {track.lineSpeed[me.idx] * 3.6f:0} km/h"); T("Aufnahme", ReplayDa && rEreignisse.Count > 0, $"{REnde - RStart:0.0} s, {rAutos.Count} Autos, {rBloecke.Count} Bloecke, {rEreignisse.Count} Ereignisse, {rAutos.Count * 20 * 40 / 1024f:0} KB/s");
            var vp = me.car.rb.position; var vv = me.car.rb.linearVelocity; yield return new WaitForSeconds(0.6f); vp = me.car.rb.position; vv = me.car.rb.linearVelocity; float schaden = d.total, rund = Time.time - me.lapStart, motor = d.motor; uint weg = d.LostMask; byte heil = d.repairs; d.Measure(out float blech, out _, out float kratz);
            IEnumerator Weg() { for (int k = 0; k < 10; k++) { var c = me.car; L($"      t {k * 0.8f + 1.5f:0.0}: {c.speedKmh:0} km/h bei {me.idx * track.spacing:0} m, seitlich {track.Lateral(c.transform.position, me.idx):0.0} m, Gas {c.throttleIn:0.00} Bremse {c.brakeIn:0.00} Gang {c.gear} Lenkung {c.steerIn:0.00}, Zuruecksetzen {me.ai.resets}"); yield return new WaitForSeconds(0.8f); } }
            if (System.Array.IndexOf(args, "-ohne") >= 0) { yield return new WaitForSeconds(1.5f); yield return Weg(); Application.logMessageReceived -= cb; mode = 0; done(true); yield break; }      // Vergleich ohne Wiedergabe
            ReplayStart();
            T("Anfang", replay != null && d.total < 0.02f && d.LostMask == 0, $"Schaden am Anfang {d.total:0.00}, fehlt {d.LostMask}");
            float ab = 0, dreh = 0; int n0 = 0, o = 0, spruenge = 0; Springen(ort[0].t); yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            float bis = Mathf.Min(REnde - 0.2f, ort[ort.Count - 1].t - 0.2f), wache = Time.realtimeSinceStartup; while (replay.zeit < bis && Time.realtimeSinceStartup - wache < 60) { yield return new WaitForFixedUpdate(); float z = replay.zeit; while (o < ort.Count - 1 && ort[o].t < z - 1e-3f) o++; bool sprung = false; for (int q = Mathf.Max(1, o - 8); q <= Mathf.Min(ort.Count - 1, o + 8); q++) sprung |= (ort[q].p - ort[q - 1].p).magnitude > 2; if (sprung) { spruenge++; continue; }      // Zuruecksetzen versetzt das Auto, dazwischen gibt es keine Lage zum Vergleichen
                float e = (ort[o].p - me.car.rb.position).magnitude; ab = Mathf.Max(ab, e); dreh = Mathf.Max(dreh, Quaternion.Angle(ort[o].q, me.car.rb.rotation)); n0++; }
            T("Wiedergabe", n0 > 500 && ab < 0.75f && dreh < (bruch ? 8 : 4), $"groesste Abweichung {ab * 100:0} cm und {dreh:0.0} Grad in {n0} Schritten, {spruenge} beim Zuruecksetzen ausgelassen"); T("Schaden im Replay", Mathf.Abs(d.total - schaden) < 0.12f, $"{d.total:0.00} statt {schaden:0.00}");
            replay.tempo = 4; for (int k = 0; k < 10; k++) yield return null; replay.tempo = 0.25f; for (int k = 0; k < 10; k++) yield return null; replay.tempo = 1; Springen(ort[0].t + 1); T("Zurueckspringen heilt", d.total < 0.05f + dvor, $"Schaden {d.total:0.00}"); float ps = replay.zeit; replay.pause = true; for (int k = 0; k < 20; k++) yield return null; T("Pause", Mathf.Abs(replay.zeit - ps) < 0.05f, $"{replay.zeit - ps:0.000} s"); replay.pause = false;
            for (int k = 0; k < 12; k++) { RKamera(); RAuto(1); for (int f = 0; f < 4; f++) yield return null; }
            if (bilder)
            {
                selfTest = false; replay.auto = rAutos.IndexOf(me); replay.tv = true; string p = karte < 0 ? Tracks.All[trackIdx].id : "k" + karte; IEnumerator Bild(string n) { for (int f = 0; f < 14; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"rp_{p}_{n}.png")); yield return null; yield return null; }
                for (int k = 0; k < 4; k++) { Springen(ort[0].t + 1 + k * 3.2f); replay.hudZeit = k == 0 ? Time.unscaledTime : -99; yield return new WaitForSeconds(0.4f); yield return Bild("tv" + k); } replay.tv = false; cam.mode = CarCamera.Mode.Weit; yield return Bild("weit"); replay.hudZeit = Time.unscaledTime; cam.mode = CarCamera.Mode.Cockpit; yield return Bild("cockpit"); selfTest = true;
            }
            ReplayEnde(); uint gleich = d.LostMask; float sofort = d.total; int treffer = 0; var horch = d.OnTreffer; d.OnTreffer = (p, n, dv, b) => { treffer++; horch?.Invoke(p, n, dv, b); }; T("Schaden sofort danach", gleich == weg && Mathf.Abs(sofort - schaden) < 0.01f, $"{sofort:0.000}/{schaden:0.000}, fehlt {gleich:X}/{weg:X}"); d.Measure(out float blech2, out _, out float kratz2); var np = me.car.rb.position; float rund2 = Time.time - me.lapStart;
            T("Danach wie vorher", (np - vp).magnitude < 0.02f && (me.car.rb.linearVelocity - vv).magnitude < 0.05f && d.repairs == heil && Mathf.Abs(d.motor - motor) < 1e-3f && Mathf.Abs(rund2 - rund) < 0.05f, $"Ort {(np - vp).magnitude * 100:0.0} cm, Tempo {(me.car.rb.linearVelocity - vv).magnitude:0.00} m/s, Rundenzeit {rund2 - rund:+0.000;-0.000} s, Motor {d.motor:0.00}/{motor:0.00}");
            yield return new WaitForSeconds(1.5f); d.OnTreffer = horch; T("Schaden danach", (d.LostMask & weg) == weg && (treffer > 0 ? d.total > schaden - 0.02f : Mathf.Abs(d.total - schaden) < 0.02f && d.LostMask == weg), $"{d.total:0.00}/{schaden:0.00}, Blech {blech2:0.00}/{blech:0.00} m ({(Mathf.Abs(blech2 - blech) < 0.05f ? "gleich" : "anders")}), Kratzer {kratz2:0.000}/{kratz:0.000}, fehlt {d.LostMask}/{weg}, neue Treffer {treffer}");
            if (System.Array.IndexOf(args, "-weg") >= 0) { yield return Weg(); Application.logMessageReceived -= cb; mode = 0; done(ok); yield break; }
            // nach dem Unfall steckt das Auto manchmal im Kies und befreit sich erst (auch ohne Replay, siehe "-ohne"): bis zu 12 s Zeit
            var w0 = me.car.rb.position; float wt = Time.time; while (Time.time - wt < 12 && (me.car.rb.position - w0).magnitude < 15) yield return null; T("Faehrt weiter", (me.car.rb.position - w0).magnitude >= 15 || me.car.kaputt, $"{(me.car.rb.position - w0).magnitude:0} m in {Time.time - wt:0.0} s"); PlaceGrid(); T("Neustart ganz", !d.gebrochen && !d.haelfte && d.NetzeGanz() && Mathf.Abs(me.car.rb.mass - masse) < 0.1f, $"Masse {me.car.rb.mass:0}/{masse:0} kg"); T("Neustart leert", rBloecke.Count == 0, $"{rBloecke.Count} Bloecke");
            Application.logMessageReceived -= cb; T("Meldungen", fehler == 0, fehler + " Fehler"); mode = 0; freiKarte = 0; done(ok);
        }
    }

    public partial class CarDamage
    {
        /// <summary>Jeder verarbeitete Treffer (fuer das Replay).</summary>
        public System.Action<Vector3, Vector3, float, bool> OnTreffer;
        /// <summary>Alles, was die Verformung nicht selbst wiederherstellt: Zustand der Mechanik, Halterungen, Kratzer.</summary>
        public class Stand { public float front, rear, left, right, top, total, maxHit, motor, rahmen, dmgPower, dmgAero; public string grund; public byte repairs, hitCount; public float[] rad, hp; public (Vector3, float, float)[] w; public byte[] px; public Vector3[] box; }
        public Stand Merken()
        {
            var s = new Stand { front = front, rear = rear, left = left, right = right, top = top, total = total, maxHit = maxHit, motor = motor, rahmen = rahmen, dmgPower = car.dmgPower, dmgAero = car.dmgAero, grund = grund, repairs = repairs, hitCount = hitCount, rad = (float[])radHp.Clone(), hp = loose.ConvertAll(l => l.hp).ToArray(), w = System.Array.ConvertAll(car.wheels, w => (w.offset, w.camber, w.toe)), box = new[] { lower.center, lower.size, roof.center, roof.size } };
            if (px.IsCreated && maxHit > 0) s.px = px.ToArray(); return s;
        }
        public void Zurueck(Stand s)
        {
            front = s.front; rear = s.rear; left = s.left; right = s.right; top = s.top; total = s.total; maxHit = s.maxHit; motor = s.motor; rahmen = s.rahmen; car.dmgPower = s.dmgPower; car.dmgAero = s.dmgAero; grund = s.grund; repairs = s.repairs; hitCount = s.hitCount; s.rad.CopyTo(radHp, 0);
            for (int i = 0; i < loose.Count && i < s.hp.Length; i++) loose[i].hp = s.hp[i]; for (int i = 0; i < 4; i++) (car.wheels[i].offset, car.wheels[i].camber, car.wheels[i].toe) = s.w[i]; lower.center = s.box[0]; lower.size = s.box[1]; roof.center = s.box[2]; roof.size = s.box[3];
            if (s.px != null && px.IsCreated) { px.CopyFrom(s.px); texDirty = true; }
        }
        /// <summary>Verformung und Abrisse jetzt zu Ende rechnen statt ueber die naechsten Zehntelsekunden (Springen im Replay, auch in der Pause).</summary>
        public void Sofort()
        {
            if (lattice == null) return; Fertig(true); for (int k = 0; k < 90 && lattice.awake > 0; k++) lattice.Step(0.0085f); Settle(); foreach (var l in loose) if (l.breakAt > 0) TearOff(l); meshDirty = false; SkinNow(true);
        }
        /// <summary>Fehlende Teile nach LostMask abfallen lassen.</summary>
        public void Verlieren(uint weg)
        {
            if (Level == 0) return; Prepare(); if (Durchreissen && weg >> 31 == 1 && !gebrochen) { bruchN = Vector3.zero; if (remote || CrashFx.Still || bruchZeit <= 0) Brechen(); } foreach (var l in loose) if (!l.off && l.breakAt < 0 && l.bit < 26 && (weg >> l.bit & 1) == 1) l.breakAt = Time.time + 0.02f;
            for (int i = 0; i < 4; i++) if ((weg >> 26 + i & 1) == 1) RadAbreissen(i); if ((weg >> 30 & 1) == 1) Totalschaden("");
        }
    }
}
