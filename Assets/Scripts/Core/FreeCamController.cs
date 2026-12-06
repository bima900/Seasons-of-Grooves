using Unity.Cinemachine;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Kamera bebas gaya viewport 3D di atas Cinemachine 3: Main Camera + CinemachineBrain <- CinemachineCamera.
    /// Pose kamera (posisi + yaw + pitch) dihitung sendiri dengan peredam halus, lalu ditulis ke transform
    /// CinemachineCamera. Cinemachine tetap mengurus Brain, blending, dan ekstensi (mis. CinemachineDeoccluder).
    /// Target Follow/LookAt = "Camera Focus" (titik tanah di tengah layar). Semua input lewat GameInput (bisa di-remap).
    ///
    /// Bawaan:  WASD / panah = gerak SESUAI ARAH PANDANG (W maju ke arah kamera menghadap, termasuk naik/turun)
    ///          Q / E = turun / naik     Shift = cepat      Klik kanan (tahan) + gerak mouse = melihat sekitar
    ///          Alt + klik kanan + seret = orbit di sekitar titik di bawah kursor
    ///          Klik tengah + seret = "pegang" tanah dan geser     Scroll = zoom ke titik di bawah kursor
    ///          Spasi = pindah ke roh
    public class FreeCamController : MonoBehaviour
    {
        GameConfig cfg;
        HexGrid grid;
        TerrainHexBinder terrain;
        Transform spirit;
        GameInput input;
        Camera cam;
        Transform focus;
        CinemachineCamera vcam;

        // Pose TARGET (diubah input) dan pose HALUS (dikirim ke Cinemachine).
        Vector3 tPos, pos, posVel;
        float tYaw, yaw, yawVel, tPitch, pitch, pitchVel;

        Vector3 centerGround;          // titik tanah di tengah layar (dari pose target)
        float centerDist = 30f;
        bool hasCenterGround;
        bool looking, orbiting, grabbing;
        Vector3 orbitPivot, grabPoint;

        public CinemachineCamera VirtualCamera => vcam;
        /// Titik tanah di tengah layar (diangkat sedikit). Dipakai cuaca dan target Cinemachine.
        public Transform Focus => focus;

        float MinPitch => cfg.camPitchLimits.x;
        float MaxPitch => cfg.camPitchLimits.y;

        public void Init(GameConfig config, HexGrid hexGrid, TerrainHexBinder terrainBinder,
                         Transform followSpirit, GameInput gameInput, CinemachineCamera existing)
        {
            cfg = config; grid = hexGrid; terrain = terrainBinder; spirit = followSpirit; input = gameInput;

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
            tPitch = pitch = Mathf.Clamp(cfg.camStartPitch, MinPitch, MaxPitch);
            tYaw = yaw = 0f;
            tPos = grid.AnchorPosition - Quaternion.Euler(tPitch, tYaw, 0f) * Vector3.forward * dist;
            ConstrainTarget();
            pos = tPos;
            ApplyPose();
        }

        void OnDisable() => SetLooking(false);

        // ------------------------------------------------------------ save / load
        public CameraSave Capture() => new CameraSave { position = tPos, yaw = tYaw, pitch = tPitch };

        public void Restore(CameraSave d)
        {
            if (!vcam || d.position.sqrMagnitude < 1e-6f) return;
            tPos = d.position; tYaw = yaw = d.yaw;
            tPitch = pitch = Mathf.Clamp(d.pitch, MinPitch, MaxPitch);
            posVel = Vector3.zero; yawVel = pitchVel = 0f;
            orbiting = grabbing = false;
            ConstrainTarget();
            pos = tPos;
            ApplyPose();
        }

        // ------------------------------------------------------------ input
        void Update()
        {
            if (!vcam || !cam || input == null) return;
            float dt = Time.unscaledDeltaTime;
            Quaternion rot = Quaternion.Euler(tPitch, tYaw, 0f);
            Vector2 mp = input.Point.ReadValue<Vector2>();

            // Zoom: dolly ke titik di bawah kursor.
            float scroll = input.Zoom.ReadValue<float>();
            if (Mathf.Abs(scroll) > 0.01f && Cursor.lockState != CursorLockMode.Locked) Zoom(scroll, mp, rot);

            // Melihat sekitar (tahan tombol Look); dengan Alt = orbit di sekitar titik di bawah kursor.
            bool lookHeld = input.LookHold.IsPressed();
            if (input.LookHold.WasPressedThisFrame())
            {
                orbiting = input.OrbitModifier.IsPressed();
                if (orbiting) BeginOrbit(mp, rot);
            }
            SetLooking(lookHeld);
            if (lookHeld)
            {
                Vector2 d = input.Look.ReadValue<Vector2>() * cfg.camOrbitSpeed;
                // Pitch positif = menunduk. Mouse ke depan (d.y > 0) mengarahkan kamera ke atas => pitch berkurang.
                float dPitch = cfg.camMouseForwardLooksUp ? -d.y : d.y;
                if (orbiting) RotateAbout(orbitPivot, d.x, dPitch);
                else FreeLook(d.x, dPitch);
            }
            else orbiting = false;

            // Pegang tanah dan geser.
            if (input.PanHold.WasPressedThisFrame()) BeginGrab(mp, rot);
            if (!input.PanHold.IsPressed()) grabbing = false;
            if (grabbing) Grab(mp);

            // Terbang sesuai arah pandang (gaya viewport 3D).
            Vector2 mv = input.Move.ReadValue<Vector2>();
            float up = input.Vertical.ReadValue<float>();
            if (mv.sqrMagnitude > 0f || Mathf.Abs(up) > 0f)
            {
                float height = tPos.y - terrain.SampleHeight(tPos.x, tPos.z);
                float speed = cfg.camPanSpeed * (input.Fast.IsPressed() ? cfg.camFastMultiplier : 1f)
                              * Mathf.Clamp(height / 15f, 0.25f, 8f);
                Vector3 move = rot * Vector3.forward * mv.y + rot * Vector3.right * mv.x + Vector3.up * up;
                tPos += move * (speed * dt);
            }

            if (input.FocusSpirit.WasPressedThisFrame() && spirit)
            {
                if (hasCenterGround)
                {
                    Vector3 s = spirit.position - centerGround; s.y = 0f;
                    tPos += s;
                }
                else tPos = spirit.position - rot * Vector3.forward * 20f;
            }

            ConstrainTarget();
            SmoothAndApply(dt);
        }

        void SetLooking(bool on)
        {
            if (looking == on) return;
            looking = on;
            if (!cfg.camLockCursorWhileLooking) return;
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        // ------------------------------------------------------------ operasi pose
        /// Melihat sekitar di tempat (kamera berputar, posisi tetap). Mouse naik = menengadah.
        void FreeLook(float dYaw, float dPitch)
        {
            tYaw += dYaw;
            tPitch = Mathf.Clamp(tPitch + dPitch, MinPitch, MaxPitch);
        }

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
                float np = Mathf.Clamp(tPitch + dPitch, MinPitch, MaxPitch);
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
            // Batas posisi kamera: sekitar grid dan di dalam Terrain.
            Vector2 o = grid.Origin, xz = new Vector2(tPos.x, tPos.z), off = xz - o;
            float maxR = grid.WorldRadius + cfg.camMaxDistanceFromGrid;
            if (off.magnitude > maxR) xz = o + off.normalized * maxR;
            xz = terrain.ClampToBounds(xz, 2f);
            tPos.x = xz.x; tPos.z = xz.y;

            // Batas tinggi (CinemachineDeoccluder tetap berlaku di atasnya).
            float ground = terrain.SampleHeight(tPos.x, tPos.z);
            float minY = cfg.camMinHeightAboveTerrain > 0f ? ground + cfg.camMinHeightAboveTerrain : float.NegativeInfinity;
            float maxY = Mathf.Max(ground + cfg.camMaxHeightAboveTerrain, ground + cfg.camMinHeightAboveTerrain + 1f);
            tPos.y = Mathf.Clamp(tPos.y, minY, maxY);

            // Titik tanah di tengah layar.
            Quaternion rot = Quaternion.Euler(tPitch, tYaw, 0f);
            hasCenterGround = GroundHit(new Ray(tPos, rot * Vector3.forward), out centerGround);
            if (hasCenterGround) centerDist = Vector3.Distance(tPos, centerGround);
            else { centerGround = tPos + rot * Vector3.forward * 20f; centerDist = 20f; }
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

        /// Sinar dari pose (origin, rot) lewat titik layar `screen`. Dihitung manual supaya memakai pose TARGET.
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
