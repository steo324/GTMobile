using System.Collections;
using System.IO;
using UnityEngine;

namespace GT
{
    /// <summary>Menueseite "Update" und Test dazu ("-selftest -part update", laedt die echte APK von GitHub).</summary>
    public partial class RaceGame
    {
        GameUpdater updater;

        void StartUpdater()
        {
            updater = gameObject.AddComponent<GameUpdater>();
            if (!selfTest && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-screenshots") < 0) updater.AutoCheck();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            updater.LetzterFehler();
#endif
        }

        /// <summary>Hinweis oben im Hauptmenue, nur wenn es etwas Neues gibt.</summary>
        void UpdateBanner()
        {
            if (!updater.Available) return;
            string t = updater.step switch
            {
                GameUpdater.Step.Laedt => $"Update wird geladen … {updater.progress * 100:0} %",
                GameUpdater.Step.Prueft => "Update wird geprüft …",
                GameUpdater.Step.Bereit => $"Update {updater.Short} ist geladen – jetzt installieren",
                _ => $"Neue Version {updater.Short} verfügbar – jetzt aktualisieren"
            };
            if (GUILayout.Button(t, updBtn ??= UpdStyle())) Go(Page.Update);
        }

        GUIStyle updBtn;
        GUIStyle UpdStyle()
        {
            var s = new GUIStyle(btn) { fontStyle = FontStyle.Bold };
            s.normal.background = s.hover.background = s.active.background = MakeTex(new Color(0.16f, 0.55f, 0.28f));
            s.normal.textColor = s.hover.textColor = s.active.textColor = Color.white;
            return s;
        }

        void UpdatePage()
        {
            var u = updater;
            Title("Update");
            GUILayout.Label($"Installiert: {Application.version}", label);
            if (u.Available) GUILayout.Label($"Neu: {u.version.TrimStart('v')}  ({u.size / 1000000f:0} MB)", label);
            GUILayout.Space(8);
            bool android = Application.platform == RuntimePlatform.Android;
            switch (u.step)
            {
                case GameUpdater.Step.Ruhe:
                    if (GUILayout.Button("Nach Updates suchen", btn)) u.CheckNow();
                    break;
                case GameUpdater.Step.Sucht: GUILayout.Label("Suche nach Updates …", label); break;
                case GameUpdater.Step.Aktuell:
                    GUILayout.Label("Du hast die neueste Version.", label);
                    if (GUILayout.Button("Noch einmal suchen", btn)) u.CheckNow();
                    break;
                case GameUpdater.Step.Verfuegbar:
                    if (GUILayout.Button("Herunterladen und installieren", updBtn ??= UpdStyle())) u.Download();
                    if (Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork)
                        GUILayout.Label($"Du bist nicht im WLAN. Der Download verbraucht {u.size / 1000000f:0} MB mobile Daten.", small);
                    break;
                case GameUpdater.Step.Laedt:
                    GUILayout.Label($"Lädt … {u.progress * u.size / 1000000f:0} von {u.size / 1000000f:0} MB", label);
                    Bar(GUILayoutUtility.GetRect(100, 30, GUILayout.ExpandWidth(true)), u.progress, new Color(1f, 0.8f, 0.2f));
                    GUILayout.Space(8);
                    if (GUILayout.Button("Abbrechen", btn)) u.Cancel();
                    break;
                case GameUpdater.Step.Prueft: GUILayout.Label("Prüfe die geladene Datei …", label); break;
                case GameUpdater.Step.Bereit:
                    if (GUILayout.Button("Jetzt installieren", updBtn ??= UpdStyle())) u.Install();
                    break;
                case GameUpdater.Step.Erlaubnis:
                    GUILayout.Label("Android fragt einmalig nach deiner Erlaubnis: Schalte in den Einstellungen \"Installation zulassen\" für das Spiel ein und geh dann zurück. " +
                        "Das Update ist schon geladen.", label);
                    if (GUILayout.Button("Einstellung öffnen", updBtn ??= UpdStyle())) u.OpenPermission();
                    if (GUILayout.Button("Erlaubnis erteilt – installieren", btn)) u.Install();
                    break;
                case GameUpdater.Step.Installiert:
                    if (!android) GUILayout.Label("Das Update wird entpackt. Das Spiel schließt sich gleich und startet neu, das dauert etwa eine Minute. Rekorde und Einstellungen bleiben erhalten.", label);
                    else GUILayout.Label("Bestätige die Installation im Fenster von Android. Das Spiel schließt sich dabei, danach einfach neu öffnen. Rekorde und Einstellungen bleiben erhalten.", label);
                    break;
                case GameUpdater.Step.Fehler:
                    GUILayout.Label(u.error, label);
                    if (File.Exists(u.FilePath) && u.Available) { if (GUILayout.Button("Noch einmal installieren", btn)) u.Install(); }
                    else if (GUILayout.Button("Noch einmal versuchen", btn)) { if (u.Available) u.Download(); else u.CheckNow(); }
                    if (GUILayout.Button("Im Browser herunterladen", btn)) Application.OpenURL(GameUpdater.PageUrl);
                    break;
            }
            if (u.Available && u.notes.Length > 0)
            {
                GUILayout.Space(10);
                GUILayout.Label("Das ist neu", mid);
                GUILayout.Label(u.notes, label);
            }
            GUILayout.Space(10);
            bool auto = PlayerPrefs.GetInt("up.auto", 1) == 1;
            bool now = Toggle(auto, "Beim Start automatisch nach Updates suchen");
            if (now != auto) PlayerPrefs.SetInt("up.auto", now ? 1 : 0);
            GUILayout.Space(10);
        }

        /// <summary>"-selftest -part einspielen -zip Datei": spielt ein Paket wirklich in den eigenen Ordner ein und startet neu.</summary>
        IEnumerator EinspielTest(string[] args)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            updater.startArgumente = "-danach -batchmode -nographics -selftest -part kamera -out nach_update.txt"; yield return updater.InstallRun(Arg(args, "-zip")); L("Update: " + updater.step + " " + updater.error);
#endif
            yield return new WaitForSecondsRealtime(1);
        }

        IEnumerator UpdateTest(System.Action<bool> done)
        {
            bool ok = true;
            void T(string n, bool good, string info = "") { L($"  Update {n}: {(good ? "OK" : "FEHLER")} {info}"); ok &= good; }
            var u = updater; string api = u.api; long real = u.localBuild;
            T("Nummern", GameUpdater.BuildOf("v0.6.26122716") == 26122716 && GameUpdater.BuildOf("0.7.27010100") > GameUpdater.BuildOf("v0.6.26122716")
                && GameUpdater.BuildOf("kaputt") == 0 && GameUpdater.Major("v0.6.26122716") == "0.6");
            u.api = "https://api.github.com/repos/steo324/GTMobile/releases/latest-gibts-nicht";
            yield return u.Check(false); T("falsche Adresse", u.step == GameUpdater.Step.Fehler && !u.Available, u.error);
            yield return u.Check(true); T("stiller Fehler beim Start", u.step == GameUpdater.Step.Ruhe);
            u.api = "https://localhost:9/x";
            yield return u.Check(false); T("kein Netz", u.step == GameUpdater.Step.Fehler, u.error);
            u.api = api;
            u.localBuild = 99999999; yield return u.Check(false); T("schon aktuell", u.step == GameUpdater.Step.Aktuell && !u.Available);
            u.localBuild = 1; if (File.Exists(u.FilePath)) File.Delete(u.FilePath);
            yield return u.Check(false); T("neue Version", u.step == GameUpdater.Step.Verfuegbar && u.size > 1000000 && u.sha.Length == 64, $"{u.version}, {u.size / 1000000} MB");
            if (u.step == GameUpdater.Step.Verfuegbar)
            {
                StartCoroutine(u.DownloadRun(false));
                while (u.step == GameUpdater.Step.Laedt && u.progress < 0.05f) yield return null;
                float at = u.progress; u.Cancel();
                while (u.Busy) yield return null;
                T("Abbrechen", u.step == GameUpdater.Step.Verfuegbar && !File.Exists(u.FilePath), $"bei {at * 100:0} %");
                string sha = u.sha; u.sha = new string('0', 64);
                yield return u.DownloadRun(false); T("falsche Pruefsumme wird abgelehnt", u.step == GameUpdater.Step.Fehler && !File.Exists(u.FilePath), u.error);
                u.sha = sha;
                float t0 = Time.realtimeSinceStartup;
                yield return u.DownloadRun(false); T("Download und Pruefsumme", u.step == GameUpdater.Step.Bereit && File.Exists(u.FilePath), $"{Time.realtimeSinceStartup - t0:0.0} s");
                yield return u.Check(false); T("schon geladen erkannt", u.step == GameUpdater.Step.Bereit);
                using (var f = new FileStream(u.FilePath, FileMode.Open)) { f.Seek(5000, SeekOrigin.Begin); f.WriteByte(77); f.WriteByte(78); }
                yield return u.Check(false); T("veraenderte Datei erkannt", u.step == GameUpdater.Step.Verfuegbar);
                File.Delete(u.FilePath);
            }
            u.localBuild = real;
            done(ok);
        }
    }
}
