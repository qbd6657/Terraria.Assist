using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics;
using Terraria.ID;

namespace TerrariaAssist
{
    public static class ReviewTests
    {
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            var p=Main.LocalPlayer;var oldItems=Main.item;var oldMatrix=Main.GameViewMatrix;var oldScreen=Main.screenPosition;
            int oldWidth=Main.screenWidth,oldHeight=Main.screenHeight;var oldHit=p.hitTile;var oldHeld=p.inventory[0];
            bool oldTerrain=Runtime.TerrainVeinEnabled,oldGather=Runtime.GatherVeinDropsEnabled,oldPickup=Runtime.ScreenPickupEnabled;
            Vector2 oldPosition=p.position;
            try
            {
                Main.gameMenu=false;Main.netMode=0;Main.mapFullscreen=false;Main.ingameOptionsWindow=false;
                Runtime.TerrainVeinEnabled=true;Runtime.GatherVeinDropsEnabled=true;
                Main.tile[30,30].type=TileID.Stone;Main.tile[30,30].active(true);p.inventory[0]=new Item();p.inventory[0].SetDefaults(ItemID.CopperPickaxe);p.hitTile=null;
                bool threw=false;try{p.PickTile(30,30,35);}catch(NullReferenceException){threw=true;}
                check(threw && !(bool)typeof(Runtime).GetField("veinDropCapture",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null),"exception inside actual PickTile clears drop-capture scope through IL finally");p.hitTile=oldHit;
                Main.item=new WorldItem[401];for(int i=0;i<401;i++)Main.item[i]=new WorldItem(){whoAmI=i};
                int spawned=Item.NewItem(WorldGen.GetItemSource_FromTileBreak(40,40),new Vector2(640,640),ItemID.CopperOre);
                check(Main.item[spawned].Center==new Vector2(640,640),"an unrelated drop after mining failure remains at its original spawn position");
                Main.screenWidth=800;Main.screenHeight=600;Main.screenPosition=Vector2.Zero;p.position=new Vector2(390,279);Runtime.ScreenPickupEnabled=true;
                Main.GameViewMatrix=new SpriteViewMatrix(null);Main.GameViewMatrix.SetViewportOverride(new Viewport(0,0,800,600));
                var grab=typeof(Player).GetMethod("GrabItems",BindingFlags.NonPublic|BindingFlags.Instance);Main.item[0]=null;
                threw=false;try{grab.Invoke(p,new object[]{p.whoAmI});}catch(TargetInvocationException ex){threw=ex.InnerException is NullReferenceException;}
                check(threw && typeof(Runtime).GetField("lootScanPlayer",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)==null,"exception inside native pickup scan releases cached camera scope");
                for(int i=0;i<400;i++)
                {
                    Item inner=new Item();inner.SetDefaults(ItemID.CopperOre);
                    Main.item[i]=new WorldItem(inner){whoAmI=i,Center=new Vector2(50+i%20*10,100+i/20*10)};
                }
                var clock=System.Diagnostics.Stopwatch.StartNew();
                for(int round=0;round<500;round++)for(int i=0;i<400;i++){Runtime.ScreenGrabRange(42,p,Main.item[i]);Runtime.BoostScreenPull(p,Main.item[i]);}
                clock.Stop();double original=clock.Elapsed.TotalMilliseconds;
                clock.Restart();
                for(int round=0;round<500;round++)
                {
                    Runtime.BeginLootScan(p);
                    for(int i=0;i<400;i++){Runtime.ScreenGrabRange(42,p,Main.item[i]);Runtime.BoostScreenPull(p,Main.item[i]);}
                    Runtime.EndLootScan();
                }
                clock.Stop();results.Add("BENCH 200000 item range/pull pairs, independent camera lookups: "+original.ToString("0.###")+" ms; shared scan cache: "+clock.Elapsed.TotalMilliseconds.ToString("0.###")+" ms");
                check(Main.item[0].velocity.Length()<=24.001f,"cached pickup path retains bounded attraction velocity");
                Runtime.BeginLootScan(p);Runtime.EndLootScan();Main.GameViewMatrix.Zoom=new Vector2(2);
                check(!Runtime.LootOnScreen(Main.item[0]),"pickup camera cache never leaks into the next scan or camera zoom");
            }
            finally
            {
                Runtime.EndLootScan();Runtime.CancelVeinDropCapture();Main.item=oldItems;Main.GameViewMatrix=oldMatrix;Main.screenPosition=oldScreen;
                Main.screenWidth=oldWidth;Main.screenHeight=oldHeight;p.position=oldPosition;p.hitTile=oldHit;p.inventory[0]=oldHeld;
                Runtime.TerrainVeinEnabled=oldTerrain;Runtime.GatherVeinDropsEnabled=oldGather;Runtime.ScreenPickupEnabled=oldPickup;
            }
            return results.ToArray();
        }
    }
}
