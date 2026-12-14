using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    internal sealed class MoonLordArena
    {
        private struct Lane
        {
            public int Left, Right, Floor;
        }

        private readonly List<Lane> lanes = new List<Lane>();
        private readonly float anchor;
        private float left, right, bottom;
        private float wallX, wallY;
        private int wallSide;
        internal bool HasPlatforms { get { return lanes.Count != 0; } }
        internal float LowestFloor { get { return bottom; } }

        internal MoonLordArena(Player player)
        {
            anchor = player.Center.X;
            left = anchor - 448f;
            right = anchor + 448f;
            if (Main.tile == null) return;
            int x = (int)(anchor / 16f), y = (int)(player.Bottom.Y / 16f);
            var candidates = new List<Lane>();
            int firstColumn = Math.Max(10,x - 92), lastColumn = Math.Min(Main.maxTilesX - 10,x + 93);
            for (int row = Math.Max(10,y - 42); row < Math.Min(Main.maxTilesY - 10,y + 38); row++)
            {
                int start = firstColumn;
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    if (column < lastColumn && IsPlatform(column,row)) continue;
                    if (column - start >= 18)
                        candidates.Add(new Lane { Left = start, Right = column, Floor = row });
                    start = column + 1;
                }
            }

            Lane seed = default(Lane);
            float best = float.NegativeInfinity;
            foreach (Lane lane in candidates)
            {
                int horizontalGap = Math.Max(0,Math.Max(lane.Left - x,x - lane.Right));
                if (horizontalGap > 28) continue;
                float score = Math.Min(90,lane.Right - lane.Left) * 0.25f -
                    horizontalGap * 2.5f - Math.Abs(y - lane.Floor) * 1.1f;
                foreach (Lane other in candidates)
                    if (Linked(lane,other)) score += 14f;
                if (score <= best) continue;
                seed = lane;
                best = score;
            }
            if (float.IsNegativeInfinity(best)) return;

            int min = seed.Left, max = seed.Right, lastFloor = seed.Floor;
            lanes.Add(seed);
            foreach (Lane lane in candidates)
            {
                if (!Linked(seed,lane)) continue;
                lanes.Add(lane);
                min = Math.Min(min,lane.Left);
                max = Math.Max(max,lane.Right);
                lastFloor = Math.Max(lastFloor,lane.Floor);
            }
            left = min * 16f + 54f;
            right = max * 16f - 54f;
            bottom = lastFloor * 16f;
        }

        private static bool Linked(Lane a, Lane b)
        {
            int height = Math.Abs(a.Floor - b.Floor);
            return height >= 4 && height <= 40 &&
                Math.Min(a.Right,b.Right) - Math.Max(a.Left,b.Left) >= 16;
        }

        private static bool IsPlatform(int x, int y)
        {
            Tile tile = Main.tile[x,y];
            return tile != null && tile.nactive() && TileID.Sets.Platforms[tile.type] &&
                tile.slope() == 0 && !tile.halfBrick() && tile.liquid == 0;
        }

        internal bool CanDrop(Player player)
        {
            if (!HasPlatforms) return false;
            int x = (int)(player.Center.X / 16f), y = (int)((player.Bottom.Y + 1) / 16f);
            if (!WorldGen.InWorld(x,y,10) || !IsPlatform(x,y)) return false;
            foreach (Lane lane in lanes)
                if (lane.Floor > y && lane.Floor - y <= 22 && x >= lane.Left + 2 && x < lane.Right - 2)
                    return true;
            return false;
        }

        internal Vector2 LandingGoal(Player player, bool staging)
        {
            Vector2 point = player.Center;
            float best = float.PositiveInfinity;
            foreach (Lane lane in lanes)
            {
                float fall = lane.Floor * 16f - player.Bottom.Y;
                if (fall < -1f) continue;
                float laneMiddle = (lane.Left + lane.Right) * 8f;
                float span = (lane.Right - lane.Left) * 8f;
                float room = staging ? Math.Min(span - 75f,span * 0.32f) : span - 75f;
                float x = MathHelper.Clamp(player.Center.X,laneMiddle - room,laneMiddle + room);
                float travel = 1.25f * Math.Abs(player.Center.X - x) + fall;
                if (travel >= best) continue;
                point = new Vector2(x,lane.Floor * 16f - player.height * 0.5f);
                best = travel;
            }
            return point;
        }

        internal Vector2 Guide(Player player, Vector2 desired)
        {
            float nearLeft = left, nearRight = right;
            float best = float.MaxValue;
            foreach (Lane lane in lanes)
            {
                float laneLeft = lane.Left * 16f + 54f, laneRight = lane.Right * 16f - 54f;
                float distance = Math.Abs(player.Bottom.Y - lane.Floor * 16f) +
                    2f * Math.Max(0f,Math.Max(laneLeft - player.Center.X,player.Center.X - laneRight));
                if (distance >= best) continue;
                best = distance;
                nearLeft = laneLeft;
                nearRight = laneRight;
            }
            float inset = Math.Min(90f,(nearRight - nearLeft) * 0.25f);
            desired.X = MathHelper.Clamp(desired.X,nearLeft + inset,nearRight - inset);
            if (HasPlatforms) desired.Y = Math.Min(desired.Y,bottom - player.height * 0.5f);
            if (Math.Abs(player.Center.Y - wallY) > 72f) wallSide = 0;
            int side = Math.Sign(desired.X - player.Center.X);
            if (side != 0 && wallSide == 0 && Math.Abs(desired.X - player.Center.X) > 24f)
            {
                Vector2 step = new Vector2(side * 8f,0f);
                Vector2 position = player.position;
                for (int i = 0; i < 7; i++)
                {
                    Vector2 allowed = Collision.TileCollision(position,step,player.width,player.height);
                    position += allowed;
                    if (Math.Abs(allowed.X - step.X) < 0.1f) continue;
                    wallSide = side;
                    wallX = position.X + player.width * 0.5f;
                    wallY = player.Center.Y;
                    break;
                }
            }
            if (wallSide > 0) desired.X = Math.Min(desired.X,Math.Max(nearLeft,wallX - 120f));
            if (wallSide < 0) desired.X = Math.Max(desired.X,Math.Min(nearRight,wallX + 120f));
            return desired;
        }

        internal float Exposure(Vector2 center, float feet)
        {
            float outside = Math.Max(0f,Math.Max(left - center.X,center.X - right));
            if (!HasPlatforms) return outside * 0.09f;
            return outside * 0.22f + Math.Max(0f,feet - bottom - 8f) * 0.11f;
        }
    }
}
