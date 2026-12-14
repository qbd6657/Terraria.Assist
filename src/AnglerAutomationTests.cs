using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.FishDropRules;
using Terraria.ID;
using Terraria.IO;

namespace TerrariaAssist
{
    public static class AnglerAutomationTests
    {
        public static string[] Run()
        {
            var results = new List<string>();
            Action<bool,string> check = (ok,name) => {
                if (!ok) throw new Exception("FAIL " + name);
                results.Add("PASS " + name);
            };
            var oldTiles=Main.tile;
            var oldDrops=Main.FishDropsDB;
            var oldPlayer=Main.LocalPlayer;
            var oldWorld=Main.ActiveWorldFileData;
            int oldWidth=Main.maxTilesX, oldHeight=Main.maxTilesY, oldMode=Main.netMode, oldQuest=Main.anglerQuest;
            double oldSurface=Main.worldSurface, oldRock=Main.rockLayer;
            bool oldMenu=Main.gameMenu, oldQuestFinished=Main.anglerQuestFinished;
            bool oldSolid=Main.tileSolid[TileID.Stone], oldInventory=Main.playerInventory;
            var player=new Player{whoAmI=Main.myPlayer,active=true,position=new Vector2(1200,1200)};
            player.inventory[0].SetDefaults(ItemID.WoodFishingPole);
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
            var runtime=typeof(Runtime);
            var phase=runtime.GetField("anglerStep",flags);
            var actor=runtime.GetField("anglerPlayer",flags);
            var world=runtime.GetField("anglerWorld",flags);
            try
            {
                Main.maxTilesX=220;Main.maxTilesY=650;Main.worldSurface=110;Main.rockLayer=250;
                Main.netMode=0;
                Main.gameMenu=Main.playerInventory=Main.anglerQuestFinished=false;
                Main.player[Main.myPlayer]=player;
                Main.ActiveWorldFileData=new WorldFileData();
                typeof(Player).GetProperty("talkNPC").SetValue(player,-1,null);
                Main.tile=new Tile[Main.maxTilesX,Main.maxTilesY];
                for(int x=0;x<Main.maxTilesX;x++)
                for(int y=0;y<Main.maxTilesY;y++)Main.tile[x,y]=new Tile();
                Main.tileSolid[TileID.Stone]=true;
                for(int x=76;x<100;x++)
                {
                    Main.tile[x,80].type=TileID.Stone;
                    Main.tile[x,80].active(true);
                }
                for(int x=100;x<144;x++)
                for(int y=80;y<89;y++)Main.tile[x,y].liquid=255;
                for(int x=76;x<100;x++)
                {
                    Main.tile[x,274].type=TileID.Stone;
                    Main.tile[x,274].active(true);
                }
                for(int x=100;x<144;x++)
                for(int y=274;y<283;y++)Main.tile[x,y].liquid=255;
                Main.FishDropsDB=new FishDropRuleList();
                new GameContentFishDropPopulator(Main.FishDropsDB).Populate();
                var deepPonds=new AnglerPonds(player.Center);
                AnglerPonds.Spot deepSpot;
                bool deepSearchExhausted;
                check(deepPonds.Find(player,ItemID.Fishotron,out deepSpot,out deepSearchExhausted) && deepSpot.Aim.Y/16>=274 &&
                    deepPonds.IsUsable(player,ItemID.Fishotron,deepSpot),
                    "Caverns quest skips the entire surface and underground and reaches a valid pool in its first search batch");
                var ponds=new AnglerPonds(player.Center);
                AnglerPonds.Spot spot=default(AnglerPonds.Spot);
                bool found=false,exhausted=false;
                for(int i=0;i<100 && !found && !exhausted;i++) found=ponds.Find(player,2461,out spot,out exhausted);
                check(found && ponds.IsUsable(player,2461,spot),"angler finds a surface pool with dry footing using native quest drop conditions");
                check(!ponds.IsUsable(player,2453,spot) && !ponds.IsUsable(player,ItemID.BumblebeeTuna,spot),
                    "angler rejects a regular surface pool for sky-only and honey quest fish");
                check(ponds.HasCatchableBobber(player,2461,spot.Aim),
                    "angler accepts the actual bobber in the intended task pool at "+spot.Aim);
                check(!ponds.HasCatchableBobber(player,2461,new Vector2(76*16,78*16)),
                    "angler rejects a bobber that lands on dry ground");
                check(!ponds.HasCatchableBobber(player,2453,spot.Aim),
                    "angler rejects an actual bobber whose depth differs from the task fish requirement");
                player.ZoneSnow=true;
                check(ponds.HasCatchableBobber(player,ItemID.Pengfish,spot.Aim) &&
                    ponds.HasCatchableBobber(player,ItemID.TundraTrout,spot.Aim),
                    "pure surface snow can yield Pengfish and Tundra Trout");
                player.ZoneCorrupt=true;
                check(!ponds.HasCatchableBobber(player,ItemID.Pengfish,spot.Aim) &&
                    !ponds.HasCatchableBobber(player,ItemID.TundraTrout,spot.Aim),
                    "ordered native fishing rules reject corrupted surface snow for both quest fish");
                player.ZoneCorrupt=false;player.ZoneCrimson=true;
                check(!ponds.HasCatchableBobber(player,ItemID.Pengfish,spot.Aim),
                    "crimson snow also cannot replace pure surface tundra");
                player.ZoneCrimson=false;player.ZoneSnow=false;

                for(int x=40;x<98;x++)
                for(int y=85;y<140;y++)
                {
                    Main.tile[x,y].active(true);
                    Main.tile[x,y].type=TileID.SnowBlock;
                }
                check(new AnglerPonds(player.Center).IsUsable(player,ItemID.Pengfish,spot),
                    "pre-teleport scene scan approves a genuine surface tundra pond");
                for(int x=40;x<98;x++)
                for(int y=85;y<140;y++)Main.tile[x,y].type=TileID.CorruptIce;
                check(!new AnglerPonds(player.Center).IsUsable(player,ItemID.Pengfish,spot),
                    "pre-teleport scene scan rejects a previously recorded pond after corruption");
                for(int x=40;x<98;x++)
                for(int y=85;y<140;y++)Main.tile[x,y].active(false);

                var retry=new AnglerPonds(player.Center);
                retry.RejectPond(2461,spot);
                check(retry.IsRejectedPond(spot.Aim+new Vector2(8*16,0)),
                    "failed pond is excluded at adjacent cast points on its same connected surface");
                AnglerPonds.Spot another;
                bool retried=false,retryExhausted=false;
                for(int i=0;i<100 && !retried && !retryExhausted;i++)retried=retry.Find(player,2461,out another,out retryExhausted);
                check(!retried && retryExhausted,"the scanner does not retry the same failed pond at a slightly different coordinate");
                string file=Path.Combine(AssistTests.FixturePath("fixtures"), "terraria-angler-fixture-"+Guid.NewGuid().ToString("N"),"world.csv");
                var locations=new Dictionary<int,AnglerPonds.Spot>();
                locations.Add(2461,spot);
                AnglerPonds.Save(file,locations);
                locations.Clear();
                AnglerPonds.ReadSaved(file,locations);
                check(locations[2461].Foot==spot.Foot && locations[2461].Aim==spot.Aim,"confirmed fixed fishing points round-trip");

                Main.anglerQuest=Array.IndexOf(Main.anglerQuestItemNetIDs,2461);
                player.inventory[1].SetDefaults(2461);
                runtime.GetField("anglerHeldRod",flags).SetValue(null,player.HeldItem.type);
                runtime.GetField("anglerFish",flags).SetValue(null,2461);
                phase.SetValue(null,Enum.Parse(phase.FieldType,"Fishing"));
                actor.SetValue(null,player);
                world.SetValue(null,Main.ActiveWorldFileData);
                Runtime.FishingActive=true;
                var update=runtime.GetMethod("UpdateAnglerLoop",flags);
                update.Invoke(null,null);
                check((string)phase.GetValue(null).ToString()=="Return" && !Runtime.FishingActive,
                    "angler stops recasting and heads for turn-in once the current task fish reaches inventory");
                Main.netMode=1;
                update.Invoke(null,null);
                check(phase.GetValue(null).ToString()=="Idle","automatic angler stays out of multiplayer");
            }
            finally
            {
                Main.tile=oldTiles;Main.FishDropsDB=oldDrops;Main.player[Main.myPlayer]=oldPlayer;Main.ActiveWorldFileData=oldWorld;
                Main.maxTilesX=oldWidth;Main.maxTilesY=oldHeight;Main.worldSurface=oldSurface;Main.rockLayer=oldRock;
                Main.netMode=oldMode;Main.gameMenu=oldMenu;Main.anglerQuest=oldQuest;Main.anglerQuestFinished=oldQuestFinished;
                Main.tileSolid[TileID.Stone]=oldSolid;Main.playerInventory=oldInventory;
                phase.SetValue(null,Enum.Parse(phase.FieldType,"Idle"));actor.SetValue(null,null);world.SetValue(null,null);
                Runtime.FishingActive=false;
            }
            return results.ToArray();
        }
    }
}
