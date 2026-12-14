using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;

namespace TerrariaAssist
{
    public static class FastFishingTests
    {
        private static void CheckFullFishingLoop(Action<bool,string> check,Player player)
        {
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
            bool oldServer=Main.dedServ,oldFishing=Runtime.FishingActive,oldAuto=Runtime.FishingEnabled;var oldProjectiles=Main.projectile;var oldInventory=player.inventory;var oldPosition=player.position;var oldScreen=Main.screenPosition;var oldMatrix=Main.GameViewMatrix;
            int oldMouseX=Main.mouseX,oldMouseY=Main.mouseY;var tick=typeof(Runtime).GetField("ticks",flags);int initialTick=(int)tick.GetValue(null);
            try
            {
                // Only suppress graphics loading. All casting, shooting, projectile movement,
                // wet collision, catch, reel, inventory delivery and automation run their real methods.
                Main.dedServ=true;Main.screenPosition=Vector2.Zero;Main.mouseX=720;Main.mouseY=481;
                Main.GameViewMatrix=new Terraria.Graphics.SpriteViewMatrix(null);Main.GameViewMatrix.SetViewportOverride(new Microsoft.Xna.Framework.Graphics.Viewport(0,0,1280,720));
                Main.projectile=new Projectile[1000];for(int i=0;i<Main.projectile.Length;i++)Main.projectile[i]=new Projectile();
                player.inventory=oldInventory.Select(i=>i.Clone()).ToArray();player.position=new Vector2(600,240);player.itemAnimation=player.itemTime=0;
                player.lastVisualizedSelectedItem=player.HeldItem.Clone();player.chest=-1;typeof(Player).GetProperty("talkNPC").SetValue(player,-1,null);
                Runtime.FishingEnabled=true;Runtime.FishingActive=false;Runtime.FastFishingEnabled=true;
                typeof(Runtime).GetField("fishRequiresCast",flags).SetValue(null,false);
                int casts=0,mostBobbers=0;
                for(int frame=0;frame<80;frame++)
                {
                    tick.SetValue(null,initialTick+frame);player.controlUseItem=frame==0;if(frame==0)player.releaseUseItem=true;
                    bool before=Main.projectile.Any(b=>b.active && b.bobber && b.owner==player.whoAmI);
                    player.ItemCheck();
                    int active=Main.projectile.Count(b=>b.active && b.bobber && b.owner==player.whoAmI);mostBobbers=Math.Max(mostBobbers,active);
                    if(!before && active>0)casts++;
                    if(frame==0)check(active==1,"a real first ItemCheck cast creates exactly one bobber instead of an empty rod swing");
                    for(int i=0;i<Main.projectile.Length;i++)if(Main.projectile[i].active)Main.projectile[i].Update(i);
                }
                int caught=player.inventory.Where(i=>!i.IsAir && i.type!=ItemID.WoodFishingPole && i.type!=ItemID.MasterBait).Sum(i=>i.stack);
                check(casts>=3 && caught>=2 && mostBobbers==1,"80 actual player/projectile updates complete cast-water-bite-reel-delivery-recast cycles (casts="+casts+", caught="+caught+")");
                for(int i=0;i<Main.projectile.Length;i++)Main.projectile[i]=new Projectile();
                Runtime.FishingEnabled=false;Runtime.FishingActive=false;player.itemAnimation=player.itemTime=0;
                player.controlUseItem=player.releaseUseItem=true;player.ItemCheck();
                check(Main.projectile.Count(b=>b.active && b.bobber && b.owner==player.whoAmI)==1,"manual fast fishing creates a real bobber with automatic fishing switched off");
                for(int frame=0;frame<10;frame++)
                {
                    tick.SetValue(null,initialTick+81+frame);player.controlUseItem=false;player.ItemCheck();
                    for(int i=0;i<Main.projectile.Length;i++)if(Main.projectile[i].active)Main.projectile[i].Update(i);
                }
                check(Main.projectile.Count(b=>b.active && b.bobber && b.owner==player.whoAmI)==1 && !Runtime.FishingActive,
                    "manual fast fishing keeps its cast in the water instead of repeatedly swinging or automatically recalling it");
                CheckGoldenRodCasts(check, player, tick, initialTick + 120);
            }
            finally
            {
                Runtime.FishingActive=oldFishing;Runtime.FishingEnabled=oldAuto;Runtime.AfterItemCheck(player);Main.dedServ=oldServer;Main.projectile=oldProjectiles;player.inventory=oldInventory;player.position=oldPosition;
                player.itemAnimation=player.itemTime=0;Main.screenPosition=oldScreen;Main.GameViewMatrix=oldMatrix;Main.mouseX=oldMouseX;Main.mouseY=oldMouseY;tick.SetValue(null,initialTick);
            }
        }

        private static void CheckGoldenRodCasts(Action<bool,string> check, Player player, FieldInfo tick, int startTick)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var runtime = typeof(Runtime);
            var step = runtime.GetField("anglerStep", flags);
            var update = runtime.GetMethod("UpdateAnglerLoop", flags);
            var clock = runtime.GetField("fastFishingClockStarted", flags);
            var nextCheck = runtime.GetField("fastFishingNextCheck", flags);
            bool oldClock = (bool)clock.GetValue(null);
            int oldNextCheck = (int)nextCheck.GetValue(null);
            var oldTiles = Main.tile;
            int oldQuest = Main.anglerQuest, oldHeight = Main.maxTilesY;
            bool oldFinished = Main.anglerQuestFinished, oldFast = Runtime.FastFishingEnabled;
            const int fish = 2461;
            try
            {
                Main.maxTilesY = 160;
                Main.tile = new Tile[96,160];
                for (int x = 0; x < 96; x++)
                for (int y = 0; y < 160; y++) Main.tile[x,y] = new Tile();
                for (int x = 40; x < 44; x++)
                for (int y = 30; y < 52; y++) Main.tile[x,y].liquid = 255;

                player.inventory[0].SetDefaults(ItemID.GoldenFishingRod);
                player.lastVisualizedSelectedItem = player.HeldItem.Clone();
                Main.anglerQuest = Array.IndexOf(Main.anglerQuestItemNetIDs, fish);
                Main.anglerQuestFinished = false;
                Main.screenPosition = new Vector2(121.4f, 81.5f);
                // Leave fast flight active but defer the catch roll and its graphics.
                clock.SetValue(null, true);
                nextCheck.SetValue(null, startTick + 500);

                for (int scenario = 0; scenario < 3; scenario++)
                {
                    bool platform = scenario == 2;
                    bool fast = scenario != 0;
                    for (int i = 0; i < Main.projectile.Length; i++) Main.projectile[i] = new Projectile();
                    player.position = new Vector2(600, 294);
                    if (platform)
                    {
                        for (int x = 40; x < 67; x++)
                        for (int y = 30; y < 52; y++) Main.tile[x,y].liquid = 255;
                        for (int x = 40; x < 67; x++)
                        {
                            Main.tile[x,28].type = TileID.Platforms;
                            Main.tile[x,28].active(true);
                        }
                        player.position = new Vector2(656, 28 * 16 - player.height);
                    }
                    player.itemAnimation = player.itemTime = 0;
                    player.controlUseItem = false;
                    Runtime.FishingEnabled = true;
                    Runtime.FastFishingEnabled = fast;
                    Runtime.FishingActive = false;
                    var spot = new AnglerPonds.Spot { Foot = player.Bottom, Aim = new Vector2(40 * 16 + 8, 30 * 16 + 10) };
                    var ponds = new AnglerPonds(player.Center);
                    runtime.GetField("anglerPlayer", flags).SetValue(null, player);
                    runtime.GetField("anglerWorld", flags).SetValue(null, Main.ActiveWorldFileData);
                    runtime.GetField("anglerHeldRod", flags).SetValue(null, player.HeldItem.type);
                    runtime.GetField("anglerFish", flags).SetValue(null, fish);
                    runtime.GetField("anglerSpot", flags).SetValue(null, spot);
                    runtime.GetField("anglerWait", flags).SetValue(null, 0);
                    runtime.GetField("ponds", flags).SetValue(null, ponds);
                    step.SetValue(null, Enum.Parse(step.FieldType, "StartFishing"));
                    tick.SetValue(null, startTick);
                    update.Invoke(null, null);
                    if (platform)
                    {
                        tick.SetValue(null, startTick + 1);
                        player.ItemCheck();
                        check(Main.projectile.Any(b => b.active && b.bobber && b.velocity.X > 0),
                            "golden rod casts right toward open water from a platform even with the sampled shore tile on the left");
                    }
                    var entry = RunUntilWet(player, tick, startTick + 2);
                    check(entry != null && ponds.HasCatchableBobber(player, fish, entry.Center),
                        platform ? "golden rod task cast from a platform settles in the open pool on the right" :
                        "golden rod task cast enters a four-tile-wide lower pool with fast fishing " + (fast ? "on" : "off"));
                    startTick += 100;
                }

                step.SetValue(null, Enum.Parse(step.FieldType, "Idle"));
                for (int i = 0; i < Main.projectile.Length; i++) Main.projectile[i] = new Projectile();
                for (int x = 40; x < 67; x++)
                {
                    Main.tile[x,28].active(false);
                    for (int y = 30; y < 52; y++) Main.tile[x,y].liquid = 0;
                }
                const int recastRow = 82;
                for (int x = 44; x < 48; x++)
                for (int y = recastRow; y < recastRow + 22; y++) Main.tile[x,y].liquid = 255;
                for (int x = 36; x < 44; x++)
                {
                    Main.tile[x,recastRow].type = TileID.Stone;
                    Main.tile[x,recastRow].active(true);
                }
                player.position = new Vector2(600, recastRow * 16 - player.height);
                player.itemAnimation = player.itemTime = 0;
                player.controlUseItem = false;
                Runtime.FishingActive = false;
                Runtime.FastFishingEnabled = true;
                runtime.GetField("fishRequiresCast", flags).SetValue(null, false);
                var existing = Main.projectile[0];
                existing.SetDefaults(player.HeldItem.shoot);
                existing.owner = player.whoAmI;
                Vector2 target = new Vector2(46 * 16, recastRow * 16);
                existing.Center = target;
                existing.active = existing.wet = true;
                tick.SetValue(null, startTick - startTick % 12);
                player.ItemCheck();
                check(Runtime.FishingActive, "automatic fishing adopts a golden rod float already in water");
                existing.active = false;
                var recast = RunUntilWet(player, tick, startTick + 1);
                check(recast != null && recast.Center.X >= 44 * 16 && recast.Center.X < 48 * 16 &&
                    recast.Center.Y >= target.Y - 8f && recast.Center.Y < target.Y + 32f,
                    "golden rod automatic recast returns to the adopted float's water instead of hitting the bank" +
                    " (entry " + (recast == null ? Runtime.Status : recast.Center.ToString()) + ")");
            }
            finally
            {
                Main.tile = oldTiles;
                Main.maxTilesY = oldHeight;
                Main.anglerQuest = oldQuest;
                Main.anglerQuestFinished = oldFinished;
                Runtime.FastFishingEnabled = oldFast;
                clock.SetValue(null, oldClock);
                nextCheck.SetValue(null, oldNextCheck);
                step.SetValue(null, Enum.Parse(step.FieldType, "Idle"));
                runtime.GetField("anglerPlayer", flags).SetValue(null, null);
                runtime.GetField("anglerWorld", flags).SetValue(null, null);
                runtime.GetField("ponds", flags).SetValue(null, null);
            }
        }

        private static Projectile RunUntilWet(Player player, FieldInfo tick, int startTick)
        {
            for (int frame = 0; frame < 90; frame++)
            {
                tick.SetValue(null, startTick + frame);
                player.controlUseItem = false;
                player.ItemCheck();
                for (int i = 0; i < Main.projectile.Length; i++)
                {
                    var bobber = Main.projectile[i];
                    if (!bobber.active) continue;
                    bobber.Update(i);
                    if (!bobber.active || !bobber.bobber || !bobber.wet) continue;
                    for (int settle = 0; settle < 25 && bobber.active && bobber.wet; settle++) bobber.Update(i);
                    return bobber.active && bobber.wet ? bobber : null;
                }
            }
            return null;
        }

        private static void CheckRealPool(Action<bool,string> check,Player player,MethodInfo ai,FieldInfo clockStarted)
        {
            var oldInstance=Main.instance;var oldDatabase=Main.FishDropsDB;var oldTiles=Main.tile;
            double oldSurface=Main.worldSurface,oldRock=Main.rockLayer;bool oldBlood=Main.bloodMoon,oldDay=Main.dayTime;
            try
            {
                // A shallow 120-tile pond exercises real catch rules without spawning decorative fish particles.
                var dummy=(Main)FormatterServices.GetUninitializedObject(typeof(Main));
                typeof(Microsoft.Xna.Framework.Game).GetField("isActive",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(dummy,true);
                dummy.ChumBucketProjectileHelper=new Terraria.GameContent.ChumBucketProjectileHelper();Main.instance=dummy;
                Main.FishDropsDB=new Terraria.GameContent.FishDropRules.FishDropRuleList();
                new Terraria.GameContent.FishDropRules.GameContentFishDropPopulator(Main.FishDropsDB).Populate();
                Main.tile=new Tile[96,96];for(int x=0;x<96;x++)for(int y=0;y<96;y++)Main.tile[x,y]=new Tile();
                for(int x=15;x<75;x++)for(int y=30;y<32;y++)Main.tile[x,y].liquid=255;
                Main.worldSurface=40;Main.rockLayer=60;Main.bloodMoon=false;Main.dayTime=true;
                Func<Projectile> cast=()=>{var b=new Projectile();b.SetDefaults(player.HeldItem.shoot);b.owner=Main.myPlayer;b.active=true;b.wet=true;b.position=new Vector2(45*16+8-b.width/2f,30*16+9-b.height/2f);b.velocity=Vector2.Zero;return b;};
                Runtime.FastFishingEnabled=true;clockStarted.SetValue(null,false);Main.rand=new UnifiedRandom(42);ai.Invoke(cast(),null); // Warm native rule JIT.
                int immediate=0;for(int seed=1;seed<=16;seed++)
                {
                    var b=cast();clockStarted.SetValue(null,false);Main.rand=new UnifiedRandom(seed);ai.Invoke(b,null);
                    if(b.ai[1]<0f && b.localAI[1]!=0f)immediate++;
                }
                check(immediate==16,"16 real-pool casts receive a native rolled catch on their first wet AI update, before float settling");
                CheckFullFishingLoop(check,player);
            }
            finally{Main.instance=oldInstance;Main.FishDropsDB=oldDatabase;Main.tile=oldTiles;Main.worldSurface=oldSurface;Main.rockLayer=oldRock;Main.bloodMoon=oldBlood;Main.dayTime=oldDay;clockStarted.SetValue(null,false);}
        }
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
            var ai=typeof(Projectile).GetMethod("AI_061_FishingBobber",flags);
            RuntimeHelpers.PrepareMethod(ai.MethodHandle);
            RuntimeHelpers.PrepareMethod(typeof(Projectile).GetMethod("Update",flags).MethodHandle);
            var oldPlayer=Main.LocalPlayer;var oldTiles=Main.tile;var oldItems=Main.item;var oldRandom=Main.rand;var oldProjectiles=Main.projectile;
            bool oldFast=Runtime.FastFishingEnabled,oldAuto=Runtime.FishingEnabled,oldFishingActive=Runtime.FishingActive;
            bool oldMenu=Main.gameMenu,oldOptions=Main.ingameOptionsWindow,oldInventory=Main.playerInventory,oldWriting=Terraria.GameInput.PlayerInput.WritingText;
            int oldMode=Main.netMode,oldX=Main.maxTilesX,oldY=Main.maxTilesY;bool oldSolid=Main.tileSolid[TileID.Stone];
            string oldConfig=Runtime.ConfigOverride;var clockStarted=typeof(Runtime).GetField("fastFishingClockStarted",flags);var nextCheck=typeof(Runtime).GetField("fastFishingNextCheck",flags);
            var tick=typeof(Runtime).GetField("ticks",flags);int oldTick=(int)tick.GetValue(null);
            var p=new Player(){whoAmI=Main.myPlayer,active=true,position=new Vector2(240,240)};Main.player[Main.myPlayer]=p;
            try
            {
                Main.gameMenu=false;Main.ingameOptionsWindow=false;Main.playerInventory=false;Main.netMode=0;Terraria.GameInput.PlayerInput.WritingText=false;
                Main.drawingPlayerChat=Main.editSign=Main.editChest=false;Main.inFancyUI=Main.blockInput=false;
                p.inventory[0].SetDefaults(ItemID.WoodFishingPole);p.inventory[54].SetDefaults(ItemID.MasterBait);p.inventory[54].stack=100;
                Main.tile=new Tile[96,96];Main.maxTilesX=Main.maxTilesY=96;
                for(int x=0;x<96;x++)for(int y=0;y<96;y++)Main.tile[x,y]=new Tile();
                Main.item=new WorldItem[401];for(int i=0;i<Main.item.Length;i++)Main.item[i]=new WorldItem(){whoAmI=i};
                var b=new Projectile();b.SetDefaults(p.HeldItem.shoot);b.owner=Main.myPlayer;b.active=true;b.wet=true;b.ai[0]=b.ai[1]=0;b.position=new Vector2(320,320);
                clockStarted.SetValue(null,false);Runtime.FastFishingEnabled=false;
                check(Runtime.FastFishingWaitThreshold(b)==660f,"disabled fast fishing retains the native 660-point wait threshold");
                Runtime.FastFishingEnabled=true;check(Runtime.FastFishingWaitThreshold(b)==0f,"enabled fast fishing removes only the wait before the native check");
                var anim=typeof(Player).GetMethod("ApplyItemAnimation",flags);
                anim.Invoke(p,new object[]{p.HeldItem});p.ApplyItemTime(p.HeldItem);
                check(p.itemAnimation==2 && p.itemAnimationMax==2 && p.itemTime==1 && p.itemTimeMax==1,"rod animation retains the native shooting frame and uses the shortest cooldown");
                var sword=new Item();sword.SetDefaults(ItemID.CopperBroadsword);anim.Invoke(p,new object[]{sword});p.ApplyItemTime(sword);
                check(p.itemAnimation==sword.useAnimation && p.itemTime==sword.useTime,"fast fishing does not accelerate sword animations or weapon use timing");
                Runtime.FastFishingEnabled=false;anim.Invoke(p,new object[]{p.HeldItem});p.ApplyItemTime(p.HeldItem);
                check(p.itemAnimation==p.HeldItem.useAnimation && p.itemTime==p.HeldItem.useTime,"turning fast fishing off restores the original rod animation and cooldown");Runtime.FastFishingEnabled=true;
                b.wet=false;check(Runtime.FastFishingFlightUpdates(0,b)==15 && b.extraUpdates==0,"outgoing float gets sixteen native simulation steps without changing stored update settings");
                b.wet=true;check(Runtime.FastFishingFlightUpdates(0,b)==0,"a wet float retains normal update frequency for bite and expiry timers");
                Runtime.FishingEnabled=false;check(Runtime.FastFishingWaitThreshold(b)==0f,"fast fishing can also be used with manual reeling independently of auto fishing");Runtime.FishingEnabled=true;
                b.owner=Main.myPlayer+1;check(Runtime.FastFishingWaitThreshold(b)==660f,"fast fishing never accelerates another player's bobber");b.owner=Main.myPlayer;
                b.wet=false;check(Runtime.FastFishingWaitThreshold(b)==660f,"fast fishing does not bypass entry into liquid");b.wet=true;
                check(Runtime.FastFishingCanCheck(false,b),"fast fishing starts immediately on entry into water without waiting for bobber settling");
                check(!Runtime.ObserveFishingContext(false) && Runtime.ObserveFishingContext(true),"context observation passes the native validity result through unchanged");
                b.shimmerWet=true;check(Runtime.FastFishingWaitThreshold(b)==660f,"fast fishing does not treat shimmer as a fishing pool");b.shimmerWet=false;
                b.ai[1]=-100;b.localAI[1]=ItemID.Bass;check(Runtime.FastFishingWaitThreshold(b)==660f && b.localAI[1]==ItemID.Bass,"a pending catch is never rerolled or overwritten by fast mode");b.ai[1]=0;
                Main.drawingPlayerChat=true;check(Runtime.FastFishingWaitThreshold(b)==660f,"chat pauses acceleration without changing the pending catch");Main.drawingPlayerChat=false;
                check(Runtime.FishingWorkDelay(0)==1 && Runtime.FishingWorkDelay(System.Diagnostics.Stopwatch.Frequency/100)==10 && Runtime.FishingWorkDelay(System.Diagnostics.Stopwatch.Frequency*2)==60,"extra pond checks use measured backoff with bounded retry intervals");
                clockStarted.SetValue(null,true);nextCheck.SetValue(null,oldTick+1);
                check(Runtime.FastFishingWaitThreshold(b)==660f,"multiple local bobbers cannot perform repeated accelerated pond checks in one update");tick.SetValue(null,oldTick+1);
                check(Runtime.FastFishingWaitThreshold(b)==0f,"an inexpensive accelerated check is available on the next update");
                clockStarted.SetValue(null,false);

                // A physically invalid tiny pool exercises the actual patched AI without a graphics device.
                int tx=20,ty=21;Main.tileSolid[TileID.Stone]=true;Main.tile[tx,ty].type=TileID.Stone;Main.tile[tx,ty].active(true);Main.tile[tx,ty].liquid=255;
                b.position=new Vector2(tx*16+1-b.width/2f,ty*16+1-b.height/2f);b.velocity=Vector2.Zero;b.ai[0]=b.ai[1]=0;b.localAI[1]=0;
                Runtime.FastFishingEnabled=false;Main.rand=new UnifiedRandom(123);ai.Invoke(b,null);
                check(b.localAI[1]>0 && b.ai[1]==0,"native bobber AI accumulates its usual wait while fast mode is off");
                Runtime.FastFishingEnabled=true;b.localAI[1]=0;b.velocity=Vector2.Zero;Main.rand=new UnifiedRandom(123);ai.Invoke(b,null);
                check(b.localAI[1]==0 && b.ai[1]==0 && !Main.item.Any(i=>i.active),"actual accelerated AI invokes the original check immediately and still rejects insufficient water without granting items");
                clockStarted.SetValue(null,false);b.localAI[1]=0;b.position.Y-=5;b.velocity=Vector2.Zero;b.numUpdates=10;Main.rand=new UnifiedRandom(123);ai.Invoke(b,null);
                check(b.velocity.Y!=0f && b.localAI[1]==0 && b.ai[1]==0 && b.numUpdates==-1,"actual patched AI attempts fishing in its first wet update and stops the extra flight steps immediately");
                CheckRealPool(check,p,ai,clockStarted);

                var levels=typeof(Projectile).GetMethod("FishingCheck_RollDropLevels",flags);
                var consume=typeof(Player).GetMethod("ItemCheck_CheckFishingBobber_ConsumeBait",flags);
                var pull=typeof(Player).GetMethod("ItemCheck_CheckFishingBobber_PullBobber",flags);
                bool sameLevels=true,sameBait=true,sameLine=true;int breaks=0;
                foreach(int power in new[]{5,50,125,300})for(int seed=1;seed<=64;seed++)
                {
                    p.cratePotion=(seed%2==0);object[] normal={power,false,false,false,false,false,false},fast={power,false,false,false,false,false,false};
                    Runtime.FastFishingEnabled=false;Main.rand=new UnifiedRandom(seed);levels.Invoke(b,normal);int normalNext=Main.rand.Next();
                    Runtime.FastFishingEnabled=true;Main.rand=new UnifiedRandom(seed);levels.Invoke(b,fast);sameLevels&=normal.SequenceEqual(fast) && normalNext==Main.rand.Next();
                }
                for(int seed=1;seed<=128;seed++)
                {
                    b.ai[0]=1;b.ai[1]=-100;b.localAI[1]=ItemID.Bass;b.localAI[2]=ItemID.MasterBait;p.accTackleBox=(seed%2==0);p.inventory[54].SetDefaults(ItemID.MasterBait);p.inventory[54].stack=100;
                    object[] args={b,0};Runtime.FastFishingEnabled=false;Main.rand=new UnifiedRandom(seed);var normalResult=consume.Invoke(p,args);int normalStack=p.inventory[54].stack,normalNext=Main.rand.Next();
                    p.inventory[54].SetDefaults(ItemID.MasterBait);p.inventory[54].stack=100;Runtime.FastFishingEnabled=true;Main.rand=new UnifiedRandom(seed);object[] fastArgs={b,0};var fastResult=consume.Invoke(p,fastArgs);
                    sameBait&=Equals(normalResult,fastResult) && Equals(args[1],fastArgs[1]) && normalStack==p.inventory[54].stack && normalNext==Main.rand.Next();
                    p.accFishingLine=false;b.ai[0]=1;b.ai[1]=-100;Runtime.FastFishingEnabled=false;Main.rand=new UnifiedRandom(seed);pull.Invoke(p,new object[]{b,(int)ItemID.MasterBait});float state=b.ai[0],catchId=b.ai[1];normalNext=Main.rand.Next();if(state==2)breaks++;
                    b.ai[0]=1;b.ai[1]=-100;Runtime.FastFishingEnabled=true;Main.rand=new UnifiedRandom(seed);pull.Invoke(p,new object[]{b,(int)ItemID.MasterBait});sameLine&=state==b.ai[0] && catchId==b.ai[1] && normalNext==Main.rand.Next();
                }
                check(sameLevels,"256 seeded native rarity/crate rolls and RNG continuation are identical with fast mode on/off at the same fishing power");
                check(sameBait,"128 seeded native bait-consumption rolls retain their results and RNG continuation");
                check(sameLine && breaks>0 && breaks<128,"128 seeded native fishing-line rolls retain break chance and caught item state");

                b.active=true;b.ai[0]=1;b.ai[1]=ItemID.Bass;b.localAI[1]=ItemID.Bass;b.frameCounter=0;b.localAI[0]=0;
                Runtime.FinishFastFishingReturn(b);check(b.active,"fast return waits for original return AI to process chum before delivering anything");
                b.position=new Vector2(400,320);b.velocity=Vector2.Zero;b.frameCounter=0;b.localAI[0]=0;Runtime.FastFishingEnabled=true;
                ai.Invoke(b,null);
                int caught=Main.item.Where(i=>i.active && i.type==ItemID.Bass).Sum(i=>i.stack)+p.inventory.Where(i=>i.type==ItemID.Bass).Sum(i=>i.stack);
                check(!b.active && caught==1 && b.frameCounter==1,"actual native return AI processes chum then original Kill delivers exactly one fish without the flight home");
                Runtime.FinishFastFishingReturn(b);check(Main.item.Where(i=>i.active && i.type==ItemID.Bass).Sum(i=>i.stack)+p.inventory.Where(i=>i.type==ItemID.Bass).Sum(i=>i.stack)==1,"a completed fast return cannot deliver the fish twice");
                b.active=true;b.ai[0]=2;b.ai[1]=-100;b.localAI[1]=ItemID.Bass;b.frameCounter=1;b.localAI[0]=1;
                Runtime.FinishFastFishingReturn(b);check(!b.active && p.inventory.Where(i=>i.type==ItemID.Bass).Sum(i=>i.stack)==1,"a broken line or failed reel never creates a fish during accelerated return");
                b.active=true;b.ai[0]=1;b.ai[1]=0;b.localAI[1]=0;b.frameCounter=1;b.localAI[0]=1;Runtime.FastFishingEnabled=false;
                Runtime.FinishFastFishingReturn(b);check(b.active,"disabling fast mode preserves normal return flight");
                Main.projectile=new Projectile[1000];for(int i=0;i<Main.projectile.Length;i++)Main.projectile[i]=new Projectile();
                b.active=true;b.ai[0]=0;b.ai[1]=-100;b.localAI[1]=ItemID.Bass;Main.projectile[0]=b;
                p.chest=-1;typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);p.itemAnimation=p.itemTime=0;
                typeof(Runtime).GetField("fishRod",flags).SetValue(null,p.HeldItem.type);typeof(Runtime).GetField("fishLife",flags).SetValue(null,p.statLife);
                typeof(Runtime).GetField("fishingOrigin",flags).SetValue(null,p.Center);typeof(Runtime).GetField("fishingAim",flags).SetValue(null,b.Center);
                var fishNext=typeof(Runtime).GetField("fishNext",flags);int now=(int)tick.GetValue(null);
                Runtime.FishingEnabled=true;Runtime.FishingActive=true;Runtime.FastFishingEnabled=true;fishNext.SetValue(null,now);
                Runtime.BeforeItemCheck(p);check(p.controlUseItem && (int)fishNext.GetValue(null)==now+1,"automatic fast fishing reels a real bite and removes the helper's extra 45-frame delay");Runtime.AfterItemCheck(p);
                Runtime.FastFishingEnabled=false;fishNext.SetValue(null,now);Runtime.BeforeItemCheck(p);
                check(p.controlUseItem && (int)fishNext.GetValue(null)==now+45,"ordinary automatic fishing retains its previous timing when fast mode is off");Runtime.AfterItemCheck(p);
                Runtime.FastFishingEnabled=true;fishNext.SetValue(null,now);p.itemAnimation=10;Runtime.BeforeItemCheck(p);
                check(!p.controlUseItem && (int)fishNext.GetValue(null)==now,"fast automatic fishing still waits for the native rod animation and item cooldown");p.itemAnimation=0;
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-fast-fishing.ini");Runtime.FastFishingEnabled=true;Runtime.Save();Runtime.FastFishingEnabled=false;Runtime.Load();
                check(Runtime.FastFishingEnabled,"fast fishing setting persists independently of automatic fishing");
            }
            finally
            {
                Runtime.ConfigOverride=oldConfig;Runtime.FastFishingEnabled=oldFast;Runtime.FishingEnabled=oldAuto;Runtime.FishingActive=oldFishingActive;
                Main.player[Main.myPlayer]=oldPlayer;Main.tile=oldTiles;Main.item=oldItems;Main.projectile=oldProjectiles;Main.rand=oldRandom;Main.maxTilesX=oldX;Main.maxTilesY=oldY;Main.tileSolid[TileID.Stone]=oldSolid;
                Main.gameMenu=oldMenu;Main.netMode=oldMode;Main.ingameOptionsWindow=oldOptions;Main.playerInventory=oldInventory;Terraria.GameInput.PlayerInput.WritingText=oldWriting;
                Main.drawingPlayerChat=Main.editSign=Main.editChest=false;tick.SetValue(null,oldTick);clockStarted.SetValue(null,false);
            }
            return results.ToArray();
        }
    }
}
