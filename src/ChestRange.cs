using Terraria;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool ExtendedChestRangeEnabled = true;

        public static float NearbyChestRange()
        {
            // Zero asks the original lookup to use its default range.
            return ExtendedChestRangeEnabled && Main.netMode == 0 ? 100 * 16f : 0f;
        }
    }
}
