using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.FishDropRules;
using Terraria.ID;
using Terraria.IO;
using Terraria.UI;

namespace TerrariaAssist
{
    public static class ChestRangeTests
    {
        public static string[] Run()
        {
            var results = new List<string>();
            Action<bool, string> check = (ok, name) => {
                if (!ok) throw new Exception("FAIL " + name);
                results.Add("PASS " + name);
            };
            var oldPlayer = Main.LocalPlayer;
            var oldTiles = Main.tile;
            var oldChests = Main.chest;
            int oldWidth = Main.maxTilesX, oldHeight = Main.maxTilesY, oldMode = Main.netMode;
            bool oldDedicated = Main.dedServ, oldEnabled = Runtime.ExtendedChestRangeEnabled;
            bool oldCraft = Player.Settings.CraftFromNearbyChests;
            bool oldAnglerUnload = Runtime.AnglerUnloadEnabled;
            var oldStackMode = Player.Settings.StackToChestsPreferredMode;
            string oldConfig = Runtime.ConfigOverride;
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var collect = typeof(Recipe).GetMethod("CollectItemsToCraftWithFrom", flags);
            var recipeChests = (List<Chest>)typeof(Recipe).GetField("_recipeChests", flags).GetValue(null);
            var ownedItems = (Dictionary<int, int>)typeof(Recipe).GetField("_ownedItems", flags).GetValue(null);
            var oldRecipeChests = new List<Chest>(recipeChests);
            var oldOwnedItems = new Dictionary<int, int>(ownedItems);
            var sortLayers = typeof(ItemSorting).GetField("_layerIndexForItemType", flags);
            var sortCount = typeof(ItemSorting).GetField("_layerCount", flags);
            var oldLayers = sortLayers.GetValue(null);
            int oldLayerCount = ItemSorting.LayerCount;
            var player = new Player { whoAmI = Main.myPlayer, active = true, chest = -1, position = new Vector2(320, 320) };
            try
            {
                Main.player[Main.myPlayer] = player;
                Main.netMode = 0;
                Main.dedServ = true;
                // Supply category data before the headless fixture creates quick-stack destinations.
                if (oldLayers == null)
                {
                    var layers = new int[ItemID.Count];
                    layers[ItemID.Wood] = 1;
                    layers[ItemID.DirtBlock] = 2;
                    sortLayers.SetValue(null, layers);
                    sortCount.SetValue(null, 3);
                }
                Main.maxTilesX = Main.maxTilesY = 150;
                Main.tile = new Tile[150, 150];
                for (int x = 0; x < 150; x++)
                    for (int y = 0; y < 150; y++)
                        Main.tile[x, y] = new Tile();
                Main.chest = new Chest[8000];
                var near = PutChest(0, 39, 19, ItemID.StoneBlock);
                var edge = PutChest(1, 119, 19, ItemID.Wood);
                var outside = PutChest(2, 120, 19, ItemID.DirtBlock);
                var diagonal = PutChest(3, 99, 99, ItemID.SandBlock);
                var locked = PutChest(4, 89, 19, ItemID.MudBlock);
                Main.tile[locked.x, locked.y].frameX = 72;
                Player.Settings.CraftFromNearbyChests = true;
                Runtime.ExtendedChestRangeEnabled = true;
                collect.Invoke(null, new object[] { player });
                check(recipeChests.Contains(near) && recipeChests.Contains(edge) && ownedItems[ItemID.Wood] == 1,
                    "vanilla recipe collection finds materials at exactly 100 tiles");
                check(!recipeChests.Contains(outside) && !recipeChests.Contains(diagonal) && !recipeChests.Contains(locked),
                    "recipe collection excludes locked chests, 101 tiles and diagonal distances beyond the radius");
                var consume = typeof(CraftingRequests).GetMethod("Consume", flags);
                int missing = (int)consume.Invoke(null, new object[] { new Recipe.RequiredItemEntry(ItemID.Wood), recipeChests, null, true });
                check(missing == 0 && edge.item[0].IsAir && player.inventory[10].IsAir,
                    "native crafting consumption deducts material directly from the 100-tile chest");
                edge.item[0].SetDefaults(ItemID.Wood);

                Player.Settings.CraftFromNearbyChests = false;
                collect.Invoke(null, new object[] { player });
                check(recipeChests.Count == 0, "vanilla crafting from nearby chests switch still controls collection");
                Player.Settings.CraftFromNearbyChests = true;
                foreach (bool enabled in new[] { false, true })
                {
                    Runtime.ExtendedChestRangeEnabled = enabled;
                    collect.Invoke(null, new object[] { player });
                    check(recipeChests.Contains(near) && recipeChests.Contains(edge) == enabled,
                        "crafting uses correct chest radius with expansion " + enabled);
                    foreach (var mode in new[] { Player.Settings.StackToNearbyChestsMode.QuickStackToNearbyChests,
                        Player.Settings.StackToNearbyChestsMode.SmartStackToNearbyChests })
                    {
                        Player.Settings.StackToChestsPreferredMode = mode;
                        edge.item[0].stack = 1;
                        near.item[0].stack = 1;
                        player.inventory[10].SetDefaults(ItemID.Wood);
                        player.inventory[10].stack = 3;
                        player.inventory[11].SetDefaults(ItemID.DirtBlock);
                        player.inventory[12].SetDefaults(ItemID.StoneBlock);
                        player.inventory[13].SetDefaults(ItemID.IronOre);
                        player.inventory[13].favorited = true;
                        player.QuickStackAllChests();
                        check(edge.item[0].stack == (enabled ? 4 : 1) &&
                            (enabled ? player.inventory[10].IsAir : player.inventory[10].stack == 3) &&
                            outside.item[0].stack == 1 && near.item[0].stack == 2 &&
                            player.inventory[13].favorited && player.inventory[13].type == ItemID.IronOre,
                            "inventory " + mode + " respects the selected radius and preserves favorited items");
                    }
                }
                Main.netMode = 1;
                collect.Invoke(null, new object[] { player });
                check(recipeChests.Contains(near) && !recipeChests.Contains(edge), "multiplayer crafting lookup retains the vanilla radius");
                Main.netMode = 2;
                check(Runtime.NearbyChestRange() == 0f, "dedicated server retains the vanilla radius");

                string fixture = Path.Combine(AssistTests.FixturePath("fixtures"), "terraria-assist-chest-range-" + Guid.NewGuid().ToString("N"), "assist-settings.ini");
                Runtime.ConfigOverride = fixture;
                Runtime.ExtendedChestRangeEnabled = false;
                Runtime.AnglerUnloadEnabled = false;
                Runtime.Save();
                Runtime.ExtendedChestRangeEnabled = true;
                Runtime.AnglerUnloadEnabled = true;
                Runtime.Load();
                check(!Runtime.ExtendedChestRangeEnabled, "100-tile chest switch persists in settings");
                check(!Runtime.AnglerUnloadEnabled, "angler unload switch persists in settings");
                CheckAnglerUnload(player, check);
            }
            finally
            {
                Main.player[Main.myPlayer] = oldPlayer;
                Main.tile = oldTiles;
                Main.chest = oldChests;
                Main.maxTilesX = oldWidth;
                Main.maxTilesY = oldHeight;
                Main.netMode = oldMode;
                Main.dedServ = oldDedicated;
                Player.Settings.CraftFromNearbyChests = oldCraft;
                Player.Settings.StackToChestsPreferredMode = oldStackMode;
                Runtime.ExtendedChestRangeEnabled = oldEnabled;
                Runtime.AnglerUnloadEnabled = oldAnglerUnload;
                Runtime.ConfigOverride = oldConfig;
                sortLayers.SetValue(null, oldLayers);
                sortCount.SetValue(null, oldLayerCount);
                recipeChests.Clear();
                recipeChests.AddRange(oldRecipeChests);
                ownedItems.Clear();
                foreach (var item in oldOwnedItems) ownedItems.Add(item.Key, item.Value);
            }
            return results.ToArray();
        }

        private static void CheckAnglerUnload(Player player, Action<bool, string> check)
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var runtime = typeof(Runtime);
            var phase = runtime.GetField("anglerStep", flags);
            var wait = runtime.GetField("anglerWait", flags);
            var update = runtime.GetMethod("UpdateAnglerLoop", flags);
            var oldWorld = Main.ActiveWorldFileData;
            var oldDrops = Main.FishDropsDB;
            var oldProjectiles = Main.projectile;
            var oldMouseItem = Main.mouseItem;
            int oldSpawnX = Main.spawnTileX, oldSpawnY = Main.spawnTileY, oldQuest = Main.anglerQuest;
            bool oldFinished = Main.anglerQuestFinished, oldInventory = Main.playerInventory, oldMenu = Main.gameMenu;
            bool oldFishing = Runtime.FishingEnabled, oldUnlimited = Runtime.UnlimitedAnglerQuestsEnabled;
            bool oldStone = Main.tileSolid[TileID.Stone];
            bool oldBed = Main.tileSolid[TileID.Beds], oldWall = Main.wallHouse[WallID.Wood];
            var roomHeight = typeof(WorldGen).GetField("lastMaxTilesY", flags);
            int oldRoomHeight = (int)roomHeight.GetValue(null);
            double oldSurface = Main.worldSurface;
            const int fish = 2461;
            try
            {
                Main.netMode = 0;
                Main.anglerQuestFinished = Main.playerInventory = Main.gameMenu = false;
                Main.mouseItem = new Item();
                Main.ActiveWorldFileData = new WorldFileData();
                Main.FishDropsDB = new FishDropRuleList();
                new GameContentFishDropPopulator(Main.FishDropsDB).Populate();
                Main.projectile = new Projectile[1000];
                for (int i = 0; i < Main.projectile.Length; i++) Main.projectile[i] = new Projectile();
                Main.spawnTileX = 25;
                Main.spawnTileY = 25;
                Main.worldSurface = 65;
                Main.anglerQuest = Array.IndexOf(Main.anglerQuestItemNetIDs, fish);
                Main.tileSolid[TileID.Stone] = true;
                for (int x = 20; x < 31; x++)
                {
                    Main.tile[x,25].type = TileID.Stone;
                    Main.tile[x,25].active(true);
                }
                for (int x = 93; x < 105; x++)
                {
                    Main.tile[x,40].type = TileID.Stone;
                    Main.tile[x,40].active(true);
                }
                for (int x = 105; x < 130; x++)
                for (int y = 40; y < 46; y++) Main.tile[x,y].liquid = 255;

                var chest = PutChest(5, 27, 23, ItemID.Wood);
                chest.item[1].SetDefaults(ItemID.MasterBait);
                chest.item[2].SetDefaults(ItemID.Fishotron);
                for (int i = 0; i < 50; i++) player.inventory[i].SetDefaults(ItemID.DirtBlock);
                player.inventory[0].SetDefaults(ItemID.GoldenFishingRod);
                player.inventory[10].SetDefaults(ItemID.Wood);
                player.inventory[10].stack = 17;
                player.inventory[11].SetDefaults(ItemID.MasterBait);
                player.inventory[12].SetDefaults(ItemID.Fishotron);
                player.inventory[13].SetDefaults(ItemID.Wood);
                player.inventory[13].favorited = true;
                typeof(Player).GetProperty("talkNPC").SetValue(player,-1,null);
                Runtime.FishingEnabled = Runtime.UnlimitedAnglerQuestsEnabled = Runtime.AnglerUnloadEnabled = true;
                var spot = new AnglerPonds.Spot {
                    Foot = new Vector2(98 * 16 + 8, 40 * 16), Aim = new Vector2(105 * 16 + 8, 40 * 16 + 10)
                };
                player.Bottom = spot.Foot;
                for (int scenario = 0; scenario < 3; scenario++)
                {
                    Main.playerInventory = false;
                    player.Bottom = spot.Foot;
                    if (scenario != 0) player.inventory[10].SetDefaults(ItemID.DirtBlock);
                    Runtime.AnglerUnloadEnabled = scenario < 2;
                    phase.SetValue(null, Enum.Parse(phase.FieldType,"StartFishing"));
                    wait.SetValue(null,0);
                    runtime.GetField("anglerPlayer",flags).SetValue(null,player);
                    runtime.GetField("anglerWorld",flags).SetValue(null,Main.ActiveWorldFileData);
                    runtime.GetField("anglerHeldRod",flags).SetValue(null,player.HeldItem.type);
                    runtime.GetField("anglerFish",flags).SetValue(null,fish);
                    runtime.GetField("anglerSpot",flags).SetValue(null,spot);
                    runtime.GetField("ponds",flags).SetValue(null,new AnglerPonds(player.Center));
                    update.Invoke(null,null);
                    if (scenario == 2)
                    {
                        check(phase.GetValue(null).ToString() == "Idle" && player.Bottom == spot.Foot && !Main.playerInventory,
                            "full angler inventory stops in place when return-to-spawn stacking is disabled");
                        continue;
                    }
                    check(phase.GetValue(null).ToString() == "UnloadAtSpawn" &&
                        player.Bottom == new Vector2(25 * 16 + 8, 25 * 16) && !Main.playerInventory,
                        "full angler inventory teleports to the world spawn before opening inventory");
                    for (int frame = 0; frame <= 20; frame++) update.Invoke(null,null);
                    if (scenario == 1)
                    {
                        check(phase.GetValue(null).ToString() == "Idle" && Main.playerInventory &&
                            !Runtime.HasRoom(player) && chest.item[0].stack == 18,
                            "no matching storage leaves the inventory open at spawn and stops without another trip");
                        continue;
                    }
                    check(phase.GetValue(null).ToString() == "ResumeAfterUnload" && Main.playerInventory &&
                        player.inventory[10].IsAir && chest.item[0].stack == 18 && player.inventory[13].favorited,
                        "native quick stack moves matching catches or materials, opens a slot and leaves favorite items alone");
                    check(player.inventory[11].type == ItemID.MasterBait && chest.item[1].stack == 1 &&
                        player.inventory[12].type == ItemID.Fishotron && chest.item[2].stack == 1 &&
                        !player.inventory[11].favorited && !player.inventory[12].favorited,
                        "automatic quick stack keeps fishing bait and quest fish without changing favorite flags");
                    for (int frame = 0; frame <= 35; frame++) update.Invoke(null,null);
                    check(phase.GetValue(null).ToString() == "StartFishing" && !Main.playerInventory &&
                        Vector2.DistanceSquared(player.Bottom,spot.Foot) <= 4,
                        "successful stack closes its inventory and returns to the same valid pond and quest");
                }

                roomHeight.SetValue(null, Main.maxTilesY);
                Main.tileSolid[TileID.Beds] = false;
                Main.wallHouse[WallID.Wood] = true;
                for (int x = 40; x <= 52; x++)
                for (int y = 26; y <= 36; y++)
                {
                    Tile tile = Main.tile[x,y];
                    tile.wall = WallID.Wood;
                    if (x == 40 || x == 52 || y == 26 || y == 36)
                    {
                        tile.type = TileID.Stone;
                        tile.active(true);
                    }
                }
                Main.tile[46,35].type = TileID.Beds;
                Main.tile[46,35].active(true);
                player.ChangeSpawn(46,36);
                var resolveSpawn = runtime.GetMethod("TryAnglerUnloadDestination", flags);
                object[] args = { player, Vector2.Zero };
                check((bool)resolveSpawn.Invoke(null,args) &&
                    (Vector2)args[1] + new Vector2(player.width / 2, player.height) == new Vector2(46 * 16 + 8,36 * 16),
                    "angler unload honors a valid bed spawn before the world spawn");
            }
            finally
            {
                Main.ActiveWorldFileData = oldWorld;
                Main.FishDropsDB = oldDrops;
                Main.projectile = oldProjectiles;
                Main.mouseItem = oldMouseItem;
                Main.spawnTileX = oldSpawnX; Main.spawnTileY = oldSpawnY;
                Main.anglerQuest = oldQuest; Main.anglerQuestFinished = oldFinished;
                Main.playerInventory = oldInventory; Main.gameMenu = oldMenu;
                Main.worldSurface = oldSurface;
                Main.tileSolid[TileID.Stone] = oldStone;
                Main.tileSolid[TileID.Beds] = oldBed; Main.wallHouse[WallID.Wood] = oldWall;
                roomHeight.SetValue(null,oldRoomHeight);
                Runtime.FishingEnabled = oldFishing;
                Runtime.UnlimitedAnglerQuestsEnabled = oldUnlimited;
                Runtime.FishingActive = false;
                phase.SetValue(null,Enum.Parse(phase.FieldType,"Idle"));
                runtime.GetField("anglerPlayer",flags).SetValue(null,null);
                runtime.GetField("anglerWorld",flags).SetValue(null,null);
                runtime.GetField("ponds",flags).SetValue(null,null);
            }
        }

        private static Chest PutChest(int index, int x, int y, int item)
        {
            var constructor = typeof(Chest).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(int), typeof(int), typeof(int), typeof(bool), typeof(int) }, null);
            var chest = (Chest)constructor.Invoke(new object[] { index, x, y, false, 40 });
            chest.FillWithEmptyInstances();
            chest.item[0].SetDefaults(item);
            Main.tile[x, y].type = TileID.Containers;
            Main.tile[x, y].active(true);
            Main.chest[index] = chest;
            return chest;
        }
    }
}
