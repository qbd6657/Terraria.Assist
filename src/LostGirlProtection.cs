using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool ProtectLostGirlFromSummonsEnabled = true;

        private static bool IsProtectedLostGirl(NPC npc)
        {
            return ProtectLostGirlFromSummonsEnabled && Main.netMode != 2 &&
                npc != null && npc.type == NPCID.LostGirl;
        }

        public static bool BlockLostGirlSummonChase(NPC npc, object attacker)
        {
            return IsProtectedLostGirl(npc) && IsLocalSummonAttack(attacker as Projectile);
        }

        public static bool BlockLostGirlSummonHit(NPC npc, Projectile projectile)
        {
            return IsProtectedLostGirl(npc) && IsLocalSummonAttack(projectile);
        }

        public static bool CanMarkSummonTarget(NPC npc, Player player, bool ignoreDontTakeDamage)
        {
            return (!IsProtectedLostGirl(npc) || player.whoAmI != Main.myPlayer) &&
                npc.CanBeChasedBy(player,ignoreDontTakeDamage);
        }

        private static bool IsLocalSummonAttack(Projectile projectile)
        {
            if (projectile == null || projectile.owner != Main.myPlayer || !projectile.OwnedBySomeone)
                return false;
            int type = projectile.type;
            if ((uint)type >= (uint)ProjectileID.Count) return false;
            if (projectile.minion || projectile.sentry || ProjectileID.Sets.MinionShot[type] ||
                ProjectileID.Sets.SentryShot[type] || ProjectileID.Sets.IsAWhip[type])
                return true;
            // These secondary effects are separate projectiles outside the native minion and sentry sets.
            switch (type)
            {
                case ProjectileID.StardustGuardianExplosion:
                case ProjectileID.ScytheWhipProj:
                case ProjectileID.CoolWhipProj:
                case ProjectileID.FireWhipProj:
                case ProjectileID.CobWhipSpider:
                case ProjectileID.MeteorWhipMeteor:
                case ProjectileID.FlowerWhipPetal:
                case ProjectileID.ConstellationStar:
                case ProjectileID.MoonLordWhipProc:
                    return true;
                default:
                    return false;
            }
        }
    }
}
