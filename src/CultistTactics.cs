using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;

namespace TerrariaAssist
{
    internal sealed partial class MoonLordMovement
    {
        private bool cultistRitualDanger,cultistCastWarning;
        private Vector2 cultistRitualCenter,cultistCastCenter;

        private void ObserveCultistTactics(NPC boss)
        {
            Projectile circle;
            cultistRitualDanger=CultistTerraBlade.TryRitualCenter(boss,out cultistRitualCenter,out circle);
            int next=boss.ai[0]==0f?NextCultistCast(boss):(int)boss.ai[0];
            cultistCastWarning=next==3 || next==4 || next==7;
            cultistCastCenter=boss.Center;
            if(next==4)cultistCastCenter.Y-=100f;
            if(cultistRitualDanger && circle!=null && circle.ai[0]<300f && circle.ai[1]!=-1f)
            {
                int spawn=Math.Max(1,300-(int)circle.ai[0]);
                if(spawn<=ThreatHorizon)
                    Add(new Threat { Origin=circle.Center-new Vector2(0f,13f),HalfSize=new Vector2(80f),
                        Starts=spawn,Ends=ThreatHorizon+1,Weight=100f });
            }
        }

        internal static int NextCultistCast(NPC boss)
        {
            int slot=(int)boss.ai[3];
            if(slot==1 || boss.life>boss.lifeMax/2 && slot==7)return 3;
            if(slot==5 || boss.life<=boss.lifeMax/2 && slot==11)return 4;
            if(slot==3 || slot==7)return boss.life<=boss.lifeMax/2?7:2;
            return slot==9?2:0;
        }

        private void ForecastCultistVertical(Player player,bool fly,bool grounded,bool released,
            ref int jump,ref float flight,ref Vector2 velocity)
        {
            // JumpMovement first sustains an existing jump or starts a fresh one.
            // A fresh jump does not consume its first hold tick until the next frame.
            if(fly)
            {
                if(jump>0 && velocity.Y!=0f) { velocity.Y=-Player.jumpSpeed;jump--; }
                else if(grounded && released) { velocity.Y=-Player.jumpSpeed;jump=Player.jumpHeight; }
                else if(velocity.Y==0f)jump=0;
            }
            else jump=0;
            // Player.Update refills AFTER JumpMovement. Taking off immediately
            // cannot refill wings merely because the frame began on a platform.
            if(velocity.Y==0f && released)flight=player.wingTimeMax;
            // Player.Update can enter WingMovement on the very frame jump reaches
            // zero. Otherwise it applies gravity even during a held native jump.
            if(fly && player.wingsLogic>0 && flight>0f && jump==0 && velocity.Y!=0f)
            {
                if(wingSimulation==null)wingSimulation=new Player();
                wingSimulation.wingsLogic=player.wingsLogic;
                wingSimulation.wingTime=flight;wingSimulation.wingTimeMax=player.wingTimeMax;
                wingSimulation.empressBrooch=player.empressBrooch;
                wingSimulation.gravDir=1f;wingSimulation.velocity=velocity;
                wingSimulation.controlUp=wingSimulation.controlDown=false;
                wingSimulation.WingMovement();
                velocity.Y=wingSimulation.velocity.Y;flight=wingSimulation.wingTime;
            }
            else if(fly && player.wingsLogic>0 && velocity.Y>0f)
                velocity.Y=Math.Min(player.maxFallSpeed/3f,velocity.Y+player.gravity/3f);
            else velocity.Y=Math.Min(player.maxFallSpeed,velocity.Y+player.gravity);
        }

        private float CultistTacticalExposure(Vector2 center,Vector2 velocity)
        {
            float cost=0f;
            if(cultistRitualDanger)
                cost+=Math.Max(0f,320f-Vector2.Distance(center,cultistRitualCenter))*1.2f;
            if(cultistCastWarning)
                cost+=Math.Max(0f,540f-Vector2.Distance(center,cultistCastCenter))*0.4f;
            if((cultistCastWarning || CultistLightningActive) && Math.Abs(velocity.X)<2.5f)
                cost+=6f;
            return cost;
        }
    }

    internal static partial class CultistTerraBlade
    {
        internal static bool TryRitualCenter(NPC boss,out Vector2 center,out Projectile circle)
        {
            center=boss.Center;circle=null;
            Projectile active;
            if(((ProjectileKey)boss.ai[2]).TryGetActive(490,out active) && active.ai[1]!=-1f)
            { circle=active;center=active.Center;return true; }
            if(boss.ai[0]!=5f)return false;
            // Before the circle is emitted its future center is the boss's position.
            // A fallback centroid also supports scenes without a projectile key.
            int count=1;
            foreach(NPC clone in Main.npc)
                if(IsClone(clone,boss)) { center+=clone.Center;count++; }
            center/=count;
            return true;
        }

        internal static bool OutsideRitual(Player player,NPC boss)
        {
            Vector2 center;Projectile circle;
            return !TryRitualCenter(boss,out center,out circle) ||
                Vector2.DistanceSquared(player.Center,center)>=320f*320f;
        }

        internal static Vector2 ExteriorRitualPosition(Player player,NPC boss)
        {
            Vector2 center;Projectile circle;
            TryRitualCenter(boss,out center,out circle);
            Vector2 from=player.Center-center;
            if(from.LengthSquared()<1f)from=-Vector2.UnitY;
            if(from.LengthSquared()<320f*320f)
            {
                Vector2 outward=Vector2.Normalize(from);
                foreach(float turn in new[]{0f,-0.35f,0.35f,-0.70f,0.70f,-1.05f,1.05f})
                {
                    Vector2 point=center+Vector2.Transform(outward,Matrix.CreateRotationZ(turn))*410f;
                    if(WorldGen.InWorld((int)(point.X/16f),(int)(point.Y/16f),10) &&
                        CombatGeometry.ClearBodyPath(player,player.Center,point))return point;
                }
            }

            if(MoonLordMovement.IsGrounded(player))return player.Center;
            int row=(int)(player.Bottom.Y/16f);
            foreach(int offset in new[]{0,-32,32,-64,64,-112,112})
            {
                float x=player.Center.X+offset;
                for(int floor=row;floor<row+24;floor++)
                {
                    Vector2 feet=new Vector2(x,floor*16f);
                    Vector2 stand=feet-new Vector2(0f,player.height*0.5f);
                    if(stand.Y<player.Center.Y || !CombatGeometry.Supported(feet))continue;
                    if(Vector2.DistanceSquared(stand,center)>=325f*325f &&
                        CombatGeometry.ClearBodyPath(player,player.Center,stand))return stand;
                    break;
                }
            }
            return player.Center;
        }
    }
}
