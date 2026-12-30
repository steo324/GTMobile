using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace GT
{
    /// <summary>
    /// Updates aus dem Spiel: neueste Version bei GitHub erfragen, Paket laden, Groesse und SHA-256 pruefen, Installation starten (Android: APK, Windows: ZIP, siehe GameUpdater.Pc.cs).
    /// Geladen wird nur aus den Releases des eigenen Repos; Android nimmt zusaetzlich nur APKs mit derselben Signatur an.
    /// </summary>
    public partial class GameUpdater : MonoBehaviour
    {
        public enum Step { Ruhe, Sucht, Aktuell, Verfuegbar, Laedt, Prueft, Bereit, Erlaubnis, Installiert, Fehler }

        const string Repo = "steo324/GTMobile";
        public const string PageUrl = "https://github.com/" + Repo + "/releases/latest";
        const string DownloadPrefix = "https://github.com/" + Repo + "/releases/download/";

        [Serializable] class Asset { public string name; public long size; public string digest; public string browser_download_url; }
        [Serializable] class Release { public string tag_name; public string body; public Asset[] assets; }

        public Step step = Step.Ruhe;
        public string error = "", version = "", notes = "";
        public long size;
        public float progress;
        // im Selbsttest veraenderbar
        public string api = "https://api.github.com/repos/" + Repo + "/releases/latest";
        public long localBuild = BuildOf(Application.version);
        [NonSerialized] public string startArgumente = "";      // nur fuer den Test des PC-Updates
        public string sha;
        string url;
        UnityWebRequest load;
        bool cancelled;

        /// <summary>Das passende Paket im Release: APK fuers Handy, ZIP fuer Windows.</summary>
        static string Paket => Application.platform == RuntimePlatform.Android ? ".apk" : "-Windows.zip";
        public string FilePath => Path.Combine(Application.temporaryCachePath, Application.platform == RuntimePlatform.Android ? "update.apk" : "update.zip");
        public bool Available => step >= Step.Verfuegbar && step != Step.Fehler || step == Step.Fehler && url != null;
        public bool Busy => step == Step.Sucht || step == Step.Laedt || step == Step.Prueft || step == Step.Installiert;
        public string Short => Major(version);

        /// <summary>"v0.6.26122716" → 26122716 (steigt mit jedem Build).</summary>
        public static long BuildOf(string v)
        {
            var p = (v ?? "").Trim().TrimStart('v', 'V').Split('.');
            return p.Length >= 3 && long.TryParse(p[p.Length - 1], out long n) ? n : 0;
        }

        /// <summary>"v0.6.26122716" → "0.6".</summary>
        public static string Major(string v)
        {
            var p = (v ?? "").Trim().TrimStart('v', 'V').Split('.');
            return p.Length >= 2 ? p[0] + "." + p[1] : v;
        }

        /// <summary>Beim Spielstart: hoechstens alle 30 Minuten von selbst nachsehen, Fehler (kein Netz) bleiben still.</summary>
        public void AutoCheck()
        {
            if (PlayerPrefs.GetInt("up.auto", 1) == 0 || Application.internetReachability == NetworkReachability.NotReachable) return;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long.TryParse(PlayerPrefs.GetString("up.last", "0"), out long last);
            // eine bekannte neuere Version auch dazwischen wieder anzeigen
            bool known = BuildOf(PlayerPrefs.GetString("up.seen", "")) > localBuild;
            if (!known && now - last < 1800 && now >= last) return;
            PlayerPrefs.SetString("up.last", now.ToString());
            StartCoroutine(Check(true));
        }

        public void CheckNow() { if (!Busy) StartCoroutine(Check(false)); }

        void Fail(string s) { error = s; step = Step.Fehler; }

        public IEnumerator Check(bool quiet)
        {
            step = Step.Sucht; url = null; error = "";
            using var r = UnityWebRequest.Get(api);
            r.timeout = 15;
            r.SetRequestHeader("Accept", "application/vnd.github+json");
            yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success)
            {
                if (quiet) step = Step.Ruhe;
                else Fail(r.responseCode == 403 || r.responseCode == 429 ? "Gerade zu viele Anfragen. Versuch es in einer Stunde noch einmal."
                    : r.responseCode == 404 ? "Keine Version gefunden." : "Keine Verbindung zum Update-Server. Bist du online?");
                yield break;
            }
            Release rel = null;
            try { rel = JsonUtility.FromJson<Release>(r.downloadHandler.text); } catch (Exception) { }
            Asset apk = null;
            if (rel?.assets != null) foreach (var a in rel.assets) if (a.name != null && a.name.EndsWith(Paket)) { apk = a; break; }
            if (apk == null || BuildOf(rel.tag_name) == 0) { if (quiet) step = Step.Ruhe; else Fail("Die Antwort des Update-Servers ist unvollständig."); yield break; }
            PlayerPrefs.SetString("up.seen", rel.tag_name);
            if (BuildOf(rel.tag_name) <= localBuild) { DeleteOld(); step = Step.Aktuell; yield break; }
            if (string.IsNullOrEmpty(apk.browser_download_url) || !apk.browser_download_url.StartsWith(DownloadPrefix, StringComparison.Ordinal)
                || apk.digest == null || !apk.digest.StartsWith("sha256:") || apk.size <= 0)
            { if (quiet) step = Step.Ruhe; else Fail("Das Update lässt sich nicht prüfen und wird deshalb nicht geladen."); yield break; }
            version = rel.tag_name; notes = (rel.body ?? "").Replace("\r", "").Replace("**", "").Replace("\n- ", "\n•  ").Trim();
            if (notes.StartsWith("- ")) notes = "•  " + notes.Substring(2);
            size = apk.size; sha = apk.digest.Substring(7).ToLowerInvariant(); url = apk.browser_download_url;
            // schon vollstaendig geladen (z. B. App wurde beim Erteilen der Erlaubnis beendet)?
            if (File.Exists(FilePath) && new FileInfo(FilePath).Length == size)
            {
                step = Step.Prueft;
                var t = Hash(FilePath);
                while (!t.IsCompleted) yield return null;
                if (!t.IsFaulted && t.Result == sha) { step = Step.Bereit; yield break; }
            }
            step = Step.Verfuegbar;
        }

        void DeleteOld() { try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch (IOException) { } }

        static Task<string> Hash(string file) => Task.Run(() =>
        {
            using var f = File.OpenRead(file);
            using var h = SHA256.Create();
            return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        });

        public void Download() { if (!Busy && url != null) StartCoroutine(DownloadRun(true)); }

        public void Cancel() { if (step == Step.Laedt && load != null) { cancelled = true; load.Abort(); } }

        public IEnumerator DownloadRun(bool thenInstall)
        {
            step = Step.Laedt; progress = 0; error = ""; cancelled = false;
            DeleteOld();
            int sleep = Screen.sleepTimeout;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            bool ok;
            using (load = new UnityWebRequest(url, "GET", new DownloadHandlerFile(FilePath) { removeFileOnAbort = true }, null))
            {
                var op = load.SendWebRequest();
                float stall = 0; ulong lastBytes = 0;
                while (!op.isDone)
                {
                    progress = Mathf.Clamp01(load.downloadedBytes / (float)size);
                    // 30 s ohne neue Daten = Verbindung weg
                    if (load.downloadedBytes != lastBytes) { lastBytes = load.downloadedBytes; stall = 0; } else stall += Time.unscaledDeltaTime;
                    if (stall > 30f) load.Abort();
                    yield return null;
                }
                ok = load.result == UnityWebRequest.Result.Success;
            }
            load = null;
            Screen.sleepTimeout = sleep;
            if (cancelled) { step = Step.Verfuegbar; yield break; }
            if (!ok) { Fail("Der Download ist abgebrochen. Prüfe Internet und freien Speicher (" + size / 1000000 + " MB)."); yield break; }

            step = Step.Prueft; progress = 1;
            Task<string> t = new FileInfo(FilePath).Length == size ? Hash(FilePath) : null;
            while (t != null && !t.IsCompleted) yield return null;
            if (t == null || t.IsFaulted || t.Result != sha) { DeleteOld(); Fail("Die geladene Datei ist beschädigt und wurde gelöscht. Bitte noch einmal laden."); yield break; }
            step = Step.Bereit;
            if (thenInstall) Install();
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject Activity { get { using var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); return p.GetStatic<AndroidJavaObject>("currentActivity"); } }
        const string J = "com.ballistikstudios.gtmobile.AppUpdater";

        public void Install()
        {
            try
            {
                using var c = new AndroidJavaClass(J); using var a = Activity;
                if (!c.CallStatic<bool>("canInstall", a)) { step = Step.Erlaubnis; return; }
                step = Step.Installiert;
                c.CallStatic("install", a, FilePath);
            }
            catch (Exception e) { Debug.LogException(e); Fail("Die Installation konnte nicht starten."); }
        }

        public void OpenPermission()
        {
            try { using var c = new AndroidJavaClass(J); using var a = Activity; c.CallStatic("openPermission", a); }
            catch (Exception e) { Debug.LogException(e); Fail("Die Einstellung ließ sich nicht öffnen."); }
        }

        void Update()
        {
            if (step != Step.Installiert || Time.frameCount % 15 != 0) return;
            using var c = new AndroidJavaClass(J);
            string s = c.CallStatic<string>("state");
            if (s != null && s.StartsWith("error:")) Fail("Nicht installiert: " + s.Substring(6));
        }

        void OnApplicationFocus(bool focus)
        {
            // zurueck aus den Einstellungen: gleich weitermachen, wenn die Erlaubnis da ist
            if (!focus || step != Step.Erlaubnis) return;
            using var c = new AndroidJavaClass(J); using var a = Activity;
            if (c.CallStatic<bool>("canInstall", a)) Install();
        }
#elif UNITY_EDITOR || !UNITY_STANDALONE_WIN
        public void Install() { Application.OpenURL(PageUrl); }
        public void OpenPermission() { }
#endif
    }
}
