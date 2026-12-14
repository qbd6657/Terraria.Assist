using Terraria;

// These methods are copied into the in-memory Terraria assembly by the launcher.
public static class RecoveryTemplates
{
    public static bool Validate(ref HitTile.HitTileObject hit)
    {
        if (hit.type == 0) return false;
        if (hit.timeToLive <= 0 || hit.damage <= 0)
        {
            hit.Clear();
            return true;
        }
        Tile tile = Main.tile[hit.X, hit.Y];
        if ((hit.type == 1 && !tile.active()) || (hit.type == 2 && tile.wall == 0))
        {
            hit.Clear();
            return true;
        }
        return false;
    }

    public static bool Tick(HitTile hit, int[] order)
    {
        if (hit == null) return false;
        bool cleanup = false, remaining = false;
        // Slot zero is the unused insertion buffer. Native ordering places
        // tracked blocks contiguously at slots 1..n.
        for (int slot = 1; slot < order.Length; slot++)
        {
            int i=order[slot];
            if (hit.data[i].type == 0) break;
            hit.data[i].timeToLive--;
            // 240 ticks total. The first 120 ticks are a grace period.
            if (hit.data[i].timeToLive < 120 && hit.data[i].damage > 0)
                hit.data[i].damage--;
            if (hit.data[i].timeToLive <= 0 || hit.data[i].damage <= 0)
                cleanup = true;
            else remaining = true;
        }
        if (cleanup) hit.Prune();
        return remaining;
    }
}
