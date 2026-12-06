using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Aksi roh dipilih OTOMATIS menurut petak yang diklik (tidak ada mode/alat manual).
    public enum PlanterTool { None, Clear, Plant, Water }

    /// Roh penanam: input + gerak + durasi aksi (waktu NYATA, bukan waktu game). Semua input lewat GameInput (bisa di-remap).
    ///   Klik pada petak            : api -> Siram | semak/sisa -> Bersihkan | tanah bersih -> Tanam
    ///                                (hujan hanya bisa dipanggil ke pohon yang BENAR-BENAR terbakar)
    ///   Klik-TAHAN pada intruder   : roh menerornya; tuntas setelah holdSecondsToRepel -> intruder kabur
    /// Petak di bawah kursor menyala bila ada aksi yang bisa dilakukan; wujud roh Scary selama ada intruder.
    public class PlanterController : MonoBehaviour
    {
        public SpiritMode Mode { get; private set; } = SpiritMode.Calm;
        /// Aksi yang terjadi bila petak di bawah kursor diklik sekarang (None = tidak ada).
        public PlanterTool HoverAction { get; private set; }
        public HexTile HoverTile { get; private set; }
        /// Intruder di bawah kursor (klik-tahan untuk mengusir).
        public Intruder HoverIntruder { get; private set; }

        struct Job { public PlanterTool tool; public HexTile tile; public Vector3 point; }

        GameConfig cfg;
        HexGrid grid;
        TerrainHexBinder terrain;
        GardenService garden;
        IPlanterAvatar avatar;
        GameInput input;
        Camera cam;

        Job job; bool hasJob, working;
        float workTimer, workDuration;

        Intruder holdTarget;
        float holdTimer;
        bool holdWorking;
        float nextTeleportTime;

        public void Init(GameConfig config, HexGrid hexGrid, TerrainHexBinder terrainBinder,
                         GardenService gardenService, IPlanterAvatar planterAvatar, GameInput gameInput)
        {
            cfg = config; grid = hexGrid; terrain = terrainBinder; garden = gardenService; avatar = planterAvatar; input = gameInput;
            avatar?.SetMode(SpiritMode.Calm);
        }

        void Update()
        {
            if (garden == null) return;
            UpdateMode();
            HandleInput();
            if (holdTarget != null) TickHold(Time.deltaTime);
            else Tick(Time.deltaTime);
        }

        void UpdateMode()
        {
            var m = Intruder.Active.Count > 0 ? SpiritMode.Scary : SpiritMode.Calm;
            if (m == Mode) return;
            Mode = m;
            avatar?.SetMode(m);
        }

        /// Pindahkan roh ke posisi tertentu dan batalkan semua aksi (dipakai saat memuat save).
        public void ResetTo(Vector3 position)
        {
            EndHold();
            CancelJob();
            transform.position = position;
            avatar?.SetMoving(false);
        }

        // ------------------------------------------------------------ input
        void HandleInput()
        {
            if (!cam) cam = Camera.main;
            if (!cam) return;
            Vector2 sp = input.Point.ReadValue<Vector2>();

            if (holdTarget != null) { UpdateHold(sp); return; }

            // Kursor terkunci = pemain sedang melihat dengan kamera bebas: jangan memilih apa pun.
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            UpdateHover(sp, locked);
            if (locked || !input.Interact.WasPressedThisFrame()) return;

            if (HoverIntruder != null) { BeginHold(HoverIntruder); return; }
            if (HoverTile != null && HoverAction != PlanterTool.None) QueueJob(HoverTile, HoverAction);
        }

        void UpdateHover(Vector2 sp, bool locked)
        {
            HoverIntruder = locked ? null : PickIntruder(sp);

            HexTile tile = null;
            if (!locked && HoverIntruder == null && terrain.Raycast(cam.ScreenPointToRay(sp), out Vector3 p))
                tile = grid.GetTileAtWorld(p);

            HoverTile = tile;
            HoverAction = Resolve(tile);
            grid.SetHover(HoverAction != PlanterTool.None ? tile : null);
        }

        /// Otomatis: api -> Siram; semak/sisa -> Bersihkan; tanah bersih -> Tanam. Selain itu tidak ada aksi.
        PlanterTool Resolve(HexTile tile)
        {
            if (tile == null) return PlanterTool.None;
            if (garden.CanWater(tile)) return PlanterTool.Water;
            if (garden.CanClear(tile)) return PlanterTool.Clear;
            if (garden.CanPlant(tile)) return PlanterTool.Plant;
            return PlanterTool.None;
        }

        // ------------------------------------------------------------ klik-tahan intruder
        Intruder PickIntruder(Vector2 sp)
        {
            Intruder best = null; float bestSqr = cfg.holdPickRadiusPx * cfg.holdPickRadiusPx;
            foreach (var i in Intruder.Active)
            {
                if (!i || i.Phase == IntruderPhase.Flee) continue;
                Vector3 s = cam.WorldToScreenPoint(i.FocusPoint);
                if (s.z <= 0f) continue;
                float sqr = ((Vector2)s - sp).sqrMagnitude;
                if (sqr <= bestSqr) { bestSqr = sqr; best = i; }
            }
            return best;
        }

        bool IsNear(Intruder i, Vector2 sp, float radius)
        {
            Vector3 s = cam.WorldToScreenPoint(i.FocusPoint);
            return s.z > 0f && ((Vector2)s - sp).sqrMagnitude <= radius * radius;
        }

        void BeginHold(Intruder i)
        {
            CancelJob();
            grid.SetHover(null);
            HoverAction = PlanterTool.None; HoverTile = null;
            holdTarget = i; holdTimer = 0f; holdWorking = false;

            // Intruder jauh: roh muncul di dekatnya (di sisi yang menghadap roh).
            Vector3 ip = i.transform.position;
            Vector3 dir = transform.position - ip; dir.y = 0f;
            dir = dir.sqrMagnitude < 1e-4f ? Vector3.back : dir.normalized;
            TryTeleport(ip, ip + dir * (cfg.workReach * 0.8f));
        }

        void UpdateHold(Vector2 sp)
        {
            // Toleransi lebih longgar saat menahan: intruder masih berjalan sementara kursor diam.
            if (!holdTarget || holdTarget.Phase == IntruderPhase.Flee ||
                !input.Interact.IsPressed() || !IsNear(holdTarget, sp, cfg.holdPickRadiusPx * 2f))
            { EndHold(); return; }

            holdTimer += Time.deltaTime;
            holdTarget.HoldProgress01 = Mathf.Clamp01(holdTimer / cfg.holdSecondsToRepel);
            if (holdTimer >= cfg.holdSecondsToRepel)
            {
                holdTarget.Repel();
                EndHold();
            }
        }

        void EndHold()
        {
            if (holdTarget) holdTarget.HoldProgress01 = 0f;
            if (holdWorking) avatar?.EndAction(PlanterAction.Shoo);
            holdTarget = null; holdTimer = 0f; holdWorking = false;
        }

        /// Roh mengejar intruder dan berdiri di dekatnya selama pemain menahan klik.
        void TickHold(float dt)
        {
            if (!holdTarget) { EndHold(); return; }

            Vector3 pos = transform.position;
            Vector3 to = holdTarget.transform.position - pos; to.y = 0f;
            float dist = to.magnitude;
            float reach = cfg.workReach + 0.6f;

            if (dist > reach)
            {
                if (holdWorking) { avatar?.EndAction(PlanterAction.Shoo); holdWorking = false; }
                avatar?.SetMoving(true);
                transform.rotation = Quaternion.LookRotation(to);
                pos += to / dist * Mathf.Min(cfg.planterMoveSpeed * 1.3f * dt, dist - reach);
                pos.y = terrain.SampleHeight(pos.x, pos.z);
                transform.position = pos;
                return;
            }

            if (!holdWorking)
            {
                holdWorking = true;
                avatar?.SetMoving(false);
                avatar?.SetActionPoint(holdTarget.transform.position);
                avatar?.BeginAction(PlanterAction.Shoo, cfg.holdSecondsToRepel);
            }
            if (dist > 0.01f) transform.rotation = Quaternion.LookRotation(to);
        }

        // ------------------------------------------------------------ teleport
        /// Kalau `target` lebih jauh dari teleportDistance (XZ), roh langsung pindah ke `landing`.
        bool TryTeleport(Vector3 target, Vector3 landing)
        {
            if (!cfg.teleportEnabled || Time.unscaledTime < nextTeleportTime) return false;
            Vector3 from = transform.position;
            Vector3 d = target - from; d.y = 0f;
            if (d.magnitude <= cfg.teleportDistance) return false;

            landing.y = terrain.SampleHeight(landing.x, landing.z);
            transform.position = landing;
            nextTeleportTime = Time.unscaledTime + cfg.teleportCooldownSeconds;
            avatar?.SetMoving(false);
            avatar?.OnTeleported(from, landing);
            return true;
        }

        // ------------------------------------------------------------ klik petak
        void QueueJob(HexTile tile, PlanterTool tool)
        {
            if (tile == null || tool == PlanterTool.None) return;
            CancelJob();
            job = new Job { tool = tool, tile = tile, point = tile.center };
            hasJob = true;
            TryTeleport(job.point, job.point);
        }

        // ------------------------------------------------------------ gerak + kerja
        void Tick(float dt)
        {
            if (!hasJob) { avatar?.SetMoving(false); return; }

            Vector3 pos = transform.position;
            Vector3 to = job.point - pos; to.y = 0f;
            float dist = to.magnitude;

            if (!working && dist > cfg.workReach + 0.02f)
            {
                avatar?.SetMoving(true);
                transform.rotation = Quaternion.LookRotation(to);
                pos += to / dist * Mathf.Min(cfg.planterMoveSpeed * dt, dist - cfg.workReach);
                pos.y = terrain.SampleHeight(pos.x, pos.z);
                transform.position = pos;
                return;
            }

            if (!working)
            {
                if (!CanDo(job)) { CancelJob(); return; }       // keadaan berubah selama jalan / api sudah padam
                working = true; workTimer = 0f;
                workDuration = DurationOf(job.tool);
                avatar?.SetMoving(false);
                avatar?.SetActionPoint(job.point);
                avatar?.BeginAction(ToAction(job.tool), workDuration);
                if (dist > 0.01f) transform.rotation = Quaternion.LookRotation(to);
            }

            workTimer += dt;
            if (workTimer >= workDuration)
            {
                Perform(job);
                avatar?.EndAction(ToAction(job.tool));
                working = false;
                // Siram berulang sampai api padam (GDD 6.3); aksi lain selesai sekali.
                bool again = job.tool == PlanterTool.Water && garden.CanWater(job.tile);
                if (!again) hasJob = false;
            }
        }

        void CancelJob()
        {
            if (working) avatar?.EndAction(ToAction(job.tool));
            hasJob = false; working = false;
        }

        bool CanDo(Job j)
        {
            switch (j.tool)
            {
                case PlanterTool.Clear: return garden.CanClear(j.tile);
                case PlanterTool.Plant: return garden.CanPlant(j.tile);
                case PlanterTool.Water: return garden.CanWater(j.tile);
                default: return false;
            }
        }

        void Perform(Job j)
        {
            switch (j.tool)
            {
                case PlanterTool.Clear: garden.Clear(j.tile); break;
                case PlanterTool.Plant: garden.Plant(j.tile); break;
                case PlanterTool.Water: garden.ApplyWater(j.tile); break;
            }
        }

        float DurationOf(PlanterTool t)
        {
            switch (t)
            {
                case PlanterTool.Clear: return cfg.clearSeconds;
                case PlanterTool.Plant: return cfg.plantSeconds;
                default: return cfg.waterSeconds;
            }
        }

        static PlanterAction ToAction(PlanterTool t)
        {
            switch (t)
            {
                case PlanterTool.Clear: return PlanterAction.Clear;
                case PlanterTool.Plant: return PlanterAction.Plant;
                default: return PlanterAction.Water;
            }
        }
    }
}
