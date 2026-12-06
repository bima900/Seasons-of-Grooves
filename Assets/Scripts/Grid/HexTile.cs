using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Siklus petak: Overgrown -> Clear -> Planted -> (pohon gugur / terbakar / ditebang) -> Residue -> Clear -> ...
    public enum TileState { Overgrown, Clear, Planted, Residue }

    /// Data satu petak hex. Tidak punya GameObject sendiri (ringan untuk grid besar).
    public class HexTile
    {
        public readonly HexCoord coord;
        /// Posisi dunia pusat petak; y = tinggi terrain di pusat.
        public Vector3 center;
        public TileState state;
        public TreeActor tree;

        /// Dekorasi (semak/bunga) sudah tumbuh di petak ini. Hilang hanya saat petak terkena api.
        public bool hasDecor;
        /// Seed penempatan dekorasi (supaya bisa dibangun ulang persis saat load).
        public int decorSeed;
        /// Seed variasi pohon (offset, putaran, skala). Diacak tiap penanaman, disimpan di save.
        public int treeSeed;

        public bool IsBurning => tree != null && tree.IsBurning;

        public HexTile(HexCoord coord) { this.coord = coord; }
    }
}
