using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
#endif

/// Pembuat mesh prosedural untuk rumput dan bunga. Menu: Tools > Hutan > Create Foliage Meshes.
/// Semua mesh: pivot di dasar (0,0,0), UV 0..1 per plane, normal menghadap atas.
public static class FoliageMeshBuilder
{
    /// 3 plane bersilang 60 derajat (footprint heksagonal / 6 bilah). rows = jumlah segmen vertikal (untuk lengkungan angin).
    public static Mesh CreateGrassHex(float width = 0.5f, float height = 0.6f, int rows = 3)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < 3; i++)
        {
            Vector3 right = Quaternion.Euler(0, i * 60f, 0) * Vector3.right;
            AddQuad(v, uv, n, t, Vector3.zero, right, Vector3.up, width, height, rows);
        }
        return Build("Grass_Hex", v, uv, n, t);
    }

    /// Bunga: submesh 0 = batang (2 plane silang 90 derajat, bentuk X), submesh 1 = kelopak (1 plane datar di puncak).
    /// Pakai 2 material: [0] Grass_Cross (WindFromRoot = 1), [1] Flower_Petal (FlowerHeight = stemHeight).
    public static Mesh CreateFlower(float stemWidth = 0.25f, float stemHeight = 0.5f, float petalSize = 0.25f, int stemRows = 3)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>();
        var stem = new List<int>(); var petal = new List<int>();

        for (int i = 0; i < 2; i++)
        {
            Vector3 right = Quaternion.Euler(0, i * 90f, 0) * Vector3.right;
            AddQuad(v, uv, n, stem, Vector3.zero, right, Vector3.up, stemWidth, stemHeight, stemRows);
        }
        // Plane datar: dasar di z = -size/2, "tinggi" UV berjalan sepanjang +Z, normal ke atas
        AddQuad(v, uv, n, petal, new Vector3(0, stemHeight, -petalSize * 0.5f), Vector3.right, Vector3.forward, petalSize, petalSize, 1);

        var m = new Mesh { name = "Flower_X" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n);
        m.subMeshCount = 2;
        m.SetTriangles(stem, 0); m.SetTriangles(petal, 1);
        m.RecalculateBounds();
        return m;
    }

    static void AddQuad(List<Vector3> v, List<Vector2> uv, List<Vector3> n, List<int> tris,
        Vector3 origin, Vector3 right, Vector3 up, float w, float h, int rows)
    {
        int start = v.Count;
        for (int r = 0; r <= rows; r++)
        {
            float f = (float)r / rows;
            Vector3 c = origin + up * (h * f);
            v.Add(c - right * (w * 0.5f)); uv.Add(new Vector2(0, f)); n.Add(Vector3.up);
            v.Add(c + right * (w * 0.5f)); uv.Add(new Vector2(1, f)); n.Add(Vector3.up);
        }
        for (int r = 0; r < rows; r++)
        {
            int a = start + r * 2;
            tris.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
        }
    }

    static Mesh Build(string name, List<Vector3> v, List<Vector2> uv, List<Vector3> n, List<int> t)
    {
        var m = new Mesh { name = name };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }

#if UNITY_EDITOR
    [MenuItem("Tools/Hutan/Create Foliage Meshes")]
    static void CreateAssets()
    {
        Directory.CreateDirectory("Assets/Meshes");
        AssetDatabase.CreateAsset(CreateGrassHex(), "Assets/Meshes/Grass_Hex.asset");
        AssetDatabase.CreateAsset(CreateFlower(), "Assets/Meshes/Flower_X.asset");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Mesh dibuat di Assets/Meshes: Grass_Hex, Flower_X");
    }
#endif
}
