using UnityEngine;
using UnityEngine.InputSystem;

namespace SeasonsOfGrooves
{
    /// HUD debug sederhana (IMGUI). Boleh dihapus kapan saja: tidak ada modul lain yang bergantung.
    ///   N : musim berikutnya   V : munculkan intruder   F : bakar satu pohon   T : kecepatan 1x/2x
    public class GameHud : MonoBehaviour
    {
        HexGrid grid;
        GameClock clock;
        SeasonManager seasons;
        PlanterController planter;
        IntruderSpawner spawner;
        ForestStats forest;
        Camera cam;

        public void Init(HexGrid hexGrid, GameClock gameClock, SeasonManager seasonManager,
                         PlanterController planterController, IntruderSpawner intruderSpawner, ForestStats forestStats)
        {
            grid = hexGrid; clock = gameClock; seasons = seasonManager;
            planter = planterController; spawner = intruderSpawner; forest = forestStats;
        }

        void Update()
        {
            if (grid == null) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.nKey.wasPressedThisFrame) seasons.Advance();
            if (kb.vKey.wasPressedThisFrame) spawner.ForceSpawn();
            if (kb.fKey.wasPressedThisFrame) IgniteRandomTree();
            if (kb.tKey.wasPressedThisFrame) clock.ToggleSpeed();
        }

        void IgniteRandomTree()
        {
            var candidates = new System.Collections.Generic.List<TreeActor>();
            foreach (var t in grid.Tiles)
                if (t.tree != null && !t.tree.IsBurning) candidates.Add(t.tree);
            if (candidates.Count > 0) candidates[Random.Range(0, candidates.Count)].Ignite();
        }

        static void Bar(Rect r, float v, Color c, float marker = -1f)
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f); GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = c; GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(v), r.height), Texture2D.whiteTexture);
            if (marker >= 0f) { GUI.color = Color.white; GUI.DrawTexture(new Rect(r.x + r.width * marker - 1f, r.y - 2f, 2f, r.height + 4f), Texture2D.whiteTexture); }
            GUI.color = old;
        }

        void OnGUI()
        {
            if (grid == null) return;

            GUILayout.BeginArea(new Rect(12, 12, 340, 330), GUI.skin.box);
            GUILayout.Label($"Hari {clock.Day + 1} | {seasons.Current.displayName} ({Mathf.RoundToInt(seasons.Progress01 * 100)}%)");
            GUILayout.Label($"Kecepatan: {clock.Speed:0}x" + (clock.SlowedByThreat ? " (turun otomatis)" : "") + "  [T]");
            GUILayout.Label($"Alat: {planter.Tool} | Roh: {planter.Mode}");

            GUILayout.Label($"Kerapatan {forest.Density * 100f:0}% (batas {spawner.DensityThreshold * 100f:0}%)  pohon {forest.Living}/{forest.Total}  dewasa {forest.Mature}");
            Rect r = GUILayoutUtility.GetRect(320, 10);
            Bar(r, forest.Density, new Color(0.3f, 0.8f, 0.3f), spawner.DensityThreshold);

            GUILayout.Label($"Intruder aktif {Intruder.Active.Count}/{spawner.MaxActive} | Terbakar {TreeActor.Burning.Count}");
            if (spawner.Warning) GUILayout.Label(">>> Intruder akan muncul! <<<");
            else if (!spawner.CanSpawn) GUILayout.Label("Spawn berhenti (kerapatan tinggi / dewasa kurang)");
            else GUILayout.Label($"Spawn berikutnya: {Mathf.RoundToInt(spawner.Timer01 * 100)}%");

            GUILayout.Space(6);
            GUILayout.Label("Klik: roh beraksi | Klik-tahan intruder: usir");
            GUILayout.Label("0 Auto  1 Bersihkan  2 Tanam  3 Siram");
            GUILayout.Label("Debug: N musim  V intruder  F bakar  T 1x/2x");
            GUILayout.EndArea();

            // Penanda progres tahan di atas intruder.
            if (!cam) cam = Camera.main;
            if (!cam) return;
            foreach (var i in Intruder.Active)
            {
                if (!i || i.HoldProgress01 <= 0f) continue;
                Vector3 s = cam.WorldToScreenPoint(i.FocusPoint + Vector3.up * 1.2f);
                if (s.z <= 0f) continue;
                Bar(new Rect(s.x - 30f, Screen.height - s.y, 60f, 6f), i.HoldProgress01, new Color(1f, 0.6f, 0.1f));
            }
        }

    }
}
