using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Simpan / muat KEADAAN SAAT ITU JUGA: semua petak, pohon (tahap, umur, HP, api), dekorasi, jam, musim,
    /// cuaca, timer api, timer spawn, intruder yang sedang aktif, posisi roh, dan kamera.
    /// File JSON di Application.persistentDataPath: <manualSaveName>.json (manual) dan <autoSaveName>.json
    /// (otomatis tiap pergantian musim). Yang TIDAK disimpan: aksi roh yang sedang berjalan dan state RNG.
    /// Menganggap Terrain dan GameConfig sama dengan saat menyimpan (ada peringatan bila grid berbeda).
    public class SaveManager : MonoBehaviour
    {
        GameConfig cfg;
        HexGrid grid;
        GameClock clock;
        SeasonManager seasons;
        WeatherSystem weather;
        GardenService garden;
        DecorationService decor;
        FireSystem fire;
        IntruderSpawner spawner;
        PlanterController planter;
        ForestStats forest;
        FreeCamController freeCam;

        public string LastMessage { get; private set; } = "";
        public float LastMessageTime { get; private set; } = -100f;
        public string ManualSlot => cfg.manualSaveName;
        public string AutoSlot => cfg.autoSaveName;

        public void Init(GameConfig config, HexGrid hexGrid, GameClock gameClock, SeasonManager seasonManager,
                         WeatherSystem weatherSystem, GardenService gardenService, DecorationService decorService,
                         FireSystem fireSystem, IntruderSpawner intruderSpawner, PlanterController planterController,
                         ForestStats forestStats)
        {
            cfg = config; grid = hexGrid; clock = gameClock; seasons = seasonManager; weather = weatherSystem;
            garden = gardenService; decor = decorService; fire = fireSystem; spawner = intruderSpawner;
            planter = planterController; forest = forestStats;
            seasons.SeasonChanged += OnSeasonChanged;
        }

        public void SetFreeCam(FreeCamController c) => freeCam = c;

        void OnDestroy() { if (seasons) seasons.SeasonChanged -= OnSeasonChanged; }

        void OnSeasonChanged(int idx, SeasonProfile p)
        {
            if (cfg.autosaveOnSeasonChange) Save(AutoSlot, true);
        }

        public string PathFor(string slot) => Path.Combine(Application.persistentDataPath, slot + ".json");
        public bool HasSave(string slot) => File.Exists(PathFor(slot));

        void Say(string msg) { LastMessage = msg; LastMessageTime = Time.unscaledTime; }

        // ------------------------------------------------------------ simpan
        public bool Save(string slot, bool silent = false)
        {
            try
            {
                string json = JsonUtility.ToJson(Capture());
                string path = PathFor(slot), tmp = path + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                if (!silent) Say($"Disimpan ({slot})");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError("[SeasonsOfGrooves] Gagal menyimpan: " + e);
                Say("Gagal menyimpan");
                return false;
            }
        }

        SaveData Capture()
        {
            var d = new SaveData
            {
                savedAtUtc = System.DateTime.UtcNow.ToString("o"),
                tileCount = grid.Tiles.Count,
                gridSignature = Signature()
            };
            d.clock.totalSeconds = clock.TotalSeconds;
            d.clock.speed = clock.RequestedSpeed;
            d.season.index = seasons.Index;
            d.season.timer = seasons.Timer;
            d.season.totalElapsed = seasons.TotalSeasonsElapsed;
            d.weather = weather.Capture();
            d.fire.timer = fire.TickTimer;
            d.fire.tickCount = fire.TickCount;
            d.spawner = spawner.Capture();
            d.planter.position = planter.transform.position;
            if (freeCam != null && freeCam.enabled && freeCam.VirtualCamera) { d.hasCamera = true; d.camera = freeCam.Capture(); }

            foreach (var t in grid.Tiles)
            {
                bool hasTree = t.tree != null && !t.tree.IsDead;
                if (t.state == TileState.Overgrown && !hasTree && !t.hasDecor) continue;   // default: tidak disimpan
                var ts = new TileSave
                {
                    q = t.coord.q, r = t.coord.r, state = (int)t.state,
                    hasDecor = t.hasDecor, decorSeed = t.decorSeed, hasTree = hasTree, treeSeed = t.treeSeed
                };
                if (hasTree) ts.tree = t.tree.Capture();
                d.tiles.Add(ts);
            }
            foreach (var i in Intruder.Active) if (i) d.intruders.Add(i.Capture());
            return d;
        }

        // ------------------------------------------------------------ muat
        public bool Load(string slot)
        {
            string path = PathFor(slot);
            if (!File.Exists(path)) { Say($"Tidak ada save ({slot})"); return false; }

            SaveData d;
            try { d = JsonUtility.FromJson<SaveData>(File.ReadAllText(path)); }
            catch (System.Exception e)
            {
                Debug.LogError("[SeasonsOfGrooves] Save rusak: " + e);
                Say("Save rusak");
                return false;
            }
            if (d == null || d.version != 1) { Say("Versi save tidak dikenal"); return false; }
            if (d.gridSignature != Signature())
                Debug.LogWarning("[SeasonsOfGrooves] Grid saat ini berbeda dari saat disimpan (terrain/config berubah?). " +
                                 "Petak yang tidak ada akan dilewati.");
            try { Apply(d); }
            catch (System.Exception e)
            {
                Debug.LogError("[SeasonsOfGrooves] Gagal memuat: " + e);
                Say("Gagal memuat");
                return false;
            }
            Say($"Dimuat ({slot})");
            return true;
        }

        void Apply(SaveData d)
        {
            // 1) Bersihkan dunia (pohon -> memicu TreesCleared: dekorasi & daun gugur ikut dibersihkan).
            spawner.ClearIntruders();
            garden.ClearAllTrees();

            // 2) Petak: state + dekorasi. Petak yang tidak ada di save = default (Overgrown, tanpa dekorasi).
            var map = new Dictionary<HexCoord, TileSave>(d.tiles.Count);
            foreach (var ts in d.tiles) map[new HexCoord(ts.q, ts.r)] = ts;
            foreach (var t in grid.Tiles)
            {
                map.TryGetValue(t.coord, out var ts);
                TileState target = ts != null ? (TileState)ts.state : TileState.Overgrown;
                if (ts != null && ts.hasTree) target = TileState.Planted;
                if (t.state != target) grid.SetState(t, target);
                t.hasDecor = ts != null && ts.hasDecor;
                t.decorSeed = ts != null ? ts.decorSeed : 0;
            }

            // 3) Pohon (tahap, umur, HP, api dipulihkan persis).
            foreach (var ts in d.tiles)
                if (ts.hasTree && grid.TryGetTile(new HexCoord(ts.q, ts.r), out var tile))
                {
                    tile.treeSeed = ts.treeSeed;       // posisi/putaran/skala pohon sama persis
                    garden.RestoreTree(tile, ts.tree);
                }

            // 4) Dekorasi dari seed.
            foreach (var t in grid.Tiles) if (t.hasDecor) decor.Restore(t);

            // 5) Jam, musim, cuaca, api, spawner.
            clock.Restore(d.clock.totalSeconds, d.clock.speed);
            seasons.Restore(d.season.index, d.season.timer, d.season.totalElapsed);
            weather.Restore(d.weather);
            fire.Restore(d.fire.timer, d.fire.tickCount);
            spawner.Restore(d.spawner);

            // 6) Intruder yang sedang aktif.
            foreach (var s in d.intruders) spawner.RestoreIntruder(s);

            // 7) Roh & kamera.
            planter.ResetTo(d.planter.position);
            if (d.hasCamera && freeCam != null) freeCam.Restore(d.camera);

            forest.Refresh();
        }

        int Signature()
        {
            int h = 17;
            foreach (var t in grid.Tiles) h ^= t.coord.GetHashCode();
            return h ^ (grid.Tiles.Count * 31);
        }
    }
}
