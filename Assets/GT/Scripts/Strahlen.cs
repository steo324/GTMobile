using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GT
{
    /// <summary>
    /// Volumetrisches Licht: eigene kleine Sonnenkarte der Baeume um die Kamera (nur neu, wenn sie sich bewegt hat) und ein Raster im
    /// Sichtkegel, das je Bild das sichtbare Sonnenlicht im Dunst aufsummiert. Landschaft und Himmel lesen es in GTStrahl.cginc.
    /// </summary>
    public class Strahlen : MonoBehaviour
    {
        public bool an = true; public int kartenNeu;
        const float Halb = 175f; const int Schritte = 6; const float Reichweite = 240f, Dichte = 0.0115f;
        Material mat, matZ; RenderTexture karte, karteNeu, raster, zellen; Vector3 mitteNeu; int schritt = -1; Vector3 rx, ry; CommandBuffer cb; Vector3 mitte; Landschaft fuer; int stufe = -1, zx, zy, scheiben;
        Umwelt umwelt; readonly Dictionary<Texture, MaterialPropertyBlock> bloecke = new Dictionary<Texture, MaterialPropertyBlock>();

        public void Init(Umwelt u)
        {
            umwelt = u; mat = new Material(Resources.Load<Material>("ShaderRefs/Strahlen")) { enableInstancing = true }; matZ = new Material(mat) { enableInstancing = true }; cb = new CommandBuffer { name = "Lichtstrahlen" };
            Camera.onPreCull += Vor;
        }
        void OnDestroy() { Camera.onPreCull -= Vor; if (karte) { karte.Release(); karteNeu.Release(); } if (raster) raster.Release(); if (zellen) zellen.Release(); }

        public void Neu() { stufe = -1; }

        void Vor(Camera c)
        {
            if (c != Camera.main) return;
            var l = Landschaft.Aktuell; int st = Grafik.Stufe;
            if (!an || st == 0 || !l || umwelt.studio) { Shader.SetGlobalVector("_GTStrahlMass", Vector4.zero); return; }
            if (st != stufe)
            {
                stufe = st; zx = st == 1 ? 72 : st == 2 ? 112 : 160; zy = st == 1 ? 40 : st == 2 ? 63 : 90; scheiben = st == 1 ? 24 : st == 2 ? 32 : 48;
                if (karte) { karte.Release(); Destroy(karte); karteNeu.Release(); Destroy(karteNeu); raster.Release(); Destroy(raster); zellen.Release(); Destroy(zellen); }
                int n = st == 1 ? 512 : 1024; var f = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf) ? RenderTextureFormat.RHalf : RenderTextureFormat.ARGBHalf;
                var fr = Umwelt.Nacht ? RenderTextureFormat.ARGBHalf : f;       // nachts farbig: Mond, Scheinwerfer, Masten
                karte = new RenderTexture(n, n, 16, f, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                raster = new RenderTexture(zx * 8, zy * (scheiben / 8), 0, fr, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                zellen = new RenderTexture(raster.descriptor) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                karteNeu = new RenderTexture(karte.descriptor) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                karte.Create(); karteNeu.Create(); raster.Create(); zellen.Create(); fuer = null;
            }
            var t = c.transform; Vector3 ort = t.position, s = Umwelt.ZurSonne; cb.Clear();
            // Neue Karte entsteht ueber mehrere Bilder in karteNeu; Mittelpunkt ist die Kamera selbst, Drehen kostet also nichts
            bool sofort = fuer != l || (ort - mitte).sqrMagnitude > 90 * 90;
            if (sofort || schritt < 0 && (ort - mitte).sqrMagnitude > 25 * 25)
            {
                fuer = l; mitteNeu = ort; schritt = 0; kartenNeu++;
                var dreh = Quaternion.LookRotation(-s); rx = dreh * Vector3.right; ry = dreh * Vector3.up;
                var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(mitteNeu + s * 300, dreh, Vector3.one).inverse;
                matZ.SetMatrix("_SonnenVP", GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-Halb, Halb, -Halb, Halb, 1, 700), true) * view); matZ.SetVector("_SonnenMitte", mitteNeu);
                cb.SetRenderTarget(karteNeu); cb.ClearRenderTarget(true, true, new Color(-1000, 0, 0, 0));
            }
            while (schritt >= 0)
            {
                cb.SetRenderTarget(karteNeu); l.ZeichneSonnenkarte(cb, matZ, mitteNeu, Halb * 1.42f, bloecke, schritt, Schritte);
                if (++schritt == Schritte)
                {
                    schritt = -1; (karte, karteNeu) = (karteNeu, karte); mitte = mitteNeu;
                    mat.SetVector("_SonnenMitte", mitte); mat.SetVector("_SonnenX", rx / Halb); mat.SetVector("_SonnenY", ry / Halb);
                }
                if (!sofort) break;
            }
            float ty = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad), tx = ty * c.aspect; var fa = Umwelt.SonneFarbe;
            Shader.SetGlobalVector("_GTStrahlMass", new Vector4(scheiben, Reichweite, 1f / zx, 1f / zy)); Shader.SetGlobalVector("_GTStrahlOrt", ort);
            Shader.SetGlobalVector("_GTStrahlX", t.right / tx); Shader.SetGlobalVector("_GTStrahlY", t.up / ty); Shader.SetGlobalVector("_GTStrahlZ", t.forward);
            Shader.SetGlobalVector("_GTStrahlFarbe", new Vector4(fa.r, fa.g, fa.b, Dichte));
            mat.SetTexture("_SonnenKarte", karte); mat.SetVector("_Pixel", new Vector4(zx, zy, 0, 0));
            mat.SetTexture("_Zellen", zellen); mat.SetFloat("_LampDunst", 0.0062f);
            cb.SetRenderTarget(zellen); cb.DrawProcedural(Matrix4x4.identity, mat, 1, MeshTopology.Triangles, 3);
            cb.SetRenderTarget(raster); cb.DrawProcedural(Matrix4x4.identity, mat, 2, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(cb); Shader.SetGlobalTexture("_GTStrahl", raster);
        }

        /// <summary>Letzte Scheibe: kleinster und groesster Wert (Test: Licht und Schatten muessen vorkommen).</summary>
        public Vector2 Spanne()
        {
            var alt = RenderTexture.active; RenderTexture.active = raster; var t = new Texture2D(raster.width, raster.height, TextureFormat.RGBAFloat, false, true); t.ReadPixels(new Rect(0, 0, raster.width, raster.height), 0, 0); RenderTexture.active = alt;
            var p = t.GetPixels(); int w = t.width, h = t.height; Destroy(t); float a = 1e9f, b = -1e9f;
            for (int y = 0; y < zy; y++) for (int x = w - zx; x < w; x++) { float v = p[(h - zy + y) * w + x].r; if (float.IsNaN(v)) return new Vector2(-1, -1); a = Mathf.Min(a, v); b = Mathf.Max(b, v); }
            return new Vector2(a, b);
        }
    }
}
