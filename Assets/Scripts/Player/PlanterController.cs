using UnityEngine;
using UnityEngine.InputSystem;

namespace SeasonsOfGrooves
{
    public enum PlanterTool { Auto, Clear, Plant, Water, Shoo }

    /// Input + pergerakan + durasi aksi penanam. Aturan main ada di GardenService; tampilan di IPlanterAvatar.
    /// Proyek ini memakai Input System baru (activeInputHandler = 1), jadi tidak memakai UnityEngine.Input.
    ///   Klik kiri : lakukan aksi di petak / dekat intruder   (Auto memilih aksi sendiri)
    ///   0..4      : Auto, Clear, Plant, Water, Shoo
    public class PlanterController : MonoBehaviour
    {
        public PlanterTool Tool { get; set; } = PlanterTool.Auto;
        public PlanterTool CurrentJobTool => hasJob ? job.tool : PlanterTool.Auto;

        struct Job { public PlanterTool tool; public HexTile tile; public Vector3 point; }

        GameConfig cfg;
        HexGrid grid;
        TerrainHexBinder terrain;
        GardenService garden;
        IPlanterAvatar avatar;
        Camera cam;

        Job job; bool hasJob, working;
        float workTimer, workDuration;

        public void Init(GameConfig config, HexGrid hexGrid, TerrainHexBinder terrainBinder,
                         GardenService gardenService, IPlanterAvatar planterAvatar)
        {
            cfg = config; grid = hexGrid; terrain = terrainBinder; garden = gardenService; avatar = planterAvatar;
        }

        void Update()
        {
            if (garden == null) return;
            HandleInput();
            Tick(Time.deltaTime);
        }

        // ------------------------------------------------------------ input
        void HandleInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit0Key.wasPressedThisFrame) Tool = PlanterTool.Auto;
                if (kb.digit1Key.wasPressedThisFrame) Tool = PlanterTool.Clear;
                if (kb.digit2Key.wasPressedThisFrame) Tool = PlanterTool.Plant;
                if (kb.digit3Key.wasPressedThisFrame) Tool = PlanterTool.Water;
                if (kb.digit4Key.wasPressedThisFrame) Tool = PlanterTool.Shoo;
            }

            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            if (!cam) cam = Camera.main;
            if (!cam) return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (terrain.Raycast(ray, out Vector3 point)) QueueJob(point);
        }

        void QueueJob(Vector3 point)
        {
            HexTile tile = grid.GetTileAtWorld(point);
            PlanterTool tool = Tool == PlanterTool.Auto ? Resolve(point, tile) : Tool;
            if (tool == PlanterTool.Auto) return;                     // tidak ada yang bisa dilakukan
            if (tool != PlanterTool.Shoo && tile == null) return;     // di luar grid

            CancelJob();
            job = new Job { tool = tool, tile = tile, point = tool == PlanterTool.Shoo ? point : tile.center };
            hasJob = true;
        }

        /// Mode Auto: intruder di dekat klik -> Shoo; api -> Water; semak/sisa -> Clear; tanah bersih -> Plant.
        PlanterTool Resolve(Vector3 point, HexTile tile)
        {
            foreach (var i in Intruder.Active)
            {
                if (!i || i.Phase == IntruderPhase.Flee) continue;
                Vector3 d = i.transform.position - point; d.y = 0f;
                if (d.sqrMagnitude < 2.5f * 2.5f) return PlanterTool.Shoo;
            }
            if (tile == null) return PlanterTool.Auto;
            if (garden.CanWater(tile)) return PlanterTool.Water;
            if (garden.CanClear(tile)) return PlanterTool.Clear;
            if (garden.CanPlant(tile)) return PlanterTool.Plant;
            return PlanterTool.Auto;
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
                if (!CanDo(job)) { CancelJob(); return; }       // keadaan berubah selama jalan
                working = true; workTimer = 0f;
                workDuration = DurationOf(job.tool);
                avatar?.SetMoving(false);
                avatar?.BeginAction(ToAction(job.tool), workDuration);
                if (dist > 0.01f) transform.rotation = Quaternion.LookRotation(to);
            }

            workTimer += dt;
            if (workTimer >= workDuration)
            {
                Perform(job);
                avatar?.EndAction(ToAction(job.tool));
                hasJob = false; working = false;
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
                case PlanterTool.Shoo: return true;
                default: return false;
            }
        }

        void Perform(Job j)
        {
            switch (j.tool)
            {
                case PlanterTool.Clear: garden.Clear(j.tile); break;
                case PlanterTool.Plant: garden.Plant(j.tile); break;
                case PlanterTool.Water: garden.Extinguish(j.tile); break;
                case PlanterTool.Shoo:
                    // salin dulu: Shoo tidak menghapus dari list, tapi jaga-jaga untuk perubahan di masa depan
                    var list = new System.Collections.Generic.List<Intruder>(Intruder.Active);
                    Vector3 p = transform.position;
                    foreach (var i in list)
                    {
                        if (!i) continue;
                        Vector3 d = i.transform.position - p; d.y = 0f;
                        if (d.sqrMagnitude <= cfg.shooRadius * cfg.shooRadius) i.Shoo();
                    }
                    break;
            }
        }

        float DurationOf(PlanterTool t)
        {
            switch (t)
            {
                case PlanterTool.Clear: return cfg.clearSeconds;
                case PlanterTool.Plant: return cfg.plantSeconds;
                case PlanterTool.Water: return cfg.waterSeconds;
                default: return cfg.shooSeconds;
            }
        }

        static PlanterAction ToAction(PlanterTool t)
        {
            switch (t)
            {
                case PlanterTool.Clear: return PlanterAction.Clear;
                case PlanterTool.Plant: return PlanterAction.Plant;
                case PlanterTool.Water: return PlanterAction.Water;
                default: return PlanterAction.Shoo;
            }
        }
    }
}
