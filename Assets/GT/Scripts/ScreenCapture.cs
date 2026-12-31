using System.IO;
using UnityEngine;

namespace GT
{
    /// <summary>Bilder der Selbsttests: mit Fenster wie gewohnt vom Bildschirm, ohne Fenster (-batchmode, z. B. bei gesperrtem PC) direkt aus der Kamera, dann ohne Anzeigen.</summary>
    static class ScreenCapture
    {
        public static void CaptureScreenshot(string pfad)
        {
            if (!Application.isBatchMode) { UnityEngine.ScreenCapture.CaptureScreenshot(pfad); return; }
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var go = new GameObject("Bild"); go.AddComponent<KameraBild>().pfad = pfad;
        }
    }

    /// <summary>Wartet auf das Ende von LateUpdate, damit Kamera und Auto zusammenpassen.</summary>
    [DefaultExecutionOrder(32000)]
    class KameraBild : MonoBehaviour
    {
        public string pfad;
        /// <summary>Millisekunden je vollstaendig gezeichnetem Bild in 2340x1080 (Grafikkarte abgewartet), auch ohne Fenster.</summary>
        public static float Zeit(Camera c, int n)
        {
            var rt = RenderTexture.GetTemporary(2340, 1080, 24, RenderTextureFormat.ARGB32); var t = new Texture2D(1, 1, TextureFormat.RGB24, false); var alt = c.targetTexture; var akt = RenderTexture.active; float t0 = 0;
            c.targetTexture = rt;
            for (int i = -4; i < n; i++) { if (i == 0) t0 = Time.realtimeSinceStartup; c.Render(); RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); }
            float ms = (Time.realtimeSinceStartup - t0) * 1000 / n; c.targetTexture = alt; RenderTexture.active = akt; Destroy(t); RenderTexture.ReleaseTemporary(rt); return ms;
        }
        void LateUpdate()
        {
            Destroy(gameObject); var c = Camera.main; if (!c) return;
            const int w = 1280, h = 720; var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32); var alt = c.targetTexture; var akt = RenderTexture.active;
            c.targetTexture = rt; c.Render(); c.targetTexture = alt;
            RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); RenderTexture.active = akt;
            File.WriteAllBytes(pfad, t.EncodeToPNG()); Destroy(t); RenderTexture.ReleaseTemporary(rt);
        }
    }
}
