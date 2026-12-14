using System;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.IO;

namespace TerrariaAssist
{
    internal sealed partial class MoonLordMovement
    {
        internal struct Move
        {
            public int Direction;
            public bool Jump;
            public bool Drop;
        }

        private struct Threat
        {
            public Vector2 Origin, Velocity, HalfSize, Emitter, EmitterVelocity, BoltEyeSize;
            public float Weight, EyeCos, EyeSin, BoltAim, BoltOpening;
            public int Starts, Ends, EyePhase, EyeTimer, Rush, HeldUntil, BoltLock;
            public bool TracksEye, LiveBolt, HandSphere, PredictedBolt, DetachedBolt;
            public float CultistTurn, PlanteraAge;
            public int PlanteraShot;
            public bool PlanteraBody, TileBound;
            public bool CultistFireball;
            public int CultistUpdates,CultistAge;
            public bool CultistPredicted;
            public bool CultistAncientLight;
            public float CultistAimOffset,CultistSpeed;
            public int CultistLead;
            public int CultistEmitterThreat;
            public bool AmbientNpc,AmbientGravity,AmbientTile;
            public bool AmbientShooter;
            public int AmbientProjectile,AmbientStyle;
            public float AmbientSpeed;
            public int PillarNpc,PillarShot,PillarLife,PillarDirection,PillarAlpha;
            public float PillarTimer,PillarAi2,PillarAi3;
            public bool PillarTile;
            public bool PillarMayJump,PillarBurstForecast,PillarRifleCast;
            public int PillarBurstTick;
            public bool PillarRandomLaunch,PillarHomingTarget,PillarBrainObstructed;
        }

        private struct Ray
        {
            public Vector2 Origin, Velocity, EyeOffset;
            public float Angle, Sweep, Width, Opening;
            public int Fires, FirstDamage, Ends;
            public bool FollowsCore, Detached;
        }

        private struct PathCost
        {
            public float RayHits, Impact, Danger, Utility, ImminentImpact, TerrainLoss, SteeringPenalty, BattleDrift, PillarPursuitImpact, MoonClearance;
            public int CloseCalls,LiquidSteps;
            public bool Lands,Incomplete,UnsafeLanding;
            public Vector2 FirstPosition, SecondPosition, ThirdPosition;
            public float Risk { get { return RayHits * 100f + ImminentImpact*100f + Impact + Math.Min(8f,MoonClearance); } }
            public bool BetterThan(PathCost other)
            {
                if(LiquidSteps!=other.LiquidSteps && !float.IsInfinity(TerrainLoss) && !float.IsInfinity(other.TerrainLoss) &&
                    UnsafeLanding==other.UnsafeLanding && RayHits==other.RayHits && ImminentImpact==other.ImminentImpact)
                    return LiquidSteps<other.LiquidSteps;
                if(PillarPursuitImpact!=other.PillarPursuitImpact && RayHits==other.RayHits &&
                    !float.IsInfinity(TerrainLoss) && !float.IsInfinity(other.TerrainLoss))
                {
                    if(UnsafeLanding!=other.UnsafeLanding)return !UnsafeLanding;
                    if(ImminentImpact!=other.ImminentImpact)return ImminentImpact<other.ImminentImpact;
                    return PillarPursuitImpact<other.PillarPursuitImpact;
                }
                if(TerrainLoss!=other.TerrainLoss)return TerrainLoss<other.TerrainLoss;
                if(BattleDrift!=other.BattleDrift && RayHits==other.RayHits &&
                    ImminentImpact==other.ImminentImpact)
                    return BattleDrift<other.BattleDrift;
                // Only comparable routes trade a small future risk difference
                // for a steadier steering direction. Imminent hits always win.
                if((SteeringPenalty>0f || other.SteeringPenalty>0f) &&
                    RayHits==other.RayHits && ImminentImpact==other.ImminentImpact)
                {
                    if(Risk==0f && other.Risk==0f)
                        return Danger+Utility+SteeringPenalty*6f<other.Danger+other.Utility+other.SteeringPenalty*6f;
                    float adjusted=Risk+SteeringPenalty,otherAdjusted=other.Risk+other.SteeringPenalty;
                    if(adjusted!=otherAdjusted)return adjusted<otherAdjusted;
                }
                if (Risk != other.Risk) return Risk < other.Risk;
                return Danger + Utility < other.Danger + other.Utility;
            }
        }

        private struct Route
        {
            public int Direction, LaterDirection, SteerUntil, FlyAfter, FlyUntil, FlyAgainAfter, FlyAgainUntil, DropUntil;

            public Move First
            {
                get { return new Move { Direction = SteerUntil > 0 ? Direction : LaterDirection,
                    Jump = FlyingAt(1), Drop = DropUntil > 0 }; }
            }

            public bool FlyingAt(int tick)
            {
                return (tick > FlyAfter && tick <= FlyUntil) || (tick > FlyAgainAfter && tick <= FlyAgainUntil);
            }

            public void Advance(int ticks)
            {
                SteerUntil = Math.Max(0,SteerUntil - ticks);
                FlyAfter = Math.Max(0,FlyAfter - ticks);
                FlyUntil = Math.Max(0,FlyUntil - ticks);
                FlyAgainAfter = Math.Max(0,FlyAgainAfter - ticks);
                FlyAgainUntil = Math.Max(0,FlyAgainUntil - ticks);
                DropUntil = Math.Max(0,DropUntil - ticks);
            }
        }

        private struct RunningSpeed
        {
            public float Ground, Air, GroundAcceleration, AirAcceleration, Slowdown;
        }

        private const int ThreatHorizon = 56, RayWarning = 72, RayHorizon = 180, Preparation = 205;
        private static readonly Route[] Routes = {
            new Route { SteerUntil = RayHorizon },
            new Route { SteerUntil = RayHorizon, FlyUntil = RayHorizon },
            new Route { SteerUntil = RayHorizon, DropUntil = 3 },
            new Route { SteerUntil = RayHorizon, FlyUntil = 28 },
            new Route { SteerUntil = RayHorizon, FlyUntil = 60 },
            new Route { SteerUntil = RayHorizon, FlyAfter = 24, FlyUntil = RayHorizon },
            new Route { SteerUntil = RayHorizon, FlyAfter = 48, FlyUntil = RayHorizon },
            new Route { SteerUntil = 28 },
            new Route { SteerUntil = 12 },
            new Route { SteerUntil = 28, FlyUntil = 66 },
            new Route { SteerUntil = 46, FlyUntil = 60, LaterDirection = -1 },
            new Route { SteerUntil = 28, FlyAfter = 24, FlyUntil = RayHorizon },
            new Route { SteerUntil = 28, LaterDirection = -1 },
            new Route { SteerUntil = 24, DropUntil = 3 },
            new Route { SteerUntil = 60, FlyUntil = 115, LaterDirection = -1 },
            new Route { SteerUntil = 24, FlyUntil = 118, LaterDirection = -1 },
            new Route { SteerUntil = 72, FlyAfter = 24, FlyUntil = 130, LaterDirection = -1 },
            new Route { SteerUntil = 48, FlyUntil = 122 }
        };
        private static readonly Route[] EvasionAlternatives = {
            new Route { SteerUntil = 92, FlyUntil = 90, FlyAgainAfter = 116, FlyAgainUntil = 180 },
            new Route { SteerUntil = 80, FlyUntil = 65, FlyAgainAfter = 95, FlyAgainUntil = 151 },
            new Route { SteerUntil = 70, FlyUntil = 76, FlyAgainAfter = 107, FlyAgainUntil = 175 },
            new Route { SteerUntil = 96, FlyUntil = 92, LaterDirection = -1 },
            new Route { SteerUntil = 40, FlyUntil = 90, LaterDirection = -1 },
            new Route { SteerUntil = 86, FlyAfter = 16, FlyUntil = 108, LaterDirection = -1 },
            new Route { SteerUntil = 44, FlyAfter = 36, FlyUntil = 134 },
            new Route { SteerUntil = 64, FlyAfter = 16, FlyUntil = 90 },
            new Route { SteerUntil = 80, FlyAfter = 32, FlyUntil = 140 },
            new Route { SteerUntil = 40, DropUntil = 3, FlyAfter = 30, FlyUntil = 124 },
            new Route { SteerUntil = 80, DropUntil = 3, FlyAfter = 30, FlyUntil = 96, LaterDirection = -1 }
        };
        private static readonly Route[] BarrageRoutes = {
            new Route { SteerUntil = RayHorizon },
            new Route { SteerUntil = 16 },
            new Route { SteerUntil = 24, LaterDirection = -1 },
            new Route { SteerUntil = 30, DropUntil = 3 },
            new Route { SteerUntil = RayHorizon, FlyUntil = 14 },
            new Route { SteerUntil = RayHorizon, FlyUntil = 30 },
            new Route { SteerUntil = RayHorizon, FlyAfter = 10, FlyUntil = 25 }
        };
        private static readonly Route[] BarrageAlternatives = {
            new Route { SteerUntil = 9, LaterDirection = -1 },
            new Route { SteerUntil = 15, LaterDirection = -1, FlyAfter = 12, FlyUntil = 28 },
            new Route { SteerUntil = 25, DropUntil = 3, FlyAfter = 18, FlyUntil = 33 },
            new Route { SteerUntil = 18, FlyUntil = 12, FlyAgainAfter = 27, FlyAgainUntil = 42 },
            new Route { SteerUntil = RayHorizon, FlyAfter = 17, FlyUntil = 33 }
        };
        private static readonly Route[] CultistEscapeRoutes = {
            new Route { SteerUntil=RayHorizon,FlyAfter=2,FlyUntil=ThreatHorizon },
            new Route { SteerUntil=RayHorizon,FlyUntil=ThreatHorizon },
            new Route { SteerUntil=18,FlyUntil=ThreatHorizon },
            new Route { SteerUntil=RayHorizon,FlyUntil=42 },
            new Route { SteerUntil=18,LaterDirection=-1,FlyUntil=ThreatHorizon },
            new Route { SteerUntil=RayHorizon,FlyUntil=8 },
            new Route { SteerUntil=RayHorizon,DropUntil=8 }
        };
        private readonly Threat[] threats = new Threat[160];
        private readonly Threat[] projectedThreats = new Threat[160];
        private readonly bool[] impacted = new bool[160];
        private readonly Ray[] rays = new Ray[12], projectedRays = new Ray[12];
        private readonly Vector2[,] rayDrift = new Vector2[12,RayHorizon+1];
        private Player wingSimulation;
        private NPC coreSimulation;
        private Player runSamplePlayer;
        private int runSampleWing;
        private float runSampleGroundSpeed, runSampleMaximum;
        private RunningSpeed running;
        private int threatCount, rayCount;
        private int nextRay;
        private bool activeRay, hasBeamRoute;
        private Route beamRoute;
        private PathCost lastPath;
        internal float LastProjectedSevereHits { get; private set; }
        internal float LastProjectedRisk { get { return lastPath.Risk; } }
        internal Vector2 LastGoal;
        internal bool CombatApproachActive;
        internal Vector2? MoonFollowingWaypoint;
        private bool onSolidApproach;
        internal bool Defending { get { return activeRay || nextRay <= 36; } }

        internal bool ShouldPauseFire(Move move)
        {
            return (move.Jump || move.Drop) && (rayCount > 0 || threatCount > 0);
        }

        // The pilot is called synchronously by Player.Update. Game logic and
        // rendering need the rest of the 16.7ms frame at 60Hz.
        internal const double PillarPlanBudgetMs=4.5d;
        private static readonly int[] PillarBasicOrder={0,4,1,5,3,2,6};
        private Route pillarCachedRoute;
        private Vector2 pillarCachedGoal;
        private int pillarPlanReuse,pillarPlanMode;
        internal int PillarReusedPlans { get; private set; }
        internal int PillarBudgetStops { get; private set; }

        internal void CancelRoute() { hasBeamRoute=false;pillarPlanReuse=0; }

        internal Vector2? ExpectedCenter(int elapsed)
        {
            if (elapsed == 1) return lastPath.FirstPosition;
            if (elapsed == 2) return lastPath.SecondPosition;
            if (elapsed == 3) return lastPath.ThirdPosition;
            return null;
        }

        internal Move FollowRoute(Move first, int elapsedTicks)
        {
            if (!hasBeamRoute || elapsedTicks <= 0) return first;
            Route remaining = beamRoute;
            remaining.Advance(elapsedTicks);
            return remaining.First;
        }

        internal static bool IsPartOf(NPC part, int coreIndex)
        {
            return part != null && part.active && part.life > 0 &&
                ((part.type == NPCID.MoonLordCore && part.whoAmI == coreIndex) ||
                ((part.type == NPCID.MoonLordHead || part.type == NPCID.MoonLordHand ||
                  part.type == NPCID.MoonLordFreeEye) && (int)part.ai[3] == coreIndex));
        }

        internal static bool CanDamage(NPC npc, int coreIndex)
        {
            return IsPartOf(npc, coreIndex) && !npc.dontTakeDamage && npc.type != NPCID.MoonLordFreeEye;
        }

        internal static int RayWindup(NPC eye)
        {
            bool head = eye.type == NPCID.MoonLordHead;
            if (!head && eye.type != NPCID.MoonLordFreeEye) return -1;
            int rayAttack = head ? 1 : 4;
            if (eye.ai[0] != rayAttack) return -1;
            int timer = (int)eye.ai[1];
            int start = 0;
            int count = head ? NPC.MoonLordAttacksArray.GetLength(2) : NPC.MoonLordAttacksArray2.GetLength(1);
            for (int i = 0; i < count; i++)
            {
                int duration = head ? NPC.MoonLordAttacksArray[2,1,i] : NPC.MoonLordAttacksArray2[1,i];
                if (timer < start + duration)
                {
                    int state = head ? NPC.MoonLordAttacksArray[2,0,i] : NPC.MoonLordAttacksArray2[0,i];
                    return state == rayAttack && timer - start < 180 ? 180 - (timer - start) : -1;
                }
                start += duration;
            }
            return -1;
        }

        internal static int NextRayIn(NPC eye)
        {
            bool head = eye.type == NPCID.MoonLordHead;
            if ((!head && eye.type != NPCID.MoonLordFreeEye) || eye.ai[0] < 0f)
                return int.MaxValue;
            int start = 0, first = int.MaxValue;
            int count = head ? NPC.MoonLordAttacksArray.GetLength(2) : NPC.MoonLordAttacksArray2.GetLength(1);
            int timer = (int)eye.ai[1];
            for (int i = 0; i < count; i++)
            {
                int state = head ? NPC.MoonLordAttacksArray[2,0,i] : NPC.MoonLordAttacksArray2[0,i];
                if (state == (head ? 1 : 4))
                {
                    int fireAt = start + 180;
                    if (fireAt > timer) return fireAt - timer;
                    first = Math.Min(first,fireAt);
                }
                start += head ? NPC.MoonLordAttacksArray[2,1,i] : NPC.MoonLordAttacksArray2[1,i];
            }
            return first == int.MaxValue ? first : start + first - timer;
        }

        internal Move Choose(Player player, NPC core, Vector2 preferred, Move last,
            MoonLordArena arena = null)
        {
            Observe(player,core);
            return Plan(player,core,preferred,last,arena);
        }

        internal void Observe(Player player, NPC core)
        {
            pillarForecast=false;
            cultistForecast=false;
            cultistArcCount=0;
            threatCount = 0;
            rayCount = 0;
            nextRay = int.MaxValue;
            activeRay = false;
            CollectThreats(player, core);
            if (rayCount == 0 && threatCount == 0) CancelRoute();
        }

        internal Move Plan(Player player, NPC core, Vector2 preferred, Move last,
            MoonLordArena arena, int elapsedTicks = 3)
        {
            var best = new Move();
            var bestCost = new PathCost { RayHits = float.PositiveInfinity, TerrainLoss=float.PositiveInfinity };
            var bestRoute = new Route();
            bool up = Collision.up, down = Collision.down;
            long deadline=pillarForecast?System.Diagnostics.Stopwatch.GetTimestamp()+
                (long)(System.Diagnostics.Stopwatch.Frequency*(PillarPlanBudgetMs/1000d)):0;
            bool pillarCutShort=false;
            try
            {
                bool grounded = IsGrounded(player);
                if(pillarForecast)
                {
                    solarFloorByTile.Clear();SolarFloorQueries=0;
                    pillarSteeringAge=Math.Min(ShieldTurnWindow,pillarSteeringAge+Math.Max(1,elapsedTicks));
                }
                ReadRunningSpeed(player,grounded);
                bool canRise = grounded || player.jump > 0 || (player.wingsLogic > 0 && player.wingTime > 0);
                float reserve = CombatMobility.Reserve(player,pillarForecast?0.60f:cultistForecast?0.45f:0.68f);
                bool routingBeam = rayCount > 0;
                bool moonApproach=CombatApproachActive && !cultistForecast && !pillarForecast &&
                    !routingBeam && nextRay>Preparation && (grounded || player.wingsLogic<=0 || player.wingTime>=reserve);
                bool barrage=moonApproach || threatCount>0 || cultistForecast && (cultistArcCount>0 || cultistCastWarning ||
                    cultistRitualDanger || CultistRitualStaging || CultistDragonCount>0) ||
                    pillarForecast && (PillarFinishing || pillarBeamCount>0 || pillarWormCount>0 || PillarNavFlight || PillarRecoveringTerrain || CombatApproachActive);
                bool recovering = !activeRay && (nextRay <= Preparation ||
                    (!grounded && player.wingTime < reserve && player.wingsLogic > 0));
                int duration = recovering ? 60 : routingBeam || !barrage ? 36 : ThreatHorizon;
                if (routingBeam)
                    for (int i = 0; i < rayCount; i++) duration = Math.Max(duration,Math.Min(RayHorizon,rays[i].Ends));
                bool canDrop = (moonApproach || routingBeam || threatCount > 0 || pillarForecast && CombatApproachActive || cultistForecast && cultistArcCount>0 || pillarForecast && pillarBeamCount>0) &&
                    grounded && arena != null && (arena.CanDrop(player) ||
                        CombatApproachActive && preferred.Y>player.Center.Y+24f ||
                        cultistForecast && CultistRitualStaging && preferred.Y>player.Center.Y+24f &&
                        player.wingsLogic>0 && player.wingTime>CombatMobility.Reserve(player,0.25f));
                if (Defending || recovering && !cultistForecast)
                    preferred = arena == null ? player.Center : arena.LandingGoal(player,recovering);
                if (arena != null && !(pillarForecast && PillarDescending) && !PillarRecoveringTerrain && !CombatApproachActive && !(pillarForecast && PillarObjectiveAdvance && (PillarFinishing || PillarReturning)) && !(cultistForecast && CultistGround!=null && CultistGround.HasLane))
                    preferred = arena.Guide(player,preferred);
                LastGoal=preferred;
                onSolidApproach=CombatApproachActive && grounded && CombatGeometry.HasSolidFooting(player);
                Move ledgeStep;
                if(onSolidApproach && (moonApproach || pillarForecast) &&
                    TryStepOffLedge(player,preferred,pillarForecast?PillarFollowingWaypoint:MoonFollowingWaypoint,out ledgeStep))
                {
                    PathCost opening=ScorePath(player,core,new Route{Direction=ledgeStep.Direction,SteerUntil=12},
                        grounded,preferred,arena,recovering,reserve,18);
                    if(opening.Risk==0f && opening.CloseCalls==0 && opening.LiquidSteps==0 && opening.TerrainLoss==0f)
                    {
                        CancelRoute();
                        lastPath=opening;
                        LastProjectedSevereHits=opening.RayHits;
                        return ledgeStep;
                    }
                }
                int currentPillarMode=(PillarFinishing?1:0)|(PillarReturning?2:0)|(PillarEngaging?4:0)|
                    (PillarNavFlight?8:0)|(CombatApproachActive?16:0)|(PillarRecoveringTerrain?32:0)|(PillarDescending?64:0);
                if(pillarForecast && pillarPlanReuse>0 && elapsedTicks==1 && currentPillarMode==pillarPlanMode &&
                    Vector2.DistanceSquared(pillarCachedGoal,preferred)<38f*38f)
                {
                    Route continuation=pillarCachedRoute;
                    continuation.Advance(1);
                    Move next=continuation.First;
                    if((!next.Jump || canRise) && (!next.Drop || canDrop))
                    {
                        // Recheck the live inputs before reusing the action.
                        // A newly imminent shot or edge triggers a full search now.
                        PathCost prefix=ScorePath(player,core,continuation,grounded,preferred,arena,recovering,reserve,nearbyNebulaPursuit?24:16);
                        if(prefix.Risk==0f && prefix.CloseCalls==0 && prefix.LiquidSteps==0 && prefix.TerrainLoss==0f)
                        {
                            pillarPlanReuse--;pillarCachedRoute=continuation;PillarReusedPlans++;
                            if(hasBeamRoute)beamRoute=continuation;
                            RememberPillarSteering(next.Direction);
                            lastPath=prefix;LastProjectedSevereHits=prefix.RayHits;
                            return next;
                        }
                    }
                }
                pillarPlanReuse=0;
                var floorCost = new PathCost { RayHits = float.PositiveInfinity, TerrainLoss=float.PositiveInfinity };
                var floorRoute = new Route();
                bool hasSafeFloorRoute = false;
                bool castPreparation=false;
                for(int threat=0;!pillarForecast && threat<threatCount;threat++)
                    if(threats[threat].CultistPredicted || threats[threat].AmbientShooter) { castPreparation=true;break; }
                if(hasBeamRoute)
                {
                    beamRoute.Advance(elapsedTicks);
                    if(beamRoute.SteerUntil==0 && beamRoute.LaterDirection==0 && beamRoute.FlyUntil==0 &&
                        beamRoute.FlyAgainUntil==0 && beamRoute.DropUntil==0)hasBeamRoute=false;
                }
                if (hasBeamRoute)
                {
                    // Continue the selected timed maneuver unless new geometry or attacks make a better route necessary.
                    bestRoute = beamRoute;
                    best = bestRoute.First;
                    bestCost = ScorePath(player,core,beamRoute,grounded,preferred,arena,recovering,reserve,duration,deadline);
                }
                bool longFlight=cultistForecast && (CultistRitualStaging || pillarForecast && (PillarNavFlight || PillarObjectiveAdvance && threatCount>0 || pillarWormCount>0));
                int additionalApproaches=barrage &&
                    (pillarForecast && (PillarObjectiveAdvance || PillarRecoveringTerrain || pillarWormCount>0) ||
                    cultistForecast && !pillarForecast && CultistRitualPath)?PillarApproachRoutes.Length:0;
                int patterns = routingBeam ? Routes.Length + EvasionAlternatives.Length :
                    !barrage ? 2 : BarrageRoutes.Length + BarrageAlternatives.Length +
                        (cultistForecast ? CultistEscapeRoutes.Length : 0) +
                        (longFlight ? CultistRitualRoutes.Length : 0)+additionalApproaches;
                int preferredDirection=Math.Sign(preferred.X-player.Center.X);
                for (int slot = 0; slot < patterns; slot++)
                {
                    if(deadline!=0 && System.Diagnostics.Stopwatch.GetTimestamp()>=deadline)
                    { pillarCutShort=true;break; }
                    int action=pillarForecast && barrage && !routingBeam && slot<PillarBasicOrder.Length?PillarBasicOrder[slot]:slot;
                    if(pillarForecast && PillarNavFlight && longFlight)
                    {
                        int sustainedClimb=BarrageRoutes.Length+BarrageAlternatives.Length+CultistEscapeRoutes.Length;
                        if(slot==2)action=sustainedClimb;
                        else if(slot==sustainedClimb)action=PillarBasicOrder[2];
                    }
                    if (routingBeam && action >= Routes.Length && bestCost.Risk == 0f) break;
                    if (!routingBeam && action >= BarrageRoutes.Length && bestCost.Risk == 0f &&
                        !cultistForecast) break;
                    for (int side = -1; side <= 1; side++)
                    {
                        int direction=pillarForecast && preferredDirection!=0?-side*preferredDirection:side;
                        Route route = !routingBeam ?
                            (action < BarrageRoutes.Length ? BarrageRoutes[action] :
                                action < BarrageRoutes.Length+BarrageAlternatives.Length ?
                                    BarrageAlternatives[action-BarrageRoutes.Length] :
                                    action < BarrageRoutes.Length+BarrageAlternatives.Length+CultistEscapeRoutes.Length ?
                                    CultistEscapeRoutes[action-BarrageRoutes.Length-BarrageAlternatives.Length] :
                                    action<BarrageRoutes.Length+BarrageAlternatives.Length+CultistEscapeRoutes.Length+(longFlight?CultistRitualRoutes.Length:0)?
                                    CultistRitualRoutes[action-BarrageRoutes.Length-BarrageAlternatives.Length-CultistEscapeRoutes.Length] :
                                    PillarApproachRoutes[action-BarrageRoutes.Length-BarrageAlternatives.Length-CultistEscapeRoutes.Length-(longFlight?CultistRitualRoutes.Length:0)]) :
                            action < Routes.Length ? Routes[action] : EvasionAlternatives[action - Routes.Length];
                        route.Direction = direction;
                        route.LaterDirection *= direction;
                        Move candidate = route.First;
                        bool usesWings = route.FlyUntil > 0 || route.FlyAgainUntil > 0;
                        if ((candidate.Jump && !canRise) ||
                            (candidate.Drop && !canDrop) || (route.SteerUntil < RayHorizon && direction == 0)) continue;
                        if (!routingBeam && (usesWings || candidate.Drop) && hasSafeFloorRoute &&
                            !cultistForecast && !moonApproach) continue;
                        PathCost cost = ScorePath(player,core,route,grounded,preferred,arena,recovering,reserve,duration,deadline);
                        if(cost.Incomplete){pillarCutShort=true;break;}
                        if (!usesWings && cost.BetterThan(floorCost))
                        {
                            floorCost = cost;
                            floorRoute = route;
                        }
                        if (!usesWings && !candidate.Drop && cost.Risk == 0f && cost.LiquidSteps==0 && cost.TerrainLoss==0f) hasSafeFloorRoute = true;
                        if (!routingBeam && usesWings && cost.Risk >= floorCost.Risk &&
                            !cultistForecast && !moonApproach) continue;
                        if (candidate.Direction != last.Direction) cost.Utility += 0.9f;
                        if (cultistForecast && candidate.Direction!=CultistPreferredDirection) cost.Utility+=9f;
                        if (candidate.Jump != last.Jump) cost.Utility += routingBeam ? 5f : 4f;
                        if (usesWings && grounded && cost.Risk == 0f && floorCost.Risk == 0f &&
                            !(cultistForecast && CultistRitualStaging)) cost.Utility += 29f;
                        if (candidate.Drop) cost.Utility += 3f;
                        if (hasBeamRoute) cost.Utility += routingBeam ? 18f : cultistForecast ? 1.5f : 7f;
                        if (!cost.BetterThan(bestCost)) continue;
                        bestCost = cost;
                        best = candidate;
                        bestRoute = route;
                    }
                    if(pillarCutShort)break;
                }
                if (!routingBeam && !moonApproach && !(pillarForecast && PillarNavFlight && (PillarFinishing || PillarReturning || PillarEngaging)) && !castPreparation && hasSafeFloorRoute && (!cultistForecast || floorCost.Lands) && (!cultistForecast ||
                    !cultistCastWarning && !CultistLightningActive && !CultistRitualStaging &&
                    floorCost.Risk==0f && floorCost.CloseCalls==0 && preferred.Y>=player.Center.Y-40f) &&
                    (bestRoute.FlyUntil > 0 || bestRoute.FlyAgainUntil > 0))
                {
                    bestRoute = floorRoute;
                    best = bestRoute.First;
                    bestCost = floorCost;
                }
                if (!pillarCutShort && (bestCost.Risk > 0f || bestCost.CloseCalls > 0))
                {
                    Route seed = bestRoute;
                    for (int adjustment = 0; adjustment < 5 && !pillarCutShort; adjustment++)
                    for (int delta = -6; delta <= 6; delta += 4)
                    {
                        Route candidate = seed;
                        if (!AdjustTiming(ref candidate,adjustment,delta,duration)) continue;
                        bool newFlight = candidate.FlyUntil > 0 && seed.FlyUntil == 0;
                        if ((newFlight || candidate.First.Jump) && !canRise) continue;
                        PathCost cost = ScorePath(player,core,candidate,grounded,preferred,arena,recovering,reserve,duration,deadline);
                        if(cost.Incomplete){pillarCutShort=true;break;}
                        if (newFlight && hasSafeFloorRoute && cost.Risk >= bestCost.Risk) continue;
                        cost.Utility += 2f;
                        if (!cost.BetterThan(bestCost)) continue;
                        bestRoute = candidate;
                        best = candidate.First;
                        bestCost = cost;
                    }
                }
                if(pillarCutShort)
                {
                    PillarBudgetStops++;
                    // If the timed search found no viable answer, choose an
                    // immediate action from a small, fixed emergency set.
                    if(bestCost.Incomplete || float.IsPositiveInfinity(bestCost.Risk) ||
                        bestCost.ImminentImpact>0f || bestCost.RayHits>0f)
                    {
                        bestRoute=PillarImmediateRoute(player,core,preferred,arena,grounded,canRise,canDrop,
                            recovering,reserve,bestRoute,out bestCost);
                        best=bestRoute.First;
                    }
                }
                if (!canRise) best.Jump = false;
                if(pillarForecast && bestCost.Risk==0f && bestCost.LiquidSteps==0 && bestCost.TerrainLoss==0f)
                {
                    pillarCachedRoute=bestRoute;pillarCachedGoal=preferred;
                    pillarPlanMode=currentPillarMode;pillarPlanReuse=2;
                }
            }
            finally { Collision.up = up; Collision.down = down; }
            if(pillarForecast)RememberPillarSteering(best.Direction);
            lastPath = bestCost;
            LastProjectedSevereHits = bestCost.RayHits;
            if (rayCount > 0 || ((threatCount > 0 || cultistForecast && cultistArcCount>0) &&
                (bestCost.Risk > 0f || bestRoute.FlyUntil > 0 || bestRoute.DropUntil > 0 ||
                    bestRoute.SteerUntil < RayHorizon)))
            {
                beamRoute = bestRoute;
                hasBeamRoute = true;
            }
            else hasBeamRoute=false;
            return best;
        }

        private Route PillarImmediateRoute(Player player,NPC core,Vector2 preferred,MoonLordArena arena,
            bool grounded,bool canRise,bool canDrop,bool recovering,float reserve,Route previous,out PathCost bestCost)
        {
            int horizon=nearbyNebulaPursuit?18:12;
            Route best=previous;
            bestCost=ScorePath(player,core,previous,grounded,preferred,arena,recovering,reserve,horizon);
            for(int direction=-1;direction<=1;direction++)
            for(int action=0;action<3;action++)
            {
                if(action==1 && !canRise || action==2 && !canDrop)continue;
                var route=new Route {Direction=direction,SteerUntil=RayHorizon,
                    FlyUntil=action==1?8:0,DropUntil=action==2?3:0};
                PathCost cost=ScorePath(player,core,route,grounded,preferred,arena,recovering,reserve,horizon);
                if(cost.BetterThan(bestCost)){best=route;bestCost=cost;}
            }
            return best;
        }

        private static bool AdjustTiming(ref Route route, int adjustment, int delta, int duration)
        {
            switch (adjustment)
            {
                case 0:
                    if (route.Direction == route.LaterDirection) return false;
                    route.SteerUntil = route.SteerUntil >= duration ? 9 + delta :
                        Math.Max(1,Math.Min(duration,route.SteerUntil + delta));
                    return true;
                case 1:
                    if (route.FlyUntil <= 0) return false;
                    route.FlyAfter = Math.Max(0,Math.Min(route.FlyUntil-1,route.FlyAfter + delta));
                    return true;
                case 2:
                    if (route.FlyUntil <= 0 && delta < 0) return false;
                    route.FlyUntil = route.FlyUntil == 0 ? delta :
                        Math.Max(route.FlyAfter+1,Math.Min(duration,route.FlyUntil + delta));
                    return true;
                case 3:
                    if (route.FlyAgainUntil <= 0) return false;
                    route.FlyAgainAfter = Math.Max(route.FlyUntil,Math.Min(route.FlyAgainUntil-1,route.FlyAgainAfter + delta));
                    return true;
                default:
                    if (route.SteerUntil >= duration || delta < 0) return false;
                    route.LaterDirection = -route.Direction;
                    route.SteerUntil = Math.Min(duration,route.SteerUntil + delta);
                    return route.Direction != 0;
            }
        }

        private void ReadRunningSpeed(Player player, bool grounded)
        {
            bool hasWings = player.wingsLogic > 0 && ArmorIDs.Wing.Sets.Stats != null;
            var wings = hasWings ? player.GetWingStats(player.wingsLogic) : default(Terraria.DataStructures.WingStats);
            float observedSpeed = Math.Max(player.maxRunSpeed,player.accRunSpeed);
            if (grounded)
            {
                runSamplePlayer = player;
                runSampleWing = player.wingsLogic;
                runSampleMaximum = player.maxRunSpeed;
                runSampleGroundSpeed = observedSpeed;
            }
            bool hasGroundSample = runSamplePlayer == player && runSampleWing == player.wingsLogic &&
                runSampleMaximum == player.maxRunSpeed;
            float groundSpeed = grounded || !hasWings || observedSpeed > wings.AccRunSpeedOverride ? observedSpeed :
                hasGroundSample ? runSampleGroundSpeed : player.maxRunSpeed;
            float airMultiplier = hasWings ? Math.Max(0.05f,wings.AccRunAccelerationMult) : 1f;
            float groundAcceleration = player.runAcceleration / (grounded ? 1f : airMultiplier);
            running = new RunningSpeed { Ground = groundSpeed,
                Air = hasWings ? Math.Max(groundSpeed,wings.AccRunSpeedOverride) : observedSpeed,
                GroundAcceleration = Math.Max(0.01f,groundAcceleration),
                AirAcceleration = Math.Max(0.01f,groundAcceleration * airMultiplier),
                Slowdown = Math.Max(0.01f,player.runSlowdown) };
        }

        internal static bool IsGrounded(Player player)
        {
            if (Math.Abs(player.velocity.Y) >= 0.1f) return false;
            bool up = Collision.up, down = Collision.down;
            float fall = Collision.TileCollision(player.position,Vector2.UnitY,player.width,player.height).Y;
            Collision.up = up;
            Collision.down = down;
            return fall < 0.99f;
        }

        internal static float ForecastHorizontal(float velocity, int direction, bool grounded, bool hasWings,
            bool canAccelerate, float runSpeed, float speedCap, float acceleration, float slowdown)
        {
            if (direction != 0)
            {
                float signed = direction * velocity;
                if (signed < runSpeed)
                    return velocity + direction * (acceleration + (signed < -slowdown ? slowdown : 0f));
                if (signed < speedCap && canAccelerate)
                    return grounded || hasWings ? velocity + direction * acceleration * (hasWings ? 0.4f : 0.2f) : velocity;
            }
            float friction = grounded ? slowdown : slowdown * 0.5f;
            return velocity - MathHelper.Clamp(velocity,-friction,friction);
        }

        internal static bool HasImminentBarrage(Player player)
        {
            foreach (Projectile shot in Main.projectile)
            {
                if (shot == null || !shot.active || !shot.hostile) continue;
                int updates;
                switch (shot.type)
                {
                    case ProjectileID.PhantasmalDeathray:
                        if (shot.localAI[0] < 16 || shot.localAI[0] >= 179) continue;
                        Vector2 direction = shot.velocity;
                        Vector2 playerDelta = player.Center - shot.Center;
                        float along = Vector2.Dot(playerDelta,direction);
                        if (along < -36f || along > shot.localAI[1] + 96f) continue;
                        float drift = player.velocity.Length()*4f + Math.Abs(shot.ai[0])*Math.Max(0f,along)*4f;
                        if ((playerDelta-direction*Math.Max(0f,along)).LengthSquared() <
                            (58f+drift)*(58f+drift)) return true;
                        continue;
                    case ProjectileID.PhantasmalBolt: updates = 1 + shot.extraUpdates; break;
                    case ProjectileID.PhantasmalSphere:
                        if (shot.ai[0] >= 0f) continue;
                        updates = 2; break;
                    case ProjectileID.PhantasmalEye:
                        if ((shot.Center-player.Center).LengthSquared()>340f*340f) continue;
                        Threat eye=ReadPhantasmalEye(shot);
                        if(eye.Starts>6)continue;
                        Vector2 last=eye.Origin-player.Center;
                        for(int time=1;time<=16;time++)
                        {
                            Vector2 center=player.Center+player.velocity*time;
                            bool exploded=AdvancePhantasmalEye(ref eye,center);
                            Vector2 relative=eye.Origin-center;
                            Vector2 bounds=(exploded?new Vector2(15f):eye.HalfSize)+player.Size*0.5f+new Vector2(22f);
                            if(time>=eye.Starts && SweptHit(last,relative,bounds))return true;
                            if(exploded)break;
                            last=relative;
                        }
                        continue;
                    default: continue;
                }
                Vector2 entry = shot.Center - player.Center;
                Vector2 travel = shot.velocity * updates - player.velocity;
                bool bolt=shot.type==ProjectileID.PhantasmalBolt;
                float scanRange=bolt?510f:310f;
                if (entry.LengthSquared() > scanRange*scanRange || Vector2.Dot(entry,travel) >= 0f) continue;
                Vector2 end = entry + travel * (bolt?14f:7f);
                if (SweptHit(entry,end,(shot.Size + player.Size) * 0.5f + new Vector2(17f))) return true;
            }
            return false;
        }

        private void Add(Threat threat)
        {
            if (threatCount < threats.Length) threats[threatCount++] = threat;
        }

        private void CollectThreats(Player player, NPC core)
        {
            int coreIndex = core.whoAmI;
            foreach (NPC npc in Main.npc)
            {
                if (!IsPartOf(npc, coreIndex)) continue;
                nextRay = Math.Min(nextRay,NextRayIn(npc));
                int starts = RayWindup(npc);
                if (starts > 0 && starts <= RayWarning && rayCount < rays.Length)
                    AddRay(new Ray { Origin = npc.Center, Velocity = npc.velocity,
                        FollowsCore = HeadFollowsCore(npc,core), Detached = npc.type == NPCID.MoonLordFreeEye,
                        Opening = Math.Max(0f,npc.localAI[1]-starts*0.05f),
                        Width = npc.type == NPCID.MoonLordHead ? 36f : 14.4f,
                        Fires = starts, FirstDamage = starts + 19, Ends = starts + 179 });
                ForecastBoltVolley(npc);
            }

            // Add long rays before the projectile swarm. Their motion is angular, not a moving hitbox.
            foreach (Projectile projectile in Main.projectile)
            {
                if (projectile == null || !projectile.active || !projectile.hostile ||
                    projectile.type != ProjectileID.PhantasmalDeathray) continue;
                int sourceIndex = (int)projectile.ai[1];
                if (sourceIndex < 0 || sourceIndex >= Main.npc.Length || !IsPartOf(Main.npc[sourceIndex], coreIndex)) continue;
                activeRay = true;
                NPC source = Main.npc[sourceIndex];
                if (rayCount < rays.Length)
                {
                    bool detached = source.type == NPCID.MoonLordFreeEye;
                    AddRay(new Ray { Origin = projectile.Center, Velocity = source.velocity,
                        FollowsCore = HeadFollowsCore(source,core), Detached = detached,
                        Width = detached ? 14.4f : 36f, Opening = source.localAI[1],
                        EyeOffset = RayEyeOffset(source.localAI[0].ToRotationVector2(),source.localAI[1],detached),
                        FirstDamage = Math.Max(0,20 - (int)projectile.localAI[0]), Ends = 180 - (int)projectile.localAI[0],
                        Angle = (float)Math.Atan2(projectile.velocity.Y,projectile.velocity.X), Sweep = projectile.ai[0] });
                }
            }
            foreach (Projectile projectile in Main.projectile)
            {
                if (projectile == null || !projectile.active || !projectile.hostile ||
                    Vector2.DistanceSquared(projectile.Center, player.Center) > 1850 * 1850) continue;
                float weight;
                switch (projectile.type)
                {
                    case ProjectileID.PhantasmalSphere:
                        if (projectile.ai[0] >= 0)
                        {
                            ForecastSphere(projectile,coreIndex);
                            continue;
                        }
                        weight = 79; break;
                    case ProjectileID.PhantasmalEye: weight = 61; break;
                    case ProjectileID.PhantasmalBolt: weight = 44; break;
                    case ProjectileID.MoonLeech: weight = 30; break;
                    default: continue;
                }
                int updates = projectile.type == ProjectileID.PhantasmalSphere ? 2 : 1 + projectile.extraUpdates;
                bool eye = projectile.type == ProjectileID.PhantasmalEye;
                Vector2 travel = projectile.velocity * updates;
                Vector2 relative = player.Center - projectile.Center;
                float closest = travel.LengthSquared() < 0.01f ? 0f :
                    MathHelper.Clamp(Vector2.Dot(relative,travel) / travel.LengthSquared(),0,ThreatHorizon);
                if ((relative - travel * closest).LengthSquared() > (eye ? 640 * 640 : 530 * 530)) continue;
                Threat threat=eye?ReadPhantasmalEye(projectile):new Threat
                {
                    Origin=projectile.Center, Velocity=travel, HalfSize=projectile.Size*0.5f,
                    Ends=Math.Max(1,projectile.timeLeft/updates), LiveBolt=projectile.type==ProjectileID.PhantasmalBolt
                };
                if(threat.Starts>ThreatHorizon)continue;
                threat.Weight=Math.Max(weight,projectile.damage*0.65f);
                Add(threat);
            }
        }

        private static Threat ReadPhantasmalEye(Projectile projectile)
        {
            int phase=(int)projectile.ai[0];
            return new Threat
            {
                Origin=projectile.Center, Velocity=projectile.velocity, HalfSize=projectile.Size*0.5f,
                Starts=phase<2?(phase==0?135:90)-(int)projectile.localAI[0]:0,
                Ends=Math.Max(1,projectile.timeLeft), TracksEye=true, EyePhase=phase,
                EyeCos=phase<2?(float)Math.Cos(projectile.ai[1]):1f,
                EyeSin=phase<2?(float)Math.Sin(projectile.ai[1]):0f,
                EyeTimer=(int)(phase==2?projectile.ai[2]:projectile.localAI[0])
            };
        }

        private void AddRay(Ray ray)
        {
            int slot = rayCount++;
            rays[slot] = ray;
            if (!ray.Detached) return;
            Vector2 velocity = ray.Velocity, displacement = Vector2.Zero;
            for (int tick = 1; tick <= RayHorizon; tick++)
            {
                velocity *= tick < ray.Fires ? 0.95f : 0.93f;
                if (tick < ray.Fires && velocity.LengthSquared() < 1f) velocity = Vector2.Zero;
                displacement += velocity;
                rayDrift[slot,tick] = displacement;
            }
        }

        internal static Vector2 RayEyeOffset(Vector2 direction,float opening,bool detached)
        {
            opening = MathHelper.Clamp(opening,0,1);
            return detached ? direction * (15f * opening) :
                Utils.Vector2FromElipse(direction,new Vector2(27f,59f)) * opening;
        }

        private static bool CurrentAttackPhase(NPC eye, out int elapsed, out int duration)
        {
            elapsed = (int)eye.ai[1];
            duration = 0;
            if (eye.ai[0] < 0f || (eye.type != NPCID.MoonLordHead && eye.type != NPCID.MoonLordHand &&
                eye.type != NPCID.MoonLordFreeEye)) return false;
            bool detached = eye.type == NPCID.MoonLordFreeEye;
            int row = eye.type == NPCID.MoonLordHead ? 2 : eye.ai[2] == 1f ? 1 : 0;
            int count = detached ? NPC.MoonLordAttacksArray2.GetLength(1) : NPC.MoonLordAttacksArray.GetLength(2);
            for (int i = 0; i < count; i++)
            {
                duration = detached ? NPC.MoonLordAttacksArray2[1,i] : NPC.MoonLordAttacksArray[row,1,i];
                if (elapsed < duration)
                    return eye.ai[0] == (detached ? NPC.MoonLordAttacksArray2[0,i] : NPC.MoonLordAttacksArray[row,0,i]);
                elapsed -= duration;
            }
            return false;
        }

        internal static bool BoltVolleyTiming(NPC eye, out int locks, out int first, out int second)
        {
            locks = first = second = 0;
            if ((eye.type != NPCID.MoonLordHead || eye.ai[0] != 3f) &&
                (eye.type != NPCID.MoonLordHand || eye.ai[0] != 3f) &&
                (eye.type != NPCID.MoonLordFreeEye || eye.ai[0] != 1f)) return false;
            int elapsed, duration;
            if (!CurrentAttackPhase(eye,out elapsed,out duration) || elapsed < duration - 35) return false;
            locks = duration - 19 - elapsed;
            first = duration - 14 - elapsed;
            second = duration - 7 - elapsed;
            return second > 0;
        }

        private void ForecastBoltVolley(NPC eye)
        {
            int locks, first, second;
            if (!BoltVolleyTiming(eye,out locks,out first,out second)) return;
            var ellipse = eye.type == NPCID.MoonLordHead ? new Vector2(27f,59f) :
                eye.type == NPCID.MoonLordHand ? new Vector2(30f,66f) : new Vector2(30f);
            var shot = new Threat { Emitter = eye.Center, EmitterVelocity = eye.velocity, HalfSize = new Vector2(4f),
                BoltEyeSize = ellipse, BoltAim = eye.localAI[0], BoltLock = locks, BoltOpening = eye.localAI[1],
                DetachedBolt = eye.type == NPCID.MoonLordFreeEye, PredictedBolt = true,
                Weight = 53f, Starts = second, Ends = ThreatHorizon + 1 };
            Add(shot);
            if (first <= 0) return;
            shot.Starts = first;
            Add(shot);
        }

        internal static int SphereRushIn(NPC eye)
        {
            if (eye == null || (eye.type != NPCID.MoonLordHand && eye.type != NPCID.MoonLordFreeEye) ||
                eye.ai[0] != 2f) return int.MaxValue;
            int elapsed, duration;
            if (!CurrentAttackPhase(eye,out elapsed,out duration)) return int.MaxValue;
            int launch = eye.type == NPCID.MoonLordHand ? 292 : 105;
            return elapsed < launch ? launch - elapsed : int.MaxValue;
        }

        private void ForecastSphere(Projectile sphere, int coreIndex)
        {
            int owner = (int)sphere.ai[1];
            NPC eye = owner >= 0 && owner < Main.npc.Length ? Main.npc[owner] : null;
            if (!IsPartOf(eye,coreIndex)) return;
            int rush = SphereRushIn(eye);
            int armed = Math.Max(0,60 - (int)sphere.ai[0]);
            if (Math.Min(armed,rush) > ThreatHorizon) return;
            Add(new Threat { Origin = sphere.Center, Velocity = sphere.velocity, HalfSize = sphere.Size * 0.5f,
                Emitter = eye.Center, EmitterVelocity = eye.velocity, Rush = rush, HeldUntil = Math.Max(0,29 - (int)sphere.ai[0]),
                HandSphere = eye.type == NPCID.MoonLordHand, Weight = Math.Max(89,sphere.damage * 0.65f),
                Starts = Math.Min(armed,rush), Ends = sphere.timeLeft });
        }

        private void PrepareThreatPaths()
        {
            Array.Copy(threats,projectedThreats,threatCount);
            Array.Clear(impacted,0,threatCount);
        }

        internal static Vector2 SphereRushVelocity(Vector2 emitter, Vector2 player, bool fromHand)
        {
            Vector2 toward = player - emitter;
            if (fromHand) toward.Y += 350f;
            if (toward.LengthSquared() < 0.01f) return Vector2.UnitY * 24f;
            toward.Normalize();
            return toward * 24f;
        }

        internal static Vector2 HomePhantasmalEye(Vector2 velocity, Vector2 toward, int age)
        {
            if (age >= 90 || toward.LengthSquared() < 0.01f) return velocity;
            toward.Normalize();
            Vector2 desired = Vector2.Lerp(velocity,toward * 14f,0.6f);
            desired.Y = Math.Max(6f,desired.Y);
            float step = 0.4f * (1f - age / 90f);
            return new Vector2(ApproachEyeSpeed(velocity.X,desired.X,step),ApproachEyeSpeed(velocity.Y,desired.Y,step));
        }

        private static bool AdvancePhantasmalEye(ref Threat shot, Vector2 position)
        {
            if (shot.EyePhase < 2)
            {
                if (++shot.EyeTimer >= (shot.EyePhase == 0 ? 45 : 90))
                {
                    shot.EyeSin = shot.EyePhase == 0 ? -shot.EyeSin : 0f;
                    if (shot.EyePhase == 1) shot.EyeCos = 1f;
                    shot.EyePhase++;
                    shot.EyeTimer = 0;
                }
                shot.Velocity.X = MathHelper.Clamp(shot.Velocity.X * shot.EyeCos - shot.Velocity.Y * shot.EyeSin,-6f,6f);
                shot.Velocity.Y = Math.Max(-7f,shot.Velocity.Y - (shot.Velocity.Y > 0f ? 0.28f : 0.08f));
            }
            else
            {
                Vector2 toward = position - shot.Origin;
                if (toward.LengthSquared() < 30f * 30f) return true;
                shot.Velocity = HomePhantasmalEye(shot.Velocity,toward,++shot.EyeTimer);
            }
            shot.Origin += shot.Velocity;
            return false;
        }

        private static float ApproachEyeSpeed(float current, float desired, float step)
        {
            if (current == desired) return current;
            return current + Math.Sign(desired - current) * (current * desired < 0 ? 2f : 1f) * step;
        }

        private static bool HeadFollowsCore(NPC eye, NPC core)
        {
            return eye.type == NPCID.MoonLordHead &&
                Vector2.DistanceSquared(eye.Center,core.Center - new Vector2(0f,400f)) < 64f * 64f;
        }

        private PathCost ScorePath(Player player, NPC core, Route route, bool grounded, Vector2 preferred,
            MoonLordArena arena, bool recovering, float reserve, int duration,long deadline=0)
        {
            Vector2 position = player.position, velocity = player.velocity, halfSize = player.Size * 0.5f;
            float flight = player.wingTime, dropFloor = player.Bottom.Y;
            var cost = new PathCost { SteeringPenalty=PillarSteeringPenalty(route.First.Direction) };
            if (threatCount > 0) PrepareThreatPaths();
            if(cultistForecast)Array.Clear(cultistArcImpacted,0,cultistArcImpacted.Length);
            if(pillarForecast)Array.Clear(pillarBeamHit,0,pillarBeamHit.Length);
            if(pillarForecast)
            {
                Array.Copy(pillarWorms,projectedPillarWorms,pillarWormCount);
                Array.Clear(pillarWormHit,0,pillarWormCount);
            }
            bool lostPillarLanding=false;
            Vector2 acrossAfterClimb=preferred;
            bool attackRoute=!pillarForecast && CombatApproachActive &&
                (cultistForecast ? CultistRitualPath || !CultistMotionWarning :
                    !planteraForecast && !recovering && rayCount==0);
            Vector2? followingWaypoint=pillarForecast?PillarFollowingWaypoint:
                cultistForecast?CultistFollowingWaypoint:MoonFollowingWaypoint;
            bool descendingLeg=(attackRoute || pillarForecast && CombatApproachActive) &&
                followingWaypoint.HasValue && Math.Abs(followingWaypoint.Value.X-preferred.X)<1f &&
                followingWaypoint.Value.Y>preferred.Y+24f;
            bool descendAroundCorner=descendingLeg && (!pillarForecast || onSolidApproach);
            bool climbAndCross=(pillarForecast && (PillarEngaging || PillarFinishing) || attackRoute) && followingWaypoint.HasValue &&
                preferred.Y<player.Center.Y-6f && Math.Abs(followingWaypoint.Value.Y-preferred.Y)<1f;
            if(climbAndCross)acrossAfterClimb=followingWaypoint.Value;
            bool ritualIntrusion=false;
            bool startedOutsideRitual=cultistRitualDanger && Vector2.DistanceSquared(player.Center,cultistRitualCenter)>=300f*300f;
            if(cultistForecast && CultistDragonCount>0)
            {
                Array.Copy(cultistDragonParts,projectedDragonParts,CultistDragonCount);
                Array.Clear(dragonImpacted,0,CultistDragonCount);
            }
            if (rayCount > 0)
            {
                if (coreSimulation == null) coreSimulation = new NPC();
                coreSimulation.Center = core.Center;
                coreSimulation.velocity = core.velocity;
                Array.Copy(rays,projectedRays,rayCount);
            }
            int jump = player.jump;
            int touchdown = 0;
            int blocked = 0;
            bool jumpReleased = player.releaseJump;
            for (int t = 1; t <= duration; t++)
            {
                if(deadline!=0 && (t&3)==1 && System.Diagnostics.Stopwatch.GetTimestamp()>=deadline)
                {
                    cost.Incomplete=true;
                    cost.RayHits=cost.TerrainLoss=float.PositiveInfinity;
                    return cost;
                }
                int direction = t <= route.SteerUntil ? route.Direction : route.LaterDirection;
                float acceleration = grounded ? running.GroundAcceleration : running.AirAcceleration;
                velocity.X = ForecastHorizontal(velocity.X,direction,grounded,player.wingsLogic > 0,
                    player.dashDelay + t - 1 >= 0,player.maxRunSpeed,grounded ? running.Ground : running.Air,
                    acceleration,running.Slowdown);
                bool fly = route.FlyingAt(t) && (!grounded || jumpReleased);
                if(cultistForecast || planteraForecast)
                {
                    float beforeFlight=flight;
                    ForecastCultistVertical(player,fly,grounded,jumpReleased,ref jump,ref flight,ref velocity);
                    if(flight<beforeFlight)cost.Utility+=flight<reserve?0.48f:0.18f;
                }
                else
                {
                if (grounded && jumpReleased)
                {
                    flight = player.wingTimeMax;
                    if (fly) jump = Player.jumpHeight;
                }
                if (fly && jump > 0)
                {
                    velocity.Y = -Player.jumpSpeed;
                    jump--;
                }
                else if (fly && player.wingsLogic > 0 && flight > 0 && velocity.Y != 0f)
                {
                    if (wingSimulation == null) wingSimulation = new Player();
                    wingSimulation.wingsLogic = player.wingsLogic;
                    wingSimulation.wingTime = flight;
                    wingSimulation.wingTimeMax = player.wingTimeMax;
                    wingSimulation.empressBrooch = player.empressBrooch;
                    wingSimulation.gravDir = 1f;
                    wingSimulation.velocity = velocity;
                    // Use the live game's per-wing acceleration and energy rules on a detached player.
                    wingSimulation.WingMovement();
                    velocity.Y = wingSimulation.velocity.Y;
                    flight = wingSimulation.wingTime;
                    cost.Utility += flight < reserve ? 0.48f : 0.18f;
                }
                else
                {
                    jump = 0;
                    velocity.Y = Math.Min(player.maxFallSpeed, velocity.Y + player.gravity);
                }
                }
                jumpReleased = !fly;

                Vector2 next = position + velocity;
                if (!WorldGen.InWorld((int)(next.X / 16f),(int)(next.Y / 16f), 10))
                {
                    cost.RayHits += duration - t + 1;
                    if(pillarForecast)cost.TerrainLoss=float.PositiveInfinity;
                    return cost;
                }
                bool drop = t <= route.DropUntil && position.Y + player.height <= dropFloor + 0.1f;
                Vector2 allowed = Collision.TileCollision(position,velocity,player.width,player.height,drop);
                grounded = velocity.Y > 0f && allowed.Y != velocity.Y;
                if (grounded && touchdown == 0) touchdown = t;
                if (Math.Abs(allowed.X - velocity.X) > 0.05f)
                {
                    blocked++;
                    cost.Utility += blocked > 3 ? 3f : 0.8f;
                    if(pillarForecast && blocked>3)cost.Danger+=blocked*2f;
                }
                if (velocity.Y < 0f && allowed.Y != velocity.Y) jump = 0;
                Vector2 previousCenter = position + halfSize;
                position += allowed;
                velocity = allowed;
                if(pillarForecast && (t==1 || t%4==0 || t==duration) &&
                    PillarTerrain.InLiquid(position,player.width,player.height)) cost.LiquidSteps++;
                if(planteraForecast)
                {
                    Vector2 centerAtStep=position+halfSize;
                    if(!planteraRoom.Contains((int)centerAtStep.X,(int)centerAtStep.Y))
                        cost.TerrainLoss+=Math.Abs(centerAtStep.X-MathHelper.Clamp(centerAtStep.X,planteraRoom.Left,planteraRoom.Right-1))+
                            Math.Abs(centerAtStep.Y-MathHelper.Clamp(centerAtStep.Y,planteraRoom.Top,planteraRoom.Bottom-1));
                    if(!PlanteraArena.Underground(centerAtStep,halfSize.Y) || !planteraJungle.Contains(centerAtStep) ||
                        PillarTerrain.InLiquid(position,player.width,player.height))cost.TerrainLoss+=16f;
                    float clearance=core.life<core.lifeMax/2?336f:248f;
                    cost.Danger+=Math.Max(0f,clearance-Vector2.Distance(centerAtStep,core.Center+core.velocity*t))*0.28f;
                    if(t%4==0)
                        cost.Utility+=Vector2.Distance(centerAtStep,preferred)*0.54f;
                }
                if(cultistForecast && cultistRitualDanger && startedOutsideRitual &&
                    Vector2.DistanceSquared(position+halfSize,cultistRitualCenter)<300f*300f)
                {
                    if(!ritualIntrusion)cost.Impact+=140f;
                    ritualIntrusion=true;cost.Danger+=60f;
                }
                if (t == 1) cost.FirstPosition = position + halfSize;
                if (t == 2) cost.SecondPosition = position + halfSize;
                if (t == 3) cost.ThirdPosition = position + halfSize;
                if (rayCount > 0) ForecastRays(core,position,halfSize,t,ref cost);
                if (t <= ThreatHorizon)
                {
                    ForecastImpacts(previousCenter,position + halfSize,velocity,halfSize,t,ref cost);
                    if (cultistForecast && cultistArcCount>0)
                        ForecastCultistArcs(previousCenter,position+halfSize,halfSize,t,ref cost);
                    if(cultistForecast && CultistDragonCount>0)
                        ForecastCultistDragon(previousCenter,position+halfSize,halfSize,t,ref cost);
                    if(pillarForecast)
                    {
                        ForecastPillarBeams(position+halfSize,halfSize,t,ref cost);
                        ForecastPillarWorms(previousCenter,position+halfSize,halfSize,t,ref cost);
                    }
                }
                if (t % 4 == 0)
                {
                    if (Collision.LavaCollision(position,player.width,player.height)) cost.RayHits += 8f;
                    if(pillarForecast && PillarBattleRange>0f)
                    {
                        Vector2 centerAtStep=position+halfSize;
                        float distance=PillarHoldingGround?PillarRules.ShieldDistance(centerAtStep,PillarBattleCenter):
                            PillarRules.BattleDistance(centerAtStep,PillarBattleCenter);
                        float outside=distance-PillarBattleRange;
                        float buffer=PillarHoldingGround?112f:320f;
                        if(outside>0f)cost.Utility+=outside*(PillarHoldingGround?0.85f:0.35f);
                        if(outside>buffer)cost.BattleDrift+=(outside-buffer)/32f;
                        if(t==4)
                        {
                            float start=PillarHoldingGround?PillarRules.ShieldDistance(player.Center,PillarBattleCenter):
                                PillarRules.BattleDistance(player.Center,PillarBattleCenter);
                            if(start>PillarBattleRange+buffer && distance>start)
                                cost.BattleDrift+=1f;
                        }
                    }
                    if((attackRoute || pillarForecast && PillarObjectiveAdvance &&
                        (PillarFinishing || PillarReturning || CombatApproachActive)) && t<=32)
                    {
                        Vector2 waypointDelta=position+halfSize-preferred;
                        if(climbAndCross)
                        {
                            waypointDelta.X=(position.X+halfSize.X-acrossAfterClimb.X)*0.85f;
                            waypointDelta.Y=Math.Max(0f,waypointDelta.Y)*1.55f;
                        }
                        float vertical=Math.Abs(waypointDelta.Y);
                        if(descendingLeg)
                        {
                            Vector2 following=followingWaypoint.Value;
                            vertical=descendAroundCorner?DescentDistance(position+halfSize,preferred,following):
                                Math.Abs(position.Y+halfSize.Y-MathHelper.Clamp(position.Y+halfSize.Y,preferred.Y,following.Y));
                        }
                        // Replanning every frame must still reward moving now,
                        // not waiting indefinitely for a perfect end position.
                        cost.Utility+=(Math.Abs(waypointDelta.X)+vertical)*0.55f;
                    }
                    if (arena != null && !(pillarForecast && CombatApproachActive))
                        cost.Utility += arena.Exposure(position + halfSize,position.Y + player.height) * 0.5f;
                    if(cultistForecast && CultistGround!=null && !CultistRitualStaging && !PillarLeavingLane)
                        cost.Utility+=CultistGround.Exposure(position+halfSize,position.Y+player.height)*0.18f;
                    if(cultistForecast)cost.Danger+=CultistTacticalExposure(position+halfSize,velocity);
                    if(pillarForecast && pillarType==517 && !pillarSupportAtStep)
                        cost.Danger+=solarCrawlerNearby?72f:8f;
                    if(pillarForecast && !PillarLeavingLane && (threatCount>0 || pillarWormCount>0))
                        for(int side=-1;side<=1;side+=2)
                            for(int distance=32;distance<=128;distance+=32)
                                if(Collision.SolidCollision(position+new Vector2(side*distance,0f),player.width,player.height))
                                {cost.Danger+=(160f-distance)*2f;break;}
                    if(pillarForecast && !PillarLeavingLane && PillarLandingRight>PillarLandingLeft &&
                        position.Y+player.height>PillarLandingBottom-48f)
                    {
                        float edge=Math.Max(0f,PillarLandingLeft+32f-(position.X+halfSize.X))+
                            Math.Max(0f,position.X+halfSize.X-(PillarLandingRight-32f));
                        float depth=Math.Max(0f,position.Y+player.height-PillarLandingBottom-8f);
                        cost.TerrainLoss+=(edge+depth)/16f;
                    }
                    if(pillarForecast && !PillarLeavingLane && PillarLandingRight>PillarLandingLeft &&
                        (position.X+halfSize.X<PillarLandingLeft-16f || position.X+halfSize.X>PillarLandingRight+16f || position.Y+player.height>PillarLandingBottom+48f))
                    {
                        if(!PillarCanReturn(player,position+halfSize,velocity,flight))
                        {
                            if(!lostPillarLanding)cost.Impact+=240f;
                            lostPillarLanding=true;cost.Danger+=80f;

                        }
                        else cost.Danger+=Math.Max(0f,position.Y+player.height-PillarLandingBottom)*0.15f;
                    }
                    if(cultistForecast)
                        for(int orb=0;orb<cultistOrbCount;orb++)
                            if(t<=cultistOrbEnds[orb])
                                cost.Danger+=Math.Max(0f,650f-Vector2.Distance(position+halfSize,cultistOrbCenters[orb]))*1.2f;
                    if (!grounded && !descendAroundCorner) cost.Utility += recovering ? 2f : 0.65f;
                    if(pillarForecast && PillarEngaging && !grounded && (fly || !descendAroundCorner))
                        cost.Utility+=fly?14f:3f;
                    if (cultistForecast && !pillarForecast && !CultistRitualStaging && !CultistLightningActive)
                        cost.Danger+=Math.Max(0f,CultistLandingHeight-(position.Y+halfSize.Y)-110f)*0.12f;
                }
            }
            Vector2 center = position + halfSize;
            cost.Lands=touchdown>0 || grounded;
            if (recovering)
            {
                cost.Utility += Math.Max(0f,player.wingTimeMax - flight) * 0.24f;
                cost.Utility += touchdown > 0 ? touchdown * 0.7f : 55f;
                if (touchdown == 0 && !route.First.Jump) cost.Utility -= MathHelper.Clamp(velocity.Y,0,10);
            }
            if(pillarForecast && !PillarLeavingLane && PillarLandingRight>PillarLandingLeft &&
                (center.X<PillarLandingLeft-16f || center.X>PillarLandingRight+16f || position.Y+player.height>PillarLandingBottom+48f) &&
                !PillarCanReturn(player,center,velocity,flight))
            {
                cost.UnsafeLanding=true;
                cost.TerrainLoss+=1f+(Math.Max(0f,PillarLandingLeft-center.X)+Math.Max(0f,center.X-PillarLandingRight)+
                    Math.Max(0f,position.Y+player.height-PillarLandingBottom)+Math.Max(0f,velocity.Y)*12f)/16f;
            }
            Vector2 delta = center - preferred;
            if(climbAndCross)
            {
                delta.X=(center.X-acrossAfterClimb.X)*0.85f;
                delta.Y=Math.Max(0f,delta.Y)*1.55f;
            }
            if(descendingLeg)
                delta.Y=descendAroundCorner?DescentDistance(center,preferred,followingWaypoint.Value):
                    center.Y-MathHelper.Clamp(center.Y,preferred.Y,followingWaypoint.Value.Y);
            if(pillarForecast && (PillarFinishing || PillarReturning || PillarEngaging))
            {
                // Predicted hits are still ranked by Risk. Ordinary nearby
                // enemies should not outweigh progress to the firing point.
                cost.Danger *= 0.25f;
                if(PillarObjectiveAdvance)
                    cost.Utility += (Math.Abs(delta.X)+Math.Abs(delta.Y))*2f;
                else
                    cost.Utility += Math.Max(0f,preferred.Y-center.Y)*0.6f;
            }
            if(planteraForecast)cost.Utility+=Vector2.Distance(center,preferred)*2f;
            if(attackRoute)cost.Utility+=(Math.Abs(delta.X)+Math.Abs(delta.Y))*1.9f;
            cost.Utility += Math.Abs(delta.X) * (pillarForecast && PillarObjectiveAdvance?1.0f:pillarForecast?0.08f:0.035f) +
                Math.Abs(delta.Y) * (cultistForecast && CultistRitualStaging ? 0.65f :
                    pillarForecast && (PillarLeavingLane || PillarRecoveringTerrain) ? 1.0f :
                    cultistForecast && CultistGround!=null && CultistGround.HasLane ? 0.12f : 0.016f);
            if(pillarForecast && PillarDescending)cost.Utility+=Math.Max(0f,preferred.Y-center.Y)*0.25f;
            return cost;
        }

        private static float DescentDistance(Vector2 center,Vector2 lip,Vector2 landing)
        {
            // Reward actually clearing the lip during the forecast. A route
            // that brakes on the shelf is still one full descent away.
            float depth=Math.Min(128f,landing.Y-lip.Y);
            float traveled=MathHelper.Clamp(center.Y-lip.Y,0f,depth);
            float lateral=Math.Abs(center.X-lip.X);
            float credit=traveled*MathHelper.Clamp((76f-lateral)/60f,0f,1f);
            return (depth-credit)*1.35f+Math.Max(0f,center.Y-landing.Y);
        }

        private static bool TryStepOffLedge(Player player,Vector2 waypoint,Vector2? following,out Move controls)
        {
            controls=default(Move);
            Vector2 here=player.Center;
            float depth=waypoint.Y-here.Y;
            if(following.HasValue && Math.Abs(following.Value.X-waypoint.X)<=16.1f)
                depth=Math.Max(depth,following.Value.Y-here.Y);
            if(depth<48f || Math.Abs(waypoint.X-here.X)>56f)return false;
            int side=Math.Sign(waypoint.X-here.X);
            if(side==0)return false;
            for(int margin=4;margin<=20;margin+=4)
            {
                Vector2 lip=new Vector2(waypoint.X+side*margin,here.Y);
                if(!WorldGen.InWorld((int)(lip.X/16f),(int)(lip.Y/16f),10) ||
                    !PillarTerrain.ClearDryPath(player,here,lip))break;
                Vector2 down=Collision.TileCollision(lip-player.Size*0.5f,new Vector2(0f,2f),player.width,player.height);
                if(down.Y<2f || !PillarTerrain.ClearDryPath(player,lip,lip+new Vector2(0f,48f)))continue;
                controls.Direction=side;
                return true;
            }
            return false;
        }

        private void ForecastRays(NPC core, Vector2 position, Vector2 halfSize, int t, ref PathCost cost)
        {
            Vector2 center = position + halfSize;
            Vector2 follow = center + new Vector2(0f,130f) - coreSimulation.Center;
            if (follow.LengthSquared() > 400f)
            {
                Vector2 desired = follow - coreSimulation.velocity;
                if (desired.LengthSquared() > 0.01f)
                {
                    desired.Normalize();
                    Vector2 previous = coreSimulation.velocity;
                    coreSimulation.SimpleFlyMovement(8f * desired,0.5f);
                    coreSimulation.velocity = Vector2.Lerp(previous,coreSimulation.velocity,0.5f);
                }
            }
            coreSimulation.Center += coreSimulation.velocity;
            Vector2 headMotion = coreSimulation.Center - core.Center;
            for (int i = 0; i < rayCount; i++)
            {
                Ray ray = projectedRays[i];
                if (t < ray.Fires || t >= ray.Ends) continue;
                Vector2 origin = ray.Origin + (ray.FollowsCore ? headMotion :
                    ray.Detached ? rayDrift[i,t] : ray.Velocity * Math.Min(t,14));
                if (t == ray.Fires)
                {
                    Vector2 relative = center - origin;
                    int sign = relative.X < 0f ? 1 : -1;
                    ray.Angle = (float)Math.Atan2(relative.Y,relative.X) - sign * MathHelper.Pi / 3f;
                    ray.Sweep = sign * MathHelper.TwoPi / 540f;
                    projectedRays[i] = ray;
                }
                float angle = ray.Angle + ray.Sweep * (t - ray.Fires);
                Vector2 axis = angle.ToRotationVector2();
                origin += RayEyeOffset(axis,ray.Opening + (t-ray.Fires+(ray.Fires>0?1:0))*0.05f,ray.Detached) - ray.EyeOffset;
                Vector2 offset = center - origin;
                // Native collision checks the projectile's rectangular hitbox even in the first 20 ticks.
                if (Math.Abs(offset.X) < halfSize.X + 21f && Math.Abs(offset.Y) < halfSize.Y + 21f)
                {
                    cost.RayHits += 1f + (RayHorizon - t) * 0.012f;
                    continue;
                }
                if (t < ray.FirstDamage) continue;
                float distance = 0f;
                if (Collision.CheckAABBvLineCollision(position,halfSize * 2f,origin,origin + axis * 2400f,
                    ray.Width + 6f,ref distance))
                    cost.RayHits += 1f + (RayHorizon - t) * 0.012f;
                else if (t % 3 == 0)
                {
                    offset -= axis * MathHelper.Clamp(Vector2.Dot(offset,axis),0,2400f);
                    float warning = ray.Width * 0.5f + halfSize.Length() + 24f;
                    float margin = warning - offset.Length();
                    if (margin > 0f)
                    {
                        cost.Danger += margin * 0.32f;
                        if (t <= 27) cost.CloseCalls++;
                    }
                }
            }
        }

        private void ForecastImpacts(Vector2 previous, Vector2 position, Vector2 playerSpeed,
            Vector2 halfSize, int time, ref PathCost cost)
        {
            for (int i = 0; i < threatCount; i++)
            {
                Threat shot = projectedThreats[i];
                if (time >= shot.Ends) continue;
                bool pendingSphere=shot.PillarShot==ProjectileID.NebulaSphere && shot.CultistEmitterThreat>0;
                if(pendingSphere && time<shot.Starts)continue;
                if(pendingSphere && time==shot.Starts)
                    shot.Origin=projectedThreats[shot.CultistEmitterThreat-1].Origin+shot.EmitterVelocity;
                Vector2 start = shot.Origin;
                bool twinkleGround=shot.PillarNpc==410 && Math.Abs(shot.Velocity.Y)<0.01f;
                if(shot.PillarNpc==410 && shot.PillarBurstForecast)
                {ForecastTwinkleBurst(shot,position,halfSize,time,ref cost);continue;}
                bool exploded = false;
                if(shot.PillarRifleCast)
                {
                    AdvanceRifleVolley(ref shot,position,playerSpeed,time,ref start);
                    if(shot.Ends<=time) { projectedThreats[i]=shot;continue; }
                }
                else if (shot.CultistPredicted && time<=shot.Starts)
                {
                    if(shot.CultistEmitterThreat>0)
                        shot.Emitter=projectedThreats[shot.CultistEmitterThreat-1].Origin+shot.EmitterVelocity;
                    if (time==shot.Starts)
                    {
                        Vector2 aim=position+playerSpeed*shot.CultistLead-shot.Emitter;
                        Vector2 axis=aim==Vector2.Zero ? Vector2.UnitY : Vector2.Normalize(aim);
                        shot.Velocity=Vector2.Transform(axis,Matrix.CreateRotationZ(shot.CultistAimOffset))*shot.CultistSpeed;
                        shot.Origin=shot.Emitter+shot.Velocity;
                    }
                }
                else if(shot.PlanteraShot!=0)AdvancePlanteraShot(ref shot,position,time);
                else if(shot.PillarNpc!=0)AdvancePillarNpc(ref shot,position,halfSize.Y,time);
                else if(shot.PillarShot!=0)AdvancePillarProjectile(ref shot,position,time);
                else if(shot.AmbientNpc) AdvanceAmbientNpc(ref shot,position,time);
                else if(shot.AmbientProjectile!=0) AdvanceAmbientProjectile(ref shot,time);
                else if (shot.CultistAncientLight)
                {
                    shot.CultistAge++;
                    if (shot.CultistAge>60)
                        shot.Velocity=Vector2.Transform(shot.Velocity,Matrix.CreateRotationZ(shot.CultistTurn));
                    if (shot.CultistAge>120) shot.Velocity*=0.98f;
                    shot.Origin+=shot.Velocity;
                }
                else if (shot.CultistFireball)
                {
                    for (int sub=0;sub<shot.CultistUpdates;sub++)
                    {
                        Vector2 toward=position-shot.Origin;
                        if (toward.LengthSquared()<400f)
                        {
                            shot.HalfSize=new Vector2(88f);
                            shot.Ends=time+1;
                            break;
                        }
                        if (shot.CultistAge<=1) shot.CultistAge=21;
                        else if (shot.CultistAge<200)
                        {
                            shot.CultistAge++;
                            float heading=(float)Math.Atan2(shot.Velocity.Y,shot.Velocity.X);
                            float desired=(float)Math.Atan2(toward.Y,toward.X);
                            heading+=MathHelper.WrapAngle(desired-heading)*shot.CultistTurn;
                            shot.Velocity=heading.ToRotationVector2()*shot.Velocity.Length();
                        }
                        Vector2 allowed=Collision.TileCollision(shot.Origin-new Vector2(20f),shot.Velocity,40,40,true,true);
                        shot.Origin+=allowed;
                        if (Vector2.DistanceSquared(allowed,shot.Velocity)>0.01f)
                        {
                            shot.HalfSize=new Vector2(88f);
                            shot.Ends=time+1;
                            break;
                        }
                    }
                }
                else if (shot.PredictedBolt && time <= shot.Starts)
                {
                    if (shot.DetachedBolt) shot.EmitterVelocity *= 0.95f;
                    if (shot.DetachedBolt && shot.EmitterVelocity.LengthSquared() < 1f) shot.EmitterVelocity = Vector2.Zero;
                    if (shot.DetachedBolt || time <= 12) shot.Emitter += shot.EmitterVelocity;
                    Vector2 emitter = shot.Emitter;
                    if (time < shot.BoltLock)
                    {
                        Vector2 lead = position + playerSpeed * 20f - emitter;
                        float angle = (float)Math.Atan2(lead.Y,lead.X);
                        shot.BoltAim += MathHelper.WrapAngle(angle - shot.BoltAim) * 0.5f;
                        shot.BoltOpening = Math.Min(1f,shot.BoltOpening + 0.05f);
                    }
                    if (time == shot.Starts)
                    {
                        var aim = new Vector2((float)Math.Cos(shot.BoltAim),(float)Math.Sin(shot.BoltAim));
                        start = emitter + Utils.Vector2FromElipse(aim,shot.BoltEyeSize) * shot.BoltOpening;
                        shot.Velocity = aim * 32f;
                        shot.Origin = start + shot.Velocity;
                    }
                }
                else if (shot.TracksEye)
                {
                    exploded = AdvancePhantasmalEye(ref shot,position);
                    if (exploded) shot.Ends = time + 1;
                }
                else if (shot.Rush > time)
                {
                    if (time <= shot.HeldUntil) shot.Origin = shot.Emitter + shot.EmitterVelocity * Math.Min(time,12);
                    else
                    {
                        shot.Velocity *= 0.96f;
                        shot.Origin += shot.Velocity;
                    }
                }
                else if (shot.Rush == time)
                {
                    Vector2 emitter = shot.Emitter + shot.EmitterVelocity * Math.Min(time,12);
                    // Detached eyes lock just before launching. The hands aim from above their eye.
                    shot.Velocity = SphereRushVelocity(emitter,shot.HandSphere ? position : previous,shot.HandSphere);
                    shot.Origin += shot.Velocity * 0.5f;
                }
                else if (time >= shot.Starts) shot.Origin += shot.Velocity;
                if (!shot.CultistFireball && !shot.CultistAncientLight && shot.CultistTurn!=0f)
                    shot.Velocity=Vector2.Transform(shot.Velocity,Matrix.CreateRotationZ(shot.CultistTurn));
                if(shot.PillarNpc==410)
                {
                    Vector2 above=position-start;
                    bool trigger=shot.PillarTimer>=240f || twinkleGround && above.Y<0f && above.LengthSquared()<800f*800f && Math.Abs(above.X)<24f;
                    if(trigger)
                    {
                        shot.PillarBurstForecast=true;shot.PillarBurstTick=time;shot.Emitter=start;
                        projectedThreats[i]=shot;ForecastTwinkleBurst(shot,position,halfSize,time,ref cost);
                        continue; // The native NPC disappears when it emits the stars.
                    }
                }
                if(shot.PillarNpc==409 && time%4==0)
                {
                    Vector2 gap=position-shot.Origin;
                    if(Math.Abs(gap.X)<160f && gap.LengthSquared()<800f*800f)
                        cost.Danger+=Math.Max(0f,160f-Math.Abs(gap.X))*2f;
                }
                projectedThreats[i] = shot;
                if(shot.PillarNpc==425 && shot.PillarAi3>-40f && time%4==0)
                {
                    Vector2 separation=position-shot.Origin;
                    if(separation.LengthSquared()<800f*800f)
                        cost.Danger+=Math.Max(0f,Math.Abs(separation.X)-Math.Abs(separation.Y)+100f)*0.5f;
                }
                if((shot.PillarShot==573 && shot.CultistAge<90 || shot.PillarShot==539 && shot.CultistAge<210) && time%4==0)
                    cost.Danger+=Math.Max(0f,340f-Vector2.Distance(position,shot.Origin))*0.8f;
                if(shot.PillarNpc!=0 && time%4==0)
                    cost.Danger+=Math.Max(0f,240f-Vector2.Distance(position,shot.Origin))*0.65f;
                if(shot.PillarNpc==425 && time%4==0)
                {
                    Vector2 gap=position-shot.Origin;
                    cost.Danger+=Math.Max(0f,320f-gap.Length())*(Math.Abs(gap.Y)>120f?0.2f:1.5f);
                }
                if(shot.AmbientShooter && time%4==0)
                {
                    Vector2 gap=position-shot.Origin;
                    cost.Danger+=Math.Max(0f,420f-gap.Length())*(Math.Abs(gap.Y)>160f?0.14f:0.7f);
                }
                if (time < shot.Starts) continue;
                Vector2 entry = start - previous;
                Vector2 exit = shot.Origin - position;
                Vector2 bounds = (exploded ? new Vector2(15f) : shot.HalfSize) + halfSize;
                // Three extra rounds deviate by up to 0.8 per axis on each of three subupdates.
                if(shot.PillarRifleCast)bounds+=new Vector2(2.4f*(time-shot.Starts+1));
                if(shot.PlanteraBody)bounds+=new Vector2(Math.Min(24f,6f+time*0.55f));
                if(shot.PillarNpc!=0)bounds+=new Vector2(Math.Min(10f,time*0.16f));
                bool nebulaPursuit=shot.PillarShot==ProjectileID.NebulaSphere && shot.PillarHomingTarget ||
                    shot.PillarShot==ProjectileID.NebulaBolt && !shot.PillarRandomLaunch ||
                    shot.PillarNpc==NPCID.NebulaBrain || shot.PillarNpc==NPCID.NebulaHeadcrab && shot.CultistAge!=5;
                if(nebulaPursuit && time<=32 && SweptHit(entry,exit,bounds+new Vector2(58f)))
                {
                    cost.Danger+=shot.Weight*(time<=18?0.62f:0.32f);
                    if(time<=24)cost.CloseCalls++;
                }
                // Possible jumps and unreleased random shots are uncertainty
                // envelopes, not guaranteed physical collisions.
                Vector2 uncertainBounds=bounds;
                if(shot.PillarMayJump)
                {
                    uncertainBounds.Y+=Math.Min(120f,time*8.5f);
                    if(time<=12)bounds.Y+=Math.Min(102f,time*8.5f);
                }
                if(shot.PillarRandomLaunch && shot.PillarTimer>0f)
                    uncertainBounds+=new Vector2(Math.Min(160f,50f+(time-shot.PillarTimer)*4f));
                if(!SweptHit(entry,exit,bounds) && SweptHit(entry,exit,uncertainBounds))
                    cost.Danger+=shot.Weight*0.25f;
                // Reserve room to accelerate out of an approaching live shot before it reaches the hitbox.
                if((shot.LiveBolt || shot.TracksEye) && time<=18 &&
                    Vector2.Dot(entry,exit-entry)<0f && SweptHit(entry,exit,bounds+new Vector2(22f)))
                    cost.MoonClearance+=1.5f*(19-time)/18f;
                float padding = shot.TracksEye ? 10f + time * 0.16f : shot.PredictedBolt ? 20f : 13f;
                if ((entry.X > bounds.X + padding && exit.X > bounds.X + padding) ||
                    (entry.X < -bounds.X - padding && exit.X < -bounds.X - padding) ||
                    (entry.Y > bounds.Y + padding && exit.Y > bounds.Y + padding) ||
                    (entry.Y < -bounds.Y - padding && exit.Y < -bounds.Y - padding)) continue;
                if (SweptHit(entry,exit,bounds))
                {
                    if (shot.CultistPredicted || pendingSphere || shot.PillarRandomLaunch && shot.PillarTimer>0f)
                    {
                        if (!impacted[i]) cost.Danger+=shot.Weight*(cultistOrbActive?3f:pendingSphere?1.5f:0.6f);
                        impacted[i]=true;
                        continue;
                    }
                    if (!impacted[i])
                    {
                        float impact=shot.Weight*(1.2f-time*0.009f);
                        if(nebulaPursuit)cost.PillarPursuitImpact+=impact;
                        // An actual shot or near contact still yields to a
                        // dodge. Distant body projections can change once the
                        // weapon hits, so weigh them against offensive progress.
                        if(pillarForecast && (PillarEngaging || PillarFinishing) && shot.AmbientNpc && time>20)
                            cost.Utility+=impact*1.4f;
                        else cost.Impact+=impact;
                        if((planteraForecast || cultistForecast || shot.LiveBolt || shot.TracksEye) && time<=12)cost.ImminentImpact+=shot.Weight;
                    }
                    else cost.Danger += shot.Weight * 0.035f;
                    impacted[i] = true;
                }
                else if (SweptHit(entry,exit,bounds + new Vector2(padding)))
                {
                    if (shot.CultistPredicted) continue;
                    cost.Danger += shot.Weight * (time <= 27 ? 0.14f : 0.06f);
                    if (time <= 27) cost.CloseCalls++;
                }
            }
        }

        private bool PillarCanReturn(Player player,Vector2 center,Vector2 velocity,float flight)
        {
            if(player.wingsLogic<=0 || flight<=0f)return false;
            float x=MathHelper.Clamp(center.X,PillarLandingLeft+48f,PillarLandingRight-48f);
            float y=Math.Min(center.Y,PillarLandingBottom-80f-player.height*0.5f);
            float horizontal=Math.Abs(x-center.X)/Math.Max(1f,running.Air*0.6f);
            for(int rise=0;rise<=384;rise+=32)
            {
                float budget=flight-horizontal-CombatMobility.Reserve(player,0.15f);
                if(!CombatMobility.CanRise(player,Math.Max(0f,center.Y-y+rise),budget,velocity.Y))return false;
                Vector2 corner=new Vector2(center.X,y-rise),across=new Vector2(x,y-rise);
                if(CombatGeometry.ClearBodyPath(player,center,corner) && CombatGeometry.ClearBodyPath(player,corner,across))return true;
            }
            return false;
        }

        private static void ForecastTwinkleBurst(Threat shot,Vector2 player,Vector2 half,int time,ref PathCost cost)
        {
            int updates=Math.Min(60,Math.Max(0,time-shot.PillarBurstTick)*2);
            float gravity=0.05f*Math.Max(0,updates-5)*Math.Max(0,updates-5);
            float top=shot.Emitter.Y-14f*updates+gravity;
            float bottom=shot.Emitter.Y-4f*updates+gravity;
            float spread=5f+((float)Math.Pow(1.025,Math.Max(0,updates-5))-1f)/0.025f;
            if(Math.Abs(player.X-shot.Emitter.X)<spread+half.X+8f && player.Y+half.Y>=top-8f && player.Y-half.Y<=bottom+8f)
                cost.Danger+=80f;
        }

        internal static bool SweptHit(Vector2 entry, Vector2 exit, Vector2 bounds)
        {
            Vector2 delta = exit - entry;
            float first = 0f, last = 1f;
            return ClipImpactAxis(entry.X,delta.X,bounds.X,ref first,ref last) &&
                   ClipImpactAxis(entry.Y,delta.Y,bounds.Y,ref first,ref last);
        }

        private static bool ClipImpactAxis(float start, float delta, float bound, ref float first, ref float last)
        {
            if (Math.Abs(delta) < 0.0001f) return Math.Abs(start) <= bound;
            float near = (-bound - start) / delta, far = (bound - start) / delta;
            first = Math.Max(first,Math.Min(near,far));
            last = Math.Min(last,Math.Max(near,far));
            return first <= last;
        }
    }

    public static partial class Runtime
    {
        public static bool MoonLordAssistEnabled;
        private static readonly MoonLordMovement moonMovement = new MoonLordMovement();
        private static readonly CombatPosition moonApproach=new CombatPosition();
        private static readonly int[] moonDaybreakStacks = new int[Main.maxNPCs];
        private static MoonLordMovement.Move moonMove;
        private static NPC moonCore, moonTarget;
        private static WorldFileData moonWorld;
        private static MoonLordArena moonArena;
        private static Vector2 moonArenaProbe;
        private static int moonPlanTick, moonLastPlanTick, moonActiveTick = -1, moonHealTick, moonArenaTick;
        private static bool moonPausedFire;
        private static int moonSide;
        private static readonly MoonMovementSample[] moonSamples = new MoonMovementSample[16];
        private static int moonSampleNext,moonSampleCount;
        private static bool moonHadAutoMove;

        private struct MoonMovementSample
        {
            public int Tick,Life;
            public Vector2 Center,Velocity;
            public Vector2? Forecast;
            public float Flight;
            public bool Auto;
            public MoonLordMovement.Move Move;
        }

        public static void RecordMoonLordDamage(int damage,Player player,PlayerDeathReason reason)
        {
            RecordPillarDamage(damage,player,reason);
            RecordPlanteraDamage(damage,player,reason);
            if (cultistActive) RecordCultistDamage(damage,player,reason);
            if (!MoonLordAssistEnabled || Main.netMode != 0 || player != Main.LocalPlayer ||
                moonActiveTick < 0 || ticks - moonActiveTick > 1 || moonSampleCount == 0) return;
            try
            {
                Entity attacker;
                reason.TryGetCausingEntity(out attacker);
                var report = new StringBuilder();
                report.AppendFormat(CultureInfo.InvariantCulture,
                    "{0:O} tick={1} damage={2} life={3} wings={4} heldItem={5} projectile={6} center={7:0.0},{8:0.0}",
                    DateTime.Now,ticks,damage,player.statLife,player.wingsLogic,player.HeldItem.type,
                    reason.SourceProjectileType,player.Center.X,player.Center.Y);
                var projectile = attacker as Projectile;
                if (projectile != null)
                {
                    report.AppendFormat(CultureInfo.InvariantCulture,
                        " shot={0} at={1:0.0},{2:0.0} velocity={3:0.00},{4:0.00} ai={5:0.00},{6:0.00} localAI={7:0.00},{8:0.00}",
                        projectile.whoAmI,projectile.Center.X,projectile.Center.Y,projectile.velocity.X,
                        projectile.velocity.Y,projectile.ai[0],projectile.ai[1],projectile.localAI[0],projectile.localAI[1]);
                    if (projectile.type == ProjectileID.PhantasmalDeathray)
                    {
                        int source = (int)projectile.ai[1];
                        if (source >= 0 && source < Main.npc.Length && Main.npc[source] != null)
                            report.AppendFormat(CultureInfo.InvariantCulture," emitterNpc={0}",Main.npc[source].type);
                    }
                }
                else if (attacker is NPC) report.AppendFormat(CultureInfo.InvariantCulture," npc={0}",((NPC)attacker).type);
                report.AppendLine();
                for (int i = moonSampleCount; i > 0; i--)
                {
                    MoonMovementSample sample = moonSamples[(moonSampleNext + moonSamples.Length - i) % moonSamples.Length];
                    report.AppendFormat(CultureInfo.InvariantCulture,
                        "  {0} center={1:0.0},{2:0.0} velocity={3:0.00},{4:0.00} wing={5:0.0} life={6} auto={7} move={8},{9},{10}",
                        sample.Tick,sample.Center.X,sample.Center.Y,sample.Velocity.X,sample.Velocity.Y,
                        sample.Flight,sample.Life,sample.Auto,sample.Move.Direction,sample.Move.Jump,sample.Move.Drop);
                    if (sample.Forecast.HasValue)
                    {
                        Vector2 error = sample.Center - sample.Forecast.Value;
                        report.AppendFormat(CultureInfo.InvariantCulture," forecast={0:0.0},{1:0.0} error={2:0.0},{3:0.0}",
                            sample.Forecast.Value.X,sample.Forecast.Value.Y,error.X,error.Y);
                    }
                    report.AppendLine();
                }
                string file = Path.Combine(Path.GetDirectoryName(ConfigPath),"moon-lord-hits.log");
                File.AppendAllText(file,report.ToString());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        private struct MoonWeapon
        {
            public float Reach, StandOff;
            public bool CloseRange, PierceTiles, Daybreak;
        }

        private static bool MoonLordContext(Player player)
        {
            return MoonLordAssistEnabled && BossCombatContext(player);
        }

        private static bool BossCombatContext(Player player)
        {
            return Main.netMode == 0 && player == Main.LocalPlayer && Playable() &&
                !player.ghost && !player.CCed && !player.noItems && player.gravDir == 1f &&
                !Main.playerInventory && !Main.ingameOptionsWindow && !panelOpen && !Main.mapFullscreen &&
                !Main.inFancyUI && !Main.gamePaused && !Main.blockInput && !TextInput() &&
                !Terraria.GameInput.PlayerInput.WritingText && Main.CurrentInputTextTakerOverride == null &&
                player.talkNPC < 0 && player.chest == -1 && !AnglerLoopActive && !AreaWallToolActive &&
                (Main.instance == null || Main.instance.IsActive);
        }

        internal static bool MoonLordAutoWeapon(Item item)
        {
            return item != null && !item.IsAir && item.damage > 0 && item.shoot > 0 &&
                (CombatLoadout.Additional(item) || item.type==ItemID.TerraBlade || item.type == ItemID.SolarEruption || item.type == ItemID.DayBreak ||
                    ((item.ranged || item.magic) && !item.summon));
        }

        private static MoonWeapon MoonLordWeapon(Player player)
        {
            Item item = player.HeldItem;
            if(CombatLoadout.Additional(item) || item.type==ItemID.TerraBlade)
                return new MoonWeapon { Reach=CombatLoadout.Reach(player),StandOff=CombatLoadout.StandOff(player),CloseRange=true,PierceTiles=item.type==ItemID.DD2SquireBetsySword };
            if (item.type == ItemID.SolarEruption)
                return new MoonWeapon { Reach = 480, StandOff = 292, CloseRange = true, PierceTiles = true };
            if (item.type == ItemID.DayBreak)
                return new MoonWeapon { Reach = MoonLordDaybreak.MaximumRange, StandOff = MoonLordDaybreak.StandOff, Daybreak = true };
            float speed = MoonLordAutoWeapon(item) ? item.shootSpeed : 8f;
            return new MoonWeapon { Reach = 1250, StandOff = MathHelper.Clamp(180 + speed * 13,255,490) };
        }

        private static NPC FindMoonLord(Player player)
        {
            foreach (NPC npc in Main.npc)
                if (npc != null && npc.active && npc.life > 0 && npc.type == NPCID.MoonLordCore &&
                    (npc.ai[0] == 0f || npc.ai[0] == 1f) &&
                    Vector2.DistanceSquared(npc.Center,player.Center) < 2400 * 2400)
                    return npc;
            return null;
        }

        internal static NPC ChooseMoonLordTarget(Player player, NPC core, NPC locked = null)
        {
            var weapon = MoonLordWeapon(player);
            if (weapon.Daybreak) MoonLordDaybreak.CountAttachedSpears(player.whoAmI,moonDaybreakStacks);
            NPC best = null;
            float bestScore = float.MaxValue;
            foreach (NPC npc in Main.npc)
            {
                if (!MoonLordMovement.CanDamage(npc,core.whoAmI)) continue;
                Vector2 closest = npc.Hitbox.ClosestPointInRect(player.MountedCenter);
                float range = Vector2.Distance(player.MountedCenter,closest);
                if (range > 1250) continue;
                int travel = 0;
                Vector2 aim;
                bool reachable = weapon.Daybreak ? MoonLordDaybreak.TryAim(player,core,npc,out aim,out travel) :
                    range <= weapon.Reach && (weapon.PierceTiles ||
                    CombatGeometry.ClearPath(player.MountedCenter,npc.Center));
                if(CombatLoadout.Additional(player.HeldItem) || player.HeldItem.type==ItemID.TerraBlade)
                    reachable=CultistTerraBlade.TryEnemyAim(player,npc,null,out aim);
                float score = range + (reachable ? 0f : 1800f);
                score += 45f * npc.life / Math.Max(1,npc.lifeMax);
                if (weapon.CloseRange)
                {
                    score += Math.Max(0f,Math.Abs(player.MountedCenter.Y - npc.Center.Y) - 125f) * 0.35f;
                    if (!reachable && Math.Abs(player.MountedCenter.Y - closest.Y) >= weapon.Reach - 32f)
                        score += 750f;
                }
                if (npc == locked) score -= 65f;
                if (npc.type == NPCID.MoonLordHead && reachable) score -= weapon.CloseRange ? 100f : 65f;
                if (weapon.Daybreak && reachable)
                {
                    score += travel * 3f - moonDaybreakStacks[npc.whoAmI] * 23f;
                    if (npc.type == NPCID.MoonLordCore) score -= 240f;
                }
                if (score < bestScore) { bestScore = score; best = npc; }
            }
            return best;
        }

        public static void BeforeMoonLordMovement(Player player)
        {
            if (player != Main.LocalPlayer) return;
            pillarActiveTick=-100;
            moonActiveTick = -1;
            if (!MoonLordContext(player)) { ClearMoonLordInput(); BeforeCultistMovement(player); if(!cultistActive && !BeforePlanteraMovement(player))BeforePillarMovement(player);return; }
            NPC core = FindMoonLord(player);
            if (core == null) { moonCore=null; ClearMoonLordInput(); BeforeCultistMovement(player); if(!cultistActive && !BeforePlanteraMovement(player))BeforePillarMovement(player);return; }
            cultistActive=false;
            bool started = core != moonCore || moonWorld != Main.ActiveWorldFileData;
            if (started)
            {
                moonCore = core;
                moonWorld = Main.ActiveWorldFileData;
                moonSide = player.Center.X < core.Center.X ? -1 : 1;
                moonLastPlanTick = ticks;
                moonMove = default(MoonLordMovement.Move);
                moonHealTick = ticks;
                moonArena = null;
                moonArenaTick = ticks;
                moonTarget = null;
                moonMovement.CancelRoute();
                moonApproach.Clear();
                moonSampleNext=moonSampleCount=0;
                moonHadAutoMove=false;
            }
            moonActiveTick = ticks;
            if (unchecked(ticks - moonHealTick) >= 0 && TryMoonLordHeal(player))
                moonHealTick = unchecked(ticks + 30);
            bool canMove = CanMoveBossPlayer(player);
            int elapsed = unchecked(ticks - moonLastPlanTick);
            Vector2? expected = moonHadAutoMove ? moonMovement.ExpectedCenter(elapsed) : null;
            if (started || unchecked(ticks - moonPlanTick) >= 0 ||
                (canMove && elapsed > 0 && MoonLordMovement.HasImminentBarrage(player)))
            {
                moonPlanTick = unchecked(ticks + 3);
                moonLastPlanTick = ticks;
                moonMovement.Observe(player,core);
                moonTarget = ChooseMoonLordTarget(player,core,moonTarget);
                if (canMove)
                {
                    if (moonArena == null || (!moonArena.HasPlatforms && unchecked(ticks - moonArenaTick) >= 0 &&
                        Vector2.DistanceSquared(player.Center,moonArenaProbe) > 256f * 256f))
                    {
                        moonArena = new MoonLordArena(player);
                        moonArenaProbe = player.Center;
                        moonArenaTick = unchecked(ticks + 120);
                    }
                    if (Math.Abs(player.Center.X - core.Center.X) > 64)
                        moonSide = player.Center.X < core.Center.X ? -1 : 1;
                    var priorControls = moonMovement.FollowRoute(moonMove,Math.Max(0,elapsed - 1));
                    MoonWeapon weapon = MoonLordWeapon(player);
                    Vector2 preferred = player.Center;
                    if (weapon.Daybreak)
                    {
                        Vector2 aim;
                        int travel;
                        if (moonTarget != null && !MoonLordDaybreak.TryAim(player,core,moonTarget,out aim,out travel))
                        {
                            float side = player.Center.X < moonTarget.Center.X ? -1f : 1f;
                            preferred.X = moonTarget.Center.X + side * weapon.StandOff;
                        }
                    }
                    else if (weapon.CloseRange && moonTarget != null)
                    {
                        Vector2 target = moonTarget.Center;
                        Vector2 closest = moonTarget.Hitbox.ClosestPointInRect(player.MountedCenter);
                        float deltaY = Math.Abs(closest.Y - player.MountedCenter.Y);
                        if (deltaY < weapon.Reach - 32f &&
                            Vector2.DistanceSquared(closest,player.MountedCenter) > weapon.Reach * weapon.Reach)
                        {
                            float side = player.Center.X < target.X ? -1f : 1f;
                            float room = (float)Math.Sqrt(weapon.Reach * weapon.Reach - deltaY * deltaY);
                            preferred.X = target.X + side * Math.Min(room * 0.68f,weapon.StandOff);
                        }
                    }
                    else
                    {
                        float range = weapon.StandOff + (player.statLife < player.statLifeMax2 * 0.3f ? 65 : 0);
                        preferred.X = core.Center.X + moonSide * range;
                    }
                    if((CombatLoadout.Additional(player.HeldItem) || player.HeldItem.type==ItemID.TerraBlade) && moonTarget!=null)
                    {
                        Vector2 shot;
                        if(!CultistTerraBlade.TryEnemyAim(player,moonTarget,null,out shot))
                        {
                            float side=player.Center.X<moonTarget.Center.X?-1f:1f;
                            preferred.X=moonTarget.Center.X+side*CombatLoadout.StandOff(player);
                            float rise=player.Center.Y-moonTarget.Center.Y;
                            if(CombatMobility.CanRise(player,Math.Max(0f,rise),Math.Max(0f,player.wingTime-CombatMobility.Reserve(player,0.3f)),player.velocity.Y))
                                preferred.Y=moonTarget.Center.Y;
                        }
                    }
                    moonMovement.CombatApproachActive=false;
                    moonMovement.MoonFollowingWaypoint=null;
                    if(moonTarget!=null && MoonLordAutoWeapon(player.HeldItem) && !moonMovement.Defending)
                    {
                        bool obstructed=!weapon.PierceTiles && !CombatGeometry.ClearPath(player.MountedCenter,moonTarget.Center);
                        bool aboveReach=Math.Abs(player.MountedCenter.Y-moonTarget.Hitbox.ClosestPointInRect(player.MountedCenter).Y)>weapon.Reach;
                        Vector2 waypoint;
                        if((obstructed || aboveReach) && !MoonCanFireFrom(player,core,moonTarget,player.MountedCenter) &&
                            moonApproach.FiringGoal(player,moonTarget,ticks,
                                origin=>MoonCanFireFrom(player,core,moonTarget,origin),out waypoint))
                        {
                            preferred=waypoint;
                            moonMovement.MoonFollowingWaypoint=moonApproach.FollowingWaypoint;
                            moonMovement.CombatApproachActive=true;
                        }
                        else if(!obstructed && !aboveReach)moonApproach.Clear();
                    }
                    moonMove = moonMovement.Plan(player,core,preferred,priorControls,moonArena,Math.Max(0,elapsed));
                }
            }
            var controls = moonMovement.FollowRoute(moonMove,unchecked(ticks - moonLastPlanTick));
            moonPausedFire = canMove && moonMovement.ShouldPauseFire(controls);
            moonSamples[moonSampleNext] = new MoonMovementSample { Tick=ticks, Life=player.statLife,
                Center=player.Center, Velocity=player.velocity, Flight=player.wingTime,
                Auto=canMove, Move=canMove ? controls : default(MoonLordMovement.Move), Forecast=expected };
            moonSampleNext=(moonSampleNext+1)%moonSamples.Length;
            moonSampleCount=Math.Min(moonSampleCount+1,moonSamples.Length);
            moonHadAutoMove=canMove;
            if (!canMove) { moonPlanTick = ticks; moonMovement.CancelRoute(); moonApproach.Clear(); return; }
            ApplyBossMovement(player,controls);
        }

        private static void ClearMoonLordInput()
        {
            moonTarget=null;
            moonApproach.Clear();
            moonMovement.CancelRoute();
            moonHadAutoMove=false;
        }

        private static bool MoonCanFireFrom(Player p,NPC core,NPC target,Vector2 origin)
        {
            Vector2 aim;
            if(p.HeldItem.type==ItemID.DayBreak)
            {
                int travel;
                return MoonLordDaybreak.TryAimFrom(p,core,target,MoonLordDaybreak.ShotOrigin(p)+origin-p.MountedCenter,out aim,out travel);
            }
            if(CombatLoadout.Supported(p.HeldItem))return CombatPosition.CanAttack(p,target,origin,out aim);
            var weapon=MoonLordWeapon(p);
            if(Vector2.DistanceSquared(origin,target.Hitbox.ClosestPointInRect(origin))>weapon.Reach*weapon.Reach)return false;
            float lead=Math.Min(12f,Vector2.Distance(origin,target.Center)/Math.Max(1f,p.HeldItem.shootSpeed));
            Vector2 motion=target.type==NPCID.MoonLordHead?core.velocity:target.velocity;
            return CombatGeometry.ClearPath(origin,target.Center) && CombatGeometry.ClearPath(origin,target.Center+motion*lead);
        }

        private static bool CanMoveBossPlayer(Player player)
        { return !player.wet && CanControlBossMovement(player); }

        private static bool CanControlBossMovement(Player player)
        {
            return !player.controlLeft && !player.controlRight && !player.controlUp && !player.controlDown &&
                !player.controlJump && !player.controlHook && !player.mount.Active && !player.pulley &&
                !player.controlUseTile && !worldRightClaimed;
        }

        private static void ApplyBossMovement(Player player,MoonLordMovement.Move controls)
        {
            player.controlLeft = controls.Direction < 0;
            player.controlRight = controls.Direction > 0;
            player.controlJump = controls.Jump && (player.velocity.Y != 0 || player.releaseJump);
            player.controlDown = controls.Drop && MoonLordMovement.IsGrounded(player);
        }

        internal static bool TryMoonLordHeal(Player player)
        {
            if (player.statLife <= 0 || player.statLife * 100 > player.statLifeMax2 * 65 ||
                (!HealingNoCooldownEnabled && player.potionDelay > 0))
                return false;
            player.QuickHeal();
            return true;
        }

        internal static bool TryMoonLordAim(Player player, out Vector2 aim)
        {
            aim = Vector2.Zero;
            if (moonActiveTick != ticks || moonPausedFire || !MoonLordContext(player) || moonCore == null || !moonCore.active ||
                player.controlUseItem || player.controlUseTile || player.mouseInterface || worldRightClaimed ||
                player.altFunctionUse != 0 || FishingActive || !MoonLordMovement.CanDamage(moonTarget,moonCore.whoAmI))
                return false;
            Item item = player.HeldItem;
            if (!MoonLordAutoWeapon(item)) return false;
            if(CombatLoadout.Additional(item) || item.type==ItemID.TerraBlade)
                return CultistTerraBlade.TryEnemyAim(player,moonTarget,null,out aim);
            if (item.type == ItemID.DayBreak)
            {
                int travel;
                return MoonLordDaybreak.TryAim(player,moonCore,moonTarget,out aim,out travel);
            }
            Vector2 origin = player.RotatedRelativePoint(player.MountedCenter);
            aim = moonTarget.Center;
            float lead = MathHelper.Clamp(Vector2.Distance(origin,aim) / Math.Max(1f,item.shootSpeed),0,
                item.type == ItemID.SolarEruption ? 16 : 12);
            Vector2 motion = moonTarget.type == NPCID.MoonLordHead ? moonCore.velocity : moonTarget.velocity;
            aim += motion * lead;
            var reach=MoonLordWeapon(player);
            if(Vector2.DistanceSquared(origin,moonTarget.Hitbox.ClosestPointInRect(origin))>reach.Reach*reach.Reach)return false;
            if(!reach.PierceTiles && (!CombatGeometry.ClearPath(origin,moonTarget.Center) || !CombatGeometry.ClearPath(origin,aim)))return false;
            return true;
        }

        private static bool TryMoonLordAttack(Player player)
        {
            Vector2 aim;
            if (!TryMoonLordAim(player,out aim)) return false;
            Item item = player.HeldItem;
            var weapon = MoonLordWeapon(player);
            bool canStart = player.itemAnimation == 0 && player.itemTime == 0;
            if (!item.channel && !canStart) return false;
            if (item.useAmmo > 0 && !player.HasAmmo(item,true)) return false;
            Vector2 origin = player.RotatedRelativePoint(player.MountedCenter);
            if (!weapon.Daybreak)
            {
                if (Vector2.DistanceSquared(origin,moonTarget.Hitbox.ClosestPointInRect(origin)) > weapon.Reach * weapon.Reach)
                    return false;
                if (!weapon.PierceTiles && (!CombatGeometry.ClearPath(origin,moonTarget.Center) || !CombatGeometry.ClearPath(origin,aim))) return false;
            }
            ApplyBossAttack(player,aim,canStart);
            return true;
        }

        private static void ApplyBossAttack(Player player,Vector2 aim,bool canStart)
        {
            oldMouseX = Main.mouseX;
            oldMouseY = Main.mouseY;
            aimChanged = true;
            Main.mouseX = (int)Math.Round(aim.X - Main.screenPosition.X);
            Main.mouseY = (int)Math.Round(aim.Y - Main.screenPosition.Y);
            player.controlUseItem = true;
            if (canStart) player.releaseUseItem = true;
        }

        internal static Vector2 MoonLordCursorPosition(Vector2 worldAim)
        {
            Vector2 screen = Vector2.Transform(worldAim - Main.screenPosition,Main.GameViewMatrix.TransformationMatrix);
            return Vector2.Transform(screen,Matrix.Invert(Main.UIScaleMatrix));
        }

        public static bool DrawMoonLordAimCursor()
        {
            Vector2 aim;
            if (!TryMoonLordAim(Main.LocalPlayer,out aim) && !TryCultistAim(Main.LocalPlayer,out aim) && !TryPlanteraAim(Main.LocalPlayer,out aim) && !TryPillarAim(Main.LocalPlayer,out aim)) return false;
            Vector2 cursor = MoonLordCursorPosition(aim);
            int x = Main.mouseX, y = Main.mouseY;
            try
            {
                Main.mouseX = (int)Math.Round(cursor.X);
                Main.mouseY = (int)Math.Round(cursor.Y);
                Main.DrawCursor(Main.DrawThickCursor());
                return true;
            }
            finally { Main.mouseX = x; Main.mouseY = y; }
        }

    }
}
