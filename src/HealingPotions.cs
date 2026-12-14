using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool HealingNoCooldownEnabled = true;

        public static void ClearHealingPotionCooldown(Player player)
        {
            // The common idle path does no buff scan and allocates nothing.
            if (!HealingNoCooldownEnabled || player == null || player.whoAmI != Main.myPlayer
                || Main.netMode == 2 || player.potionDelay <= 0) return;
            player.potionDelay = 0;
            player.ClearBuff(BuffID.PotionSickness);
        }

        public static void HealingPotionUseCheck(Player player, Item item)
        {
            if (item != null && item.potion && item.healLife > 0)
                ClearHealingPotionCooldown(player);
        }
    }
}
