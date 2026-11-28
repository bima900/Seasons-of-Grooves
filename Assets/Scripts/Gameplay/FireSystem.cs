using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Penyebaran api ke pohon di petak tetangga. Terpisah dari TreeActor supaya
    /// aturan api bisa diganti/dimatikan tanpa menyentuh logika pohon.
    public class FireSystem : MonoBehaviour
    {
        HexGrid grid;
        GameConfig cfg;
        float timer;
        readonly List<TreeActor> buffer = new List<TreeActor>();

        public void Init(GameConfig config, HexGrid hexGrid) { cfg = config; grid = hexGrid; }

        void Update()
        {
            if (grid == null) return;
            timer += Time.deltaTime;
            if (timer < cfg.fireSpreadInterval) return;
            timer = 0f;

            buffer.Clear();
            buffer.AddRange(TreeActor.Burning);
            foreach (var burning in buffer)
            {
                if (!burning || burning.Tile == null) continue;
                foreach (var n in grid.Neighbors(burning.Tile))
                    if (n.tree != null && !n.tree.IsBurning && Random.value < cfg.fireSpreadChance)
                        n.tree.Ignite();
            }
        }
    }
}
