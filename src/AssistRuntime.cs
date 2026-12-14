using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool RecoveryEnabled = true, FishingEnabled = true, ReforgeEnabled = true, VeinEnabled = true;
        public static bool DeathProtectionEnabled = true;
        public static bool StopFishingOnHurt = true, StopFishingWhenFull = true;
        public static int VeinLimit = 64, ReforgeTarget = 0, BudgetGold = 100;
        public static bool FishingActive, ReforgeActive;
        public static string Status = "就绪";
        public static long ReforgeSpent;
        public static int ReforgeCount;
        private static bool initialized, panelOpen, pressed, lastMouseDown, veinBusy, aimChanged;
        private static int tab, ticks, fishNext, fishLife, fishRod, reforgeNext, oldMouseX, oldMouseY, veinType, veinPower, veinCount;
        private static Vector2 fishingAim, fishingOrigin;
        private static int? recastLiquid;
        private static readonly Dictionary<int,List<int>> targetCache=new Dictionary<int,List<int>>();
        private static readonly List<int> noTargets=new List<int>();
        private static bool wasInMenu;
        private static int targetNameType=-1;
        private static string targetNameCulture, targetNameCached;
        private static Item reforgeReference;
        private static Item autoReforgeItem;
        private static int autoReforgeTarget, autoReforgeBudget;
        private static HashSet<int> sessionTargets = new HashSet<int>();
        private static bool fishRequiresCast, limitEditing, limitError;
        private static string limitText = "64";
        private static readonly Queue<Point> veinQueue = new Queue<Point>();
        private static readonly HashSet<long> veinSeen = new HashSet<long>();
        private const int BossSettingsTab=11;
        private static readonly string[] tabNames={"方块恢复","自动钓鱼","自动重铸","连锁挖矿","生命与死亡","地图工具","拾取与收纳","商店与木头","泥石连锁","建筑工具","NPC 标记","自动打 Boss"};
        private static int veinLastDamage;
        private static readonly MethodInfo ReforgeMethod = typeof(Main).GetMethod("ReforgeItemInReforgeSlot", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo ReforgeCooldown = typeof(Main).GetField("reforgeCooldown", BindingFlags.NonPublic | BindingFlags.Static);
        public static string ConfigOverride;
        internal static string ProfileConfigFile=null;
        private static string ConfigPath { get { return ConfigOverride ?? ProfileConfigFile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TerrariaBlockRecovery", "assist-settings.ini"); } }

        public static void Initialize()
        {
            if (initialized) return;
            initialized = true;
            Load();
            IngameOptions.leftScale = new float[12];
            Main.OnPostFullscreenMapDraw += DrawRescueNpcMarkers;
            Main.OnPostFullscreenMapDraw += DrawMapTeleport;
        }
        public static int RecoveryLifetime() { return RecoveryEnabled ? 240 : 60; }
        public static bool IsRecoveryEnabled() { return RecoveryEnabled; }
        public static void Load()
        {
            if (!File.Exists(ConfigPath)) return;
            try
            {
                foreach (string line in File.ReadAllLines(ConfigPath))
                {
                    string[] part = line.Split('=');
                    if (part.Length != 2) continue;
                    int value;
                    if (!int.TryParse(part[1], out value)) continue;
                    switch (part[0])
                    {
                        case "Recovery": RecoveryEnabled = value != 0; break;
                        case "Fishing": FishingEnabled = value != 0; break;
                        case "FastFishing": FastFishingEnabled = value != 0; break;
                        case "UnlimitedAnglerQuests": UnlimitedAnglerQuestsEnabled = value != 0; break;
                        case "AnglerUnload": AnglerUnloadEnabled = value != 0; break;
                        case "RescueNpcMarkers": RescueNpcMarkersEnabled = value != 0; break;
                        case "NymphMarkers": NymphMarkersEnabled = value != 0; break;
                        case "ProtectLostGirlFromSummons": ProtectLostGirlFromSummonsEnabled = value != 0; break;
                        case "Reforge": ReforgeEnabled = value != 0; break;
                        case "Vein": VeinEnabled = value != 0; break;
                        case "DeathProtection": DeathProtectionEnabled = value != 0; break;
                        case "MoonLordAssist": MoonLordAssistEnabled = value != 0; break;
                        case "CultistAssist": CultistAssistEnabled = value != 0; break;
                        case "PlanteraAssist": PlanteraAssistEnabled = value != 0; break;
                        case "PillarAssist": PillarAssistEnabled = value != 0; break;
                        case "HealingNoCooldown": HealingNoCooldownEnabled = value != 0; break;
                        case "MapTeleport": MapTeleportEnabled = value != 0; break;
                        case "HideFullscreenNpcHeads": HideFullscreenNpcHeadsEnabled = value != 0; break;
                        case "WorldTeleport": WorldTeleportEnabled = value != 0; break;
                        case "ExtendedRightClickReach": ExtendedRightClickReachEnabled = value != 0; break;
                        case "GatherVeinDrops": GatherVeinDropsEnabled = value != 0; break;
                        case "ScreenPickup": ScreenPickupEnabled = value != 0; break;
                        case "ExtendedChestRange": ExtendedChestRangeEnabled = value != 0; break;
                        case "MoreWood": MoreWoodEnabled = value != 0; break;
                        case "TerrainVein": TerrainVeinEnabled = value != 0; break;
                        case "MerchantWood": MerchantWoodEnabled = value != 0; break;
                        case "MerchantBait": MerchantBaitEnabled = value != 0; break;
                        case "MerchantMaterials": MerchantMaterialsEnabled = value != 0; break;
                        case "AccessoryTarget": if(!SetAccessoryTarget(value))AccessoryTarget=PrefixID.Warding; break;
                        case "WallView": WallViewEnabled = value != 0; break;
                        case "WallViewKey": if(!SetWallViewKey(value))WallViewKey=Keys.None; break;
                        case "HurtStop": StopFishingOnHurt = value != 0; break;
                        case "FullStop": StopFishingWhenFull = value != 0; break;
                        case "VeinLimit": VeinLimit = Math.Max(1, Math.Min(256, value)); break;
                        case "BudgetGold": BudgetGold = Math.Max(1, Math.Min(10000, value)); break;
                        case "Target": ReforgeTarget = 0; break;
                    }
                }
            }
            catch (IOException) { Status = "设置读取失败，使用默认值"; }
        }
        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                File.WriteAllLines(ConfigPath, new string[] {
                    "Recovery="+(RecoveryEnabled?1:0), "Fishing="+(FishingEnabled?1:0),
                    "FastFishing="+(FastFishingEnabled?1:0),
                    "UnlimitedAnglerQuests="+(UnlimitedAnglerQuestsEnabled?1:0),
                    "AnglerUnload="+(AnglerUnloadEnabled?1:0),
                    "RescueNpcMarkers="+(RescueNpcMarkersEnabled?1:0),
                    "NymphMarkers="+(NymphMarkersEnabled?1:0),
                    "ProtectLostGirlFromSummons="+(ProtectLostGirlFromSummonsEnabled?1:0),
                    "Reforge="+(ReforgeEnabled?1:0), "Vein="+(VeinEnabled?1:0), "DeathProtection="+(DeathProtectionEnabled?1:0),
                    "HealingNoCooldown="+(HealingNoCooldownEnabled?1:0),
                    "MoonLordAssist="+(MoonLordAssistEnabled?1:0),
                    "CultistAssist="+(CultistAssistEnabled?1:0),
                    "PlanteraAssist="+(PlanteraAssistEnabled?1:0),
                    "PillarAssist="+(PillarAssistEnabled?1:0),
                    "MapTeleport="+(MapTeleportEnabled?1:0),
                    "HideFullscreenNpcHeads="+(HideFullscreenNpcHeadsEnabled?1:0),
                    "WorldTeleport="+(WorldTeleportEnabled?1:0),
                    "ExtendedRightClickReach="+(ExtendedRightClickReachEnabled?1:0),
                    "GatherVeinDrops="+(GatherVeinDropsEnabled?1:0), "ScreenPickup="+(ScreenPickupEnabled?1:0),
                    "ExtendedChestRange="+(ExtendedChestRangeEnabled?1:0),
                    "MoreWood="+(MoreWoodEnabled?1:0), "TerrainVein="+(TerrainVeinEnabled?1:0),
                    "MerchantWood="+(MerchantWoodEnabled?1:0),
                    "MerchantBait="+(MerchantBaitEnabled?1:0),
                    "MerchantMaterials="+(MerchantMaterialsEnabled?1:0),
                    "AccessoryTarget="+AccessoryTarget,
                    "WallView="+(WallViewEnabled?1:0),
                    "WallViewKey="+(int)WallViewKey,
                    "HurtStop="+(StopFishingOnHurt?1:0), "FullStop="+(StopFishingWhenFull?1:0),
                    "VeinLimit="+VeinLimit, "BudgetGold="+BudgetGold, "Target="+ReforgeTarget });
            }
            catch (IOException) { Status = "设置保存失败，请检查磁盘空间"; }
        }
        private static bool TextInput() { return Main.drawingPlayerChat || Main.editSign || Main.editChest; }
        public static bool ProtectDeath(Player player)
        { return DeathProtectionEnabled && player!=null && player.whoAmI==Main.myPlayer && Main.netMode!=2; }
        public static int DeathDifficulty(Player player)
        { return ProtectDeath(player) && player.difficulty==2 ? 0 : player.difficulty; }
        public static void AfterDeath(Player player)
        {
            if(!ProtectDeath(player) || !player.dead)return;
            player.lostCoins=0;player.lostCoinString="";
        }
        private static bool Playable() { return !Main.gameMenu && Main.LocalPlayer != null && Main.LocalPlayer.active && !Main.LocalPlayer.dead; }
        public static void AfterInput()
        {
            ticks++;
            UpdateMapRevealRequest();
            UpdateWallViewHotkey(Main.keyState,Main.oldKeyState);
            UpdateMapTeleportRequest();
            var mouse=Mouse.GetState();
            CaptureMapTeleportClick(mouse.RightButton==ButtonState.Pressed);
            SuppressMinimapRightClick(mouse.X,mouse.Y,mouse.RightButton==ButtonState.Pressed);
            bool down = mouse.LeftButton == ButtonState.Pressed;
            pressed = down && !lastMouseDown;
            lastMouseDown = down;
            UpdateAreaWallInput(mouse);
            UpdateWorldTeleportInput(new Vector2(mouse.X,mouse.Y),mouse.RightButton==ButtonState.Pressed);
            if (!Main.ingameOptionsWindow && !Main.gameMenu) panelOpen = false;
            UpdateAnglerLoop();
            if (Main.gameMenu)
            {
                if(!wasInMenu){targetCache.Clear();targetNameType=-1;wasInMenu=true;}
                FishingActive = ReforgeActive = false;
                autoReforgeItem=null;
                fishRequiresCast = false;
                veinQueue.Clear();
                if (Main.menuMode != 11) panelOpen = false;
                return;
            }
            wasInMenu=false;
            if (!Main.ingameOptionsWindow) panelOpen = false;
            if (!Playable()) { StopAll("角色不可操作，辅助已停止"); return; }
            if (TextInput()) return;
            if (Main.instance != null && !Main.instance.IsActive) return;
            if (Main.ingameOptionsWindow || panelOpen) { StopAll("打开设置，自动操作已停止"); return; }
            UpdateAutomaticReforge();
        }
        private static void StopAll(string message)
        {
            if (FishingActive || ReforgeActive || veinQueue.Count != 0) Status = message;
            FishingActive = ReforgeActive = false;
            veinQueue.Clear();
        }
        public static bool HasRoom(Player player)
        {
            for (int i = 0; i < 50; i++) if (player.inventory[i].IsAir) return true;
            return false;
        }
        public static bool ReadyBite(Projectile projectile, int owner)
        {
            return projectile != null && projectile.active && projectile.owner == owner && projectile.bobber
                && projectile.ai[0] == 0f && projectile.ai[1] < 0f && projectile.localAI[1] != 0f;
        }
        public static void ToggleFishing()
        {
            if (FishingActive) { FishingActive = false; Status = "自动钓鱼已停止"; return; }
            if (!FishingEnabled || !Playable()) { Status = "请先启用自动钓鱼并进入世界"; return; }
            Player player = Main.LocalPlayer;
            if (player.HeldItem.fishingPole <= 0) { Status = "手持鱼竿并正常抛竿，即可自动钓鱼"; return; }
            if (player.GetFishingConditions().BaitItemType == 0) { Status = "没有可用鱼饵"; return; }
            if (StopFishingWhenFull && !HasRoom(player)) { Status = "背包已满，先留出一个空位"; return; }
            BeginFishingAt(player, Main.MouseWorld);
        }
        private static void BeginFishingAt(Player player, Vector2 aim)
        {
            fishingAim = aim;
            recastLiquid = null;
            fishingOrigin = player.Center;
            fishLife = player.statLife;
            fishRod = player.HeldItem.type;
            fishNext = ticks + (FastFishingEnabled ? 1 : 20);
            FishingActive = true;
            Status = "自动钓鱼中 · 切换物品或在设置中关闭可停止";
        }
        public static void BeforeItemCheck(Player player)
        {
            if (player.whoAmI != Main.myPlayer || Main.gameMenu) return;
            ClearHealingPotionCooldown(player);
            GuardWorldTeleportItemInput(player);
            StepVein(player);
            if (TryMoonLordAttack(player) || TryCultistAttack(player) || TryPlanteraAttack(player) || TryPillarAttack(player)) return;
            if (!AnglerLoopActive && !FishingActive && FishingEnabled && !player.dead && player.HeldItem.fishingPole > 0
                && !player.CCed && !player.noItems && !Main.playerInventory && !Main.ingameOptionsWindow && !TextInput()
                && player.talkNPC < 0 && player.chest == -1 && (Main.instance == null || Main.instance.IsActive))
            {
                Projectile existing=null;
                if(player.controlUseItem || (!fishRequiresCast && ticks%12==0))
                    for(int i=0;i<Main.projectile.Length;i++)
                    {var candidate=Main.projectile[i];if(candidate!=null && candidate.active && candidate.owner==player.whoAmI && candidate.bobber && candidate.ai[0]==0f){existing=candidate;break;}}
                bool manualCast = existing == null && player.controlUseItem && player.releaseUseItem && player.itemAnimation == 0;
                if (manualCast || (!fishRequiresCast && existing != null && (existing.wet || ReadyBite(existing,player.whoAmI))))
                {
                    ToggleFishing();
                    if (FishingActive)
                    {
                        fishRequiresCast = false;
                        if (existing != null)
                        {
                            fishingAim = existing.Center;
                            recastLiquid = existing.shimmerWet ? 3 : existing.honeyWet ? 2 : existing.lavaWet ? 1 : 0;
                            fishNext = ticks;
                        }
                    }
                }
            }
            if (!FishingActive) return;
            if (!FishingEnabled || player.dead || player.HeldItem.type != fishRod || player.HeldItem.fishingPole <= 0
                || player.CCed || player.noItems || Main.playerInventory || Main.ingameOptionsWindow || TextInput()
                || player.talkNPC >= 0 || player.chest != -1 || Vector2.DistanceSquared(player.Center, fishingOrigin) > 64 * 64)
            { FishingActive = false; fishRequiresCast=true; Status = "钓鱼已停止，重新抛竿可继续"; return; }
            if (StopFishingOnHurt && player.statLife < fishLife)
            { FishingActive = false; fishRequiresCast=true; Status = "受到伤害，钓鱼已停止；重新抛竿可继续"; return; }
            fishLife = player.statLife;
            if (Main.instance != null && !Main.instance.IsActive) return;
            if (ticks < fishNext || player.itemAnimation != 0 || player.itemTime != 0) return;
            bool any = false, bite = false;
            for (int i = 0; i < Main.projectile.Length; i++)
            {
                Projectile p = Main.projectile[i];
                if (p != null && p.active && p.owner == player.whoAmI && p.bobber)
                { any = true; if (ReadyBite(p, player.whoAmI)) bite = true; }
            }
            if (!any || bite)
            {
                if (StopFishingWhenFull && !HasRoom(player))
                {
                    if (anglerStep == AnglerStep.Fishing && AnglerUnloadEnabled) return;
                    FishingActive=false;Status="背包已满，钓鱼已停止";return;
                }
                if(player.GetFishingConditions().BaitItemType==0)
                { FishingActive=false;Status="鱼饵用尽，钓鱼已停止";return; }
                if (!any && ((recastLiquid.HasValue && !PlanBobberRecast(player)) ||
                    (anglerStep == AnglerStep.Fishing && !RefreshAnglerCast(player)))) return;
                oldMouseX = Main.mouseX; oldMouseY = Main.mouseY; aimChanged = true;
                if (!bite)
                {
                    Main.mouseX = (int)Math.Round(fishingAim.X - Main.screenPosition.X);
                    Main.mouseY = (int)Math.Round(player.gravDir == -1 ? Main.screenPosition.Y + Main.screenHeight - fishingAim.Y : fishingAim.Y - Main.screenPosition.Y);
                }
                player.controlUseItem = true;
                player.releaseUseItem = true;
                fishNext = ticks + (FastFishingEnabled ? 1 : bite ? 45 : 60);
            }
        }

        private static bool PlanBobberRecast(Player player)
        {
            Vector2 aim;
            if (AnglerPonds.TryRecastAt(player, fishingAim, recastLiquid.Value, out aim))
            {
                fishingAim = aim;
                recastLiquid = null;
                return true;
            }
            FishingActive = false;
            fishRequiresCast = true;
            Status = "当前站位无法抛到原钓点，请手动重新抛竿";
            return false;
        }
        public static void AfterItemCheck(Player player)
        {
            if (player.whoAmI != Main.myPlayer || !aimChanged) return;
            Main.mouseX = oldMouseX; Main.mouseY = oldMouseY; aimChanged = false;
            player.controlUseItem = false;
        }

        public static long ReforgePrice(Item item, Player player)
        {
            long value = (long)item.value * item.stack;
            if (player.discountAvailable) value = (long)(value * 0.8);
            value = (long)((float)value * player.currentShoppingSettings.PriceAdjustment);
            return value / 3;
        }
        private static bool PrefixValue(Item item, int prefix, out float value)
        {
            float d,k,s,z,v,m; int c,t,a;
            return item.TryGetPrefixStatMultipliersForItem(prefix, out d,out k,out s,out z,out v,out m,out c,out t,out a,out value);
        }
        public static List<int> ValidTargets(Item item)
        {
            List<int> result = new List<int>(); result.Add(0);
            if (item == null || item.IsAir) return result;
            Item clean = item.Clone(); clean.ResetPrefix();
            int[] candidates = clean.GetRollablePrefixes();
            if (candidates == null) return result;
            foreach (int p in candidates) { float value; if (PrefixValue(clean,p,out value)) result.Add(p); }
            return result;
        }
        public static bool MatchesTarget(Item item, int target)
        {
            if (item == null || item.IsAir || item.prefix == 0) return false;
            if (target != 0) return item.prefix == target;
            return RecommendedTargets(item).Contains(item.prefix);
        }
        public static int RecommendedPrefix(Item item)
        { return RecommendedTargets(item).FirstOrDefault(); }
        public static List<int> RecommendedTargets(Item item)
        {
            if(item==null || item.IsAir)return noTargets;
            if(item.accessory)return AccessoryTargets();
            List<int> cached;
            if(targetCache.TryGetValue(item.type,out cached))return cached;
            int[] targets;
            if(!WikiDefaults.Targets.TryGetValue(item.type,out targets))return noTargets;
            var valid=ValidTargets(item);
            cached=targets.Where(valid.Contains).ToList();targetCache[item.type]=cached;
            return cached;
        }

        public static void UpdateAutomaticReforge()
        {
            if(!ReforgeEnabled || !Playable() || !Main.InReforgeMenu || Main.LocalPlayer.talkNPC<0 || Main.reforgeItem==null || Main.reforgeItem.IsAir)
            {ReforgeActive=false;autoReforgeItem=null;return;}
            Item item=Main.reforgeItem;
            int target=EffectiveReforgeTarget(item);
            if(!Object.ReferenceEquals(autoReforgeItem,item) || autoReforgeTarget!=target || autoReforgeBudget!=BudgetGold)
            {
                ReforgeActive=false;autoReforgeItem=item;autoReforgeTarget=target;autoReforgeBudget=BudgetGold;
                ToggleReforge();
            }
            if(ReforgeActive)StepReforge();
        }
        public static bool WithinBudget(long spent, long next, long budget) { return next >= 0 && spent >= 0 && next <= budget - spent; }
        public static void ToggleReforge()
        {
            if (ReforgeActive) { ReforgeActive = false; Status = "自动重铸已停止"; return; }
            if (!ReforgeEnabled || !Playable() || !Main.InReforgeMenu || Main.LocalPlayer.talkNPC < 0)
            { Status = "开启后，在哥布林重铸槽放入物品即可"; return; }
            Item item = Main.reforgeItem;
            if (item == null || item.IsAir || !item.CanHavePrefixes()) { Status = "重铸槽里没有可重铸的物品"; return; }
            int target=EffectiveReforgeTarget(item);
            if (!ValidTargets(item).Contains(target)) { Status = "该物品不能获得所选词缀，请调整目标"; return; }
            if (MatchesTarget(item,target)) { Status = "已达到目标，不需要重铸"; return; }
            sessionTargets=new HashSet<int>(target==0?RecommendedTargets(item):new List<int>{target});
            if(sessionTargets.Count==0){Status="没有可用的推荐目标，重铸未开始";return;}
            reforgeReference = item; ReforgeSpent = 0; ReforgeCount = 0;
            ReforgeActive = true; reforgeNext = ticks + 15;
            Status = "自动重铸中 · 取出物品或关闭开关可停止";
        }
        private static void StepReforge()
        {
            Player player = Main.LocalPlayer;
            if (!ReforgeEnabled || !Main.InReforgeMenu || player.talkNPC < 0 || player.chest != -1
                || !Object.ReferenceEquals(reforgeReference,Main.reforgeItem) || Main.reforgeItem.IsAir)
            { ReforgeActive = false; Status = "重铸界面或物品发生变化，已停止"; return; }
            if (sessionTargets.Contains(Main.reforgeItem.prefix)) { ReforgeActive = false; Status = "已获得目标词缀！"; return; }
            if (ticks < reforgeNext || (int)ReforgeCooldown.GetValue(null) > 0) return;
            long price = ReforgePrice(Main.reforgeItem,player);
            if (!WithinBudget(ReforgeSpent,price,(long)BudgetGold*10000))
            { ReforgeActive = false; Status = "下一次会超过预算，重铸已停止"; return; }
            if (!player.BuyItem(price)) { ReforgeActive = false; Status = "钱币不足，重铸已停止"; return; }
            ReforgeSpent += price; ReforgeCount++;
            ReforgeMethod.Invoke(null,null);
            reforgeNext = ticks + 12;
            if (sessionTargets.Contains(Main.reforgeItem.prefix)) { ReforgeActive = false; Status = "已获得目标词缀！"; }
        }

        public static bool IsOre(int type) { return type >= 0 && type < TileID.Sets.Ore.Length && TileID.Sets.Ore[type]; }
        public static int BeforePick(Player player, int x, int y, int power)
        {
            BeginVeinDropCapture(player,x,y,power);
            if ((!VeinEnabled && !TerrainVeinEnabled) || veinBusy || Main.netMode != 0 || player.whoAmI != Main.myPlayer
                || power <= 0 || !WorldGen.InWorld(x,y,1)) return -1;
            Tile tile = Main.tile[x,y];
            return tile != null && tile.active() && CanStartChain(tile.type) ? tile.type : -1;
        }
        public static void AfterPick(Player player, int x, int y, int power, int originalType)
        {
            EndVeinDropCapture();
            if (originalType < 0 || veinBusy || Main.tile[x,y].active() || veinQueue.Count != 0) return;
            veinType = originalType; veinPower = power; veinCount = 1; veinSeen.Clear();
            veinTerrain=IsTerrain(originalType);
            veinSeen.Add(((long)x<<32)|(uint)y); QueueNeighbors(x,y);
        }
        private static void QueueNeighbors(int x, int y)
        {
            for (int dx=-1;dx<=1;dx++) for(int dy=-1;dy<=1;dy++)
            {
                if(veinTerrain && System.Math.Abs(dx)+System.Math.Abs(dy)!=1)continue;
                int nx=x+dx,ny=y+dy;
                if (!WorldGen.InWorld(nx,ny,1) || !veinSeen.Add(((long)nx<<32)|(uint)ny)) continue;
                Tile tile=Main.tile[nx,ny];
                if (tile!=null && tile.active() && MatchesVein(tile.type)) veinQueue.Enqueue(new Point(nx,ny));
            }
        }
        private static void StepVein(Player player)
        {
            if (veinQueue.Count==0) return;
            if (!(veinTerrain?TerrainVeinEnabled:VeinEnabled) || Main.netMode!=0 || player.dead || player.HeldItem.pick<=0
                || Main.ingameOptionsWindow || TextInput() || (Main.instance!=null && !Main.instance.IsActive))
            { veinQueue.Clear(); return; }
            veinBusy=true;
            try
            {
                int worked=0, limit=Math.Min(3,veinQueue.Count);
                while (veinQueue.Count>0 && veinCount<VeinLimit && worked++<limit)
                {
                    Point point=veinQueue.Dequeue(); Tile tile=Main.tile[point.X,point.Y];
                    if (tile==null || !tile.active() || !MatchesVein(tile.type)) continue;
                    if(Vector2.DistanceSquared(player.Center,new Vector2(point.X*16+8,point.Y*16+8))>640*640) continue;
                    int power=Math.Min(veinPower,player.HeldItem.pick);veinLastDamage=0;
                    player.PickTile(point.X,point.Y,power);
                    if(!tile.active()) { veinCount++; QueueNeighbors(point.X,point.Y); }
                    else if(veinLastDamage>0 && MatchesVein(tile.type))veinQueue.Enqueue(point);
                }
                if(veinCount>=VeinLimit) veinQueue.Clear();
            }
            finally { veinBusy=false; }
        }
        public static void RecordVeinDamage(Player player,int damage)
        {if(veinBusy && player.whoAmI==Main.myPlayer)veinLastDamage=damage;}

        private static string Money(long coins) { return (coins/10000.0).ToString("0.##")+" 金"; }
        private static string TargetName()
        {
            int type=Main.reforgeItem==null?0:Main.reforgeItem.type;
            string culture=Language.ActiveCulture.Name;
            int accessory=Main.reforgeItem!=null && Main.reforgeItem.accessory?AccessoryTarget:0;
            if(type==targetNameType && culture==targetNameCulture && accessory==targetNameAccessory)return targetNameCached;
            targetNameType=type;targetNameCulture=culture;targetNameAccessory=accessory;
            var targets=RecommendedTargets(Main.reforgeItem);
            return targetNameCached=targets.Count==0?(Main.reforgeItem==null || Main.reforgeItem.IsAir?"放入物品后显示推荐词缀":"此物品没有已核对的武器默认目标"):String.Join(" / ",targets.Select(p=>p<Lang.prefix.Length && Lang.prefix[p]!=null?Lang.prefix[p].Value:p.ToString()));
        }
        public static bool TrySetVeinLimit(string input)
        {
            int value;
            if(String.IsNullOrEmpty(input) || input.Any(c=>c<'0'||c>'9') || !int.TryParse(input,out value) || value<1 || value>256)return false;
            VeinLimit=value;return true;
        }
        private static readonly Color settingsInk=new Color(27,45,61);
        private static readonly Color settingsMuted=new Color(76,96,115);
        private static readonly Color settingsAccent=new Color(19,106,88);
        private static readonly Color settingsTint=new Color(222,242,235);
        private static bool drawingSettings;
        private static Point settingsPointer;
        private static Rectangle? settingsClip;
        private static int lastSettingsWheel,settingsContentHeight;
        private static long lastSettingsDraw;
        private static SettingsScroll settingsTabsScroll,settingsDetailsScroll;
        private static readonly RasterizerState settingsScissors=new RasterizerState
            { CullMode=CullMode.None, ScissorTestEnable=true };

        internal struct SettingsScroll
        {
            public float Offset,Target;
            private int dragAnchor;
            private bool dragging;

            public void Advance(int wheel,float maximum,float seconds)
            {
                Target=MathHelper.Clamp(Target-wheel*0.45f,0,maximum);
                Offset=MathHelper.Clamp(Offset,0,maximum);
                Offset=MathHelper.Lerp(Offset,Target,1f-(float)Math.Exp(-18f*seconds));
                if(Math.Abs(Offset-Target)<0.5f)Offset=Target;
            }

            public void MoveTo(float offset,float maximum)
            {
                Offset=Target=MathHelper.Clamp(offset,0,maximum);
            }

            public void Draw(SpriteBatch sb,Rectangle pane,float maximum)
            {
                if(maximum<=0 || !Main.mouseLeft)dragging=false;
                if(maximum<=0)return;
                var track=new Rectangle(pane.Right-10,pane.Top+7,8,pane.Height-14);
                int height=Math.Max(22,(int)(track.Height*pane.Height/(pane.Height+maximum)));
                int travel=track.Height-height;
                if(travel<=0)return;
                int top=track.Y+(int)Math.Round(Offset/maximum*travel);
                bool hover=track.Contains(settingsPointer);
                if(PressControl(hover))
                {
                    dragging=true;
                    dragAnchor=settingsPointer.Y>=top && settingsPointer.Y<top+height
                        ? settingsPointer.Y-top : height/2;
                }
                if(dragging)
                {
                    MoveTo((settingsPointer.Y-track.Y-dragAnchor)*maximum/travel,maximum);
                    top=track.Y+(int)Math.Round(Offset/maximum*travel);
                }
                CleanUi.Fill(sb,new Rectangle(track.X+3,track.Y,4,track.Height),new Color(234,240,246));
                CleanUi.Fill(sb,new Rectangle(track.X+3,top,4,height),
                    dragging || hover ? new Color(105,154,147) : new Color(166,187,199));
            }

            public void EndDrag() { dragging=false; }
        }

        internal struct SettingsPanelLayout
        {
            public const int Width=808,Height=528;
            public const int ContentX=220,ContentY=106,ContentWidth=542;
            public const int ContentRight=782;
            public readonly Vector2 Offset;
            public readonly float Scale;
            public readonly int PanelHeight;
            public Rectangle Sidebar { get { return new Rectangle(20,86,162,PanelHeight-150); } }
            public Rectangle Content { get { return new Rectangle(200,86,582,PanelHeight-150); } }
            private SettingsPanelLayout(Vector2 offset,float scale,int panelHeight)
            {Offset=offset;Scale=scale;PanelHeight=panelHeight;}
            public static SettingsPanelLayout Fit(int width,int height)
            {
                float availableHeight=Math.Max(1,height-24);
                float scale=Math.Min(1f,Math.Min(Math.Max(1,width-24)/(float)Width,availableHeight/420f));
                int panelHeight=Math.Min(Height,(int)(availableHeight/scale));
                return new SettingsPanelLayout(new Vector2((width-Width*scale)/2f,(height-panelHeight*scale)/2f),scale,panelHeight);
            }
            public Point Unproject(int x,int y)
            {
                Vector2 cursor=(new Vector2(x,y)-Offset)/Scale;
                return new Point((int)Math.Floor(cursor.X),(int)Math.Floor(cursor.Y));
            }
        }
        private const int SettingsContentWidth=SettingsPanelLayout.ContentWidth;
        private static bool HoverControl(Rectangle box)
        {
            Point pointer=drawingSettings?settingsPointer:new Point(Main.mouseX,Main.mouseY);
            return box.Contains(pointer) && (!settingsClip.HasValue || settingsClip.Value.Contains(pointer));
        }
        private static bool PressControl(bool hover)
        {
            if(hover && Playable())Main.LocalPlayer.mouseInterface=true;
            if(!hover || !pressed)return false;
            pressed=false;Main.mouseLeftRelease=false;return true;
        }
        private static bool Button(SpriteBatch sb, Rectangle box, string text, bool selected=false)
        {
            bool hover=HoverControl(box);
            CleanUi.Card(sb,box,selected?(hover?new Color(208,236,226):settingsTint):hover?new Color(230,238,246):new Color(247,250,253));
            CleanUi.Text(sb,text,new Rectangle(box.X+10,box.Y+4,box.Width-20,box.Height-8),18,selected?settingsAccent:settingsInk,true,selected);
            return PressControl(hover);
        }
        private static void Text(SpriteBatch sb,string text,int x,int y,float scale=0.78f)
        {CleanUi.Text(sb,text,new Rectangle(x,y,drawingSettings?SettingsPanelLayout.ContentRight-20-x:335,26),Math.Max(16,(int)(24*scale)),settingsMuted);}
        private static void Toggle(SpriteBatch sb,string label,ref bool value,int x,int y)
        {
            Rectangle row=new Rectangle(x,y,SettingsContentWidth,38);
            bool hover=HoverControl(row);
            CleanUi.Card(sb,row,hover?new Color(237,245,249):new Color(249,251,253));
            CleanUi.Text(sb,label,new Rectangle(x+12,y+5,row.Width-112,28),19,settingsInk);
            Rectangle state=new Rectangle(row.Right-87,y+7,75,24);
            CleanUi.Fill(sb,state,value?settingsTint:new Color(233,238,244));
            CleanUi.Fill(sb,new Rectangle(state.X+8,state.Y+9,6,6),value?settingsAccent:new Color(105,122,138));
            CleanUi.Text(sb,value?"已开启":"已关闭",new Rectangle(state.X+20,state.Y+2,49,20),15,value?settingsAccent:settingsMuted,true,true);
            if(PressControl(hover)){value=!value;Save();}
        }
        public static bool DrawOptionsPrefix(Main main, SpriteBatch sb)
        {
            if (!panelOpen) return false;
            DrawScaledSettings(sb);
            // This prefix replaces IngameOptions.Draw, including its final cursor
            // pass. Restore that pass with the native cursor sampler and UI scale.
            Main.mouseText=false;
            Main.DrawCursor(Main.DrawThickCursor());
            return true;
        }
        public static bool DrawMenuPrefix()
        {
            if (!panelOpen || Main.menuMode!=11) return false;
            Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,null,Main.UIScaleMatrix);
            DrawScaledSettings(Main.spriteBatch); Main.DrawCursor(Main.DrawThickCursor()); Main.spriteBatch.End();
            return true;
        }
        public static void NativeSettingsRow(int selected, string[] labels, ref int index)
        {
            labels[index] = "辅助功能";
            if (selected == index && !panelOpen) OpenSettingsPanel();
            index++;
        }
        public static void NativeIngameRow(SpriteBatch sb, ref int index, Vector2 anchor, Vector2 offset)
        {
            if(IngameOptions.DrawLeftSide(sb,"辅助功能",index,anchor,offset,IngameOptions.leftScale))
            {
                IngameOptions.leftHover=index;
                if(Main.mouseLeft && Main.mouseLeftRelease)
                {OpenSettingsPanel();Main.mouseLeftRelease=false;StopAll("进入辅助设置，自动操作已停止");}
            }
            index++;
        }
        private static void OpenSettingsPanel()
        {
            panelOpen=true;
            lastSettingsDraw=0;
            settingsTabsScroll.EndDrag();
            settingsDetailsScroll.EndDrag();
        }
        private static void DrawScaledSettings(SpriteBatch sb)
        {
            CleanUi.BeginFrame();
            SettingsPanelLayout layout=SettingsPanelLayout.Fit(Main.screenWidth,Main.screenHeight);
            CleanUi.Fill(sb,new Rectangle(0,0,Main.screenWidth,Main.screenHeight),new Color(15,25,40,85));
            sb.End();
            Matrix transform=Matrix.CreateScale(layout.Scale,layout.Scale,1f)*Matrix.CreateTranslation(layout.Offset.X,layout.Offset.Y,0f)*Main.UIScaleMatrix;
            BeginPanelBatch(sb,transform,RasterizerState.CullNone);
            settingsPointer=layout.Unproject(Main.mouseX,Main.mouseY);
            int wheel=Mouse.GetState().ScrollWheelValue;
            long now=System.Diagnostics.Stopwatch.GetTimestamp();
            float seconds=lastSettingsDraw==0 ? 0.016f :
                Math.Min(0.05f,(float)(now-lastSettingsDraw)/System.Diagnostics.Stopwatch.Frequency);
            int scroll=lastSettingsDraw==0 ? 0 : wheel-lastSettingsWheel;
            lastSettingsWheel=wheel;
            lastSettingsDraw=now;
            Rectangle previousScissor=sb.GraphicsDevice.ScissorRectangle;
            drawingSettings=true;
            try{DrawPanel(sb,layout,transform,scroll,seconds);}
            finally
            {
                settingsClip=null;
                drawingSettings=false;
                sb.End();
                sb.GraphicsDevice.ScissorRectangle=previousScissor;
                sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,Main.SamplerStateForCursor,DepthStencilState.None,RasterizerState.CullCounterClockwise,null,Main.UIScaleMatrix);
            }
        }
        private static void BeginPanelBatch(SpriteBatch sb,Matrix transform,RasterizerState rasterizer)
        {
            sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,rasterizer,null,transform);
        }
        private static void SwitchPanelBatch(SpriteBatch sb,Matrix transform,Rectangle? clip)
        {
            sb.End();
            settingsClip=clip;
            BeginPanelBatch(sb,transform,clip.HasValue?settingsScissors:RasterizerState.CullNone);
            if(!clip.HasValue)return;
            Rectangle pane=clip.Value;
            Vector2 top=Vector2.Transform(new Vector2(pane.Left,pane.Top),transform);
            Vector2 bottom=Vector2.Transform(new Vector2(pane.Right,pane.Bottom),transform);
            var viewport=sb.GraphicsDevice.Viewport;
            var area=new Rectangle(viewport.X+(int)Math.Floor(top.X),viewport.Y+(int)Math.Floor(top.Y),
                (int)Math.Ceiling(bottom.X)-(int)Math.Floor(top.X),(int)Math.Ceiling(bottom.Y)-(int)Math.Floor(top.Y));
            sb.GraphicsDevice.ScissorRectangle=Rectangle.Intersect(viewport.Bounds,area);
        }
        private static void SelectSettingsTab(int index)
        {
            if(tab!=index)
            {
                tab=index;
                settingsDetailsScroll=default(SettingsScroll);
                settingsContentHeight=0;
            }
            limitEditing=limitError=wallViewBinding=false;
        }
        private static void DrawPanel(SpriteBatch sb,SettingsPanelLayout layout,Matrix transform,int wheel,float seconds)
        {
            const int w=SettingsPanelLayout.Width;
            int h=layout.PanelHeight;
            CleanUi.Fill(sb,new Rectangle(6,7,w,h),new Color(8,22,34,65));
            CleanUi.Card(sb,new Rectangle(0,0,w,h),new Color(237,243,249));
            CleanUi.Fill(sb,new Rectangle(1,1,w-2,66),Color.White);
            CleanUi.Fill(sb,new Rectangle(24,23,4,25),settingsAccent);
            CleanUi.Text(sb,"辅助功能",new Rectangle(39,15,120,42),27,settingsInk,false,true);
            CleanUi.Text(sb,"v"+AssistVersion.Current,new Rectangle(170,15,110,42),16,settingsMuted);
            CleanUi.Fill(sb,new Rectangle(1,66,w-2,1),new Color(213,223,234));
            Rectangle sidebar=layout.Sidebar,content=layout.Content;
            CleanUi.Card(sb,sidebar,new Color(246,249,252));
            CleanUi.Card(sb,content,Color.White);
            float tabRange=Math.Max(0,16+tabNames.Length*35-sidebar.Height);
            settingsTabsScroll.Advance(sidebar.Contains(settingsPointer)?wheel:0,tabRange,seconds);
            settingsTabsScroll.Draw(sb,sidebar,tabRange);
            Rectangle sideClip=new Rectangle(sidebar.X+1,sidebar.Y+1,sidebar.Width-11,sidebar.Height-2);
            SwitchPanelBatch(sb,transform,sideClip);
            for(int rowIndex=0;rowIndex<tabNames.Length;rowIndex++)
            {
                int i=rowIndex==5 ? BossSettingsTab : rowIndex>5 ? rowIndex-1 : rowIndex;
                Rectangle row=new Rectangle(27,94+rowIndex*35-(int)Math.Round(settingsTabsScroll.Offset),144,33);
                if(!row.Intersects(sideClip))continue;
                bool selected=tab==i,hover=HoverControl(row);
                if(selected || hover)CleanUi.Fill(sb,row,selected?settingsTint:new Color(230,238,246));
                if(selected)CleanUi.Fill(sb,new Rectangle(row.X,row.Y+5,3,row.Height-10),settingsAccent);
                CleanUi.Text(sb,tabNames[i],new Rectangle(row.X+14,row.Y+4,row.Width-26,row.Height-8),18,selected?settingsAccent:settingsInk,false,selected);
                if(PressControl(hover))SelectSettingsTab(i);
            }
            SwitchPanelBatch(sb,transform,null);
            float detailRange=Math.Max(0,settingsContentHeight-content.Height);
            settingsDetailsScroll.Advance(content.Contains(settingsPointer)?wheel:0,detailRange,seconds);
            settingsDetailsScroll.Draw(sb,content,detailRange);
            Rectangle detailClip=new Rectangle(content.X+1,content.Y+1,content.Width-11,content.Height-2);
            SwitchPanelBatch(sb,transform,detailClip);
            int detailsTab=tab;
            int offset=(int)Math.Round(settingsDetailsScroll.Offset);
            CleanUi.BeginMeasure(content.Top-offset);
            try { DrawSettingsDetails(sb,SettingsPanelLayout.ContentX,SettingsPanelLayout.ContentY-offset); }
            finally
            {
                int bottom=CleanUi.EndMeasure();
                if(tab==detailsTab)settingsContentHeight=bottom+offset-content.Top+20;
            }
            SwitchPanelBatch(sb,transform,null);
            CleanUi.Fill(sb,new Rectangle(20,h-52,w-46,1),new Color(213,223,234));
            if(Button(sb,new Rectangle(w-171,h-44,145,34),"返回设置")){panelOpen=false;limitEditing=false;limitError=false;wallViewBinding=false;Save();}
            if(Playable()) Main.LocalPlayer.mouseInterface=true;
        }
        private static void DrawSettingsDetails(SpriteBatch sb,int cx,int cy)
        {
            if(tab==0)
            {
                bool prior=RecoveryEnabled;
                Toggle(sb,"方块随时间恢复",ref RecoveryEnabled,cx,cy);
                if(prior!=RecoveryEnabled && Playable()) Main.LocalPlayer.hitTile=new HitTile();
                Text(sb,"停挖 2 秒后开始恢复，裂纹逐渐消失。",cx,cy+65);
                Text(sb,"连续挖掘会重新计时。",cx,cy+100);
                Text(sb,"关闭后恢复原版的挖掘恢复机制。",cx,cy+135);
            }
            if(tab==1)
            {
                Toggle(sb,"启用自动钓鱼",ref FishingEnabled,cx,cy);
                Toggle(sb,"极速钓鱼（入水即判定）",ref FastFishingEnabled,cx,cy+44);
                Toggle(sb,"受到伤害时停止",ref StopFishingOnHurt,cx,cy+88);
                Toggle(sb,"普通自动钓鱼背包满时停止",ref StopFishingWhenFull,cx,cy+132);
                Toggle(sb,"渔夫任务不限次数（单人）",ref UnlimitedAnglerQuestsEnabled,cx,cy+176);
                Toggle(sb,"任务循环背包满时回出生点堆叠",ref AnglerUnloadEnabled,cx,cy+220);
                Text(sb,AnglerCharacterCountLabel(),cx,cy+264);
                DrawAnglerLoopControls(sb,cx,cy+296);
            }
            if(tab==2)
            {
                DrawReforgeSettings(sb,cx,cy);
            }
            if(tab==3)
            {
                Toggle(sb,"启用连锁挖矿（单人）",ref VeinEnabled,cx,cy);
                Toggle(sb,"本次掉落物汇聚",ref GatherVeinDropsEnabled,cx,cy+46);
                Text(sb,"单次最多（含第一块），范围 1–256",cx,cy+91);
                if(limitEditing)
                {
                    Terraria.GameInput.PlayerInput.WritingText=true;
                    if(Main.instance!=null)Main.instance.HandleIME();
                    string input=Main.GetInputText(limitText);
                    limitText=new String(input.Where(c=>c>='0'&&c<='9').Take(4).ToArray());
                    if(Main.inputTextEnter){if(TrySetVeinLimit(limitText)){Save();limitEditing=false;limitError=false;}else limitError=true;}
                    if(Main.inputTextEscape){limitEditing=false;limitText=VeinLimit.ToString();}
                }
                if(Button(sb,new Rectangle(cx,cy+124,200,40),limitEditing?limitText+" |":VeinLimit.ToString(),limitEditing))
                {if(!limitEditing){limitEditing=true;limitText="";limitError=false;Main.clrInput();}}
                if(Button(sb,new Rectangle(cx+215,cy+124,95,40),"保存"))
                {if(!limitEditing || TrySetVeinLimit(limitText)){Save();limitEditing=false;limitError=false;}else limitError=true;}
                if(limitError)CleanUi.Text(sb,"请输入 1–256 之间的整数",new Rectangle(cx,cy+166,425,20),15,new Color(176,45,49));
                Text(sb,"只连挖相邻同类矿石，保留镐力要求。",cx,cy+194);
                Text(sb,"同次掉落汇到起挖点，同类自动堆叠。",cx,cy+229);
                Text(sb,"数量上限与泥石连锁共用。",cx,cy+264);
            }
            if(tab==4)
            {
                Toggle(sb,"死亡不掉落 / 硬核可复活",ref DeathProtectionEnabled,cx,cy);
                Toggle(sb,"回血药无冷却",ref HealingNoCooldownEnabled,cx,cy+48);
                Text(sb,"死亡保护保留钱币、背包和装备，硬核角色可复活。",cx,cy+99);
                Text(sb,"H 快捷回血和手动喝药均生效，保留消耗。",cx,cy+126);
            }
            if(tab==BossSettingsTab)
            {
                Toggle(sb,"月亮领主自动走位和攻击（单人）",ref MoonLordAssistEnabled,cx,cy);
                Text(sb,"预判激光和飞弹，按当前跑速和翅膀余量走位。",cx,cy+52);
                Text(sb,"按手持武器的射程进退，光标跟随可攻击部位。",cx,cy+79);
                Text(sb,"按移动键可临时接管，打开背包或地图会暂停。",cx,cy+106);
                Toggle(sb,"拜月教邪教徒自动走位和攻击（单人）",ref CultistAssistEnabled,cx,cy+150);
                Text(sb,"手持适配近战武器，击败门口四个教徒后激活。",cx,cy+202);
                Text(sb,"自动清理逼近的小怪，仪式攻击避开分身。",cx,cy+229);
                Text(sb,"幻影龙逼近时，避开整条龙身并优先攻击龙头。",cx,cy+256);
                Toggle(sb,"四柱自动走位和攻击（单人）",ref PillarAssistEnabled,cx,cy+302);
                Text(sb,"适配剑刃、剑气、日耀喷发剑及破晓，近柱生效。",cx,cy+354);
                Text(sb,"先清怪破盾，按四柱敌怪选择走位和攻击目标。",cx,cy+381);
                Text(sb,"按装备选位，打不到时绕路接敌，有危险再闪避。",cx,cy+408);
                Text(sb,"你自行前往下一个柱子，移动键可临时接管。",cx,cy+435);
                Text(sb,"打完第四柱后，原版仍会召唤月亮领主。",cx,cy+462);
                Toggle(sb,"世纪之花自动走位和攻击（单人）",ref PlanteraAssistEnabled,cx,cy+508);
                Text(sb,"支持巨兽鲨、乌兹和叶绿连弩，使用原版弹药。",cx,cy+560);
                Text(sb,"穿翅膀，在可绕行的地下丛林洞室内自动走位。",cx,cy+587);
                Text(sb,"花苞由你打破。场地不足时可手动走位。",cx,cy+614);
            }
            if(tab==5)
            {
                Toggle(sb,"启用地图右键传送",ref MapTeleportEnabled,cx,cy);
                Toggle(sb,"游戏内右键传送",ref WorldTeleportEnabled,cx,cy+46);
                Toggle(sb,"右键交互范围 12 格（单人）",ref ExtendedRightClickReachEnabled,cx,cy+92);
                Text(sb,"宝箱和 NPC 扩到 12 格，其他目标沿用原版距离。",cx,cy+137);
                Text(sb,"任意物品或空手都可传送，打开背包时停用。",cx,cy+164);
                Text(sb,"实心或空间不足时拒绝，联机先加载目标区域。",cx,cy+191);
                Toggle(sb,"大地图隐藏 NPC 头像（旅商、四柱除外）",ref HideFullscreenNpcHeadsEnabled,cx,cy+224);
                Text(sb,"M 大地图保留旅商和四柱，其余 NPC 头像隐藏。",cx,cy+269);
                Text(sb,"小地图、玩家头像和自定义标记照常显示。",cx,cy+296);
                if(Button(sb,new Rectangle(cx,cy+337,SettingsContentWidth,38),MapRevealRunning?"正在分批点亮…":Playable()?"一键点亮当前地图":"进入世界后可点亮地图",MapRevealRunning))RevealCurrentMap();
            }
            if(tab==6)
            {
                Toggle(sb,"启用视野范围吸取",ref ScreenPickupEnabled,cx,cy);
                Text(sb,"画面内的物品和钱币自动吸向人物。",cx,cy+48);
                Text(sb,"跟随镜头与缩放，穿过方块吸取。",cx,cy+72);
                Text(sb,"保留原版拾取延迟和背包容量限制。",cx,cy+96);
                Text(sb,"背包满时仍可补入已有物品的堆叠。",cx,cy+120);
                Text(sb,"大地图和设置界面不扩大拾取范围。",cx,cy+144);
                Text(sb,"关闭后恢复原版范围与吸取速度。",cx,cy+168);
                Toggle(sb,"宝箱范围 100 格（单人）",ref ExtendedChestRangeEnabled,cx,cy+203);
                Text(sb,"适用于制作取材、快捷堆叠和智能堆叠。",cx,cy+252);
                Text(sb,"制作时仍需开启原版「从附近宝箱制作」。",cx,cy+276);
                Text(sb,"关闭开关即可恢复原版宝箱范围。",cx,cy+300);
            }
            if(tab==7)
            {
                Toggle(sb,"砍树木材 ×10（单人）",ref MoreWoodEnabled,cx,cy);
                Toggle(sb,"商人出售木材",ref MerchantWoodEnabled,cx,cy+48);
                Toggle(sb,"商人出售鱼饵",ref MerchantBaitEnabled,cx,cy+96);
                Toggle(sb,"商人出售魂与巫毒娃娃",ref MerchantMaterialsEnabled,cx,cy+144);
                Text(sb,"光明 / 暗影魂 3 银；巫毒娃娃 1 金。",cx,cy+196);
                Text(sb,"鱼饵：学徒 2 银、熟手 4 银、大师 10 银。",cx,cy+230);
                Text(sb,"木材 100 个 / 铜；商店均支持批量购买。",cx,cy+264);
                Text(sb,"开关独立保存，下次打开商店时更新。",cx,cy+298);
            }
            if(tab==8)
            {
                Toggle(sb,"启用泥石连锁（单人）",ref TerrainVeinEnabled,cx,cy);
                Text(sb,"挖泥土只连泥土，挖石头只连石头。",cx,cy+65);
                Text(sb,"沿上下左右扩展，只碰对角不连挖。",cx,cy+104);
                Text(sb,"隔着空气、矿石或其他方块不连挖。",cx,cy+143);
                Text(sb,"单次上限（含第一块）："+VeinLimit,cx,cy+182);
                if(Button(sb,new Rectangle(cx,cy+219,280,38),"修改数量上限"))SelectSettingsTab(3);
                Text(sb,"开启掉落汇聚时，同次泥石也会汇聚。",cx,cy+268);
            }
            if(tab==9)DrawBuildingSettings(sb,cx,cy);
            if(tab==10)
            {
                Toggle(sb,"大地图标记受困 NPC",ref RescueNpcMarkersEnabled,cx,cy);
                Text(sb,"按 M 查看待解救的 NPC，悬停显示名称。",cx,cy+55);
                Text(sb,"已生成的目标会标在地图上，解救后移除。",cx,cy+82);
                Toggle(sb,"宁芙位置提示（单人）",ref NymphMarkersEnabled,cx,cy+127);
                Text(sb,"游戏画面实时显示最近目标的方向和格数。",cx,cy+180);
                Text(sb,"按 M 看紫色标记，悬停可查看距离。",cx,cy+207);
                Toggle(sb,"召唤攻击避开迷失女孩",ref ProtectLostGirlFromSummonsEnabled,cx,cy+249);
                Text(sb,"本机召唤物、哨兵和鞭子避开伪装形态。",cx,cy+298);
                Text(sb,"变成宁芙后正常攻击。",cx,cy+325);
            }
        }
        public static void DrawReforgeControls()
        {
            if(!Main.InReforgeMenu || Main.ingameOptionsWindow || Main.gameMenu) return;
            SpriteBatch sb=Main.spriteBatch;
            CleanUi.BeginFrame();
            Rectangle box=new Rectangle(50,350,355,130);
            CleanUi.Card(sb,box,new Color(242,246,250));
            CleanUi.Text(sb,TargetName(),new Rectangle(60,360,335,34),18,new Color(32,49,67),true);
            Text(sb,"预算 "+BudgetGold+" 金  /  已用 "+Money(ReforgeSpent),60,404,0.7f);
            if(Button(sb,new Rectangle(60,434,335,34),ReforgeEnabled?"自动重铸已开启 · 点击关闭":"自动重铸已关闭 · 点击开启",ReforgeEnabled))
            {ReforgeEnabled=!ReforgeEnabled;ReforgeActive=false;autoReforgeItem=null;Save();}
        }
    }
}
