namespace SeasonsOfGrooves
{
    /// Penebang (musim Spring & Winter): menebang pohon, petak jadi Residue (tunggul), lalu LANJUT ke pohon
    /// terdekat berikutnya sampai tidak ada pohon tersisa (baru pergi), kecuali diusir pemain (klik-tahan).
    /// Pohon dari tahap apa pun (termasuk benih) bisa diincar.
    public class ChopperIntruder : Intruder
    {
        protected override bool ContinueAfterAttack => true;

        protected override bool CanTarget(HexTile t) => t.state == TileState.Planted && t.tree != null && !t.tree.IsDead;

        protected override void Attack(HexTile t) => t.tree.Chop();
    }
}
