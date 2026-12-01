using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Kerapatan hutan = pohon hidup (semua tahap) / total petak. Dihitung ulang 4x per detik.
    /// Dipakai spawner (ambang 80%) dan HUD.
    public class ForestStats : MonoBehaviour
    {
        HexGrid grid;
        float timer;

        public int Total { get; private set; }
        public int Living { get; private set; }
        public int Mature { get; private set; }
        public float Density => Total > 0 ? (float)Living / Total : 0f;

        public void Init(HexGrid hexGrid) { grid = hexGrid; Total = grid.Tiles.Count; Refresh(); }

        void Update()
        {
            if (grid == null) return;
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = 0.25f;
            Refresh();
        }

        public void Refresh()
        {
            int living = 0, mature = 0;
            foreach (var t in grid.Tiles)
            {
                if (t.tree == null) continue;
                living++;
                if (t.tree.IsMature) mature++;
            }
            Living = living; Mature = mature;
        }
    }
}
