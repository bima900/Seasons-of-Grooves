using UnityEngine;
using UnityEngine.InputSystem;

namespace SeasonsOfGrooves
{
    /// HUD debug sederhana (IMGUI) + tombol uji. Boleh dihapus kapan saja: tidak ada modul lain yang bergantung.
    ///   N : musim berikutnya   V : panggil gelombang intruder   F : bakar satu pohon
    public class GameHud : MonoBehaviour
    {
        HexGrid grid;
        SeasonManager seasons;
        PlanterController planter;
        IntruderSpawner spawner;

        int overgrown, clear, planted, mature, burning, residue;
        float refreshTimer;

        public void Init(HexGrid hexGrid, SeasonManager seasonManager, PlanterController planterController, IntruderSpawner intruderSpawner)
        {
            grid = hexGrid; seasons = seasonManager; planter = planterController; spawner = intruderSpawner;
        }

        void Update()
        {
            if (grid == null) return;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.nKey.wasPressedThisFrame) seasons.Advance();
                if (kb.vKey.wasPressedThisFrame) spawner.SpawnWave(seasons.Current);
                if (kb.fKey.wasPressedThisFrame) IgniteRandomTree();
            }

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.4f;

            overgrown = clear = planted = mature = burning = residue = 0;
            foreach (var t in grid.Tiles)
            {
                switch (t.state)
                {
                    case TileState.Overgrown: overgrown++; break;
                    case TileState.Clear: clear++; break;
                    case TileState.Residue: residue++; break;
                    case TileState.Planted:
                        planted++;
                        if (t.tree != null && t.tree.IsMature) mature++;
                        if (t.IsBurning) burning++;
                        break;
                }
            }
        }

        void IgniteRandomTree()
        {
            var candidates = new System.Collections.Generic.List<TreeActor>();
            foreach (var t in grid.Tiles)
                if (t.tree != null && !t.tree.IsBurning) candidates.Add(t.tree);
            if (candidates.Count > 0) candidates[Random.Range(0, candidates.Count)].Ignite();
        }

        void OnGUI()
        {
            if (grid == null) return;
            GUILayout.BeginArea(new Rect(12, 12, 320, 280), GUI.skin.box);
            GUILayout.Label($"Musim: {seasons.Current.displayName}  ({Mathf.RoundToInt(seasons.Progress01 * 100)}%)");
            GUILayout.Label($"Alat: {planter.Tool}");
            GUILayout.Label($"Semak {overgrown} | Bersih {clear} | Sisa {residue}");
            GUILayout.Label($"Pohon {planted} (dewasa {mature}) | Terbakar {burning}");
            GUILayout.Label($"Intruder aktif: {Intruder.Active.Count}");
            GUILayout.Space(6);
            GUILayout.Label("Klik kiri: aksi (Auto pilih sendiri)");
            GUILayout.Label("0 Auto  1 Bersihkan  2 Tanam  3 Padamkan  4 Usir");
            GUILayout.Label("Debug: N musim  V gelombang  F bakar pohon");
            GUILayout.EndArea();
        }
    }
}
