using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    public enum IntruderPhase { Approach, Attack, Flee }

    /// Dasar semua intruder. Alur GDD 7.2: cari pohon terdekat yang belum diincar -> dekati ->
    /// berhenti actionSeconds -> beraksi SEKALI (Attack) -> kabur ke tepi peta.
    /// Pemain bisa memaksa kabur lewat klik-tahan (Repel). Subclass cukup menentukan CanTarget dan Attack.
    public abstract class Intruder : MonoBehaviour
    {
        public static readonly List<Intruder> Active = new List<Intruder>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active.Clear();

        public IntruderDefinition Def { get; private set; }
        public IntruderPhase Phase { get; private set; }
        /// 0..1, diisi PlanterController saat pemain menahan klik pada intruder ini.
        public float HoldProgress01 { get; set; }
        /// Titik di badan intruder (untuk pemilihan klik di layar dan penanda progres).
        public Vector3 FocusPoint => transform.position + Vector3.up * Def.placeholderScale;

        protected HexGrid Grid { get; private set; }
        protected TerrainHexBinder Terrain { get; private set; }

        GameClock clock;
        BillboardActor billboard;
        HexTile target;
        float actionTimer, searchTimer, noTargetTimer;
        Vector2 fleeDir;

        public void Init(IntruderDefinition def, HexGrid grid, TerrainHexBinder terrain, GameClock gameClock)
        {
            Def = def; Grid = grid; Terrain = terrain; clock = gameClock;
            Phase = IntruderPhase.Approach;
            billboard = GetComponentInChildren<BillboardActor>();
            Active.Add(this);
            SnapToGround();
        }

        void OnDestroy() => Active.Remove(this);

        /// Petak ini layak diincar sekarang?
        protected abstract bool CanTarget(HexTile t);
        /// Dipanggil SEKALI setelah menunggu di dekat target.
        protected abstract void Attack(HexTile t);
        /// true = setelah beraksi, cari target berikutnya (Penebang). false = langsung kabur (Pembakar).
        protected virtual bool ContinueAfterAttack => false;

        public IntruderSave Capture() => new IntruderSave
        {
            defName = Def.displayName, kind = (int)Def.kind, pos = transform.position, phase = (int)Phase,
            actionTimer = actionTimer, searchTimer = searchTimer, noTargetTimer = noTargetTimer, fleeDir = fleeDir,
            hasTarget = target != null,
            targetQ = target != null ? target.coord.q : 0,
            targetR = target != null ? target.coord.r : 0
        };

        /// Pulihkan keadaan persis (dipanggil setelah Init).
        public void Restore(IntruderSave d)
        {
            Phase = (IntruderPhase)d.phase;
            actionTimer = d.actionTimer; searchTimer = d.searchTimer; noTargetTimer = d.noTargetTimer;
            fleeDir = d.fleeDir.sqrMagnitude > 0.0001f ? d.fleeDir : Vector2.right;
            target = null;
            if (d.hasTarget && Grid.TryGetTile(new HexCoord(d.targetQ, d.targetR), out var t)) target = t;
            SnapToGround();
        }

        /// Diusir pemain (klik-tahan tuntas): langsung kabur tanpa beraksi.
        public void Repel()
        {
            if (Phase == IntruderPhase.Flee) return;
            target = null;
            BeginFlee();
        }

        void Update()
        {
            float dt = clock.DeltaTime;
            switch (Phase)
            {
                case IntruderPhase.Approach:
                    if (!Valid(target))
                    {
                        target = null;
                        searchTimer -= dt;
                        if (searchTimer > 0f) break;
                        searchTimer = 0.25f;
                        target = FindTarget();
                        if (target == null)
                        {
                            noTargetTimer += 0.25f;
                            if (noTargetTimer >= 3f) BeginFlee();   // tidak ada yang bisa diganggu -> pergi
                            break;
                        }
                        noTargetTimer = 0f;
                    }
                    if (MoveToward(target.center, Def.moveSpeed * dt, Def.attackReach))
                    {
                        Phase = IntruderPhase.Attack;
                        actionTimer = Random.Range(Def.actionSecondsMin, Mathf.Max(Def.actionSecondsMin, Def.actionSecondsMax));
                    }
                    break;

                case IntruderPhase.Attack:
                    if (!Valid(target)) { target = null; Phase = IntruderPhase.Approach; break; }
                    actionTimer -= dt;
                    if (actionTimer <= 0f)
                    {
                        Attack(target);
                        target = null;
                        if (ContinueAfterAttack) { Phase = IntruderPhase.Approach; searchTimer = 0f; noTargetTimer = 0f; }
                        else BeginFlee();
                    }
                    break;

                case IntruderPhase.Flee:
                    Vector3 p = transform.position;
                    float step = Def.moveSpeed * Def.fleeSpeedMultiplier * dt;
                    p.x += fleeDir.x * step;
                    p.z += fleeDir.y * step;
                    transform.position = p;
                    transform.rotation = Quaternion.LookRotation(new Vector3(fleeDir.x, 0f, fleeDir.y));
                    float dx = p.x - Grid.Origin.x, dz = p.z - Grid.Origin.y;
                    if (dx * dx + dz * dz > Mathf.Pow(Grid.WorldRadius + 4f, 2f)) { Destroy(gameObject); return; }
                    break;
            }
            SnapToGround();
            UpdatePose();
        }

        void UpdatePose()
        {
            if (!billboard) return;
            if (Phase != IntruderPhase.Flee && HoldProgress01 > 0.01f) { billboard.SetPose(BillboardPose.Struggle); return; }
            switch (Phase)
            {
                case IntruderPhase.Approach: billboard.SetPose(BillboardPose.Move); break;
                case IntruderPhase.Attack: billboard.SetPose(BillboardPose.Work); break;
                default: billboard.SetPose(BillboardPose.Flee); break;
            }
        }

        bool Valid(HexTile t) => t != null && CanTarget(t);

        bool ClaimedByOther(HexTile t)
        {
            foreach (var o in Active) if (o != this && o.target == t) return true;
            return false;
        }

        HexTile FindTarget()
        {
            HexTile best = null; float bestSqr = float.MaxValue;
            Vector3 p = transform.position;
            foreach (var t in Grid.Tiles)
            {
                if (!CanTarget(t)) continue;
                float dx = t.center.x - p.x, dz = t.center.z - p.z;
                float sqr = dx * dx + dz * dz;
                if (sqr < bestSqr && !ClaimedByOther(t)) { bestSqr = sqr; best = t; }
            }
            return best;
        }

        void BeginFlee()
        {
            Phase = IntruderPhase.Flee;
            HoldProgress01 = 0f;
            Vector2 away = new Vector2(transform.position.x - Grid.Origin.x, transform.position.z - Grid.Origin.y);
            fleeDir = away.sqrMagnitude < 0.01f ? Random.insideUnitCircle.normalized : away.normalized;
        }

        /// true kalau sudah dalam jarak `reach` dari tujuan.
        bool MoveToward(Vector3 to, float step, float reach)
        {
            Vector3 p = transform.position;
            Vector3 d = to - p; d.y = 0f;
            float dist = d.magnitude;
            if (dist <= reach + 0.02f) return true;
            transform.rotation = Quaternion.LookRotation(d);
            transform.position = p + d / dist * Mathf.Min(step, dist - reach);
            return false;
        }

        void SnapToGround()
        {
            if (Terrain == null) return;
            Vector3 p = transform.position;
            p.y = Terrain.SampleHeight(p.x, p.z) + Def.groundOffset;
            transform.position = p;
        }
    }
}
