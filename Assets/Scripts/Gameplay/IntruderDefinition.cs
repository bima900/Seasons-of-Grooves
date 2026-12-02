using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Jenis perilaku. Tambah entri baru + subclass Intruder baru untuk perilaku baru.
    public enum IntruderKind { Arsonist, Chopper }

    /// Data satu jenis intruder. Tampilan = billboard sprite 2D. Slot `sprite` untuk gambar sendiri
    /// (pivot sprite di tengah-bawah); kosong = sprite placeholder berwarna `placeholderColor`.
    [CreateAssetMenu(menuName = "Seasons of Grooves/Intruder Definition", fileName = "Intruder")]
    public class IntruderDefinition : ScriptableObject
    {
        public string displayName = "Intruder";
        public IntruderKind kind;

        [Header("Aset (opsional)")]
        [Tooltip("Prefab kustom. Boleh sudah punya script Intruder / Animator sendiri. Kosong = billboard sprite.")]
        public GameObject prefab;
        public Sprite sprite;
        public Color placeholderColor = Color.red;
        [Tooltip("Skala billboard (1 = sekitar 1,6 m tinggi).")]
        public float placeholderScale = 1f;
        public float groundOffset = 0f;

        [Header("Perilaku (detik game)")]
        public float moveSpeed = 2.5f;
        public float attackReach = 1.5f;
        [Tooltip("Berhenti di dekat pohon selama sekian detik sebelum menyulut/menebang (GDD: 3-4).")]
        [Min(0.1f)] public float actionSecondsMin = 3f;
        [Min(0.1f)] public float actionSecondsMax = 4f;
        public float fleeSpeedMultiplier = 2f;

        public static IntruderDefinition CreateDefault(IntruderKind kind, string name, Color color)
        {
            var d = CreateInstance<IntruderDefinition>();
            d.name = name; d.displayName = name; d.kind = kind; d.placeholderColor = color;
            return d;
        }
    }
}
