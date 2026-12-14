using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;

namespace TerrariaAssist
{
    public static class ExtraTests
    {
        private static int[] TreeDrops(int x,int y,Tile tree,int seed,bool enabled)
        {
            Runtime.MoreWoodEnabled=enabled;Main.rand=new UnifiedRandom(seed);
            int first,count,second,secondCount;bool noPrefix;
            WorldGen.KillTile_GetItemDrops(x,y,tree,out first,out count,out second,out secondCount,out noPrefix);
            return new[]{first,count,second,secondCount};
        }
        private static void ClearItems()
        {for(int i=0;i<Main.item.Length;i++)Main.item[i]=new WorldItem(){whoAmI=i};}
        private static void Block(int x,int y,int type)
        {Main.tile[x,y].type=(ushort)type;Main.tile[x,y].active(true);}
        private static void Mine(Player p,int x,int y)
        {for(int i=0;i<20 && Main.tile[x,y].active();i++)p.PickTile(x,y,p.HeldItem.pick);}
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            var oldTiles=Main.tile;var oldItems=Main.item;var oldPlayer=Main.LocalPlayer;var oldRandom=Main.rand;
            bool oldWood=Runtime.MoreWoodEnabled,oldTerrain=Runtime.TerrainVeinEnabled,oldVein=Runtime.VeinEnabled,oldAnniversary=Main.tenthAnniversaryWorld,oldGood=Main.getGoodWorld;
            int oldLimit=Runtime.VeinLimit;
            var p=new Player(){whoAmI=Main.myPlayer,active=true,position=new Vector2(30*16,30*16)};Main.player[Main.myPlayer]=p;
            try
            {
                Main.netMode=0;Main.gameMenu=false;Main.playerInventory=false;Main.mapFullscreen=false;Main.ingameOptionsWindow=false;Main.getGoodWorld=false;
                Main.tile=new Tile[96,96];for(int x=0;x<96;x++)for(int y=0;y<96;y++)Main.tile[x,y]=new Tile();
                Main.item=new WorldItem[401];ClearItems();p.inventory[0].SetDefaults(ItemID.CopperAxe);
                int[] groundTypes={2,23,60,109,199,147,53,633},woods={9,619,620,621,911,2503,2504,5215};
                for(int i=0;i<groundTypes.Length;i++)
                {
                    int ground=groundTypes[i];bool oldSolid=Main.tileSolid[ground];Main.tileSolid[ground]=true;
                    Block(30,30,ground==53?323:ground==633?634:5);Block(30,31,ground);
                    try
                    {
                        int[] normal=TreeDrops(30,30,Main.tile[30,30],123,false),boosted=TreeDrops(30,30,Main.tile[30,30],123,true);
                        check(normal[0]==woods[i] && boosted[0]==normal[0] && boosted[1]==normal[1]*10 && boosted[2]==normal[2] && boosted[3]==normal[3],"native tree drops are exactly tenfold for wood item "+woods[i]);
                    }
                    finally{Main.tileSolid[ground]=oldSolid;}
                }
                Block(30,30,5);Block(30,31,2);Main.tile[30,30].frameX=22;Main.tile[30,30].frameY=198;
                bool sawAcorn=false;
                for(int seed=0;seed<20;seed++)
                {
                    int[] normal=TreeDrops(30,30,Main.tile[30,30],seed,false),boosted=TreeDrops(30,30,Main.tile[30,30],seed,true);
                    check(boosted[1]==normal[1]*10 && boosted[2]==normal[2] && boosted[3]==normal[3],"wood bonus leaves secondary tree drops unchanged at seed "+seed);
                    sawAcorn|=normal[2]==ItemID.Acorn;
                }
                check(sawAcorn,"native acorn drop was covered by the wood multiplier tests");
                foreach(int type in new[]{596,616})
                {
                    Main.tile[30,30].frameX=Main.tile[30,30].frameY=0;Main.tile[30,30].type=(ushort)type;
                    int[] normal=TreeDrops(30,30,Main.tile[30,30],17,false),boosted=TreeDrops(30,30,Main.tile[30,30],17,true);
                    check(normal[0]==ItemID.Wood && boosted[1]==normal[1]*10,"vanity tree wood is multiplied for tree tile "+type);
                }
                Block(30,30,323);Block(30,31,53);bool oldSandSolid=Main.tileSolid[53];Main.tileSolid[53]=true;Main.tenthAnniversaryWorld=true;
                try
                {
                    int[] normal=TreeDrops(30,30,Main.tile[30,30],9,false),boosted=TreeDrops(30,30,Main.tile[30,30],9,true);
                    check(boosted[1]==normal[1]*10,"wood multiplier applies after native special-seed bonuses");
                }
                finally{Main.tileSolid[53]=oldSandSolid;Main.tenthAnniversaryWorld=false;}
                Tile woodBlock=new Tile();woodBlock.type=TileID.WoodBlock;int amount=3;Runtime.MultiplyTreeWood(woodBlock,ItemID.Wood,ref amount);
                check(amount==3,"breaking placed wood blocks does not multiply wood");
                Tile tree=new Tile();tree.type=5;amount=2;Runtime.MultiplyTreeWood(tree,ItemID.Acorn,ref amount);
                check(amount==2,"non-wood tree items are not multiplied");
                Block(30,30,5);Main.tile[30,30].frameX=Main.tile[30,30].frameY=0;Block(30,31,2);ClearItems();
                int[] baseline=TreeDrops(30,30,Main.tile[30,30],42,false);Runtime.MoreWoodEnabled=true;Main.rand=new UnifiedRandom(42);
                WorldGen.KillTile_DropItems(30,30,Main.tile[30,30]);
                check(Main.item.Where(i=>i.active && i.type==ItemID.Wood).Sum(i=>i.stack)==baseline[1]*10,"original tree-drop spawning produces the multiplied wood quantity");

                ClearItems();for(int x=0;x<96;x++)for(int y=0;y<96;y++)Main.tile[x,y]=new Tile();
                p.inventory[0].SetDefaults(ItemID.CopperPickaxe);Runtime.TerrainVeinEnabled=true;Runtime.VeinEnabled=false;Runtime.VeinLimit=64;
                Block(30,30,0);Block(31,30,0);Block(32,30,0);Block(32,31,0);Block(31,31,1);Block(31,32,0);
                Block(29,29,0);Block(35,30,1);Block(33,30,TileID.Copper);Block(29,30,TileID.Grass);Block(28,30,1);
                Mine(p,30,30);for(int i=0;i<40;i++)Runtime.BeforeItemCheck(p);
                check(!Main.tile[30,30].active() && !Main.tile[31,30].active() && !Main.tile[32,30].active() && !Main.tile[32,31].active(),"dirt chain follows only face-connected dirt with ore chaining disabled");
                check(Main.tile[31,31].active() && Main.tile[31,32].active(),"stone cannot be mined by a dirt chain or bridge to other dirt");
                check(Main.tile[29,29].active(),"diagonal-only terrain is not chain-mined");
                check(Main.tile[35,30].active() && Main.tile[33,30].active() && Main.tile[29,30].active() && Main.tile[28,30].active(),"air gaps, ore and grass cannot bridge the terrain chain");
                Block(30,35,1);Block(31,35,1);Block(32,35,1);Block(31,36,0);Block(31,37,1);Mine(p,30,35);
                for(int i=0;i<40;i++)Runtime.BeforeItemCheck(p);
                check(!Main.tile[30,35].active() && !Main.tile[31,35].active() && !Main.tile[32,35].active() && Main.tile[31,36].active() && Main.tile[31,37].active(),"stone chain cannot mine dirt or bridge through it to other stone");
                Runtime.VeinLimit=2;for(int x=40;x<45;x++)Block(x,40,0);Mine(p,40,40);for(int i=0;i<40;i++)Runtime.BeforeItemCheck(p);
                check(Enumerable.Range(40,5).Count(x=>!Main.tile[x,40].active())==2,"terrain limit includes the manually mined first block");
                Runtime.TerrainVeinEnabled=false;Runtime.VeinEnabled=true;Block(45,45,0);Block(46,45,1);Mine(p,45,45);for(int i=0;i<20;i++)Runtime.BeforeItemCheck(p);
                check(!Main.tile[45,45].active() && Main.tile[46,45].active(),"ore chain toggle alone never enables dirt-and-stone chaining");
                Runtime.VeinLimit=64;Runtime.TerrainVeinEnabled=true;Block(50,30,0);Block(51,30,1);Mine(p,50,30);Runtime.TerrainVeinEnabled=false;Runtime.BeforeItemCheck(p);
                check(Main.tile[51,30].active(),"disabling terrain chaining cancels its pending work immediately");
                Runtime.VeinEnabled=true;Runtime.TerrainVeinEnabled=true;Main.playerInventory=true;
                Runtime.TerrainVeinEnabled=false;
                Block(50,50,TileID.Copper);Block(51,50,TileID.Copper);Block(52,50,TileID.Copper);Block(50,51,TileID.Dirt);Block(51,51,TileID.Stone);
                Mine(p,50,50);for(int i=0;i<40;i++)Runtime.BeforeItemCheck(p);
                check(!Main.tile[50,50].active() && !Main.tile[51,50].active() && !Main.tile[52,50].active() && Runtime.VeinEnabled,
                    "turning off terrain chaining while inventory is open still mines the entire copper chain");
                check(Main.tile[50,51].active() && Main.tile[51,51].active(),"ore-only mode with open inventory cannot mine adjacent dirt or stone");
                Runtime.VeinEnabled=false;Runtime.TerrainVeinEnabled=true;Block(55,50,TileID.Dirt);Block(56,50,TileID.Dirt);Block(55,51,TileID.Stone);
                Mine(p,55,50);for(int i=0;i<20;i++)Runtime.BeforeItemCheck(p);
                check(!Main.tile[55,50].active() && !Main.tile[56,50].active() && Main.tile[55,51].active(),"terrain-only chaining also works with inventory open and preserves unlike blocks");
                Main.playerInventory=false;
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-extra-settings.ini");
                Runtime.MoreWoodEnabled=false;Runtime.TerrainVeinEnabled=true;Runtime.Save();Runtime.MoreWoodEnabled=true;Runtime.TerrainVeinEnabled=false;Runtime.Load();
                check(!Runtime.MoreWoodEnabled && Runtime.TerrainVeinEnabled,"wood and terrain switches persist independently");
            }
            finally
            {
                Runtime.ConfigOverride=null;Main.tile=oldTiles;Main.item=oldItems;Main.player[Main.myPlayer]=oldPlayer;Main.rand=oldRandom;
                Runtime.MoreWoodEnabled=oldWood;Runtime.TerrainVeinEnabled=oldTerrain;Runtime.VeinEnabled=oldVein;Runtime.VeinLimit=oldLimit;
                Main.tenthAnniversaryWorld=oldAnniversary;Main.getGoodWorld=oldGood;
            }
            return results.ToArray();
        }
    }
}
