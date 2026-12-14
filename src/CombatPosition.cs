using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerrariaAssist
{
    // A short route to a supported attack position. The route can leave the
    // current platform, descend around a cliff, or cross above an obstruction.
    internal sealed class CombatPosition
    {
        private Vector2[] route;
        private Vector2 landing;
        private int next,planned,weapon;
        private int lastPillarSearch, pillarSearchWeapon;
        private bool searchedPillar, searchedFinish;
        private bool returning, dryRoute, searchedDetour, cleanupFlight;
        private int lastDetourSearch;
        private NPC engagement, firingFromHere;
        private readonly NPC[] defenders = new NPC[5];
        private readonly float[] defenderRanks = new float[5];
        private readonly HashSet<int> engagementColumns = new HashSet<int>();
        private NPC target;
        private Vector2 targetAt;
        private Vector2 ritualCenter;
        internal bool Active { get { return route!=null && next<route.Length; } }
        internal NPC Target { get { return target; } }
        internal Vector2 Landing { get { return landing; } }
        internal Vector2? FollowingWaypoint { get { return Active && next+1<route.Length?(Vector2?)route[next+1]:null; } }
        internal void Clear() { route=null;target=null;engagement=null;firingFromHere=null;next=0;dryRoute=cleanupFlight=false; }
        private bool ClearLeg(Player p,Vector2 from,Vector2 to)
        { return dryRoute ? PillarTerrain.ClearDryPath(p,from,to) : CombatGeometry.ClearBodyPath(p,from,to); }

        internal bool Goal(Player p,NPC enemy,int tick,out Vector2 goal,bool searchAboveGround=false)
        {
            goal=p.Center;
            if(enemy==null || !enemy.active || enemy.life<=0){Clear();return false;}
            if(returning || target!=enemy || weapon!=p.HeldItem.type || Vector2.DistanceSquared(enemy.Center,targetAt)>96f*96f || unchecked(tick-planned)>=30)
            { Clear();target=enemy;weapon=p.HeldItem.type;targetAt=enemy.Center;planned=tick;returning=false;Find(p,enemy,searchAboveGround); }
            return Follow(p,tick,out goal,searchAboveGround);
        }

        internal bool FiringGoal(Player p,NPC enemy,int tick,Predicate<Vector2> canFire,out Vector2 goal)
        {
            bool sameTarget=target==enemy && weapon==p.HeldItem.type;
            bool moved=Vector2.DistanceSquared(enemy.Center,targetAt)>96f*96f;
            if(!sameTarget || unchecked((uint)(tick-planned))>=(moved?24u:Active?90u:60u))
            {
                Clear();target=enemy;weapon=p.HeldItem.type;targetAt=enemy.Center;planned=tick;
                Vector2 muzzleOffset=p.MountedCenter-p.Center;
                Vector2[] path=PillarTerrain.FindDetour(p,enemy.Center,delegate(Vector2 stand)
                {
                    if(!canFire(stand+muzzleOffset))return float.PositiveInfinity;
                    float separation=Vector2.Distance(stand,enemy.Hitbox.ClosestPointInRect(stand));
                    return Math.Max(0f,120f-separation)*1.5f;
                },minimumStandCost:0f);
                if(path!=null){route=path;landing=path[path.Length-1];dryRoute=true;}
            }
            return Follow(p,tick,out goal,true,true);
        }

        internal bool RitualGoal(Player p,NPC boss,Vector2 center,int tick,out Vector2 goal)
        {
            if(target!=boss || weapon!=p.HeldItem.type || unchecked((uint)(tick-planned))>=(Active?70u:26u) ||
                Vector2.DistanceSquared(boss.Center,targetAt)>32f*32f ||
                Vector2.DistanceSquared(center,ritualCenter)>24f*24f)
            {
                Clear();target=boss;weapon=p.HeldItem.type;targetAt=boss.Center;ritualCenter=center;planned=tick;
                FindRitualRoute(p,boss,center);
            }
            return Follow(p,tick,out goal,true,true,center);
        }

        private void FindRitualRoute(Player p,NPC boss,Vector2 center)
        {
            float best=Single.PositiveInfinity;
            float reach=CombatLoadout.Reach(p);
            Vector2 originOffset=p.MountedCenter-p.Center;
            int playerCol=(int)(p.Center.X/16f),bossCol=(int)(boss.Center.X/16f);
            int top=(int)(Math.Min(p.Bottom.Y,boss.Center.Y)/16f)-10;
            int bottom=(int)(Math.Max(p.Bottom.Y,boss.Center.Y)/16f)+27;
            int first=Math.Max(playerCol-52,bossCol-52),last=Math.Min(playerCol+52,bossCol+52);
            for(int col=first;col<=last;col+=2)
            for(int row=top;row<=bottom;row++)
            {
                Vector2 feet=new Vector2(col*16f+8f,row*16f);
                Vector2 point=feet-new Vector2(0f,p.height*0.5f);
                if(Vector2.DistanceSquared(point,center)<328f*328f ||
                    Vector2.DistanceSquared(point,p.Center)>900f*900f ||
                    Vector2.Distance(point,boss.Hitbox.ClosestPointInRect(point))>reach ||
                    Vector2.Distance(p.Center,point)>=best || !CombatGeometry.Supported(feet) ||
                    Collision.SolidCollision(point-p.Size*0.5f,p.width,p.height) ||
                    Collision.LavaCollision(point-p.Size*0.5f,p.width,p.height))continue;
                if(!CultistTerraBlade.HasRitualAngleFrom(p,boss,point+originOffset))continue;
                float cost=Math.Abs(point.Y-p.Center.Y)*0.08f;
                RouteToEngagement(p,point,ref best,cost,center);
            }
            if(Active)return;

            // A low airborne opening is useful if the ritual sits just below
            // a platform and no standing position can hit the real cultist.
            float bearing=(float)Math.Atan2(boss.Center.Y-center.Y,boss.Center.X-center.X);
            foreach(float radius in new[]{350f,420f,540f,680f})
            foreach(float turn in new[]{0f,-0.28f,0.28f,-0.58f,0.58f,-0.95f,0.95f,-1.3f,1.3f})
            {
                Vector2 point=center+(bearing+turn).ToRotationVector2()*radius;
                if(!WorldGen.InWorld((int)(point.X/16f),(int)(point.Y/16f),10) ||
                    Collision.SolidCollision(point-p.Size*0.5f,p.width,p.height) ||
                    !CultistTerraBlade.HasRitualAngleFrom(p,boss,point+originOffset))continue;
                RouteToEngagement(p,point,ref best,120f,center);
            }
        }

        private static bool RitualLeg(Vector2 start,Vector2 end,Vector2 center)
        {
            Vector2 from=start-center,delta=end-start;
            float length=delta.LengthSquared();
            if(length<0.01f)return true;
            if(from.LengthSquared()<315f*315f)
                return Vector2.Dot(from,delta)>=0f;
            float along=MathHelper.Clamp(-Vector2.Dot(from,delta)/length,0f,1f);
            return (from+delta*along).LengthSquared()>=315f*315f;
        }

        internal bool FinishPillar(Player p,NPC pillar,int tick,out Vector2 goal)
        {
            if(returning || target!=pillar || weapon!=p.HeldItem.type ||
                Vector2.DistanceSquared(targetAt,pillar.Center)>80f*80f || unchecked(tick-planned)>=30)
            {
                if(!CanSearchPillar(p,tick,true))return Follow(p,tick,out goal,true,true);
                Clear();target=pillar;targetAt=pillar.Center;weapon=p.HeldItem.type;planned=tick;returning=false;
                FindPillarStrikePosition(p,pillar);
            }
            return Follow(p,tick,out goal,true,true);
        }

        private bool CanSearchPillar(Player p,int tick,bool finish)
        {
            if(searchedPillar && searchedFinish==finish && pillarSearchWeapon==p.HeldItem.type &&
                unchecked((uint)(tick-lastPillarSearch))<16u)return false;
            searchedPillar=true;searchedFinish=finish;pillarSearchWeapon=p.HeldItem.type;lastPillarSearch=tick;
            return true;
        }

        private void FindPillarStrikePosition(Player p,NPC pillar)
        {
            float best=Single.PositiveInfinity;
            bool hasOverlapGround=false;
            int baseRow=(int)(p.Bottom.Y/16f);
            Vector2 offset=p.MountedCenter-p.Center;
            // Use the pillar hitbox as the objective. Nearby floors and
            // platforms can provide a standing position inside it.
            int center=(int)(pillar.Center.X/16f);
            int edge=(int)Math.Ceiling(pillar.width/32f);
            var columns=new HashSet<int> { center };
            for(int col=center-46;col<=center+46;col+=2)columns.Add(col);
            for(int side=-1;side<=1;side+=2)
                for(int distance=1;distance<=7;distance++)
                    columns.Add(center+side*(edge+distance));
            for(int side=-1;side<=1;side+=2)columns.Add((int)(p.Center.X/16f)+side);
            var support=new List<Vector2>();
            foreach(int col in columns)
            {
                float x=col*16f+8f;
                if(Math.Abs(x-p.Center.X)>1400f)continue;
                for(int row=baseRow-38;row<=baseRow+39;row++)
                {
                    Vector2 point=new Vector2(x,row*16f-p.height*0.5f);
                    if(!CombatGeometry.Supported(point+new Vector2(0f,p.height*0.5f)) ||
                        Collision.SolidCollision(point-p.Size*0.5f,p.width,p.height) ||
                        PillarTerrain.InLiquid(p,point))continue;
                    float distance=PillarRules.StrikeDistance(point,pillar);
                    if(distance<=580f)support.Add(point);
                    bool close=PillarRules.CloseStrike(p,pillar,point+offset);
                    bool overlap=close && PillarRules.InPillar(p,pillar,point);
                    if(hasOverlapGround && !overlap)continue;
                    float cost=StrikePositionCost(point,pillar,close,overlap);
                    if(Vector2.Distance(p.Center,point)+cost>=best)continue;
                    Vector2 aim;
                    if(!close && !CanAttack(p,pillar,point+offset,out aim))continue;
                    float previous=best;
                    RouteToEngagement(p,point,ref best,cost,dry:true);
                    if(overlap && best<previous)hasOverlapGround=true;
                }
            }
            if(hasOverlapGround || p.wingsLogic<=0)return;

            Vector2 staging=Vector2.Zero;
            float stagingCost=Single.PositiveInfinity;
            for(int side=-1;side<=1;side++)
            for(int inset=28;inset<=76;inset+=24)
            {
                Vector2 point=new Vector2(pillar.Center.X+side*18f,pillar.Hitbox.Bottom+p.height*0.5f-inset);
                if(!PillarRules.InPillar(p,pillar,point) || !PillarRules.CloseStrike(p,pillar,point+offset))continue;
                Vector2 refuge;
                if(!FindAirLanding(p,point,support,260f,480f,out refuge))continue;
                float rise=refuge.Y-point.Y;
                float cost=StrikePositionCost(point,pillar,true,true)+rise*1.2f;
                float previous=best;
                RouteToEngagement(p,point,ref best,cost,dry:true);
                if(best<previous)landing=refuge;

                // If the current approach is too low on wing energy, route
                // to a usable launch site beside the column and try from there.
                float launchCost=Vector2.Distance(p.Center,refuge)+cost;
                if(launchCost>=stagingCost || Vector2.DistanceSquared(p.Center,refuge)<16f*16f ||
                    !CombatMobility.CanRise(p,rise,p.wingTimeMax*0.8f,0f))continue;
                staging=refuge;stagingCost=launchCost;
            }
            if(best>=840f && stagingCost<Single.PositiveInfinity)
                RouteToEngagement(p,staging,ref best,530f,dry:true);
        }

        private static bool FindAirLanding(Player p,Vector2 strike,List<Vector2> floors,float horizontal,float vertical,out Vector2 landing)
        {
            landing=p.Center;
            float best=Single.PositiveInfinity;
            foreach(Vector2 floor in floors)
            {
                Vector2 delta=floor-strike;
                if(delta.Y<12f || delta.Y>vertical || Math.Abs(delta.X)>horizontal)continue;
                float score=Math.Abs(delta.X)*1.4f+delta.Y;
                if(score>=best)continue;
                if(!PillarTerrain.ClearDryPath(p,strike,floor))
                {
                    var clearOverFloor=new Vector2(floor.X,strike.Y);
                    if(!PillarTerrain.ClearDryPath(p,strike,clearOverFloor) ||
                        !PillarTerrain.ClearDryPath(p,clearOverFloor,floor))continue;
                }
                best=score;landing=floor;
            }
            return best<Single.PositiveInfinity;
        }

        private static float StrikePositionCost(Vector2 point,NPC pillar,bool close,bool overlap)
        {
            float gap=PillarRules.StrikeDistance(point,pillar);
            return overlap?Math.Abs(point.X-pillar.Center.X)*1.8f:
                close?840f+gap*1.6f:1110f+gap*2.1f;
        }

        internal bool FindPillarSearchRoute(Player p,Vector2 pillar,Vector2? previousStand)
        {
            Clear();
            Vector2 start=p.Center;
            Func<Vector2,float> scoreStand=point=>
            {
                Vector2 change=point-start;
                float distance=PillarRules.ShieldDistance(point,pillar);
                if(Math.Abs(change.X)+Math.Abs(change.Y)*0.6f<224f || distance>PillarRules.ShieldPursuitRange-64f)
                    return Single.PositiveInfinity;

                float score=Math.Abs(Math.Abs(change.X)-480f)*1.6f+Math.Abs(change.Y)*0.45f+
                    Math.Max(0f,distance-480f)*0.90f;
                if(previousStand.HasValue)
                    score+=Math.Max(0f,420f-Vector2.Distance(point,previousStand.Value))*1.6f;
                for(int side=-1;side<=1;side+=2)
                {
                    var space=new Vector2(side*64f,0f);
                    if(CombatGeometry.Supported(point+space+new Vector2(0f,p.height*0.5f)) &&
                        PillarTerrain.ClearDryPath(p,point,point+space))score-=52f;
                }
                return score;
            };

            float best=Single.PositiveInfinity;
            int baseRow=(int)(p.Bottom.Y/16f);
            for(int offset=480;offset>=224;offset-=32)
                for(int side=-1;side<=1;side+=2)
                {
                    float x=(float)Math.Round((start.X+offset*side)/16f)*16f;
                    for(int row=baseRow-18;row<=baseRow+22;row++)
                    {
                        if(!WorldGen.InWorld((int)(x/16f),row,10))continue;
                        Vector2 feet=new Vector2(x,row*16f);
                        Vector2 point=feet-new Vector2(0f,p.height*0.5f);
                        if(!CombatGeometry.Supported(feet) || !PillarTerrain.ClearDryPath(p,point,point))continue;
                        RouteToEngagement(p,point,ref best,scoreStand(point),dry:true);
                    }
                }
            if(Active)return true;

            Vector2[] detour=PillarTerrain.FindDetour(p,start,scoreStand);
            if(detour!=null)Consider(p,null,detour,ref best,dry:true);
            return Active;
        }

        internal bool FollowPillarSearchRoute(Player p,int tick,out Vector2 goal)
        {
            if(Active && Vector2.DistanceSquared(p.Center,landing)<32f*32f)Clear();
            return Follow(p,tick,out goal,true);
        }

        internal bool ReturnToward(Player p,NPC pillar,Vector2 destination,int tick,out Vector2 goal)
        {
            if(!returning || target!=pillar || Vector2.DistanceSquared(destination,targetAt)>48f*48f ||
                unchecked(tick-planned)>=28)
            {
                if(!CanSearchPillar(p,tick,false))return Follow(p,tick,out goal,true);
                Clear();target=pillar;targetAt=destination;planned=tick;returning=true;
                FindReturnStand(p,pillar,destination);
            }
            return Follow(p,tick,out goal,true);
        }

        private bool Follow(Player p,int tick,out Vector2 goal,bool searchAboveGround,bool holdAtDestination=false,Vector2? exclude=null)
        {
            goal=p.Center;
            if(!Active)return false;
            if(dryRoute && next+1<route.Length &&
                Math.Abs(route[next].X-route[next+1].X)<1f && route[next+1].Y>route[next].Y+24f &&
                Math.Abs(p.Center.Y-route[next].Y)<2f && Math.Abs(p.Center.X-route[next].X)<48f &&
                MoonLordMovement.IsGrounded(p) && CombatGeometry.HasSolidFooting(p))
            {
                Vector2 corner=route[next], below=route[next+1];
                int side=Math.Sign(corner.X-p.Center.X);
                if(side!=0 && !ClearLeg(p,p.Center,below))
                {
                    Vector2 shift=new Vector2(side*16f,0f);
                    if(ClearLeg(p,p.Center,corner+shift) && ClearLeg(p,corner+shift,below+shift) &&
                        ClearLeg(p,below+shift,below) && !ClearLeg(p,corner-shift,below-shift))
                    {
                        goal=corner+shift;
                        return true;
                    }
                }
            }
            while(next<route.Length-1 && Vector2.DistanceSquared(p.Center,route[next])<24f*24f &&
                (!exclude.HasValue || RitualLeg(p.Center,route[next+1],exclude.Value)) &&
                ClearLeg(p,p.Center,route[next+1]))next++;
            if(!holdAtDestination && next==route.Length-1 && Vector2.DistanceSquared(p.Center,route[next])<(searchAboveGround?36f:400f)){Clear();return false;}
            // Passing a roof edge starts the fall before reaching the exact
            // corner coordinate. Advance if the downward leg is already open.
            if(searchAboveGround && next+1<route.Length && route[next+1].Y>route[next].Y &&
                Math.Abs(p.Center.X-route[next].X)<64f && p.Center.Y>=route[next].Y &&
                (!exclude.HasValue || RitualLeg(p.Center,route[next+1],exclude.Value)) &&
                ClearLeg(p,p.Center,route[next+1]))next++;
            if(exclude.HasValue && !RitualLeg(p.Center,route[next],exclude.Value) ||
                !ClearLeg(p,p.Center,route[next]) ||
                route[next].Y<p.Center.Y-24f && !CombatMobility.CanRise(p,p.Center.Y-route[next].Y,p.wingTime,p.velocity.Y))
            {
                if(!exclude.HasValue){Clear();planned=tick-30;}
                else route=null;
                return false;
            }
            goal=route[next];return true;
        }
        internal static Vector2? FindPillarCombatGround(Player p,NPC pillar)
        {
            Vector2? best=null;
            float bestScore=Single.PositiveInfinity;
            int rowAtPillar=(int)(pillar.Center.Y/16f);
            for(int offset=-448;offset<=448;offset+=64)
            {
                float x=(float)Math.Round((pillar.Center.X+offset)/16f)*16f;
                for(int row=rowAtPillar-8;row<=rowAtPillar+36;row++)
                {
                    if(!WorldGen.InWorld((int)(x/16f),row,10))continue;
                    Vector2 feet=new Vector2(x,row*16f);
                    Vector2 stand=feet-new Vector2(0f,p.height*0.5f);
                    if(!CombatGeometry.Supported(feet) ||
                        Collision.SolidCollision(stand-p.Size*0.5f,p.width,p.height) ||
                        PillarTerrain.InLiquid(p,stand))continue;
                    // Look for room to move and land on either side of the
                    // stand, rather than selecting the nearest point on a lip.
                    int room=0;
                    for(int sign=-1;sign<=1;sign+=2)
                        for(int step=32;step<=128;step+=32)
                        {
                            Vector2 shift=new Vector2(sign*step,0f);
                            if(!CombatGeometry.Supported(feet+shift) ||
                                !PillarTerrain.ClearDryPath(p,stand,stand+shift))break;
                            room++;
                        }
                    float score=PillarRules.BattleDistance(stand,pillar.Center)*0.9f+
                        Math.Abs(stand.Y-pillar.Center.Y)*0.3f+
                        Vector2.Distance(stand,p.Center)*0.28f-room*24f;
                    if(score>=bestScore)continue;
                    bestScore=score;best=stand;
                }
            }
            return best;
        }

        internal bool HasLocalShot(Player p)
        {
            Vector2 aim;
            return PillarRules.Targetable(firingFromHere,null) &&
                Vector2.Distance(p.Center,firingFromHere.Hitbox.ClosestPointInRect(p.Center))<CombatLoadout.StandOff(p)*0.66f+120f &&
                PillarRules.TryAim(p,firingFromHere,out aim);
        }

        internal bool EngageDefenders(Player p,NPC pillar,int tick,float range,bool cleanup,out Vector2 goal)
        {
            goal=p.Center;
            if(engagement==pillar && weapon==p.HeldItem.type)
            {
                float drift=cleanupFlight?56f:160f;
                if(Active && PillarRules.Targetable(target,null) && (!cleanup || PillarRules.IsCleanupDefender(target,pillar)) &&
                    unchecked(tick-planned)<(cleanupFlight?24:84) && Vector2.DistanceSquared(target.Center,targetAt)<drift*drift &&
                    CombatGeometry.Supported(landing+new Vector2(0f,p.height*0.5f)) &&
                    !PillarTerrain.InLiquid(p,landing) && Follow(p,tick,out goal,true))return true;
                if(engagement==pillar && !Active && unchecked(tick-planned)<(cleanup?16:24) &&
                    (firingFromHere==null || PillarRules.Targetable(firingFromHere,null)))return false;
            }
            if(!CanSearchPillar(p,tick,false))return false;
            Clear();engagement=pillar;returning=false;weapon=p.HeldItem.type;planned=tick;
            Array.Clear(defenders,0,defenders.Length);
            Array.Clear(defenderRanks,0,defenderRanks.Length);
            bool solarAdvance=!cleanup && pillar.type==517;
            foreach(NPC npc in Main.npc)
            {
                if(!PillarRules.Targetable(npc,null) || solarAdvance && npc.type==414)continue;
                float distance=Vector2.Distance(p.Center,npc.Center);
                bool family=PillarRules.Family(npc.type)==pillar.type;
                float fromPillar=PillarRules.ShieldDistance(npc.Center,pillar.Center);
                if(cleanup? !PillarRules.IsCleanupDefender(npc,pillar):
                    fromPillar>range+176f || (family?distance>PillarRules.AcquisitionRadius:distance>1120f || fromPillar>PillarRules.ShieldHomeRange))continue;
                float rank=distance-Math.Min(120f,PillarRules.Priority(npc)*0.045f)-(family?90f:0f);
                if(solarAdvance && family && !npc.noGravity)rank-=76f;
                Vector2 aim;
                if(PillarTerrain.InLiquid(npc.position,npc.width,npc.height) &&
                    (distance>CombatLoadout.Reach(p) || !CanAttack(p,npc,p.MountedCenter,out aim)))rank+=180f;
                for(int slot=0;slot<defenders.Length;slot++)
                {
                    if(defenders[slot]!=null && rank>=defenderRanks[slot])continue;
                    for(int j=defenders.Length-1;j>slot;j--)
                    {defenders[j]=defenders[j-1];defenderRanks[j]=defenderRanks[j-1];}
                    defenders[slot]=npc;defenderRanks[slot]=rank;
                    break;
                }
            }
            if(defenders[0]==null)return false;

            float reach=CombatLoadout.Reach(p);
            float standOff=cleanup?Math.Min(76f,reach*0.50f):
                MathHelper.Clamp(CombatLoadout.StandOff(p)*0.66f,84f,solarAdvance?140f:232f);
            Vector2 originOffset=p.MountedCenter-p.Center;
            bool grounded=MoonLordMovement.IsGrounded(p);
            float current=EngagementValue(p,p.Center,originOffset,reach,standOff,cleanup,out firingFromHere);
            NPC pack=defenders[0];
            int packSize=0;
            float packScore=Single.NegativeInfinity;
            foreach(NPC enemy in defenders)
            {
                if(enemy==null)break;
                float score=-Vector2.Distance(p.Center,enemy.Center)*0.45f;
                int nearby=0;
                foreach(NPC other in defenders)
                    if(other!=null && other!=enemy)
                    {
                        float distance=Vector2.Distance(other.Center,enemy.Center);
                        if(distance<250f)nearby++;
                        score+=Math.Max(0f,250f-distance)*(solarAdvance?1.6f:0.8f);
                    }
                if(score>packScore){packScore=score;pack=enemy;packSize=nearby;}
            }
            float packDistance=Vector2.Distance(p.Center,pack.Center);
            bool effectiveHere=grounded && !PillarTerrain.InLiquid(p,p.Center) && firingFromHere!=null &&
                Vector2.Distance(p.Center,firingFromHere.Hitbox.ClosestPointInRect(p.Center))<=standOff+(cleanup?34f:solarAdvance?62f:120f);
            bool loneFlier=cleanup && defenders[1]==null && pack.noGravity;
            if(loneFlier && effectiveHere)effectiveHere=PillarRules.CloseStrike(p,pack,p.MountedCenter);
            bool advanceToPack=!cleanup && packSize>0 && packDistance>standOff+92f && (solarAdvance || firingFromHere==null);
            if(advanceToPack)effectiveHere=false;
            float best=effectiveHere?-current-64f:Single.PositiveInfinity;
            int bottom=(int)(p.Bottom.Y/16f);
            var cleanupFloors=cleanup?new List<Vector2>():null;
            if(cleanup && grounded && !PillarTerrain.InLiquid(p,p.Center))cleanupFloors.Add(p.Center);
            bool closeGround=effectiveHere, attackStandFound=effectiveHere;
            engagementColumns.Clear();
            int here=(int)(p.Center.X/16f);
            for(int col=here-32;col<=here+32;col+=2)engagementColumns.Add(col);
            foreach(NPC enemy in defenders)
            {
                if(enemy==null)break;
                int col=(int)(enemy.Center.X/16f);
                int gap=(int)(standOff/16f);
                foreach(int offset in new[]{-gap-5,-gap,-gap/2,0,gap/2,gap,gap+5})
                    engagementColumns.Add(col+offset);
            }
            foreach(int col in engagementColumns)
            {
                float x=col*16f+8f;
                if(Math.Abs(x-p.Center.X)>740f)continue;
                for(int row=bottom-14;row<=bottom+54;row++)
                {
                    Vector2 point=new Vector2(x,row*16f-p.height*0.5f);
                    if((cleanup?Vector2.DistanceSquared(point,pillar.Center)>range*range:PillarRules.ShieldDistance(point,pillar.Center)>range) ||
                        !CombatGeometry.Supported(point+new Vector2(0f,p.height*0.5f)) ||
                        Collision.SolidCollision(point-p.Size*0.5f,p.width,p.height) ||
                        PillarTerrain.InLiquid(p,point) ||
                        Vector2.DistanceSquared(p.Center,point)<28f*28f)continue;
                    if(cleanup && (loneFlier || Vector2.DistanceSquared(point,p.Center)<420f*420f))cleanupFloors.Add(point);
                    NPC pick;
                    float value=EngagementValue(p,point,originOffset,reach,standOff,cleanup,out pick);
                    float gain=packDistance-Vector2.Distance(point,pack.Center);
                    if(advanceToPack && gain<28f)continue;
                    if(pick==null)
                    {
                        if(effectiveHere)continue;
                        // Closing the distance on a usable ledge is a valid
                        // move even when the next attack is still obstructed.
                        if(gain<24f)continue;
                        value=gain*1.6f-360f;
                    }
                    if(advanceToPack)value+=gain*0.95f;
                    if(loneFlier && pick!=null && !PillarRules.CloseStrike(p,pick,point+originOffset))
                        value=gain*1.6f-280f;
                    float before=best;
                    RouteToEngagement(p,point,ref best,-value,dry:true);
                    if(best<before)
                    {
                        target=pick??pack;targetAt=target.Center;
                        attackStandFound=pick!=null;
                        closeGround=cleanup && pick!=null && PillarRules.CloseStrike(p,pick,point+originOffset);
                    }
                }
            }
            if(loneFlier && !effectiveHere && p.wingsLogic>0)
                FindCleanupStrike(p,originOffset,cleanupFloors,true,ref best);
            if(!cleanupFlight && (!attackStandFound || cleanup && !closeGround) &&
                (!searchedDetour || unchecked(tick-lastDetourSearch)>=45))
            {
                searchedDetour=true; lastDetourSearch=tick;
                Vector2[] detour=PillarTerrain.FindDetour(p,pack.Center,point=>
                {
                    if(cleanup?Vector2.DistanceSquared(point,pillar.Center)>range*range:PillarRules.ShieldDistance(point,pillar.Center)>range)
                        return Single.PositiveInfinity;
                    NPC enemy;
                    float value=EngagementValue(p,point,originOffset,reach,standOff,cleanup,out enemy);
                    if(enemy==null || (closeGround || loneFlier) && !PillarRules.CloseStrike(p,enemy,point+originOffset))
                        return Single.PositiveInfinity;
                    return -value;
                });
                if(detour!=null)
                {
                    Vector2 stand=detour[detour.Length-1];
                    NPC enemy;
                    float value=EngagementValue(p,stand,originOffset,reach,standOff,cleanup,out enemy);
                    float detourScore=attackStandFound?best:Single.PositiveInfinity;
                    float prior=detourScore;
                    Consider(p,null,detour,ref detourScore,-value,dry:true);
                    if(detourScore<prior)
                    {
                        best=detourScore;target=enemy;targetAt=enemy.Center;
                        closeGround=cleanup && PillarRules.CloseStrike(p,enemy,stand+originOffset);
                    }
                }
                if(!attackStandFound && detour==null && grounded && pack.Center.Y>p.Center.Y+128f)
                    FindShelfDescent(p,pillar,pack,range,cleanup,originOffset,ref best);
            }
            if(cleanup && !loneFlier && !closeGround && p.wingsLogic>0)
                FindCleanupStrike(p,originOffset,cleanupFloors,false,ref best);
            return Follow(p,tick,out goal,true);
        }

        // A shelf can be wider than the local connected-cell search. Check both lips for
        // an actual dry descent and an attack line underneath, even when the first leg
        // temporarily increases the distance to the defender.
        private void FindShelfDescent(Player p,NPC pillar,NPC enemy,float range,bool cleanup,Vector2 aimOffset,ref float best)
        {
            float halfHeight=p.height*0.5f;
            int floorRow=(int)(enemy.Bottom.Y/16f);
            float routeScore=Single.PositiveInfinity;
            for(int side=-1;side<=1;side+=2)
            {
                float previousSideScore=routeScore;
                Vector2 last=p.Center;
                for(int stride=32;stride<=1536;stride+=32)
                {
                    Vector2 lip=p.Center+new Vector2(side*stride,0f);
                    if(!WorldGen.InWorld((int)(lip.X/16f),floorRow,10) ||
                        (cleanup?Vector2.Distance(lip,pillar.Center):PillarRules.ShieldDistance(lip,pillar.Center))>range ||
                        !PillarTerrain.ClearDryPath(p,last,lip))break;
                    last=lip;
                    if(CombatGeometry.Supported(lip+new Vector2(0f,halfHeight)))continue;
                    for(int row=floorRow-10;row<=floorRow+12;row++)
                    {
                        Vector2 floor=new Vector2(lip.X,row*16f-halfHeight);
                        if(!CombatGeometry.Supported(floor+new Vector2(0f,halfHeight)) ||
                            !PillarTerrain.ClearDryPath(p,lip,floor) ||
                            (cleanup?Vector2.Distance(floor,pillar.Center):PillarRules.ShieldDistance(floor,pillar.Center))>range)continue;
                        int toward=Math.Sign(floor.X-enemy.Center.X);
                        foreach(float gap in new[]{72f,160f,288f})
                        {
                            Vector2 stand=new Vector2(enemy.Center.X+toward*gap,floor.Y);
                            Vector2 aim;
                            if(!CombatGeometry.Supported(stand+new Vector2(0f,halfHeight)) ||
                                (cleanup?Vector2.Distance(stand,pillar.Center):PillarRules.ShieldDistance(stand,pillar.Center))>range ||
                                !CanAttack(p,enemy,stand+aimOffset,out aim))continue;
                            float prior=routeScore;
                            Consider(p,null,new[]{lip,floor,stand},ref routeScore,gap,dry:true);
                            if(routeScore<prior){target=enemy;targetAt=enemy.Center;best=routeScore;}
                        }
                    }
                    if(routeScore<previousSideScore)break;
                }
            }
        }

        private void FindCleanupStrike(Player p,Vector2 originOffset,List<Vector2> floors,bool loneFlier,ref float best)
        {
            // A reachable strike and a clear descent let the pilot finish a flier between landings.
            float reach=loneFlier?680f:430f;
            float refugeWidth=loneFlier?260f:150f;
            float refugeDepth=loneFlier?440f:175f;
            for(int i=0;i<3 && defenders[i]!=null;i++)
            {
                NPC enemy=defenders[i];
                if(Vector2.DistanceSquared(enemy.Center,p.Center)>reach*reach)continue;
                for(int side=-1;side<=1;side+=2)
                {
                    Vector2 point=enemy.Center+new Vector2(side*(enemy.width*0.5f+54f),18f);
                    Vector2 floor;
                    if(Vector2.DistanceSquared(point,engagement.Center)>PillarRules.CleanupRadius*PillarRules.CleanupRadius ||
                        !PillarRules.CloseStrike(p,enemy,point+originOffset) ||
                        !FindAirLanding(p,point,floors,refugeWidth,refugeDepth,out floor))continue;
                    float previous=best;
                    float strikeCost=loneFlier?-1160f+(floor.Y-point.Y)*0.55f:-700f+(floor.Y-point.Y)*2f;
                    RouteToEngagement(p,point,ref best,strikeCost,dry:true);
                    if(best<previous){landing=floor;target=enemy;targetAt=enemy.Center;cleanupFlight=true;}
                }
            }
        }

        private float EngagementValue(Player p,Vector2 point,Vector2 originOffset,float reach,float standOff,bool cleanup,out NPC target)
        {
            target=null;
            float best=0f,additional=0f,nearest=Single.PositiveInfinity;
            foreach(NPC enemy in defenders)
            {
                if(enemy==null)break;
                float distance=Vector2.Distance(point,enemy.Hitbox.ClosestPointInRect(point));
                nearest=Math.Min(nearest,distance);
                Vector2 aim;
                if(distance>reach || !CanAttack(p,enemy,point+originOffset,out aim))continue;
                float score=360f+Math.Min(90f,PillarRules.Priority(enemy)*0.035f)-
                    Math.Max(0f,distance-standOff)*1.2f-Math.Max(0f,standOff*0.46f-distance)*3f-
                    Math.Max(0f,Math.Abs(point.Y-enemy.Center.Y)-64f)*0.85f;
                if(score<=0f)continue;
                if(cleanup && distance<=standOff+34f && PillarRules.CloseStrike(p,enemy,point+originOffset))score+=480f;
                if(score>best){additional+=best;best=score;target=enemy;}
                else additional+=score;
            }
            // A closer clearing or ledge is still progress when terrain hides
            // the pack. A firing angle is worth more than closing distance alone.
            return target==null?-nearest*1.45f:best+Math.Min(480f,additional*0.50f);
        }

        private void RouteToEngagement(Player p,Vector2 point,ref float best,float value,Vector2? exclude=null,bool dry=false)
        {
            Vector2 here=p.Center;
            if(Vector2.Distance(here,point)+value>=best)return;
            float previous=best;
            Consider(p,null,new[]{point},ref best,value,exclude,dry);
            if(best<previous)return;
            Consider(p,null,new[]{new Vector2(point.X,here.Y),point},ref best,value,exclude,dry);
            Consider(p,null,new[]{new Vector2(here.X,point.Y),point},ref best,value,exclude,dry);
            // Step around either edge of a shelf before descending, or clear
            // a small obstacle with a jump suited to the equipped wings.
            for(int distance=48;distance<=(exclude.HasValue?480:288);distance+=48)
                for(int side=-1;side<=1;side+=2)
                {
                    float x=here.X+side*distance;
                    Consider(p,null,new[]{new Vector2(x,here.Y),new Vector2(x,point.Y),point},ref best,value,exclude,dry);
                }
            for(int rise=32;rise<=128;rise+=32)
            {
                float y=Math.Min(here.Y,point.Y)-rise;
                Consider(p,null,new[]{new Vector2(here.X,y),new Vector2(point.X,y),point},ref best,value,exclude,dry);
            }
        }

        private void FindReturnStand(Player p,NPC pillar,Vector2 destination)
        {
            float best=Single.PositiveInfinity;
            float distance=PillarRules.BattleDistance(p.Center,destination);
            float direction=Math.Sign(destination.X-p.Center.X);
            int baseRow=(int)(p.Bottom.Y/16f);
            foreach(int offset in new[]{0,80,160,256,384,496})
            {
                float x=(float)Math.Round((p.Center.X+direction*offset)/16f)*16f;
                for(int row=baseRow-24;row<=baseRow+24;row++)
                {
                    if(!WorldGen.InWorld((int)(x/16f),row,10))continue;
                    Vector2 point=new Vector2(x,row*16f-p.height*0.5f);
                    float gain=distance-PillarRules.BattleDistance(point,destination);
                    if(gain<40f || !CombatGeometry.Supported(point+new Vector2(0f,p.height*0.5f)) ||
                        Collision.SolidCollision(point-p.Size*0.5f,p.width,p.height) ||
                        PillarTerrain.InLiquid(p,point))continue;
                    float progress=-gain*2.6f;
                    Consider(p,pillar,new[]{point},ref best,progress,dry:true);
                    Consider(p,pillar,new[]{new Vector2(x,p.Center.Y),point},ref best,progress,dry:true);
                    Consider(p,pillar,new[]{new Vector2(p.Center.X,point.Y),point},ref best,progress,dry:true);
                    // A short step or ledge can require clearing its lip first.
                    for(int rise=32;rise<=160;rise+=32)
                    {
                        float y=Math.Min(p.Center.Y,point.Y)-rise;
                        Consider(p,pillar,new[]{new Vector2(p.Center.X,y),new Vector2(x,y),point},ref best,progress,dry:true);
                    }
                }
            }
        }

        private void Find(Player p,NPC enemy,bool searchAboveGround)
        {
            float best=Single.PositiveInfinity;
            float reach=CombatLoadout.Reach(p),stand=CombatLoadout.StandOff(p);
            int rowMin=Math.Max(10,(int)(Math.Min(p.Bottom.Y,enemy.Bottom.Y)/16f)-16);
            int rowMax=Math.Min(Main.maxTilesY-11,(int)(Math.Max(p.Bottom.Y,enemy.Bottom.Y)/16f)+18);
            rowMax=Math.Min(rowMax,(int)(p.Bottom.Y/16f)+48);
            var offsets=searchAboveGround
                ? new[]{p.Center.X-enemy.Center.X,-stand,stand,0f,-48f,48f,-96f,96f,-192f,192f,-320f,320f,-480f,480f,-640f,640f}
                : new[]{-stand,stand,0f,-96f,96f,-192f,192f,-320f,320f};
            foreach(float offset in offsets)
            {
                float x=(float)Math.Round((enemy.Center.X+offset)/16f)*16f;
                if(Math.Abs(x-p.Center.X)>960f)continue;
                for(int row=rowMin;row<=rowMax;row++)
                {
                    Vector2 point=new Vector2(x,row*16f-p.height*0.5f),aim;
                    if(!CombatGeometry.Supported(point+new Vector2(0f,p.height*0.5f)) ||
                        Collision.SolidCollision(point-p.Size*0.5f,p.width,p.height) ||
                        Collision.LavaCollision(point-p.Size*0.5f,p.width,p.height) ||
                        Vector2.Distance(point,enemy.Hitbox.ClosestPointInRect(point))>reach)continue;
                    if(!CanAttack(p,enemy,p.MountedCenter+point-p.Center,out aim))continue;
                    Consider(p,enemy,new[]{point},ref best);
                    Consider(p,enemy,new[]{new Vector2(x,p.Center.Y),point},ref best);
                    Consider(p,enemy,new[]{new Vector2(p.Center.X,point.Y),point},ref best);
                    // Both sides are considered; a shorter left descent wins
                    // over standing above a monster behind a solid ceiling.
                    for(int distance=32;distance<=640;distance+=32)
                    for(int side=-1;side<=1;side+=2)
                    {
                        float edge=p.Center.X+side*distance;
                        Consider(p,enemy,new[]{new Vector2(edge,p.Center.Y),new Vector2(edge,point.Y),point},ref best);
                    }
                }
            }
            if(searchAboveGround && route==null)FindLowFiringPoint(p,enemy,offsets,ref best);
        }
        private void FindLowFiringPoint(Player p,NPC enemy,float[] offsets,ref float best)
        {
            // Fall back to air only after trying solid firing stands. Each
            // candidate has a clear descent to real support in its own column.
            int bottom=(int)(p.Bottom.Y/16f);
            foreach(float offset in offsets)
            {
                float x=(float)Math.Round((enemy.Center.X+offset)/16f)*16f;
                if(Math.Abs(x-p.Center.X)>960f)continue;
                for(int row=bottom-16;row<=bottom+30;row++)
                {
                    if(!WorldGen.InWorld((int)(x/16f),row,10))continue;
                    Vector2 floor=new Vector2(x,row*16f-p.height*0.5f);
                    if(!CombatGeometry.Supported(floor+new Vector2(0f,p.height*0.5f)) ||
                        Collision.LavaCollision(floor-p.Size*0.5f,p.width,p.height))continue;
                    for(int rise=24;rise<=384;rise+=24)
                    {
                        Vector2 point=floor-new Vector2(0f,rise);
                        if(!CombatGeometry.ClearBodyPath(p,floor,point))break;
                        Vector2 aim;
                        if(!CanAttack(p,enemy,p.MountedCenter+point-p.Center,out aim))continue;
                        float previous=best;
                        Consider(p,enemy,new[]{point},ref best,rise*2f);
                        Consider(p,enemy,new[]{new Vector2(x,p.Center.Y),point},ref best,rise*2f);
                        Consider(p,enemy,new[]{new Vector2(p.Center.X,point.Y),point},ref best,rise*2f);
                        if(best<previous){landing=floor;break;}
                    }
                }
            }
        }

        private void Consider(Player p,NPC enemy,Vector2[] path,ref float best,float elevationCost=0f,Vector2? exclude=null,bool dry=false)
        {
            Vector2 previous=p.Center;float length=0f;
            foreach(Vector2 point in path) {length+=Vector2.Distance(previous,point);previous=point;}
            if(length+elevationCost>=best)return;
            float score=length+elevationCost+Math.Max(0f,p.Center.Y-path[path.Length-1].Y)*0.3f;
            if(score>=best)return;
            previous=p.Center;
            foreach(Vector2 point in path)
            {
                if(!WorldGen.InWorld((int)(point.X/16f),(int)(point.Y/16f),10) ||
                    exclude.HasValue && !RitualLeg(previous,point,exclude.Value) ||
                    !(dry?PillarTerrain.ClearDryPath(p,previous,point):CombatGeometry.ClearBodyPath(p,previous,point)))return;
                previous=point;
            }
            if(!CombatMobility.CanTravel(p,path))return;
            Vector2 landing=path[path.Length-1];
            foreach(NPC npc in Main.npc)
                if(MoonLordMovement.AmbientHostile(npc) && npc.damage>0 && !PillarRules.IsPillar(npc.type))
                    score+=Math.Max(0f,100f+Math.Min(80f,npc.width*0.5f)-Vector2.Distance(landing,npc.Center))*4f;
            if(score>=best)return;
            best=score;route=path;next=0;this.landing=landing;dryRoute=dry;
            while(next<route.Length-1 && Vector2.DistanceSquared(p.Center,route[next])<24f*24f &&
                (!exclude.HasValue || RitualLeg(p.Center,route[next+1],exclude.Value)) &&
                ClearLeg(p,p.Center,route[next+1]))next++;
        }
        internal static bool CanAttack(Player p,NPC enemy,Vector2 origin,out Vector2 aim)
        {
            if(p.HeldItem.type==Terraria.ID.ItemID.TerraBlade)
            { aim=enemy.Center;return CultistTerraBlade.CanHitEnemyFrom(p,enemy,origin); }
            return CombatLoadout.TryAim(p,enemy,null,origin,out aim,true);
        }
    }
}
