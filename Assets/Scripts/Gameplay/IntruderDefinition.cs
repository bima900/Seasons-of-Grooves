using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Jenis perilaku. Tambah entri baru + subclass Intruder baru untuk perilaku baru.
    public enum IntruderKind { Arsonist, Gnawer }

    /// Data satu jenis intruder (mis. hewan). Slot `prefab` adalah tempat menempel
    /// model/animasi buatan sendiri; kosong = kapsul placeholder berwarna.
    [CreateAssetMenu(menuName = "Seasons of Grooves/Intruder Definition", fileName = "Intruder")]
    public class IntruderDefinition : ScriptableObject
    {
        public string displayName = "Intruder";
        public IntruderKind kind;

        [Header("Aset (opsional)")]
        [Tooltip("Prefab hewan. Boleh sudah punya script Intruder / Animator sendiri.")]
        public GameObject prefab;
        public Color placeholderColor = Color.red;
        public float placeholderScale = 1f;
        public float groundOffset = 0f;

        [Header("Perilaku")]
        [Tooltip("Jumlah kali diusir sebelum kabur.")]
        [Min(1)] public int maxHp = 3;
        public float moveSpeed = 2.5f;
        public float attackReach = 1.5f;
        public float attackInterval = 2f;
        [Tooltip("Dipakai Gnawer: damage ke pohon per serangan.")]
        public float attackDamage = 12f;
        public float fleeSpeedMultiplier = 2f;

        public static IntruderDefinition CreateDefault(IntruderKind kind, string name, Color color)
        {
            var d = CreateInstance<IntruderDefinition>();
            d.name = name; d.displayName = name; d.kind = kind; d.placeholderColor = color;
            return d;
        }
    }
}
