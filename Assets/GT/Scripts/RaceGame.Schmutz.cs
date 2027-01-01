using System.Collections;
using UnityEngine;

namespace GT
{
    public partial class RaceGame
    {
        /// <summary>"-selftest -part schmutz -car Id" (mit Grafik): Auto sauber, halb und ganz dreckig von vorn, hinten und die Nase nah (shots/schmutz_*.png); prueft Wirkung, Zeit und Zuwachs.</summary>
        IEnumerator SchmutzTest(string id, System.Action<bool> done)
        {
            bool ok = true; void Muss(bool b, string t) { if (!b) { ok = false; Debug.LogError("Schmutz: " + t); } }
            float s = 0, k = 0; for (int i = 0; i < 4 * 60 * 10; i++) Schmutz.Wachse(ref s, ref k, 50, 0, 0.25f); Muss(s > 0.3f && s < 0.75f && k > 0.1f && k < 0.5f, $"10 min Rennen: Staub {s:0.00}, Steinschlag {k:0.00}"); string info = $"10 min Rennen {s:0.00}/{k:0.00}";
            s = k = 0; for (int i = 0; i < 4 * 20; i++) Schmutz.Wachse(ref s, ref k, 20, 0.8f, 0.25f); Muss(s > 0.4f && s < 0.95f, $"20 s Wiese: Staub {s:0.00}"); info += $", 20 s Wiese {s:0.00}/{k:0.00}";
            s = k = 0; for (int i = 0; i < 400; i++) Schmutz.Wachse(ref s, ref k, 0, 1, 0.25f); Muss(s == 0 && k == 0, "wird im Stand dreckig");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                string dir = System.IO.Path.Combine(Application.dataPath, "..", "shots"); System.IO.Directory.CreateDirectory(dir); if (!studio) BuildStudio(); umwelt.StudioSofort(); Shader.SetGlobalVector("_GTSpiegelW", new Vector4(0, 1, 0, 0));
                const int W = 1000, H = 560; var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; var t = new Texture2D(W * 3, H * 3, TextureFormat.RGB24, false); var anteil = new float[3]; var winkel = new[] { 35f, 215f, 4f }; var zeit = new float[3]; var sauber = new Color32[3][]; var eins = new Texture2D(W, H, TextureFormat.RGB24, false);
                ShowInStudio(id, 0); studioCam.fieldOfView = 26; var da = studioCar.GetComponent<Schmutz>() ?? studioCar.AddComponent<Schmutz>();
                for (int z = 0; z < 3; z++)
                {
                    da.staub = z * 0.5f; da.schlag = z * 0.4f; da.Zeige();
                    for (int w = 0; w < 3; w++)
                    {
                        studioCam.fieldOfView = w == 2 ? 7 : 26; if (w == 2) studioCar.transform.localPosition += new Vector3(0, 0.35f, 0); RenderStudio(rt, winkel[w]); if (w == 2) studioCar.transform.localPosition -= new Vector3(0, 0.35f, 0); studioCam.fieldOfView = 26; RenderTexture.active = rt; eins.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.ReadPixels(new Rect(0, 0, W, H), W * w, H * (2 - z)); RenderTexture.active = null;
                        var px = eins.GetPixels32(); if (z == 0) { sauber[w] = px; continue; } int n = 0; for (int i = 0; i < px.Length; i++) if (Mathf.Abs(px[i].r - sauber[w][i].r) + Mathf.Abs(px[i].g - sauber[w][i].g) + Mathf.Abs(px[i].b - sauber[w][i].b) > 24) n++; anteil[z] += n / (float)px.Length / 3;
                    }
                    float best = 1e9f; for (int v = 0; v < 3; v++) { RenderTexture.active = rt; eins.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); float t0 = Time.realtimeSinceStartup; for (int i = 0; i < 60; i++) RenderStudio(rt, 35); RenderTexture.active = rt; eins.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); best = Mathf.Min(best, (Time.realtimeSinceStartup - t0) / 60 * 1000); } zeit[z] = best;
                }
                RenderTexture.active = null; t.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"schmutz_{id}.png"), t.EncodeToPNG()); studioCam.targetTexture = null; studioCam.fieldOfView = 30; Destroy(t); Destroy(eins); rt.Release();
                Muss(anteil[2] > anteil[1] && anteil[2] > 0.02f, $"kaum zu sehen ({anteil[1]:0.000} / {anteil[2]:0.000})"); Muss(zeit[2] < zeit[0] + 0.5f, $"zu langsam: {zeit[0]:0.00} -> {zeit[2]:0.00} ms"); info += $", veraenderte Bildpunkte {anteil[1] * 100:0.0} / {anteil[2] * 100:0.0} %, {zeit[0]:0.00} / {zeit[1]:0.00} / {zeit[2]:0.00} ms";
            }
            Debug.Log($"[Schmutz] {id}: {info}: {(ok ? "OK" : "FEHLER")}"); yield return null; done(ok);
        }
    }
}
