using UnityEngine;
using UnityEngine.InputSystem;

namespace SeasonsOfGrooves
{
    /// Satu-satunya komponen yang perlu ditaruh di scene. Merakit semua modul saat Start
    /// dan mengisi apa pun yang kosong dengan placeholder, jadi scene langsung bisa dimainkan.
    ///
    /// Slot aset (semua opsional):
    ///   treePrefab        -> Assets/Prefabs/Tree.prefab (TreeVisual)
    ///   planterPrefab     -> karakter penanam (boleh ber-Animator; lihat AnimatorPlanterAvatar)
    ///   fireEffectPrefab  -> efek api (partikel)
    ///   overgrownPrefabs  -> semak/rumput untuk petak belum dibersihkan
    ///   residuePrefab     -> sisa pohon gugur / terbakar
    ///   seasons           -> SeasonProfile berurutan (kosong = 4 musim placeholder)
    [DefaultExecutionOrder(-100)]
    public class GameBootstrap : MonoBehaviour
    {
        [Header("Konfigurasi")]
        public GameConfig config;
        public SeasonProfile[] seasons;
        [Tooltip("Aset Input Actions. Isi dengan Input/SeasonsOfGrooves.inputactions untuk mengedit/remap; kosong = bawaan kode.")]
        public InputActionAsset inputActions;

        [Header("Aset (kosong = placeholder)")]
        [Tooltip("Cadangan: dipakai untuk tahap yang slotnya kosong (prefab tunggal lama).")]
        public GameObject treePrefab;
        [Tooltip("Prefab per tahap tumbuh: [0] Benih, [1] Tunas, [2] Muda, [3] Dewasa. Tiap prefab: LODGroup + TreeVisual.")]
        public GameObject[] treeStagePrefabs = new GameObject[4];
        public GameObject planterPrefab;
        public GameObject fireEffectPrefab;
        public GameObject[] overgrownPrefabs;
        public GameObject residuePrefab;
        public Material overlayMaterial;

        [Header("Dekorasi (prefab ber-LODGroup; kosong = placeholder)")]
        public GameObject[] bushPrefabs;
        public GameObject[] flowerPrefabs;

        [Header("Scene")]
        [Tooltip("Kosong = Terrain aktif di scene.")]
        public Terrain terrain;
        [Tooltip("Letakkan pusat grid di pusat Terrain. Matikan untuk memakai gridCenter di bawah.")]
        public bool centerOnTerrain = true;
        public Vector2 gridCenter;
        [Tooltip("Kamera bebas berbasis Cinemachine 3. Mati = kamera dibingkai sekali (cara lama).")]
        public bool useFreeCam = true;
        [Tooltip("Opsional: CinemachineCamera yang sudah ada di scene. Kosong = dibuat otomatis.")]
        public Unity.Cinemachine.CinemachineCamera cinemachineCamera;
        public bool frameCamera = true;
        public bool createHud = true;

        public HexGrid Grid { get; private set; }
        public GameInput Controls { get; private set; }
        public GameClock Clock { get; private set; }
        public ForestStats Forest { get; private set; }
        public DecorationService Decor { get; private set; }
        public WeatherSystem Weather { get; private set; }
        public FireSystem Fire { get; private set; }
        public SaveManager Save { get; private set; }
        public FreeCamController FreeCam { get; private set; }
        public SeasonManager Seasons { get; private set; }
        public GardenService Garden { get; private set; }
        public PlanterController Planter { get; private set; }

        void Start()
        {
            GameConfig cfg = config ? config : ScriptableObject.CreateInstance<GameConfig>();
            SeasonProfile[] profiles = (seasons != null && seasons.Length > 0) ? seasons : SeasonProfile.CreateDefaults();

            // Root di origin dunia tanpa parent: overlay/props memakai koordinat dunia langsung,
            // jadi posisi GameObject Bootstrap ini tidak memengaruhi apa pun.
            var root = new GameObject("Seasons of Grooves (runtime)");

            T Add<T>(string n) where T : Component
            {
                var go = new GameObject(n);
                go.transform.SetParent(root.transform, false);
                return go.AddComponent<T>();
            }

            var binder = Add<TerrainHexBinder>("Terrain Binder");
            binder.Init(cfg, terrain);

            Vector2 origin = centerOnTerrain && binder.HasTerrain ? binder.CenterXZ : gridCenter;

            Grid = Add<HexGrid>("Hex Grid");
            Grid.Build(cfg, binder, origin, overlayMaterial, overgrownPrefabs, residuePrefab);

            Clock = Add<GameClock>("Clock");
            Clock.Init(cfg);

            Controls = Add<GameInput>("Input");
            Controls.Init(inputActions);

            Seasons = Add<SeasonManager>("Seasons");
            Seasons.Init(cfg, Clock, profiles);

            Weather = Add<WeatherSystem>("Weather");
            Weather.Init(cfg, Clock, Seasons);

            Garden = Add<GardenService>("Garden");
            Garden.Init(cfg, Grid, Clock, Seasons, Weather, treePrefab, treeStagePrefabs, fireEffectPrefab);

            Add<LeafFallService>("Leaf Fall").Init(cfg, Clock, Seasons, Garden);

            Forest = Add<ForestStats>("Forest Stats");
            Forest.Init(Grid);

            Decor = Add<DecorationService>("Decoration");
            Decor.Init(cfg, Grid, binder, Garden, bushPrefabs, flowerPrefabs);

            Fire = Add<FireSystem>("Fire");
            Fire.Init(cfg, Grid, Clock, Weather);

            var spawner = Add<IntruderSpawner>("Intruder Spawner");
            spawner.Init(cfg, Grid, binder, Seasons, Clock, Forest);

            Planter = BuildPlanter(root.transform, cfg, binder);

            Save = Add<SaveManager>("Save");
            Save.Init(cfg, Grid, Clock, Seasons, Weather, Garden, Decor, Fire, spawner, Planter, Forest);

            if (createHud) Add<GameHud>("HUD").Init(Grid, Clock, Seasons, Planter, spawner, Forest, Weather, Save, Controls);
            BillboardMath.PitchFollow = cfg.billboardPitchFollow;
            if (useFreeCam)
            {
                FreeCam = Add<FreeCamController>("Free Cam");
                FreeCam.Init(cfg, Grid, binder, Planter.transform, Controls, cinemachineCamera);
                Weather.SetFollow(FreeCam.Focus);
                Save.SetFreeCam(FreeCam);
            }
            else if (frameCamera) FrameCamera(cfg, binder);
        }

        PlanterController BuildPlanter(Transform parent, GameConfig cfg, TerrainHexBinder binder)
        {
            GameObject go;
            if (planterPrefab) go = Instantiate(planterPrefab);
            else
            {
                // Roh placeholder: billboard sprite 2D dengan animasi kode (lihat SpiritPlanterAvatar).
                go = new GameObject("Spirit (placeholder)");
                go.AddComponent<SpiritPlanterAvatar>();
            }
            go.transform.SetParent(parent, true);

            // Mulai di petak tengah.
            Vector3 start = Grid.AnchorPosition;
            go.transform.position = start;

            // Pilih avatar: yang sudah ada di prefab > Animator > placeholder.
            IPlanterAvatar avatar = null;
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>())
                if (mb is IPlanterAvatar a) { avatar = a; break; }
            if (avatar == null)
                avatar = go.GetComponentInChildren<Animator>()
                    ? (IPlanterAvatar)go.AddComponent<AnimatorPlanterAvatar>()
                    : go.AddComponent<PlaceholderPlanterAvatar>();

            var planter = go.AddComponent<PlanterController>();
            planter.Init(cfg, Grid, binder, Garden, avatar, Controls);
            return planter;
        }

        void FrameCamera(GameConfig cfg, TerrainHexBinder binder)
        {
            var cam = Camera.main;
            if (!cam) return;
            Vector3 c = Grid.AnchorPosition;
            float r = Grid.WorldRadius;
            cam.transform.position = c + new Vector3(0f, r * 1.1f, -r * 0.9f);
            cam.transform.LookAt(c);
        }
    }
}
