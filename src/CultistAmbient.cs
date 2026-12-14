using System;
using System.Globalization;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    internal sealed partial class MoonLordMovement
    {
        internal static bool AmbientHostile(NPC npc)
        {
            return npc!=null && npc.active && npc.life>0 && !npc.friendly && !npc.townNPC &&
                npc.type!=NPCID.LostGirl && npc.type!=NPCID.TargetDummy &&
                npc.type!=NPCID.CultistBossClone && npc.type!=NPCID.CultistTablet &&
                npc.type!=NPCID.CultistArcherBlue && npc.type!=NPCID.CultistArcherWhite && npc.type!=NPCID.CultistDevote;
        }

        private static Vector2 NormalizeAmbient(Vector2 value)
        { return value.LengthSquared()>0.001f?Vector2.Normalize(value):Vector2.Zero; }

        private static void AdvanceAmbientProjectile(ref Threat threat,int tick)
        {
            for(int sub=0;sub<threat.CultistUpdates;sub++)
            {
                threat.CultistAge++;
                // Native projectile 501 changes to a falling arc at age 18; Eyezor's 83 stays straight.
                if(threat.AmbientProjectile==501 && threat.CultistAge>=18)
                {
                    threat.Velocity.X*=0.995f;
                    threat.Velocity.Y+=0.2f;
                }
                threat.Origin+=threat.Velocity;
            }
        }

        private static void AdvanceAmbientNpc(ref Threat threat,Vector2 player,int tick)
        {
            Vector2 delta=player-threat.Origin;
            if(threat.AmbientStyle==85)
            {
                // Deadly Sphere's native pursuit state, including its distance-dependent speed.
                if(threat.CultistAge==1 || threat.CultistAge==0)
                {
                    float length=delta.Length();
                    Vector2 desired=length>0.001f?delta*((5.5f+length/100f)/length):Vector2.Zero;
                    threat.Velocity=(threat.Velocity*49f+desired)/50f;
                }
                else if(threat.CultistAge==2)
                    threat.Velocity=(threat.Velocity*2f+NormalizeAmbient(delta)*3f)/3f;
                else if(threat.CultistAge==3)
                    threat.Velocity=(threat.Velocity*2f+NormalizeAmbient(threat.Emitter-threat.Origin)*2f)/3f;
                else threat.Velocity=(threat.Velocity*19f+NormalizeAmbient(threat.Velocity)*2f)/20f;
            }
            else if(threat.AmbientGravity)
            {
                // Unknown fighter state transitions are re-observed every tick nearby;
                // the projection follows its current run and physical landing surface.
                if(threat.AmbientStyle==3)
                {
                    float desired=Math.Sign(delta.X)*threat.AmbientSpeed;
                    threat.Velocity.X+=MathHelper.Clamp(desired-threat.Velocity.X,-0.1f,0.1f);
                }
                threat.Velocity.Y=Math.Min(10f,threat.Velocity.Y+0.3f);
            }
            Vector2 allowed=threat.Velocity;
            if(threat.AmbientTile)
                allowed=Collision.TileCollision(threat.Origin-threat.HalfSize,allowed,
                    (int)(threat.HalfSize.X*2),(int)(threat.HalfSize.Y*2),false);
            threat.Origin+=allowed;
            threat.Velocity=allowed;
        }
    }

    public static partial class Runtime
    {
        private static NPC ChooseCultistAdd(Player player,bool urgent,out Vector2 aim)
        {
            NPC selected=null;
            aim=Vector2.Zero;
            float best=float.NegativeInfinity;
            foreach(NPC enemy in Main.npc)
            {
                if(!MoonLordMovement.AmbientHostile(enemy) || enemy==cultistBoss || enemy.dontTakeDamage ||
                    enemy.type>=NPCID.CultistDragonBody1 && enemy.type<=NPCID.CultistDragonTail ||
                    !enemy.CanBeChasedBy(player))continue;
                float distance=Vector2.Distance(player.Center,enemy.Center);
                if(distance>CultistTerraBlade.ShotRange)continue;
                Vector2 delta=enemy.Center-player.Center;
                Vector2 relative=enemy.velocity-player.velocity;
                float approach=relative.LengthSquared()<0.01f?0f:
                    MathHelper.Clamp(-Vector2.Dot(delta,relative)/relative.LengthSquared(),0f,25f);
                float closest=(delta+relative*approach).Length();
                bool dragon=enemy.type==NPCID.CultistDragonHead;
                bool danger=distance<300f || closest<(enemy.width+player.width)*0.5f+90f || dragon && distance<680f;
                if(urgent && !danger)continue;
                float score=(danger?1400f:0f)+(dragon?350f:0f)+Math.Max(0,enemy.damage)*2f-
                    distance-closest*0.5f+(enemy==cultistAttackTarget?80f:0f);
                if(score<=best)continue;
                Vector2 targetAim;
                if(!CultistTerraBlade.TryEnemyAim(player,enemy,cultistBoss,out targetAim))continue;
                best=score;
                selected=enemy;
                aim=targetAim;
            }
            return selected;
        }

        private static void TraceCultistCombat(Player player)
        {
            if(unchecked(ticks-cultistAttackLogTick)<60)return;
            cultistAttackLogTick=ticks;
            string line=String.Format(CultureInfo.InvariantCulture,
                "{0:O} tick={1} state={2}:{3} attack={4} distance={5:0} movement={6},{7},{8} risk={9:0.0} position={10:0.0},{11:0.0} velocity={12:0.0},{13:0.0} planAge={14} terrain={15} goal={16:0},{17:0} ritualPath={18}\r\n",
                DateTime.Now,ticks,cultistBoss.ai[0],cultistBoss.ai[1],cultistAttackState,
                Vector2.Distance(player.Center,cultistBoss.Center),cultistMove.Direction,cultistMove.Jump,cultistMove.Drop,
                cultistMovement.LastProjectedRisk,player.Center.X,player.Center.Y,player.velocity.X,player.velocity.Y,
                unchecked(ticks-cultistPlanTick),CultistTerrainTrace(),cultistMovement.LastGoal.X,
                cultistMovement.LastGoal.Y,cultistMovement.CultistRitualPath);
            try { File.AppendAllText(Path.Combine(Path.GetDirectoryName(ConfigPath),"cultist-combat.log"),line); }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
        }

        private static string CultistTerrainTrace()
        {
            return cultistTerrain==null || !cultistTerrain.HasLane ? "none" : String.Format(CultureInfo.InvariantCulture,
                "{0:0}:{1:0}:feet={2:0}",cultistTerrain.Left,cultistTerrain.Right,cultistTerrain.Feet);
        }
    }
}
