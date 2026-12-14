using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class MoonLordTests
    {
        private static void CheckPlanteraProjectileDodge(Action<bool,string> check,Player p,NPC boss)
        {
            boss.damage=0;
            boss.Center=new Vector2(1260,1420);
            var room=new Rectangle(1224,1270,970,650);
            var width=new Vector2(p.width,p.height);
            var biome=new PlanteraJungle(new Vector2(1640,1640));
            foreach(int type in new[]{ProjectileID.SeedPlantera,ProjectileID.PoisonSeedPlantera,ProjectileID.ThornBall})
            {
                p.Center=new Vector2(1640,1690);
                p.velocity=new Vector2(2f,0f);p.wingTime=p.wingTimeMax;p.releaseJump=true;p.jump=0;
                var shot=Main.projectile[5];shot.SetDefaults(type);shot.active=true;shot.damage=60;
                bool thorn=type==ProjectileID.ThornBall;
                shot.Center=p.Center+(thorn?new Vector2(-28f,-172f):new Vector2(212f,-30f));
                shot.velocity=thorn?new Vector2(1.5f,7f):new Vector2(-10f,2f);
                if(thorn)shot.ai[0]=15f;
                var pilot=new MoonLordMovement();
                var move=default(MoonLordMovement.Move);
                int contacts=0;
                for(int frame=0;frame<36;frame++)
                {
                    move=pilot.PlanPlantera(p,boss,new Vector2(1840,1650),room,biome,move);
                    Vector2 previous=p.Center,origin=shot.Center;
                    StepNativeCultistPilot(p,move);
                    if(thorn)shot.velocity.Y+=0.2f;
                    shot.Center+=shot.velocity;
                    if(MoonLordMovement.SweptHit(origin-previous,shot.Center-p.Center,(shot.Size+width)*0.5f))contacts++;
                    if(shot.Center.Y+shot.height*0.5f>1920f)
                    {
                        shot.Center=new Vector2(shot.Center.X,1920f-shot.height*0.5f);
                        shot.velocity.Y*=-0.9f;
                    }
                }
                shot.active=false;
                check(contacts==0,"Plantera pilot avoids incoming projectile "+type+" in a natural cave ("+contacts+" contacts)");
            }
        }

        private static void CheckPlantera(Action<bool,string> check)
        {
            var tiles=Main.tile;var npcs=Main.npc;var shots=Main.projectile;var pBefore=Main.LocalPlayer;
            var world=Main.ActiveWorldFileData;
            int width=Main.maxTilesX,height=Main.maxTilesY,mode=Main.netMode;
            double surface=Main.worldSurface;
            bool oldSolid=Main.tileSolid[60],paused=Main.gamePaused;
            bool oldPlantera=Runtime.PlanteraAssistEnabled,oldMoon=Runtime.MoonLordAssistEnabled;
            bool oldCultist=Runtime.CultistAssistEnabled,oldPillar=Runtime.PillarAssistEnabled;
            var tickField=typeof(Runtime).GetField("ticks",BindingFlags.NonPublic|BindingFlags.Static);
            var routeField=typeof(Runtime).GetField("planteraApproach",BindingFlags.NonPublic|BindingFlags.Static);
            var logField=typeof(Runtime).GetField("planteraMovement",BindingFlags.NonPublic|BindingFlags.Static);
            int before=(int)tickField.GetValue(null),tick=before+4000;
            try
            {
                Runtime.PlanteraAssistEnabled=true;
                Runtime.MoonLordAssistEnabled=Runtime.CultistAssistEnabled=Runtime.PillarAssistEnabled=false;
                Main.gamePaused=false;Main.netMode=0;
                Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                Main.maxTilesX=216;Main.maxTilesY=410;Main.worldSurface=52f;
                Main.tileSolid[60]=true;
                Main.tile=new Tile[Main.maxTilesX,Main.maxTilesY];
                for(int x=0;x<Main.maxTilesX;x++)
                for(int y=0;y<Main.maxTilesY;y++)
                {
                    Tile tile=new Tile { type=60 };
                    bool cave=x>=76 && x<=137 && y>=78 && y<120;
                    bool corridor=x>=54 && x<76 && y>=112 && y<120;
                    bool sealedCave=x>=13 && x<=49 && y>=78 && y<120;
                    tile.active(!(cave || corridor || sealedCave));
                    Main.tile[x,y]=tile;
                }
                Main.npc=new NPC[Main.maxNPCs+1];Main.projectile=new Projectile[1000];
                for(int i=0;i<Main.npc.Length;i++)Main.npc[i]=new NPC();
                for(int i=0;i<Main.projectile.Length;i++)Main.projectile[i]=new Projectile { whoAmI=i };

                var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                    maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                p.Bottom=new Vector2(62*16+8,120*16);
                p.inventory[0].SetDefaults(ItemID.Megashark);
                p.inventory[54].SetDefaults(ItemID.ChlorophyteBullet);p.inventory[54].stack=500;
                p.ZoneJungle=true;
                var wings=new Item();wings.SetDefaults(ItemID.FairyWings);
                p.wingsLogic=wings.wingSlot;
                var stats=p.GetWingStats(p.wingsLogic);p.wingTime=p.wingTimeMax=stats.FlyTime;
                Main.player[Main.myPlayer]=p;
                var boss=Main.npc[1];
                boss.SetDefaults(NPCID.Plantera);boss.active=true;boss.whoAmI=1;boss.Center=p.Center-new Vector2(98f,22f);
                Vector2 aim;
                check(PlanteraLoadout.TryAim(p,boss,out aim) && aim==boss.Center && p.inventory[54].stack==500,
                    "Plantera Megashark uses native Chlorophyte ammunition without consuming it during aim");
                foreach(int weapon in new[]{ItemID.Uzi,ItemID.ChlorophyteShotbow})
                {
                    p.inventory[0].SetDefaults(weapon);
                    p.inventory[54].SetDefaults(weapon==ItemID.Uzi?ItemID.MusketBall:ItemID.WoodenArrow);
                    p.inventory[54].stack=500;
                    boss.velocity=new Vector2(0f,-2f);
                    check(PlanteraLoadout.TryAim(p,boss,out aim) && aim.Y<boss.Center.Y && p.inventory[54].stack==500,
                        "Plantera leads a moving target with native ammo for weapon "+weapon);
                }
                p.inventory[0].SetDefaults(ItemID.Megashark);
                p.inventory[54].SetDefaults(ItemID.ChlorophyteBullet);p.inventory[54].stack=500;
                boss.velocity=Vector2.Zero;

                Vector2[] direct;
                var arena=PlanteraArena.Find(p,boss,new PlanteraJungle(p.Center),null,out direct);
                check(arena!=null && direct!=null && !arena.Contains(p.Center) &&
                    direct[direct.Length-1].X>76f*16f,
                    "Plantera finds the connected natural cave from the tunnel and skips the sealed chamber");
                int firstTravel=-1,firstCave=-1,attacks=0,air=0;
                float minY=p.Center.Y,minX=Single.PositiveInfinity,maxX=0f,highRight=0f;
                int bodyContacts=0;
                var trace=new System.Collections.Generic.List<string>();
                var pilot=(MoonLordMovement)logField.GetValue(null);
                p.dashDelay=0;
                for(int frame=0;frame<610;frame++)
                {
                    if(frame==255)
                    {
                        boss.life=boss.lifeMax/2-1;
                        var tentacle=Main.npc[2];
                        tentacle.SetDefaults(264);tentacle.whoAmI=2;tentacle.active=true;
                        tentacle.Center=p.Center+new Vector2(-100f,-18f);
                    }
                    if(frame==270)Main.npc[2].active=false;
                    tickField.SetValue(null,++tick);
                    p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                    p.itemAnimation=p.itemTime=0;
                    bool grounded=MoonLordMovement.IsGrounded(p);
                    p.accRunSpeed=grounded?6f:Math.Max(6f,stats.AccRunSpeedOverride);
                    p.runAcceleration=0.12f*(grounded?1f:stats.AccRunAccelerationMult);
                    Runtime.BeforeMoonLordMovement(p);
                    if(firstTravel<0 && routeField.GetValue(null)!=null && p.controlRight)firstTravel=frame;
                    StepNativeCultistPilot(p,new MoonLordMovement.Move
                    {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown});
                    if(frame%10==0)trace.Add(frame+" p="+p.Center+" v="+p.velocity+" boss="+boss.Center+
                        " goal="+pilot.LastGoal+" risk="+pilot.LastProjectedRisk+" wing="+p.wingTime);
                    if(p.Center.X>77f*16f)
                    {
                        if(firstCave<0)firstCave=frame;
                        minY=Math.Min(minY,p.Center.Y);minX=Math.Min(minX,p.Center.X);maxX=Math.Max(maxX,p.Center.X);
                        if(!MoonLordMovement.IsGrounded(p))air++;
                        if(p.Center.Y<1580f)highRight=Math.Max(highRight,p.Center.X);
                    }
                    if(frame>45)
                    {
                        Vector2 delta=p.Center-boss.Center;
                        if(delta.LengthSquared()>120f*120f)
                            boss.velocity=Vector2.Lerp(boss.velocity,Vector2.Normalize(delta)*(frame<255?2.5f:4.5f),0.06f);
                        boss.Center+=boss.velocity;
                        if(p.Hitbox.Intersects(boss.Hitbox))bodyContacts++;
                    }
                    Runtime.BeforeItemCheck(p);
                    if(p.controlUseItem)attacks++;
                    Runtime.AfterItemCheck(p);
                }
                System.IO.File.WriteAllLines(AssistTests.FixturePath("plantera-cave.txt"),trace);
                check(firstTravel>=0 && firstTravel<25 && firstCave>=0 && firstCave<180,
                    "Plantera native movement leads the fight through a tunnel into the natural cave (start "+firstTravel+", cave "+firstCave+")");
                check(air>55 && minY<1580f && highRight>1680f && maxX-minX>435f && attacks>150 && bodyContacts==0,
                    "Plantera flies across the natural cave and keeps firing across both phases (air "+air+
                    ", highest "+minY+", upper path x "+highRight+", spread "+(maxX-minX)+
                    ", attacks "+attacks+", body contacts "+bodyContacts+")");
                CheckPlanteraProjectileDodge(check,p,boss);

                // Close the route into the large cave. The corridor is too low for a
                // circuit and too short for a scouting route, but offers room to kite.
                for(int y=112;y<120;y++)Main.tile[75,y].active(true);
                Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                p.Bottom=new Vector2(62*16+8,120*16);p.velocity=Vector2.Zero;p.jump=0;
                p.wingTime=p.wingTimeMax;p.releaseJump=true;
                boss.Center=p.Center-new Vector2(98f,0f);boss.velocity=Vector2.Zero;boss.damage=60;
                float startX=p.Center.X;
                int tunnelShots=0;
                for(int frame=0;frame<42;frame++)
                {
                    tickField.SetValue(null,++tick);
                    p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                    p.itemAnimation=p.itemTime=0;
                    Runtime.BeforeMoonLordMovement(p);
                    StepNativeCultistPilot(p,new MoonLordMovement.Move
                    {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown});
                    Runtime.BeforeItemCheck(p);
                    if(p.controlUseItem)tunnelShots++;
                    Runtime.AfterItemCheck(p);
                }
                check(p.Center.X>startX+72f && tunnelShots>28 && routeField.GetValue(null)==null,
                    "Plantera kites and keeps firing in a low dead-end without an arena (travel "+
                    (p.Center.X-startX)+", attack inputs "+tunnelShots+"/42)");

                tickField.SetValue(null,++tick);
                p.controlLeft=true;p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                Runtime.BeforeMoonLordMovement(p);
                check(p.controlLeft && !p.controlRight && !p.controlJump,"Plantera yields immediately to manual direction");
                tickField.SetValue(null,++tick);p.ZoneJungle=false;
                p.controlLeft=p.controlRight=p.controlJump=p.controlDown=false;
                Runtime.BeforeMoonLordMovement(p);
                check(!p.controlLeft && !p.controlRight && !p.controlJump && !p.controlDown,
                    "Plantera does not move the player outside the underground jungle");
                tickField.SetValue(null,++tick);p.ZoneJungle=true;Main.netMode=1;
                Runtime.BeforeMoonLordMovement(p);Runtime.BeforeItemCheck(p);
                check(!p.controlLeft && !p.controlRight && !p.controlJump && !p.controlUseItem,
                    "Plantera automation is inactive in multiplayer");
                Runtime.AfterItemCheck(p);
                Main.netMode=0;
                Runtime.Save();Runtime.PlanteraAssistEnabled=false;Runtime.Load();
                check(Runtime.PlanteraAssistEnabled,"Plantera has an independent saved toggle");
            }
            finally
            {
                Main.tile=tiles;Main.npc=npcs;Main.projectile=shots;Main.player[Main.myPlayer]=pBefore;Main.ActiveWorldFileData=world;
                Main.maxTilesX=width;Main.maxTilesY=height;Main.netMode=mode;Main.worldSurface=surface;
                Main.tileSolid[60]=oldSolid;Main.gamePaused=paused;tickField.SetValue(null,before);
                Runtime.PlanteraAssistEnabled=oldPlantera;Runtime.MoonLordAssistEnabled=oldMoon;Runtime.CultistAssistEnabled=oldCultist;
                Runtime.PillarAssistEnabled=oldPillar;
            }
        }
    }
}

