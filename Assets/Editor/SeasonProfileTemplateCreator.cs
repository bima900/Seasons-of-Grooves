#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SeasonsOfGrooves.EditorTools
{
    /// Menu: Tools > Seasons of Grooves > Create Season Profile Templates
    /// Membuat 4 aset di Assets/Seasons. Isi field "Intruder" secara manual setelahnya.
    public static class SeasonProfileTemplateCreator
    {
        const string Folder = "Assets/Seasons";

        [MenuItem("Tools/Seasons of Grooves/Create Season Profile Templates")]
        static void Create()
        {
            Directory.CreateDirectory(Folder);

            // Plain: kering, cerah, sedikit bunga
            Make("Plain", p =>
            {
                p.seasonTint = Color.white;
                p.shadowTint = C(0.50f, 0.46f, 0.66f); p.rimColor = C(0.30f, 0.24f, 0.18f); p.hazeColor = C(0.78f, 0.85f, 0.92f);
                p.hazeStart = 25; p.hazeEnd = 80; p.hazeStrength = 0.55f; p.windAmplitude = 0.05f; p.windSpeed = 1.5f;
                p.growthMultiplier = 1f; p.precipitation = PrecipitationType.None; p.precipitationChance = 0f;
                p.leafCoverEnd = 1f;
                p.foliage.grassTint = C(1f, 1f, 0.92f); p.foliage.leafTint = Color.white; p.foliage.bushTint = Color.white; p.foliage.petalTint = C(1f, 0.95f, 0.9f);
                p.foliage.flowerBloom = 0.35f;
            });

            // Spring: segar, hijau muda, bunga mekar penuh, hujan
            Make("Spring", p =>
            {
                p.seasonTint = C(0.85f, 1f, 0.8f);
                p.shadowTint = C(0.45f, 0.50f, 0.68f); p.rimColor = C(0.35f, 0.30f, 0.28f); p.hazeColor = C(0.80f, 0.92f, 0.85f);
                p.hazeStart = 25; p.hazeEnd = 80; p.hazeStrength = 0.60f; p.windAmplitude = 0.06f; p.windSpeed = 1.7f;
                p.growthMultiplier = 1f; p.precipitation = PrecipitationType.Rain; p.precipitationChance = 0.40f;
                p.episodeSeconds = new Vector2(60f, 150f); p.rainGrowthMultiplier = 1.5f;
                p.leafCoverEnd = 1f;
                p.foliage.grassTint = C(0.92f, 1.05f, 0.88f); p.foliage.leafTint = C(0.95f, 1.05f, 0.92f); p.foliage.bushTint = Color.white; p.foliage.petalTint = Color.white;
                p.foliage.flowerBloom = 1f;
            });

            // Autumn: hangat oranye, daun gugur sampai gundul, bunga hampir habis
            Make("Autumn", p =>
            {
                p.seasonTint = C(1f, 0.65f, 0.3f);
                p.shadowTint = C(0.55f, 0.42f, 0.55f); p.rimColor = C(0.40f, 0.25f, 0.12f); p.hazeColor = C(0.90f, 0.75f, 0.60f);
                p.hazeStart = 22; p.hazeEnd = 75; p.hazeStrength = 0.65f; p.windAmplitude = 0.08f; p.windSpeed = 2f;
                p.growthMultiplier = 1f; p.precipitation = PrecipitationType.Rain; p.precipitationChance = 0.30f;
                p.episodeSeconds = new Vector2(60f, 150f); p.rainGrowthMultiplier = 1.3f;
                p.leafCoverEnd = 0f;
                p.foliage.grassTint = C(1f, 0.9f, 0.7f); p.foliage.leafTint = C(1f, 0.95f, 0.85f); p.foliage.bushTint = C(1f, 0.9f, 0.75f); p.foliage.petalTint = C(1f, 0.8f, 0.7f);
                p.foliage.flowerBloom = 0.15f;
            });

            // Winter: biru dingin, salju, tanpa bunga, pertumbuhan lambat
            Make("Winter", p =>
            {
                p.seasonTint = C(0.85f, 0.92f, 1f);
                p.shadowTint = C(0.42f, 0.46f, 0.70f); p.rimColor = C(0.35f, 0.40f, 0.50f); p.hazeColor = C(0.85f, 0.90f, 0.97f);
                p.hazeStart = 18; p.hazeEnd = 60; p.hazeStrength = 0.75f; p.windAmplitude = 0.04f; p.windSpeed = 1.2f;
                p.growthMultiplier = 0.82f; p.precipitation = PrecipitationType.Snow; p.precipitationChance = 0.35f;
                p.episodeSeconds = new Vector2(60f, 150f); p.rainGrowthMultiplier = 1f;
                p.leafCoverEnd = 0f;
                p.foliage.grassTint = C(0.8f, 0.9f, 1f); p.foliage.leafTint = C(0.9f, 0.95f, 1f); p.foliage.bushTint = C(0.85f, 0.92f, 1f); p.foliage.petalTint = C(0.9f, 0.95f, 1f);
                p.foliage.flowerBloom = 0f;
            });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Template musim dibuat di " + Folder + ". Isi field 'Intruder' (Plain/Autumn = Pembakar, Spring/Winter = Penebang) lalu urutkan di SeasonManager.");
        }

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        static void Make(string name, System.Action<SeasonProfile> fill)
        {
            string path = $"{Folder}/{name}.asset";
            if (File.Exists(path)) { Debug.LogWarning(path + " sudah ada, dilewati."); return; }
            var p = ScriptableObject.CreateInstance<SeasonProfile>();
            p.displayName = name;
            fill(p);
            AssetDatabase.CreateAsset(p, path);
        }
    }
}
#endif
