using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SeasonsOfGrooves
{
    /// Kamera bebas gaya Tiny Glade di atas Cinemachine 3: Main Camera + CinemachineBrain <- CinemachineCamera.
    /// Gerakan dihitung sendiri sebagai POSE kamera (posisi + yaw + pitch) dengan peredam halus, lalu pose itu
    /// ditulis ke transform CinemachineCamera. Cinemachine tetap mengurus Brain, blending, dan ekstensi
    /// (mis. CinemachineDeoccluder agar kamera tidak tembus terrain). Target Follow/LookAt = "Camera Focus",
    /// yaitu titik tanah di tengah layar.
    ///
    ///   Klik kanan + seret : putar & miringkan di sekitar titik tanah di bawah kursor (titik itu tidak bergeser di layar)
    ///   Scroll             : zoom mendekat/menjauh ke titik tanah di bawah kursor
    ///   Klik tengah + seret: "pegang" tanah dan geser (titik di bawah kursor menempel ke kursor)
    ///   WASD / panah       : geser     Shift: lebih cepat     Q / E: putar di sekitar tengah layar     Spasi: ke roh
    public class FreeCamController : MonoBehaviour
    {
        GameConfig cfg;
        HexGrid grid;
        TerrainHexBinder terrain;
        Transform spirit;
        Camera cam;
        Transform focus;
        CinemachineCamera vcam;

        // Pose TARGET (diubah input) dan pose HALUS (dikirim ke Cinemachine).
        Vector3 tPos, pos, posVel;
        float tYaw, yaw, yawVel, tPitch, pitch, pitchVel;

        Vector3 centerGround;          // titik tanah di tengah layar (dari pose target)
        float centerDist = 30f;        // jarak kamera ke titik itu
        bool orbiting, grabbing;
        Vector3 orbitPivot, grabPoint;

        public CinemachineCamera VirtualCamera => vcam;
        /// Titik tanah di tengah layar (diangkat sedikit). Dipakai cuaca dan target Cinemachine.
        public Transform Focus => focus;

        public void Init(GameConfig config, HexGrid hexGrid, TerrainHexBinder terrainBinder,
                         Transform followSpirit, CinemachineCamera existing)
        {
            cfg = config; grid = hexGrid; terrain = terrainBinder; spirit = followSpirit;

            cam = Camera.main;
            if (!cam)
            {
                Debug.LogWarning("[SeasonsOfGrooves] Tidak ada Main Camera (tag MainCamera). Kamera bebas dimatikan.");
                enabled = false;
                return;
            }
            if (!cam.GetComponent<CinemachineBrain>()) cam.gameObject.AddComponent<CinemachineBrain>();

            focus = new GameObject("Camera Focus").transform;
            focus.SetParent(transform, false);

            if (existing)
            {
                vcam = existing;
                // Pose dikendalikan skrip ini; komponen prosedural bawaan (Orbital Follow, dll.) akan menimpanya.
                foreach (var c in vcam.GetComponents<CinemachineComponentBase>())
                    if (c.enabled) { c.enabled = false; Debug.Log($"[SeasonsOfGrooves] {c.GetType().Name} pada kamera dimatikan (pose dikendalikan FreeCamController)."); }
            }
            else
            {
                var go = new GameObject("Free Cam (Cinemachine)");
                go.transform.SetParent(transform, false);
                vcam = go.AddComponent<CinemachineCamera>();
            }
            vcam.Follow = focus;
            vcam.LookAt = focus;

            if (cfg.camFieldOfView > 1f)
            {
                var lens = vcam.Lens;
                lens.FieldOfView = cfg.camFieldOfView;
                vcam.Lens = lens;
            }

            // Pose awal: menghadap petak tengah dari belakang-atas.
            float dist = Mathf.Clamp(grid.WorldRadius * 1.2f, cfg.camMinRadius, cfg.camMaxRadius);
            tPitch = pitch = Mathf.Clamp(cfg.camStartPitch, cfg.camMinPitch, cfg.camMaxPitch);
            tYaw = yaw = 0f;
            tPos = grid.AnchorPosition - Quaternion.Euler(tPitch, tYaw, 0f) * Vector3.forward * dist;
            ConstrainTarget();
            pos = tPos;
            ApplyPose();
        }

        // ------------------------------------------------------------ save / load
        public CameraSave Capture() => new CameraSave { position = tPos, yaw = tYaw, pitch = tPitch };

        public void Restore(CameraSave d)
        {
            if (!vcam || d.position.sqrMagnitude < 1e-6f) return;
            tPos = d.position; tYaw = yaw = d.yaw;
            tPitch = pitch = Mathf.Clamp(d.pitch, cfg.camMinPitch, cfg.camMaxPitch);
            posVel = Vector3.zero; yawVel = pitchVel = 0f;
            orbiting = grabbing = false;
            ConstrainTarget();
            pos = tPos;
            ApplyPose();
        }

        // ------------------------------------------------------------ input
        void Update()
        {
            if (!vcam || !cam) return;
            float dt = Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            Quaternion rot = Quaternion.Euler(tPitch, tYaw, 0f);

            if (mouse != null)
            {
                Vector2 mp = mouse.position.ReadValue();
                Vector2 md = mouse.delta.ReadValue();

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) Zoom(scroll, mp, rot);

                if (mouse.rightButton.wasPressedThisFrame) BeginOrbit(mp, rot);
                if (!mouse.rightButton.isPressed) orbiting = false;
                if (orbiting) RotateAbout(orbitPivot, md.x * cfg.camOrbitSpeed, -md.y * cfg.camOrbitSpeed);

                if (mouse.middleButton.wasPressedThisFrame) BeginGrab(mp, rot);
                if (!mouse.middleButton.isPressed) grabbing = false;
                if (grabbing) Grab(mp);
            }

            if (kb != null)
            {
                float mx = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                float mz = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                if (mx != 0f || mz != 0f)
                {
                    Quaternion flat = Quaternion.Euler(0f, tYaw, 0f);
                    Vector3 move = flat * Vector3.forward * mz + flat * Vector3.right * mx;
                    float speed = cfg.camPanSpeed * (kb.leftShiftKey.isPressed ? cfg.camFastMultiplier : 1f)
                                  * Mathf.Max(0.3f, centerDist / 30f);
                    tPos += move.normalized * (speed * dt) * Mathf.Min(1f, move.magnitude);
                }

                float turn = (kb.eKey.isPressed ? 1f : 0f) - (kb.qKey.isPressed ? 1f : 0f);
                if (turn != 0f) RotateAbout(centerGround, turn * cfg.camKeyRotateSpeed * dt, 0f);

                if (kb.spaceKey.wasPressedThisFrame && spirit)
                {
                    Vector3 s = spirit.position - centerGround; s.y = 0f;
                    tPos += s;
                }
            }

            ConstrainTarget();
            SmoothAndApply(dt);
        }

        // ------------------------------------------------------------ operasi pose
        /// Putar seluruh pose secara kaku di sekitar `pivot`: titik itu tetap di posisi layar yang sama.
        void RotateAbout(Vector3 pivot, float dYaw, float dPitch)
        {
            if (Mathf.Abs(dYaw) > 1e-5f)
            {
                tPos = pivot + Quaternion.AngleAxis(dYaw, Vector3.up) * (tPos - pivot);
                tYaw += dYaw;
            }
            if (Mathf.Abs(dPitch) > 1e-5f)
            {
                float np = Mathf.Clamp(tPitch + dPitch, cfg.camMinPitch, cfg.camMaxPitch);
                float applied = np - tPitch;
                if (Mathf.Abs(applied) > 1e-5f)
                {
                    Vector3 right = Quaternion.Euler(0f, tYaw, 0f) * Vector3.right;
                    tPos = pivot + Quaternion.AngleAxis(applied, right) * (tPos - pivot);
                    tPitch = np;
                }
            }
        }

        void BeginOrbit(Vector2 mp, Quaternion rot)
        {
            Vector3 p;
            bool ok = cfg.camOrbitAroundCursor
                ? GroundHit(PoseRay(tPos, rot, mp), out p)
                : GroundHit(new Ray(tPos, rot * Vector3.forward), out p);
            orbitPivot = ok ? p : centerGround;
            orbiting = true;
        }

        void Zoom(float scroll, Vector2 mp, Quaternion rot)
        {
            // < 1 = mendekat. Kamera bergerak sepanjang sinar kursor, jadi titik di bawah kursor tidak bergeser.
            float factor = Mathf.Clamp(1f - Mathf.Clamp(scroll * 0.01f, -2f, 2f) * cfg.camZoomSpeed, 0.5f, 1.5f);
            Ray ray = cfg.camZoomToCursor ? PoseRay(tPos, rot, mp) : new Ray(tPos, rot * Vector3.forward);
            if (!GroundHit(ray, out Vector3 g)) return;

            float dist = Vector3.Distance(tPos, g);
            Vector3 newPos = tPos + ray.direction * (dist * (1f - factor));

            // Batas jarak diukur ke titik tanah di tengah layar.
            if (GroundHit(new Ray(newPos, rot * Vector3.forward), out Vector3 c))
            {
                float dc = Vector3.Distance(newPos, c);
                if (factor < 1f && dc < cfg.camMinRadius) return;
                if (factor > 1f && dc > cfg.camMaxRadius) return;
            }
            tPos = newPos;
        }

        void BeginGrab(Vector2 mp, Quaternion rot) =>
            grabbing = GroundHit(PoseRay(tPos, rot, mp), out grabPoint);

        void Grab(Vector2 mp)
        {
            Quaternion rot = Quaternion.Euler(tPitch, tYaw, 0f);
            Ray ray = PoseRay(tPos, rot, mp);
            var plane = new Plane(Vector3.up, grabPoint);
            if (!plane.Raycast(ray, out float d)) return;
            Vector3 delta = grabPoint - ray.GetPoint(d);
            delta.y = 0f;
            tPos += delta;
        }

        // ------------------------------------------------------------ batas & haluskan
        void ConstrainTarget()
        {
            Quaternion rot = Quaternion.Euler(tPitch, tYaw, 0f);
            if (GroundHit(new Ray(tPos, rot * Vector3.forward), out Vector3 c))
            {
                // Titik tengah layar tidak boleh keluar dari area grid (+margin) maupun batas Terrain.
                Vector2 o = grid.Origin, xz = new Vector2(c.x, c.z), off = xz - o;
                float max = grid.WorldRadius + cfg.camFocusMargin;
                if (off.magnitude > max) xz = o + off.normalized * max;
                xz = terrain.ClampToBounds(xz, 2f);
                Vector3 shift = new Vector3(xz.x - c.x, 0f, xz.y - c.z);
                tPos += shift;
                centerGround = c + shift;
                centerDist = Vector3.Distance(tPos, centerGround);
            }
            else
            {
                centerGround = tPos + rot * Vector3.forward * 20f;
                centerDist = 20f;
            }

            // Jaring pengaman tinggi (CinemachineDeoccluder tetap berlaku di atasnya).
            if (cfg.camMinHeightAboveTerrain > 0f)
            {
                float minY = terrain.SampleHeight(tPos.x, tPos.z) + cfg.camMinHeightAboveTerrain;
                if (tPos.y < minY) tPos.y = minY;
            }
        }

        void SmoothAndApply(float dt)
        {
            float st = Mathf.Max(0.01f, cfg.camSmoothTime);
            pos = Vector3.SmoothDamp(pos, tPos, ref posVel, st, Mathf.Infinity, dt);
            yaw = Mathf.SmoothDampAngle(yaw, tYaw, ref yawVel, st, Mathf.Infinity, dt);
            pitch = Mathf.SmoothDamp(pitch, tPitch, ref pitchVel, st, Mathf.Infinity, dt);
            ApplyPose();
        }

        void ApplyPose()
        {
            if (cfg.camMinHeightAboveTerrain > 0f)
            {
                float minY = terrain.SampleHeight(pos.x, pos.z) + cfg.camMinHeightAboveTerrain;
                if (pos.y < minY) pos.y = minY;
            }
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            vcam.transform.SetPositionAndRotation(pos, rot);

            // Fokus = titik tanah di tengah layar (pose halus), diangkat sedikit supaya tidak tepat di permukaan.
            Vector3 f = GroundHit(new Ray(pos, rot * Vector3.forward), out Vector3 g) ? g : pos + rot * Vector3.forward * 20f;
            focus.position = f + Vector3.up * cfg.camFocusHeightOffset;
        }

        // ------------------------------------------------------------ util
        bool GroundHit(Ray ray, out Vector3 hit) => terrain.Raycast(ray, out hit);

        /// Sinar dari pose (pos, rot) lewat titik layar `screen`. Dihitung manual supaya memakai pose TARGET, bukan pose kamera saat ini.
        Ray PoseRay(Vector3 origin, Quaternion rot, Vector2 screen)
        {
            float vx = (screen.x - cam.pixelRect.x) / Mathf.Max(1f, cam.pixelWidth) * 2f - 1f;
            float vy = (screen.y - cam.pixelRect.y) / Mathf.Max(1f, cam.pixelHeight) * 2f - 1f;
            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 local = new Vector3(vx * tanV * cam.aspect, vy * tanV, 1f);
            return new Ray(origin, rot * local.normalized);
        }
    }
}
