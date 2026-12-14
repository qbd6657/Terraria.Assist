using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerrariaAssist
{
    internal static class PillarTerrain
    {
        internal static bool InLiquid(Vector2 position, int width, int height)
        {
            float right = position.X + width, bottom = position.Y + height;
            int left = Math.Max(0, (int)(position.X / 16f));
            int top = Math.Max(0, (int)(position.Y / 16f));
            int lastX = Math.Min(Main.tile.GetLength(0) - 1, (int)((right - 0.01f) / 16f));
            int lastY = Math.Min(Main.tile.GetLength(1) - 1, (int)((bottom - 0.01f) / 16f));
            for (int x = left; x <= lastX; x++)
            for (int y = top; y <= lastY; y++)
            {
                Tile tile = Main.tile[x,y];
                if (tile != null && tile.liquid > 0 && bottom > (y + 1) * 16f - tile.liquid / 16f)
                    return true;
            }
            return false;
        }

        internal static bool InLiquid(Player player, Vector2 center)
        {
            return InLiquid(center - player.Size * 0.5f, player.width, player.height);
        }

        internal static bool ClearDryPath(Player player, Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            Vector2 half = player.Size * 0.5f;
            int steps = Math.Max(1, (int)Math.Ceiling(delta.Length() / 8f));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 position = from + delta * (i / (float)steps) - half;
                if (InLiquid(position, player.width, player.height) ||
                    Collision.SolidCollision(position, player.width, player.height)) return false;
            }
            return true;
        }

        // Search connected body-clear cells. An attack position only counts
        // after the search actually reaches it from the player's side.
        internal static Vector2[] FindDetour(Player p, Vector2 target, Func<Vector2,float> standCost,Predicate<Vector2> canTraverse=null,float minimumStandCost=-1600f)
        {
            const int width = 113, height = 82, startX = 56, startY = 29;
            const int step = 16;
            int origin = startY * width + startX;
            Vector2 start = p.Center;
            var parent = new int[width * height];
            var distance = new int[parent.Length];
            var queue = new Queue<int>();
            parent[origin] = origin + 1;
            queue.Enqueue(origin);
            var nodes = new List<int>();
            float best = float.PositiveInfinity;
            Vector2[] result = null;
            int visited = 0;
            while (queue.Count > 0 && visited++ < 6800)
            {
                int cell = queue.Dequeue();
                if (distance[cell] * step + minimumStandCost >= best) break;
                int x = cell % width, y = cell / width;
                Vector2 here = start + new Vector2((x - startX) * step, (y - startY) * step);
                if (distance[cell] >= 3 && Math.Abs(here.X - target.X) <= 700f && Math.Abs(here.Y - target.Y) <= 560f)
                {
                    // Grid centers follow the player's current offset. Snap a
                    // potential destination's feet to the actual tile top.
                    float feet = (float)Math.Round((here.Y + p.height * 0.5f) / 16f) * 16f;
                    Vector2 stand = new Vector2(here.X, feet - p.height * 0.5f);
                    if (CombatGeometry.Supported(new Vector2(stand.X,feet)) && ClearDryPath(p,here,stand))
                    {
                        float value = standCost(stand);
                        if (value + distance[cell] * step < best)
                        {
                            nodes.Clear();
                            for (int walk = cell; walk != origin; walk = parent[walk] - 1) nodes.Add(walk);
                            var path = new List<Vector2>();
                            for (int i = nodes.Count - 1; i >= 0; i--)
                            {
                                if (i > 0 && i < nodes.Count - 1 && nodes[i] - nodes[i+1] == nodes[i-1] - nodes[i])
                                    continue;
                                path.Add(start + new Vector2((nodes[i] % width - startX) * step, (nodes[i] / width - startY) * step));
                            }
                            if (Vector2.DistanceSquared(path[path.Count-1],stand)>1f) path.Add(stand);
                            Vector2[] candidate = path.ToArray();
                            if (CombatMobility.CanTravel(p,candidate))
                            {
                                result = candidate;
                                best = value + distance[cell] * step;
                            }
                        }
                    }
                }
                if (result != null && distance[cell] > 49 && distance[cell] * step > best + 520f) continue;
                for (int direction = 0; direction < 4; direction++)
                {
                    int dx = direction == 0 ? -1 : direction == 1 ? 1 : 0;
                    int dy = direction == 2 ? 1 : direction == 3 ? -1 : 0;
                    int nextX = x + dx, nextY = y + dy;
                    if (nextX < 0 || nextX >= width || nextY < 0 || nextY >= height) continue;
                    int next = nextY * width + nextX;
                    if (parent[next] != 0) continue;
                    Vector2 point = here + new Vector2(dx * step, dy * step);
                    if (!WorldGen.InWorld((int)(point.X/16f),(int)(point.Y/16f),10)) continue;
                    if (canTraverse!=null && !canTraverse(point) || !ClearDryPath(p,here,point)) continue;
                    parent[next] = cell + 1;
                    distance[next] = distance[cell] + 1;
                    queue.Enqueue(next);
                }
            }
            return result;
        }
    }

    internal sealed class PillarShore
    {
        private Vector2 bank, searchedFrom;
        private int searchedAt;
        private bool escaping, hasBank;
        internal Vector2 Goal { get { return bank; } }

        internal void Clear()
        {
            escaping = hasBank = false;
        }

        internal bool TryMove(Player player, int tick, out MoonLordMovement.Move move)
        {
            move = new MoonLordMovement.Move();
            bool wet = player.wet || PillarTerrain.InLiquid(player,player.Center);
            if (!wet && (!escaping || !hasBank || MoonLordMovement.IsGrounded(player) ||
                Vector2.DistanceSquared(player.Center,bank) < 20f * 20f))
            {
                Clear();
                return false;
            }
            if (!escaping || unchecked(tick - searchedAt) >= (hasBank ? 45 : 16))
            {
                bool stalled = Vector2.DistanceSquared(player.Center,searchedFrom) < 24f * 24f;
                if (!escaping || !hasBank || stalled) hasBank = FindBank(player,out bank);
                escaping = true;
                searchedAt = tick;
                searchedFrom = player.Center;
            }
            Vector2 headroom = player.Center - new Vector2(0f,24f);
            bool clearUp = CombatGeometry.ClearBodyPath(player,player.Center,headroom);
            int direction = Math.Abs(bank.X - player.Center.X) > 8f ? Math.Sign(bank.X - player.Center.X) : 0;
            if (direction != 0 && clearUp && !CombatGeometry.ClearBodyPath(player,player.Center,
                player.Center + new Vector2(direction * 12f,0f))) direction = 0;
            bool rise = clearUp && (player.Center.Y > bank.Y - 12f ||
                wet && player.velocity.Y >= 0f && player.Center.Y > bank.Y - 40f);
            move.Direction = direction;
            move.Jump = rise && (!player.wet || !player.accFlipper || player.releaseJump || player.jump > 0);
            return true;
        }

        private static bool FindBank(Player p, out Vector2 bank)
        {
            Vector2 here = p.Center;
            bank = here - new Vector2(0f,72f);
            float best = float.PositiveInfinity;
            int firstX = (int)(here.X / 16f), firstY = (int)(p.Bottom.Y / 16f);
            for (int offset = -34; offset <= 34; offset++)
            {
                int col = firstX + offset;
                float x = col * 16f + 8f;
                for (int row = firstY - 38; row <= firstY + 2; row++)
                {
                    if (!WorldGen.InWorld(col,row,10)) continue;
                    Vector2 feet = new Vector2(x,row * 16f);
                    float y = feet.Y - p.height * 0.5f;
                    float rise = Math.Max(0f,here.Y - y);
                    float score = Math.Abs(x - here.X) + rise * 1.6f + Math.Max(0f,y - here.Y) * 3f;
                    if (score >= best || !CombatGeometry.Supported(feet)) continue;
                    Vector2 stand = new Vector2(x,y);
                    if (PillarTerrain.InLiquid(p,stand)) continue;
                    Vector2 turn = new Vector2(here.X,Math.Min(here.Y,stand.Y - 12f));
                    if (!CombatGeometry.ClearBodyPath(p,here,stand) &&
                        (!CombatGeometry.ClearBodyPath(p,here,turn) ||
                         !CombatGeometry.ClearBodyPath(p,turn,new Vector2(stand.X,turn.Y)) ||
                         !CombatGeometry.ClearBodyPath(p,new Vector2(stand.X,turn.Y),stand))) continue;
                    bank = stand;
                    best = score;
                }
            }
            if (!float.IsPositiveInfinity(best)) return true;
            // A deep or roofed pool can have no stand within the search.
            // Head toward the nearest body-clear column with air above it.
            for (int distance = 0; distance <= 256; distance += 16)
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 across = here + new Vector2(distance * side,0f);
                if (!WorldGen.InWorld((int)(across.X/16f),firstY,10) ||
                    !CombatGeometry.ClearBodyPath(p,here,across)) continue;
                for (int rise = 32; rise <= 448; rise += 16)
                {
                    Vector2 point = across - new Vector2(0f,rise);
                    if (!WorldGen.InWorld((int)(point.X/16f),(int)(point.Y/16f),10) ||
                        !CombatGeometry.ClearBodyPath(p,across,point)) break;
                    if (PillarTerrain.InLiquid(p,point)) continue;
                    bank = point;
                    return true;
                }
            }
            return false;
        }
    }
}
