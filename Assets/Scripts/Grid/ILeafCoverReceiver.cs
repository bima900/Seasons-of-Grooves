namespace SeasonsOfGrooves
{
    /// Implementasikan di komponen tampilan pohon (mis. TreeVisual) untuk menerima tutupan daun musiman.
    /// TreeActor mencarinya dengan GetComponentInChildren dan memanggil SetLeafCover saat nilainya berubah.
    public interface ILeafCoverReceiver
    {
        /// 1 = daun lebat, 0 = gundul.
        void SetLeafCover(float cover01);
    }
}
