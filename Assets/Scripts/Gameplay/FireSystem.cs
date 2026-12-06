using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Tick api (1 tick = fireTickSeconds detik game, ikut percepatan):
    ///   tiap tick        : pohon terbakar kehilangan burnDamagePerTick HP
    ///   tiap N tick (4)  : tiap pohon terbakar mencoba menyulut 6 tetangga hex dengan peluang per tahap target,
    ///                      dikalikan pengali hujan (hujan memperlambat penyebaran; salju tanpa efek)
    /// Terpisah dari TreeActor supaya aturan api bisa diganti/dimatikan tanpa menyentuh logika pohon.
    public class FireSystem : MonoBehaviour
    {
        HexGrid grid;
        GameConfig cfg;
        GameClock clock;
        WeatherSystem weather;
        float timer;
        int tickCount;
        readonly List<TreeActor> buffer = new List<TreeActor>();

        public float TickTimer => timer;
        public int TickCount => tickCount;

        public void Init(GameConfig config, HexGrid hexGrid, GameClock gameClock, WeatherSystem weatherSystem)
        {
            cfg = config; grid = hexGrid; clock = gameClock; weather = weatherSystem;
        }

        public void Restore(float t, int count) { timer = t; tickCount = count; }

        void Update()
        {
            if (grid == null) return;
            timer += clock.DeltaTime;
            int guard = 0;
            while (timer >= cfg.fireTickSeconds && guard++ < 10)
            {
                timer -= cfg.fireTickSeconds;
                Tick();
            }
            if (guard >= 10) timer = 0f;
        }

        void Tick()
        {
            if (TreeActor.Burning.Count == 0) return;
            tickCount++;
            bool spread = tickCount % cfg.spreadEveryTicks == 0;
            float spreadMult = weather != null ? weather.FireSpreadMultiplier : 1f;

            buffer.Clear();
            buffer.AddRange(TreeActor.Burning);
            foreach (var b in buffer)
            {
                if (!b) continue;
                b.BurnTick(cfg.burnDamagePerTick);
                if (!spread || b.IsDead || !b.IsBurning || b.Tile == null) continue;

                foreach (var n in grid.Neighbors(b.Tile))
                {
                    var t = n.tree;
                    if (t != null && !t.IsBurning && !t.IsDead && Random.value < ChanceFor(t.Stage) * spreadMult)
                        t.Ignite();
                }
            }
        }

        float ChanceFor(int stage)
        {
            var a = cfg.spreadChanceByStage;
            if (a == null || a.Length == 0) return 0f;
            return a[Mathf.Clamp(stage, 0, a.Length - 1)];
        }
    }
}
