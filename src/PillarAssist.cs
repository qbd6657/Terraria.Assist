using System;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;

namespace TerrariaAssist
{
    internal static class PillarRules
    {
        internal const float AcquisitionRadius=2200f;
        internal const float ShieldHomeRange=640f;
        internal const float ShieldPursuitRange=1550f;
        internal const float CleanupRadius=1800f;
        internal static float BattleDistance(Vector2 player,Vector2 pillar)
        {
            Vector2 gap=player-pillar;
            // Platform changes need more vertical room than a horizontal chase.
            return Math.Abs(gap.X)+Math.Max(0f,Math.Abs(gap.Y)-160f)*0.65f;
        }

        internal static float ShieldDistance(Vector2 player,Vector2 pillar)
        {
            // A local descent can expose the defenders underneath a shelf.
            // Bound the chase around the pillar without binding it to a floor.
            Vector2 gap=player-pillar;
            return Math.Abs(gap.X)+Math.Max(0f,Math.Abs(gap.Y)-480f)*0.65f;
        }

        internal static bool IsPillar(int type)
        { return type==517 || type==422 || type==507 || type==493; }
        internal static int Family(int type)
        {
            if(type>=412 && type<=419 || type==516 || type==518 || type==519)return 517;
            if(type>=425 && type<=429)return 422;
            if(type==420 || type==421 || type==423 || type==424)return 507;
            if(type>=402 && type<=411)return 493;
            return IsPillar(type)?type:0;
        }
        internal static bool IsCleanupDefender(NPC npc,NPC site)
        {
            return npc!=null && site!=null && Family(npc.type)==site.type && !IsPillar(npc.type) &&
                Vector2.DistanceSquared(npc.Center,site.Center)<=CleanupRadius*CleanupRadius;
        }
        internal static int Shield(NPC pillar)
        {
            switch(pillar.type)
            {
                case 517:return NPC.ShieldStrengthTowerSolar;
                case 422:return NPC.ShieldStrengthTowerVortex;
                case 507:return NPC.ShieldStrengthTowerNebula;
                case 493:return NPC.ShieldStrengthTowerStardust;
            }
            return 0;
        }
        internal static bool Weapon(Item item)
        { return CombatLoadout.Supported(item); }
        internal static bool Targetable(NPC npc,NPC pillar)
        {
            if(npc==null || !npc.active || npc.life<=0 || npc.dontTakeDamage || npc.friendly || npc.townNPC)return false;
            if(IsPillar(npc.type))return npc==pillar && npc.ai[2]!=1f && Shield(pillar)==0;
            // Use the native weak points: Crawltipede tail and Milkyway Weaver head.
            if(npc.type==412 || npc.type==413 || npc.type==403 || npc.type==404)return false;
            return MoonLordMovement.AmbientHostile(npc);
        }
        internal static bool IsChargingNebulaSphere(NPC npc)
        { return npc.type==NPCID.NebulaBeast && npc.ai[2]==1f && npc.ai[1]>=0f && npc.ai[1]<30f; }

        internal static float Priority(NPC npc)
        {
            switch(npc.type)
            {
                case 421:return npc.ai[0]==5f?30000f:1700f;
                case 420:return 1600f;
                case 425:return 1500f;
                case 426:return 1250f;
                case 427:return 950f;
                case 428:return 350f;
                case 418:return npc.ai[0]==1f || npc.ai[0]==2f?1500f:1000f;
                case 417:return npc.ai[0]==6f?1400f:800f;
                case 419:return npc.reflectsProjectiles?1400f:900f;
                case 414:return 1200f;
                case NPCID.NebulaBeast:return IsChargingNebulaSphere(npc)?2350f:1250f;
                case 407:return 1350f;
                case 409:return 3500f;
                case 410:return 2200f;
                case 411:return 1150f;
                case 405:return 850f;
                case 406:return 400f;
                case 402:return 1000f;
                default:return 650f;
            }
        }
        // The installed Crawltipede AI checks these exact five columns and 16 rows.
        internal static bool SolarSupport(Vector2 center)
        { float floor;return SolarSupportFloor(center,out floor); }
        internal static bool SolarSupportFloor(Vector2 center,out float floor)
        {
            floor=0f;
            int x=(int)(center.X/16f),y=(int)(center.Y/16f);
            for(int column=x-2;column<=x+2;column++)
            for(int row=y;row<=y+15;row++)
                if(WorldGen.InWorld(column,row,2) && WorldGen.SolidTile2(column,row)) { floor=row*16f;return true; }
            return false;
        }
        internal static float StrikeDistance(Vector2 point,NPC pillar)
        { return Vector2.Distance(point,pillar.Hitbox.ClosestPointInRect(point)); }

        internal static bool InPillar(Player player,NPC pillar,Vector2 center)
        {
            Vector2 offset=center-pillar.Center;
            return Math.Abs(offset.X)<=MathHelper.Clamp(pillar.width*0.24f,16f,38f) &&
                Math.Abs(offset.Y)<(player.height+pillar.height)*0.5f-12f;
        }

        internal static bool CloseStrike(Player player,NPC pillar,Vector2 origin)
        {
            Item item=player.HeldItem;
            float gap=StrikeDistance(origin,pillar);
            if(item.type!=ItemID.TerraBlade)
            {
                Vector2 aim;
                return gap<=Math.Min(168f,CombatLoadout.Reach(player)*0.72f) &&
                    CombatLoadout.TryAim(player,pillar,null,origin,out aim,true);
            }
            // Terra Blade spawns independent projectiles 984 and 985.
            // 984 is the attached sword arc, with native owner line of sight.
            float scale=player.GetAdjustedItemScale(item);
            if(gap>94f*1.6f*scale ||
                !CombatGeometry.ClearPath(origin,pillar.Hitbox.ClosestPointInRect(origin)))return false;
            int direction=pillar.Center.X<origin.X?-1:1;
            float axis=direction>0?0f:MathHelper.Pi;
            Vector2 swing=origin-new Vector2(direction,0f);
            for(int frame=1;frame<18;frame++)
            {
                float progress=frame/18f;
                float rotation=MathHelper.Pi*direction*(progress+1f)+axis+MathHelper.TwoPi/25f*direction;
                float reach=94f*(1f+progress*0.6f)*scale;
                if(pillar.Hitbox.IntersectsConeSlowMoreAccurate(swing,reach,rotation,MathHelper.PiOver4))return true;
                float trail=1f-MathHelper.Clamp((progress-0.3f)/0.2f,0f,1f);
                if(trail>0f && pillar.Hitbox.IntersectsConeSlowMoreAccurate(swing,reach,
                    rotation-MathHelper.PiOver4*direction*trail,MathHelper.PiOver4))return true;
            }
            return false;
        }

        internal static bool TryAim(Player player,NPC npc,out Vector2 aim)
        {
            aim=Vector2.Zero;
            if(player.HeldItem.type==ItemID.TerraBlade)
            {
                if(CultistTerraBlade.TryEnemyAim(player,npc,null,out aim))return true;
                if(!IsPillar(npc.type) || npc.dontTakeDamage || !CloseStrike(player,npc,player.MountedCenter))return false;
                aim=npc.Center;
                if(Vector2.DistanceSquared(aim,player.MountedCenter)<4f)aim.X+=16f*player.direction;
                return true;
            }
            return CombatLoadout.TryAim(player,npc,null,player.MountedCenter,out aim);
        }
    }

    public static partial class Runtime
    {
        public static bool PillarAssistEnabled;
        private static readonly MoonLordMovement pillarMovement=new MoonLordMovement();
        private static readonly CombatPosition pillarApproach=new CombatPosition();
        private static readonly CombatPosition pillarReturnRoute=new CombatPosition();
        private static readonly CombatPosition pillarSearchRoute=new CombatPosition();
        private static int lastSearchShield=-1,lastShieldProgress,searchStarted,nextSearch;
        private static Vector2 searchOrigin;
        private static Vector2? previousSearchStand;
        private static NPC initialSearchTarget,progressEnemy;
        private static int progressLife;
        private static Vector2 pursuitOrigin;
        private static readonly PillarRoomExit pillarRoomExit=new PillarRoomExit();
        private static readonly PillarShore pillarShore=new PillarShore();
        private static double pillarGoalPeakMs,pillarPlanPeakMs;
        private static NPC pillarBoss,pillarTarget,pillarDying;
        // Data-only anchor; never inserted into Main.npc or made active.
        private static readonly NPC pillarSite=new NPC();
        private static bool pillarCleanup, pillarFinishing,pillarReturning,pillarSearching;
        private static int pillarCleanupQuiet;
        private static Terraria.IO.WorldFileData pillarWorld;
        private static MoonLordArena pillarArena;
        private static CultistTerrain pillarTerrain;
        private static Vector2 pillarProbe,pillarAim,pillarLastPosition;
        private static Vector2? pillarCombatGround;
        private static float pillarLandingLeft,pillarLandingRight,pillarLandingFeet;
        private static bool pillarHasLanding,pillarTerrainRecovery;
        private static MoonLordMovement.Move pillarMove;
        private static int pillarActiveTick=-100,pillarAimTick=-100,pillarTerrainTick,pillarHealTick,pillarTraceTick,pillarGroundCheckTick;
        private static readonly CombatMovementSample[] pillarMotionTrace=new CombatMovementSample[45];
        private static int pillarMotionNext,pillarMotionCount;

        private static void BeforePillarMovement(Player player)
        {
            if(!PillarAssistEnabled || !PillarRules.Weapon(player.HeldItem) || Main.netMode!=0 ||
                player!=Main.LocalPlayer || !Playable() || player.ghost)
            { ClearPillarSession();return; }
            if(pillarWorld!=Main.ActiveWorldFileData)ClearPillarSession();
            if(!BossCombatContext(player))
            {pillarActiveTick=pillarAimTick=-100;ResetPillarSearch();pillarMovement.CancelRoute();pillarMovement.ResetPillarSteering();return;}
            bool automatic=CanControlBossMovement(player) && !player.shimmering;
            float acquisition=PillarRules.AcquisitionRadius;
            bool relocated=pillarBoss!=null && Vector2.DistanceSquared(player.Center,pillarLastPosition)>640f*640f;
            bool manualExit=!automatic && pillarBoss!=null &&
                Vector2.DistanceSquared(player.Center,pillarBoss.Center)>acquisition*acquisition;
            if(relocated || manualExit)ClearPillarSession();
            pillarLastPosition=player.Center;

            // Acquisition range selects a new pillar. An active dodge cannot
            // release a live fight simply by crossing that same threshold.
            NPC nearest=IsTrackedPillarAlive()?pillarBoss:null;
            if(nearest==null)
            {
                float distance=acquisition*acquisition;
                foreach(NPC npc in Main.npc)
                {
                    if(npc==null || !npc.active || npc.life<=0 || !PillarRules.IsPillar(npc.type) || npc.ai[2]==1f)continue;
                    float range=Vector2.DistanceSquared(player.Center,npc.Center);
                    if(range>=distance)continue;
                    distance=range;nearest=npc;
                }
            }
            bool started=nearest!=null && nearest!=pillarBoss;
            if(nearest==null)
            {
                if(!pillarCleanup)
                {
                    if(pillarBoss==null ||
                        (pillarBoss.type==pillarSite.type && pillarBoss.active && pillarBoss.life>0 && pillarBoss.ai[2]!=1f))
                    { ClearPillarSession();return; }
                    pillarCleanup=true;pillarCleanupQuiet=0;pillarDying=pillarBoss;pillarBoss=null;
                    pillarRoomExit.Clear();
                    pillarMovement.CancelRoute();pillarMove=default(MoonLordMovement.Move);
                }
                if(Vector2.DistanceSquared(player.Center,pillarSite.Center)>2200f*2200f)
                { ClearPillarSession();return; }
                if(HasPillarRemnants() || automatic && (player.wet || PillarTerrain.InLiquid(player,player.Center)))
                    pillarCleanupQuiet=0;
                else
                {
                    // Watch for remaining split spawns without claiming
                    // movement, even if a death animation or shot lingers.
                    pillarApproach.Clear();pillarReturnRoute.Clear();pillarMovement.CancelRoute();
                    pillarRoomExit.Clear();pillarTarget=null;pillarActiveTick=pillarAimTick=-100;
                    bool dying=pillarDying!=null && pillarDying.active && pillarDying.type==pillarSite.type && pillarDying.ai[2]==1f;
                    if(!dying && ++pillarCleanupQuiet>=120)ClearPillarSession();
                    return;
                }
            }
            if(started)
            {
                pillarBoss=nearest;pillarDying=null;pillarCleanup=false;pillarFinishing=pillarReturning=false;pillarWorld=Main.ActiveWorldFileData;
                pillarSite.type=nearest.type;pillarSite.width=nearest.width;pillarSite.height=nearest.height;pillarSite.Center=nearest.Center;
                pillarTarget=null;pillarArena=null;pillarTerrain=null;
                pillarMovement.CancelRoute();pillarMovement.ResetPillarSteering();pillarMove=default(MoonLordMovement.Move);
                pillarCombatGround=null;pillarGroundCheckTick=unchecked(ticks-180);
                pillarGoalPeakMs=pillarPlanPeakMs=0d;
                pillarMotionNext=pillarMotionCount=0;pillarHealTick=ticks;pillarTraceTick=unchecked(ticks-120);
                pillarHasLanding=pillarTerrainRecovery=false;
                pillarApproach.Clear();pillarReturnRoute.Clear();pillarShore.Clear();ResetPillarSearch();
            }
            if(pillarBoss!=null)pillarSite.Center=pillarBoss.Center;
            bool finish=IsPillarFinishPhase(pillarBoss);
            if(finish!=pillarFinishing)
            {
                pillarFinishing=finish;
                pillarApproach.Clear();pillarReturnRoute.Clear();
                pillarMovement.CancelRoute();
            }
            Vector2? expected=pillarMovement.ExpectedCenter(1);
            pillarActiveTick=ticks;
            if(unchecked(ticks-pillarHealTick)>=0 && TryMoonLordHeal(player))pillarHealTick=unchecked(ticks+30);
            MoonLordMovement.Move shoreMove;
            if(automatic && pillarShore.TryMove(player,ticks,out shoreMove))
            {
                pillarApproach.Clear();pillarReturnRoute.Clear();pillarMovement.CancelRoute();ResetPillarSearch();
                pillarMove=shoreMove;
                ApplyBossMovement(player,shoreMove);
                TracePillarFight(player,true,pillarShore.Goal);
                return;
            }
            if(pillarArena==null || unchecked(ticks-pillarTerrainTick)>=60 ||
                Vector2.DistanceSquared(player.Center,pillarProbe)>192f*192f)
            {
                pillarArena=new MoonLordArena(player);pillarTerrain=new CultistTerrain(player,pillarTerrain);
                pillarProbe=player.Center;pillarTerrainTick=ticks;
            }
            if(pillarTerrain!=null && pillarTerrain.HasLane)
            {pillarHasLanding=true;pillarLandingLeft=pillarTerrain.Left;pillarLandingRight=pillarTerrain.Right;pillarLandingFeet=pillarTerrain.Feet;}
            pillarMovement.ObservePillar(player,pillarSite.type,pillarTerrain);
            bool clearingShield=!pillarCleanup && !finish;
            if(clearingShield && unchecked(ticks-pillarGroundCheckTick)>=180)
            {
                pillarGroundCheckTick=ticks;
                if(!pillarCombatGround.HasValue || (!CombatGeometry.Supported(pillarCombatGround.Value+new Vector2(0f,player.height*0.5f)) ||
                    PillarTerrain.InLiquid(player,pillarCombatGround.Value)))
                    pillarCombatGround=CombatPosition.FindPillarCombatGround(player,pillarBoss);
            }
            Vector2 battleCenter=pillarSite.Center;
            float reach=CombatLoadout.Reach(player);
            float usualRange=clearingShield?PillarRules.ShieldHomeRange:
                MathHelper.Clamp(reach+240f,740f,1140f);
            float separation=clearingShield?PillarRules.ShieldDistance(player.Center,battleCenter):
                PillarRules.BattleDistance(player.Center,battleCenter);
            const float returnMargin=72f;
            Vector2 engagementGoal=player.Center;
            long goalStart=System.Diagnostics.Stopwatch.GetTimestamp();
            bool approaching=automatic && clearingShield && !pillarSearchRoute.Active && separation<=PillarRules.ShieldPursuitRange &&
                pillarApproach.EngageDefenders(player,pillarSite,ticks,PillarRules.ShieldPursuitRange,false,out engagementGoal);
            bool pursuing=approaching || automatic && clearingShield &&
                separation>usualRange && separation<=PillarRules.ShieldPursuitRange && pillarApproach.HasLocalShot(player);
            Vector2 searchGoal;
            pillarSearching=TryPillarSearchGoal(player,automatic && clearingShield,
                pursuing || separation<=usualRange,out searchGoal);
            bool onOffensive=pillarSearching || pursuing;
            bool returning=clearingShield && !onOffensive && separation>(usualRange-(pillarReturning?returnMargin:0f));
            if(returning!=pillarReturning)
            {
                pillarReturning=returning;
                pillarReturnRoute.Clear();
                if(!clearingShield)pillarApproach.Clear();
                pillarMovement.CancelRoute();
            }
            if(automatic)
            {
                pillarMovement.PillarLandingBottom=pillarArena.HasPlatforms?pillarArena.LowestFloor:
                    pillarHasLanding?pillarLandingFeet:0f;
                pillarMovement.PillarLandingLeft=pillarHasLanding?pillarLandingLeft:0f;
                pillarMovement.PillarLandingRight=pillarHasLanding?pillarLandingRight:0f;
                pillarMovement.PillarLeavingLane=false;pillarMovement.CombatApproachActive=false;
                pillarMovement.PillarFollowingWaypoint=null;
                pillarMovement.PillarEngaging=false;
                pillarMovement.PillarObjectiveAdvance=finish;
                pillarMovement.PillarFinishing=finish;
                pillarMovement.PillarReturning=pillarReturning;
                pillarMovement.PillarBattleRange=pillarCleanup?0f:onOffensive?PillarRules.ShieldPursuitRange:usualRange;
                pillarMovement.PillarBattleCenter=battleCenter;
                pillarMovement.PillarHoldingGround=clearingShield;
                Vector2 goal;
                if(finish)goal=PillarFinishGoal(player);
                else if(pillarSearching)
                {
                    pillarMovement.PillarEngaging=true;
                    goal=FollowPillarApproach(player,searchGoal,pillarSearchRoute);
                }
                else if(approaching)
                {
                    pillarMovement.PillarEngaging=true;
                    goal=FollowPillarApproach(player,engagementGoal,pillarApproach);
                }
                else if(pillarReturning)goal=PillarReturnGoal(player,pillarCombatGround??battleCenter);
                else goal=clearingShield?PillarLandingGoal(player):PillarCombatGoal(player);
                Vector2 recovery=Vector2.Zero;
                pillarMovement.PillarRecoveringTerrain=clearingShield && !pillarMovement.PillarLeavingLane && TryPillarRecoveryGoal(player,out recovery);
                if(pillarMovement.PillarRecoveringTerrain)goal=recovery;
                pillarMovement.PillarDescending=clearingShield && !approaching && !pillarSearching && !pillarReturning &&
                    !pillarMovement.PillarRecoveringTerrain && goal.Y>player.Center.Y+8f && !MoonLordMovement.IsGrounded(player);
                pillarMovement.PillarObjectiveAdvance|=pillarMovement.PillarRecoveringTerrain;
                pillarMovement.PillarNavFlight=pillarMovement.PillarRecoveringTerrain || pillarMovement.PillarObjectiveAdvance && (!pillarMovement.PillarLeavingLane || pillarMovement.CombatApproachActive) &&
                    (goal.Y<player.Center.Y-20f || !CombatGeometry.ClearBodyPath(player,player.Center,goal));
                pillarMovement.CultistRitualStaging=pillarMovement.PillarRecoveringTerrain || !pillarCleanup && PillarRules.Shield(pillarBoss)>0 && pillarSite.type!=517 && goal.Y<player.Center.Y-16f;
                pillarMovement.CultistPreferredDirection=Math.Sign(goal.X-player.Center.X);
                pillarMovement.CultistLandingHeight=pillarArena.LandingGoal(player,true).Y;
                long planStart=System.Diagnostics.Stopwatch.GetTimestamp();
                pillarMove=pillarMovement.Plan(player,pillarSite,goal,pillarMove,pillarArena,started?0:1);
                double toMilliseconds=1000d/System.Diagnostics.Stopwatch.Frequency;
                pillarGoalPeakMs=Math.Max(pillarGoalPeakMs,(planStart-goalStart)*toMilliseconds);
                pillarPlanPeakMs=Math.Max(pillarPlanPeakMs,(System.Diagnostics.Stopwatch.GetTimestamp()-planStart)*toMilliseconds);
                ApplyBossMovement(player,pillarMove);
            }
            else {pillarShore.Clear();pillarMovement.CancelRoute();pillarMovement.ResetPillarSteering();}
            pillarMotionTrace[pillarMotionNext]=CaptureCombatMovement(player,pillarMovement,pillarMove,automatic,expected);
            pillarMotionNext=(pillarMotionNext+1)%pillarMotionTrace.Length;
            pillarMotionCount=Math.Min(pillarMotionCount+1,pillarMotionTrace.Length);
            TracePillarFight(player,automatic);
        }

        private static void ClearPillarSession()
        {
            pillarBoss=pillarTarget=pillarDying=null;pillarCleanup=pillarFinishing=pillarReturning=false;pillarApproach.Clear();pillarReturnRoute.Clear();
            pillarRoomExit.Clear();pillarShore.Clear();ResetPillarSearch();pillarWorld=null;pillarTerrainRecovery=pillarHasLanding=false;pillarActiveTick=pillarAimTick=-100;
            pillarMovement.CancelRoute();
        }
        private static void ResetPillarSearch()
        {
            lastSearchShield=-1;pillarSearching=false;previousSearchStand=null;initialSearchTarget=progressEnemy=null;
            pillarSearchRoute.Clear();
        }

        private static bool TryPillarSearchGoal(Player player,bool enabled,bool canStart,out Vector2 goal)
        {
            goal=player.Center;
            if(!enabled)
            {
                if(lastSearchShield>=0)ResetPillarSearch();
                return false;
            }

            int shield=PillarRules.Shield(pillarBoss);
            if(shield!=lastSearchShield)
            {
                lastSearchShield=shield;lastShieldProgress=nextSearch=ticks;
                if(pillarSearchRoute.Active)
                {
                    previousSearchStand=searchOrigin;
                    pillarSearchRoute.Clear();pillarMovement.CancelRoute();
                }
                return false;
            }

            // Damage and following a real attack route are progress even while the shield count is unchanged.
            NPC enemy=pillarApproach.Active?pillarApproach.Target:pillarTarget;
            if(PillarRules.Targetable(enemy,null) && PillarRules.Family(enemy.type)==pillarSite.type)
            {
                if(enemy!=progressEnemy)
                {
                    progressEnemy=enemy;progressLife=enemy.life;pursuitOrigin=player.Center;
                }
                else if(enemy.life<progressLife || pillarApproach.Active &&
                    Vector2.DistanceSquared(player.Center,pursuitOrigin)>80f*80f)
                {
                    lastShieldProgress=ticks;progressLife=enemy.life;pursuitOrigin=player.Center;
                }
            }
            const int stalled=300;
            int idle=unchecked(ticks-lastShieldProgress);
            if(idle<stalled || unchecked(ticks-nextSearch)<0 || !canStart && !pillarSearchRoute.Active)return false;

            NPC nearby=NearbyPillarDefender(player,pillarSearchRoute.Active?initialSearchTarget:null);
            if(pillarSearchRoute.Active)
            {
                if(nearby==null && unchecked(ticks-searchStarted)<260 &&
                    pillarSearchRoute.FollowPillarSearchRoute(player,ticks,out goal))return true;

                previousSearchStand=searchOrigin;
                pillarSearchRoute.Clear();pillarMovement.CancelRoute();
                nextSearch=unchecked(ticks+(nearby==null?150:100));
                return false;
            }

            if(nearby!=null && idle<stalled+120)return false;
            if(!pillarSearchRoute.FindPillarSearchRoute(player,pillarSite.Center,previousSearchStand))
            {
                nextSearch=unchecked(ticks+120);
                return false;
            }

            searchOrigin=player.Center;searchStarted=ticks;initialSearchTarget=nearby;
            pillarApproach.Clear();pillarMovement.CancelRoute();
            return pillarSearchRoute.FollowPillarSearchRoute(player,ticks,out goal);
        }

        private static NPC NearbyPillarDefender(Player player,NPC ignored)
        {
            foreach(NPC npc in Main.npc)
            {
                if(npc==null || npc==ignored || npc.type==414 || PillarRules.Family(npc.type)!=pillarSite.type ||
                    !PillarRules.Targetable(npc,null) || Vector2.DistanceSquared(player.Center,npc.Center)>240f*240f)
                    continue;
                Vector2 aim;
                if(PillarRules.TryAim(player,npc,out aim))return npc;
            }
            return null;
        }

        private static bool IsTrackedPillarAlive()
        {
            return pillarBoss!=null && pillarBoss.active && pillarBoss.life>0 &&
                pillarBoss.type==pillarSite.type && pillarBoss.ai[2]!=1f &&
                pillarBoss.whoAmI>=0 && pillarBoss.whoAmI<Main.npc.Length && Main.npc[pillarBoss.whoAmI]==pillarBoss;
        }

        private static Vector2 PillarReturnGoal(Player player,Vector2 destination)
        {
            pillarMovement.PillarObjectiveAdvance=true;
            Vector2 waypoint;
            if(pillarReturnRoute.ReturnToward(player,pillarBoss,destination,ticks,out waypoint))
                return FollowPillarApproach(player,waypoint,pillarReturnRoute);

            Vector2 goal=PillarLandingGoal(player);
            float dx=destination.X-player.Center.X;
            goal.X=player.Center.X+MathHelper.Clamp(dx,-360f,360f);
            if(Math.Abs(dx)<160f && destination.Y<player.Center.Y-160f &&
                CombatMobility.CanRise(player,112f,player.wingTime,player.velocity.Y))
            {
                Vector2 up=player.Center-new Vector2(0f,112f);
                if(CombatGeometry.ClearBodyPath(player,player.Center,up))goal=up;
            }
            return goal;
        }

        private static bool PillarSessionActive()
        { return pillarWorld==Main.ActiveWorldFileData && (pillarCleanup || pillarBoss!=null && pillarBoss.active && pillarBoss.life>0 && PillarRules.IsPillar(pillarBoss.type)); }
        private static bool CleanupEnemy(NPC npc)
        { return PillarRules.IsCleanupDefender(npc,pillarSite); }
        private static bool HasPillarRemnants()
        {
            foreach(NPC npc in Main.npc)
                if(CleanupEnemy(npc) && PillarRules.Targetable(npc,null))return true;
            return false;
        }
        private static Vector2 PillarLandingGoal(Player player,bool useRememberedLane=true)
        {
            if(MoonLordMovement.IsGrounded(player))return player.Center;
            int column=(int)(player.Center.X/16f),first=(int)(player.Bottom.Y/16f);
            for(int row=first;row<=first+60;row++)
            {
                if(!WorldGen.InWorld(column,row,10))continue;
                Tile tile=Main.tile[column,row];
                if(tile==null || !tile.nactive() || !(TileID.Sets.Platforms[tile.type] || Main.tileSolid[tile.type] && !Main.tileSolidTop[tile.type]))continue;
                Vector2 stand=new Vector2(player.Center.X,row*16f-player.height*0.5f);
                if(!PillarTerrain.InLiquid(player,stand))return stand;
                break;
            }
            // Use the remembered surface only when it is still below us.
            if(useRememberedLane && pillarHasLanding && pillarLandingFeet>player.Bottom.Y)
            {
                Vector2 stand=new Vector2(MathHelper.Clamp(player.Center.X,pillarLandingLeft+48f,pillarLandingRight-48f),pillarLandingFeet-player.height*0.5f);
                if(!PillarTerrain.InLiquid(player,stand))return stand;
            }
            // A fight can start in midair after teleporting. The entry height
            // is only a search anchor until an actual surface is found.
            return player.Center+new Vector2(0f,160f);
        }

        private static bool IsPillarFinishPhase(NPC pillar)
        {
            return pillar!=null && pillar.active && pillar.life>0 && pillar.ai[2]!=1f &&
                PillarRules.IsPillar(pillar.type) && PillarRules.Shield(pillar)==0;
        }

        private static Vector2 PillarFinishGoal(Player player)
        {
            pillarMovement.PillarLeavingLane=true;
            Vector2 landing=PillarLandingGoal(player,false);
            bool grounded=MoonLordMovement.IsGrounded(player);
            bool inside=PillarRules.InPillar(player,pillarBoss,player.Center);
            bool close=PillarRules.CloseStrike(player,pillarBoss,player.MountedCenter);
            if(inside && close && grounded)return player.Center;
            if(!grounded && close && Math.Abs(landing.X-player.Center.X)<1f &&
                CombatGeometry.Supported(landing+new Vector2(0f,player.height*0.5f)) &&
                CombatGeometry.ClearBodyPath(player,player.Center,landing) &&
                (PillarRules.InPillar(player,pillarBoss,landing) ||
                    player.wingTime<CombatMobility.Reserve(player,0.20f)))return landing;

            Vector2 goal;
            if(pillarApproach.FinishPillar(player,pillarBoss,ticks,out goal))
                return FollowPillarApproach(player,goal,pillarApproach);
            if(close)return grounded?player.Center:landing;
            // Stage on a reachable surface before attempting a larger ascent.
            return PillarReturnGoal(player,pillarBoss.Center);
        }

        private static Vector2 FollowPillarApproach(Player player,Vector2 goal,CombatPosition approach)
        {
            pillarMovement.PillarObjectiveAdvance=true;
            pillarMovement.PillarLeavingLane=true;
            pillarMovement.CombatApproachActive=true;
            pillarMovement.PillarFollowingWaypoint=approach.FollowingWaypoint;
            pillarMovement.PillarLandingBottom=Math.Max(pillarMovement.PillarLandingBottom,approach.Landing.Y+player.height*0.5f);
            return goal;
        }

        private static bool TryPillarRecoveryGoal(Player player,out Vector2 goal)
        {
            goal=player.Center;
            if(!pillarHasLanding || player.wingsLogic<=0)return false;
            Vector2 below=PillarLandingGoal(player);
            if(Math.Abs(below.X-player.Center.X)<1f && below.Y>=player.Center.Y && below.Y-player.Center.Y<=448f &&
                CombatGeometry.Supported(below+new Vector2(0f,player.height*0.5f)) &&
                CombatGeometry.ClearBodyPath(player,player.Center,below) &&
                !PillarTerrain.InLiquid(player,below))
            {
                pillarTerrainRecovery=false;return false;
            }
            float bottom=pillarMovement.PillarLandingBottom>0f?pillarMovement.PillarLandingBottom:pillarLandingFeet;
            float x=MathHelper.Clamp(player.Center.X,pillarLandingLeft+48f,pillarLandingRight-48f);
            bool outside=player.Center.X<pillarLandingLeft+16f || player.Center.X>pillarLandingRight-16f;
            if(MoonLordMovement.IsGrounded(player) || !outside && player.Bottom.Y<=bottom)
            {pillarTerrainRecovery=false;return false;}
            if(!pillarTerrainRecovery && !outside && player.Bottom.Y<=bottom+16f)return false;
            pillarTerrainRecovery=true;
            // Regain height beside the ledge before translating over its lip.
            // Keep the objective fixed on a verified surface, not the boss height.
            int col=(int)(x/16f),row=(int)(bottom/16f);
            if(!WorldGen.InWorld(col,row,2) || Main.tile[col,row]==null || !Main.tile[col,row].nactive())bottom=pillarLandingFeet;
            float y=Math.Min(player.Center.Y,bottom-80f-player.height*0.5f);
            // Hold clearance during the horizontal leg; do not descend into the
            // side of the ledge or wall while trying to return to its landing side.
            for(int rise=0;rise<=384;rise+=16)
            {
                Vector2 corner=new Vector2(player.Center.X,y-rise),across=new Vector2(x,y-rise);
                if(!CombatGeometry.ClearBodyPath(player,player.Center,corner) || !CombatGeometry.ClearBodyPath(player,corner,across))continue;
                goal=player.Center.Y>corner.Y+16f?corner:across;
                return true;
            }
            goal=new Vector2(x,y);
            return true;
        }

        private static Vector2 PillarCombatGoal(Player player)
        {
            Vector2 goal;
            if(pillarRoomExit.Goal(player,ticks,out goal))
            {
                pillarMovement.PillarObjectiveAdvance=pillarMovement.PillarLeavingLane=
                    pillarMovement.CombatApproachActive=pillarMovement.PillarEngaging=true;
                return goal;
            }
            if(pillarApproach.EngageDefenders(player,pillarSite,ticks,
                PillarRules.CleanupRadius,true,out goal))
            {
                pillarMovement.PillarEngaging=true;
                return FollowPillarApproach(player,goal,pillarApproach);
            }
            pillarMovement.PillarLeavingLane=true;
            return PillarLandingGoal(player,false);
        }

        internal static NPC ChoosePillarTarget(Player player,NPC pillar)
        {
            if(IsPillarFinishPhase(pillar))
            {
                Vector2 aim;
                bool canHitPillar=PillarRules.Targetable(pillar,pillar) && PillarRules.TryAim(player,pillar,out aim);
                NPC immediate=FindPillarInterception(player,pillar);
                if(immediate!=null && (!canHitPillar ||
                    !PillarRules.CloseStrike(player,pillar,player.MountedCenter) ||
                    immediate.type==421 && immediate.ai[0]==5f))return immediate;
                return canHitPillar?pillar:FindPillarPressureTarget(player,pillar);
            }
            NPC selected=null;float best=float.NegativeInfinity;
            foreach(NPC npc in Main.npc)
            {
                if(!PillarRules.Targetable(npc,pillar) || pillar==null && !CleanupEnemy(npc))continue;
                float range=Vector2.Distance(player.Center,npc.Center);
                Vector2 relative=npc.velocity-player.velocity,delta=npc.Center-player.Center;
                float time=relative.LengthSquared()<0.001f?0f:MathHelper.Clamp(-Vector2.Dot(delta,relative)/relative.LengthSquared(),0f,25f);
                float closest=(delta+relative*time).Length();
                bool urgent=npc!=pillar && (range<(npc.width+player.width)*0.5f+24f ||
                    time<=10f && closest<(npc.width+player.width)*0.5f+24f);
                float score=npc==pillar?1800f:PillarRules.Priority(npc)+(urgent?4000f:0f)+(PillarRules.Family(npc.type)==(pillar==null?pillarSite.type:pillar.type)?300f:0f);
                score-=range*1.5f;if(npc==pillarTarget)score+=100f;
                if(pillar==null && PillarRules.CloseStrike(player,npc,player.MountedCenter))score+=540f;
                Vector2 aim;
                bool wave=player.HeldItem.type==ItemID.TerraBlade && !urgent;
                if(score+(wave?480f:0f)<=best || !PillarRules.TryAim(player,npc,out aim))continue;
                if(wave)score+=PillarWaveGroupValue(player,npc,aim);
                if(score<=best)continue;
                selected=npc;best=score;
            }
            return selected;
        }

        private static float PillarWaveGroupValue(Player player,NPC primary,Vector2 aim)
        {
            Vector2 axis=aim-player.RotatedRelativePoint(player.MountedCenter);
            if(axis.LengthSquared()<1f)return 0f;
            axis.Normalize();
            int hits=0;
            foreach(NPC enemy in Main.npc)
            {
                if(enemy==primary || !PillarRules.Targetable(enemy,null) || pillarCleanup && !CleanupEnemy(enemy))continue;
                Vector2 offset=enemy.Center-player.MountedCenter;
                float forward=Vector2.Dot(axis,offset);
                if(forward<0f || forward>CultistTerraBlade.ShotRange ||
                    (offset-axis*forward).Length()>enemy.Size.Length()*0.5f+96f)continue;
                if(!CultistTerraBlade.CanShareEnemyShot(player,enemy,axis))continue;
                if(++hits==3)break;
            }
            return hits*160f;
        }

        private static NPC FindPillarPressureTarget(Player player,NPC pillar)
        {
            // Keep navigating toward the pillar. Use otherwise idle swings to
            // remove pressure and regain an opening rather than chasing an add.
            NPC selected=null;
            float best=float.NegativeInfinity;
            Vector2 toPillar=pillar.Center-player.Center;
            float axisLength=toPillar.Length();
            Vector2 axis=axisLength>1f?toPillar/axisLength:Vector2.Zero;
            foreach(NPC enemy in Main.npc)
            {
                if(enemy==pillar || !PillarRules.Targetable(enemy,pillar) || enemy.damage<=0)continue;
                Vector2 gap=enemy.Center-player.Center;
                float distance=gap.Length();
                if(distance>Math.Min(680f,CombatLoadout.Reach(player)))continue;
                Vector2 relative=enemy.velocity-player.velocity;
                Vector2 bounds=(enemy.Size+player.Size)*0.5f+new Vector2(24f);
                bool closing=MoonLordMovement.SweptHit(gap,gap+relative*36f,bounds);
                float forward=Vector2.Dot(gap,axis);
                bool onApproach=forward>0f && forward<axisLength && (gap-axis*forward).LengthSquared()<=160f*160f;
                bool shooter=enemy.type==420 || PillarRules.IsChargingNebulaSphere(enemy) || enemy.type==424 || enemy.type==425 || enemy.type==411 || enemy.type==409;
                bool defender=PillarRules.Family(enemy.type)==pillar.type;
                if(!closing && !onApproach && !defender && distance>288f)continue;
                float score=PillarRules.Priority(enemy)*0.3f-distance+(closing?520f:0f)+(onApproach?260f:0f)+(shooter?200f:0f)+(defender?60f:0f);
                if(enemy==pillarTarget)score+=65f;
                Vector2 aim;
                if(score<=best || !PillarRules.TryAim(player,enemy,out aim))continue;
                selected=enemy;
                best=score;
            }
            return selected;
        }

        private static NPC FindPillarInterception(Player player,NPC pillar)
        {
            NPC immediate=null;
            float earliest=11f;
            foreach(NPC enemy in Main.npc)
            {
                if(enemy==pillar || !PillarRules.Targetable(enemy,pillar) || enemy.damage<=0)continue;
                Vector2 delta=enemy.Center-player.Center,relative=enemy.velocity-player.velocity;
                if(delta.LengthSquared()>320f*320f)continue;
                Vector2 bounds=(enemy.Size+player.Size)*0.5f+new Vector2(8f);
                bool attached=enemy.type==421 && enemy.ai[0]==5f;
                if(!attached && !MoonLordMovement.SweptHit(delta,delta+relative*10f,bounds))continue;
                float eta=attached || relative.LengthSquared()<0.01f?0f:
                    MathHelper.Clamp(-Vector2.Dot(delta,relative)/relative.LengthSquared(),0f,10f);
                Vector2 aim;
                if(eta>=earliest || !PillarRules.TryAim(player,enemy,out aim))continue;
                immediate=enemy;
                earliest=eta;
            }
            return immediate;
        }

        private static bool TryPillarAttack(Player player)
        {
            if(pillarActiveTick!=ticks || !PillarAssistEnabled || !BossCombatContext(player) || !PillarRules.Weapon(player.HeldItem) ||
                player.controlUseItem || player.controlUseTile || player.mouseInterface || worldRightClaimed || FishingActive ||
                player.altFunctionUse!=0 || player.itemAnimation!=0 || player.itemTime!=0 || !PillarSessionActive())return false;
            pillarTarget=ChoosePillarTarget(player,pillarBoss);Vector2 aim;
            if(pillarTarget==null || !PillarRules.TryAim(player,pillarTarget,out aim))return false;
            pillarAim=aim;pillarAimTick=ticks;ApplyBossAttack(player,aim,true);
            return true;
        }
        private static void TracePillarFight(Player player,bool automatic,Vector2? shore=null)
        {
            if(unchecked(ticks-pillarTraceTick)<120)return;
            pillarTraceTick=ticks;
            Vector2 aim;
            bool canHit=pillarBoss!=null && PillarRules.Targetable(pillarBoss,pillarBoss) && PillarRules.TryAim(player,pillarBoss,out aim);
            Vector2 goal=shore??(automatic?pillarMovement.LastGoal:player.Center);
            WriteCombatLog("pillar-combat.log",String.Format(CultureInfo.InvariantCulture,
                "{0:O} tick={1} pillar={2} shield={3} phase={4} hp={5} canHitPillar={6} target={7} weapon={8} risk={9:0.0} pos={10:0},{11:0} goal={12:0},{13:0} pillarPos={14:0},{15:0} auto={16} approach={17} engaging={24} grounded={25} invulnerable={18} move={19},{20} breakthrough={21} returning={22} distance={23:0} battleRange={26:0} closeStrike={27} overlap={28} goalPeakMs={29:0.0} planPeakMs={30:0.0} reusedPlans={31} solarFloors={32}/{33} budgetStops={34} wet={35} shore={36} pursuit={37} searching={38}\r\n",
                DateTime.Now,ticks,pillarSite.type,pillarCleanup?0:PillarRules.Shield(pillarBoss),
                pillarCleanup?"cleanup":pillarFinishing?"finish":"shield",pillarBoss==null?0:pillarBoss.life,canHit,
                pillarTarget==null || !pillarTarget.active?0:pillarTarget.type,player.HeldItem.type,pillarMovement.LastProjectedRisk,
                player.Center.X,player.Center.Y,goal.X,goal.Y,pillarSite.Center.X,pillarSite.Center.Y,automatic,pillarApproach.Active,
                pillarBoss!=null && pillarBoss.dontTakeDamage,
                automatic?pillarMove.Direction:0,automatic && pillarMove.Jump,
                pillarFinishing && !canHit && pillarTarget!=null && pillarTarget!=pillarBoss,pillarReturning,
                PillarRules.BattleDistance(player.Center,pillarSite.Center),
                automatic && pillarMovement.PillarEngaging,MoonLordMovement.IsGrounded(player),pillarMovement.PillarBattleRange,
                pillarFinishing && pillarBoss!=null && PillarRules.CloseStrike(player,pillarBoss,player.MountedCenter),
                pillarFinishing && pillarBoss!=null && player.Hitbox.Intersects(pillarBoss.Hitbox),
                pillarGoalPeakMs,pillarPlanPeakMs,pillarMovement.PillarReusedPlans,
                pillarMovement.SolarFloorSearchCount,pillarMovement.SolarFloorQueries,pillarMovement.PillarBudgetStops,player.wet,shore.HasValue,
                pillarApproach.Target!=null && pillarApproach.Target.active?pillarApproach.Target.type:0,automatic && pillarSearching));
            pillarGoalPeakMs=pillarPlanPeakMs=0d;
        }

        private static bool TryPillarAim(Player player,out Vector2 aim)
        {
            aim=pillarAim;
            return pillarActiveTick==ticks && PillarAssistEnabled && BossCombatContext(player) && PillarRules.Weapon(player.HeldItem) &&
                PillarSessionActive() && pillarTarget!=null && pillarTarget.active && unchecked(ticks-pillarAimTick)<=6 && PillarRules.TryAim(player,pillarTarget,out aim);
        }
        private static void RecordPillarDamage(int damage,Player player,PlayerDeathReason reason)
        {
            if(!PillarAssistEnabled || !PillarSessionActive() || player!=Main.LocalPlayer || unchecked(ticks-pillarActiveTick)>2)return;
            var report=new StringBuilder();Entity attacker;
            report.AppendFormat(CultureInfo.InvariantCulture,"{0:O} tick={1} damage={2} pillar={3} shield={4}",DateTime.Now,ticks,damage,pillarSite.type,pillarCleanup?0:PillarRules.Shield(pillarBoss));
            if(reason.TryGetCausingEntity(out attacker))report.Append(" source="+(attacker is NPC?"npc="+((NPC)attacker).type:attacker is Projectile?"shot="+((Projectile)attacker).type:"entity"));
            report.AppendLine();
            AppendCombatMovement(report,pillarMotionTrace,pillarMotionNext,pillarMotionCount);
            WriteCombatLog("pillar-hits.log",report.ToString());
        }
        private static void WriteCombatLog(string name,string text)
        {
            try { File.AppendAllText(Path.Combine(Path.GetDirectoryName(ConfigPath),name),text); }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
        }
    }
}
