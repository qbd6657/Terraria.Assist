using System;
using System.Globalization;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;

namespace TerrariaAssist
{
    internal sealed class PlanteraJungle
    {
        private readonly Rectangle area;
        private readonly int[,] counts;

        internal PlanteraJungle(Vector2 center)
        {
            Point tile=new Point((int)(center.X/16f),(int)(center.Y/16f));
            int x=Math.Max(0,tile.X-164),y=Math.Max(0,tile.Y-124);
            area=new Rectangle(x,y,Math.Min(Main.maxTilesX,tile.X+165)-x,Math.Min(Main.maxTilesY,tile.Y+125)-y);
            counts=new int[area.Width+1,area.Height+1];
            for(int dx=0;dx<area.Width;dx++)
            {
                int strip=0;
                for(int dy=0;dy<area.Height;dy++)
                {
                    Tile block=Main.tile[area.X+dx,area.Y+dy];
                    if(block!=null && block.active() && (block.type==60 || block.type==61 || block.type==62 ||
                        block.type==74 || block.type==225 || block.type==226 && !Main.remixWorld))strip++;
                    counts[dx+1,dy+1]=counts[dx,dy+1]+strip;
                }
            }
        }

        internal bool Contains(Vector2 position)
        {
            if(!PlanteraArena.Underground(position,24f))return false;
            Point tile=new Point((int)(position.X/16f),(int)(position.Y/16f));
            Point size=SceneMetrics.ZoneScanSize;
            int left=Math.Max(0,tile.X-size.X/2)-area.Left;
            int top=Math.Max(0,tile.Y-size.Y/2)-area.Top;
            int right=Math.Min(Main.maxTilesX,tile.X-size.X/2+size.X)-area.Left;
            int bottom=Math.Min(Main.maxTilesY,tile.Y-size.Y/2+size.Y)-area.Top;
            return left>=0 && top>=0 && right<=area.Width && bottom<=area.Height &&
                counts[right,bottom]-counts[left,bottom]-counts[right,top]+counts[left,top]>=SceneMetrics.JungleTileThreshold;
        }
    }

    internal sealed class PlanteraArena
    {
        private readonly Vector2[] corners;
        private int corner=-1, direction;
        private int lastAdvance;
        private readonly Rectangle room;
        internal Rectangle Room { get { return room; } }

        private PlanteraArena(Vector2[] corners)
        {
            this.corners=corners;
            room=new Rectangle((int)corners[0].X,(int)corners[1].Y,
                (int)(corners[2].X-corners[1].X)+1,(int)(corners[0].Y-corners[1].Y)+1);
            room.Inflate(48,40);
        }

        internal static bool Underground(Vector2 center,float halfHeight)
        {
            float y=center.Y-halfHeight;
            return y>=Main.worldSurface*16.0 && y<=Main.UnderworldLayer*16f;
        }

        internal static PlanteraArena Find(Player p,NPC boss,PlanteraJungle jungle,Vector2? previous,out Vector2[] approach)
        {
            approach=null;
            Vector2 start=p.Center;
            var caves=new List<PlanteraArena>();
            foreach(int y in new[]{-224,-144,-304,-64,64,192,352,-448})
            foreach(int x in new[]{0,-144,144,-336,336,-544,544,-752,752})
            {
                Vector2 seed=start+new Vector2(x,y);
                if(!jungle.Contains(seed) || caves.Exists(cave=>cave.Contains(seed)))continue;
                PlanteraArena arena=FindFromSeed(p,seed,jungle);
                if(arena==null)continue;
                if(arena.Contains(start))
                {
                    Vector2 goal;
                    if(arena.Goal(p,boss,0,out goal)){arena.ResetSteering();return arena;}
                }
                caves.Add(arena);
            }

            if(caves.Count>0)
            {
                approach=PillarTerrain.FindDetour(p,start,point=>
                {
                    foreach(PlanteraArena cave in caves)
                        if(cave.CanEnter(p,point))return -Math.Min(350f,Vector2.Distance(point,boss.Center))*0.5f;
                    return Single.PositiveInfinity;
                },jungle.Contains);
                if(approach!=null)
                {
                    Vector2 destination=approach[approach.Length-1];
                    return caves.Find(cave=>cave.CanEnter(p,destination));
                }
            }

            // When the immediate caves are cramped, advance to a wider connected
            // section while still facing and shooting at Plantera.
            approach=PillarTerrain.FindDetour(p,start,point=>
            {
                if(Vector2.DistanceSquared(start,point)<224f*224f ||
                    Vector2.DistanceSquared(point,boss.Center)<200f*200f)return Single.PositiveInfinity;
                Vector2 above=point-new Vector2(0f,96f);
                if(!DryLeg(p,point,above))return Single.PositiveInfinity;
                float open=Extent(p,above,Vector2.UnitX,144f).X-Extent(p,above,-Vector2.UnitX,144f).X;
                if(open<96f)return Single.PositiveInfinity;
                float score=-open*1.2f-Math.Min(430f,Vector2.Distance(point,boss.Center))*0.65f;
                if(previous.HasValue)score+=Math.Max(0f,400f-Vector2.Distance(point,previous.Value))*1.8f;
                return score;
            },jungle.Contains);
            return null;
        }

        private static PlanteraArena FindFromSeed(Player p,Vector2 seed,PlanteraJungle jungle)
        {
            if(!DryLeg(p,seed,seed))return null;
            float left=Extent(p,seed,-Vector2.UnitX,512f).X+30f;
            float right=Extent(p,seed,Vector2.UnitX,512f).X-30f;
            if(right-left<512f)return null;
            float top=Extent(p,seed,-Vector2.UnitY,320f).Y+30f;
            float bottom=Extent(p,seed,Vector2.UnitY,352f).Y+12f;
            float floor;
            if(!TryFloor(p,seed.X,bottom,out floor) || floor-top<260f)return null;
            bottom=floor;
            for(int inset=0;inset<=96;inset+=32)
            {
                Vector2[] route={
                    new Vector2(left+inset,bottom),new Vector2(left+inset,top+inset*0.5f),
                    new Vector2(right-inset,top+inset*0.5f),new Vector2(right-inset,bottom)
                };
                if(route[2].X-route[1].X<512f || bottom-route[1].Y<260f ||
                    !CombatGeometry.Supported(route[0]+new Vector2(0f,p.height*0.5f)) ||
                    !CombatGeometry.Supported(route[3]+new Vector2(0f,p.height*0.5f)))continue;
                bool valid=true;
                for(int i=0;i<4 && valid;i++)
                {
                    Vector2 a=route[i],b=route[(i+1)%4];
                    if(!DryLeg(p,a,b)){valid=false;break;}
                    for(int n=0;n<=4 && valid;n++)
                        valid=jungle.Contains(Vector2.Lerp(a,b,n*0.25f));
                }
                if(valid && jungle.Contains((route[0]+route[2])*0.5f))return new PlanteraArena(route);
            }
            return null;
        }

        private static bool TryFloor(Player p,float x,float y,out float centerY)
        {
            float halfHeight=p.height*0.5f;
            int row=(int)((y+halfHeight)/16f);
            for(int j=row-2;j<=row+3;j++)
            {
                centerY=j*16f-halfHeight;
                Vector2 center=new Vector2(x,centerY);
                if(DryLeg(p,center,center) && CombatGeometry.Supported(new Vector2(x,j*16f)))return true;
            }
            centerY=0f;
            return false;
        }

        private static Vector2 Extent(Player p,Vector2 start,Vector2 axis,float limit)
        {
            Vector2 last=start;
            for(float distance=16f;distance<=limit;distance+=16f)
            {
                Vector2 next=start+axis*distance;
                if(!DryLeg(p,last,next))break;
                last=next;
            }
            return last;
        }

        internal static bool DryLeg(Player p,Vector2 a,Vector2 b)
        {
            return WorldGen.InWorld((int)(a.X/16f),(int)(a.Y/16f),10) &&
                WorldGen.InWorld((int)(b.X/16f),(int)(b.Y/16f),10) && PillarTerrain.ClearDryPath(p,a,b);
        }

        internal static Vector2 LocalFooting(Player p,NPC boss,PlanteraJungle jungle)
        {
            Vector2 start=p.Center,best=start;
            if(!MoonLordMovement.IsGrounded(p))return start;
            Vector2 danger=boss.Center+boss.velocity*12f;
            float comfort=boss.life<boss.lifeMax/2?390f:300f;
            float current=Vector2.Distance(start,danger);
            bool visible=CombatGeometry.ClearPath(p.MountedCenter,boss.Center);
            if(current>=comfort && visible)return start;
            float bestScore=0f;
            for(int side=-1;side<=1;side+=2)
            {
                Vector2 previous=start;
                for(int n=1;n<=12;n++)
                {
                    Vector2 point=start+new Vector2(side*n*16f,0f);
                    if(!DryLeg(p,previous,point) || !jungle.Contains(point) ||
                        !CombatGeometry.Supported(point+new Vector2(0f,p.height*0.5f)))break;
                    previous=point;
                    float gap=Vector2.Distance(point,danger);
                    if(SegmentDistance(start,point,danger)<Math.Min(current,126f)-12f)continue;
                    float score=Math.Min(comfort,gap)-Math.Min(comfort,current)-n*1.5f;
                    if(!visible && CombatGeometry.ClearPath(point+p.MountedCenter-start,boss.Center))score+=94f;
                    if(score<=bestScore)continue;
                    bestScore=score;best=point;
                }
            }
            return best;
        }

        private bool CanEnter(Player p,Vector2 point)
        {
            if(point.X<corners[0].X || point.X>corners[3].X ||
                point.Y<corners[1].Y || point.Y>corners[0].Y+8f)return false;
            foreach(Vector2 corner in corners)
                if(DryLeg(p,point,corner))return true;
            return false;
        }

        internal bool Contains(Vector2 point)
        { return room.Contains((int)point.X,(int)point.Y); }

        internal void ResetSteering() { corner=-1; }

        internal bool Goal(Player p,NPC boss,int tick,out Vector2 goal)
        {
            goal=p.Center;
            if(!Contains(p.Center))return false;
            Vector2 danger=boss.Center+boss.velocity*12f;
            if(corner>=0)
            {
                Vector2 current=corners[corner],gap=current-p.Center;
                int following=(corner+direction+4)%4;
                // Start the turn while there is still room to brake and while the diagonal to the next leg is open.
                if(Math.Abs(gap.X)<68f && Math.Abs(gap.Y)<94f && DryLeg(p,p.Center,corners[following]))
                {
                    corner=following;
                    lastAdvance=tick;
                }
                bool canContinue=gap.Y>=-110f || p.wingTime>=CombatMobility.Reserve(p,0.13f);
                if(canContinue && unchecked(tick-lastAdvance)<230 && DryLeg(p,p.Center,corners[corner]))
                {
                    goal=corners[corner];
                    return true;
                }
                corner=-1;
            }

            float best=Single.NegativeInfinity;
            for(int i=0;i<4;i++)
            {
                Vector2 point=corners[i],gap=point-p.Center;
                if(gap.LengthSquared()<54f*54f || !DryLeg(p,p.Center,point))continue;
                if(gap.Y<-100f && !CombatMobility.CanRise(p,-gap.Y,
                    p.wingTime-CombatMobility.Reserve(p,0.12f),p.velocity.Y))continue;
                for(int turn=-1;turn<=1;turn+=2)
                {
                    Vector2 following=corners[(i+turn+4)%4];
                    float clearance=SegmentDistance(p.Center,point,danger);
                    float score=Math.Min(360f,clearance)*1.8f+Math.Min(540f,Vector2.Distance(point,danger))*0.60f+
                        Math.Min(420f,SegmentDistance(point,following,danger))*0.33f-gap.Length()*0.44f;
                    if(Math.Abs(point.Y-following.Y)<1f && point.Y>boss.Center.Y+100f && p.wingTime<0.45f*p.wingTimeMax)score+=90f;
                    if(score<=best)continue;
                    best=score;corner=i;direction=turn;
                }
            }
            if(corner<0)return false;
            lastAdvance=tick;goal=corners[corner];
            return true;
        }

        private static float SegmentDistance(Vector2 a,Vector2 b,Vector2 position)
        {
            Vector2 leg=b-a;
            return Vector2.Distance(position,a+leg*MathHelper.Clamp(Vector2.Dot(position-a,leg)/leg.LengthSquared(),0f,1f));
        }
    }

    internal sealed partial class MoonLordMovement
    {
        private bool planteraForecast;
        private Rectangle planteraRoom;
        private PlanteraJungle planteraJungle;
        private static bool PlanteraNpc(int type) { return type>=262 && type<=265; }

        internal Move PlanPlantera(Player player,NPC boss,Vector2 goal,Rectangle room,PlanteraJungle jungle,Move previous)
        {
            planteraForecast=true;planteraRoom=room;planteraJungle=jungle;
            threatCount=rayCount=0;
            foreach(NPC npc in Main.npc)
            {
                if(npc==null || !npc.active || npc.life<=0 || npc.damage<=0 ||
                    !PlanteraNpc(npc.type) || Vector2.DistanceSquared(npc.Center,player.Center)>960f*960f)continue;
                Add(new Threat { Origin=npc.Center,Velocity=npc.velocity,HalfSize=npc.Size*0.5f,
                    Weight=npc==boss?145f:npc.type==264?104f:82f,Ends=ThreatHorizon+1,PlanteraBody=true });
            }
            foreach(Projectile shot in Main.projectile)
            {
                if(shot==null || !shot.active || !shot.hostile || shot.damage<=0 ||
                    shot.type<ProjectileID.SeedPlantera || shot.type>ProjectileID.ThornBall ||
                    Vector2.DistanceSquared(shot.Center,player.Center)>980f*980f)continue;
                Add(new Threat { Origin=shot.Center,Velocity=shot.velocity,HalfSize=shot.Size*0.5f,
                    Weight=Math.Max(70f,shot.damage),Ends=Math.Max(1,shot.timeLeft+1),
                    PlanteraShot=shot.type,PlanteraAge=shot.ai[0],TileBound=shot.tileCollide });
            }

            bool up=Collision.up,down=Collision.down;
            try
            {
                bool grounded=IsGrounded(player);
                bool canFly=grounded && player.releaseJump || player.jump>0 || player.wingsLogic>0 && player.wingTime>0;
                bool canDrop=grounded && goal.Y>player.Center.Y+48f;
                bool recovering=!grounded && player.wingTime<CombatMobility.Reserve(player,0.22f);
                float reserve=CombatMobility.Reserve(player,0.30f);
                ReadRunningSpeed(player,grounded);
                Move best=default(Move);
                PathCost bestCost=new PathCost { TerrainLoss=float.PositiveInfinity,RayHits=float.PositiveInfinity };
                for(int side=-1;side<=1;side++)
                for(int style=0;style<5;style++)
                {
                    if((style==1 || style==3 || style==4) && !canFly || style==2 && !canDrop)continue;
                    var route=new Route { SteerUntil=style==4?14:RayHorizon,Direction=side,
                        FlyUntil=style==1 || style==4?32:style==3?27:0,FlyAfter=style==3?10:0,
                        DropUntil=style==2?5:0 };
                    PathCost cost=ScorePath(player,boss,route,grounded,goal,null,recovering,reserve,32);
                    if(route.First.Direction!=previous.Direction)cost.Utility+=4f;
                    if(route.First.Jump!=previous.Jump)cost.Utility+=5f;
                    if(!cost.BetterThan(bestCost))continue;
                    bestCost=cost;best=route.First;
                }
                LastGoal=goal;
                lastPath=bestCost;
                return best;
            }
            finally { planteraForecast=false;Collision.up=up;Collision.down=down; }
        }

        private static void AdvancePlanteraShot(ref Threat shot,Vector2 player,int time)
        {
            bool thorn=shot.PlanteraShot==ProjectileID.ThornBall;
            if(thorn && Main.expertMode)
            {
                Vector2 delta=player-shot.Origin;
                Vector2 toward=delta==Vector2.Zero?Vector2.Zero:Vector2.Normalize(delta)*12f;
                shot.Velocity.X=(shot.Velocity.X*199f+toward.X)/200f;
                if(shot.Velocity.LengthSquared()>16f*16f)shot.Velocity=Vector2.Normalize(shot.Velocity)*16f;
            }
            if(thorn && ++shot.PlanteraAge>15f)
            {
                if(shot.Velocity.Y==0f)shot.Velocity.X*=0.97f;
                shot.Velocity.Y+=0.2f;
            }
            Vector2 next=shot.TileBound?Collision.TileCollision(shot.Origin-shot.HalfSize,shot.Velocity,
                (int)shot.HalfSize.X*2,(int)shot.HalfSize.Y*2):shot.Velocity;
            shot.Origin+=next;
            if(next==shot.Velocity)return;
            if(!thorn){shot.Ends=time;return;}
            if(next.X!=shot.Velocity.X)shot.Velocity.X*=-0.9f;
            if(next.Y!=shot.Velocity.Y)shot.Velocity.Y=shot.Velocity.Y>3f?shot.Velocity.Y*-0.9f:next.Y;
        }
    }

    internal static class PlanteraLoadout
    {
        private static readonly Func<Player,Item,Item> ReadAmmo=BindAmmoSelector();
        private static readonly Projectile shotSample=new Projectile();
        private static int sampledType=-1;

        private static Func<Player,Item,Item> BindAmmoSelector()
        {
            MethodInfo method=typeof(Player).GetMethod("PickAmmo_PickAmmoItem",BindingFlags.Instance|BindingFlags.NonPublic);
            return method==null?null:(Func<Player,Item,Item>)Delegate.CreateDelegate(typeof(Func<Player,Item,Item>),method);
        }

        internal static bool Supported(Item item)
        { return item.type==ItemID.Megashark || item.type==ItemID.Uzi || item.type==ItemID.ChlorophyteShotbow; }

        internal static bool TryAim(Player p,NPC target,out Vector2 aim)
        {
            aim=target.Center;
            if(!target.active || target.life<=0 || target.dontTakeDamage || target.reflectsProjectiles)return false;
            Item item=p.HeldItem;
            Vector2 origin=p.RotatedRelativePoint(p.MountedCenter);
            if(Vector2.DistanceSquared(origin,aim)>1120f*1120f || !CombatGeometry.ClearPath(origin,aim))return false;

            Item ammo=ReadAmmo==null?null:ReadAmmo(p,item);
            if(ammo==null)return false;
            int projectile=ammo.shoot>0?ammo.shoot:item.shoot;
            if(item.type==ItemID.Uzi && projectile==ProjectileID.Bullet)projectile=ProjectileID.BulletHighVelocity;
            if(projectile==ProjectileID.ChlorophyteBullet)return true;
            float speed=item.shootSpeed+ammo.shootSpeed;
            if(item.useAmmo==AmmoID.Arrow && p.magicQuiver)speed*=1.1f;
            if(item.useAmmo==AmmoID.Arrow && p.archery && speed<20f)speed=Math.Min(20f,speed*1.2f);
            if(speed<=0f)return false;
            if(sampledType!=projectile){shotSample.SetDefaults(projectile);sampledType=projectile;}
            speed*=1+shotSample.extraUpdates;

            Vector2 relative=aim-origin;
            Utils.ChaseResults result=Utils.GetChaseResults(origin,speed,aim,target.velocity);
            float time=result.InterceptionHappens?MathHelper.Clamp(result.InterceptionTime,0f,50f):
                MathHelper.Clamp(relative.Length()/speed,0f,50f);
            aim+=target.velocity*time;
            if(item.useAmmo==AmmoID.Arrow && projectile!=ProjectileID.ChlorophyteArrow)
            {
                float falling=Math.Max(0f,time-15f);
                aim.Y-=0.05f*falling*falling;
            }
            return CombatGeometry.ClearPath(origin,aim);
        }
    }

    public static partial class Runtime
    {
        public static bool PlanteraAssistEnabled;
        private static readonly MoonLordMovement planteraMovement=new MoonLordMovement();
        private static NPC planteraBoss;
        private static PlanteraArena planteraArena;
        private static Terraria.IO.WorldFileData planteraWorld;
        private static PlanteraJungle planteraJungleMap;
        private static Vector2[] planteraApproach;
        private static int planteraWaypoint,planteraApproachTick,planteraJungleTick;
        private static Vector2? planteraPreviousSearch;
        private static Vector2? planteraLocalGoal;
        private static int planteraLocalTick;
        private static int planteraActiveTick=-100,planteraAimTick=-100,planteraProbeTick,planteraPlanTick,planteraLogTick;
        private static MoonLordMovement.Move planteraMove;
        private static Vector2 planteraAim;

        private static void ResetPlantera()
        {
            planteraActiveTick=planteraAimTick=-100;
            planteraBoss=null;planteraArena=null;planteraWorld=null;planteraJungleMap=null;
            planteraApproach=null;planteraPreviousSearch=null;
            planteraMove=default(MoonLordMovement.Move);
        }

        private static bool BeforePlanteraMovement(Player player)
        {
            planteraActiveTick=-100;
            if(!PlanteraAssistEnabled || !BossCombatContext(player) ||
                !PlanteraLoadout.Supported(player.HeldItem) || !player.HasAmmo(player.HeldItem,true))
            { ResetPlantera();return false; }

            NPC boss=null;
            float nearest=1720f*1720f;
            foreach(NPC npc in Main.npc)
            {
                if(npc==null || !npc.active || npc.life<=0 || npc.type!=NPCID.Plantera)continue;
                float distance=Vector2.DistanceSquared(player.Center,npc.Center);
                if(distance>=nearest)continue;
                nearest=distance;boss=npc;
            }
            if(boss==null){ResetPlantera();return false;}
            if(boss!=planteraBoss || planteraWorld!=Main.ActiveWorldFileData)
            {
                ResetPlantera();
                planteraBoss=boss;planteraWorld=Main.ActiveWorldFileData;
                planteraProbeTick=planteraPlanTick=planteraLogTick=planteraLocalTick=ticks;
            }

            planteraActiveTick=ticks;
            bool underground=player.ZoneJungle && PlanteraArena.Underground(player.Center,player.height*0.5f);
            if(!underground || player.wingsLogic<=0 || !CanMoveBossPlayer(player))
            {
                if(planteraArena!=null)planteraArena.ResetSteering();
                if(planteraApproach!=null)
                {planteraApproach=null;planteraArena=null;planteraProbeTick=ticks;}
                planteraPlanTick=ticks;
                planteraLocalTick=ticks;
                return true;
            }

            if(planteraJungleMap==null || unchecked(ticks-planteraJungleTick)>=0)
            {
                planteraJungleMap=new PlanteraJungle(player.Center);
                planteraJungleTick=unchecked(ticks+180);
            }

            if(planteraArena!=null && planteraApproach==null && !planteraArena.Contains(player.Center))
            {planteraArena=null;planteraProbeTick=ticks;}
            if(planteraArena==null && planteraApproach==null && unchecked(ticks-planteraProbeTick)>=0)
            {
                planteraArena=PlanteraArena.Find(player,boss,planteraJungleMap,planteraPreviousSearch,out planteraApproach);
                planteraWaypoint=0;planteraApproachTick=ticks;
                if(planteraApproach!=null)planteraPreviousSearch=player.Center;
                planteraProbeTick=unchecked(ticks+180);
                planteraPlanTick=ticks;
            }

            Vector2 goal;
            Rectangle room;
            bool travelling=FollowPlanteraApproach(player,out goal,out room);
            bool automatic=travelling || planteraArena!=null && planteraArena.Goal(player,boss,ticks,out goal);
            if(!automatic)
            {
                if(unchecked(ticks-planteraLocalTick)>=0)
                {
                    Vector2 footing=PlanteraArena.LocalFooting(player,boss,planteraJungleMap);
                    planteraLocalGoal=footing!=player.Center?(Vector2?)footing:null;
                    planteraLocalTick=unchecked(ticks+12);
                }
                goal=planteraLocalGoal??player.Center;
                automatic=planteraLocalGoal.HasValue && Vector2.DistanceSquared(goal,player.Center)>16f*16f &&
                    PlanteraArena.DryLeg(player,player.Center,goal);
                if(automatic)room=ApproachBounds(player.Center,goal);
            }
            else
            {
                planteraLocalTick=ticks;
                if(!travelling)room=planteraArena.Room;
            }
            if(automatic)
            {
                if(unchecked(ticks-planteraPlanTick)>=0)
                {
                    planteraMove=planteraMovement.PlanPlantera(player,boss,goal,room,planteraJungleMap,planteraMove);
                    planteraPlanTick=unchecked(ticks+2);
                }
                ApplyBossMovement(player,planteraMove);
            }
            else planteraPlanTick=ticks;
            if(unchecked(ticks-planteraLogTick)>=0)
            {
                planteraLogTick=unchecked(ticks+120);
                WriteCombatLog("plantera-combat.log",String.Format(CultureInfo.InvariantCulture,
                    "{0:O} phase={1} hp={2}/{3} pos={4:0},{5:0} arena={6} auto={7} wing={8:0} weapon={9} approach={10}\r\n",
                    DateTime.Now,boss.life<boss.lifeMax/2?2:1,boss.life,boss.lifeMax,player.Center.X,player.Center.Y,
                    planteraArena!=null,automatic,player.wingTime,player.HeldItem.type,travelling));
            }
            return true;
        }

        private static bool FollowPlanteraApproach(Player player,out Vector2 goal,out Rectangle room)
        {
            goal=player.Center;room=Rectangle.Empty;
            if(planteraApproach==null)return false;
            while(planteraWaypoint<planteraApproach.Length &&
                Vector2.DistanceSquared(player.Center,planteraApproach[planteraWaypoint])<52f*52f)
            {
                int following=planteraWaypoint+1;
                if(following<planteraApproach.Length && !PlanteraArena.DryLeg(player,player.Center,planteraApproach[following]))
                    break;
                if(following==planteraApproach.Length && planteraArena==null &&
                    Vector2.DistanceSquared(player.Center,planteraApproach[planteraWaypoint])>=32f*32f)
                    break;
                if(following==planteraApproach.Length && planteraArena!=null && !planteraArena.Contains(player.Center))
                    break;
                planteraWaypoint=following;planteraApproachTick=ticks;
            }
            if(planteraWaypoint<planteraApproach.Length && unchecked(ticks-planteraApproachTick)<155)
            {
                Vector2 next=planteraApproach[planteraWaypoint];
                if(planteraJungleMap.Contains(next) && PlanteraArena.DryLeg(player,player.Center,next))
                {
                    goal=next;
                    room=ApproachBounds(player.Center,goal);
                    return true;
                }
            }
            planteraApproach=null;
            if(planteraArena==null || !planteraArena.Contains(player.Center))
            {planteraArena=null;planteraProbeTick=unchecked(ticks+30);}
            planteraPlanTick=ticks;
            return false;
        }

        private static Rectangle ApproachBounds(Vector2 from,Vector2 to)
        {
            Vector2 min=Vector2.Min(from,to),max=Vector2.Max(from,to);
            var room=new Rectangle((int)min.X,(int)min.Y,(int)(max.X-min.X)+1,(int)(max.Y-min.Y)+1);
            room.Inflate(48,56);
            return room;
        }

        private static bool TryPlanteraAttack(Player player)
        {
            if(planteraActiveTick!=ticks || !PlanteraAssistEnabled || !BossCombatContext(player) ||
                player.controlUseItem || player.controlUseTile || player.mouseInterface || worldRightClaimed ||
                FishingActive || player.altFunctionUse!=0 || player.itemAnimation!=0 || player.itemTime!=0 ||
                !PlanteraLoadout.Supported(player.HeldItem) || planteraBoss==null)return false;
            bool phaseTwo=planteraBoss.life<planteraBoss.lifeMax/2;
            NPC target=null;
            Vector2 aim=Vector2.Zero;
            float nearest=245f*245f;
            if(phaseTwo)
            {
                foreach(NPC enemy in Main.npc)
                {
                    if(enemy==null || (enemy.type!=264 && enemy.type!=265) || !enemy.active || enemy.life<=0)continue;
                    Vector2 relative=enemy.Center-player.Center, travel=enemy.velocity-player.velocity;
                    float time=travel.LengthSquared()>0.01f?
                        MathHelper.Clamp(-Vector2.Dot(relative,travel)/travel.LengthSquared(),0f,12f):0f;
                    float distance=(relative+travel*time).LengthSquared();
                    Vector2 candidate;
                    if(distance>=nearest || !PlanteraLoadout.TryAim(player,enemy,out candidate))continue;
                    nearest=distance;target=enemy;aim=candidate;
                }
            }
            if(target==null && !PlanteraLoadout.TryAim(player,planteraBoss,out aim))return false;
            planteraAim=aim;planteraAimTick=ticks;
            ApplyBossAttack(player,aim,true);
            return true;
        }

        private static bool TryPlanteraAim(Player player,out Vector2 aim)
        {
            aim=planteraAim;
            return planteraActiveTick==ticks && unchecked(ticks-planteraAimTick)<=6 && PlanteraAssistEnabled &&
                planteraBoss!=null && planteraBoss.active && BossCombatContext(player) && PlanteraLoadout.Supported(player.HeldItem);
        }

        private static void RecordPlanteraDamage(int damage,Player player,PlayerDeathReason reason)
        {
            if(planteraBoss==null || !PlanteraAssistEnabled || player!=Main.LocalPlayer ||
                unchecked(ticks-planteraActiveTick)>1)return;
            Entity source;
            reason.TryGetCausingEntity(out source);
            var shot=source as Projectile;
            var npc=source as NPC;
            WriteCombatLog("plantera-hits.log",String.Format(CultureInfo.InvariantCulture,
                "{0:O} phase={1} damage={2} life={3} pos={4:0},{5:0} goal={6:0},{7:0} npc={8} shot={9} weapon={10}\r\n",
                DateTime.Now,planteraBoss.life<planteraBoss.lifeMax/2?2:1,damage,player.statLife,player.Center.X,player.Center.Y,
                planteraMovement.LastGoal.X,planteraMovement.LastGoal.Y,npc==null?0:npc.type,shot==null?0:shot.type,player.HeldItem.type));
        }
    }
}
