using UnityEngine;

namespace GT
{
    /// <summary>
    /// Fuenf Kameras. Alle lassen sich mit dem Finger drehen (Verfolger: um das Auto, sonst Kopf drehen) und zoomen;
    /// waehrend der Fahrt schwenkt die Kamera nach kurzer Zeit wieder nach vorn. Sitz im Cockpit einstellbar.
    /// </summary>
    public class CarCamera : MonoBehaviour
    {
        public enum Mode { Verfolger, Weit, Motorhaube, Cockpit, Stoßstange }
        public Mode mode = Mode.Verfolger;
        public RaceCar car;
        public float fov = 65f;
        public float seatUp, seatFwd;         // Sitzverstellung (m)
        public float zoom = 1f;               // Abstand der Verfolgerkameras
        public bool autoReturn = true;
        public float yaw, pitch;              // Umsehen (Grad), 0 = nach vorn
        const float ReturnDelay = 1.2f, HeadGap = 0.07f;
        float idle;
        Camera cam;
        public static CarCamera Haupt;
        CarModel model; RaceCar modelOf;
        Vector3 smoothDir;
        public Vector3 g; public float wackeln, aktion = 1f;     // Fliehkraft und Erschuetterung aus Gefuehl.cs; aktion 0 = ruhige Kamera, 1 = aggressiv
        float speedFov, roll;
        Vector3 pos;

        void Awake()
        { Haupt = this;
            cam = GetComponent<Camera>();
            mode = (Mode)PlayerPrefs.GetInt("cam.mode", 0);
            fov = PlayerPrefs.GetFloat("cam.fov", fov);
            seatUp = PlayerPrefs.GetFloat("cam.seatUp", 0);
            seatFwd = PlayerPrefs.GetFloat("cam.seatFwd", 0);
            zoom = PlayerPrefs.GetFloat("cam.zoom", 1f);
            autoReturn = PlayerPrefs.GetInt("cam.return", 1) == 1;
            aktion = PlayerPrefs.GetFloat("cam.aktion", 1f);
        }

        public void Save()
        {
            PlayerPrefs.SetInt("cam.mode", (int)mode);
            PlayerPrefs.SetFloat("cam.fov", fov);
            PlayerPrefs.SetFloat("cam.seatUp", seatUp);
            PlayerPrefs.SetFloat("cam.seatFwd", seatFwd);
            PlayerPrefs.SetFloat("cam.zoom", zoom);
            PlayerPrefs.SetInt("cam.return", autoReturn ? 1 : 0);
            PlayerPrefs.SetFloat("cam.aktion", aktion);
        }

        public void Defaults()
        {
            fov = 65f; seatUp = seatFwd = 0; zoom = 1f; aktion = 1f; autoReturn = true; yaw = pitch = 0;
            Save();
        }

        public void Next() => Set((Mode)(((int)mode + 1) % 5));
        public void Set(Mode m) { mode = m; yaw = pitch = 0; PlayerPrefs.SetInt("cam.mode", (int)mode); }

        public bool Orbit => mode <= Mode.Weit;

        /// <summary>Wischen (Anteil der Bildschirmhoehe) und Zoomfaktor anwenden; einmal je Bild aufrufen.</summary>
        public void Look(Vector2 swipe, float zoomBy, bool active, float dt)
        {
            yaw = Mathf.DeltaAngle(0, yaw + swipe.x * 170f);
            pitch -= swipe.y * 110f;
            if (Orbit) pitch = Mathf.Clamp(pitch, -18f, 55f);
            else { yaw = Mathf.Clamp(yaw, -160f, 160f); pitch = Mathf.Clamp(pitch, -50f, 50f); }
            if (zoomBy != 1f)
            {
                if (Orbit) zoom = Mathf.Clamp(zoom / zoomBy, 0.6f, 2.2f);
                else fov = Mathf.Clamp(fov / zoomBy, 45f, 95f);
                Save();
            }
            idle = active ? 0 : idle + dt;
            if (autoReturn && !active && idle > ReturnDelay && car && car.rb.linearVelocity.sqrMagnitude > 25f)
            {
                float k = Mathf.Exp(-dt * 4f);
                yaw = Mathf.Abs(yaw) < 0.05f ? 0 : yaw * k;
                pitch = Mathf.Abs(pitch) < 0.05f ? 0 : pitch * k;
            }
        }

        CarModel Model()
        {
            if (model == null || modelOf != car) { modelOf = car; model = car.GetComponentInChildren<CarModel>(); }
            return model;
        }

        /// <summary>Augenpunkt mit Sitzverstellung, immer unter dem Dach.</summary>
        public Vector3 Eye()
        {
            var m = Model();
            if (!m) return new Vector3(-0.38f, 1.18f + seatUp, -0.15f + seatFwd);
            Vector3 e = m.eye + new Vector3(0, seatUp, seatFwd);
            e.y = Mathf.Min(e.y, Mathf.Max(m.eye.y - 0.1f, m.RoofAt(seatFwd) - HeadGap));
            return e;
        }

        public void Snap() { yaw = pitch = 0; if (car) { smoothDir = car.transform.forward; pos = car.transform.position - smoothDir * 6f + Vector3.up * 2f; } }

        void LateUpdate()
        {
            if (!car) return;
            var t = car.transform;
            Vector3 vel = car.rb.linearVelocity;
            // Tempogefuehl: Sichtfeld waechst mit der Geschwindigkeit
            speedFov = Mathf.Lerp(speedFov, Mathf.Clamp01((vel.magnitude - 15f) / 60f), 1f - Mathf.Exp(-Time.deltaTime * 3f));
            cam.fieldOfView = Mathf.Min(105f, mode >= Mode.Motorhaube ? fov + 5f + speedFov * Mathf.Lerp(7f, 17f, aktion) : fov + speedFov * Mathf.Lerp(14f, 25f, aktion));
            float dtg = Time.deltaTime; roll = Mathf.Lerp(roll, Mathf.Clamp(g.x, -2.5f, 2.5f) * aktion, 1 - Mathf.Exp(-dtg * 6));
            var head = Quaternion.Euler(pitch, yaw, 0);
            switch (mode)
            {
                case Mode.Verfolger:
                case Mode.Weit:
                {
                    // tief und nah am Heck; beim Beschleunigen zieht das Auto davon, beim Bremsen kommt es naeher
                    float dist = (mode == Mode.Weit ? 8.5f : Mathf.Lerp(5.8f, 5.1f, aktion)) * zoom * (1 + Mathf.Clamp(g.z, -1.6f, 1.2f) * 0.07f * aktion);
                    float height = (mode == Mode.Weit ? 3.6f : Mathf.Lerp(2.7f, 1.95f, aktion)) * Mathf.Lerp(1f, zoom, 0.8f);
                    Vector3 want = t.forward;
                    if (vel.magnitude > 3f && Vector3.Dot(vel.normalized, t.forward) > -0.2f) want = Vector3.Lerp(t.forward, vel.normalized, 0.45f);
                    want.y = 0;
                    if (want.sqrMagnitude < 0.01f) want = smoothDir;
                    smoothDir = Vector3.Slerp(smoothDir, want.normalized, 1f - Mathf.Exp(-Time.deltaTime * 5f));
                    // um das Auto drehen: Winkel zur Seite und nach oben
                    Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * smoothDir;
                    float el = Mathf.Atan2(height, dist) + pitch * Mathf.Deg2Rad, len = Mathf.Sqrt(dist * dist + height * height);
                    Vector3 target = t.position - dir * (Mathf.Cos(el) * len) + Vector3.up * (Mathf.Sin(el) * len);
                    // Haeuser, Bruecken und Tunnel der Stadt: vor der Wand bleiben
                    Vector3 kopf0 = t.position + Vector3.up * 1.3f, weg0 = target - kopf0; float wand = 1; if (Physics.SphereCast(kopf0, 0.35f, weg0.normalized, out var hw, weg0.magnitude, 1 << TrackBuilder.HausEbene)) { wand = Mathf.Max(0.12f, hw.distance / weg0.magnitude); target = kopf0 + weg0 * wand; }
                    // nicht in den Boden
                    if (Physics.Raycast(target + Vector3.up * 5f, Vector3.down, out var hit, 10f, ~(1 << 2)))
                        target.y = Mathf.Max(target.y, hit.point.y + 0.8f);
                    // beim Umsehen (auch in der Pause) direkt folgen
                    bool free = yaw != 0 || pitch != 0;
                    pos = Time.timeScale == 0 ? target : Vector3.Lerp(pos, target, 1f - Mathf.Exp(-Time.deltaTime * (free ? 25f : 12f)));
                    if (wand < 1) { var zuA = pos - kopf0; if (zuA.sqrMagnitude > (target - kopf0).sqrMagnitude) pos = kopf0 + zuA.normalized * (target - kopf0).magnitude; }
                    transform.position = pos;
                    // gerade nach vorn blickt die Kamera voraus, zur Seite gedreht aufs Auto
                    float ahead = 5f * Mathf.Clamp01(1f - Mathf.Abs(yaw) / 60f) * Mathf.Clamp01(1f - Mathf.Abs(pitch) / 40f);
                    transform.rotation = Quaternion.LookRotation(t.position + Vector3.up * 0.9f + smoothDir * ahead - pos) * Quaternion.Euler(0, 0, -roll * 1.7f);
                    break;
                }
                case Mode.Motorhaube:
                {
                    var b = Model() ? model.body : new Bounds(new Vector3(0, 0.6f, 0), new Vector3(1.9f, 1.2f, 4.5f));
                    transform.position = t.TransformPoint(new Vector3(0, Mathf.Clamp(b.max.y * 0.93f, 0.95f, 1.2f), b.max.z * 0.45f));
                    transform.rotation = Quaternion.LookRotation(t.forward, Vector3.Lerp(t.up, Vector3.up, 0.5f)) * head;
                    break;
                }
                case Mode.Cockpit:
                {
                    // der Kopf wird in Kurven nach aussen, beim Bremsen nach vorn gedrueckt
                    var kopf = new Vector3(-roll * 0.022f, -Mathf.Abs(roll) * 0.004f, -Mathf.Clamp(g.z, -2.5f, 1.5f) * 0.024f * aktion);
                    transform.position = t.TransformPoint(Eye() + kopf);
                    transform.rotation = Quaternion.LookRotation(t.forward, Vector3.Lerp(t.up, Vector3.up, 0.3f)) * Quaternion.Euler(2f + pitch - Mathf.Clamp(g.z, -2.5f, 1.5f) * 1.1f * aktion, yaw + roll * 1.3f, -roll * 1.5f);
                    break;
                }
                case Mode.Stoßstange:
                    transform.position = t.TransformPoint(new Vector3(0, 0.55f, Model() ? model.body.max.z - 0.05f : 2.15f));
                    transform.rotation = t.rotation * head;
                    break;
            }
            // Erschuetterung: Curbs, Stoesse, hohes Tempo
            float s = wackeln * aktion;
            if (s > 0.002f && Time.timeScale > 0)
            {
                float z = Time.time * 23f; float N(float o) => (Mathf.PerlinNoise(z, o) - 0.5f) * 2;
                bool innen = mode >= Mode.Motorhaube; float weg = innen ? 0.013f : 0.075f, dreh = innen ? 1.25f : 0.95f;
                transform.position += t.TransformVector(new Vector3(N(1.3f) * 0.6f, N(7.7f), 0)) * (weg * s);
                transform.rotation *= Quaternion.Euler(N(3.1f) * dreh * s, N(11.9f) * dreh * 0.5f * s, N(17.3f) * dreh * 1.2f * s);
            }
            cam.nearClipPlane = mode == Mode.Cockpit ? 0.05f : 0.2f;
        }
    }
}
