using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;

namespace TerrariaAssist
{
    public static partial class MoonLordTests
    {
        private static void CheckPillarCombat(Action<bool,string> check)
        {
            var oldPlayer=Main.LocalPlayer;var oldNpcs=Main.npc;var oldShots=Main.projectile;
            var oldRandom=Main.rand;var oldWorld=Main.ActiveWorldFileData;var oldText=Main.combatText;var oldGore=Main.gore;
            bool oldMoon=Runtime.MoonLordAssistEnabled,oldCultist=Runtime.CultistAssistEnabled,oldPillar=Runtime.PillarAssistEnabled;
            bool paused=Main.gamePaused;
            string oldConfig=Runtime.ConfigOverride;
            var oldDropSolver=Main.ItemDropSolver;var oldBestiary=Main.BestiaryTracker;
            var oldCredits=ContentSamples.NpcBestiaryCreditIdsByNpcNetIds;
            int solar=NPC.ShieldStrengthTowerSolar,vortex=NPC.ShieldStrengthTowerVortex,nebula=NPC.ShieldStrengthTowerNebula,stardust=NPC.ShieldStrengthTowerStardust;
            var tickField=typeof(Runtime).GetField("ticks",BindingFlags.NonPublic|BindingFlags.Static);int oldTick=(int)tickField.GetValue(null);
            try
            {
                Runtime.MoonLordAssistEnabled=Runtime.CultistAssistEnabled=false;Runtime.PillarAssistEnabled=true;
                Main.combatText=Enumerable.Range(0,100).Select(i=>new CombatText { active=true }).ToArray();
                Main.gore=Enumerable.Range(0,Main.maxGore+1).Select(i=>new Gore { active=true }).ToArray();
                // Native deaths and split effects need the headless equivalents of
                // the client's loot/bestiary services. No drop rules are registered.
                Main.ItemDropSolver=new ItemDropResolver(new ItemDropDatabase());
                Main.BestiaryTracker=new BestiaryUnlocksTracker();
                ContentSamples.NpcBestiaryCreditIdsByNpcNetIds=new Dictionary<int,string>(oldCredits);
                var killCounts=(Dictionary<string,int>)typeof(NPCKillsTracker).GetField("_killCountsByNpcId",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(Main.BestiaryTracker.Kills);
                object names=typeof(NPCID).GetField("Search").GetValue(null);
                MethodInfo getName=names.GetType().GetMethod("GetName");
                for(int id=0;id<NPCID.Count;id++)
                {
                    string credit=(string)getName.Invoke(names,new object[]{id});
                    if(!ContentSamples.NpcBestiaryCreditIdsByNpcNetIds.ContainsKey(id))ContentSamples.NpcBestiaryCreditIdsByNpcNetIds[id]=credit;
                    killCounts[ContentSamples.NpcBestiaryCreditIdsByNpcNetIds[id]]=0;
                }
                check(Main.player.Count(p=>p!=null && p.active && !p.dead)==1,"single-player combat fixture has exactly one active player (actual "+Main.player.Count(p=>p!=null && p.active && !p.dead)+")");
                ExportNativeCombatNumbers();
                CheckCombatGeometry(check,oldTick);
                if(Environment.GetEnvironmentVariable("TERRARIA_ASSIST_TEST_FOCUS")=="geometry")return;
                CheckPillarPhases(check,oldTick);
                if(Environment.GetEnvironmentVariable("TERRARIA_ASSIST_TEST_FOCUS")=="phases")return;
                foreach(int weapon in new[]{ItemID.TerraBlade,ItemID.SolarEruption})
                foreach(int type in new[]{517,422,507,493})
                {
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    Main.rand=new Terraria.Utilities.UnifiedRandom(5227+type+weapon);
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                    var player=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,
                        gravity=0.4f,maxFallSpeed=10f,maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,
                        statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(player,-1,null);
                    var wings=new Item();wings.SetDefaults(ItemID.SteampunkWings);player.wingsLogic=wings.wingSlot;
                    var stats=player.GetWingStats(player.wingsLogic);player.wingTime=player.wingTimeMax=stats.FlyTime;
                    player.inventory[0].SetDefaults(weapon);player.Bottom=new Vector2(980,ArenaHeight(65));Main.player[Main.myPlayer]=player;
                    var pillar=new NPC();pillar.SetDefaults(type);pillar.whoAmI=1;pillar.active=true;
                    pillar.Center=player.Center+new Vector2(340,-120);pillar.life=pillar.lifeMax=20000;
                    pillar.dontTakeDamage=true;Main.npc[1]=pillar;
                    NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=100;
                    int[] family=type==517?new[]{418,419,417,415,416,518}:
                        type==422?new[]{425,426,427,428,429}:type==507?new[]{420,421,423,424}:new[]{405,406,407,409,410,411,402};
                    foreach(int enemy in family)check(PillarRules.Family(enemy)==type,"pillar family maps native NPC "+enemy+" to "+type);
                    check(!PillarRules.Targetable(pillar,pillar),"shielded pillar "+type+" is not attacked with weapon "+weapon);
                    var shot=new Projectile();shot.SetDefaults(player.HeldItem.shoot);shot.active=true;shot.friendly=true;shot.hostile=false;shot.damage=100;
                    check(!shot.CanBeReflected(),"native weapon projectile "+shot.type+" cannot be reflected by a spinning Selenian");
                    int firstType=type==517?418:type==422?425:type==507?421:405;
                    var enemyNpc=new NPC();enemyNpc.SetDefaults(firstType);enemyNpc.whoAmI=20;enemyNpc.active=true;
                    enemyNpc.target=player.whoAmI;enemyNpc.life=enemyNpc.lifeMax=30000;
                    enemyNpc.Center=player.Center+new Vector2(-400,-80);enemyNpc.velocity=new Vector2(3,0);
                    if(firstType==418) { enemyNpc.ai[0]=1;enemyNpc.ai[1]=0;enemyNpc.ai[2]=8;enemyNpc.ai[3]=2; }
                    if(firstType==421 || firstType==405)enemyNpc.ai[0]=1;
                    Main.npc[20]=enemyNpc;
                    Main.gamePaused=false;tickField.SetValue(null,oldTick+1);
                    Runtime.BeforeMoonLordMovement(player);
                    check(Runtime.ChoosePillarTarget(player,pillar)==enemyNpc,"shielded pillar defense selects a native enemy for weapon "+weapon+" at pillar "+type);
                    player.controlUseItem=false;player.itemAnimation=player.itemTime=0;
                    player.lastVisualizedSelectedItem=player.HeldItem.Clone();player.ItemCheck();
                    check(Main.projectile.Any(p=>p.active && p.friendly && p.type==player.HeldItem.shoot),
                        "pillar assistance fires through native ItemCheck (pillar "+type+", weapon "+weapon+")");
                    player.controlUseItem=false;
                    // Clear the attack animation before testing a genuinely separate
                    // shield transition. The helper only observes these native counters.
                    enemyNpc.active=false;player.itemAnimation=player.itemTime=0;
                    NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=0;
                    pillar.dontTakeDamage=false;
                    check(Runtime.ChoosePillarTarget(player,pillar)==pillar,"broken shield switches targeting to pillar "+type+" with weapon "+weapon);
                    if(type==517)
                    {
                        check(PillarRules.SolarSupport(player.Center) && !PillarRules.SolarSupport(player.Center-new Vector2(0,800)),
                            "Solar strategy uses the native Crawltipede support scan instead of an arbitrary flight height");
                        var tail=new NPC { type=414,active=true,life=100,Center=player.Center+new Vector2(-120,-30) };
                        check(PillarRules.Targetable(tail,pillar) && !PillarRules.Targetable(new NPC { type=412,active=true,life=100 },pillar),
                            "Solar targeting distinguishes the damageable tail from Crawltipede head and body");
                    }
                    // Switching off or entering multiplayer must leave manual controls.
                    Runtime.PillarAssistEnabled=false;player.controlLeft=true;
                    Runtime.BeforeMoonLordMovement(player);
                    check(player.controlLeft,"disabled pillar automation preserves manual input");
                    Runtime.PillarAssistEnabled=true;
                    int net=Main.netMode;Main.netMode=1;player.controlLeft=true;player.controlUseItem=false;
                    Runtime.BeforeMoonLordMovement(player);Runtime.BeforeItemCheck(player);
                    check(player.controlLeft && !player.controlUseItem,"pillar automation does not move or fire in multiplayer (weapon "+weapon+", pillar "+type+")");
                    Main.netMode=net;
                }
                CheckPillarProjectiles(check,oldTick);
                CheckPillarWaves(check,oldTick);
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-pillar.ini");
                Runtime.PillarAssistEnabled=true;Runtime.Save();Runtime.PillarAssistEnabled=false;Runtime.Load();
                check(Runtime.PillarAssistEnabled,"pillar automation saves independently using the existing settings file");
            }
            finally
            {
                Main.npc=oldNpcs;Main.projectile=oldShots;Main.player[Main.myPlayer]=oldPlayer;Main.rand=oldRandom;
                Main.ItemDropSolver=oldDropSolver;Main.BestiaryTracker=oldBestiary;
                ContentSamples.NpcBestiaryCreditIdsByNpcNetIds=oldCredits;
                Main.ActiveWorldFileData=oldWorld;Main.combatText=oldText;Main.gore=oldGore;Main.gamePaused=paused;
                Runtime.MoonLordAssistEnabled=oldMoon;Runtime.CultistAssistEnabled=oldCultist;Runtime.PillarAssistEnabled=oldPillar;
                NPC.ShieldStrengthTowerSolar=solar;NPC.ShieldStrengthTowerVortex=vortex;NPC.ShieldStrengthTowerNebula=nebula;NPC.ShieldStrengthTowerStardust=stardust;
                tickField.SetValue(null,oldTick);Runtime.ConfigOverride=oldConfig;
            }
        }

        private static void ExportNativeCombatNumbers()
        {
            var world=Main.ActiveWorldFileData;
            var enemies=new List<string> { "GameMode,NPC_ID,LifeMax,ContactDamage,Defense,Width,Height,AIStyle,NoGravity,NoTileCollide,InvulnerableDefault" };
            try
            {
                foreach(int mode in new[]{0,1,2})
                {
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=mode };
                    foreach(int id in new[]{439,440,454,455,459,517,422,507,493,412,413,414,415,416,417,418,419,516,518,519,425,426,427,428,429,420,421,423,424,402,403,404,405,406,407,409,410,411})
                    {
                        var npc=new NPC();npc.SetDefaults(id);
                        enemies.Add(String.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10}",
                            mode,id,npc.lifeMax,npc.damage,npc.defense,npc.width,npc.height,npc.aiStyle,npc.noGravity,npc.noTileCollide,npc.dontTakeDamage));
                    }
                }
                File.WriteAllLines(AssistTests.FixturePath("native-enemy-numbers.csv"),enemies);
                var shots=new List<string> { "Projectile_ID,Width,Height,ExtraUpdates,UpdatesPerGameFrame,DefaultLifetimeUpdates,AIStyle,TileCollide,ReflectibleIfFriendly" };
                foreach(int id in new[]{464,465,466,467,468,490,593,537,538,539,573,574,575,576,577,578,579,580,581,596,984,985,611})
                {
                    var shot=new Projectile();shot.SetDefaults(id);shot.friendly=true;shot.hostile=false;shot.active=true;shot.damage=100;
                    shots.Add(String.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6},{7},{8}",
                        id,shot.width,shot.height,shot.extraUpdates,shot.extraUpdates+1,shot.timeLeft,shot.aiStyle,shot.tileCollide,shot.CanBeReflected()));
                }
                File.WriteAllLines(AssistTests.FixturePath("native-projectile-numbers.csv"),shots);
            }
            finally { Main.ActiveWorldFileData=world; }
        }

        private static void CheckPillarProjectiles(Action<bool,string> check,int oldTick)
        {
            foreach(int projectile in new[]{575,573,576,577,581,580,537,538})
            foreach(int side in new[]{-1,1})
            {
                Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                var player=Main.LocalPlayer;player.Bottom=new Vector2(980,ArenaHeight(65));player.velocity=Vector2.Zero;
                player.releaseJump=true;player.jump=0;player.wingTime=player.wingTimeMax;
                var boss=new NPC();boss.SetDefaults(projectile==580?422:projectile==537?493:507);
                boss.whoAmI=1;boss.active=true;boss.life=10000;boss.Center=player.Center+new Vector2(700,-150);Main.npc[1]=boss;
                var shot=Main.projectile[0];shot.SetDefaults(projectile);shot.active=true;shot.damage=70;
                shot.Center=player.Center+new Vector2(side*460,-80);shot.velocity=new Vector2(-side*7,1f);
                shot.ai[0]=projectile==573?100:Main.myPlayer;
                if(projectile==538) {shot.ai[0]=6f;shot.alpha=0;shot.velocity=new Vector2(-side*5f,-4f);}
                if(projectile==580) { shot.ai[0]=(float)Math.Atan2(80,-side*460);shot.ai[1]=31; }
                if(projectile==537)
                {
                    var source=new NPC();source.SetDefaults(411);source.whoAmI=20;source.active=true;
                    source.Center=shot.Center;source.damage=0;Main.npc[20]=source;
                    shot.ai[1]=20;shot.velocity=Vector2.Normalize(player.Center-shot.Center);shot.localAI[0]=5;
                }
                var planner=new MoonLordMovement();var move=new MoonLordMovement.Move();int hits=0;
                for(int tick=0;tick<120;tick++)
                {
                    Main.gamePaused=false;
                    bool ground=MoonLordMovement.IsGrounded(player);
                    var stats=player.GetWingStats(player.wingsLogic);
                    player.accRunSpeed=ground?6f:Math.Max(6f,stats.AccRunSpeedOverride);
                    player.runAcceleration=0.12f*(ground?1f:stats.AccRunAccelerationMult);
                    player.controlLeft=player.controlRight=player.controlJump=player.controlDown=false;
                    planner.ObservePillar(player,boss,new CultistTerrain(player));
                    planner.CultistLandingHeight=ArenaHeight(65)-player.height*0.5f;
                    move=planner.Plan(player,boss,player.Center+new Vector2(-side*240,-80),move,new MoonLordArena(player),1);
                    StepNativeCultistPilot(player,move);Main.gamePaused=true;
                    if(!shot.active)break;
                    for(int sub=0;sub<=shot.extraUpdates && shot.active;sub++)
                    {
                        shot.AI();if(!shot.active)break;
                        Vector2 allowed=shot.tileCollide?Collision.TileCollision(shot.position,shot.velocity,shot.width,shot.height,true,true):shot.velocity;
                        shot.position+=allowed;
                        if(Vector2.DistanceSquared(allowed,shot.velocity)>0.01f)
                        {
                            if(projectile==538) {shot.ai[0]=6f;shot.alpha=0;shot.velocity=new Vector2(-side*5f,-4f);}
                if(projectile==580) { shot.position+=shot.velocity;shot.velocity=Vector2.Zero; }
                            else shot.active=false;
                        }
                        if(projectile==580 && (shot.frameCounter==0 || shot.oldPos[0]==Vector2.Zero))
                        {
                            for(int p=shot.oldPos.Length-1;p>0;p--)shot.oldPos[p]=shot.oldPos[p-1];shot.oldPos[0]=shot.position;
                        }
                        bool damages=projectile!=537 || shot.localAI[0]>30f;
                        if(damages && shot.Colliding(shot.Hitbox,player.Hitbox))hits++;
                        if(--shot.timeLeft<=0)shot.active=false;
                    }
                }
                check(hits==0,"native pillar projectile "+projectile+" from side "+side+" is evaded with native movement (contacts "+hits+")");
            }
        }
    }
}
