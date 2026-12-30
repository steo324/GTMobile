using System;
using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// PC: Lenkrad mit Pedalen (DirectInput, frei zuweisbar) und Gamepad (Xbox ueber XInput, PlayStation ueber DirectInput).
    /// Wer zuletzt benutzt wurde, lenkt. Die Belegung liegt in PlayerPrefs; eine vorhandene aus dem GT3-Spiel wird uebernommen.
    /// </summary>
    public partial class RaceInput
    {
        public enum Quelle { Tasten, Pad, Lenkrad }

        public class Device
        {
            public Treiber.Info info; public string name => info.name;
            public float[] axes = new float[8]; public byte[] buttons = new byte[Knoepfe], prev = new byte[Knoepfe];
            public bool ok, sony; readonly byte[] roh = new byte[128];
            public void Lesen(Treiber t)
            {
                Array.Copy(buttons, prev, Knoepfe); ok = t.Lies(Nr, axes, roh, out int pov); if (!ok) { Array.Clear(buttons, 0, Knoepfe); return; }
                Array.Copy(roh, buttons, 128);
                // Steuerkreuz als vier weitere Tasten
                int g = pov < 0 ? -1 : pov / 100; for (int k = 0; k < 4; k++) buttons[128 + k] = (byte)(g >= 0 && Mathf.Abs(Mathf.DeltaAngle(g, k * 90)) < 50 ? 1 : 0);
            }
            public int Nr;
        }
        const int Knoepfe = 132;

        [Serializable] public class AxisMap { public string dev = ""; public int axis = -1; public float rest; public float full = 1; }
        [Serializable] public class ButtonMap { public string dev = ""; public int button = -1; }
        [Serializable]
        public class Mapping
        {
            public AxisMap steer = new AxisMap(), throttle = new AxisMap(), brake = new AxisMap();      // rest = Mitte bzw. losgelassen, full = rechts bzw. durchgetreten
            public ButtonMap shiftUp = new ButtonMap(), shiftDown = new ButtonMap(), reset = new ButtonMap(), camera = new ButtonMap(), drift = new ButtonMap(), menu = new ButtonMap();
            public float hardwareDeg = 540f, gameDeg = 400f;      // Lenkwinkel von Anschlag zu Anschlag: am Geraet eingestellt / im Spiel fuer vollen Einschlag
            public float SteerRange => Mathf.Clamp(gameDeg / Mathf.Max(90f, hardwareDeg), 0.05f, 1f);
        }

        public Treiber treiber; public readonly List<Device> devices = new List<Device>(); public Mapping map = new Mapping();
        public Quelle quelle; public int ffbDevice = -1; public string nativeError = "";
        public float SteerOver;                       // Lenkrad ueber den Spiel-Anschlag hinaus (Soft-Lock)
        public bool touchAn;                          // Touch-Felder zeigen und auswerten
        public string verloren;                       // Name des Geraets, das beim Fahren verschwunden ist (einmal lesen, dann null)
        public float padTotzone = 0.12f, padFein = 1.6f, padVibration = 0.8f; public int PadNr { get; private set; } = -1; public PadZustand pad; int padVor;
        public string PadName => PadNr < 0 ? "" : PadNr < 4 ? "Xbox-Gamepad" + (PadNr > 0 ? " " + (PadNr + 1) : "") : devices[PadNr - 4].name;
        public bool LenkradDa => Finde(map.steer.dev) >= 0 && map.steer.axis >= 0;
        bool Lenkt => LenkradDa && devices[Finde(map.steer.dev)].ok;
        float padLenk, anker, suchZeit, steckZeit, neuZeit = -1, padZeit; int steck; bool gasScharf, bremseScharf, gelenkt;

        const string MapKey = "gtm.mapping.v1", AltKey = "gt.mapping.v1";

        void PcStart(Treiber t)
        {
            treiber = t; var a = Environment.GetCommandLineArgs(); touchAn = Application.isMobilePlatform || Array.IndexOf(a, "-mobile") >= 0 || Array.IndexOf(a, "-touch") >= 0 || Array.IndexOf(a, "-selftest") >= 0;
            string s = PlayerPrefs.GetString(MapKey, ""); if (s == "") s = PlayerPrefs.GetString(AltKey, "");
            LadeMap(s); padTotzone = PlayerPrefs.GetFloat("pad.tot", padTotzone); padFein = PlayerPrefs.GetFloat("pad.fein", padFein); padVibration = PlayerPrefs.GetFloat("pad.vib", padVibration);
            Suchen(); quelle = LenkradDa ? Quelle.Lenkrad : PadNr >= 0 ? Quelle.Pad : Quelle.Tasten;
        }
        public void LadeMap(string s) { map = new Mapping(); if (!string.IsNullOrEmpty(s)) try { map = JsonUtility.FromJson<Mapping>(s) ?? map; } catch (Exception) { } gasScharf = bremseScharf = false; }
        void PcSave()
        {
            PlayerPrefs.SetString(MapKey, JsonUtility.ToJson(map)); PlayerPrefs.SetFloat("pad.tot", padTotzone); PlayerPrefs.SetFloat("pad.fein", padFein); PlayerPrefs.SetFloat("pad.vib", padVibration);
        }

        public int Finde(string name) { if (!string.IsNullOrEmpty(name)) for (int i = 0; i < devices.Count; i++) if (devices[i].name == name) return i; return -1; }

        /// <summary>Alle Geraete neu erfassen, z. B. nach dem Einstecken.</summary>
        public void Suchen()
        {
            devices.Clear(); int n = treiber.Suchen(out nativeError);
            for (int i = 0; i < n; i++) { var d = new Device { Nr = i, info = treiber.Geraet(i) }; d.sony = (d.info.id & 0xFFFF) == 0x054C && !d.info.xinput; devices.Add(d); d.Lesen(treiber); }
            ffbDevice = treiber.FfbGeraet; steck = treiber.Steckzahl(); neuZeit = -1; gasScharf = bremseScharf = false;
            // noch keine Belegung: Lenkachse des Lenkrads ist ueberall X. Pedale der MOZA-Basis sind bekannt, alles andere weist man im Menue zu.
            if (map.steer.axis < 0)
            {
                int w = ffbDevice; if (w < 0) w = devices.FindIndex(d => d.info.typ == 1 && !d.info.xinput);
                if (w >= 0) { string d = devices[w].name; map.steer = new AxisMap { dev = d, axis = 0, rest = 0, full = 1 }; if (d.StartsWith("MOZA R", StringComparison.OrdinalIgnoreCase)) { map.throttle = new AxisMap { dev = d, axis = 2, rest = -1, full = 1 }; map.brake = new AxisMap { dev = d, axis = 5, rest = -1, full = 1 }; map.shiftUp = new ButtonMap { dev = d, button = 13 }; map.shiftDown = new ButtonMap { dev = d, button = 12 }; } }
            }
            PadSuchen(); anker = Raw(map.steer); gelenkt = Lenkt;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-selftest") < 0) Debug.Log($"[Eingabe] {n} Geraete, Force Feedback {ffbDevice}, Gamepad {PadNr}, HID {steck} {nativeError}: {string.Join(", ", devices.ConvertAll(d => d.name))}");
        }

        void PadSuchen()
        {
            int alt = PadNr; PadNr = -1; padZeit = 0; for (int i = 0; i < 4 && PadNr < 0; i++) if (treiber.Pad(i, out pad)) PadNr = i;
            if (PadNr < 0) { int s = devices.FindIndex(d => d.sony && d.ok); if (s >= 0) PadNr = 4 + s; }
            if (alt != PadNr) padVor = 0;
        }

        /// <summary>DualShock 4 und DualSense melden sich ueber DirectInput: in die Reihenfolge von XInput umsetzen.</summary>
        static PadZustand Sony(Device d)
        {
            var a = d.axes; var b = d.buttons; int t = 0; void T(int n, int bit) { if (b[n] != 0) t |= bit; }
            T(0, PadZustand.X); T(1, PadZustand.A); T(2, PadZustand.B); T(3, PadZustand.Y); T(4, PadZustand.LB); T(5, PadZustand.RB); T(8, PadZustand.Zurueck); T(9, PadZustand.Start); T(10, PadZustand.L3); T(11, PadZustand.R3);
            T(128, PadZustand.Hoch); T(129, PadZustand.Rechts); T(130, PadZustand.Runter); T(131, PadZustand.Links);
            return new PadZustand { lx = a[0], ly = -a[1], rx = a[2], ry = -a[5], lt = b[6] != 0 || a[3] > -0.9f ? (a[3] + 1) / 2 : 0, rt = b[7] != 0 || a[4] > -0.9f ? (a[4] + 1) / 2 : 0, tasten = t };
        }

        float Raw(AxisMap m) { int d = Finde(m.dev); return d < 0 || m.axis < 0 || !devices[d].ok ? float.NaN : devices[d].axes[m.axis]; }
        /// <summary>Pedalweg 0..1. Bis zum ersten Loslassen 0: vor der ersten Meldung steht die Achse in der Mitte, das waere halbes Gas.</summary>
        float Pedal(AxisMap m, ref bool scharf)
        {
            float r = Raw(m); if (float.IsNaN(r) || Mathf.Abs(m.full - m.rest) < 0.05f) { scharf = false; return 0; }
            float v = Mathf.Clamp01((r - m.rest) / (m.full - m.rest)); if (v < 0.12f) scharf = true; return scharf ? Mathf.Clamp01((v - 0.02f) / 0.96f) : 0;
        }
        bool Unten(ButtonMap b) { int d = Finde(b.dev); return d >= 0 && b.button >= 0 && b.button < Knoepfe && devices[d].buttons[b.button] != 0; }
        bool Neu(ButtonMap b) { int d = Finde(b.dev); return Unten(b) && devices[d].prev[b.button] == 0; }
        public bool PadUnten(int t) => PadNr >= 0 && (pad.tasten & t) != 0;
        public bool PadNeu(int t) => PadUnten(t) && (padVor & t) == 0;

        public static Vector2 Stick(float x, float y, float tot) { var v = new Vector2(x, y); float l = v.magnitude; return l <= tot ? Vector2.zero : v / l * Mathf.Clamp01((l - tot) / (0.97f - tot)); }

        /// <summary>Nach Tastatur und Touch aufgerufen: ergaenzt Lenkrad und Gamepad.</summary>
        void PcUpdate(float dt, bool taste)
        {
            // Ein- und Ausstecken: kurz warten, bis Windows das Geraet eingerichtet hat
            steckZeit += dt; if (steckZeit > 1f) { steckZeit = 0; int n = treiber.Steckzahl(); if (n != steck) { steck = n; neuZeit = 1.5f; } }
            if (neuZeit > 0 && (neuZeit -= dt) <= 0) Suchen();
            foreach (var d in devices) if (!d.info.xinput) d.Lesen(treiber);
            padVor = pad.tasten; bool padDa = PadNr >= 0;
            if (padDa) { if (PadNr < 4) padDa = treiber.Pad(PadNr, out pad); else { padDa = PadNr - 4 < devices.Count && devices[PadNr - 4].ok; if (padDa) pad = Sony(devices[PadNr - 4]); } }
            if (!padDa) { if (PadNr >= 0) { if (quelle == Quelle.Pad) { verloren = "Gamepad"; quelle = Quelle.Tasten; } PadNr = -1; pad = default; padVor = 0; } padZeit += dt; if (padZeit > 2f) PadSuchen(); }
            bool lenkt = Lenkt; if (!lenkt && gelenkt && quelle == Quelle.Lenkrad) { verloren = "Lenkrad"; quelle = Quelle.Tasten; } if (lenkt && !gelenkt) quelle = Quelle.Lenkrad; gelenkt = lenkt;

            // Was wurde zuletzt benutzt?
            float roh = Raw(map.steer), pg = Pedal(map.throttle, ref gasScharf), pb = Pedal(map.brake, ref bremseScharf);
            if (taste) quelle = Quelle.Tasten;
            else if (PadNr >= 0 && (Mathf.Abs(pad.lx) > 0.35f || pad.lt > 0.2f || pad.rt > 0.2f || pad.tasten != 0)) quelle = Quelle.Pad;
            else if (lenkt && (Mathf.Abs(roh - anker) > 0.05f || pg > 0.15f || pb > 0.15f)) quelle = Quelle.Lenkrad;
            if (quelle == Quelle.Lenkrad || float.IsNaN(anker)) anker = roh;

            SteerOver = 0;
            if (quelle == Quelle.Lenkrad && lenkt)
            {
                float v = (roh - map.steer.rest) * (map.steer.full >= map.steer.rest ? 1 : -1) / map.SteerRange;
                SteerOver = Mathf.Abs(v) > 1 ? v - Mathf.Sign(v) : 0; Steer = Mathf.Clamp(v, -1, 1);
            }
            float x = 0; if (PadNr >= 0) { x = Stick(pad.lx, 0, padTotzone).x; if (x == 0) x = (PadUnten(PadZustand.Rechts) ? 1 : 0) - (PadUnten(PadZustand.Links) ? 1 : 0); }
            float ziel = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), padFein); padLenk = Mathf.MoveTowards(padLenk, ziel, (Mathf.Abs(ziel) < Mathf.Abs(padLenk) ? 9f : Mathf.Lerp(7f, 3.5f, Mathf.InverseLerp(10f, 60f, carSpeed))) * dt);
            if (quelle == Quelle.Pad) Steer = padLenk;
            Throttle = Mathf.Max(Throttle, Mathf.Max(pg, PadNr >= 0 ? pad.rt : 0)); Brake = Mathf.Max(Brake, Mathf.Max(pb, PadNr >= 0 ? pad.lt : 0));

            Drift |= Unten(map.drift) || PadUnten(PadZustand.A);
            ShiftUp |= Neu(map.shiftUp) || PadNeu(PadZustand.RB); ShiftDown |= Neu(map.shiftDown) || PadNeu(PadZustand.LB);
            CameraNext |= Neu(map.camera) || PadNeu(PadZustand.Y); ResetCar |= Neu(map.reset) || PadNeu(PadZustand.Zurueck); MenuTap |= Neu(map.menu) || PadNeu(PadZustand.Start);
            var r = PadNr >= 0 ? Stick(pad.rx, pad.ry, 0.2f) : Vector2.zero; if (r != Vector2.zero) { Look += r * (dt * 1.1f); Looking = true; }
        }

        // ---------- Zuweisen ----------
        public enum Ziel { Lenken, Gas, Bremse, Hoch, Runter, Drift, Kamera, Reset, Menue }
        public static readonly string[] ZielNamen = { "Lenken", "Gas", "Bremse", "Hochschalten", "Runterschalten", "Drift", "Kamera wechseln", "Zurücksetzen", "Menü" };
        public int lernt = -1; float[][] unten, oben, letzte; float ruhig;

        AxisMap Achse(int z) => z == 0 ? map.steer : z == 1 ? map.throttle : map.brake;
        ButtonMap Knopf(int z) => z switch { 3 => map.shiftUp, 4 => map.shiftDown, 5 => map.drift, 6 => map.camera, 7 => map.reset, _ => map.menu };

        public void LerneAn(int z)
        {
            lernt = z; ruhig = 0; int n = devices.Count; unten = new float[n][]; oben = new float[n][]; letzte = new float[n][];
            for (int i = 0; i < n; i++) { unten[i] = (float[])devices[i].axes.Clone(); oben[i] = (float[])unten[i].Clone(); letzte[i] = (float[])unten[i].Clone(); }
        }

        /// <summary>Je Bild aufrufen, solange lernt >= 0. true = zugewiesen. Achsen gelten, wenn sie weit bewegt wurden und wieder ruhig nahe dem Anfang stehen.</summary>
        public bool Lerne(float dt)
        {
            if (lernt < 0) return false; if (unten == null || unten.Length != devices.Count) { LerneAn(lernt); return false; }
            if (lernt > 2)
            {
                foreach (var d in devices) if (!d.sony && !d.info.xinput) for (int b = 0; b < Knoepfe; b++) if (d.buttons[b] != 0 && d.prev[b] == 0)
                {
                    for (int z = 3; z < ZielNamen.Length; z++) { var o = Knopf(z); if (o.dev == d.name && o.button == b) o.button = -1; }      // jede Taste nur einmal
                    var k = Knopf(lernt); k.dev = d.name; k.button = b; lernt = -1; return true;
                }
                return false;
            }
            int bd = -1, ba = 0; float weit = 0.5f; bool still = true;
            for (int i = 0; i < devices.Count; i++) if (devices[i].ok && !devices[i].sony && !devices[i].info.xinput) for (int a = 0; a < 8; a++)
            {
                float v = devices[i].axes[a]; unten[i][a] = Mathf.Min(unten[i][a], v); oben[i][a] = Mathf.Max(oben[i][a], v);
                bool belegt = false; for (int z = 0; z < 3; z++) if (z != lernt) { var m = Achse(z); belegt |= m.dev == devices[i].name && m.axis == a; }
                float w = lernt == 0 ? Mathf.Max(v - unten[i][a], oben[i][a] - v) : oben[i][a] - unten[i][a]; if (belegt && lernt != 0) w *= 0.3f; if (w > weit) { weit = w; bd = i; ba = a; }
            }
            if (bd < 0) return false;
            float jetzt = devices[bd].axes[ba]; still = Mathf.Abs(jetzt - letzte[bd][ba]) < 0.02f; letzte[bd][ba] = jetzt;
            float hin = oben[bd][ba] - jetzt, her = jetzt - unten[bd][ba], voll = hin > her ? oben[bd][ba] : unten[bd][ba];
            bool zurueck = Mathf.Max(hin, her) > (lernt == 0 ? 0.15f : 0.5f); ruhig = still && zurueck ? ruhig + dt : 0; if (ruhig < 0.35f) return false;
            var ziel = Achse(lernt); ziel.dev = devices[bd].name; ziel.axis = ba; ziel.rest = lernt == 0 ? 0 : jetzt; ziel.full = lernt == 0 ? Mathf.Sign(voll) : voll;
            for (int z = 0; z < 3; z++) if (z != lernt && Achse(z).dev == ziel.dev && Achse(z).axis == ba) Achse(z).axis = -1;
            if (lernt == 1) gasScharf = true; if (lernt == 2) bremseScharf = true; lernt = -1; return true;
        }
        static readonly string[] AchsNamen = { "X", "Y", "Z", "RX", "RY", "RZ", "Regler 1", "Regler 2" };
        public string Beschreibe(int z)
        {
            if (z < 3) { var m = Achse(z); return m.axis < 0 ? "nicht zugewiesen" : (Finde(m.dev) < 0 ? "nicht angeschlossen: " : "") + m.dev + ", Achse " + AchsNamen[m.axis]; }
            var k = Knopf(z); return k.button < 0 ? "nicht zugewiesen" : (Finde(k.dev) < 0 ? "nicht angeschlossen: " : "") + k.dev + (k.button >= 128 ? ", Steuerkreuz" : ", Taste " + (k.button + 1));
        }
        /// <summary>Aktueller Wert zum Pruefen im Menue: Achse 0..1 (Lenken -1..1), Taste 0/1.</summary>
        public float Wert(int z) { if (z == 0) { float r = Raw(map.steer); return float.IsNaN(r) ? 0 : Mathf.Clamp((r - map.steer.rest) * (map.steer.full >= map.steer.rest ? 1 : -1) / map.SteerRange, -1, 1); } bool s = true; return z < 3 ? Pedal(Achse(z), ref s) : Unten(Knopf(z)) ? 1 : 0; }

        void OnDestroy() => treiber?.Ende();
    }
}
