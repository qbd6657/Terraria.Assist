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
        private static void CheckShieldSearch(Action<bool,string> check,FieldInfo tickField,FieldInfo targetField,int kind,ref int tick)
        {
            Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
            Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
            Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
            Main.gamePaused=false;
            var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
            typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
            p.inventory[0].SetDefaults(ItemID.TerraBlade);
            p.Bottom=new Vector2(1080,1600);
            Main.player[Main.myPlayer]=p;
            var pillar=new NPC();pillar.SetDefaults(kind);pillar.active=true;pillar.whoAmI=1;pillar.dontTakeDamage=true;
            pillar.Center=new Vector2(1680,1450);Main.npc[1]=pillar;
            string name=kind==517?"Solar":kind==422?"Vortex":kind==507?"Nebula":"Stardust";
            NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=15;
            var searching=typeof(Runtime).GetField("pillarSearching",BindingFlags.NonPublic|BindingFlags.Static);
            var route=(CombatPosition)typeof(Runtime).GetField("pillarSearchRoute",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
            float start=p.Center.X;
            int firstSearch=-1,firstAttack=-1;
            NPC defender=null;
            bool cancelledForNewTarget=false;
            for(int frame=0;frame<730;frame++)
            {
                if(frame==220)NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=14;
                if(defender==null && p.Center.X-start>=235f)
                {
                    defender=new NPC();defender.SetDefaults(kind==517?418:kind==422?425:kind==507?423:405);defender.active=true;defender.whoAmI=20;
                    defender.damage=0;defender.Center=p.Center+new Vector2(98f,0f);Main.npc[20]=defender;
                }
                tickField.SetValue(null,++tick);
                p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                p.itemAnimation=p.itemTime=0;
                Runtime.BeforeMoonLordMovement(p);
                if((bool)searching.GetValue(null) && firstSearch<0)firstSearch=frame;
                if(defender!=null && !(bool)searching.GetValue(null))cancelledForNewTarget=true;
                StepNativeCultistPilot(p,new MoonLordMovement.Move
                {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown});
                Runtime.BeforeItemCheck(p);
                if(defender!=null && p.controlUseItem && targetField.GetValue(null)==defender)firstAttack=frame;
                Runtime.AfterItemCheck(p);
                if(firstAttack>=0)break;
            }
            check(firstSearch>=520 && firstSearch<550 && p.Center.X-start>235f,
                name+" shield stall switches to another nearby ground lane after progress stops (start "+firstSearch+
                ", travel "+(p.Center.X-start).ToString("F0")+")");
            check(firstAttack>=0 && cancelledForNewTarget && !route.Active,
                name+" shield search yields to and attacks a newly reachable defender (attack "+firstAttack+")");

            // A second lull starts a fresh search, then direct input cancels the route.
            defender.active=false;
            bool searchedAgain=false;
            for(int frame=0;frame<170;frame++)
            {
                tickField.SetValue(null,++tick);p.controlLeft=p.controlRight=p.controlJump=p.controlDown=false;
                Runtime.BeforeMoonLordMovement(p);
                if((bool)searching.GetValue(null)){searchedAgain=true;break;}
            }
            tickField.SetValue(null,++tick);p.controlLeft=true;p.controlRight=p.controlJump=p.controlDown=false;
            Runtime.BeforeMoonLordMovement(p);
            check(searchedAgain && p.controlLeft && !p.controlRight && !route.Active,
                name+" shield search releases movement immediately to manual input");
        }

        private static void CheckNebulaCleanupFlight(Action<bool,string> check,FieldInfo tickField,FieldInfo targetField,ref int tick)
        {
            foreach(int separation in new[]{500,1240})
            {
                Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                    maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                p.inventory[0].SetDefaults(ItemID.TerraBlade);
                p.Bottom=new Vector2(1000,1600);
                Main.player[Main.myPlayer]=p;
                var wings=new Item();wings.SetDefaults(ItemID.SteampunkWings);
                p.wingsLogic=wings.wingSlot;
                var stats=p.GetWingStats(p.wingsLogic);
                p.wingTime=p.wingTimeMax=stats.FlyTime;
                var pillar=new NPC();pillar.SetDefaults(NPCID.LunarTowerNebula);pillar.active=true;pillar.whoAmI=1;
                pillar.Center=new Vector2(1210,1440);Main.npc[1]=pillar;NPC.ShieldStrengthTowerNebula=0;
                var flier=new NPC();flier.SetDefaults(NPCID.NebulaBrain);flier.active=true;flier.whoAmI=20;
                flier.damage=0;flier.Center=p.Center+new Vector2(separation,-240);
                if(separation==500)flier.velocity=new Vector2(1.2f,-0.25f);
                Main.npc[20]=flier;
                tickField.SetValue(null,++tick);Main.gamePaused=false;p.controlLeft=true;Runtime.BeforeMoonLordMovement(p);
                pillar.ai[2]=1f;pillar.dontTakeDamage=true;
                int firstAdvance=-1, firstBlade=-1;
                for(int frame=0;frame<(separation==500?120:265);frame++)
                {
                    tickField.SetValue(null,++tick);
                    p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                    p.itemAnimation=p.itemTime=0;
                    bool grounded=MoonLordMovement.IsGrounded(p);
                    p.accRunSpeed=grounded?6f:Math.Max(6f,stats.AccRunSpeedOverride);
                    p.runAcceleration=0.12f*(grounded?1f:stats.AccRunAccelerationMult);
                    Runtime.BeforeMoonLordMovement(p);
                    if(firstAdvance<0 && p.controlRight)firstAdvance=frame;
                    StepNativeCultistPilot(p,new MoonLordMovement.Move
                    {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown});
                    flier.Center+=flier.velocity;
                    Runtime.BeforeItemCheck(p);
                    if(p.controlUseItem && targetField.GetValue(null)==flier &&
                        PillarRules.CloseStrike(p,flier,p.MountedCenter))firstBlade=frame;
                    Runtime.AfterItemCheck(p);
                    if(firstBlade>=0)break;
                }
                check(firstAdvance>=0 && firstAdvance<20 && firstBlade>=0,
                    "Nebula cleanup pursues the lone flier into blade range from "+separation+
                    " pixels (first advance "+firstAdvance+", blade "+firstBlade+", player "+p.Center+")");
            }
        }

        private static void CheckPillarPhases(Action<bool,string> check,int oldTick)
        {
            var tiles=Main.tile;var playerBefore=Main.LocalPlayer;var npcs=Main.npc;var shots=Main.projectile;var world=Main.ActiveWorldFileData;
            bool solid=Main.tileSolid[TileID.WoodBlock],paused=Main.gamePaused;
            bool oldMoon=Runtime.MoonLordAssistEnabled,oldCultist=Runtime.CultistAssistEnabled,oldPillar=Runtime.PillarAssistEnabled;
            var tickField=typeof(Runtime).GetField("ticks",BindingFlags.NonPublic|BindingFlags.Static);
            var targetField=typeof(Runtime).GetField("pillarTarget",BindingFlags.NonPublic|BindingFlags.Static);
            var session=typeof(Runtime).GetMethod("PillarSessionActive",BindingFlags.NonPublic|BindingFlags.Static);
            int tick=oldTick+3000;
            try
            {
                Runtime.MoonLordAssistEnabled=Runtime.CultistAssistEnabled=false;Runtime.PillarAssistEnabled=true;
                Main.tileSolid[TileID.WoodBlock]=true;
                Main.tile=new Tile[240,240];
                for(int x=0;x<240;x++)for(int y=0;y<240;y++)
                { Main.tile[x,y]=new Tile();if(y>=100){Main.tile[x,y].active(true);Main.tile[x,y].type=TileID.WoodBlock;} }
                foreach(int kind in new[]{517,422,507,493})
                foreach(int weapon in new[]{ItemID.TerraBlade,ItemID.SolarEruption})
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                        maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);p.inventory[0].SetDefaults(weapon);p.Bottom=new Vector2(980,1600);Main.player[Main.myPlayer]=p;
                    var pillar=new NPC();pillar.SetDefaults(kind);pillar.active=true;pillar.whoAmI=1;pillar.Center=new Vector2(1260,1440);pillar.dontTakeDamage=true;Main.npc[1]=pillar;
                    var enemy=new NPC();enemy.SetDefaults(kind==517?418:kind==422?425:kind==507?423:405);enemy.active=true;enemy.whoAmI=20;
                    enemy.Center=p.Center-new Vector2(90,0);Main.npc[20]=enemy;
                    Action frame=delegate { tickField.SetValue(null,++tick);Main.gamePaused=false;p.controlUseItem=p.controlUseTile=p.controlRight=p.controlJump=p.controlDown=false;p.controlLeft=true;p.itemAnimation=p.itemTime=0;Runtime.BeforeMoonLordMovement(p); };
                    Action<NPC,string> fire=delegate(NPC expected,string label) {Runtime.BeforeItemCheck(p);check(p.controlUseItem && targetField.GetValue(null)==expected,label+" pillar "+kind+" weapon "+weapon);Runtime.AfterItemCheck(p);};
                    NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=100;
                    frame();check(Runtime.ChoosePillarTarget(p,pillar)==enemy,"shield phase selects a reachable defender at pillar "+kind+" weapon "+weapon);
                    NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=0;pillar.dontTakeDamage=false;
                    frame();fire(pillar,"broken shield prioritizes the pillar over a nearby high-priority enemy");
                    Vector2 enemyPosition=enemy.Center;enemy.Center=p.Center+new Vector2(110,0);enemy.velocity=new Vector2(-12,0);
                    frame();fire(enemy,"imminent defender interception can interrupt pillar damage");
                    frame();fire(enemy,"a persistent immediate threat can be intercepted again while the pillar is reachable");
                    enemy.Center=enemyPosition;enemy.velocity=Vector2.Zero;
                    frame();fire(pillar,"pillar damage resumes as soon as the immediate threat leaves");
                    Vector2 original=pillar.Center;
                    pillar.Center+=new Vector2(1050f,0f);
                    enemy.Center=p.Center-new Vector2(720f,0f);enemy.velocity=Vector2.Zero;
                    pillar.dontTakeDamage=true;
                    frame();Runtime.BeforeItemCheck(p);
                    check(!p.controlUseItem && targetField.GetValue(null)==null,
                        "shield counter zero does not chase a distant add while the pillar is blocked");
                    Runtime.AfterItemCheck(p);
                    pillar.dontTakeDamage=false;
                    enemy.Center=p.Center+new Vector2(110f,0f);enemy.velocity=new Vector2(-12f,0f);
                    frame();fire(enemy,"blocked pillar approach still attacks an immediate threat");
                    frame();fire(enemy,"blocked pillar approach keeps clearing a persistent threat");
                    enemy.Center=p.Center+new Vector2(220f,-42f);enemy.velocity=Vector2.Zero;
                    frame();fire(enemy,"blocked pillar approach can attack a reachable defender before contact");
                    pillar.Center=original;
                    frame();fire(pillar,"restoring range returns straight to pillar attacks");
                    enemy.Center=enemyPosition;enemy.velocity=Vector2.Zero;
                    // Match native PrepareForDeathAnimation: ai[2]=1 and restored life.
                    pillar.ai[2]=1f;pillar.life=pillar.lifeMax;pillar.dontTakeDamage=true;
                    frame();fire(enemy,"cleanup attacks during the native pillar death animation");
                    pillar.active=false;Main.npc[1]=new NPC { active=true,type=NPCID.Guide,friendly=true,townNPC=true,life=250 };
                    frame();fire(enemy,"cleanup continues after pillar removal and native slot reuse");
                    Main.playerInventory=true;p.controlUseItem=false;Runtime.BeforeMoonLordMovement(p);Runtime.BeforeItemCheck(p);
                    check(!p.controlUseItem,"inventory temporarily suspends cleanup without attacking through UI "+kind+" weapon "+weapon);
                    Main.playerInventory=false;frame();fire(enemy,"cleanup resumes after closing inventory with the pillar already gone");
                    foreach(var shot in Main.projectile)shot.active=false;
                    p.lastVisualizedSelectedItem=p.HeldItem.Clone();p.controlUseItem=false;p.itemAnimation=p.itemTime=0;p.ItemCheck();
                    check(Main.projectile.Any(q=>q.active && q.friendly && q.owner==p.whoAmI),"native ItemCheck launches the cleanup weapon after pillar removal "+kind+" weapon "+weapon);
                    enemy.active=false;var child=new NPC();child.SetDefaults(enemy.type);child.active=true;child.whoAmI=21;child.Center=p.Center+new Vector2(180,-10);Main.npc[21]=child;
                    frame();fire(child,"cleanup acquires a newly split remaining enemy");
                    for(int y=90;y<100;y++){Main.tile[68,y].active(true);Main.tile[68,y].type=TileID.WoodBlock;}
                    frame();Runtime.BeforeItemCheck(p);
                    check(weapon==ItemID.SolarEruption?p.controlUseItem:!p.controlUseItem,"cleanup preserves weapon-specific wall collision at pillar "+kind+" weapon "+weapon);Runtime.AfterItemCheck(p);
                    for(int y=90;y<100;y++)Main.tile[68,y].active(false);
                    frame();fire(child,"cleanup resumes when the firing corridor reopens");
                    child.active=false;
                    Main.npc[40]=new NPC { active=true,type=NPCID.Zombie,life=200,width=30,height=40,Center=p.Center+new Vector2(60,0) };
                    for(int i=0;i<121;i++)frame();Runtime.BeforeItemCheck(p);
                    check(!(bool)session.Invoke(null,null) && !p.controlUseItem && p.controlLeft,"cleanup releases controls after the last pillar-family enemy is gone "+kind+" weapon "+weapon);
                    Main.npc[1]=pillar;pillar.active=true;pillar.ai[2]=0;pillar.dontTakeDamage=false;enemy.active=true;
                    frame();pillar.ai[2]=1;frame();
                    p.position.X+=2600f;frame();Runtime.BeforeItemCheck(p);
                    check(!(bool)session.Invoke(null,null) && !p.controlUseItem,"leaving the defeated pillar area cancels cleanup "+kind+" weapon "+weapon);
                }
                // No threat: stay on the natural surface, even with fully charged wings.
                foreach(int kind in new[]{517,422,507,493})
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                        maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);p.inventory[0].SetDefaults(ItemID.TerraBlade);p.Bottom=new Vector2(1050,1600);Main.player[Main.myPlayer]=p;
                    var wings=new Item();wings.SetDefaults(ItemID.SteampunkWings);p.wingsLogic=wings.wingSlot;var stats=p.GetWingStats(p.wingsLogic);p.wingTime=p.wingTimeMax=stats.FlyTime;
                    var pillar=new NPC();pillar.SetDefaults(kind);pillar.active=true;pillar.whoAmI=1;pillar.Center=new Vector2(1440,1440);pillar.dontTakeDamage=true;Main.npc[1]=pillar;
                    NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=100;
                    int air=0,jumps=0;float idleDistance=0;
                    for(int i=0;i<180;i++)
                    {
                        tickField.SetValue(null,++tick);Main.gamePaused=false;p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        bool ground=MoonLordMovement.IsGrounded(p);p.accRunSpeed=ground?6f:Math.Max(6f,stats.AccRunSpeedOverride);p.runAcceleration=0.12f*(ground?1f:stats.AccRunAccelerationMult);
                        Vector2 previous=p.Center;Runtime.BeforeMoonLordMovement(p);if(p.controlJump)jumps++;
                        StepNativeCultistPilot(p,new MoonLordMovement.Move { Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown });
                        idleDistance+=Math.Abs(p.Center.X-previous.X);if(!MoonLordMovement.IsGrounded(p))air++;
                    }
                    check(idleDistance<16 && air<8 && jumps<8 && p.wingTime>p.wingTimeMax-2,"pillar "+kind+" preserves flight reserve on safe ground instead of fixed hovering (air "+air+", jump "+jumps+")");
                    // Nearby targets can exchange sides while the player is
                    // still accelerating. A safe change of preference should
                    // not reverse the held movement direction every frame.
                    var planner=new MoonLordMovement();
                    var terrain=new CultistTerrain(p);
                    var move=new MoonLordMovement.Move();
                    int priorDirection=0,lastTurn=-20,turns=0;
                    bool stable=true;
                    for(int i=0;i<36;i++)
                    {
                        int side=i%2==0?1:-1;
                        planner.ObservePillar(p,pillar,terrain);
                        planner.CultistPreferredDirection=side;
                        move=planner.Plan(p,pillar,p.Center+new Vector2(side*120f,0f),move,null,1);
                        if(move.Direction==0 || move.Direction==priorDirection)continue;
                        if(priorDirection!=0){stable &= i-lastTurn>=10;turns++;}
                        lastTurn=i;priorDirection=move.Direction;
                    }
                    check(stable && priorDirection!=0 && turns<6,"safe directional preference changes do not cause shield-phase steering chatter at pillar "+kind);
                    p.Bottom=new Vector2(1050,1460);p.velocity=Vector2.Zero;p.wingTime=55;bool landed=false;float lowestWing=55;
                    for(int i=0;i<100;i++)
                    {
                        tickField.SetValue(null,++tick);p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        Runtime.BeforeMoonLordMovement(p);
                        StepNativeCultistPilot(p,new MoonLordMovement.Move { Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown });
                        lowestWing=Math.Min(lowestWing,p.wingTime);if(MoonLordMovement.IsGrounded(p)){landed=true;break;}
                    }
                    check(landed && lowestWing>0,"pillar "+kind+" lands with a flight reserve rather than exhausting wings during idle suspension");
                    if(kind==507)
                    {
                        // Repeated arrivals between the pillar and the player
                        // put sustained pressure on the outward escape side.
                        var press=new NPC();press.SetDefaults(423);press.whoAmI=20;Main.npc[20]=press;
                        p.Bottom=new Vector2(pillar.Center.X+370f,1600);p.velocity=Vector2.Zero;
                        int attacks=0;
                        float outermost=0f;
                        for(int i=0;i<360;i++)
                        {
                            if(i%60==0)
                            {
                                press.active=true;
                                press.Center=p.Center-new Vector2(240f,0f);
                                press.velocity=new Vector2(4.8f,0f);
                            }
                            if(press.active)
                            {
                                press.Center+=press.velocity;
                                press.Center=new Vector2(press.Center.X,1600f-press.height*0.5f);
                            }
                            tickField.SetValue(null,++tick);
                            p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                            p.itemAnimation=p.itemTime=0;
                            Runtime.BeforeMoonLordMovement(p);
                            StepNativeCultistPilot(p,new MoonLordMovement.Move
                            { Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown });
                            Runtime.BeforeItemCheck(p);
                            if(p.controlUseItem && targetField.GetValue(null)==press)
                            {
                                attacks++;
                                if((attacks&3)==0)press.active=false;
                            }
                            Runtime.AfterItemCheck(p);
                            outermost=Math.Max(outermost,PillarRules.BattleDistance(p.Center,pillar.Center));
                        }
                        check(attacks>12 && outermost<900f && (bool)session.Invoke(null,null),
                            "repeated shield pressure stays near Nebula and keeps attacking (attacks "+attacks+", peak distance "+outermost+")");
                    }
                }
                // A teleport starts the fight well above all terrain scans.
                // Keep the native fall and wing reserve until there is a floor.
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                        maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.091f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                    p.inventory[0].SetDefaults(ItemID.TerraBlade);
                    p.Bottom=new Vector2(1050,400);Main.player[Main.myPlayer]=p;
                    var wings=new Item();wings.SetDefaults(ItemID.SteampunkWings);p.wingsLogic=wings.wingSlot;
                    var stats=p.GetWingStats(p.wingsLogic);p.wingTime=p.wingTimeMax=stats.FlyTime;
                    var pillar=new NPC();pillar.SetDefaults(NPCID.LunarTowerNebula);pillar.active=true;pillar.whoAmI=1;
                    pillar.Center=new Vector2(1090,1150);pillar.dontTakeDamage=true;Main.npc[1]=pillar;
                    NPC.ShieldStrengthTowerNebula=50;
                    int frames=0,jumpFrames=0;float flightReserve=p.wingTime;
                    for(;frames<160 && !MoonLordMovement.IsGrounded(p);frames++)
                    {
                        tickField.SetValue(null,++tick);Main.gamePaused=false;
                        p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        Runtime.BeforeMoonLordMovement(p);
                        if(p.controlJump)jumpFrames++;
                        StepNativeCultistPilot(p,new MoonLordMovement.Move
                            {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown});
                        flightReserve=Math.Min(flightReserve,p.wingTime);
                    }
                    check(frames<160 && p.Bottom.Y>=1599f && jumpFrames==0 && flightReserve>=p.wingTimeMax,
                        "Nebula teleport from 1200 pixels above the floor lands under gravity without spending wings (frames "+
                        frames+", feet "+p.Bottom.Y+", jump frames "+jumpFrames+", reserve "+flightReserve+")");

                    var defender=new NPC();defender.SetDefaults(NPCID.NebulaBeast);
                    defender.active=true;defender.whoAmI=20;defender.Center=p.Center+new Vector2(110f,0f);
                    Main.npc[20]=defender;
                    tickField.SetValue(null,++tick);Main.gamePaused=false;
                    p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                    Runtime.BeforeMoonLordMovement(p);Runtime.BeforeItemCheck(p);
                    check(p.controlUseItem && targetField.GetValue(null)==defender,
                        "Nebula attacks a reachable defender as soon as the high teleport lands");
                    Runtime.AfterItemCheck(p);p.controlUseItem=false;defender.active=false;

                    // A native homing sphere behind the player clears only if
                    // the escape maintains separation through replanning.
                    var threat=Main.projectile[40];threat.SetDefaults(ProjectileID.NebulaSphere);
                    threat.active=threat.hostile=true;threat.damage=60;threat.ai[0]=p.whoAmI;
                    threat.Center=p.Center-new Vector2(200f,0f);threat.velocity=new Vector2(4.5f,0f);
                    p.velocity.X=2.5f;
                    int contacts=0;float closest=200f;
                    for(int i=0;i<95;i++)
                    {
                        tickField.SetValue(null,++tick);Main.gamePaused=false;
                        p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        bool grounded=MoonLordMovement.IsGrounded(p);
                        p.accRunSpeed=grounded?6f:Math.Max(6f,stats.AccRunSpeedOverride);
                        p.runAcceleration=0.091f*(grounded?1f:stats.AccRunAccelerationMult);
                        Runtime.BeforeMoonLordMovement(p);
                        StepNativeCultistPilot(p,new MoonLordMovement.Move
                            {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown});
                        Main.gamePaused=true;threat.AI();threat.position+=threat.velocity;threat.timeLeft--;
                        closest=Math.Min(closest,Vector2.Distance(p.Center,threat.Center));
                        if(threat.Colliding(threat.Hitbox,p.Hitbox))contacts++;
                    }
                    check(contacts==0 && closest>50f && PillarRules.ShieldDistance(p.Center,pillar.Center)<PillarRules.ShieldPursuitRange,
                        "Nebula keeps space from a native homing sphere without leaving the fight (contacts "+
                        contacts+", clearance "+closest+", player "+p.Center+")");
                    Main.gamePaused=false;
                }
                // Cross the acquisition distance while the current fight is
                // still active. Continue stock movement and fight while returning.
                foreach(int kind in new[]{517,422,507,493})
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                        maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                    p.inventory[0].SetDefaults(ItemID.TerraBlade);
                    p.Bottom=new Vector2(3190,1600);
                    Main.player[Main.myPlayer]=p;
                    var pillar=new NPC();pillar.SetDefaults(kind);pillar.active=true;pillar.whoAmI=1;
                    pillar.Center=new Vector2(1000,p.Center.Y);
                    pillar.dontTakeDamage=true;Main.npc[1]=pillar;
                    NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=50;
                    var enemy=new NPC();enemy.SetDefaults(kind==517?418:kind==422?425:kind==507?423:405);
                    enemy.active=true;enemy.whoAmI=20;Main.npc[20]=enemy;
                    enemy.Center=p.Center+new Vector2(160f,-16f);
                    tickField.SetValue(null,++tick);Main.gamePaused=false;
                    Runtime.BeforeMoonLordMovement(p);
                    check((bool)session.Invoke(null,null),"acquires the live pillar just inside its acquisition radius "+kind);
                    p.position.X+=36f;p.velocity.X=4f;
                    p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                    tickField.SetValue(null,++tick);
                    Runtime.BeforeMoonLordMovement(p);
                    check((bool)session.Invoke(null,null),"crossing acquisition radius during combat retains the live pillar "+kind);
                    Runtime.BeforeItemCheck(p);
                    check(p.controlUseItem && targetField.GetValue(null)==enemy,"a reachable pursuer can be attacked while returning to pillar "+kind);
                    Runtime.AfterItemCheck(p);enemy.active=false;
                    float far=p.Center.X;
                    float furthest=far;
                    for(int i=0;i<260;i++)
                    {
                        tickField.SetValue(null,++tick);
                        p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        Runtime.BeforeMoonLordMovement(p);
                        StepNativeCultistPilot(p,new MoonLordMovement.Move
                        { Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown });
                        furthest=Math.Max(furthest,p.Center.X);
                    }
                    check((bool)session.Invoke(null,null) && p.Center.X<far-900f && furthest<far+80f,
                        "automatic return brakes outward drift and closes back into the pillar area "+kind+" (x "+p.Center.X+", peak "+furthest+")");
                }
                // Shielded pillar beside a cliff. A near-air shot and a distant
                // lower pack must not keep the player hovering above the lip.
                foreach(int kind in new[]{517,422,507,493})
                foreach(bool excursion in new[]{false,true})
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    for(int x=57;x<=83;x++)for(int y=81;y<100;y++)
                    {Main.tile[x,y].active(true);Main.tile[x,y].type=TileID.WoodBlock;}
                    if(excursion)
                    {
                        for(int x=81;x<=83;x++)for(int y=78;y<81;y++)
                        {Main.tile[x,y].active(true);Main.tile[x,y].type=TileID.WoodBlock;}
                        for(int x=84;x<=96;x++)for(int y=91;y<100;y++)
                        {Main.tile[x,y].active(true);Main.tile[x,y].type=TileID.WoodBlock;}
                    }
                    var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                        maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                    p.inventory[0].SetDefaults(excursion?ItemID.Excalibur:ItemID.TerraBlade);
                    p.Bottom=new Vector2(1280,1280);Main.player[Main.myPlayer]=p;
                    var wings=new Item();wings.SetDefaults(ItemID.AngelWings);p.wingsLogic=wings.wingSlot;
                    var stats=p.GetWingStats(p.wingsLogic);p.wingTime=p.wingTimeMax=stats.FlyTime;
                    var pillar=new NPC();pillar.SetDefaults(kind);pillar.active=true;pillar.whoAmI=1;
                    pillar.Center=excursion?new Vector2(740,1070):new Vector2(1270,1120);pillar.dontTakeDamage=true;Main.npc[1]=pillar;
                    NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=50;
                    for(int j=0;j<3;j++)
                    {
                        var add=new NPC();add.SetDefaults(kind==517?418:kind==422?425:kind==507?423:405);
                        add.active=true;add.whoAmI=20+j;add.damage=0;
                        add.Center=new Vector2((excursion?1810:1610)+80*j,1600-add.height*0.5f);
                        Main.npc[20+j]=add;
                    }
                    if(kind==517 && !excursion)
                    {
                        // A reachable tail passing the upper ledge must not
                        // keep the pilot from engaging the lower Solar pack.
                        var tail=new NPC();tail.SetDefaults(414);tail.active=true;tail.whoAmI=29;tail.damage=0;
                        tail.Center=p.Center+new Vector2(-145f,-28f);Main.npc[29]=tail;
                        var head=new NPC();head.SetDefaults(412);head.active=true;head.whoAmI=28;head.ai[0]=29f;
                        tail.ai[1]=28f;head.Center=tail.Center+new Vector2(-250f,-350f);Main.npc[28]=head;
                        var pilot=new MoonLordMovement();
                        pilot.ObservePillar(p,pillar,null);
                        pilot.Plan(p,pillar,p.Center+new Vector2(95f,0f),new MoonLordMovement.Move(),null,1);
                        check(pilot.SolarFloorQueries>100 && pilot.SolarFloorSearchCount*3<pilot.SolarFloorQueries,
                            "Solar worm forecast caches the native support query by tile (searches "+
                            pilot.SolarFloorSearchCount+", queries "+pilot.SolarFloorQueries+")");
                        head.active=false;
                    }
                    int lowerShots=0,firstLower=-1;
                    float outermost=0f;
                    var pathTrace=new System.Collections.Generic.List<string>();
                    var planner=(MoonLordMovement)typeof(Runtime).GetField("pillarMovement",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
                    float restored=float.PositiveInfinity;
                    int clearAt=excursion?300:160;
                    for(int t=0;t<(excursion?540:160);t++)
                    {
                        if(t==clearAt)
                            for(int k=20;k<23;k++)Main.npc[k].active=false;
                        tickField.SetValue(null,++tick);Main.gamePaused=false;
                        p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        p.itemAnimation=p.itemTime=0;
                        bool grounded=MoonLordMovement.IsGrounded(p);
                        p.accRunSpeed=grounded?6f:Math.Max(6f,stats.AccRunSpeedOverride);
                        p.runAcceleration=0.12f*(grounded?1f:stats.AccRunAccelerationMult);
                        Runtime.BeforeMoonLordMovement(p);
                        StepNativeCultistPilot(p,new MoonLordMovement.Move
                        {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown});
                        if(t%8==0)pathTrace.Add(t+" position="+p.Center+" velocity="+p.velocity+" goal="+planner.LastGoal+
                            " engage="+planner.PillarEngaging+" jump="+p.controlJump+" risk="+planner.LastProjectedRisk);
                        Runtime.BeforeItemCheck(p);
                        if(MoonLordMovement.IsGrounded(p) && p.Bottom.Y>1598f && p.controlUseItem &&
                            targetField.GetValue(null) is NPC && Vector2.Distance(p.Center,((NPC)targetField.GetValue(null)).Center)<360f)
                        {
                            lowerShots++;
                            if(firstLower<0)firstLower=t;
                        }
                        Runtime.AfterItemCheck(p);
                        float separation=PillarRules.ShieldDistance(p.Center,pillar.Center);
                        outermost=Math.Max(outermost,separation);
                        if(t>=clearAt)restored=Math.Min(restored,separation);
                    }
                    System.IO.File.WriteAllLines(AssistTests.FixturePath("phase-lower-pack-"+kind+(excursion?"-excursion":"")+".txt"),pathTrace);
                    if(excursion)
                    {
                        check(firstLower>=0 && firstLower<clearAt-28 && lowerShots>28 && outermost>800f &&
                            outermost<PillarRules.ShieldPursuitRange && restored<PillarRules.ShieldHomeRange,
                            "shield pursuit leaves the home range to fight below the ridge and returns once clear at pillar "+kind+
                            " (first "+firstLower+", grounded attack frames "+lowerShots+", peak "+outermost+", return "+restored+")");
                        for(int x=81;x<=83;x++)for(int y=78;y<81;y++)Main.tile[x,y].active(false);
                        for(int x=84;x<=96;x++)for(int y=91;y<100;y++)Main.tile[x,y].active(false);
                    }
                    else check(firstLower>=0 && firstLower<120 && lowerShots>28 && outermost<760f,
                        (kind==517?"Solar advances on the lower ground pack despite the nearby crawler tail":
                            "shield approach descends toward the lower pack and sustains local fire at pillar "+kind)+
                        " (first "+firstLower+", grounded attack frames "+lowerShots+", peak "+outermost+", position "+p.Center+")");
                    for(int x=57;x<=83;x++)for(int y=81;y<100;y++)Main.tile[x,y].active(false);
                }
                // Start inside wave range and well outside sword range; the
                // old finisher stopped advancing as soon as a wave could hit.
                foreach(int kind in new[]{517,422,507,493})
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                        maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                    p.inventory[0].SetDefaults(ItemID.TerraBlade);
                    p.Bottom=new Vector2(1260,1600);Main.player[Main.myPlayer]=p;
                    var pillar=new NPC();pillar.SetDefaults(kind);pillar.active=true;pillar.whoAmI=1;
                    pillar.Center=new Vector2(1970,1510);pillar.dontTakeDamage=true;Main.npc[1]=pillar;
                    NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=3;
                    tickField.SetValue(null,++tick);Main.gamePaused=false;Runtime.BeforeMoonLordMovement(p);
                    NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=0;
                    pillar.dontTakeDamage=false;
                    Vector2 firstAim;
                    check(PillarRules.TryAim(p,pillar,out firstAim) && !PillarRules.CloseStrike(p,pillar,p.MountedCenter),
                        "pillar "+kind+" close-finish regression starts with a wave angle and no sword contact");
                    int first=-1,closeAttacks=0,overlapAttacks=0,lateSideAttacks=0;
                    for(int t=0;t<260;t++)
                    {
                        if(t%30==0)
                        {
                            var add=new NPC();add.SetDefaults(423);add.active=true;add.whoAmI=20;add.damage=70;
                            add.Center=p.Center-new Vector2(245f,0f);Main.npc[20]=add;
                        }
                        tickField.SetValue(null,++tick);
                        p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        p.itemAnimation=p.itemTime=0;
                        Runtime.BeforeMoonLordMovement(p);
                        StepNativeCultistPilot(p,new MoonLordMovement.Move
                        {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown});
                        Runtime.BeforeItemCheck(p);
                        if(p.controlUseItem && targetField.GetValue(null)==pillar && PillarRules.CloseStrike(p,pillar,p.MountedCenter))
                        {
                            if(first<0)first=t;
                            closeAttacks++;
                            if(p.Hitbox.Intersects(pillar.Hitbox) && PillarRules.InPillar(p,pillar,p.Center))overlapAttacks++;
                        }
                        else if(first>=0 && p.controlUseItem && targetField.GetValue(null)!=pillar)lateSideAttacks++;
                        Runtime.AfterItemCheck(p);
                    }
                    check(first>=0 && first<175 && closeAttacks>75 && overlapAttacks>65 && lateSideAttacks<16,
                        "broken shield stands inside the pillar hitbox despite a valid long wave at pillar "+kind+
                        " (first "+first+", close attack frames "+closeAttacks+", overlap attacks "+overlapAttacks+", side attack frames "+lateSideAttacks+", position "+p.Center+")");
                }
                // The Stardust pillar floats over a pit. The player must
                // launch from the adjacent solid bank to overlap it.
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                        maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                    p.inventory[0].SetDefaults(ItemID.TerraBlade);
                    for(int x=89;x<=99;x++)for(int y=100;y<=134;y++)Main.tile[x,y].active(false);
                    p.Bottom=new Vector2(1680,1600);Main.player[Main.myPlayer]=p;
                    var wings=new Item();wings.SetDefaults(ItemID.SteampunkWings);p.wingsLogic=wings.wingSlot;
                    var stats=p.GetWingStats(p.wingsLogic);p.wingTime=p.wingTimeMax=stats.FlyTime;
                    var pillar=new NPC();pillar.SetDefaults(493);pillar.active=true;pillar.whoAmI=1;
                    pillar.Center=new Vector2(1510,p.Center.Y-(p.height+pillar.height)*0.5f-52f);
                    pillar.dontTakeDamage=false;Main.npc[1]=pillar;NPC.ShieldStrengthTowerStardust=0;
                    Vector2 bobCenter=pillar.Center;
                    int overlap=0,firstOverlap=-1;
                    bool swordContact=false,waveContact=false;
                    var updateSword=typeof(Projectile).GetMethod("AI_190_NightsEdge",BindingFlags.NonPublic|BindingFlags.Instance);
                    var updateWave=typeof(Projectile).GetMethod("AI_191_TrueNightsEdge",BindingFlags.NonPublic|BindingFlags.Instance);
                    for(int t=0;t<215;t++)
                    {
                        pillar.Center=bobCenter+new Vector2(0f,(float)Math.Sin(t*0.06f)*18f);
                        tickField.SetValue(null,++tick);Main.gamePaused=false;
                        p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        p.itemAnimation=p.itemTime=0;
                        bool grounded=MoonLordMovement.IsGrounded(p);
                        p.accRunSpeed=grounded?6f:Math.Max(6f,stats.AccRunSpeedOverride);
                        p.runAcceleration=0.12f*(grounded?1f:stats.AccRunAccelerationMult);
                        Runtime.BeforeMoonLordMovement(p);
                        StepNativeCultistPilot(p,new MoonLordMovement.Move
                        {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown});
                        Runtime.BeforeItemCheck(p);
                        if(p.controlUseItem && targetField.GetValue(null)==pillar && p.Hitbox.Intersects(pillar.Hitbox))
                        {
                            overlap++;
                            if(firstOverlap<0)firstOverlap=t;
                        }
                        Runtime.AfterItemCheck(p);
                        if(firstOverlap==t)
                        {
                            p.lastVisualizedSelectedItem=p.HeldItem.Clone();
                            p.ItemCheck();
                            Projectile sword=Main.projectile.FirstOrDefault(q=>q.active && q.owner==p.whoAmI && q.type==984);
                            Projectile wave=Main.projectile.FirstOrDefault(q=>q.active && q.owner==p.whoAmI && q.type==985);
                            Main.gamePaused=true;
                            for(int f=0;f<18;f++)
                            {
                                if(sword!=null && sword.active && !swordContact)
                                {
                                    updateSword.Invoke(sword,null);sword.HandleMovement(sword.velocity);
                                    swordContact=sword.active && sword.Colliding(sword.Hitbox,pillar.Hitbox);
                                }
                                if(wave!=null && wave.active && !waveContact)
                                {
                                    updateWave.Invoke(wave,null);
                                    wave.HandleMovement(wave.velocity);
                                    waveContact=wave.active && wave.Colliding(wave.Hitbox,pillar.Hitbox);
                                }
                            }
                            Main.gamePaused=false;
                            if(sword!=null)sword.active=false;
                            if(wave!=null)wave.active=false;
                        }
                    }
                    check(firstOverlap>=0 && firstOverlap<105 && overlap>22,
                        "floating Stardust pillar is approached from side footing and attacked while overlapping (first "+firstOverlap+", overlap attacks "+overlap+")");
                    check(swordContact && waveContact,"native Terra sword 984 and wave 985 both collide with Stardust from the same swing");

                    var remnant=new NPC();remnant.SetDefaults(411);remnant.active=true;remnant.whoAmI=20;
                    remnant.Center=p.Center+new Vector2(-220f,0f);Main.npc[20]=remnant;
                    pillar.ai[2]=1f;pillar.dontTakeDamage=true;
                    tickField.SetValue(null,++tick);p.controlLeft=p.controlRight=p.controlJump=p.controlDown=false;
                    Runtime.BeforeMoonLordMovement(p);
                    remnant.active=false;pillar.active=false;
                    p.Bottom=new Vector2(1680,1390);p.velocity=new Vector2(0f,2f);
                    var lingering=Main.projectile[990];
                    lingering.type=575;lingering.active=lingering.hostile=true;
                    lingering.damage=50;lingering.timeLeft=300;lingering.width=lingering.height=12;
                    lingering.Center=p.Center+new Vector2(620f,0f);
                    bool released=true;
                    for(int t=0;t<125;t++)
                    {
                        tickField.SetValue(null,++tick);
                        p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        Runtime.BeforeMoonLordMovement(p);Runtime.BeforeItemCheck(p);
                        released &= !p.controlLeft && !p.controlRight && !p.controlJump && !p.controlDown && !p.controlUseItem;
                        StepNativeCultistPilot(p,new MoonLordMovement.Move());
                        Runtime.AfterItemCheck(p);
                    }
                    check(released && MoonLordMovement.IsGrounded(p) && !(bool)session.Invoke(null,null),
                        "empty cleanup releases flight instantly and falls to the ground with a lingering projectile");
                    for(int x=89;x<=99;x++)for(int y=100;y<=134;y++)Main.tile[x,y].active(true);
                }
                // The player is inside a divided house when the Vortex
                // pillar dies. The exit requires opening two native doors.
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    bool closedSolid=Main.tileSolid[TileID.ClosedDoor];
                    Main.tileSolid[TileID.ClosedDoor]=true;
                    for(int x=56;x<=78;x++)for(int y=90;y<=96;y++)
                    {
                        if(y!=90 && y!=96 && x!=56 && x!=66 && x!=78)continue;
                        Tile tile=Main.tile[x,y];tile.active(true);tile.type=TileID.WoodBlock;
                        if((x==66 || x==78) && y>=93 && y<=95)
                        {tile.type=TileID.ClosedDoor;tile.frameX=0;tile.frameY=(short)((y-93)*18);}
                    }
                    var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                        maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                    p.inventory[0].SetDefaults(ItemID.TerraBlade);p.Bottom=new Vector2(1000,1536);Main.player[Main.myPlayer]=p;
                    var pillar=new NPC();pillar.SetDefaults(422);pillar.active=true;pillar.whoAmI=1;
                    pillar.Center=new Vector2(1400,1400);Main.npc[1]=pillar;NPC.ShieldStrengthTowerVortex=0;
                    var remnant=new NPC();remnant.SetDefaults(426);remnant.active=true;remnant.whoAmI=20;
                    remnant.damage=0;remnant.Center=new Vector2(1440,1565);Main.npc[20]=remnant;
                    tickField.SetValue(null,++tick);Main.gamePaused=false;p.controlLeft=true;Runtime.BeforeMoonLordMovement(p);
                    pillar.ai[2]=1f;pillar.dontTakeDamage=true;
                    int exteriorAttacks=0,interiorAttacks=0,bladeAttacks=0;
                    for(int t=0;t<205;t++)
                    {
                        tickField.SetValue(null,++tick);
                        p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;
                        p.itemAnimation=p.itemTime=0;
                        Runtime.BeforeMoonLordMovement(p);
                        StepNativeCultistPilot(p,new MoonLordMovement.Move
                        {Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown});
                        Runtime.BeforeItemCheck(p);
                        if(p.controlUseItem && targetField.GetValue(null)==remnant)
                        {
                            if(p.Center.X>1264f)
                            {
                                exteriorAttacks++;
                                if(PillarRules.CloseStrike(p,remnant,p.MountedCenter))bladeAttacks++;
                            }
                            else if(Main.tile[78,94].type==TileID.ClosedDoor)interiorAttacks++;
                        }
                        Runtime.AfterItemCheck(p);
                    }
                    check(Main.tile[66,94].type==TileID.OpenDoor && Main.tile[78,94].type==TileID.OpenDoor &&
                        exteriorAttacks>20 && bladeAttacks>30 && interiorAttacks==0,
                        "Vortex cleanup opens both house doors and attacks outside (exterior "+exteriorAttacks+", blade "+bladeAttacks+", interior "+interiorAttacks+", position "+p.Center+")");
                    for(int x=55;x<=79;x++)for(int y=90;y<=96;y++)
                    {Main.tile[x,y].active(false);Main.tile[x,y].type=0;Main.tile[x,y].frameX=Main.tile[x,y].frameY=0;}
                    Main.tileSolid[TileID.ClosedDoor]=closedSolid;

                    Main.npc[20].active=false;
                    var pilot=new MoonLordMovement();
                    p.Bottom=new Vector2(1540,1600);p.velocity=Vector2.Zero;
                    var terrain=new CultistTerrain(p);
                    var goal=p.Center;
                    var move=new MoonLordMovement.Move();
                    for(int t=0;t<24;t++)
                    {
                        pilot.ObservePillar(p,pillar,terrain);
                        move=pilot.Plan(p,pillar,goal,move,null,1);
                    }
                    check(pilot.PillarReusedPlans>=12,"pillar checks recent safe movement instead of fully replanning every tick");
                    pilot.CancelRoute();pilot.ObservePillar(p,pillar,terrain);
                    move=pilot.Plan(p,pillar,goal,move,null,1);
                    int reused=pilot.PillarReusedPlans;
                    var incoming=Main.projectile[29];
                    incoming.active=incoming.hostile=true;incoming.damage=100;incoming.type=578;
                    incoming.width=incoming.height=12;incoming.timeLeft=90;incoming.ai[0]=89f;
                    incoming.Center=p.Center-new Vector2(80f,0f);incoming.ai[1]=0f;
                    pilot.ObservePillar(p,pillar,terrain);
                    pilot.Plan(p,pillar,goal,move,null,1);
                    check(pilot.PillarReusedPlans==reused,"a newly imminent Vortex shot forces an immediate fresh movement plan");
                }
                // Plenty of live, tile-colliding Solar projectiles make
                // repeated long route evaluation expensive even if no hit
                // occurs in the next few frames.
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(n=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(n=>new Projectile {whoAmI=n}).ToArray();
                    var p=new Player {active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,
                        maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.15f,runSlowdown=0.24f,gravity=0.4f,maxFallSpeed=10f};
                    p.Bottom=new Vector2(1820,1600);p.inventory[0].SetDefaults(ItemID.TerraBlade);
                    var wings=new Item();wings.SetDefaults(ItemID.SteampunkWings);p.wingsLogic=wings.wingSlot;
                    p.wingTime=p.wingTimeMax=p.GetWingStats(p.wingsLogic).FlyTime;
                    Main.player[Main.myPlayer]=p;
                    var pillar=new NPC();pillar.SetDefaults(517);pillar.active=true;pillar.whoAmI=1;
                    pillar.Center=new Vector2(2070,1450);Main.npc[1]=pillar;
                    for(int i=0;i<110;i++)
                    {
                        Projectile shot=Main.projectile[i];
                        shot.active=shot.hostile=shot.tileCollide=true;shot.type=581;
                        shot.damage=58;shot.timeLeft=90;shot.width=shot.height=12;
                        shot.Center=p.Center+new Vector2(-820f+15f*i,-440f-18f*(i%5));
                        shot.velocity=new Vector2(i%2==0?3f:-3f,2f);
                    }
                    var pilot=new MoonLordMovement {PillarObjectiveAdvance=true,PillarEngaging=true,PillarLeavingLane=true};
                    var move=new MoonLordMovement.Move();Vector2 goal=p.Center+new Vector2(215f,0f);
                    var elapsed=new double[45];
                    int valid=0;
                    for(int i=0;i<elapsed.Length+3;i++)
                    {
                        pilot.ObservePillar(p,pillar,null);
                        long start=System.Diagnostics.Stopwatch.GetTimestamp();
                        move=pilot.Plan(p,pillar,goal,move,null,0);
                        if(i>=3)
                        {
                            elapsed[i-3]=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000d/System.Diagnostics.Stopwatch.Frequency;
                            if(!float.IsInfinity(pilot.LastProjectedRisk))valid++;
                        }
                    }
                    Array.Sort(elapsed);
                    check(valid==elapsed.Length && pilot.PillarBudgetStops>0,
                        "crowded pillar planning uses the frame budget and always returns a checked move (budget stops "+
                        pilot.PillarBudgetStops+", median "+elapsed[elapsed.Length/2].ToString("F2")+
                        " ms, p95 "+elapsed[elapsed.Length*95/100].ToString("F2")+" ms)");
                }
                // Screenshot: start on a house roof with a vulnerable pillar
                // beyond its right edge and a continuing stream of side enemies.
                foreach(int weapon in new[]{ItemID.TerraBlade,ItemID.SolarEruption})
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    for(int x=52;x<=82;x++)for(int y=86;y<=96;y++)
                    {if(y==86 || y==96 || x==52 || x==82){Main.tile[x,y].active(true);Main.tile[x,y].type=TileID.WoodBlock;}}
                    var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,maxFallSpeed=10f,
                        maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);p.inventory[0].SetDefaults(weapon);p.Bottom=new Vector2(1000,1376);Main.player[Main.myPlayer]=p;
                    var wings=new Item();wings.SetDefaults(ItemID.SteampunkWings);p.wingsLogic=wings.wingSlot;var stats=p.GetWingStats(p.wingsLogic);p.wingTime=p.wingTimeMax=stats.FlyTime;
                    var pillar=new NPC();pillar.SetDefaults(507);pillar.active=true;pillar.whoAmI=1;pillar.Center=new Vector2(1850,1450);pillar.dontTakeDamage=false;Main.npc[1]=pillar;NPC.ShieldStrengthTowerNebula=0;
                    bool attacked=false;int pillarShots=0,air=0;var trace=new System.Collections.Generic.List<string>();
                    for(int i=0;i<320;i++)
                    {
                        if(i%30==0)
                        {
                            int index=20+i/30;var add=new NPC();add.SetDefaults(423);add.active=true;add.whoAmI=index;add.damage=0;add.Center=p.Center+new Vector2(-120,-60);Main.npc[index]=add;
                        }
                        tickField.SetValue(null,++tick);Main.gamePaused=false;p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlUseItem=false;p.itemAnimation=p.itemTime=0;
                        bool grounded=MoonLordMovement.IsGrounded(p);p.accRunSpeed=grounded?6f:Math.Max(6f,stats.AccRunSpeedOverride);p.runAcceleration=0.12f*(grounded?1f:stats.AccRunAccelerationMult);
                        Runtime.BeforeMoonLordMovement(p);var move=new MoonLordMovement.Move { Direction=p.controlLeft?-1:p.controlRight?1:0,Jump=p.controlJump,Drop=p.controlDown };
                        StepNativeCultistPilot(p,move);if(!MoonLordMovement.IsGrounded(p))air++;
                        if(i%10==0){var planner=(MoonLordMovement)typeof(Runtime).GetField("pillarMovement",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);trace.Add(i+" p="+p.Center+" v="+p.velocity+" goal="+planner.LastGoal+" move="+move.Direction+","+move.Jump+" wing="+p.wingTime+" leave="+planner.PillarLeavingLane+" recover="+planner.PillarRecoveringTerrain+" nav="+planner.PillarNavFlight);}

                        Runtime.BeforeItemCheck(p);if(p.controlUseItem && targetField.GetValue(null)==pillar){attacked=true;pillarShots++;}Runtime.AfterItemCheck(p);

                    }
                    System.IO.File.WriteAllLines(AssistTests.FixturePath("phase-house-"+weapon+".txt"),trace);
                    check(attacked && pillarShots>40,"broken Nebula pillar reaches an effective firing stand and receives sustained attacks despite continuing side spawns (weapon "+weapon+", attacks "+pillarShots+", x "+p.Center.X+", feet "+p.Bottom.Y+")");
                    check(MoonLordMovement.IsGrounded(p) && air<160,"broken Nebula pillar finishes on the ground instead of camping above the house (weapon "+weapon+", air "+air+")");
                    for(int x=52;x<=82;x++)for(int y=86;y<=96;y++)Main.tile[x,y].active(false);
                }
                foreach(int kind in new[]{517,422,507,493})CheckShieldSearch(check,tickField,targetField,kind,ref tick);
                CheckNebulaCleanupFlight(check,tickField,targetField,ref tick);
                CheckPillarTerrainBehavior(check,tickField,targetField,ref tick);
            }
            finally
            {
                Main.tile=tiles;Main.player[Main.myPlayer]=playerBefore;Main.npc=npcs;Main.projectile=shots;Main.ActiveWorldFileData=world;Main.tileSolid[TileID.WoodBlock]=solid;
                Runtime.MoonLordAssistEnabled=oldMoon;Runtime.CultistAssistEnabled=oldCultist;Runtime.PillarAssistEnabled=oldPillar;Main.gamePaused=paused;tickField.SetValue(null,oldTick);
            }
        }
    }
}
