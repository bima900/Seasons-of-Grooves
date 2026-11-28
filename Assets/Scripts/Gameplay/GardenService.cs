using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Aturan main di satu tempat: apa yang boleh dilakukan pada sebuah petak.
    /// Penanam (atau UI/AI lain) cukup memanggil metode di sini.
    public class GardenService : MonoBehaviour
    {
        HexGrid grid;
        GameConfig cfg;
        SeasonManager seasons;
        GameObject treePrefab, firePrefab;
        Transform treeRoot;

        public event System.Action<TreeActor, TreeDeathCause> TreeDied;
        public event System.Action<TreeActor> TreePlanted;

        public void Init(GameConfig config, HexGrid hexGrid, SeasonManager seasonManager,
                         GameObject tree, GameObject fireEffect)
        {
            cfg = config; grid = hexGrid; seasons = seasonManager; treePrefab = tree; firePrefab = fireEffect;
            treeRoot = new GameObject("Trees").transform;
            treeRoot.SetParent(transform, false);
        }

        public bool CanClear(HexTile t) => t != null && (t.state == TileState.Overgrown || t.state == TileState.Residue);
        public bool CanPlant(HexTile t) => t != null && t.state == TileState.Clear;
        public bool CanWater(HexTile t) => t != null && t.IsBurning;

        public bool Clear(HexTile t)
        {
            if (!CanClear(t)) return false;
            grid.SetState(t, TileState.Clear);
            return true;
        }

        public TreeActor Plant(HexTile t)
        {
            if (!CanPlant(t)) return null;

            GameObject go = treePrefab
                ? Instantiate(treePrefab, t.center, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), treeRoot)
                : BuildPlaceholderTree(t.center);
            go.name = $"Tree {t.coord}";

            var actor = go.GetComponent<TreeActor>();
            if (!actor) actor = go.AddComponent<TreeActor>();

            t.tree = actor;
            grid.SetState(t, TileState.Planted);
            actor.Init(t, cfg, seasons, firePrefab);
            actor.Died += OnTreeDied;
            actor.BurningChanged += a => grid.RefreshVisual(a.Tile);
            TreePlanted?.Invoke(actor);
            return actor;
        }

        public bool Extinguish(HexTile t)
        {
            if (!CanWater(t)) return false;
            t.tree.Extinguish();
            return true;
        }

        void OnTreeDied(TreeActor a, TreeDeathCause cause)
        {
            HexTile t = a.Tile;
            t.tree = null;
            Destroy(a.gameObject);
            grid.SetState(t, TileState.Residue);      // sisa harus dibersihkan sebelum tanam lagi
            TreeDied?.Invoke(a, cause);
        }

        GameObject BuildPlaceholderTree(Vector3 pos)
        {
            var root = new GameObject("Tree (placeholder)");
            root.transform.SetParent(treeRoot, false);
            root.transform.position = pos;

            Transform Part(PrimitiveType type, Vector3 localPos, Vector3 scale, Color c)
            {
                var p = GameObject.CreatePrimitive(type);
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(root.transform, false);
                p.transform.localPosition = localPos;
                p.transform.localScale = scale;
                p.GetComponent<Renderer>().material.color = c;
                return p.transform;
            }
            Part(PrimitiveType.Cylinder, new Vector3(0f, 1f, 0f), new Vector3(0.35f, 1f, 0.35f), new Color(0.4f, 0.27f, 0.15f));
            Part(PrimitiveType.Sphere, new Vector3(0f, 2.6f, 0f), Vector3.one * 2.2f, new Color(0.2f, 0.6f, 0.2f));
            return root;
        }
    }
}
