using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SeasonsOfGrooves
{
    /// Kamera bebas berbasis Cinemachine 3 (Unity 6, paket com.unity.cinemachine 3.x).
    /// Struktur: Main Camera + CinemachineBrain  <-  CinemachineCamera (OrbitalFollow + RotationComposer)  ->  "Camera Focus".
    /// Skrip ini hanya menggerakkan titik fokus (geser) dan sumbu orbit/radius (putar, zoom); Cinemachine
    /// mengurus posisi, bidikan, dan redaman. Semua input waktu nyata (tidak terpengaruh kecepatan game).
    ///   WASD / panah : geser          Shift      : lebih cepat
    ///   Klik tengah + seret : geser   Klik kanan + seret : putar & miringkan
    ///   Q / E : putar                 Scroll     : zoom        Spasi : fokus ke roh
    public class FreeCamController : MonoBehaviour
    {
        GameConfig cfg;
        HexGrid grid;
        TerrainHexBinder terrain;
        Transform spirit;
        Camera cam;
        Transform focus;
        CinemachineCamera vcam;
        CinemachineOrbitalFollow orbital;

        float targetRadius, radius, targetYaw, yaw, targetPitch, pitch;
        Vector3 focusPos;
        float maxFocusDist;

        public CinemachineCamera VirtualCamera => vcam;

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
            focusPos = grid.AnchorPosition;
            focus.position = focusPos;
            maxFocusDist = grid.WorldRadius + cfg.camFocusMargin;

            if (existing) vcam = existing;
            else
            {
                var go = new GameObject("Free Cam (Cinemachine)");
                go.transform.SetParent(transform, false);
                vcam = go.AddComponent<CinemachineCamera>();
            }
            vcam.Follow = focus;
            vcam.LookAt = focus;

            orbital = vcam.GetComponent<CinemachineOrbitalFollow>();
            if (!orbital) orbital = vcam.gameObject.AddComponent<CinemachineOrbitalFollow>();
            if (!vcam.GetComponent<CinemachineRotationComposer>()) vcam.gameObject.AddComponent<CinemachineRotationComposer>();

            targetRadius = radius = Mathf.Clamp(grid.WorldRadius * 1.2f, cfg.camMinRadius, cfg.camMaxRadius);
            targetYaw = yaw = 0f;
            targetPitch = pitch = Mathf.Clamp(cfg.camStartPitch, cfg.camMinPitch, cfg.camMaxPitch);

            orbital.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
            orbital.HorizontalAxis.Range = new Vector2(-180f, 180f);
            orbital.HorizontalAxis.Wrap = true;
            orbital.VerticalAxis.Range = new Vector2(cfg.camMinPitch, cfg.camMaxPitch);
            orbital.VerticalAxis.Wrap = false;
            Apply(1f);

            // Mulai langsung di posisi awal (tanpa menyapu dari titik 0,0,0 karena redaman).
            Vector3 offset = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back * radius;
            vcam.ForceCameraPosition(focusPos + offset, Quaternion.LookRotation(-offset));
        }

        void Update()
        {
            if (!orbital || !cam) return;
            float dt = Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            // Arah gerak datar relatif ke arah pandang kamera saat ini.
            Vector3 fwd = cam.transform.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude < 1e-4f ? Vector3.forward : fwd.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    targetRadius = Mathf.Clamp(targetRadius * (1f - Mathf.Clamp(scroll * 0.01f, -2f, 2f) * cfg.camZoomSpeed),
                                               cfg.camMinRadius, cfg.camMaxRadius);

                Vector2 d = mouse.delta.ReadValue();
                if (mouse.rightButton.isPressed)
                {
                    targetYaw += d.x * cfg.camOrbitSpeed;
                    targetPitch = Mathf.Clamp(targetPitch - d.y * cfg.camOrbitSpeed, cfg.camMinPitch, cfg.camMaxPitch);
                }
                if (mouse.middleButton.isPressed)
                    focusPos += (-right * d.x - fwd * d.y) * (radius * 0.0013f);
            }

            if (kb != null)
            {
                float mx = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                float mz = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                float speed = cfg.camPanSpeed * (kb.leftShiftKey.isPressed ? cfg.camFastMultiplier : 1f) * (radius / 30f);
                focusPos += (fwd * mz + right * mx) * (speed * dt);

                float rot = (kb.eKey.isPressed ? 1f : 0f) - (kb.qKey.isPressed ? 1f : 0f);
                targetYaw += rot * cfg.camKeyRotateSpeed * dt;

                if (kb.spaceKey.wasPressedThisFrame && spirit) focusPos = spirit.position;
            }

            ClampFocus();
            Apply(dt);
        }

        void ClampFocus()
        {
            Vector2 c = grid.Origin;
            Vector2 xz = new Vector2(focusPos.x, focusPos.z);
            Vector2 off = xz - c;
            if (off.magnitude > maxFocusDist) xz = c + off.normalized * maxFocusDist;
            xz = terrain.ClampToBounds(xz, 2f);
            focusPos = new Vector3(xz.x, terrain.SampleHeight(xz.x, xz.y), xz.y);
        }

        void Apply(float dt)
        {
            float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-10f * dt);
            radius = Mathf.Lerp(radius, targetRadius, k);
            yaw = Mathf.LerpAngle(yaw, targetYaw, k);
            pitch = Mathf.Lerp(pitch, targetPitch, k);

            orbital.Radius = radius;
            orbital.HorizontalAxis.Value = Mathf.Repeat(yaw + 180f, 360f) - 180f;
            orbital.VerticalAxis.Value = pitch;
            focus.position = focusPos;
        }
    }
}
