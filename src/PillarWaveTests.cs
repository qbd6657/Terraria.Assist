using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class MoonLordTests
    {
        private static void CheckPillarWaves(Action<bool,string> check,int oldTick)
        {
            var tickField=typeof(Runtime).GetField("ticks",BindingFlags.NonPublic|BindingFlags.Static);
            var damage=typeof(Projectile).GetMethod("Damage_PVE",BindingFlags.NonPublic|BindingFlags.Instance);
            foreach(int kind in new[]{517,422,507,493})
            foreach(int weapon in new[]{ItemID.TerraBlade,ItemID.SolarEruption})
            foreach(int side in new[]{-1,1})
            {
                string focusedKind=Environment.GetEnvironmentVariable("TERRARIA_ASSIST_PILLAR_KIND");
                string focusedWeapon=Environment.GetEnvironmentVariable("TERRARIA_ASSIST_PILLAR_WEAPON");
                if(!String.IsNullOrEmpty(focusedKind) && focusedKind!=kind.ToString())continue;
                if(!String.IsNullOrEmpty(focusedWeapon) && focusedWeapon!=weapon.ToString())continue;
                Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                Main.rand=new Terraria.Utilities.UnifiedRandom(8817+kind+weapon+side);
                Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=0 };
                var player=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,
                    maxFallSpeed=10f,maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                typeof(Player).GetProperty("talkNPC").SetValue(player,-1,null);
                var wings=new Item();wings.SetDefaults(ItemID.SteampunkWings);player.wingsLogic=wings.wingSlot;
                var stats=player.GetWingStats(player.wingsLogic);player.wingTime=player.wingTimeMax=stats.FlyTime;
                player.inventory[0].SetDefaults(weapon);player.Bottom=new Vector2(1050,ArenaHeight(65));Main.player[Main.myPlayer]=player;
                var pillar=new NPC();pillar.SetDefaults(kind);pillar.whoAmI=1;pillar.active=true;
                pillar.Center=player.Center+new Vector2(side*380,-130);pillar.life=pillar.lifeMax=30000;pillar.dontTakeDamage=true;Main.npc[1]=pillar;
                NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=100;
                int[] types=kind==517?new[]{418,419,417,415,416,518,412}:
                    kind==422?new[]{425,426,427,428,429}:kind==507?new[]{420,421,423,424}:new[]{405,407,411,409,410,402};
                int incoming=0,attacks=0,kills=0,first=-1,pillarHits=0;
                var history=new List<string>();
                var focusedTrace=new List<string>();
                string firstDetail="";
                for(int tick=0;tick<1560;tick++)
                {
                    Main.gamePaused=false;tickField.SetValue(null,oldTick+tick+1);
                    player.controlLeft=player.controlRight=player.controlJump=player.controlDown=player.controlUseItem=false;
                    player.itemAnimation=Math.Max(0,player.itemAnimation-1);player.itemTime=Math.Max(0,player.itemTime-1);
                    bool grounded=MoonLordMovement.IsGrounded(player);
                    player.accRunSpeed=grounded?6f:Math.Max(6f,stats.AccRunSpeedOverride);
                    player.runAcceleration=0.12f*(grounded?1f:stats.AccRunAccelerationMult);
                    if(tick%90==0 && tick/90<types.Length)
                    {
                        int index=20+tick/90;
                        var npc=new NPC();npc.SetDefaults(types[tick/90]);npc.whoAmI=index;npc.active=true;npc.target=player.whoAmI;
                        npc.Center=player.Center+new Vector2((tick/90%2==0?-side:side)*420f,npc.noGravity?-120f:0f);
                        npc.Center=new Vector2(MathHelper.Clamp(npc.Center.X,180f,Main.maxTilesX*16f-180f),Math.Max(180f,npc.Center.Y));
                        if(npc.type==412)npc.Center=player.Center+new Vector2(side*600f,-700f);
                        if(npc.type==402)npc.Center=player.Center+new Vector2(side*600f,-180f);
                        if(npc.type==418) { npc.ai[0]=1f;npc.ai[2]=-side*8f;npc.ai[3]=2f; }
                        if(npc.type==405 || npc.type==421)npc.ai[0]=1f;
                        Main.npc[index]=npc;
                    }
                    if(tick==720)
                    {
                        NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=0;
                        pillar.dontTakeDamage=false;
                    }
                    Runtime.BeforeMoonLordMovement(player);
                    var move=new MoonLordMovement.Move { Direction=player.controlLeft?-1:player.controlRight?1:0,Jump=player.controlJump,Drop=player.controlDown };
                    StepNativeCultistPilot(player,move);
                    player.lastVisualizedSelectedItem=player.HeldItem.Clone();
                    int before=Main.projectile.Count(p=>p.active && p.friendly);
                    player.ItemCheck();if(Main.projectile.Count(p=>p.active && p.friendly)>before)attacks++;
                    player.controlUseItem=false;
                    var forecast=(MoonLordMovement)typeof(Runtime).GetField("pillarMovement",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
                    NPC selenian=Main.npc.FirstOrDefault(n=>n.active && n.type==419);
                    history.Add(tick+" pos="+player.Center+" v="+player.velocity+" move="+move.Direction+","+move.Jump+","+move.Drop+
                        " wing="+player.wingTime+" risk="+forecast.LastProjectedRisk+
                        (String.IsNullOrEmpty(focusedKind)?"":" NPC "+String.Join(" ; ",Main.npc.Where(n=>n.active && (n.type==409 || n.type==410)).Select(n=>n.type+" hp="+n.life+" p="+n.Center+" v="+n.velocity+" ai="+String.Join(",",n.ai))))+
                        (selenian==null?"":" selenian="+selenian.Center+" v="+selenian.velocity+" state="+selenian.ai[2]+" hit="+selenian.justHit));
                    if(history.Count>25)history.RemoveAt(0);
                    if(!String.IsNullOrEmpty(focusedKind))focusedTrace.Add(history[history.Count-1]);
                    Main.gamePaused=true;
                    foreach(NPC npc in Main.npc)
                    {
                        if(!npc.active || npc==pillar)continue;
                        if(!WorldGen.InWorld((int)(npc.Center.X/16f),(int)(npc.Center.Y/16f),4))
                        { npc.active=false;continue; }
                        for(int immune=0;immune<npc.immune.Length;immune++)if(npc.immune[immune]>0)npc.immune[immune]--;
                        npc.AI();npc.justHit=false;if(!npc.active)continue;
                        if(!npc.noGravity)npc.velocity.Y=Math.Min(10f,npc.velocity.Y+(npc.type==425 && npc.ai[2]==1f?0.1f:0.3f));
                        StepNativeNpcCollision(npc);
                        Rectangle bounds=npc.Hitbox;
                        if(npc.type==417 && npc.ai[0]==6f && npc.ai[3]>0f && npc.ai[3]<4f)
                            bounds=new Rectangle((int)npc.Center.X-50,(int)npc.Center.Y-50,100,100);
                        if(npc.damage>0 && bounds.Intersects(player.Hitbox))
                        { incoming++;if(first<0) { first=tick;firstDetail=" npc="+npc.type+" at="+npc.Center+" "+String.Join(" | ",history); } }
                    }
                    foreach(Projectile shot in Main.projectile)
                    {
                        if(!shot.active)continue;
                        for(int sub=0;sub<=shot.extraUpdates && shot.active;sub++)
                        {
                            for(int immune=0;immune<shot.localNPCImmunity.Length;immune++)if(shot.localNPCImmunity[immune]>0)shot.localNPCImmunity[immune]--;
                            int lifeBefore=player.statLife;
                            shot.AI();
                            if(player.statLife<lifeBefore)
                            { incoming++;if(first<0) { first=tick;firstDetail=" native explosion="+shot.type+" "+String.Join(" | ",history); } }
                            if(!shot.active)break;
                            Vector2 allowed=shot.tileCollide?Collision.TileCollision(shot.position,shot.velocity,shot.width,shot.height,true,true):shot.velocity;
                            shot.position+=allowed;
                            if(Vector2.DistanceSquared(allowed,shot.velocity)>0.01f)
                            {
                                if(shot.type==580) { shot.position+=shot.velocity;shot.velocity=Vector2.Zero; }
                                else shot.active=false;
                            }
                            if(shot.type==580 && (shot.frameCounter==0 || shot.oldPos[0]==Vector2.Zero))
                            {
                                for(int p=shot.oldPos.Length-1;p>0;p--)shot.oldPos[p]=shot.oldPos[p-1];shot.oldPos[0]=shot.position;
                            }
                            if(shot.friendly && !shot.hostile && shot.damage>0 && shot.active)
                            {
                                var alive=Main.npc.Where(n=>n.active && n!=pillar).ToArray();
                                int previous=pillar.life;damage.Invoke(shot,new object[]{shot.Hitbox,1f});
                                if(pillar.life<previous)pillarHits++;
                                kills+=alive.Count(n=>!n.active || n.life<=0);
                            }
                            bool damages=shot.type!=537 || shot.localAI[0]>30f;
                            if(shot.active && shot.hostile && shot.damage>0 && damages && shot.Colliding(shot.Hitbox,player.Hitbox))
                            { incoming++;if(first<0) { first=tick;firstDetail=" shot="+shot.type+" at="+shot.Center+" "+String.Join(" | ",history); } }
                            if(--shot.timeLeft<=0)shot.active=false;
                        }
                    }
                }
                if(focusedTrace.Count>0)File.WriteAllLines(AssistTests.FixturePath("pillar-wave-"+kind+"-"+weapon+"-"+side+".txt"),focusedTrace);
                check(attacks>=8 && kills>0,"continuous pillar "+kind+" with weapon "+weapon+" side "+side+
                    " uses native attacks and kills (attacks "+attacks+", kills "+kills+", pillar hits "+pillarHits+")");
                check(incoming==0,"continuous native pillar "+kind+" weapon "+weapon+" side "+side+
                    " has zero contacts ("+incoming+", first "+first+")"+firstDetail);
                check(player.Bottom.Y<=ArenaHeight(79)+48f,"continuous pillar "+kind+" with weapon "+weapon+" side "+side+" retains a recoverable landing area (feet "+player.Bottom.Y+", goal "+((MoonLordMovement)typeof(Runtime).GetField("pillarMovement",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)).LastGoal+
                    ", active "+typeof(Runtime).GetField("pillarActiveTick",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)+", pillar "+pillar.active+","+pillar.life+","+pillar.ai[2]+")");
                check(pillarHits>0,"continuous pillar "+kind+" with weapon "+weapon+" side "+side+" damages the native pillar after shield break (hits "+pillarHits+")"+
                    (pillarHits>0?"":" at "+player.Center+" wing="+player.wingTime+" dead="+player.dead+" grav="+player.gravDir+" pillar="+pillar.Center+
                        " goal="+typeof(Runtime).GetMethod("PillarCombatGoal",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{player})+
                        " canMove="+typeof(Runtime).GetMethod("CanMoveBossPlayer",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{player})+
                        " pillarState="+pillar.active+","+pillar.dontTakeDamage+","+pillar.ai[2]+" advance="+((MoonLordMovement)typeof(Runtime).GetField("pillarMovement",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)).PillarObjectiveAdvance+
                        " floor="+Main.tile[82,144].active()+","+Main.tile[82,144].type+","+Main.tile[82,144].frameY+","+Main.tileSolid[TileID.Platforms]+","+Main.tileSolidTop[TileID.Platforms]+" HISTORY "+String.Join(" | ",history)));
            }
        }

        private static void StepNativeNpcCollision(NPC npc)
        {
            Vector2 intended=npc.velocity;
            Vector2 allowed=npc.noTileCollide?intended:Collision.TileCollision(npc.position,intended,npc.width,npc.height,false);
            npc.collideX=allowed.X!=intended.X;npc.collideY=allowed.Y!=intended.Y;
            npc.oldPosition=npc.position;npc.oldVelocity=intended;npc.oldDirection=npc.direction;
            npc.position+=allowed;
            if(npc.collideX)npc.velocity.X=0f;
            if(npc.collideY)npc.velocity.Y=0f;
        }
    }
}
