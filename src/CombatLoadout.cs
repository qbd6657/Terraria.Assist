using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    // Native weapon families; never treat a short arc as a travelling Terra wave.
    internal static class CombatLoadout
    {
        internal static bool Additional(Item item)
        { return item!=null && (item.type==ItemID.NightsEdge || item.type==ItemID.Excalibur ||
            item.type==ItemID.TrueNightsEdge || item.type==ItemID.TrueExcalibur || item.type==ItemID.DD2SquireBetsySword); }
        internal static bool Supported(Item item)
        { return item!=null && (Additional(item) || item.type==ItemID.TerraBlade || item.type==ItemID.SolarEruption || item.type==ItemID.DayBreak); }
        internal static bool Short(Item item)
        { return item.type==ItemID.NightsEdge || item.type==ItemID.Excalibur || item.type==ItemID.TrueExcalibur; }
        internal static float Reach(Player p)
        {
            Item w=p.HeldItem;float scale=p.GetAdjustedItemScale(w);
            if(w.type==ItemID.Excalibur)return 94f*1.6f*scale;
            if(w.type==ItemID.TrueExcalibur)return 94f*2.2f*scale;
            if(w.type==ItemID.NightsEdge)return 220f*scale;
            if(w.type==ItemID.TrueNightsEdge)
            { float speed=w.shootSpeed/(ProjectileID.Sets.NoMeleeSpeedVelocityScaling[w.shoot]?1f:Math.Max(0.05f,p.meleeSpeed));return speed*49f+100f*scale; }
            if(w.type==ItemID.SolarEruption)return 480f;
            if(w.type==ItemID.DayBreak)return MoonLordDaybreak.MaximumRange;
            return w.type==ItemID.DD2SquireBetsySword?1100f:CultistTerraBlade.ShotRange;
        }
        internal static float StandOff(Player p)
        { return Math.Min(360f,Reach(p)*(Short(p.HeldItem)?0.52f:0.62f)); }
        internal static bool TryAim(Player p,NPC enemy,NPC cultist,Vector2 origin,out Vector2 aim,bool positioning=false)
        {
            aim=Vector2.Zero;Item w=p.HeldItem;
            if(!Supported(w) || enemy==null || !enemy.active || enemy.life<=0 || enemy.dontTakeDamage && !positioning)return false;
            bool protect=cultist!=null && cultist.ai[0]==5f;
            if(protect && enemy==cultist && (cultist.ai[1]<(positioning?30f:120f) || cultist.ai[1]>=420f))return false;
            if(w.type==ItemID.TerraBlade)return CultistTerraBlade.TryEnemyAim(p,enemy,cultist,out aim);
            if(Vector2.Distance(origin,enemy.Hitbox.ClosestPointInRect(origin))>Reach(p))return false;
            if(w.type==ItemID.DayBreak)
            {
                // Preserve the native ballistic solver and do not fire piercing
                // weapons into a ritual whose decoys cannot be traced safely.
                int travel;return MoonLordDaybreak.TryAimFrom(p,enemy,enemy,MoonLordDaybreak.ShotOrigin(p)+origin-p.MountedCenter,out aim,out travel,protect?cultist:null);
            }
            float speed=w.shootSpeed;
            if(w.shoot>0 && !ProjectileID.Sets.NoMeleeSpeedVelocityScaling[w.shoot])speed/=Math.Max(0.05f,p.meleeSpeed);
            // Native Excalibur swings are attached to the player and
            // both variants legitimately leave Item.shootSpeed at zero.
            bool attachedSwing=w.type==ItemID.Excalibur || w.type==ItemID.TrueExcalibur;
            if(!attachedSwing && (!(speed>0f) || Single.IsInfinity(speed)))return false;
            float lead=Short(w)?Math.Min(6f,w.useAnimation*0.25f):Math.Min(35f,Vector2.Distance(origin,enemy.Center)/speed);
            Vector2 target=enemy.Center+enemy.velocity*lead;
            Vector2 axis=target-origin;if(axis.LengthSquared()<0.01f)axis=Vector2.UnitX;axis.Normalize();
            int direction=axis.X<0f?-1:1;
            float scale=p.GetAdjustedItemScale(w);
            if(w.type==ItemID.SolarEruption)
            {
                if(protect && ClonesNear(cultist,origin,480f))return false;
                aim=target;return Vector2.Distance(origin,enemy.Hitbox.ClosestPointInRect(origin))<=480f;
            }
            if(w.type==ItemID.DD2SquireBetsySword)
            {
                // Projectile 684 ignores tiles. The native muzzle is offset
                // 24 px perpendicular to the aim, not the player's center.
                Vector2 muzzle=origin+Vector2.Transform(axis,Matrix.CreateRotationZ(-direction*MathHelper.PiOver2))*24f;
                bool hit=false;Vector2 step=axis*speed;
                for(int t=1;t<=90;t++)
                {
                    Vector2 end=muzzle+step;Rectangle box=FutureBox(enemy,t);
                    if(protect && CloneLine(cultist,muzzle,end,14f))return false;
                    if(MoonLordMovement.SweptHit(muzzle-new Vector2(box.Center.X,box.Center.Y),end-new Vector2(box.Center.X,box.Center.Y),new Vector2(box.Width*0.5f+8f,box.Height*0.5f+8f)))hit=true;
                    muzzle=end;
                    if(Vector2.DistanceSquared(origin,muzzle)>Reach(p)*Reach(p))break;
                }
                if(protect && ClonesNear(cultist,origin,100f*scale))return false;
                if(hit)aim=target;return hit;
            }
            if(!CombatGeometry.ClearPath(origin,enemy.Center) || !CombatGeometry.ClearPath(origin,target))return false;
            int animation=Math.Max(8,(int)Math.Ceiling(w.useAnimation*Math.Max(0.05f,p.meleeSpeed)));
            bool contact=false;
            int ticks=w.type==ItemID.TrueNightsEdge?80:Math.Max(animation,w.type==ItemID.NightsEdge?30:animation);
            for(int t=1;t<=ticks;t++)
            {
                Vector2 owner=origin+(positioning?Vector2.Zero:p.velocity*t);
                Rectangle box=FutureBox(enemy,t);
                if(t<animation)
                {
                    float progress=(float)t/animation;
                    float factor=w.type==ItemID.TrueExcalibur?1.2f+progress:1f+progress*(w.type==ItemID.Excalibur?0.6f:0.2f);
                    float rotation=MathHelper.Pi*direction*progress+(direction<0?MathHelper.Pi:0f)+direction*MathHelper.Pi;
                    float angle=rotation+MathHelper.TwoPi/25f*direction;
                    Vector2 center=owner-new Vector2(direction,0f);
                    float radius=94f*factor*scale;
                    if(protect && CloneCone(cultist,center,radius+10f,angle))return false;
                    if(box.IntersectsConeSlowMoreAccurate(center,radius,angle,MathHelper.PiOver4))contact=true;
                }
                if(w.type==ItemID.NightsEdge && t<30)
                {
                    float travel=MathHelper.Clamp((t-10f)/15f,0f,1f);
                    Vector2 center=owner-axis*speed+axis*45f*travel;
                    float radius=94f*(1f+t/30f*0.2f+travel*0.4f)*scale;
                    float angle=(float)Math.Atan2(axis.Y,axis.X)+direction*0.1f*MathHelper.Pi*(t/30f+1f)+direction*MathHelper.TwoPi*2f*(t/30f);
                    if(protect && CloneCone(cultist,center,radius+10f,angle))return false;
                    if(box.IntersectsConeSlowMoreAccurate(center,radius,angle,MathHelper.PiOver4))contact=true;
                }
                if(w.type==ItemID.TrueNightsEdge)
                {
                    float growth=MathHelper.Clamp((t-12.8f)/84.2f,0f,1f);
                    Vector2 center=owner-axis*speed+axis*speed*growth*growth*77f;
                    float radius=100f*Utils.Remap(t,34f,97f,1.12f,1f)*scale;
                    if(!CombatGeometry.ClearPath(origin,center))break;
                    if(protect && ClonesNear(cultist,center,radius+10f))return false;
                    if(Vector2.Distance(center,box.ClosestPointInRect(center))<radius && CombatGeometry.ClearPath(center,new Vector2(box.Center.X,box.Center.Y)))contact=true;
                }
            }
            if(contact)aim=target;return contact;
        }
        private static Rectangle FutureBox(NPC enemy,int ticks)
        { Rectangle box=enemy.Hitbox;Vector2 offset=enemy.velocity*Math.Min(ticks,20);box.Offset((int)offset.X,(int)offset.Y);return box; }
        private static bool CloneCone(NPC cultist,Vector2 center,float radius,float angle)
        {
            foreach(NPC clone in Main.npc)if(Clone(clone,cultist) && clone.Hitbox.IntersectsConeSlowMoreAccurate(center,radius,angle,MathHelper.PiOver2+0.05f))return true;
            return false;
        }
        private static bool ClonesNear(NPC cultist,Vector2 center,float radius)
        {
            foreach(NPC clone in Main.npc)if(Clone(clone,cultist) && Vector2.Distance(center,clone.Hitbox.ClosestPointInRect(center))<radius)return true;
            return false;
        }
        private static bool CloneLine(NPC cultist,Vector2 start,Vector2 end,float pad)
        {
            foreach(NPC clone in Main.npc)if(Clone(clone,cultist) && MoonLordMovement.SweptHit(start-clone.Center,end-clone.Center,clone.Size*0.5f+new Vector2(pad)))return true;
            return false;
        }
        private static bool Clone(NPC clone,NPC cultist)
        { return clone!=null && clone.active && clone.type==NPCID.CultistBossClone && clone.ai[3]==cultist.whoAmI; }
    }
}
