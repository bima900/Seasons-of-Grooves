using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    public enum IntruderPhase { Approach, Attack, Flee }

    /// Dasar semua intruder musiman (hewan, dll). Alur: cari target -> dekati -> serang berkala
    /// -> kabur setelah diusir (Shoo) sampai HP habis -> hilang di luar grid.
    /// Subclass cukup menentukan: petak mana yang diincar (CanTarget) dan apa serangannya (Attack).
    public abstract class Intruder : MonoBehaviour
    {
        public static readonly List<Intruder> Active = new List<Intruder>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active.Clear();

        public IntruderDefinition Def { get; private set; }
        public int Hp { get; private set; }
        public IntruderPhase Phase { get; private set; }

        protected HexGrid Grid { get; private set; }
        protected TerrainHexBinder Terrain { get; private set; }

        HexTile target;
        float attackTimer, noTargetTimer;
        Vector2 fleeDir;

        public void Init(IntruderDefinition def, HexGrid grid, TerrainHexBinder terrain)
        {
            Def = def; Grid = grid; Terrain = terrain;
            Hp = def.maxHp;
            Phase = IntruderPhase.Approach;
            Active.Add(this);
            SnapToGround();
        }

        void OnDestroy() => Active.Remove(this);

        /// Petak ini layak diincar sekarang?
        protected abstract bool CanTarget(HexTile t);
        /// Dipanggil tiap attackInterval selama berada di dekat target.
        protected abstract void Attack(HexTile t);

        /// Diusir oleh penanam. HP habis -> kabur.
        public void Shoo(int power = 1)
        {
            if (Phase == IntruderPhase.Flee) return;
            Hp -= power;
            if (Hp <= 0) BeginFlee();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            switch (Phase)
            {
                case IntruderPhase.Approach:
                    if (!Valid(target))
                    {
                        target = FindTarget();
                        if (target == null)
                        {
                            noTargetTimer += dt;
                            if (noTargetTimer > 3f) BeginFlee();   // tidak ada yang bisa diganggu -> pergi
                            break;
                        }
                        noTargetTimer = 0f;
                    }
                    if (MoveToward(target.center, Def.moveSpeed * dt, Def.attackReach))
                    {
                        Phase = IntruderPhase.Attack;
                        attackTimer = 0.4f;
                    }
                    break;

                case IntruderPhase.Attack:
                    if (!Valid(target)) { target = null; Phase = IntruderPhase.Approach; break; }
                    attackTimer -= dt;
                    if (attackTimer <= 0f) { Attack(target); attackTimer = Def.attackInterval; }
                    break;

                case IntruderPhase.Flee:
                    Vector3 p = transform.position;
                    p.x += fleeDir.x * Def.moveSpeed * Def.fleeSpeedMultiplier * dt;
                    p.z += fleeDir.y * Def.moveSpeed * Def.fleeSpeedMultiplier * dt;
                    transform.position = p;
                    transform.rotation = Quaternion.LookRotation(new Vector3(fleeDir.x, 0f, fleeDir.y));
                    float dx = p.x - Grid.Origin.x, dz = p.z - Grid.Origin.y;
                    if (dx * dx + dz * dz > Mathf.Pow(Grid.WorldRadius + 4f, 2f)) Destroy(gameObject);
                    break;
            }
            SnapToGround();
        }

        bool Valid(HexTile t) => t != null && CanTarget(t);

        HexTile FindTarget()
        {
            HexTile best = null; float bestSqr = float.MaxValue;
            Vector3 p = transform.position;
            foreach (var t in Grid.Tiles)
            {
                if (!CanTarget(t)) continue;
                float dx = t.center.x - p.x, dz = t.center.z - p.z;
                float sqr = dx * dx + dz * dz;
                if (sqr < bestSqr) { bestSqr = sqr; best = t; }
            }
            return best;
        }

        void BeginFlee()
        {
            Phase = IntruderPhase.Flee;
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
