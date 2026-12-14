using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    internal sealed partial class MoonLordMovement
    {
        private static readonly Route[] PillarApproachRoutes={
            new Route {SteerUntil=8},
            new Route {SteerUntil=16},
            new Route {SteerUntil=26},
            new Route {SteerUntil=36},
            new Route {SteerUntil=20,DropUntil=8},
            new Route {SteerUntil=12,LaterDirection=-1,FlyUntil=48},
            new Route {SteerUntil=24,LaterDirection=-1,FlyUntil=56},
            new Route {SteerUntil=20,LaterDirection=-1,FlyAfter=10,FlyUntil=48},
            new Route {SteerUntil=22,LaterDirection=-1,FlyUntil=18,FlyAgainAfter=30,FlyAgainUntil=56}
        };
        private bool pillarForecast;
        internal bool PillarLeavingLane,PillarObjectiveAdvance,PillarRecoveringTerrain,PillarNavFlight,PillarFinishing,PillarReturning,PillarDescending;
        internal float PillarBattleRange;
        internal Vector2 PillarBattleCenter;
        internal bool PillarHoldingGround,PillarEngaging;
        internal Vector2? PillarFollowingWaypoint;
        private const int ShieldTurnWindow=12;
        private int pillarSteeringDirection,pillarSteeringAge;

        internal void ResetPillarSteering()
        {
            pillarSteeringDirection=pillarSteeringAge=0;
        }

        private void RememberPillarSteering(int direction)
        {
            if(direction==0 || direction==pillarSteeringDirection)return;
            pillarSteeringDirection=direction;
            pillarSteeringAge=0;
        }

        private float PillarSteeringPenalty(int direction)
        {
            if(!pillarForecast || PillarFinishing || pillarSteeringDirection==0 ||
                direction!=-pillarSteeringDirection || pillarSteeringAge>=ShieldTurnWindow)return 0f;
            return 12f*(ShieldTurnWindow-pillarSteeringAge)/ShieldTurnWindow;
        }

        internal float PillarLandingBottom,PillarLandingLeft,PillarLandingRight;
        private int pillarType,pillarBeamCount;
        private bool nearbyNebulaPursuit;
        private struct PillarBeam { public Vector2 Origin,Axis,Velocity;public float Length,Weight;public int Starts,Ends; }
        private readonly PillarBeam[] pillarBeams=new PillarBeam[24];
        private readonly bool[] pillarBeamHit=new bool[24];
        private readonly float[] pillarScan=new float[2];

        internal void ObservePillar(Player player,NPC pillar,CultistTerrain terrain)
        { ObservePillar(player,pillar.type,terrain); }

        internal void ObservePillar(Player player,int type,CultistTerrain terrain)
        {
            pillarForecast=cultistForecast=true;pillarType=type;
            pillarBeamCount=0;
            nearbyNebulaPursuit=false;
            cultistRitualDanger=cultistCastWarning=cultistOrbActive=false;
            cultistOrbCount=cultistArcCount=CultistDragonCount=threatCount=rayCount=0;
            nextRay=int.MaxValue;activeRay=false;CultistVolleyActive=true;
            CultistGround=terrain;CultistRitualStaging=false;
            CollectPillarWorms(player);
            foreach(Projectile shot in Main.projectile)
            {
                if(shot==null || !shot.active || !shot.hostile || Vector2.DistanceSquared(shot.Center,player.Center)>(shot.type==537?2600f*2600f:1800f*1800f))continue;
                if(shot.type==537) { ObservePillarBeam(shot);continue; }
                if(shot.type==578 || shot.type==579)
                {
                    if(shot.ai[0]<90f)
                    {
                        int delay=Math.Max(1,90-(int)shot.ai[0]);
                        if(shot.type==578 && delay<=ThreatHorizon)
                        {
                            Vector2 axis=shot.ai[1].ToRotationVector2();
                            Add(new Threat { Origin=shot.Center,Emitter=shot.Center,Velocity=axis*40f,
                                Starts=delay,Ends=ThreatHorizon+1,HalfSize=new Vector2(48f),Weight=100f });
                        }
                    }
                    continue;
                }
                if(shot.damage<=0 && shot.type!=574)continue;
                if(shot.type==ProjectileID.NebulaSphere &&
                    Vector2.DistanceSquared(shot.Center,player.Center)<384f*384f)
                    nearbyNebulaPursuit=true;
                var threat=new Threat { Origin=shot.Center,Velocity=shot.velocity,HalfSize=shot.Size*0.5f,
                    Ends=(shot.timeLeft+shot.extraUpdates)/(shot.extraUpdates+1)+1,Weight=Math.Max(55f,shot.damage),
                    PillarShot=shot.type,CultistUpdates=shot.extraUpdates+1,CultistAge=(int)shot.ai[0],
                    PillarLife=shot.timeLeft,PillarTile=shot.tileCollide,PillarAlpha=shot.alpha,
                    PillarHomingTarget=(int)shot.ai[0]==player.whoAmI };
                threat.PillarRandomLaunch=shot.type==573 && shot.ai[0]<90f || shot.type==539 && shot.ai[0]<210f;
                if(shot.type==580) { AddLightning(shot,threat);continue; }
                int parent=(int)shot.ai[1];
                int ownerType=shot.type==539?407:shot.type==573?424:shot.type==574?420:0;
                bool ownerAlive=ownerType!=0 && parent>=0 && parent<Main.npc.Length && Main.npc[parent].active && Main.npc[parent].type==ownerType;
                if(ownerAlive)
                {
                    threat.Emitter=Main.npc[parent].Center;
                    threat.EmitterVelocity=Main.npc[parent].velocity;
                    threat.PillarAi2=1f;
                }
                if(shot.type==574)
                {
                    if(!ownerAlive)continue;
                    int delay=180-(int)shot.ai[0];
                    if(delay>0 && delay<=ThreatHorizon)
                        AddCastFan(shot.Center,delay,player,3,0.12f,24f,0);
                    continue;
                }
                Add(threat);
            }
            foreach(NPC npc in Main.npc)
            {
                if(!AmbientHostile(npc) || npc.damage<=0 || PillarRules.IsPillar(npc.type) ||
                    Vector2.DistanceSquared(npc.Center,player.Center)>1450f*1450f)continue;
                if(npc.type>=402 && npc.type<=404 || npc.type>=412 && npc.type<=414)continue;
                var threat=new Threat { Origin=npc.Center,Velocity=npc.velocity,HalfSize=npc.Size*0.5f,
                    Ends=ThreatHorizon+1,Weight=Math.Max(60f,npc.damage),AmbientNpc=true,AmbientGravity=!npc.noGravity,
                    AmbientTile=!npc.noTileCollide,AmbientStyle=npc.aiStyle,AmbientSpeed=Math.Max(3.5f,npc.velocity.Length()),
                    PillarNpc=npc.type,PillarDirection=npc.direction,CultistAge=(int)npc.ai[0],
                    PillarMayJump=npc.type!=419 && !npc.noGravity && (npc.aiStyle==3 || npc.aiStyle==26 || npc.aiStyle==39),
                    PillarTimer=npc.ai[1],PillarAi2=npc.ai[2],PillarAi3=npc.ai[3],Emitter=new Vector2(npc.ai[1],npc.ai[2]) };
                if(npc.type==417 && npc.ai[0]==6f)threat.HalfSize=Vector2.Max(threat.HalfSize,new Vector2(50f));
                if(npc.type==NPCID.NebulaHeadcrab)threat.HalfSize+=new Vector2(20f);
                if(threat.PillarNpc==NPCID.NebulaBrain)
                    threat.PillarBrainObstructed=!Collision.CanHit(npc.Center,1,1,player.Center,1,1);
                if((npc.type==NPCID.NebulaBrain || npc.type==NPCID.NebulaHeadcrab && npc.ai[0]!=5f) &&
                    Vector2.DistanceSquared(npc.Center,player.Center)<384f*384f)
                    nearbyNebulaPursuit=true;
                int parentThreatIndex=threatCount;
                Add(threat);
                if(PillarRules.IsChargingNebulaSphere(npc) && npc.target==player.whoAmI &&
                    Vector2.DistanceSquared(npc.Center,player.Center)<420f*420f)
                {
                    int side=npc.spriteDirection!=0?-npc.spriteDirection:npc.direction;
                    if(side!=0)
                    {
                        nearbyNebulaPursuit=true;
                        Add(new Threat { Origin=npc.Center,EmitterVelocity=new Vector2(side*20f,0f),
                            Velocity=new Vector2(side*7f,0f),HalfSize=new Vector2(12f),
                            Starts=30-(int)npc.ai[1],Ends=ThreatHorizon+1,Weight=55f,
                            PillarShot=ProjectileID.NebulaSphere,PillarHomingTarget=true,CultistUpdates=1,
                            CultistEmitterThreat=parentThreatIndex+1 });
                    }
                }
                if(npc.type==NPCID.VortexRifleman && !npc.confused && parentThreatIndex<threatCount &&
                    npc.localAI[3]!=0f && npc.ai[3]<30f &&
                    Vector2.DistanceSquared(player.Center,npc.Center)<900f*900f)
                {
                    int fires=Math.Max(1,30-(int)npc.ai[3]);
                    if(fires<=ThreatHorizon)
                        Add(new Threat { Origin=npc.Center,Starts=fires,Ends=ThreatHorizon+1,Weight=75f,
                            PillarRifleCast=true,CultistEmitterThreat=parentThreatIndex+1,
                            PillarDirection=npc.direction,HalfSize=new Vector2(2f),PillarTile=true,CultistUpdates=3 });
                }
                if(npc.type==420 && npc.ai[2]!=0f && npc.ai[3]!=0f)
                {
                    threat.Origin=new Vector2(npc.ai[2],npc.ai[3])*16f;
                    threat.Velocity=Vector2.Zero;threat.HalfSize+=new Vector2(20f);Add(threat);
                }
            }
        }

        private void ObservePillarBeam(Projectile shot)
        {
            if(pillarBeamCount>=pillarBeams.Length || shot.velocity.LengthSquared()<0.01f)return;
            Vector2 axis=Vector2.Normalize(shot.velocity);
            Collision.LaserScan(shot.Center,axis,0f,2400f,pillarScan);
            float length=(pillarScan[0]+pillarScan[1])*0.5f;
            int source=(int)shot.ai[1];
            pillarBeams[pillarBeamCount++]=new PillarBeam { Origin=shot.Center,Axis=axis,Length=length,
                Velocity=source>=0 && source<Main.npc.Length?Main.npc[source].velocity:Vector2.Zero,
                Starts=Math.Max(1,31-(int)shot.localAI[0]),Ends=90-(int)shot.localAI[0],Weight=Math.Max(90f,shot.damage) };
        }

        private void ForecastPillarBeams(Vector2 center,Vector2 half,int tick,ref PathCost cost)
        {
            for(int i=0;i<pillarBeamCount;i++)
            {
                PillarBeam beam=pillarBeams[i];
                if(tick<beam.Starts || tick>=beam.Ends)continue;
                Vector2 origin=beam.Origin+beam.Velocity*Math.Min(tick,12);
                float at=0f;
                if(!Collision.CheckAABBvLineCollision(center-half,half*2f,origin,origin+beam.Axis*beam.Length,23.6f,ref at))continue;
                if(!pillarBeamHit[i])
                {
                    cost.Impact+=beam.Weight;
                    if(tick<=12)cost.ImminentImpact+=beam.Weight;
                }
                pillarBeamHit[i]=true;
            }
        }

        private void AdvanceRifleVolley(ref Threat shot,Vector2 player,Vector2 speed,int tick,ref Vector2 start)
        {
            if(tick<shot.Starts)return;
            if(tick==shot.Starts)
            {
                Threat rifle=projectedThreats[shot.CultistEmitterThreat-1];
                // Native NPC AI fires before its velocity is applied to its position.
                Vector2 shooter=rifle.Origin-rifle.Velocity;
                Vector2 delta=player-shooter;
                if(delta.LengthSquared()>=800f*800f || Math.Abs(delta.Y)>Math.Abs(delta.X) ||
                    !Collision.CanHitLine(shooter,0,0,player,0,0))
                { shot.Ends=tick;return; }
                int facing=delta.X==0f?shot.PillarDirection:Math.Sign(delta.X);
                start=shot.Origin=shooter+new Vector2(facing*30f,2f);
                var intercept=Utils.GetChaseResults(start,20f,player,speed*0.25f);
                shot.Velocity=intercept.InterceptionHappens?intercept.ChaserVelocity*0.5f:NormalizeAmbient(delta)*20f;
            }
            AdvancePillarProjectile(ref shot,player,tick);
        }

        private static void AdvancePillarProjectile(ref Threat shot,Vector2 player,int tick)
        {
            for(int sub=0;sub<shot.CultistUpdates;sub++)
            {
                shot.CultistAge++;
                if(shot.PillarShot==575 || shot.PillarShot==596)
                {
                    Vector2 delta=player-shot.Origin;
                    if(shot.PillarHomingTarget && delta.LengthSquared()>1600f)
                        shot.Velocity=(shot.Velocity*9f+NormalizeAmbient(delta)*(shot.PillarShot==575?5f:7.5f))/10f;
                    if(shot.PillarShot==596 && shot.PillarLife-tick<4)shot.HalfSize=Vector2.Max(shot.HalfSize,new Vector2(30f));
                }
                else if(shot.PillarShot==539 || shot.PillarShot==573)
                {
                    int release=shot.PillarShot==539?210:90;
                    if(shot.PillarAi2==0f && shot.CultistAge<release)shot.CultistAge=release;
                    if(shot.CultistAge<release && shot.PillarShot==539)
                    {
                        shot.Emitter+=shot.EmitterVelocity;
                        Vector2 delta=shot.Emitter-shot.Origin;
                        shot.Velocity+=new Vector2(Math.Sign(delta.X)*0.15f,Math.Sign(delta.Y)*0.075f);
                        if(shot.Velocity.LengthSquared()>36f)shot.Velocity=Vector2.Normalize(shot.Velocity)*6f;
                    }
                    if(shot.CultistAge==release)
                    { shot.Velocity=NormalizeAmbient(player-shot.Origin)*(shot.PillarShot==539?16f:20f);shot.PillarTimer=tick; }
                }
                else if(shot.PillarShot==581 && shot.CultistAge>=15)shot.Velocity.Y+=0.1f;
                else if(shot.PillarShot==538)
                {
                    if(shot.CultistAge>60 || shot.Velocity.Y>=0f)
                    {shot.PillarAlpha+=6;shot.Velocity*=0.5f;}
                    else if(shot.CultistAge>5)
                    {shot.Velocity.Y+=0.1f;shot.Velocity.X*=1.025f;shot.PillarAlpha=Math.Max(0,shot.PillarAlpha-23);}
                    if(shot.PillarAlpha>=255 && shot.CultistAge>5){shot.Ends=tick;return;}
                }
                Vector2 allowed=shot.PillarTile?Collision.TileCollision(shot.Origin-shot.HalfSize,shot.Velocity,
                    (int)(shot.HalfSize.X*2),(int)(shot.HalfSize.Y*2),true,true):shot.Velocity;
                shot.Origin+=allowed;
                if(Vector2.DistanceSquared(allowed,shot.Velocity)>0.01f) { shot.Ends=tick+1;break; }
            }
        }

        private static void AdvancePillarNpc(ref Threat shot,Vector2 player,float playerHalfHeight,int tick)
        {
            Vector2 delta=player-shot.Origin;
            if(shot.PillarNpc==410)shot.PillarTimer++;
            if(shot.PillarNpc==425 && shot.PillarAi2==1f && shot.Velocity.Y!=0f)
            {
                float side=Math.Sign(delta.X);if(side==0f)side=shot.PillarDirection;
                float horizontal=delta.X-side*300f;
                if(horizontal*shot.Velocity.X<0f)shot.Velocity.X*=0.9f;
                shot.Velocity.X=MathHelper.Clamp(shot.Velocity.X+Math.Sign(horizontal)*0.3f,-7f,7f);
                float vertical=delta.Y+21f-shot.HalfSize.Y;
                if(Math.Abs(vertical)>20f && vertical*shot.Velocity.Y<0f)shot.Velocity.Y*=0.8f;
                if(vertical< -20f && shot.Velocity.Y> -8f)shot.Velocity.Y-=0.3f;
                else if(vertical>20f && shot.Velocity.Y<8f)shot.Velocity.Y+=0.3f;
                shot.Velocity.Y=Math.Min(10f,shot.Velocity.Y+0.1f);
            }
            else if(shot.PillarNpc==423 || shot.PillarNpc==410)
            {
                if(shot.PillarNpc==NPCID.NebulaBeast && shot.PillarAi2==1f && ++shot.PillarTimer<60f)
                    shot.Velocity.X*=0.7f;
                else
                {
                    int direction=Math.Sign(delta.X);if(direction==0)direction=shot.PillarDirection;
                    if(Math.Sign(shot.Velocity.X)!=direction)shot.Velocity.X*=shot.PillarNpc==423?0.85f:0.9f;
                    float speed=shot.PillarNpc==423?10f:6f;
                    if(Math.Abs(shot.Velocity.X)>speed)
                    { if(shot.Velocity.Y==0f)shot.Velocity*=0.8f; }
                    else shot.Velocity.X=MathHelper.Clamp(shot.Velocity.X+direction*0.2f,-speed,speed);
                }
                shot.Velocity.Y=Math.Min(10f,shot.Velocity.Y+0.3f);
            }
            else if(shot.PillarNpc==409)
            {
                if(shot.PillarAi2>0f && shot.Velocity.Y==0f)
                {
                    shot.Velocity.X*=0.9f;shot.PillarTimer--;
                    if(shot.PillarTimer<=0f){shot.PillarAi2--;shot.PillarTimer=shot.PillarAi2>0f?60f:0f;}
                }
                else
                {
                    if(Math.Sign(shot.Velocity.X)!=Math.Sign(delta.X))shot.Velocity.X*=0.8f;
                    shot.Velocity.X=MathHelper.Clamp(shot.Velocity.X+Math.Sign(delta.X)*0.5f,-2f,2f);
                }
                shot.Velocity.Y=Math.Min(10f,shot.Velocity.Y+0.3f);
            }
            else if(shot.PillarNpc==516)
            {
                shot.Velocity=(shot.Velocity*14f+NormalizeAmbient(delta)*(shot.Velocity.Length()+1f/12f))/15f;
                if(shot.Velocity.LengthSquared()<36f)shot.Velocity*=1.05f;
            }
            else if(shot.PillarNpc==407)
            {
                Vector2 desired=delta-new Vector2(0f,250f);float length=desired.Length();
                desired=length<20f?shot.Velocity:NormalizeAmbient(desired)*(length<40f?1.75f:length<80f?3.25f:5f);
                shot.Velocity.X=ApproachEyeSpeed(shot.Velocity.X,desired.X,0.15f);
                shot.Velocity.Y=ApproachEyeSpeed(shot.Velocity.Y,desired.Y,0.15f);
            }
            else if(shot.PillarNpc==NPCID.NebulaBrain)
            {
                int facing=delta.X==0f?shot.PillarDirection:Math.Sign(delta.X);
                Vector2 mouthOffset=new Vector2(facing*20f,6f);
                Vector2 aim=delta-mouthOffset;
                if(tick%6==1 && aim.LengthSquared()<=160000f)
                    shot.PillarBrainObstructed=!Collision.CanHit(shot.Origin,1,1,player,1,1);
                if(aim.LengthSquared()>160000f || shot.PillarBrainObstructed)
                {
                    if(aim.LengthSquared()>49f)aim=NormalizeAmbient(aim)*7f;
                    shot.Velocity=(shot.Velocity*29f+aim)/30f;
                }
                else shot.Velocity*=0.98f;
            }
            else if(shot.PillarNpc==406)
            {
                if(shot.Velocity.LengthSquared()>16f)shot.Velocity*=0.95f;
                shot.Velocity*=0.99f;
            }
            else if(shot.PillarNpc==421 && shot.CultistAge==5)
            { shot.Origin=player-new Vector2(0f,21f);shot.Velocity=Vector2.Zero;return; }
            else if(shot.PillarNpc==405 || shot.PillarNpc==421)
            {
                float speed=shot.PillarNpc==405?8f:5.5f;
                if(shot.PillarNpc==NPCID.NebulaHeadcrab && shot.CultistAge==1)
                    delta.Y-=playerHalfHeight;
                if(shot.CultistAge==1 || shot.CultistAge==0)
                    shot.Velocity=(shot.Velocity*49f+NormalizeAmbient(delta)*(speed+delta.Length()/100f))/50f;
                else if(shot.CultistAge==2)shot.Velocity=(shot.Velocity*2f+NormalizeAmbient(delta)*(shot.PillarNpc==405?6f:3f))/3f;
            }
            else if(shot.PillarNpc==418)
            {
                shot.PillarTimer++;
                if(shot.CultistAge==1)
                {
                    if(shot.Velocity.LengthSquared()>4f)shot.Velocity*=0.75f;
                    else shot.Velocity=Vector2.Lerp(shot.Velocity,NormalizeAmbient(delta)*0.1f,0.25f);
                    if(shot.PillarTimer>=20f) { shot.CultistAge=2;shot.PillarTimer=0f;shot.Velocity=NormalizeAmbient(new Vector2(shot.PillarAi2,shot.PillarAi3))*9f; }
                }
                else if(shot.CultistAge==2)
                    shot.Velocity=(shot.Velocity*59f+NormalizeAmbient(delta)*(shot.Velocity.Length()+16f))/60f;
                else if(shot.CultistAge==4)shot.Velocity*=0.95f;
                else
                {
                    Vector2 side=delta-new Vector2(delta.X<0f?-175f:175f,175f);
                    shot.Velocity=(shot.Velocity*59f+NormalizeAmbient(side)*8f)/60f;
                }
            }
            else
            {
                if(shot.PillarNpc==419)
                {
                    if(shot.PillarAi2>0f)shot.PillarAi2--;
                    if(shot.PillarAi2==0f)shot.PillarAi2=-1f;
                    else if(shot.PillarAi2<0f && shot.PillarAi2>-6f)
                    { shot.PillarAi2--;shot.Velocity.X*=0.9f; }
                    else if(shot.PillarAi2==-6f)
                    { shot.PillarAi2--;shot.Velocity=NormalizeAmbient(delta-new Vector2(0f,51f))*16f; }
                    else if(shot.PillarAi2< -6f)
                    {
                        shot.PillarAi2--;
                        if(shot.Velocity.Y==0f)shot.PillarAi2=60f;
                        else if(shot.PillarAi2< -16f)shot.Velocity.Y=Math.Min(24f,shot.Velocity.Y+0.15f);
                    }
                }
                else if(shot.AmbientStyle==3 && Math.Abs(shot.Velocity.X)<shot.AmbientSpeed)
                    shot.Velocity.X+=MathHelper.Clamp(Math.Sign(delta.X)*shot.AmbientSpeed-shot.Velocity.X,-0.1f,0.1f);
                if(shot.AmbientGravity)shot.Velocity.Y=Math.Min(10f,shot.Velocity.Y+(shot.PillarNpc==425 && shot.PillarAi2==1f?0.1f:0.3f));
            }
            Vector2 allowed=shot.AmbientTile?Collision.TileCollision(shot.Origin-shot.HalfSize,shot.Velocity,
                (int)(shot.HalfSize.X*2),(int)(shot.HalfSize.Y*2),false):shot.Velocity;
            shot.Origin+=allowed;
            // Native NPC collision consumes the permitted displacement, then
            // zeros a blocked velocity axis. A partial landing is not falling.
            shot.Velocity=new Vector2(Math.Abs(allowed.X-shot.Velocity.X)>0.01f?0f:shot.Velocity.X,
                Math.Abs(allowed.Y-shot.Velocity.Y)>0.01f?0f:shot.Velocity.Y);
        }
    }
}
