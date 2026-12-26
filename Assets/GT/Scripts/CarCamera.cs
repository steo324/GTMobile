using UnityEngine;

namespace GT
{
    public class CarCamera : MonoBehaviour
    {
        public enum Mode { Verfolger, Weit, Motorhaube, Cockpit, Stoßstange }
        public Mode mode = Mode.Verfolger;
        public RaceCar car;
        public float fov = 65f;
        Camera cam;
        CarModel model; RaceCar modelOf;
        Vector3 smoothDir;
        float speedFov;
        Vector3 pos;

        void Awake()
        {
            cam = GetComponent<Camera>();
            mode = (Mode)PlayerPrefs.GetInt("cam.mode", 0);
            fov = PlayerPrefs.GetFloat("cam.fov", fov);
        }

        public void Next()
        {
            mode = (Mode)(((int)mode + 1) % 5);
            PlayerPrefs.SetInt("cam.mode", (int)mode);
        }

        CarModel Model()
        {
            if (model == null || modelOf != car) { modelOf = car; model = car.GetComponentInChildren<CarModel>(); }
            return model;
        }

        public void Snap() { if (car) { smoothDir = car.transform.forward; pos = car.transform.position - smoothDir * 6f + Vector3.up * 2f; } }

        void LateUpdate()
        {
            if (!car) return;
            var t = car.transform;
            Vector3 vel = car.rb.linearVelocity;
            // Tempogefuehl: Sichtfeld waechst mit der Geschwindigkeit
            speedFov = Mathf.Lerp(speedFov, Mathf.Clamp01((vel.magnitude - 15f) / 60f), 1f - Mathf.Exp(-Time.deltaTime * 3f));
            cam.fieldOfView = mode >= Mode.Motorhaube ? fov + 5f + speedFov * 7f : fov + speedFov * 14f;
            switch (mode)
            {
                case Mode.Verfolger:
                case Mode.Weit:
                {
                    float dist = mode == Mode.Weit ? 8.5f : 5.8f;
                    float height = mode == Mode.Weit ? 3.6f : 2.7f;
                    Vector3 want = t.forward;
                    if (vel.magnitude > 3f && Vector3.Dot(vel.normalized, t.forward) > -0.2f) want = Vector3.Lerp(t.forward, vel.normalized, 0.45f);
                    want.y = 0;
                    if (want.sqrMagnitude < 0.01f) want = smoothDir;
                    smoothDir = Vector3.Slerp(smoothDir, want.normalized, 1f - Mathf.Exp(-Time.deltaTime * 5f));
                    Vector3 target = t.position - smoothDir * dist + Vector3.up * height;
                    // nicht in den Boden
                    if (Physics.Raycast(target + Vector3.up * 5f, Vector3.down, out var hit, 10f, ~(1 << 2)))
                        target.y = Mathf.Max(target.y, hit.point.y + 0.8f);
                    pos = Vector3.Lerp(pos, target, 1f - Mathf.Exp(-Time.deltaTime * 12f));
                    transform.position = pos;
                    transform.rotation = Quaternion.LookRotation(t.position + Vector3.up * 0.9f + smoothDir * 5f - pos);
                    break;
                }
                case Mode.Motorhaube:
                {
                    var b = Model() ? model.body : new Bounds(new Vector3(0, 0.6f, 0), new Vector3(1.9f, 1.2f, 4.5f));
                    transform.position = t.TransformPoint(new Vector3(0, Mathf.Clamp(b.max.y * 0.93f, 0.95f, 1.2f), b.max.z * 0.45f));
                    transform.rotation = Quaternion.LookRotation(t.forward, Vector3.Lerp(t.up, Vector3.up, 0.5f));
                    break;
                }
                case Mode.Cockpit:
                    transform.position = t.TransformPoint(Model() ? model.eye : new Vector3(-0.38f, 1.18f, -0.15f));
                    transform.rotation = Quaternion.LookRotation(t.forward, Vector3.Lerp(t.up, Vector3.up, 0.3f));
                    break;
                case Mode.Stoßstange:
                    transform.position = t.TransformPoint(new Vector3(0, 0.55f, Model() ? model.body.max.z - 0.05f : 2.15f));
                    transform.rotation = t.rotation;
                    break;
            }
            cam.nearClipPlane = mode == Mode.Cockpit ? 0.05f : 0.2f;
        }
    }
}
