using UnityEngine;
using UnityEngine.InputSystem;
namespace SeasonsOfGrooves
{
    /// HUD debug sederhana (IMGUI). Boleh dihapus kapan saja: tidak ada modul lain yang bergantung.
    /// Semua tombol dibaca dari GameInput (teks bantuan ikut berubah bila di-remap).
    public class GameHud : MonoBehaviour
    {
        HexGrid grid;
        GameClock clock;
        SeasonManager seasons;
        PlanterController planter;
        IntruderSpawner spawner;
        ForestStats forest;
        WeatherSystem weather;
        SaveManager save;
        GameInput controls;
        Camera cam;

        public void Init(HexGrid hexGrid, GameClock gameClock, SeasonManager seasonManager,
                         PlanterController planterController, IntruderSpawner intruderSpawner,
                         ForestStats forestStats, WeatherSystem weatherSystem, SaveManager saveManager, GameInput gameInput)
        {
            grid = hexGrid; clock = gameClock; seasons = seasonManager;
            planter = planterController; spawner = intruderSpawner; forest = forestStats; weather = weatherSystem;
            save = saveManager; controls = gameInput;
        }

        void Update()
        {
            if (grid == null) return;
            if (controls.DebugNextSeason.WasPressedThisFrame()) seasons.Advance();
            if (controls.DebugSpawn.WasPressedThisFrame()) spawner.ForceSpawn();
            if (controls.DebugIgnite.WasPressedThisFrame()) IgniteRandomTree();
            if (controls.SpeedToggle.WasPressedThisFrame()) clock.CycleSpeed();
            if (controls.SpeedDown != null && controls.SpeedDown.WasPressedThisFrame()) clock.StepSpeed(-1);
            if (controls.SpeedUp != null && controls.SpeedUp.WasPressedThisFrame()) clock.StepSpeed(+1);
            if (controls.DebugWeather.WasPressedThisFrame()) weather.ForceEpisode();
            if (controls.SaveGame.WasPressedThisFrame()) save.Save(save.ManualSlot);
            if (controls.LoadGame.WasPressedThisFrame()) save.Load(save.ManualSlot);
            if (controls.LoadAuto.WasPressedThisFrame()) save.Load(save.AutoSlot);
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

        static string Keys(UnityEngine.InputSystem.InputAction a) => a != null ? a.GetBindingDisplayString() : "-";

        void OnGUI()
        {
            if (grid == null) return;

            GUILayout.BeginArea(new Rect(12, 12, 380, 470), GUI.skin.box);
            GUILayout.Label($"Hari {clock.Day + 1} | {seasons.Current.displayName} ({Mathf.RoundToInt(seasons.Progress01 * 100)}%)");
            string speedKeys = Keys(controls.SpeedToggle)
                + (controls.SpeedDown != null && controls.SpeedUp != null ? $" | {Keys(controls.SpeedDown)} / {Keys(controls.SpeedUp)}" : "");
            GUILayout.Label($"Kecepatan: {clock.Speed:0}x"
                + (clock.SlowedByThreat ? $" (diturunkan dari {clock.RequestedSpeed:0}x)" : "") + $"  [{speedKeys}]");
            GUILayout.Label($"Roh: {planter.Mode}");
            string w = weather.DisplayKind == WeatherKind.Rain ? $"Hujan (tumbuh x{weather.GrowthMultiplier:0.0}, api x{weather.FireSpreadMultiplier:0.0}, siram x{weather.ExtinguishMultiplier:0.0})"
                     : weather.DisplayKind == WeatherKind.Snow ? "Salju (tanpa efek)" : "Cerah";
            GUILayout.Label($"Cuaca: {w}  | Daun {seasons.LeafCover01 * 100f:0}%");

            GUILayout.Label($"Kerapatan {forest.Density * 100f:0}% (batas {spawner.DensityThreshold * 100f:0}%)  pohon {forest.Living}/{forest.Total}  dewasa {forest.Mature}");
            Rect r = GUILayoutUtility.GetRect(320, 10);
            Bar(r, forest.Density, new Color(0.3f, 0.8f, 0.3f), spawner.DensityThreshold);

            GUILayout.Label($"Intruder aktif {Intruder.Active.Count}/{spawner.MaxActive} | Terbakar {TreeActor.Burning.Count}");
            if (spawner.Warning) GUILayout.Label(">>> Intruder akan muncul! <<<");
            else if (!spawner.CanSpawn) GUILayout.Label("Spawn berhenti (kerapatan tinggi / dewasa kurang)");
            else GUILayout.Label($"Spawn berikutnya: {Mathf.RoundToInt(spawner.Timer01 * 100)}%");

            GUILayout.Space(6);
            GUILayout.Label($"Klik [{Keys(controls.Interact)}]: aksi otomatis (siram / bersihkan / tanam) | tahan pada intruder: usir");
            GUILayout.Label($"Kamera: [{Keys(controls.Move)}] terbang sesuai pandangan, [{Keys(controls.Vertical)}] turun/naik, [{Keys(controls.Fast)}] cepat");
            GUILayout.Label($"[{Keys(controls.LookHold)}] tahan: lihat | [{Keys(controls.OrbitModifier)}]+itu: orbit | [{Keys(controls.PanHold)}]: geser | scroll: zoom | [{Keys(controls.FocusSpirit)}]: ke roh");
            GUILayout.Label($"Debug: [{Keys(controls.DebugNextSeason)}] musim  [{Keys(controls.DebugSpawn)}] intruder  [{Keys(controls.DebugIgnite)}] bakar  [{Keys(controls.DebugWeather)}] cuaca");
            GUILayout.Label($"[{Keys(controls.SaveGame)}] simpan  [{Keys(controls.LoadGame)}] muat  [{Keys(controls.LoadAuto)}] muat autosave");
            if (save != null && Time.unscaledTime - save.LastMessageTime < 4f) GUILayout.Label(save.LastMessage);
            GUILayout.EndArea();

            // Petunjuk aksi di dekat kursor (aksi otomatis menurut petak).
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                string hint = planter.HoverIntruder != null ? "Tahan untuk mengusir"
                            : planter.HoverAction == PlanterTool.Water ? "Siram"
                            : planter.HoverAction == PlanterTool.Clear ? "Bersihkan"
                            : planter.HoverAction == PlanterTool.Plant ? "Tanam" : null;
                if (hint != null)
                {
                    Vector2 p = controls.Point.ReadValue<Vector2>();
                    GUI.Box(new Rect(p.x + 18f, Screen.height - p.y + 8f, 150f, 24f), hint);
                }
            }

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
