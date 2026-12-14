using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool MoreWoodEnabled=true,TerrainVeinEnabled=false;
        private static bool veinTerrain;
        public static bool IsTerrain(int type){return type==TileID.Dirt || type==TileID.Stone;}
        private static bool CanStartChain(int type)
        {return (VeinEnabled && IsOre(type)) || (TerrainVeinEnabled && IsTerrain(type));}
        private static bool MatchesVein(int type)
        {return type==veinType;}

        // Run after native bonuses and special-seed multipliers, so this is
        // exactly ten times the quantity that vanilla would have produced.
        public static void MultiplyTreeWood(Tile tree,int itemType,ref int stack)
        {
            if(!MoreWoodEnabled || Main.netMode!=0 || tree==null || stack<=0)return;
            switch(tree.type)
            {
                case 5:case 323:case 596:case 616:case 634:break;
                default:return;
            }
            switch(itemType)
            {
                case ItemID.Wood:case ItemID.Ebonwood:case ItemID.RichMahogany:
                case ItemID.Pearlwood:case ItemID.Shadewood:case ItemID.BorealWood:
                case ItemID.PalmWood:case ItemID.AshWood:stack*=10;break;
            }
        }
    }
}
