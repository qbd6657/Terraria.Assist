using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerrariaAssist
{
    internal sealed class FishingCast
    {
        private readonly Projectile bobber = new Projectile();
        private readonly float speed;
        private readonly Vector2 size, collisionOffset;
        private readonly int collisionWidth, collisionHeight;

        internal FishingCast(Player player)
        {
            var rod = player.HeldItem;
            bobber.SetDefaults(player.overrideFishingBobber >= 0 ? player.overrideFishingBobber : rod.shoot);
            speed = rod.shootSpeed;
            size = bobber.Size;
            Vector2 anchor;
            bobber.GetCollisionParams(out anchor, out collisionWidth, out collisionHeight);
            collisionOffset = size * 0.5f - new Vector2(collisionWidth, collisionHeight) * anchor;
        }

        internal static Vector2 Origin(Player player)
        {
            return player.RotatedRelativePoint(player.MountedCenter);
        }

        internal bool TryAim(Vector2 origin, Vector2 target, Rectangle water, int liquid, out Vector2 aim, out Vector2 entry)
        {
            aim = entry = default(Vector2);
            if (!bobber.bobber || speed <= 0f || Vector2.DistanceSquared(origin, target) >= 880f * 880f) return false;

            float side = target.X < origin.X ? -1f : 1f;
            int preferred = (int)Math.Round(Math.Atan2(target.Y - origin.Y, Math.Abs(target.X - origin.X)) * 180 / Math.PI);
            preferred = Math.Max(-90, Math.Min(90, (int)Math.Round(preferred / 3f) * 3));
            bool honey = Collision.honey, shimmer = Collision.shimmer, up = Collision.up, down = Collision.down;
            bool stair = Collision.stair, stairFall = Collision.stairFall, sloping = Collision.sloping;
            try
            {
                // Try the direction toward the pool, then alternate shallower and steeper casts.
                for (int offset = 0; offset <= 180; offset += 3)
                {
                    if (TryAngle(origin, water, liquid, side, preferred - offset, out aim, out entry) ||
                        (offset != 0 && TryAngle(origin, water, liquid, side, preferred + offset, out aim, out entry)))
                        return true;
                }
                return false;
            }
            finally
            {
                Collision.honey = honey; Collision.shimmer = shimmer;
                Collision.up = up; Collision.down = down;
                Collision.stair = stair; Collision.stairFall = stairFall; Collision.sloping = sloping;
            }
        }

        private bool TryAngle(Vector2 origin, Rectangle water, int liquid, float side, int degrees,
            out Vector2 aim, out Vector2 entry)
        {
            aim = entry = default(Vector2);
            if (degrees < -90 || degrees > 90) return false;
            double angle = degrees * Math.PI / 180;
            var direction = new Vector2((float)Math.Cos(angle) * side, (float)Math.Sin(angle));
            // ItemCheck_Shoot takes integer mouse coordinates. Use the same quantized aim for the preview.
            aim = origin + direction * 512f;
            direction = new Vector2((float)Math.Round(aim.X), (float)Math.Round(aim.Y)) - origin;
            direction.Normalize();
            Vector2 velocity = direction * speed;
            Vector2 position = origin - size * 0.5f;
            // Match vanilla dry bobber motion and accept only the first contact with the intended water.
            for (int frame = 0; frame < 200; frame++)
            {
                Vector2 center = position + size * 0.5f;
                if (!WorldGen.InWorld((int)(center.X / 16f), (int)(center.Y / 16f), 2) ||
                    Vector2.DistanceSquared(origin, center) > 880f * 880f ||
                    (center.X < water.Left && velocity.X <= 0f) || (center.X >= water.Right && velocity.X >= 0f)) break;
                if (Collision.WetCollision(position, bobber.width, bobber.height))
                {
                    entry = center;
                    int kind = Collision.shimmer ? 3 : Collision.honey ? 2 :
                        Collision.LavaCollision(position, bobber.width, bobber.height) ? 1 : 0;
                    // The float keeps moving after entry. Vanilla halves water travel
                    // (quarters it in honey) and damps horizontal speed by 0.9 per update.
                    float settledX = center.X + velocity.X * (kind == 2 ? 2.5f : 5f);
                    return kind == liquid && water.Contains((int)center.X, (int)center.Y) &&
                        settledX >= water.Left + 2 && settledX < water.Right - 2;
                }
                if (center.Y >= water.Bottom && velocity.Y >= 0f) break;
                if (velocity.Y == 0f) velocity.X *= 0.95f;
                velocity.X *= 0.98f;
                velocity.Y = Math.Min(15.9f, velocity.Y + 0.2f);
                Vector2 bounds = position + collisionOffset;
                if (Collision.TileCollision(bounds, velocity, collisionWidth, collisionHeight, true, true) != velocity) break;
                var slope = Collision.SlopeCollision(bounds, velocity, collisionWidth, collisionHeight, 0f, true);
                if (slope != new Vector4(bounds.X, bounds.Y, velocity.X, velocity.Y)) break;
                position += velocity;
            }
            return false;
        }
    }
}
