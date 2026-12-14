using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.FishDropRules;

namespace TerrariaAssist
{
    internal sealed class AnglerPonds
    {
        internal struct Spot
        {
            public Vector2 Foot;
            public Vector2 Aim;
        }

        private readonly SceneMetrics metrics = new SceneMetrics();
        private readonly Player previewPlayer = new Player();
        private readonly FishingContext context = new FishingContext();
        private readonly List<Rectangle> rejectedSurfaces = new List<Rectangle>();
        private int x, y, left, right, bottom;
        private readonly Rectangle localArea;
        private bool searchingLocally;
        private int searchFish, searchHeights;
        private bool coastOnly;
        private static readonly int[] elevations = { 0, -1, 1, -2, 2, -3, 3, -4, -5, -6 };
        private static readonly FieldInfo fishDropRules = typeof(FishDropRuleList).GetField("_rules",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Lazy<QuestGeography> geography = new Lazy<QuestGeography>(
            () => new QuestGeography(new FishDropRuleList()));

        internal AnglerPonds(Vector2 origin)
        {
            int tx=(int)(origin.X/16f), ty=(int)(origin.Y/16f);
            int startX=Math.Max(12,tx-240), startY=Math.Max(12,ty-100);
            localArea=new Rectangle(startX,startY,Math.Max(0,Math.Min(Main.maxTilesX-12,tx+241)-startX),
                Math.Max(0,Math.Min(Main.maxTilesY-41,ty+101)-startY));
        }

        private sealed class QuestGeography : GameContentFishDropPopulator
        {
            private readonly List<FishDropRule> rules;
            private readonly HashSet<AFishingCondition> heightConditions;

            internal QuestGeography(FishDropRuleList list) : base(list)
            {
                Populate();
                rules=(List<FishDropRule>)fishDropRules.GetValue(list);
                heightConditions=new HashSet<AFishingCondition> { Height0, Height1, Height1And2, HeightAbove1,
                    HeightAboveAnd1, HeightUnder2, HeightAbove2, Height2, Height3 };
            }

            internal int AllowedHeights(int fish, out bool coast)
            {
                int heights=0;
                coast=!Main.remixWorld;
                var probe=new FishingContext { Fisher=new FishingAttempt { questFish=fish } };
                foreach(var rule in rules)
                {
                    if(Array.IndexOf(rule.PossibleItems,fish)<0 ||
                        (!Main.remixWorld && Array.Exists(rule.Conditions,c=>c is FishingConditions.QuestFishConditionRemix)))continue;
                    bool ocean=Array.IndexOf(rule.Conditions,Ocean)>=0;
                    coast &= ocean;
                    for(int height=0;height<=4;height++)
                    {
                        if(ocean && !Main.remixWorld && height>1)continue;
                        probe.Fisher.heightLevel=height;
                        if(Array.Exists(rule.Conditions,c=>heightConditions.Contains(c) && !c.Matches(probe)))continue;
                        heights|=1<<height;
                    }
                }
                if(heights!=0)return heights;
                // Exact rules at the bank remain authoritative if a quest has no planned range.
                coast=false;
                return 31;
            }
        }

        private static Rectangle WorldSearchArea()
        {
            return new Rectangle(12,12,Math.Max(0,Main.maxTilesX-24),Math.Max(0,Main.maxTilesY-53));
        }

        private void SetSearchArea(Rectangle area)
        {
            left=x=area.Left;
            right=area.Right;
            y=area.Top;
            bottom=area.Bottom;
        }

        internal static string Location(Vector2 aim)
        {
            int x=(int)(aim.X/16f), y=(int)(aim.Y/16f);
            string layer=y<Main.worldSurface*0.5?"天空":y<Main.worldSurface?"地表":y<Main.rockLayer?"地下":y<Main.maxTilesY-300?"洞穴":"深层";
            return layer+"（"+x+"，"+y+"）";
        }

        private static bool FishingLiquid(int x, int y, int kind)
        {
            Tile tile = Main.tile[x, y];
            return tile != null && tile.liquid > 0 && tile.liquidType() == kind && !WorldGen.SolidTile(x, y);
        }

        private static void PondWidth(int x, int y, int liquid, out int left, out int right)
        {
            left = right = x;
            while (left > 10 && FishingLiquid(left - 1, y, liquid)) left--;
            while (right < Main.maxTilesX - 11 && FishingLiquid(right + 1, y, liquid)) right++;
        }

        private static int PondSize(int x, int y, int liquid)
        {
            int left,right;
            PondWidth(x,y,liquid,out left,out right);
            int size = 0;
            for (int col = left; col <= right && size <= 1000; col++)
                for (int row = y; row < Main.maxTilesY - 10 && FishingLiquid(col, row, liquid) && size <= 1000; row++)
                    size++;
            return liquid == 2 ? size * 3 / 2 : size;
        }

        private static int FishingHeight(int y)
        {
            if (y < Main.worldSurface * 0.5) return 0;
            if (y < Main.worldSurface) return 1;
            if (y < Main.rockLayer) return Main.remixWorld ? 3 : 2;
            return y < Main.maxTilesY - 300 ? (Main.remixWorld ? 2 : 3) : 4;
        }

        private bool AdvanceToSearchRow()
        {
            while(true)
            {
                while(y<bottom && left<right)
                {
                    int height=FishingHeight(y);
                    if((searchHeights & (1<<height))!=0 ||
                        (Main.remixWorld && height==2 && (searchHeights & (1<<1))!=0))return true;
                    y++;
                }
                if(!searchingLocally)return false;
                searchingLocally=false;
                SetSearchArea(WorldSearchArea());
            }
        }

        private bool CanCatchAt(Player player, int fish, int x, int y, int size, int liquid, Vector2 center)
        {
            if (player == null)
            {
                metrics.Scan(new SceneMetricsScanSettings { BiomeScanCenterPositionInWorld = center });
                previewPlayer.ZoneDungeon = metrics.ZoneDungeon;
                previewPlayer.ZoneBeach = metrics.ZoneBeach;
                previewPlayer.ZoneHallow = metrics.ZoneHallow;
                previewPlayer.ZoneGlowshroom = metrics.ZoneGlowshroom;
                previewPlayer.ZoneDesert = metrics.ZoneDesert;
                previewPlayer.ZoneSnow = metrics.ZoneSnow;
                previewPlayer.ZoneCorrupt = metrics.ZoneCorrupt;
                previewPlayer.ZoneCrimson = metrics.ZoneCrimson;
                previewPlayer.ZoneJungle = metrics.ZoneJungle;
                player = previewPlayer;
            }
            context.Player = player;
            context.Fisher = new FishingAttempt { X = x, Y = y, heightLevel = FishingHeight(y), questFish = fish, waterTilesCount = size, inHoney = liquid == 2, uncommon = true };
            context.RolledDesert = player.ZoneDesert && !(player.ZoneDungeon && NPC.downedBoss3);
            int height = context.Fisher.heightLevel;
            if (CanReachQuestDropInBiome(fish, player)) return true;
            if (Main.remixWorld && height == 2)
            {
                context.Fisher.heightLevel = 1;
                return CanReachQuestDropInBiome(fish, player);
            }
            return false;
        }

        private bool CanReachQuestDropInBiome(int fish, Player player)
        {
            bool pureRemixSky = Main.remixWorld && context.Fisher.heightLevel == 0;
            bool corrupt = !pureRemixSky && player.ZoneCorrupt;
            bool crimson = !pureRemixSky && player.ZoneCrimson;
            bool remixOcean = Main.remixWorld && context.Fisher.heightLevel == 1 && context.Fisher.Y >= Main.rockLayer;
            bool optionalJungle = player.ZoneJungle && Main.notTheBeesWorld && !Main.remixWorld;
            var rules = (List<FishDropRule>)fishDropRules.GetValue(Main.FishDropsDB);
            for (int evil = 0; evil < (corrupt && crimson ? 2 : 1); evil++)
            for (int jungle = 0; jungle < (optionalJungle ? 2 : 1); jungle++)
            for (int snow = 0; snow < (player.ZoneSnow && player.ZoneJungle ? 2 : 1); snow++)
            for (int desert = 0; desert < (context.RolledDesert ? 2 : 1); desert++)
            for (int ocean = 0; ocean < (remixOcean ? 2 : 1); ocean++)
            {
                context.RolledCorruption = corrupt && evil == 0;
                context.RolledCrimson = crimson && (!corrupt || evil == 1);
                context.RolledJungle = player.ZoneJungle && jungle == 0;
                context.RolledSnow = player.ZoneSnow && snow == 0;
                context.RolledInfectedDesert = desert == 1;
                context.RolledRemixOcean = ocean == 1;
                if (QuestRuleReachable(rules, context, fish)) return true;
            }
            return false;
        }

        internal static bool QuestRuleReachable(List<FishDropRule> rules, FishingContext context, int fish)
        {
            // The native roll stops at the first successful rule. An earlier guaranteed
            // uncommon catch can therefore block a quest fish in a mixed biome.
            foreach (var rule in rules)
            {
                if (rule.ChanceNumerator <= 0 || !rule.MeetsConditions(context,false) || !rule.Rarity.Matches(context)) continue;
                if (Array.IndexOf(rule.PossibleItems,fish)>=0) return true;
                if (rule.ChanceNumerator>=rule.ChanceDenominator) return false;
            }
            return false;
        }

        internal static bool Landing(Player player, Vector2 foot, out Vector2 destination)
        {
            string reason;
            if (!Runtime.MapDestination(player, foot, Vector2.Zero, 16, out destination, out reason)) return false;
            Vector2 under = destination + new Vector2(0, player.height);
            return Collision.SolidCollision(under, player.width, 3, true) &&
                !Collision.WetCollision(destination, player.width, player.height) &&
                !Collision.LavaCollision(under, player.width, 4);
        }

        private bool TryPond(Player player, int fish, int x, int y, int liquid, out Spot spot)
        {
            spot = default(Spot);
            int size = PondSize(x, y, liquid);
            if (size < 75) return false;
            var aim = new Vector2(x * 16 + 8, y * 16 + 10);
            Rectangle water = SurfaceBounds(x, y, liquid);
            FishingCast cast = null;
            var checkedBanks = new HashSet<Vector2>();
            // Test dry banks close enough that ordinary rod velocity can reach the pool.
            for (int distance = 3; distance <= 9; distance++)
            foreach (int h in elevations)
            for (int side = 1; side >= -1; side -= 2)
            {
                var foot = new Vector2(aim.X + distance * side * 16, (y + h) * 16);
                Vector2 destination;
                if (!Landing(player, foot, out destination) || !checkedBanks.Add(destination)) continue;
                var center = destination + player.Size * 0.5f;
                if (!CanCatchAt(null, fish, x, y, size, liquid, center)) continue;
                if (cast == null) cast = new FishingCast(player);
                Vector2 castAim, entry;
                if (!PlanTaskCast(cast, FishingCast.Origin(player) + (destination - player.position), aim, water, liquid,
                    out castAim, out entry)) continue;
                spot = new Spot { Foot = foot, Aim = aim };
                return true;
            }
            return false;
        }

        internal bool IsUsable(Player player, int fish, Spot spot)
        {
            int tx = (int)spot.Aim.X / 16, ty = (int)spot.Aim.Y / 16;
            int liquid = fish == Terraria.ID.ItemID.BumblebeeTuna ? 2 : 0;
            if (!WorldGen.InWorld(tx, ty, 10) || !FishingLiquid(tx, ty, liquid) || FishingLiquid(tx, ty - 1, liquid)) return false;
            Vector2 destination;
            if (!Landing(player, spot.Foot, out destination)) return false;
            Vector2 center = destination + player.Size * 0.5f;
            int size = PondSize(tx, ty, liquid);
            if (size < 75 || !CanCatchAt(null, fish, tx, ty, size, liquid, center)) return false;
            Vector2 aim, entry;
            return PlanTaskCast(new FishingCast(player), FishingCast.Origin(player) + (destination - player.position),
                spot.Aim, SurfaceBounds(tx, ty, liquid), liquid, out aim, out entry);
        }

        private static bool PlanTaskCast(FishingCast cast, Vector2 origin, Vector2 sample, Rectangle water, int liquid,
            out Vector2 aim, out Vector2 entry)
        {
            // A platform can put the player past the scan's shoreline sample. Cast
            // toward the side with more usable water, even when the sample is behind them.
            float left = origin.X - water.Left;
            float right = water.Right - origin.X;
            if (right > left) sample.X = Math.Max(sample.X, origin.X + 32f);
            if (left > right) sample.X = Math.Min(sample.X, origin.X - 32f);
            sample.X = MathHelper.Clamp(sample.X, water.Left + 2, water.Right - 2);
            return cast.TryAim(origin, sample, water, liquid, out aim, out entry);
        }

        private static Rectangle SurfaceBounds(int x, int row, int liquid)
        {
            int left, right;
            PondWidth(x, row, liquid, out left, out right);
            // A bobber can touch water before its center crosses the surface tile.
            return new Rectangle(left * 16, (row - 1) * 16, (right - left + 1) * 16, 32);
        }

        internal static bool TryRecastAt(Player player, Vector2 target, int liquid, out Vector2 aim)
        {
            aim = default(Vector2);
            int x = (int)(target.X / 16f), row = (int)(target.Y / 16f);
            if (liquid == 3 || !WorldGen.InWorld(x, row, 2)) return false;
            if (!FishingLiquid(x, row, liquid)) row++;
            if (!FishingLiquid(x, row, liquid)) return false;
            while (row > 2 && FishingLiquid(x, row - 1, liquid)) row--;
            Vector2 entry;
            return new FishingCast(player).TryAim(FishingCast.Origin(player), target, SurfaceBounds(x, row, liquid),
                liquid, out aim, out entry);
        }

        internal bool TryCastAt(Player player, int fish, Spot spot, Vector2 origin, out Vector2 aim)
        {
            aim = default(Vector2);
            int liquid = fish == Terraria.ID.ItemID.BumblebeeTuna ? 2 : 0;
            int x = (int)(spot.Aim.X / 16f), y = (int)(spot.Aim.Y / 16f);
            if (!WorldGen.InWorld(x, y, 10) || !FishingLiquid(x, y, liquid)) return false;
            Vector2 entry;
            return PlanTaskCast(new FishingCast(player), origin, spot.Aim, SurfaceBounds(x, y, liquid),
                liquid, out aim, out entry) &&
                HasCatchableBobber(player, fish, entry);
        }

        internal bool HasCatchableBobber(Player player,int fish,Vector2 bobberCenter)
        {
            int tx=(int)(bobberCenter.X/16f), ty=(int)(bobberCenter.Y/16f);
            int liquid=fish==Terraria.ID.ItemID.BumblebeeTuna?2:0;
            for (int yOffset=0;yOffset<=1;yOffset++)
            {
                int row=ty+yOffset;
                if (!WorldGen.InWorld(tx,row,10) || !FishingLiquid(tx,row,liquid)) continue;
                int size=PondSize(tx,row,liquid);
                if (size>=75 && CanCatchAt(player,fish,tx,row,size,liquid,player.Center)) return true;
            }
            return false;
        }

        internal void RejectPond(int fish, Spot spot)
        {
            int tx=(int)(spot.Aim.X/16f), ty=(int)(spot.Aim.Y/16f);
            int liquid=fish==Terraria.ID.ItemID.BumblebeeTuna?2:0;
            if (!WorldGen.InWorld(tx,ty,10)) return;
            int left,right;
            PondWidth(tx,ty,liquid,out left,out right);
            rejectedSurfaces.Add(new Rectangle(left,ty-3,right-left+1,7));
        }

        internal bool IsRejectedPond(Vector2 aim)
        {
            return IsRejectedPond((int)(aim.X/16f),(int)(aim.Y/16f));
        }

        private bool IsRejectedPond(int tx,int ty)
        {
            foreach (var surface in rejectedSurfaces)
                if (surface.Contains(tx,ty)) return true;
            return false;
        }

        internal static void ReadSaved(string path, Dictionary<int, Spot> spots)
        {
            if (path == null || !File.Exists(path)) return;
            try
            {
                foreach (string line in File.ReadLines(path))
                {
                    string[] parts = line.Split(',');
                    if (parts.Length != 5) continue;
                    int fish, fx, fy, ax, ay;
                    if (!int.TryParse(parts[0], out fish) || !int.TryParse(parts[1], out fx) ||
                        !int.TryParse(parts[2], out fy) || !int.TryParse(parts[3], out ax) ||
                        !int.TryParse(parts[4], out ay)) continue;
                    if (Array.IndexOf(Main.anglerQuestItemNetIDs,fish) < 0) continue;
                    spots[fish] = new Spot { Foot = new Vector2(fx,fy), Aim = new Vector2(ax,ay) };
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static void Save(string path, Dictionary<int, Spot> spots)
        {
            if (path == null) return;
            try
            {
                var lines = new List<string>();
                foreach (var entry in spots)
                {
                    var spot = entry.Value;
                    lines.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4}", entry.Key,
                        (int)spot.Foot.X,(int)spot.Foot.Y,(int)spot.Aim.X,(int)spot.Aim.Y));
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + ".tmp";
                File.WriteAllLines(temporary,lines);
                if (File.Exists(path)) File.Replace(temporary,path,null);
                else File.Move(temporary,path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal bool Find(Player player, int fish, out Spot spot, out bool exhausted)
        {
            if(fish!=searchFish)
            {
                searchFish=fish;
                searchHeights=geography.Value.AllowedHeights(fish,out coastOnly);
                searchingLocally=localArea.Width>0 && localArea.Height>0;
                SetSearchArea(searchingLocally?localArea:WorldSearchArea());
            }
            int pondChecks = 0;
            int liquid = fish == Terraria.ID.ItemID.BumblebeeTuna ? 2 : 0;
            for (int n = 0; n < 12000 && pondChecks < 3; n++)
            {
                if (x==left && !AdvanceToSearchRow())break;
                if (coastOnly && x>=380 && x<=Main.maxTilesX-380)
                {
                    x=Main.maxTilesX-379;
                    if(x>=right){x=left;y++;continue;}
                }
                int tx = x, ty = y;
                if (++x >= right) { x = left; y++; }
                if (!searchingLocally && localArea.Contains(tx,ty)) continue;
                // Sample water surfaces every four columns. Each expensive pond check is bounded.
                if (tx % 4 != 0 || !FishingLiquid(tx, ty, liquid) || FishingLiquid(tx, ty - 1, liquid) || IsRejectedPond(tx,ty)) continue;
                pondChecks++;
                if (TryPond(player, fish, tx, ty, liquid, out spot))
                {
                    exhausted = false;
                    return true;
                }
            }
            exhausted = !searchingLocally && (y>=bottom || left>=right);
            spot = default(Spot);
            return false;
        }
    }
}
