using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Mehrspieler im selben WLAN (UDP, kein Server): ein Geraet ist Gastgeber, die anderen schicken ihm ihre Daten, er verteilt sie.
    /// Alles wird regelmaessig komplett wiederholt, verlorene Pakete schaden deshalb nicht. Fremde Pakete gelten als unsicher:
    /// Laengen, Zahlen und Namen werden geprueft, Zustaende nur von bekannten Adressen angenommen.
    /// </summary>
    public class NetSession : IDisposable
    {
        public const int Port = 47777, MaxHumans = 8, MaxCars = 10;
        internal const byte Proto = 11;       // 2: neue Autos und Sponsoren-Lackierungen (0.15), 3: Tageszeit (0.16), 4: neue Strecken (0.18), 5: Langstrecken-Autos (0.19), 6: Ausfaelle der KI (0.21), 7: Porsche 963 (0.22), 8: Totalschaden, Raeder und Zonen (0.23), 9: vier GT3 (0.26), 10: Flauschi (0.33), 11: eigener Lack (0.34)
        const uint Magic = 0x4D544721;
        enum Msg : byte { Search = 1, Offer, Client, Host, Deny, State, Leave }
        public enum Phase : byte { Lobby, Loading, Race }

        public class Entry
        {
            public byte id; public string name = "", car = "Porsche992"; public byte livery; public Lackwahl lack; public bool ai; public byte loaded;
            internal IPEndPoint ep; internal int token; internal float seen;
        }
        public struct Hit { public Vector3 p, n; public float dv; public bool wide; }
        public class CarState
        {
            public byte id; public ushort tick; public Vector3 pos, vel, ang; public Quaternion rot = Quaternion.identity;
            public float steer, throttle, brake, rpm; public sbyte gear; public ushort idx; public short lap; public bool finished;
            public float finishTime, best, last; public uint lost; public byte repairs, hitCount; public Hit[] hits = new Hit[3];
            public float recv;       // Empfangszeit
        }
        public class Offer { public IPEndPoint ep; public string name; public int players, track; public bool racing, wrongVersion; public float seen; }

        public bool host, connected; public byte myId; public string error = "", info = "";
        public Phase phase = Phase.Lobby; public byte seq; public int track, laps = 3, ai = 2; public bool nacht, abend;
        public float timer, goTime;                      // Zeit seit Beginn der Ampel, Zeitpunkt "alle Lichter aus"
        public bool counting;                            // Gastgeber: Ampel laeuft
        public readonly List<Entry> entries = new List<Entry>();   // in der Reihenfolge der Startaufstellung
        public readonly List<Offer> offers = new List<Offer>();
        public readonly Dictionary<byte, CarState> cars = new Dictionary<byte, CarState>();   // neueste Zustaende der anderen
        public Entry me = new Entry();
        public float loss;                               // Selbsttest: Anteil weggeworfener Pakete
        public int received, sent;
        public Action<byte> OnGone;

        Socket sock; IPEndPoint hostEp; int token; float lastInfo = -9, lastState = -9, lastSearch = -9, hostSeen, clock;
        readonly byte[] buf = new byte[2048];
        readonly System.Random rnd = new System.Random();
        AndroidJavaObject wifiLock;

        static float Now => Time.realtimeSinceStartup;

        // ---------------- Auf- und Abbau ----------------
        bool Open(int port, bool loopback)
        {
            Close();
            try
            {
                sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, EnableBroadcast = true };
                sock.Bind(new IPEndPoint(loopback ? IPAddress.Loopback : IPAddress.Any, port));
                Lock(true);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Netz: " + e.Message); error = "Netzwerk nicht verfügbar. Ist das WLAN an?"; Close(); return false; }
        }

        public bool StartHost(bool loopback = false, int port = Port)
        {
            if (!Open(port, loopback)) return false;
            host = connected = true; myId = me.id = 0; entries.Clear(); entries.Add(me); phase = Phase.Lobby; error = "";
            return true;
        }

        public bool StartSearch(bool loopback = false)
        {
            host = connected = false; offers.Clear();
            return Open(0, loopback);
        }

        public void Join(IPEndPoint ep) { hostEp = ep; token = rnd.Next(); connected = false; error = ""; info = "Verbinde …"; hostSeen = Now; phase = Phase.Lobby; seq = 0; cars.Clear(); entries.Clear(); }
        public bool Joining => hostEp != null;

        public bool Join(string ip)
        {
            if (!IPAddress.TryParse((ip ?? "").Trim(), out var a) || a.AddressFamily != AddressFamily.InterNetwork) { error = "Das ist keine gültige Adresse, z. B. 192.168.0.12"; return false; }
            if (sock == null && !StartSearch()) return false;
            Join(new IPEndPoint(a, Port)); return true;
        }

        void Close()
        {
            Lock(false);
            try { sock?.Close(); } catch { }
            sock = null; hostEp = null; connected = false; cars.Clear();
        }

        public void Dispose()
        {
            if (sock != null)
                for (int i = 0; i < 3; i++)
                {
                    var p = Begin(Msg.Leave); p.w.Write(token);
                    if (host) { foreach (var e in entries) if (e.ep != null) Send(p, e.ep); } else if (hostEp != null) Send(p, hostEp);
                }
            Close();
        }

        /// <summary>Android verwirft Rundrufe im WLAN, solange keine App sie anfordert.</summary>
        void Lock(bool on)
        {
            if (Application.platform != RuntimePlatform.Android) return;
            try
            {
                if (on && wifiLock == null)
                {
                    using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                    using var app = act.Call<AndroidJavaObject>("getApplicationContext");
                    using var wifi = app.Call<AndroidJavaObject>("getSystemService", "wifi");
                    wifiLock = wifi.Call<AndroidJavaObject>("createMulticastLock", "gtrennen");
                    wifiLock.Call("acquire");
                }
                else if (!on && wifiLock != null) { wifiLock.Call("release"); wifiLock.Dispose(); wifiLock = null; }
            }
            catch (Exception e) { Debug.LogWarning("Netz: WLAN-Sperre " + e.Message); }
        }

        public static List<IPAddress> LocalAddresses()
        {
            var l = new List<IPAddress>();
            try
            {
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                    if (n.OperationalStatus == OperationalStatus.Up || n.OperationalStatus == OperationalStatus.Unknown)
                        foreach (var u in n.GetIPProperties().UnicastAddresses) Add(u.Address);
            }
            catch { }
            if (l.Count == 0)
                try { foreach (var a in Dns.GetHostAddresses(Dns.GetHostName())) Add(a); } catch { }
            return l;
            void Add(IPAddress a)
            {
                if (a.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a)) return;
                var b = a.GetAddressBytes();
                if ((b[0] == 192 && b[1] == 168 || b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] < 32) && !l.Contains(a)) l.Add(a);   // nur Heimnetze
            }
        }
        List<IPAddress> local; float localAt = -99;
        public List<IPAddress> Local { get { if (local == null || Now - localAt > 5) { local = LocalAddresses(); localAt = Now; } return local; } }

        // ---------------- Pakete ----------------
        class Packet { public MemoryStream s = new MemoryStream(); public BinaryWriter w; }
        Packet Begin(Msg m) { var p = new Packet(); p.w = new BinaryWriter(p.s); p.w.Write(Magic); p.w.Write(Proto); p.w.Write((byte)m); return p; }
        void Send(Packet p, IPEndPoint ep)
        {
            try { sock?.SendTo(p.s.GetBuffer(), 0, (int)p.s.Length, SocketFlags.None, ep); sent++; } catch { /* WLAN kurz weg: naechstes Paket */ }
        }

        /// <summary>Name aus dem Netz: kurz, eine Zeile, keine Formatzeichen.</summary>
        public static string Clean(string s)
        {
            var b = new System.Text.StringBuilder();
            foreach (char c in s ?? "") if (b.Length < 14 && (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.')) b.Append(c);
            var t = b.ToString().Trim();
            return t.Length == 0 ? "Fahrer" : t;
        }
        static string ReadName(BinaryReader r) { int n = r.ReadByte(); if (n > 64) throw new InvalidDataException(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)); }
        static void WriteName(BinaryWriter w, string s) { var b = System.Text.Encoding.UTF8.GetBytes(s); w.Write((byte)Mathf.Min(64, b.Length)); w.Write(b, 0, Mathf.Min(64, b.Length)); }
        static float F(BinaryReader r, float max) { float f = r.ReadSingle(); if (float.IsNaN(f) || float.IsInfinity(f)) throw new InvalidDataException(); return Mathf.Clamp(f, -max, max); }
        static Vector3 V(BinaryReader r, float max) => new Vector3(F(r, max), F(r, max), F(r, max));
        static void W(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }

        static void WriteCar(BinaryWriter w, CarState c)
        {
            w.Write(c.id); w.Write(c.tick); W(w, c.pos); W(w, c.vel); W(w, c.ang);
            for (int i = 0; i < 4; i++) w.Write((short)(Mathf.Clamp(c.rot[i], -1, 1) * 32767));
            w.Write((sbyte)Mathf.Clamp(c.steer * 3f, -127, 127)); w.Write((byte)(Mathf.Clamp01(c.throttle) * 255)); w.Write((byte)(Mathf.Clamp01(c.brake) * 255));
            w.Write((ushort)Mathf.Clamp(c.rpm, 0, 60000)); w.Write(c.gear); w.Write(c.idx); w.Write(c.lap); w.Write(c.finished);
            w.Write(c.finishTime); w.Write(c.best); w.Write(c.last); w.Write(c.lost); w.Write(c.repairs); w.Write(c.hitCount);
            foreach (var h in c.hits) { W(w, h.p); for (int i = 0; i < 3; i++) w.Write((sbyte)(Mathf.Clamp(h.n[i], -1, 1) * 127)); w.Write(h.dv); w.Write(h.wide); }
        }

        static CarState ReadCar(BinaryReader r)
        {
            var c = new CarState { id = r.ReadByte(), tick = r.ReadUInt16(), pos = V(r, 20000), vel = V(r, 200), ang = V(r, 40) };
            var q = new Vector4(); for (int i = 0; i < 4; i++) q[i] = r.ReadInt16() / 32767f;
            if (q.sqrMagnitude < 0.5f) throw new InvalidDataException();
            q.Normalize(); c.rot = new Quaternion(q.x, q.y, q.z, q.w);
            c.steer = r.ReadSByte() / 3f; c.throttle = r.ReadByte() / 255f; c.brake = r.ReadByte() / 255f;
            c.rpm = r.ReadUInt16(); c.gear = r.ReadSByte(); c.idx = r.ReadUInt16(); c.lap = r.ReadInt16(); c.finished = r.ReadBoolean();
            c.finishTime = F(r, 36000); c.best = F(r, 36000); c.last = F(r, 36000); c.lost = r.ReadUInt32(); c.repairs = r.ReadByte(); c.hitCount = r.ReadByte();
            for (int k = 0; k < 3; k++)
            {
                var h = new Hit { p = V(r, 6) }; for (int i = 0; i < 3; i++) h.n[i] = r.ReadSByte() / 127f;
                h.dv = Mathf.Clamp(F(r, 60), 0, 60); h.wide = r.ReadBoolean(); c.hits[k] = h;
            }
            c.recv = Time.time;
            return c;
        }

        // ---------------- Takt ----------------
        /// <summary>Einmal je Bild; mine = Zustaende der hier gerechneten Autos (eigenes, beim Gastgeber auch KI).</summary>
        public void Tick(List<CarState> mine)
        {
            if (sock == null) return;
            float now = Now;
            float dt = Mathf.Min(0.5f, now - clock); clock = now;
            if (counting && host) timer += dt;
            Receive();
            if (sock == null) return;
            if (host)
            {
                for (int i = entries.Count - 1; i >= 0; i--)
                    if (entries[i].ep != null && now - entries[i].seen > (phase == Phase.Loading || phase == Phase.Race && timer < 5 ? 45f : 8f)) Gone(entries[i]);
                if (now - lastInfo > (phase == Phase.Race && timer < goTime + 2 ? 0.1f : 0.25f))
                {
                    lastInfo = now;
                    foreach (var e in entries) if (e.ep != null) Send(HostInfo(e.id), e.ep);
                }
            }
            else if (hostEp != null)
            {
                if (now - lastInfo > 0.25f)
                {
                    lastInfo = now;
                    var p = Begin(Msg.Client); p.w.Write(token); WriteName(p.w, me.name); WriteName(p.w, me.car); p.w.Write(me.livery); p.w.Write(me.loaded); me.lack.Schreib(p.w);
                    Send(p, hostEp);
                }
                if (now - hostSeen > (!connected ? 6f : phase == Phase.Race && timer > 5 ? 8f : 45f))      // beim Laden schweigt das Handy, die Nordschleife braucht laenger
                {
                    error = connected ? "Verbindung zum Gastgeber verloren." : "Keine Antwort. Seid ihr im selben WLAN?";
                    hostEp = null; connected = false; info = "";
                }
            }
            else if (now - lastSearch > 1f)
            {
                lastSearch = now;
                var p = Begin(Msg.Search);
                Send(p, new IPEndPoint(IPAddress.Broadcast, Port));
                foreach (var a in Local) { var b = a.GetAddressBytes(); b[3] = 255; Send(p, new IPEndPoint(new IPAddress(b), Port)); }
                offers.RemoveAll(o => now - o.seen > 4f);
            }
            if (mine != null && phase == Phase.Race | phase == Phase.Loading && now - lastState > 1f / 30f)
            {
                lastState = now;
                if (host) { foreach (var e in entries) if (e.ep != null) SendCars(mine, e); }
                else if (connected) { var p = Begin(Msg.State); p.w.Write(seq); p.w.Write((byte)1); WriteCar(p.w, mine[0]); Send(p, hostEp); }
            }
        }

        void SendCars(List<CarState> mine, Entry to)
        {
            var l = new List<CarState>(mine);
            foreach (var c in cars.Values) if (c.id != to.id) l.Add(c);
            for (int i = 0; i < l.Count; i += 8)      // unter 1400 Byte je Paket bleiben
            {
                int n = Mathf.Min(8, l.Count - i);
                var p = Begin(Msg.State); p.w.Write(seq); p.w.Write((byte)n);
                for (int k = 0; k < n; k++) WriteCar(p.w, l[i + k]);
                Send(p, to.ep);
            }
        }

        Packet HostInfo(byte to)
        {
            var p = Begin(Msg.Host); var w = p.w;
            w.Write(to); w.Write((byte)phase); w.Write(seq); w.Write((byte)track); w.Write((byte)laps); w.Write((byte)ai); w.Write(counting); w.Write(timer); w.Write(goTime); w.Write((byte)(nacht ? 1 : abend ? 2 : 0)); w.Write((byte)entries.Count);
            foreach (var e in entries) { w.Write(e.id); w.Write(e.ai); w.Write(e.livery); w.Write(e.loaded); WriteName(w, e.name); WriteName(w, e.car); e.lack.Schreib(w); }
            return p;
        }

        void Gone(Entry e) { entries.Remove(e); cars.Remove(e.id); OnGone?.Invoke(e.id); }

        void Receive()
        {
            for (int k = 0; k < 300 && sock != null; k++)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0); int n;
                try { if (sock.Available <= 0) return; n = sock.ReceiveFrom(buf, ref from); }
                catch (SocketException) { continue; }         // Windows meldet hier unerreichbare Gegenstellen
                catch (ObjectDisposedException) { return; }
                if (loss > 0 && rnd.NextDouble() < loss) continue;
                try { Handle(new BinaryReader(new MemoryStream(buf, 0, n, false)), (IPEndPoint)from); received++; }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException) { }   // kaputtes oder fremdes Paket
            }
        }

        void Handle(BinaryReader r, IPEndPoint from)
        {
            if (r.ReadUInt32() != Magic) return;
            byte proto = r.ReadByte(); var m = (Msg)r.ReadByte();
            float now = Now;
            if (m == Msg.Search && host)
            {
                int humans = 0; foreach (var e in entries) if (!e.ai) humans++;
                var p = Begin(Msg.Offer); WriteName(p.w, me.name); p.w.Write((byte)humans); p.w.Write((byte)track); p.w.Write(phase != Phase.Lobby); Send(p, from); return;
            }
            if (m == Msg.Offer && !host)
            {
                var o = offers.Find(x => x.ep.Equals(from));
                if (o == null) { if (offers.Count >= 12) return; offers.Add(o = new Offer { ep = from }); }
                o.seen = now; o.wrongVersion = proto != Proto;
                if (o.wrongVersion) { o.name = "andere Spielversion"; return; }
                o.name = Clean(ReadName(r)); o.players = r.ReadByte(); o.track = r.ReadByte(); o.racing = r.ReadBoolean(); return;
            }
            if (host)
            {
                var e = entries.Find(x => x.ep != null && x.ep.Equals(from));
                if (m == Msg.Client)
                {
                    if (proto != Proto) { Deny(from, 1); return; }
                    int tk = r.ReadInt32(); string name = Clean(ReadName(r)), car = CarSpecs.Get(ReadName(r)).id; byte liv = r.ReadByte(), loaded = r.ReadByte(); var lack = Lackwahl.Lies(r);
                    if (e == null)
                    {
                        if (phase != Phase.Lobby) { Deny(from, 2); return; }
                        int humans = 0; foreach (var x in entries) if (!x.ai) humans++;
                        if (humans >= MaxHumans) { Deny(from, 3); return; }
                        byte id = 1; while (entries.Exists(x => x.id == id)) id++;
                        entries.Add(e = new Entry { id = id, ep = from });
                    }
                    e.token = tk; e.seen = now; e.name = name; e.loaded = loaded;
                    if (phase == Phase.Lobby) { e.car = car; e.livery = (byte)(liv % Sponsoren.Gesamt); e.lack = lack; }
                }
                else if (m == Msg.State && e != null && proto == Proto)
                {
                    if (r.ReadByte() != seq || r.ReadByte() < 1) return;
                    var c = ReadCar(r); c.id = e.id; e.seen = now; Keep(c);
                }
                else if (m == Msg.Leave && e != null && r.ReadInt32() == e.token) Gone(e);
                return;
            }
            if (hostEp == null || !hostEp.Equals(from) || proto != Proto) return;
            hostSeen = now;
            switch (m)
            {
                case Msg.Deny:
                {
                    byte why = r.ReadByte();
                    if (why == 2) { info = "Das Rennen läuft schon. Du kommst danach automatisch dazu."; break; }
                    error = why == 1 ? "Der Gastgeber hat eine andere Spielversion. Macht beide das Update." : "Die Lobby ist voll."; hostEp = null; connected = false; info = "";
                    break;
                }
                case Msg.Leave: error = "Der Gastgeber hat das Spiel beendet."; hostEp = null; connected = false; info = ""; break;
                case Msg.State:
                {
                    if (r.ReadByte() != seq) return;
                    int n = r.ReadByte(); if (n > 8) return;
                    for (int i = 0; i < n; i++) { var c = ReadCar(r); if (c.id != myId) Keep(c); }
                    break;
                }
                case Msg.Host:
                {
                    byte id = r.ReadByte(); var ph = (Phase)Mathf.Min(2, r.ReadByte()); byte sq = r.ReadByte();
                    int tr = Mathf.Clamp(r.ReadByte(), 0, Tracks.All.Length - 1), lp = Mathf.Clamp(r.ReadByte(), 1, 50), a = r.ReadByte();
                    bool cnt = r.ReadBoolean(); float tm = F(r, 36000), go = F(r, 60); byte na = r.ReadByte(); int n = r.ReadByte(); if (n > MaxCars + 2) return;
                    var l = new List<Entry>();
                    for (int i = 0; i < n; i++)
                    {
                        var e = new Entry { id = r.ReadByte(), ai = r.ReadBoolean(), livery = (byte)(r.ReadByte() % Sponsoren.Gesamt), loaded = r.ReadByte() };
                        e.name = Clean(ReadName(r)); e.car = CarSpecs.Get(ReadName(r)).id; e.lack = Lackwahl.Lies(r); l.Add(e);
                    }
                    myId = id; if (sq != seq) cars.Clear();
                    phase = ph; seq = sq; track = tr; laps = lp; ai = a; counting = cnt; timer = tm; goTime = go; nacht = na == 1; abend = na == 2;
                    if (connected) foreach (var old in entries) if (!l.Exists(x => x.id == old.id)) OnGone?.Invoke(old.id);
                    entries.Clear(); entries.AddRange(l); connected = true; info = "";
                    break;
                }
            }
        }

        void Keep(CarState c)
        {
            if (cars.TryGetValue(c.id, out var o) && (short)(c.tick - o.tick) <= 0) return;     // aelter oder schon bekannt
            cars[c.id] = c;
        }

        void Deny(IPEndPoint to, byte why) { var p = Begin(Msg.Deny); p.w.Write(why); Send(p, to); }

        // ---------------- Gastgeber ----------------
        /// <summary>Rennen ansetzen: KI auffuellen, Startplaetze losen, alle laden lassen.</summary>
        public void HostStart(string aiCarClass, string[] aiNames)
        {
            entries.RemoveAll(e => e.ai);
            var field = CarSpecs.FuerKi(aiCarClass);
            for (int i = 0; i < ai && entries.Count < MaxCars; i++)
                entries.Add(new Entry { id = (byte)(20 + i), ai = true, name = Clean(aiNames[i % aiNames.Length]), car = field[(i + 1) % field.Count].id, livery = (byte)CarSpawner.KiLivery(field[(i + 1) % field.Count].id, -1, i) });
            for (int i = entries.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); (entries[i], entries[j]) = (entries[j], entries[i]); }
            seq = (byte)(seq % 250 + 1); phase = Phase.Loading; counting = false; timer = 0; goTime = 6f + (float)rnd.NextDouble() * 1.4f; cars.Clear(); lastInfo = -9;
        }

        public bool AllLoaded { get { foreach (var e in entries) if (!e.ai && e.loaded != seq) return false; return true; } }
        public void HostGo() { phase = Phase.Race; counting = true; timer = 0; lastInfo = -9; }
        public void HostLobby() { entries.RemoveAll(e => e.ai); phase = Phase.Lobby; counting = false; timer = 0; cars.Clear(); lastInfo = -9; }
    }

    /// <summary>Auto eines anderen Spielers: folgt den empfangenen Daten, bleibt aber ein normaler Koerper (Rempler wirken).</summary>
    public class RemoteDrive
    {
        public NetSession.CarState st;
        public float maxErr, sumErr; public int samples;
        bool first = true;

        public void Step(RaceCar c, float dt)
        {
            var rb = c.rb; rb.useGravity = false;
            if (st == null) { rb.linearVelocity = rb.angularVelocity = Vector3.zero; return; }
            float age = Mathf.Max(0, Time.time - st.recv), a = Mathf.Min(age, 0.35f);
            Vector3 vel = age > 1f ? Vector3.zero : st.vel, ang = age > 0.35f ? Vector3.zero : st.ang;
            Vector3 want = st.pos + st.vel * a;
            var q = Quaternion.AngleAxis(st.ang.magnitude * Mathf.Rad2Deg * a, st.ang.sqrMagnitude > 1e-6f ? st.ang.normalized : Vector3.up) * st.rot;
            Vector3 err = want - rb.position;
            if (!first) { samples++; sumErr += err.magnitude; if (err.magnitude < 8f) maxErr = Mathf.Max(maxErr, err.magnitude); }
            if (first || err.magnitude > 8f)
            {
                first = false;
                rb.position = want; rb.rotation = q; c.transform.SetPositionAndRotation(want, q); rb.linearVelocity = vel; rb.angularVelocity = ang;
            }
            float k = 1f - Mathf.Exp(-dt * 18f);     // nach einem Rempler kurz nachgeben, dann zurueck auf die Spur
            rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, vel + err * 9f, k);
            (q * Quaternion.Inverse(rb.rotation)).ToAngleAxis(out float deg, out var ax);
            if (deg > 180) deg -= 360;
            if (float.IsInfinity(ax.x) || float.IsNaN(ax.x)) { ax = Vector3.up; deg = 0; }
            rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, ang + ax * (deg * Mathf.Deg2Rad * 9f), k);
        }
    }
}
