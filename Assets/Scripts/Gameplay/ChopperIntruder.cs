namespace SeasonsOfGrooves
{
    /// Penebang (musim Spring & Winter): menebang satu pohon, tile jadi Residue (tunggul) dan harus disapu.
    /// Pohon dari tahap apa pun (termasuk benih) bisa diincar. Tidak menyebar seperti api.
    public class ChopperIntruder : Intruder
    {
        protected override bool CanTarget(HexTile t) => t.state == TileState.Planted && t.tree != null && !t.tree.IsDead;

        protected override void Attack(HexTile t) => t.tree.Chop();
    }
}
