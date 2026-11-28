using UnityEngine;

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

        [Header("Aset (kosong = placeholder)")]
        public GameObject treePrefab;
        public GameObject planterPrefab;
        public GameObject fireEffectPrefab;
        public GameObject[] overgrownPrefabs;
        public GameObject residuePrefab;
        public Material overlayMaterial;

        [Header("Scene")]
        [Tooltip("Kosong = Terrain aktif di scene.")]
        public Terrain terrain;
        [Tooltip("Letakkan pusat grid di pusat Terrain. Matikan untuk memakai gridCenter di bawah.")]
        public bool centerOnTerrain = true;
        public Vector2 gridCenter;
        public bool frameCamera = true;
        public bool createHud = true;

        public HexGrid Grid { get; private set; }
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

            Seasons = Add<SeasonManager>("Seasons");
            Seasons.Init(cfg, profiles);

            Garden = Add<GardenService>("Garden");
            Garden.Init(cfg, Grid, Seasons, treePrefab, fireEffectPrefab);

            Add<FireSystem>("Fire").Init(cfg, Grid);

            var spawner = Add<IntruderSpawner>("Intruder Spawner");
            spawner.Init(cfg, Grid, binder, Seasons);

            Planter = BuildPlanter(root.transform, cfg, binder);

            if (createHud) Add<GameHud>("HUD").Init(Grid, Seasons, Planter, spawner);
            if (frameCamera) FrameCamera(cfg, binder);
        }

        PlanterController BuildPlanter(Transform parent, GameConfig cfg, TerrainHexBinder binder)
        {
            GameObject go;
            if (planterPrefab) go = Instantiate(planterPrefab);
            else
            {
                go = new GameObject("Planter (placeholder)");
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(body.GetComponent<Collider>());
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = Vector3.up;
                body.GetComponent<Renderer>().material.color = new Color(0.9f, 0.85f, 0.7f);
            }
            go.transform.SetParent(parent, true);

            // Mulai di petak tengah.
            Vector3 start = Grid.TryGetTile(new HexCoord(0, 0), out var c) ? c.center : Vector3.zero;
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
            planter.Init(cfg, Grid, binder, Garden, avatar);
            return planter;
        }

        void FrameCamera(GameConfig cfg, TerrainHexBinder binder)
        {
            var cam = Camera.main;
            if (!cam) return;
            Vector3 c = Grid.TryGetTile(new HexCoord(0, 0), out var t) ? t.center : Vector3.zero;
            float r = Grid.WorldRadius;
            cam.transform.position = c + new Vector3(0f, r * 1.1f, -r * 0.9f);
            cam.transform.LookAt(c);
        }
    }
}
