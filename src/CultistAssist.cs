using System;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.IO;
using Terraria.Utilities;

namespace TerrariaAssist
{
    internal sealed partial class MoonLordMovement
    {
        private const int IceMist=464, LightningOrb=465, LightningArc=466, Fireball=467, ShadowFireball=468;
        private const int DoomShot=593;
        private bool cultistForecast;
        internal int CultistPreferredDirection;
        internal float CultistLandingHeight;
        internal bool CultistRitualStaging,CultistRitualPath;
        internal Vector2? CultistFollowingWaypoint;
        internal CultistTerrain CultistGround;
        internal bool CultistLightningActive { get { return cultistArcCount>0 || cultistOrbActive; } }
        private bool cultistOrbActive;
        private int cultistOrbCount;
        private readonly Vector2[] cultistOrbCenters=new Vector2[8];
        private readonly int[] cultistOrbEnds=new int[8];
        private int cultistArcCount;
        private readonly bool[] cultistArcImpacted=new bool[16];
        internal bool CultistVolleyActive { get; private set; }
        internal bool CultistMotionWarning { get { return threatCount>0 || cultistCastWarning || CultistLightningActive || CultistDragonCount>0; } }
        private readonly CultistArcTrace[] cultistArcs=new CultistArcTrace[16];
        private static readonly Route[] CultistRitualRoutes={
            new Route { SteerUntil=RayHorizon,FlyUntil=ThreatHorizon },
            new Route { SteerUntil=18,FlyUntil=ThreatHorizon },
            new Route { SteerUntil=RayHorizon,FlyUntil=44 },
            new Route { SteerUntil=RayHorizon,FlyUntil=25 },
            new Route { SteerUntil=18,FlyUntil=25 }
        };

        private sealed class CultistArcTrace
        {
            public int SourceIndex;
            public Vector2[,] Points;
            public Vector2[] Minimum=new Vector2[ThreatHorizon+1],Maximum=new Vector2[ThreatHorizon+1];
            public Vector2[] Head=new Vector2[ThreatHorizon+1];
            public int[] Count=new int[ThreatHorizon+1];
            public Vector2 HalfSize;
            public float Weight;
        }

        internal bool CultistDangerClose(Player player)
        {
            foreach (Projectile shot in Main.projectile)
            {
                if (shot==null || !shot.active || !shot.hostile || shot.damage<=0) continue;
                Vector2 delta=shot.Center-player.Center;
                if (delta.LengthSquared()>320f*320f) continue;
                Vector2 next=delta+(shot.velocity*(shot.extraUpdates+1)-player.velocity)*7f;
                if (SweptHit(delta,next,(shot.Size+player.Size)*0.5f+new Vector2(22f))) return true;
            }
            foreach(NPC npc in Main.npc)
            {
                if(!AmbientHostile(npc) || npc.damage<=0)continue;
                Vector2 delta=npc.Center-player.Center;
                if(delta.LengthSquared()<280f*280f && SweptHit(delta,
                    delta+(npc.velocity-player.velocity)*12f,(npc.Size+player.Size)*0.5f+new Vector2(36f)))return true;
            }
            return false;
        }

        internal void ObserveCultist(Player player,NPC boss)
        {
            pillarForecast=false;
            cultistForecast=true;
            cultistArcCount=0;
            CultistVolleyActive=false;
            cultistOrbActive=false;
            cultistOrbCount=0;
            threatCount=rayCount=0;
            nextRay=int.MaxValue;
            activeRay=false;
            ObserveCultistTactics(boss);
            foreach (Projectile shot in Main.projectile)
            {
                if (shot==null || !shot.active || !shot.hostile || shot.damage<=0 ||
                    Vector2.DistanceSquared(shot.Center,player.Center)>1450f*1450f) continue;
                var threat=new Threat { Origin=shot.Center, HalfSize=shot.Size*0.5f,
                    Velocity=shot.velocity*(shot.extraUpdates+1), Ends=(shot.timeLeft+shot.extraUpdates)/(shot.extraUpdates+1)+1,
                    Weight=Math.Max(42f,shot.damage*0.7f) };
                switch (shot.type)
                {
                    case IceMist:
                        CultistVolleyActive=true;
                        AddIceMist(shot,threat);
                        break;
                    case LightningOrb:
                        cultistOrbActive|=shot.ai[0]<180f;
                        if(shot.ai[0]<180f && cultistOrbCount<cultistOrbCenters.Length)
                        {
                            cultistOrbCenters[cultistOrbCount]=shot.Center;
                            cultistOrbEnds[cultistOrbCount++]=180-(int)shot.ai[0];
                        }
                        CultistVolleyActive|=shot.ai[0]<180f;
                        Add(threat);
                        if (shot.ai[0]<150f)
                        {
                            int starts=30-(int)shot.ai[0]%30;
                            if (starts<=28 && Collision.CanHit(shot.Center,1,1,player.Center,1,1))
                            {
                                AddCastFan(shot.Center,starts,player,9,MathHelper.PiOver4,35f,0);
                            }
                        }
                        break;
                    case LightningArc:
                        CultistVolleyActive=true;
                        AddLightning(shot,threat);
                        break;
                    case Fireball:
                    case ShadowFireball:
                        CultistVolleyActive=true;
                        threat.CultistFireball=true;
                        threat.CultistUpdates=shot.extraUpdates+1;
                        threat.CultistAge=(int)shot.ai[1];
                        threat.Velocity=shot.velocity;
                        threat.CultistTurn=shot.type==Fireball ? 0.008f : 0.010f;
                        Add(threat);
                        break;
                    case DoomShot:
                        Add(threat);
                        break;
                    default:
                        // Event enemies remain dangerous during every boss phase.
                        CultistVolleyActive=true;
                        threat.AmbientProjectile=shot.type;
                        threat.CultistUpdates=shot.extraUpdates+1;
                        threat.CultistAge=(int)shot.ai[0];
                        threat.Velocity=shot.velocity;
                        Add(threat);
                        break;
                }
            }
            ForecastCultistCast(player,boss);
            CollectCultistDragon(player);
            foreach (NPC npc in Main.npc)
            {
                if (!AmbientHostile(npc) || npc.damage<=0 ||
                    Vector2.DistanceSquared(npc.Center,player.Center)>1050f*1050f) continue;
                var threat=new Threat { Origin=npc.Center, Velocity=npc.velocity, HalfSize=npc.Size*0.5f,
                    Ends=ThreatHorizon+1, Weight=Math.Max(45f,npc.damage*0.7f) };
                if (npc.type==NPCID.AncientDoom && npc.ai[0]==boss.whoAmI)
                {
                    CultistVolleyActive=true;
                    int tempo=boss.life<boss.lifeMax/4 ? 3 : boss.life<boss.lifeMax/2 ? 2 : 1;
                    int release=(int)Math.Ceiling((420f-npc.ai[1])/tempo);
                    Threat body=threat;
                    body.Velocity=Vector2.Zero;
                    body.Ends=Math.Min(ThreatHorizon+1,Math.Max(1,release+1));
                    Add(body);
                    if (release>ThreatHorizon || release<1) continue;
                    threat.Starts=release;
                    threat.HalfSize=new Vector2(10f);
                    for (int i=0;i<4;i++)
                    {
                        threat.Velocity=(i*MathHelper.PiOver2).ToRotationVector2()*8f;
                        Add(threat);
                    }
                }
                else if (npc==boss || npc.type==NPCID.AncientLight || npc.type==NPCID.AncientCultistSquidhead)
                {
                    if (npc.type!=NPCID.CultistBoss) CultistVolleyActive=true;
                    if (npc==boss && npc.ai[0]==1f) threat.Velocity*=0.5f;
                    if (npc.type==NPCID.AncientLight)
                    {
                        threat.CultistAncientLight=true;
                        threat.CultistAge=(int)npc.ai[0];
                        threat.CultistTurn=npc.ai[1];
                        if (npc.ai[0]<0f) threat.Ends=Math.Max(1,5-(int)npc.ai[1]);
                    }
                    Add(threat);
                }
                else if(npc.type<NPCID.CultistDragonHead || npc.type>NPCID.CultistDragonTail)
                {
                    CultistVolleyActive=true;
                    threat.AmbientNpc=true;
                    threat.AmbientShooter=npc.type==NPCID.Eyezor;
                    threat.AmbientGravity=!npc.noGravity;
                    threat.AmbientTile=!npc.noTileCollide;
                    threat.AmbientStyle=npc.aiStyle;
                    threat.CultistAge=(int)npc.ai[0];
                    threat.Emitter=new Vector2(npc.ai[1],npc.ai[2]);
                    threat.AmbientSpeed=Math.Max(3.5f,npc.velocity.Length());
                    Add(threat);
                    if(npc.type==NPCID.Eyezor &&
                        Vector2.DistanceSquared(player.Center,npc.Center)<650f*650f &&
                        Collision.CanHit(npc.position,npc.width,npc.height,player.position,player.width,player.height))
                    {
                        // Native AI uses a fresh random threshold every tick,
                        // scaled by remaining health, and spawns 45 px ahead.
                        int delay=Math.Max(1,(int)Math.Ceiling(15f+60f*npc.life/Math.Max(1,npc.lifeMax)-npc.ai[2])-1);
                        if(delay<=ThreatHorizon)
                        {
                            Vector2 muzzle=npc.Center+new Vector2(npc.direction*6,12f-npc.height*0.5f);
                            Vector2 axis=player.Center-muzzle;if(axis.LengthSquared()>0f)axis.Normalize();
                            AddCastFan(muzzle+axis*45f,delay,player,3,0.16f,15f,0);
                        }
                    }
                }
            }
            if (threatCount==0 && cultistArcCount==0 && CultistDragonCount==0) CancelRoute();
        }

        private void ForecastCultistCast(Player player,NPC boss)
        {
            int phase=(int)boss.ai[0],age=(int)boss.ai[1];
            if(phase==0) { phase=NextCultistCast(boss);age-=40; }
            int interval=Main.getGoodWorld ? 10 : Main.expertMode ? 12 : 18;
            int count=Main.getGoodWorld ? 5 : Main.expertMode ? 4 : 3;
            if (phase==3)
            {
                for (int shot=0;shot<count;shot++)
                {
                    int delay=4+shot*interval-age;
                    if (delay<=0 || delay>ThreatHorizon) continue;
                    AddCastFan(boss.Center+new Vector2(boss.direction*30,12),delay,player,3,MathHelper.Pi/6f,16f);
                }
            }
            if (phase==7)
            {
                int spacing=Main.expertMode ? 30 : 20;
                for (int wave=0;wave<2;wave++)
                {
                    int delay=4+wave*spacing-age;
                    if (delay<=0 || delay>ThreatHorizon) continue;
                    AddCastFan(boss.Center+new Vector2(boss.direction*30,12),delay,player,5,MathHelper.TwoPi/25f*2f,8f);
                }
            }
        }

        private void AddCastFan(Vector2 origin,int delay,Player player,int count,float spread,float speed,int lead=20)
        {
            Vector2 towards=player.Center+player.velocity*(delay+lead)-origin;
            Vector2 axis=towards==Vector2.Zero?Vector2.UnitY:Vector2.Normalize(towards);
            for (int i=0;i<count;i++)
            {
                float angle=-spread+2f*spread*i/(count-1);
                Add(new Threat { Origin=origin, Emitter=origin, Velocity=Vector2.Transform(axis,Matrix.CreateRotationZ(angle))*speed,
                    Starts=delay, Ends=ThreatHorizon+1, HalfSize=new Vector2(35f), Weight=56f,
                    CultistPredicted=true, CultistAimOffset=angle, CultistSpeed=speed, CultistLead=lead });
            }
        }

        private void AddIceMist(Projectile shot,Threat threat)
        {
            int age=(int)shot.ai[0];
            if (shot.ai[1]!=1f)
            {
                if (age>=45) return;
                // Colliding checks the central 60x60 rectangle before its radial points.
                Threat center=threat;
                center.Velocity=Vector2.Zero;
                center.Ends=46-age;
                Add(center);
                AddIceSpokes(threat,shot.velocity==Vector2.Zero?Vector2.UnitX:Vector2.Normalize(shot.velocity),age,0);
                return;
            }
            Add(threat);
            for (int pulse=30-age%30; pulse<=ThreatHorizon && age+pulse<150; pulse+=30)
            {
                Threat burst=threat;
                burst.Origin+=threat.Velocity*pulse;
                AddIceSpokes(burst,(shot.rotation+(pulse-1)*MathHelper.Pi/30f).ToRotationVector2(),0,pulse);
            }
        }

        private void AddIceSpokes(Threat burst,Vector2 direction,int age,int delay)
        {
            burst.Starts=delay;
            burst.Ends=delay+46-age;
            burst.HalfSize=new Vector2(15f);
            Vector2 center=burst.Origin;
            for (int spoke=0;spoke<6;spoke++)
            {
                float angle=spoke*MathHelper.TwoPi/6f;
                burst.Velocity=Vector2.Transform(new Vector2(direction.Y,-direction.X)*16f,Matrix.CreateRotationZ(angle));
                burst.Origin=center+burst.Velocity*age;
                Add(burst);
            }
        }

        private void AddLightning(Projectile arc,Threat threat)
        {
            if (cultistArcCount>=cultistArcs.Length || arc.oldPos==null || arc.oldPos.Length==0) return;
            int slot=cultistArcCount++;
            var trace=cultistArcs[slot];
            int length=arc.oldPos.Length;
            if (trace==null || trace.Points.GetLength(1)!=length)
            {
                trace=new CultistArcTrace { Points=new Vector2[ThreatHorizon+1,length] };
                cultistArcs[slot]=trace;
            }
            trace.HalfSize=arc.Size*0.5f+new Vector2(8f);
            trace.SourceIndex=arc.whoAmI;
            trace.Weight=Math.Max(75f,arc.damage);
            Vector2 half=arc.Size*0.5f;
            int occupied=0;
            for (int i=0;i<length;i++)
            {
                trace.Points[0,i]=arc.oldPos[i];
                if (arc.oldPos[i]!=Vector2.Zero) occupied++;
            }
            trace.Count[0]=occupied;
            trace.Head[0]=arc.Center;
            trace.Minimum[0]=arc.Center;
            trace.Maximum[0]=arc.Center;
            for (int i=0;i<occupied;i++)
            {
                trace.Minimum[0]=Vector2.Min(trace.Minimum[0],arc.oldPos[i]+half);
                trace.Maximum[0]=Vector2.Max(trace.Maximum[0],arc.oldPos[i]+half);
            }
            Vector2 position=arc.position,velocity=arc.velocity;
            float sideways=arc.localAI[0],seed=arc.ai[1];
            float steering=arc.type==580 && arc.ai[0]>=900f?arc.ai[0]-1000f:arc.ai[0];
            int counter=arc.frameCounter,updates=arc.extraUpdates+1,remaining=arc.timeLeft;
            for (int tick=1;tick<=ThreatHorizon;tick++)
            {
                for (int i=0;i<length;i++) trace.Points[tick,i]=trace.Points[tick-1,i];
                for (int sub=0;sub<updates && remaining>0;sub++)
                {
                    counter++;
                    if (counter>=arc.extraUpdates*2)
                    {
                        counter=0;
                        if (velocity!=Vector2.Zero)
                            TurnCultistLightning(ref velocity,ref sideways,ref seed,steering,updates);
                        else
                        {
                            bool collapsed=true;
                            for(int p=1;p<length;p++)
                                if(trace.Points[tick,p]!=trace.Points[tick,0]) { collapsed=false;break; }
                            if(collapsed) { remaining=0;break; }
                        }
                    }
                    Vector2 allowed=Collision.TileCollision(position,velocity,arc.width,arc.height,true,true);
                    position+=allowed;
                    if (Vector2.DistanceSquared(allowed,velocity)>0.01f)
                    {
                        // Native OnTileCollide adds the incoming velocity once before stopping.
                        position+=velocity;
                        velocity=Vector2.Zero;
                    }
                    if (counter==0 || occupied==0)
                    {
                        for (int i=length-1;i>0;i--) trace.Points[tick,i]=trace.Points[tick,i-1];
                        trace.Points[tick,0]=position;
                        occupied=Math.Min(length,occupied+1);
                    }
                    remaining--;
                }
                trace.Head[tick]=position+half;
                Vector2 min=trace.Head[tick],max=min;
                int count=remaining>0 ? occupied : 0;
                for (int i=0;i<count;i++)
                {
                    Vector2 center=trace.Points[tick,i]+half;
                    min=Vector2.Min(min,center);
                    max=Vector2.Max(max,center);
                }
                trace.Count[tick]=count;
                trace.Minimum[tick]=min;
                trace.Maximum[tick]=max;
            }
            // Convert cached top-left positions only after simulating the entire trail.
            for (int tick=0;tick<=ThreatHorizon;tick++)
            for (int i=0;i<length;i++) trace.Points[tick,i]+=half;
        }

        internal static void TurnCultistLightning(ref Vector2 velocity,ref float sideways,ref float seed,float angle,int updates)
        {
            float speed=velocity.Length();
            var random=new UnifiedRandom((int)seed);
            for (int attempt=0;attempt<=101;attempt++)
            {
                int value=random.Next();
                seed=value;
                Vector2 bend=((value%100)*MathHelper.TwoPi/100f).ToRotationVector2();
                bend.Y=-Math.Abs(bend.Y);
                float offset=sideways+bend.X*updates*2f*speed;
                if (bend.Y>-0.02f || Math.Abs(offset)>40f) continue;
                sideways=offset;
                velocity=Vector2.Transform(bend,Matrix.CreateRotationZ(angle+MathHelper.PiOver2))*speed;
                return;
            }
            velocity=Vector2.Zero;
        }

        private void ForecastCultistArcs(Vector2 previous,Vector2 center,Vector2 half,int tick,ref PathCost cost)
        {
            for (int n=0;n<cultistArcCount;n++)
            {
                CultistArcTrace trace=cultistArcs[n];
                Vector2 bounds=trace.HalfSize+half;
                Vector2 min=Vector2.Min(trace.Minimum[tick],trace.Minimum[tick-1]);
                Vector2 max=Vector2.Max(trace.Maximum[tick],trace.Maximum[tick-1]);
                if (Math.Max(center.X,previous.X)+bounds.X<min.X || Math.Min(center.X,previous.X)-bounds.X>max.X ||
                    Math.Max(center.Y,previous.Y)+bounds.Y<min.Y || Math.Min(center.Y,previous.Y)-bounds.Y>max.Y) continue;
                bool hit=trace.Count[tick]>0 && SweptHit(trace.Head[tick-1]-previous,trace.Head[tick]-center,bounds);
                for (int snapshot=tick-1;snapshot<=tick && !hit;snapshot++)
                for (int i=0;i<trace.Count[snapshot];i++)
                {
                    Vector2 point=trace.Points[snapshot,i];
                    if (!SweptHit(point-previous,point-center,bounds)) continue;
                    hit=true;
                    break;
                }
                if (hit)
                {
                    if(!cultistArcImpacted[n])
                    {
                        cost.Impact+=trace.Weight*(1.2f-tick*0.009f);
                        if(tick<=12)cost.ImminentImpact+=trace.Weight;
                    }
                    cultistArcImpacted[n]=true;
                }
                else if(tick<=24 && SweptHit(trace.Head[tick-1]-previous,trace.Head[tick]-center,bounds+new Vector2(20f)))
                {
                    cost.Danger+=trace.Weight*0.08f;
                    cost.CloseCalls++;
                }
            }
        }
    }

    internal static partial class CultistTerraBlade
    {
        private static readonly float[] AngleAdjustments={0f,-0.09f,0.09f,-0.18f,0.18f,-0.30f,0.30f};
        private const int BeamDamageTicks=34;
        public const float ShotRange=960f;

        internal static bool BossReady(NPC boss)
        {
            return boss!=null && boss.active && boss.type==NPCID.CultistBoss &&
                boss.life>0 && boss.ai[0]>=0f && boss.localAI[0]!=0f;
        }

        internal static bool TryAim(Player player,NPC boss,out Vector2 aim)
        {
            return TryAimFrom(player,boss,player.MountedCenter,out aim);
        }

        internal static bool HasRitualAngle(Player player,NPC boss)
        { return HasRitualAngleFrom(player,boss,player.MountedCenter); }

        internal static bool HasRitualAngleFrom(Player player,NPC boss,Vector2 origin)
        {
            Vector2 ignored;
            return TryAimFrom(player,boss,origin,out ignored,true);
        }

        internal static bool TryDragonAim(Player player,NPC head,out Vector2 aim)
        {
            return TryEnemyAim(player,head,null,out aim);
        }

        internal static bool TryEnemyAim(Player player,NPC enemy,NPC cultist,out Vector2 aim)
        { return TryEnemyAimFrom(player,enemy,cultist,player.MountedCenter,out aim,false); }

        internal static bool CanHitEnemyFrom(Player player,NPC enemy,Vector2 origin)
        { Vector2 aim;return TryEnemyAimFrom(player,enemy,null,origin,out aim,true); }

        internal static bool CanShareEnemyShot(Player player,NPC enemy,Vector2 axis)
        {
            Item sword=player.HeldItem;
            float speed=sword.shootSpeed*5f;
            if(!ProjectileID.Sets.NoMeleeSpeedVelocityScaling[sword.shoot])speed/=player.meleeSpeed;
            if(!(speed>0f))return false;
            Vector2 origin=player.MountedCenter;
            float travel=WaveTravelFrames(Math.Max(0f,Vector2.Distance(origin,enemy.Center)-90f),speed);
            Vector2 target=enemy.Center+enemy.velocity*travel;
            if(!CombatGeometry.ClearPath(origin,target))return false;
            bool up=Collision.up,down=Collision.down;
            try
            {
                return BeamCanHit(origin,axis,speed,player.GetAdjustedItemScale(sword),enemy,false,target,null,player.velocity);
            }
            finally { Collision.up=up;Collision.down=down; }
        }

        private static bool TryEnemyAimFrom(Player player,NPC enemy,NPC cultist,Vector2 origin,out Vector2 aim,bool positioning)
        {
            aim=Vector2.Zero;
            if(player.HeldItem.type!=ItemID.TerraBlade)return CombatLoadout.TryAim(player,enemy,cultist,origin,out aim,positioning);
            if(enemy==null || !enemy.active || enemy.life<=0 || enemy.dontTakeDamage ||
                player.HeldItem.type!=ItemID.TerraBlade)return false;
            Item sword=player.HeldItem;
            float speed=sword.shootSpeed*5f;
            if(!ProjectileID.Sets.NoMeleeSpeedVelocityScaling[sword.shoot])speed/=player.meleeSpeed;
            if(!(speed>0f))return false;
            if(Vector2.DistanceSquared(origin,enemy.Center)>ShotRange*ShotRange)return false;
            float time=WaveTravelFrames(Math.Max(0f,Vector2.Distance(origin,enemy.Center)-90f),speed);
            Vector2 target=enemy.Center+enemy.velocity*time;
            if(!CombatGeometry.ClearPath(origin,enemy.Center) || !CombatGeometry.ClearPath(origin,target))return false;
            Vector2 relative=target-origin;
            if(relative.LengthSquared()<0.01f)relative=Vector2.UnitX;
            Vector2 axis=Vector2.Normalize(relative);
            bool up=Collision.up,down=Collision.down;
            try
            {
                if(!BeamCanHit(origin,axis,speed,player.GetAdjustedItemScale(sword),enemy,false,target,cultist,positioning?Vector2.Zero:player.velocity))return false;
                aim=player.RotatedRelativePoint(player.MountedCenter)+(origin-player.MountedCenter)+relative;
                return true;
            }
            finally { Collision.up=up;Collision.down=down; }
        }

        private static bool TryAimFrom(Player player,NPC boss,Vector2 origin,out Vector2 aim,bool positioning=false)
        {
            aim=Vector2.Zero;
            Item sword=player.HeldItem;
            if(sword.type!=ItemID.TerraBlade)return CombatLoadout.TryAim(player,boss,boss,origin,out aim,positioning);
            if (sword.type!=ItemID.TerraBlade || (boss.dontTakeDamage && !positioning) ||
                Vector2.DistanceSquared(origin,boss.Center)>ShotRange*ShotRange) return false;
            bool ritual=boss.ai[0]==5f;
            if (ritual && (boss.ai[1]<(positioning?30f:120f) || boss.ai[1]>=420f)) return false;
            float speed=sword.shootSpeed*5f;
            if (!ProjectileID.Sets.NoMeleeSpeedVelocityScaling[sword.shoot]) speed/=player.meleeSpeed;
            if (speed<=0f || Single.IsNaN(speed) || Single.IsInfinity(speed)) return false;
            float scale=player.GetAdjustedItemScale(sword);
            Vector2 delta=boss.Center-origin;
            float lead=WaveTravelFrames(Math.Max(0f,delta.Length()-90f),speed);
            Vector2 target=boss.Center+(ritual ? Vector2.Zero : boss.velocity*lead);
            if(!CombatGeometry.ClearPath(origin,boss.Center) || !CombatGeometry.ClearPath(origin,target))return false;
            Vector2 offset=target-origin;
            Vector2 direct=offset==Vector2.Zero?Vector2.UnitX:Vector2.Normalize(offset);
            bool up=Collision.up,down=Collision.down;
            try
            {
                for (int i=0;i<(ritual?AngleAdjustments.Length:1);i++)
                {
                    Vector2 axis=Vector2.Transform(direct,Matrix.CreateRotationZ(AngleAdjustments[i]));
                    if (!BeamCanHit(origin,axis,speed,scale,boss,ritual,target,null,positioning?Vector2.Zero:player.velocity)) continue;
                    Vector2 anchor=player.RotatedRelativePoint(player.MountedCenter)+(origin-player.MountedCenter);
                    aim=anchor+axis*Math.Max(128f,delta.Length());
                    return true;
                }
            }
            finally { Collision.up=up; Collision.down=down; }
            return false;
        }

        private static bool BeamCanHit(Vector2 origin,Vector2 axis,float speed,float scale,NPC boss,bool ritual,Vector2 target,NPC protectedBoss=null,Vector2 swingVelocity=default(Vector2))
        {
            Rectangle hitbox=boss.Hitbox;
            hitbox.Offset((int)(target.X-boss.Center.X),(int)(target.Y-boss.Center.Y));
            float angle=(float)Math.Atan2(axis.Y,axis.X);
            Vector2 step=axis*speed,center=origin;
            bool hit=false;
            bool protectClones=ritual || protectedBoss!=null && protectedBoss.ai[0]==5f;
            NPC cloneOwner=protectedBoss??boss;
            if (protectClones)
            {
                // The native sword swing is a second, separate hit along with the travelling beam.
                // Keep both clear of decoys while the swing runs and the player can still be moving.
                float swordReach=94f*1.6f*scale+10f;
                foreach (NPC clone in Main.npc)
                {
                    if(!IsClone(clone,cloneOwner))continue;
                    // A moving player may fire safely, but the sword itself must
                    // stay clear while its native animation carries the player.
                    for(int moment=0;moment<=12;moment+=4)
                    {
                        Vector2 swing=origin+swingVelocity*moment;
                        if(Vector2.DistanceSquared(swing,clone.Hitbox.ClosestPointInRect(swing))<swordReach*swordReach)return false;
                    }
                }
            }
            int ticks=ritual ? Math.Min(BeamDamageTicks,419-(int)boss.ai[1]) : BeamDamageTicks;
            for (int t=1;t<=ticks;t++)
            {
                step=NativeWaveVelocity(step);
                Vector2 next=center+step;
                if (!WorldGen.InWorld((int)(next.X/16f),(int)(next.Y/16f),2) ||
                    Vector2.DistanceSquared(Collision.TileCollision(center-new Vector2(4f),step,8,8,true,true),step)>0.01f)
                    break;
                center=next;
                float fade=1f-MathHelper.Clamp((t-7.2f)/35.8f,0f,1f);
                float reach=90f*scale*(1f+0.5f*fade*fade);
                if (protectClones)
                {
                    foreach (NPC clone in Main.npc)
                    {
                        if (!IsClone(clone,cloneOwner)) continue;
                        Rectangle bounds=clone.Hitbox;
                        bounds.Inflate(9,9);
                        if (bounds.IntersectsConeFastInaccurate(center,reach+10f,angle,MathHelper.PiOver4+0.05f))
                            return false;
                    }
                }
                if (!hit && hitbox.IntersectsConeFastInaccurate(center,reach,angle,MathHelper.PiOver4) &&
                    Collision.CanHit(center,0,0,target,0,0))
                {
                    hit=true;
                    // The next native NPC update interrupts the ritual. Decoys in this
                    // same wave slice were checked above before accepting the hit.
                    if(protectedBoss==null)return true;
                    // An add does not interrupt the ritual. Its piercing wave must
                    // remain clear of every clone for its whole damaging lifetime.
                }
            }
            return hit;
        }

        private static bool IsClone(NPC npc,NPC boss)
        {
            return npc!=null && npc.active && npc.type==NPCID.CultistBossClone && npc.ai[3]==boss.whoAmI;
        }

        internal static Vector2 NativeWaveVelocity(Vector2 velocity)
        { return velocity.LengthSquared()>64f?velocity*0.94f:velocity; }

        private static float WaveTravelFrames(float distance,float speed)
        {
            float travelled=0f;
            for(int tick=1;tick<=BeamDamageTicks;tick++)
            {
                if(speed>8f)speed*=0.94f;
                travelled+=speed;
                if(travelled>=distance)return tick;
            }
            return BeamDamageTicks;
        }
    }

    public static partial class Runtime
    {
        public static bool CultistAssistEnabled;
        private static readonly MoonLordMovement cultistMovement=new MoonLordMovement();
        private static readonly CombatPosition cultistApproach=new CombatPosition();
        private static readonly CombatPosition cultistRitualApproach=new CombatPosition();
        private static MoonLordArena cultistArena;
        private static CultistTerrain cultistTerrain;
        private static int cultistTerrainTick;
        private static Vector2 cultistTerrainProbe;
        private static MoonLordMovement.Move cultistMove;
        private static NPC cultistBoss,cultistAttackTarget;
        private static string cultistAttackState="inactive";
        private static int cultistAttackLogTick;
        private static WorldFileData cultistWorld;
        private static Vector2 cultistArenaProbe,cultistAim;
        private static Vector2? cultistRitualGoal;
        private static int cultistPlanTick,cultistAimTick=-1,cultistPhase,cultistHealTick,cultistStrafe;
        private static int cultistRitualGoalTick;
        private static bool cultistActive;
        private static readonly CombatMovementSample[] cultistMotionTrace=new CombatMovementSample[45];
        private static int cultistMotionNext,cultistMotionCount;

        internal static void BeforeCultistMovement(Player player)
        {
            cultistActive=false;
            if (!CultistAssistEnabled || !BossCombatContext(player) || !CombatLoadout.Supported(player.HeldItem))
            {
                cultistBoss=null;cultistApproach.Clear();cultistRitualApproach.Clear();
                return;
            }
            NPC boss=null;
            float range=2200f*2200f;
            foreach (NPC npc in Main.npc)
            {
                // Entrance archers, devotees and clones can never start automatic combat.
                if (!CultistTerraBlade.BossReady(npc)) continue;
                float distance=Vector2.DistanceSquared(player.Center,npc.Center);
                if (distance>=range) continue;
                boss=npc;
                range=distance;
            }
            if (boss==null) { cultistBoss=null; return; }
            bool started=boss!=cultistBoss || cultistWorld!=Main.ActiveWorldFileData;
            int phase=(int)boss.ai[0];
            if (started)
            {
                cultistBoss=boss;
                cultistWorld=Main.ActiveWorldFileData;
                cultistArena=null;
                cultistTerrain=null;
                cultistApproach.Clear();
                cultistMove=default(MoonLordMovement.Move);
                cultistMovement.CancelRoute();
                cultistAimTick=-1;
                cultistAttackTarget=null;
                cultistAttackLogTick=unchecked(ticks-60);
                cultistRitualGoal=null;cultistRitualApproach.Clear();
                cultistMotionNext=cultistMotionCount=0;
                cultistHealTick=ticks;
                cultistStrafe=player.velocity.X>0.5f?1:player.velocity.X< -0.5f?-1:
                    player.Center.X<boss.Center.X?-1:1;
            }
            cultistActive=true;
            if (unchecked(ticks-cultistHealTick)>=0 && TryMoonLordHeal(player))
                cultistHealTick=unchecked(ticks+30);
            if (!CanMoveBossPlayer(player))
            {
                cultistMovement.CancelRoute();
                cultistApproach.Clear();
                cultistRitualGoal=null;cultistRitualApproach.Clear();
                cultistPlanTick=unchecked(ticks-3);
                return;
            }
            int elapsed=unchecked(ticks-cultistPlanTick);
            Vector2? expected=cultistMovement.ExpectedCenter(elapsed);
            bool deviated=expected.HasValue && Vector2.DistanceSquared(expected.Value,player.Center)>9f;
            if (started || deviated || phase!=cultistPhase || elapsed>=3 || (elapsed>0 &&
                (cultistMovement.CultistDangerClose(player) || cultistMovement.CultistLightningActive ||
                    phase==3 || phase==4 || phase==5 || phase==7)))
            {
                cultistMovement.ObserveCultist(player,boss);
                if (cultistArena==null || Vector2.DistanceSquared(player.Center,cultistArenaProbe)>256f*256f)
                {
                    cultistArena=new MoonLordArena(player);
                    cultistArenaProbe=player.Center;
                }
                if(cultistTerrain==null || unchecked(ticks-cultistTerrainTick)>=60 ||
                    Vector2.DistanceSquared(player.Center,cultistTerrainProbe)>192f*192f)
                {
                    cultistTerrain=new CultistTerrain(player,cultistTerrain);
                    cultistTerrainTick=ticks;
                    cultistTerrainProbe=player.Center;
                }
                cultistMovement.CultistGround=cultistTerrain;
                bool ritualPath=false;
                Vector2 goal=phase==5?CultistRitualMovementGoal(player,boss,out ritualPath):CultistCombatGoal(player,boss);
                if(phase!=5 && cultistPhase==5){cultistRitualGoal=null;cultistRitualApproach.Clear();}
                // All navigation still yields to the live threat forecasts.
                cultistMovement.CultistRitualPath=ritualPath;
                cultistMovement.CultistFollowingWaypoint=ritualPath?cultistRitualApproach.FollowingWaypoint:cultistApproach.FollowingWaypoint;
                cultistMovement.CombatApproachActive=cultistApproach.Active || ritualPath;
                cultistMovement.CultistRitualStaging=cultistMovement.CombatApproachActive ||
                    phase==5 && Vector2.DistanceSquared(goal,player.Center)>24f*24f;
                cultistMovement.CultistPreferredDirection=Math.Sign(goal.X-player.Center.X);
                cultistMovement.CultistLandingHeight=cultistArena.LandingGoal(player,true).Y;
                cultistMove=cultistMovement.Plan(player,boss,goal,cultistMove,cultistArena,Math.Max(0,elapsed));
                cultistPlanTick=ticks;
                cultistPhase=phase;
            }
            var move=cultistMovement.FollowRoute(cultistMove,unchecked(ticks-cultistPlanTick));
            ApplyBossMovement(player,move);
            cultistMotionTrace[cultistMotionNext]=CaptureCombatMovement(player,cultistMovement,move,true,expected);
            cultistMotionNext=(cultistMotionNext+1)%cultistMotionTrace.Length;
            cultistMotionCount=Math.Min(cultistMotionCount+1,cultistMotionTrace.Length);
        }

        private static Vector2 CultistRitualMovementGoal(Player player,NPC boss,out bool routed)
        {
            cultistApproach.Clear();
            routed=false;
            Vector2 center;
            Projectile circle;
            CultistTerraBlade.TryRitualCenter(boss,out center,out circle);
            float braking=player.velocity.X*Math.Abs(player.velocity.X)/(2f*Math.Max(0.05f,player.runSlowdown));
            if(CultistTerraBlade.OutsideRitual(player,boss) &&
                CultistTerraBlade.HasRitualAngleFrom(player,boss,player.MountedCenter+new Vector2(braking,0f)))
                return player.Center;

            Vector2 waypoint;
            if(boss.ai[1]>=30f && boss.ai[1]<405f &&
                cultistRitualApproach.RitualGoal(player,boss,center,ticks,out waypoint))
            { routed=true;return waypoint; }

            if(!cultistRitualGoal.HasValue || unchecked(ticks-cultistRitualGoalTick)>=24 ||
                Vector2.DistanceSquared(player.Center,cultistRitualGoal.Value)<24f*24f)
            {
                cultistRitualGoal=CultistTerraBlade.ExteriorRitualPosition(player,boss);
                cultistRitualGoalTick=ticks;
            }
            return cultistRitualGoal.Value;
        }

        private static Vector2 CultistCombatGoal(Player player,NPC boss)
        {
            int phase=(int)boss.ai[0];
            Vector2 shot,approach;
            if(!boss.dontTakeDamage && (cultistApproach.Active && !MoonLordMovement.IsGrounded(player) || !CultistTerraBlade.TryAim(player,boss,out shot)) &&
                cultistApproach.Goal(player,boss,ticks,out approach))return approach;
            bool volley=phase==2 || phase==3 || phase==4 || phase==7 || phase==8 || cultistMovement.CultistVolleyActive || cultistMovement.CultistMotionWarning;
            if(phase!=5 && cultistTerrain!=null && cultistTerrain.HasLane)
                return cultistTerrain.FiringLaneGoal(player,boss,ref cultistStrafe,volley);
            Vector2 goal=player.Center;
            if (phase==2 || phase==3 || phase==4 || phase==7 || phase==8 ||
                (phase==0 || phase==1) && cultistMovement.CultistVolleyActive)
            {
                // Keep crossing the cast direction while a volley locks onto the
                // player's position and velocity. Return through cleared space later.
                goal.X+=cultistStrafe*330f;
                Vector2 guided=cultistArena.Guide(player,goal);
                if (Math.Abs(guided.X-player.Center.X)<50f)
                {
                    Vector2 other=player.Center-new Vector2(cultistStrafe*330f,0f);
                    Vector2 exit=cultistArena.Guide(player,other);
                    if (Math.Abs(exit.X-player.Center.X)>120f)
                    {
                        cultistStrafe=-cultistStrafe;
                        goal=exit;
                    }
                    else goal=guided;
                }
            }
            else if (!MoonLordMovement.IsGrounded(player))
                goal=cultistArena.LandingGoal(player,true);
            else if (Math.Abs(player.Center.X-boss.Center.X)>650f)
                goal.X=boss.Center.X+Math.Sign(player.Center.X-boss.Center.X)*430f;
            // Keep the strafe lane within effective sword-wave range where possible.
            // Hazard scoring still wins when a close enemy blocks that lane.
            if(phase!=5 && Math.Abs(goal.X-boss.Center.X)>720f)
            {
                int inward=player.Center.X<boss.Center.X?1:-1;
                goal.X=boss.Center.X-inward*560f;
                cultistStrafe=inward;
            }
            return goal;
        }

        private static bool TryCultistAttack(Player player)
        {
            if (!cultistActive || !CultistAssistEnabled || !BossCombatContext(player) || player.controlUseItem ||
                player.controlUseTile || player.mouseInterface || worldRightClaimed || FishingActive ||
                player.altFunctionUse!=0 || player.itemAnimation!=0 || player.itemTime!=0 ||
                !CultistTerraBlade.BossReady(cultistBoss)) return false;
            Vector2 aim=Vector2.Zero;
            NPC target=null;
            bool ritual=cultistBoss.ai[0]==5f;
            if(ritual && CultistTerraBlade.TryAim(player,cultistBoss,out aim))target=cultistBoss;
            if(target==null)target=ChooseCultistAdd(player,true,out aim);
            if(target==null && CultistTerraBlade.TryAim(player,cultistBoss,out aim))target=cultistBoss;
            if(target==null)target=ChooseCultistAdd(player,false,out aim);
            cultistAttackTarget=target;
            cultistAttackState=target==null ? (ritual?(cultistBoss.ai[1]<120f?"ritual-invulnerable":"ritual-reposition"):
                cultistBoss.dontTakeDamage?"boss-invulnerable":"no-safe-shot") : "target="+target.type;
            TraceCultistCombat(player);
            if(target==null)return false;
            cultistAim=aim;
            cultistAimTick=ticks;
            ApplyBossAttack(player,aim,true);
            return true;
        }

        private static bool TryCultistAim(Player player,out Vector2 aim)
        {
            aim=cultistAim;
            return cultistActive && CultistAssistEnabled && BossCombatContext(player) && CombatLoadout.Supported(player.HeldItem) &&
                CultistTerraBlade.BossReady(cultistBoss) && cultistAttackTarget!=null && cultistAttackTarget.active &&
                unchecked(ticks-cultistAimTick)<=6 && cultistAimTick>=0 &&
                (cultistAttackTarget==cultistBoss?CultistTerraBlade.TryAim(player,cultistBoss,out aim):CultistTerraBlade.TryEnemyAim(player,cultistAttackTarget,cultistBoss,out aim));
        }

        private static void RecordCultistDamage(int damage,Player player,PlayerDeathReason reason)
        {
            if (!CultistAssistEnabled || Main.netMode!=0 || player!=Main.LocalPlayer ||
                !CultistTerraBlade.BossReady(cultistBoss) || unchecked(ticks-cultistPlanTick)>4) return;
            string line=String.Format(CultureInfo.InvariantCulture,
                "{0:O} tick={1} damage={2} life={3} projectile={4} state={5}:{6} position={7:0.0},{8:0.0} velocity={9:0.0},{10:0.0} wings={11:0.0} move={12},{13},{14}\r\n",
                DateTime.Now,ticks,damage,player.statLife,reason.SourceProjectileType,cultistBoss.ai[0],cultistBoss.ai[1],
                player.Center.X,player.Center.Y,player.velocity.X,player.velocity.Y,player.wingTime,cultistMove.Direction,cultistMove.Jump,cultistMove.Drop);
            Entity attacker;
            if (reason.TryGetCausingEntity(out attacker))
            {
                var npc=attacker as NPC;
                var shot=attacker as Projectile;
                string source=npc!=null ? "npc="+npc.type : shot!=null ? "shot="+shot.type : "entity";
                line=line.TrimEnd()+String.Format(CultureInfo.InvariantCulture,
                    " source={0} at={1:0.0},{2:0.0} velocity={3:0.0},{4:0.0} projectedRisk={5:0.0}\r\n",
                    source,attacker.Center.X,attacker.Center.Y,attacker.velocity.X,attacker.velocity.Y,cultistMovement.LastProjectedRisk);
            }
            line=line.TrimEnd()+String.Format(CultureInfo.InvariantCulture," planAge={0} terrain={1}\r\n",
                unchecked(ticks-cultistPlanTick),CultistTerrainTrace());
            var report=new StringBuilder(line);
            Vector2 circleCenter;Projectile ritualCircle;
            if(CultistTerraBlade.TryRitualCenter(cultistBoss,out circleCenter,out ritualCircle))
                report.AppendFormat(CultureInfo.InvariantCulture,"  ritualCenter={0} radius={1:0.0} circleAge={2}\r\n",
                    circleCenter,Vector2.Distance(player.Center,circleCenter),ritualCircle==null?-1f:ritualCircle.ai[0]);
            AppendCombatMovement(report,cultistMotionTrace,cultistMotionNext,cultistMotionCount);
            line=report.ToString();
            try { File.AppendAllText(Path.Combine(Path.GetDirectoryName(ConfigPath),"cultist-hits.log"),line); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
