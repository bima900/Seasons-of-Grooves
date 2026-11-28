using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Siklus petak: Overgrown -> Clear -> Planted -> (pohon gugur / terbakar) -> Residue -> Clear -> ...
    public enum TileState { Overgrown, Clear, Planted, Residue }

    /// Data satu petak hex. Tidak punya GameObject sendiri (ringan untuk grid besar).
    public class HexTile
    {
        public readonly HexCoord coord;
        /// Posisi dunia pusat petak; y = tinggi terrain di pusat (setelah diratakan).
        public Vector3 center;
        public TileState state;
        public TreeActor tree;

        public bool IsBurning => tree != null && tree.IsBurning;

        public HexTile(HexCoord coord) { this.coord = coord; }
    }
}
