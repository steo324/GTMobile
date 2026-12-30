using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace GT
{
    /// <summary>Zustand eines Gamepads, Achsen -1..1, Trigger 0..1, Tasten in der Reihenfolge von XInput.</summary>
    public struct PadZustand
    {
        public float lx, ly, rx, ry, lt, rt; public int tasten;
        public const int Hoch = 1, Runter = 2, Links = 4, Rechts = 8, Start = 16, Zurueck = 32, L3 = 64, R3 = 128, LB = 256, RB = 512, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;
    }

    /// <summary>Zugang zu Lenkrad und Gamepad. Windows: DirectInput (Native/MozaFFB.dll) und XInput. Im Selbsttest durch nachgebaute Geraete ersetzt.</summary>
    public class Treiber
    {
        public struct Info { public string name; public int typ; public uint id; public bool ffb, xinput; }

        public virtual int Suchen(out string fehler) { fehler = ""; return 0; }
        public virtual Info Geraet(int i) => default;
        public virtual bool Lies(int i, float[] achsen, byte[] tasten, out int pov) { pov = -1; return false; }
        public virtual int FfbGeraet => -1;
        public virtual void Kraft(float f) { }
        public virtual void Daempfer(float d) { }
        public virtual void Stopp() { }
        public virtual void Ende() { }
        public virtual int Steckzahl() => 0;              // aendert sich beim Ein- und Ausstecken
        public virtual bool Pad(int i, out PadZustand z) { z = default; return false; }
        public virtual void PadMotor(int i, float tief, float hoch) { }
        /// <summary>Mauszeiger bewegen und klicken, damit alle Menues auch mit dem Gamepad gehen.</summary>
        public virtual void Zeiger(float dx, float dy) { }
        public virtual void Klick(bool unten) { }
        public virtual void Rad(int d) { }

        public static Treiber Neu()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return new WindowsTreiber();
#else
            return new Treiber();
#endif
        }
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    public class WindowsTreiber : Treiber
    {
        const string Dll = "MozaFFB";
        [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int FFB_Init(string bevorzugt);
        [DllImport(Dll)] static extern int FFB_FfbDevice();
        [DllImport(Dll)] static extern IntPtr FFB_LastError();
        [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int FFB_DeviceName(int i, StringBuilder buf, int len);
        [DllImport(Dll)] static extern int FFB_DeviceInfo(int i, out int typ, out uint id, out int ffb, out int xinput);
        [DllImport(Dll)] static extern int FFB_HidCount();
        [DllImport(Dll)] static extern int FFB_Poll(int i, [Out] float[] axes, [Out] byte[] buttons, out int pov);
        [DllImport(Dll)] static extern void FFB_SetForce(float f);
        [DllImport(Dll)] static extern void FFB_SetDamper(float c);
        [DllImport(Dll)] static extern void FFB_Stop();
        [DllImport(Dll)] static extern void FFB_Shutdown();

        [StructLayout(LayoutKind.Sequential)] struct XState { public uint paket; public ushort tasten; public byte lt, rt; public short lx, ly, rx, ry; }
        [StructLayout(LayoutKind.Sequential)] struct XMotor { public ushort tief, hoch; }
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint i, out XState s);
        [DllImport("xinput1_4.dll")] static extern uint XInputSetState(uint i, ref XMotor m);

        [StructLayout(LayoutKind.Sequential)] struct Punkt { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] struct Kasten { public int l, o, r, u; }
        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Punkt p);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Kasten r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Punkt p);
        [DllImport("user32.dll")] static extern void mouse_event(uint art, int dx, int dy, int daten, UIntPtr extra);

        bool da, xAus; float restX, restY;

        public override int Suchen(out string fehler)
        {
            fehler = "";
            try
            {
                int n = FFB_Init("MOZA"); da = n >= 0; var p = FFB_LastError(); fehler = p == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(p); return Mathf.Max(0, n);
            }
            catch (Exception e) { da = false; fehler = e.GetType().Name + ": " + e.Message; return 0; }
        }
        public override Info Geraet(int i)
        {
            var sb = new StringBuilder(260); FFB_DeviceName(i, sb, sb.Capacity); FFB_DeviceInfo(i, out int t, out uint id, out int f, out int x);
            return new Info { name = sb.ToString(), typ = t, id = id, ffb = f != 0, xinput = x != 0 };
        }
        public override bool Lies(int i, float[] a, byte[] b, out int pov) { pov = -1; return da && FFB_Poll(i, a, b, out pov) != 0; }
        public override int FfbGeraet => da ? FFB_FfbDevice() : -1;
        public override void Kraft(float f) { if (da) FFB_SetForce(f); }
        public override void Daempfer(float d) { if (da) FFB_SetDamper(d); }
        public override void Stopp() { if (da) FFB_Stop(); }
        public override void Ende() { if (da) { FFB_Stop(); FFB_Shutdown(); } da = false; }
        public override int Steckzahl() { try { return FFB_HidCount(); } catch (Exception) { return 0; } }

        static float Achse(short v) => v >= 0 ? v / 32767f : v / 32768f;
        public override bool Pad(int i, out PadZustand z)
        {
            z = default; if (xAus) return false;
            try
            {
                if (XInputGetState((uint)i, out var s) != 0) return false;
                z = new PadZustand { lx = Achse(s.lx), ly = Achse(s.ly), rx = Achse(s.rx), ry = Achse(s.ry), lt = s.lt / 255f, rt = s.rt / 255f, tasten = s.tasten }; return true;
            }
            catch (Exception) { xAus = true; return false; }      // sehr altes Windows ohne XInput
        }
        public override void PadMotor(int i, float tief, float hoch)
        {
            if (xAus) return; var m = new XMotor { tief = (ushort)(Mathf.Clamp01(tief) * 65535), hoch = (ushort)(Mathf.Clamp01(hoch) * 65535) };
            try { XInputSetState((uint)i, ref m); } catch (Exception) { xAus = true; }
        }

        public override void Zeiger(float dx, float dy)
        {
            var h = GetActiveWindow(); if (h == IntPtr.Zero || !GetCursorPos(out var p) || !GetClientRect(h, out var r)) return;
            var o = new Punkt(); ClientToScreen(h, ref o); restX += dx; restY += dy; int x = (int)restX, y = (int)restY; restX -= x; restY -= y;
            SetCursorPos(Mathf.Clamp(p.x + x, o.x + 2, o.x + r.r - 3), Mathf.Clamp(p.y + y, o.y + 2, o.y + r.u - 3));
        }
        public override void Klick(bool unten) { if (!unten || GetActiveWindow() != IntPtr.Zero) mouse_event(unten ? 2u : 4u, 0, 0, 0, UIntPtr.Zero); }
        public override void Rad(int d) { if (GetActiveWindow() != IntPtr.Zero) mouse_event(0x800, 0, 0, d, UIntPtr.Zero); }
    }
#endif
}
