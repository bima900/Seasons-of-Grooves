namespace SeasonsOfGrooves
{
    /// Menggerogot pohon sampai HP habis (pohon jadi Residue).
    public class GnawerIntruder : Intruder
    {
        protected override bool CanTarget(HexTile t) => t.state == TileState.Planted && t.tree != null;

        protected override void Attack(HexTile t) => t.tree.Damage(Def.attackDamage);
    }
}
