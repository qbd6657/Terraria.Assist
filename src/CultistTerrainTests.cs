using System;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class MoonLordTests
    {
        private static void CheckCultistRitualLedge(Action<bool,string> check)
        {
            var oldTiles=Main.tile;var oldNpcs=Main.npc;var oldShots=Main.projectile;
            var oldPlayer=Main.LocalPlayer;var oldWorld=Main.ActiveWorldFileData;
            bool oldMoon=Runtime.MoonLordAssistEnabled,oldCultist=Runtime.CultistAssistEnabled;
            bool oldPaused=Main.gamePaused;
            var tickField=typeof(Runtime).GetField("ticks",BindingFlags.NonPublic|BindingFlags.Static);
            var targetField=typeof(Runtime).GetField("cultistAttackTarget",BindingFlags.NonPublic|BindingFlags.Static);
            var planner=(MoonLordMovement)typeof(Runtime).GetField("cultistMovement",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
            int oldTick=(int)tickField.GetValue(null);
            const float mirror=3840f;
            try
            {
                foreach(int side in new[]{1,-1})
                {
                    Func<float,float> xAt=x=>side>0?x:mirror-x;
                    Main.tile=new Tile[240,240];
                    for(int x=0;x<240;x++)for(int y=0;y<240;y++)Main.tile[x,y]=new Tile();
                    Action<int,int,int> place=(x,y,type)=>
                    {
                        Tile tile=Main.tile[side>0?x:239-x,y];
                        tile.active(true);tile.type=(ushort)type;
                    };
                    for(int x=112;x<=117;x++)for(int y=97;y<=116;y++)place(x,y,TileID.LivingWood);
                    for(int x=109;x<=114;x++)for(int y=107;y<=119;y++)place(x,y,TileID.LivingWood);
                    for(int x=125;x<=144;x++)for(int y=115;y<=164;y++)place(x,y,TileID.LivingWood);
                    for(int x=55;x<=124;x++)place(x,128,TileID.Platforms);
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(n=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(n=>new Projectile { whoAmI=n }).ToArray();
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };

                    var p=new Player { whoAmI=Main.myPlayer,active=true,chest=-1,maxRunSpeed=6f,accRunSpeed=6f,
                        runAcceleration=0.25f,runSlowdown=0.25f,maxFallSpeed=10f,gravity=0.4f,releaseJump=true,
                        statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                    p.Bottom=new Vector2(xAt(1828f),97*16f);
                    p.inventory[0].SetDefaults(ItemID.TerraBlade);
                    var wings=new Item();wings.SetDefaults(ItemID.SteampunkWings);p.wingsLogic=wings.wingSlot;
                    var stats=p.GetWingStats(p.wingsLogic);p.wingTime=p.wingTimeMax=stats.FlyTime;
                    Main.player[Main.myPlayer]=p;
                    Vector2 circleCenter=new Vector2(xAt(1960f),1845f);
                    var boss=new NPC();boss.SetDefaults(NPCID.CultistBoss);boss.whoAmI=1;boss.active=true;
                    boss.localAI[0]=1f;boss.ai[0]=5f;boss.ai[1]=145f;boss.Center=circleCenter+new Vector2(0f,180f);
                    Main.npc[1]=boss;
                    for(int n=0;n<2;n++)
                    {
                        var clone=new NPC();clone.SetDefaults(NPCID.CultistBossClone);clone.whoAmI=2+n;
                        clone.active=true;clone.ai[3]=1f;clone.Center=circleCenter+new Vector2(n==0?-156f:156f,-90f);
                        Main.npc[2+n]=clone;
                    }
                    Runtime.MoonLordAssistEnabled=false;Runtime.CultistAssistEnabled=true;
                    Main.gamePaused=false;
                    // Start just inside Solar Eruption range on a long platform. Continuing
                    // away has room to run but would immediately lose the next shot.
                    Vector2 ledge=p.Bottom,ritual=boss.Center;
                    p.Bottom=new Vector2(xAt(1440f),128f*16f);p.inventory[0].SetDefaults(ItemID.SolarEruption);
                    boss.ai[0]=2f;boss.ai[1]=0f;boss.Center=p.Center+new Vector2(side*455f,-16f);
                    tickField.SetValue(null,oldTick+1);
                    Runtime.BeforeMoonLordMovement(p);Runtime.BeforeItemCheck(p);
                    check((planner.LastGoal.X-p.Center.X)*side>60f && p.controlUseItem,
                        "Cultist turns within the current weapon's reach and keeps attacking on an open platform (side "+side+")");
                    Runtime.AfterItemCheck(p);
                    p.Bottom=ledge;p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                    p.inventory[0].SetDefaults(ItemID.TerraBlade);boss.Center=ritual;boss.ai[0]=5f;boss.ai[1]=145f;
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Vector2 aim;
                    check(!CultistTerraBlade.TryAim(p,boss,out aim),"ritual tower start has no safe angle on the real cultist");
                    int firstRoute=-1,firstShot=-1,reversals=0,previous=0;
                    float nearest=Single.PositiveInfinity;
                    Vector2 start=p.Center;
                    var trace=new System.Collections.Generic.List<string>();
                    for(int t=0;t<213;t++)
                    {
                        tickField.SetValue(null,oldTick+2+t);
                        boss.ai[1]=145+t;
                        p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        p.itemAnimation=p.itemTime=0;
                        bool grounded=MoonLordMovement.IsGrounded(p);
                        p.accRunSpeed=grounded?6f:Math.Max(6f,stats.AccRunSpeedOverride);
                        p.runAcceleration=0.25f*(grounded?1f:stats.AccRunAccelerationMult);
                        Runtime.BeforeMoonLordMovement(p);
                        var move=new MoonLordMovement.Move
                        {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown};
                        if(planner.CultistRitualPath && firstRoute<0)firstRoute=t;
                        if(move.Direction!=0)
                        {
                            if(previous!=0 && previous!=move.Direction)reversals++;
                            previous=move.Direction;
                        }
                        StepNativeCultistPilot(p,move);
                        if(t%8==0)trace.Add(t+" p="+p.Center+" v="+p.velocity+" goal="+planner.LastGoal+
                            " risk="+planner.LastProjectedRisk+" path="+planner.CultistRitualPath+" move="+move.Direction+","+move.Jump);
                        nearest=Math.Min(nearest,Vector2.Distance(p.Center,circleCenter));
                        Runtime.BeforeItemCheck(p);
                        if(p.controlUseItem && targetField.GetValue(null)==boss && p.Center.Y>start.Y+210f)firstShot=t;
                        Runtime.AfterItemCheck(p);
                        if(firstShot>=0)break;
                    }
                    System.IO.File.WriteAllLines(AssistTests.FixturePath("ritual-ledge-"+side+".txt"),trace);
                    check(firstRoute>=0 && firstRoute<24 && firstShot>=0 && firstShot<175 &&
                        (p.Center.X-start.X)*side<-80f && nearest>=300f && reversals<10,
                        "ritual follows the exterior of a blocked tower to an actual shot on the real cultist (side "+side+
                        ", route "+firstRoute+", shot "+firstShot+", nearest "+nearest+", reversals "+reversals+", position "+p.Center+")");
                }
            }
            finally
            {
                Main.tile=oldTiles;Main.npc=oldNpcs;Main.projectile=oldShots;Main.player[Main.myPlayer]=oldPlayer;
                Main.ActiveWorldFileData=oldWorld;Main.gamePaused=oldPaused;
                Runtime.MoonLordAssistEnabled=oldMoon;Runtime.CultistAssistEnabled=oldCultist;tickField.SetValue(null,oldTick);
            }
        }

        private static void CheckCultistTerrain(Action<bool,string> check)
        {
            var oldTiles=Main.tile;
            var oldNpcs=Main.npc;
            var oldShots=Main.projectile;
            var oldPlayer=Main.LocalPlayer;
            var oldWorld=Main.ActiveWorldFileData;
            var oldRandom=Main.rand;
            bool oldMoon=Runtime.MoonLordAssistEnabled,oldCultist=Runtime.CultistAssistEnabled;
            bool oldPaused=Main.gamePaused;
            var tickField=typeof(Runtime).GetField("ticks",BindingFlags.NonPublic|BindingFlags.Static);
            int oldTick=(int)tickField.GetValue(null);
            try
            {
                foreach(int side in new[]{-1,1})
                foreach(int wing in new[]{ItemID.SteampunkWings,ItemID.WingsSolar})
                {
                    Main.tile=new Tile[240,240];
                    for(int x=0;x<240;x++)
                    for(int y=0;y<240;y++)Main.tile[x,y]=new Tile();
                    // The supplied arena: a long open platform ends in a solid
                    // staircase. Mirror it to ensure this is geometry, not 'left'.
                    for(int x=30;x<=115;x++)
                    for(int y=116;y<=144;y+=14)
                    {
                        int column=side>0?x:150-x;
                        Main.tile[column,y].active(true);
                        Main.tile[column,y].type=TileID.Platforms;
                    }
                    for(int x=105;x<=130;x++)
                    for(int y=144-(x-105);y<174;y++)
                    {
                        int column=side>0?x:150-x;
                        Main.tile[column,y].active(true);
                        Main.tile[column,y].type=TileID.LivingWood;
                    }
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    Main.rand=new Terraria.Utilities.UnifiedRandom(429+side);
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    var player=new Player { whoAmI=Main.myPlayer,active=true,chest=-1,maxRunSpeed=6f,accRunSpeed=6f,
                        runAcceleration=0.35f,runSlowdown=0.3f,maxFallSpeed=10f,gravity=0.4f,releaseJump=true,
                        statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(player,-1,null);
                    var wings=new Item();wings.SetDefaults(wing);
                    player.wingsLogic=wings.wingSlot;
                    var stats=player.GetWingStats(player.wingsLogic);
                    player.wingTime=player.wingTimeMax=stats.FlyTime;
                    player.inventory[0].SetDefaults(ItemID.TerraBlade);
                    player.Bottom=new Vector2((side>0?98:52)*16f,144*16f);
                    Main.player[Main.myPlayer]=player;
                    var terrain=new CultistTerrain(player);
                    int direction=side;
                    Vector2 goal=terrain.Goal(player,ref direction,true);
                    check(terrain.HasLane && direction==-side && (goal.X-player.Center.X)*side<0,
                        "Cultist selects the open platform and reverses before the "+(side>0?"right":"left")+" staircase (wing "+wing+")");

                    var boss=new NPC();boss.SetDefaults(NPCID.CultistBoss);
                    boss.whoAmI=1;boss.active=true;boss.localAI[0]=1;
                    boss.life=boss.lifeMax=10000;boss.target=player.whoAmI;
                    boss.Center=player.Center+new Vector2(side*580,-230);
                    boss.ai[0]=4f;boss.ai[1]=30f;Main.npc[1]=boss;
                    Runtime.MoonLordAssistEnabled=false;Runtime.CultistAssistEnabled=true;
                    Main.gamePaused=false;
                    tickField.SetValue(null,oldTick+1);
                    Runtime.BeforeMoonLordMovement(player);
                    check(side>0?player.controlLeft:player.controlRight,
                        "Cultist retreats to favorable terrain even when the boss is beyond the staircase (wing "+wing+")");

                    int hits=0,blocked=0;
                    float startX=player.Center.X;
                    for(int tick=0;tick<300;tick++)
                    {
                        Main.gamePaused=false;
                        tickField.SetValue(null,oldTick+tick+2);
                        player.controlLeft=player.controlRight=player.controlJump=player.controlDown=false;
                        bool floor=MoonLordMovement.IsGrounded(player);
                        player.accRunSpeed=floor?6f:Math.Max(6f,stats.AccRunSpeedOverride);
                        player.runAcceleration=0.35f*(floor?1f:stats.AccRunAccelerationMult);
                        // The emitter has warning time and repeatedly fires toward
                        // the pilot; native AI controls the lightning and its trail.
                        if(tick==0 || tick==85 || tick==170)
                        {
                            var arc=Main.projectile[tick/85];arc.SetDefaults(466);
                            arc.whoAmI=tick/85;arc.active=true;arc.damage=60;
                            arc.Center=player.Center+new Vector2(-side*120f,-440f);
                            Vector2 aim=player.Center-arc.Center;
                            arc.ai[0]=(float)Math.Atan2(aim.Y,aim.X);arc.ai[1]=31+tick;
                            arc.velocity=Vector2.Normalize(aim)*7f;
                        }
                        Runtime.BeforeMoonLordMovement(player);
                        var move=new MoonLordMovement.Move { Direction=player.controlLeft?-1:player.controlRight?1:0,
                            Jump=player.controlJump,Drop=player.controlDown };
                        // Real native horizontal, jump and wing methods, independent
                        // of the planner's forecast and the older StepPilot fixture.
                        StepNativeCultistPilot(player,move);
                        if(move.Direction!=0 && Math.Abs(player.velocity.X)<0.01f)blocked++;
                        Main.gamePaused=true;
                        foreach(Projectile shot in Main.projectile)
                        {
                            if(!shot.active)continue;
                            for(int sub=0;sub<=shot.extraUpdates && shot.active;sub++)
                            {
                                shot.AI();if(!shot.active)break;
                                Vector2 allowed=Collision.TileCollision(shot.position,shot.velocity,shot.width,shot.height,true,true);
                                shot.position+=allowed;
                                if(Vector2.DistanceSquared(allowed,shot.velocity)>0.01f)
                                { shot.position+=shot.velocity;shot.velocity=Vector2.Zero; }
                                if(shot.frameCounter==0 || shot.oldPos[0]==Vector2.Zero)
                                {
                                    for(int p=shot.oldPos.Length-1;p>0;p--)shot.oldPos[p]=shot.oldPos[p-1];
                                    shot.oldPos[0]=shot.position;
                                }
                                if(shot.Colliding(shot.Hitbox,player.Hitbox))hits++;
                                if(--shot.timeLeft<=0)shot.active=false;
                            }
                        }
                    }
                    check(hits==0 && blocked<8 && (player.Center.X-startX)*side< -80f,
                        "native movement retreats from stairs under repeated lightning without contacts or foot trapping (side "+side+
                        ", wing "+wing+", hits "+hits+", blocked "+blocked+", displacement "+(player.Center.X-startX)+")");
                }

                // A stopped arc dies when the trail collapses, not at timeLeft.
                var pilot=Main.LocalPlayer;
                Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile()).ToArray();
                var stopped=Main.projectile[0];stopped.SetDefaults(466);
                stopped.active=true;stopped.damage=60;stopped.Center=pilot.Center;
                stopped.velocity=Vector2.Zero;stopped.frameCounter=7;
                for(int p=0;p<stopped.oldPos.Length;p++)stopped.oldPos[p]=stopped.position;
                var planner=new MoonLordMovement();planner.ObserveCultist(pilot,Main.npc[1]);
                var traces=(Array)typeof(MoonLordMovement).GetField("cultistArcs",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(planner);
                object trace=traces.GetValue(0);
                var counts=(int[])trace.GetType().GetField("Count").GetValue(trace);
                stopped.AI();
                check(!stopped.active && counts[1]==0 && counts[20]==0,
                    "collapsed lightning trails expire on the same native tick instead of blocking escape for their remaining lifetime");
            }
            finally
            {
                Main.tile=oldTiles;Main.npc=oldNpcs;Main.projectile=oldShots;Main.player[Main.myPlayer]=oldPlayer;
                Main.ActiveWorldFileData=oldWorld;Main.rand=oldRandom;Main.gamePaused=oldPaused;
                Runtime.MoonLordAssistEnabled=oldMoon;Runtime.CultistAssistEnabled=oldCultist;tickField.SetValue(null,oldTick);
            }
        }

        private static void StepNativeCultistPilot(Player player,MoonLordMovement.Move move)
        {
            player.controlLeft=move.Direction<0;player.controlRight=move.Direction>0;
            player.controlJump=move.Jump;player.controlDown=move.Drop;
            player.HorizontalMovement();
            player.JumpMovement();
            if(player.velocity.Y==0f && player.releaseJump)player.wingTime=player.wingTimeMax;
            if(player.controlJump && player.wingTime>0f && player.jump==0 && player.velocity.Y!=0f)
                player.WingMovement();
            else player.velocity.Y=Math.Min(player.maxFallSpeed,player.velocity.Y+player.gravity);
            Vector2 allowed=Collision.TileCollision(player.position,player.velocity,player.width,player.height,move.Drop);
            if(player.velocity.Y<0f && allowed.Y!=player.velocity.Y)player.jump=0;
            player.position+=allowed;player.velocity=allowed;
            player.releaseJump=!player.controlJump;
        }
    }
}
