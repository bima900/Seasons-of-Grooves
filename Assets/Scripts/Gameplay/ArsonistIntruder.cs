namespace SeasonsOfGrooves
{
    /// Mengincar pohon yang belum terbakar dan menyulutnya.
    public class ArsonistIntruder : Intruder
    {
        protected override bool CanTarget(HexTile t) =>
            t.state == TileState.Planted && t.tree != null && !t.tree.IsBurning;

        protected override void Attack(HexTile t) => t.tree.Ignite();
    }
}
