using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerrariaAssist
{
    internal static class CombatMobility
    {
        private static Player sample;
        internal static float Reserve(Player p,float fraction)
        { return Math.Min(p.wingTimeMax,Math.Max(0f,p.wingTimeMax)*fraction); }
        // Runs native WingMovement on a detached player. No input, world state,
        // randomness or live player's wing energy is changed by this estimate.
        internal static bool CanRise(Player p,float rise,float available,float verticalSpeed)
        {
            if(rise<=0f)return true;
            if(p.wingsLogic<=0 || available<=0f)
            {
                float jump=Player.jumpSpeed;
                return MoonLordMovement.IsGrounded(p) && rise<jump*Player.jumpHeight+jump*jump/(2f*Math.Max(0.1f,p.gravity))-16f;
            }
            if(sample==null)sample=new Player();
            sample.wingsLogic=p.wingsLogic;sample.wingTimeMax=p.wingTimeMax;sample.wingTime=available;
            sample.empressBrooch=p.empressBrooch;sample.gravDir=1f;
            sample.controlJump=true;sample.controlUp=sample.controlDown=false;
            sample.velocity=new Vector2(0f,verticalSpeed==0f?-0.01f:verticalSpeed);
            float height=0f;
            int limit=p.empressBrooch?360:Math.Min(480,(int)Math.Ceiling(available)+1);
            for(int t=0;t<limit && sample.wingTime>0f;t++)
            {
                sample.WingMovement();height-=sample.velocity.Y;
                if(height>=rise+12f)return true;
            }
            return false;
        }
        internal static bool CanTravel(Player p,Vector2[] path)
        {
            Vector2 previous=p.Center;float climb=0f,airAcross=0f;
            foreach(Vector2 point in path)
            {
                climb+=Math.Max(0f,previous.Y-point.Y);
                if(!CombatGeometry.Supported(new Vector2(previous.X,previous.Y+p.height*0.5f)))airAcross+=Math.Abs(point.X-previous.X);
                previous=point;
            }
            float reserve=Reserve(p,0.2f);
            float air=p.wingsLogic>0?Math.Max(p.maxRunSpeed,p.GetWingStats(p.wingsLogic).AccRunSpeedOverride):p.maxRunSpeed;
            float budget=Math.Max(0f,p.wingTime-reserve-airAcross/Math.Max(1f,air)*0.5f);
            // Descents have a checked landing and do not require flying back to
            // the old ledge. A weak wing can take a lower route instead.
            return climb<=0f || CanRise(p,climb,budget,p.velocity.Y);
        }
    }
}
