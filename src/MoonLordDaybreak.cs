using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    internal static class MoonLordDaybreak
    {
        internal const float MaximumRange = 1250f;
        internal const float StandOff = 510f;
        private const int UpdatesPerTick = 2, MaximumUpdates = 144;
        private const int GravityStart = 45;
        private const float HorizontalDrag = 0.995f, Gravity = 0.15f;

        internal static Vector2 ShotOrigin(Player player)
        {
            Vector2 origin = player.RotatedRelativePoint(player.MountedCenter);
            origin.Y = player.position.Y + player.height / 3;
            return origin;
        }

        internal static bool TryAim(Player player, NPC core, NPC target, out Vector2 aim, out int travelTicks)
        {
            return TryAimFrom(player,core,target,ShotOrigin(player),out aim,out travelTicks);
        }

        internal static bool TryAimFrom(Player player,NPC core,NPC target,Vector2 origin,out Vector2 aim,out int travelTicks,NPC protectedBoss=null)
        {
            aim = Vector2.Zero;
            travelTicks = 0;
            Vector2 targetCenter = target.Center;
            Vector2 targetMotion = target.type == NPCID.MoonLordHead ? core.velocity : target.velocity;
            if (Vector2.DistanceSquared(origin,target.Hitbox.ClosestPointInRect(origin)) > MaximumRange * MaximumRange)
                return false;

            Item weapon = player.HeldItem;
            float speed = weapon.shootSpeed;
            if (!ProjectileID.Sets.NoMeleeSpeedVelocityScaling[weapon.shoot]) speed /= player.meleeSpeed;
            if (!(speed > 0f) || float.IsInfinity(speed)) return false;

            // Solve for the initial velocity required at each native projectile update.
            // Seek each crossing of the launch speed to try the lower arc before the higher one.
            float horizontalScale = 1f, horizontalTravel = 0f, fallSpeed = 0f, fallTravel = 0f;
            float previousError = float.PositiveInfinity;
            Vector2 previous = Vector2.Zero;
            bool collisionUp = Collision.up, collisionDown = Collision.down;
            try
            {
                for (int update = 1; update <= MaximumUpdates; update++)
                {
                    if (update >= GravityStart)
                    {
                        horizontalScale *= HorizontalDrag;
                        fallSpeed += Gravity;
                    }
                    horizontalTravel += horizontalScale;
                    fallTravel += fallSpeed;
                    Vector2 offset = targetCenter + targetMotion * TickAt(update) - origin;
                    var needed = new Vector2(offset.X / horizontalTravel,(offset.Y - fallTravel) / update);
                    float error = needed.Length() - speed;
                    if ((previousError >= 0f && error <= 0f) || (previousError < 0f && error >= 0f))
                    {
                        Vector2 direction = needed;
                        if (update > 1 && previousError != error)
                        {
                            float fraction = previousError / (previousError - error);
                            direction = Vector2.Lerp(previous,needed,fraction);
                        }
                        if (direction.LengthSquared() < 0.0001f)
                            direction = player.direction < 0 ? -Vector2.UnitX : Vector2.UnitX;
                        direction.Normalize();
                        if (TraceShot(origin,direction * speed,target,targetMotion,out travelTicks,protectedBoss))
                        {
                            aim = origin + direction * Math.Max(128f,offset.Length());
                            return true;
                        }
                    }
                    previous = needed;
                    previousError = error;
                }
            }
            finally
            {
                Collision.up = collisionUp;
                Collision.down = collisionDown;
            }
            return false;
        }

        private static int TickAt(int update) { return (update + UpdatesPerTick - 1) / UpdatesPerTick; }

        private static bool TraceShot(Vector2 center, Vector2 velocity, NPC target, Vector2 targetMotion, out int ticks,NPC protectedBoss=null)
        {
            ticks = 0;
            Rectangle hitbox = target.Hitbox;
            if (hitbox.Width > 8 && hitbox.Height > 8)
                hitbox.Inflate(-hitbox.Width / 8,-hitbox.Height / 8);
            Vector2 targetCenter = new Vector2(hitbox.Center.X,hitbox.Center.Y);
            var reach = new Vector2(hitbox.Width * 0.5f + 7f,hitbox.Height * 0.5f + 7f);
            var tileAnchor = new Vector2(5f);
            for (int update = 1; update <= MaximumUpdates; update++)
            {
                if (update >= GravityStart)
                {
                    velocity.X *= HorizontalDrag;
                    velocity.Y += Gravity;
                }
                Vector2 next = center + velocity;
                if(protectedBoss!=null)
                    foreach(NPC clone in Main.npc)
                        if(clone!=null && clone.active && clone.type==NPCID.CultistBossClone && clone.ai[3]==protectedBoss.whoAmI &&
                            MoonLordMovement.SweptHit(center-clone.Center,next-clone.Center,clone.Size*0.5f+new Vector2(12f)))return false;
                if (!WorldGen.InWorld((int)(next.X / 16f),(int)(next.Y / 16f),2) ||
                    Vector2.DistanceSquared(Collision.TileCollision(center - tileAnchor,velocity,10,10,true,true),velocity) > 0.0001f)
                    return false;
                center = next;
                int elapsed = TickAt(update);
                Vector2 difference = center - (targetCenter + targetMotion * elapsed);
                if (Math.Abs(difference.X) >= reach.X || Math.Abs(difference.Y) >= reach.Y) continue;
                ticks = elapsed;
                return true;
            }
            return false;
        }

        internal static void CountAttachedSpears(int owner, int[] counts)
        {
            Array.Clear(counts,0,counts.Length);
            foreach (Projectile spear in Main.projectile)
            {
                if (spear == null || !spear.active || spear.type != ProjectileID.Daybreak ||
                    spear.owner != owner || spear.ai[0] != 1f) continue;
                int target = (int)spear.ai[1];
                if (target >= 0 && target < counts.Length && counts[target] < 8) counts[target]++;
            }
        }
    }
}
