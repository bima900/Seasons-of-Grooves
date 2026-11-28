namespace SeasonsOfGrooves
{
    public enum PlanterAction { Clear, Plant, Water, Shoo }

    /// Kontrak antara logika penanam dan tampilan karakternya.
    /// Karakter buatan sendiri (mis. dari Karina) cukup mengimplementasikan ini,
    /// atau pakai AnimatorPlanterAvatar kalau cukup dengan parameter Animator.
    public interface IPlanterAvatar
    {
        void SetMoving(bool moving);
        /// Mulai bekerja; `duration` = lama aksi (untuk menyamakan panjang animasi).
        void BeginAction(PlanterAction action, float duration);
        void EndAction(PlanterAction action);
    }
}
