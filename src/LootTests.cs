using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics;
using Terraria.ID;

namespace TerrariaAssist
{
    public static class LootTests
    {
        private static WorldItem Drop(int index,int type,int stack,Vector2 center)
        {
            Item inner=new Item();inner.SetDefaults(type);inner.stack=stack;
            var item=new WorldItem(inner){whoAmI=index,Center=center};Main.item[index]=item;return item;
        }
        private static void ClearDrops()
        {for(int i=0;i<Main.item.Length;i++)Main.item[i]=new WorldItem(){whoAmI=i};}
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            var previous=Main.LocalPlayer;var items=Main.item;var matrix=Main.GameViewMatrix;var screen=Main.screenPosition;
            int screenWidth=Main.screenWidth,screenHeight=Main.screenHeight;var oldTiles=Main.tile;
            bool oldGather=Runtime.GatherVeinDropsEnabled,oldPickup=Runtime.ScreenPickupEnabled;
            var p=new Player(){whoAmI=Main.myPlayer,active=true};Main.player[Main.myPlayer]=p;
            try
            {
                Main.gameMenu=false;Main.mapFullscreen=false;Main.ingameOptionsWindow=false;Main.netMode=0;
                Main.item=new WorldItem[401];ClearDrops();Main.tile=new Tile[96,96];
                for(int x=0;x<96;x++)for(int y=0;y<96;y++)Main.tile[x,y]=new Tile();
                Runtime.VeinEnabled=true;Runtime.GatherVeinDropsEnabled=true;Runtime.ScreenPickupEnabled=false;Runtime.VeinLimit=64;
                p.position=new Vector2(30*16,35*16);p.inventory[0].SetDefaults(ItemID.CopperPickaxe);
                var existing=Drop(380,ItemID.CopperOre,10,new Vector2(50*16,30*16));Vector2 existingPosition=existing.position;
                for(int x=30;x<36;x++){Main.tile[x,35].active(true);Main.tile[x,35].type=TileID.Copper;}
                for(int i=0;i<10 && Main.tile[30,35].active();i++)p.PickTile(30,35,35);
                for(int i=0;i<50;i++)Runtime.BeforeItemCheck(p);
                var drops=Main.item.Where(i=>i.active && i.type==ItemID.CopperOre && i!=existing).ToArray();
                check(drops.Length==1 && drops[0].stack==6 && drops[0].Center==new Vector2(30*16+8,35*16+8),"actual ore chain produces one exact six-item pile at its first block");
                check(existing.position==existingPosition && existing.stack==10,"chain gathering leaves pre-existing world drops untouched");
                Runtime.GatherVeinDropsEnabled=false;ClearDrops();
                for(int x=30;x<35;x++){Main.tile[x,38].active(true);Main.tile[x,38].type=TileID.Copper;}
                for(int i=0;i<10 && Main.tile[30,38].active();i++)p.PickTile(30,38,35);
                for(int i=0;i<50;i++)Runtime.BeforeItemCheck(p);
                drops=Main.item.Where(i=>i.active && i.type==ItemID.CopperOre).ToArray();
                check(drops.Sum(i=>i.stack)==5 && drops.Select(i=>i.Center).Distinct().Count()==5,"disabling drop gathering preserves separate native ore positions and quantities");
                Runtime.GatherVeinDropsEnabled=true;ClearDrops();
                for(int x=30;x<33;x++){Main.tile[x,41].active(true);Main.tile[x,41].type=TileID.Copper;}
                for(int i=0;i<10 && Main.tile[30,41].active();i++)p.PickTile(30,41,35);
                var pile=Main.item.First(i=>i.active);pile.stack=pile.maxStack-1;int total=pile.stack+2;
                for(int i=0;i<50;i++)Runtime.BeforeItemCheck(p);
                drops=Main.item.Where(i=>i.active).ToArray();
                check(drops.Length==2 && drops.Sum(i=>i.stack)==total && drops.All(i=>i.stack<=i.maxStack),"chain pile overflow preserves every item and respects maxStack");

                Main.screenWidth=800;Main.screenHeight=600;Main.screenPosition=new Vector2(300,200);
                Main.GameViewMatrix=new SpriteViewMatrix(null);Main.GameViewMatrix.SetViewportOverride(new Viewport(0,0,800,600));
                p.position=new Vector2(690,479);p.velocity=Vector2.Zero;Runtime.ScreenPickupEnabled=true;ClearDrops();
                var loot=Drop(0,ItemID.CopperOre,9,new Vector2(1050,300));int vanilla=p.GetItemGrabRange(loot.inner);
                check(p.GetItemGrabRange(loot)>vanilla && Runtime.LootOnScreen(loot),"native WorldItem grab range expands for an item near the viewport corner");
                Main.GameViewMatrix.Zoom=new Vector2(2);
                check(!Runtime.LootOnScreen(loot) && p.GetItemGrabRange(loot)==vanilla,"zooming in removes off-screen loot from expanded range");
                Main.GameViewMatrix.Zoom=new Vector2(0.5f);loot.Center=new Vector2(1400,500);
                check(Runtime.LootOnScreen(loot) && p.GetItemGrabRange(loot)>vanilla,"zooming out covers the full enlarged world view");
                Main.GameViewMatrix.Zoom=Vector2.One;loot.Center=new Vector2(1150,500);
                check(!Runtime.LootOnScreen(loot) && p.GetItemGrabRange(loot)==vanilla,"off-screen items retain original pickup distance");
                loot.Center=new Vector2(1050,300);Main.mapFullscreen=true;
                check(p.GetItemGrabRange(loot)==vanilla,"fullscreen map does not turn into world-wide pickup");Main.mapFullscreen=false;
                var grab=typeof(Player).GetMethod("GrabItems",BindingFlags.Instance|BindingFlags.NonPublic);
                Action scan=()=>grab.Invoke(p,new object[]{p.whoAmI});
                scan();check(loot.beingGrabbed && Math.Abs(loot.velocity.Length()-24)<0.01f && Vector2.Dot(loot.velocity,p.Center-loot.Center)>0,"native pickup scan attracts visible loot toward the player at bounded speed");
                // Exercise the native grabbed-item movement and inventory insertion.
                for(int i=0;i<60 && loot.active;i++){scan();if(loot.active)loot.UpdateItem(loot.whoAmI);}
                check(!loot.active && p.inventory.Sum(i=>i.type==ItemID.CopperOre?i.stack:0)==9,"visible ore is actually pulled and inserted by the original inventory code without duplication");
                ClearDrops();loot=Drop(0,ItemID.SilverCoin,17,new Vector2(1050,300));
                for(int i=0;i<60 && loot.active;i++){scan();if(loot.active)loot.UpdateItem(loot.whoAmI);}
                check(!loot.active && Utils.CoinsCount(p.inventory)==1700,"visible coins reach the coin slots with exact original value");
                ClearDrops();loot=Drop(0,ItemID.CopperOre,8,new Vector2(1050,300));
                for(int i=0;i<50;i++){p.inventory[i].SetDefaults(ItemID.DirtBlock);p.inventory[i].stack=p.inventory[i].maxStack;}
                scan();check(!loot.beingGrabbed && loot.stack==8 && loot.velocity==Vector2.Zero,"full inventory leaves unstackable loot in the world intact");
                p.inventory[0].SetDefaults(ItemID.CopperOre);p.inventory[0].stack=10;scan();
                check(loot.beingGrabbed,"full inventory still attracts loot that fits an existing stack");
                loot.beingGrabbed=false;loot.velocity=Vector2.Zero;loot.grabDelayTime=60;loot.grabDelayPlayer=p.whoAmI;scan();
                check(!loot.beingGrabbed && loot.velocity==Vector2.Zero,"original pickup delay is preserved");loot.grabDelayTime=0;
                loot.playerIndexTheItemIsReservedFor=1;scan();check(!loot.beingGrabbed,"loot reserved for another player is not pulled");loot.playerIndexTheItemIsReservedFor=p.whoAmI;
                p.preventAllItemPickups=true;scan();check(!loot.beingGrabbed,"Encumbering Stone pickup prevention is respected");p.preventAllItemPickups=false;
                Runtime.ScreenPickupEnabled=false;scan();check(!loot.beingGrabbed && p.GetItemGrabRange(loot)==vanilla,"disabling screen pickup restores the native range and pull behavior");
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-loot-settings.ini");
                Runtime.GatherVeinDropsEnabled=false;Runtime.ScreenPickupEnabled=false;Runtime.Save();Runtime.GatherVeinDropsEnabled=true;Runtime.ScreenPickupEnabled=true;Runtime.Load();
                check(!Runtime.GatherVeinDropsEnabled && !Runtime.ScreenPickupEnabled,"both loot settings persist across reload");
            }
            finally
            {
                Runtime.ConfigOverride=null;Main.player[Main.myPlayer]=previous;Main.item=items;Main.tile=oldTiles;
                Main.GameViewMatrix=matrix;Main.screenPosition=screen;Main.screenWidth=screenWidth;Main.screenHeight=screenHeight;
                Runtime.GatherVeinDropsEnabled=oldGather;Runtime.ScreenPickupEnabled=oldPickup;
            }
            return results.ToArray();
        }
    }
}
