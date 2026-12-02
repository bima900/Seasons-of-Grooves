using UnityEngine;

namespace SeasonsOfGrooves
{
    public enum PlanterAction { Clear, Plant, Water, Shoo }

    /// Wujud roh: Calm saat tidak ada intruder di peta, Scary selama ada intruder.
    public enum SpiritMode { Calm, Scary }

    /// Kontrak antara logika penanam dan tampilan karakternya.
    /// Metode dengan isi default boleh tidak diimplementasikan.
    public interface IPlanterAvatar
    {
        void SetMoving(bool moving);
        /// Mulai bekerja; `duration` = lama aksi (untuk menyamakan panjang animasi).
        /// Shoo = meneror intruder selama pemain menahan klik.
        void BeginAction(PlanterAction action, float duration);
        void EndAction(PlanterAction action);

        /// Ganti wujud tenang / seram.
        void SetMode(SpiritMode mode) { }
        /// Titik dunia target aksi berikutnya (tetesan hujan jatuh di sini saat Water).
        void SetActionPoint(Vector3 worldPoint) { }
        /// Dipanggil SETELAH roh dipindahkan (teleport) dari `from` ke `to`.
        void OnTeleported(Vector3 from, Vector3 to) { }
    }
}
