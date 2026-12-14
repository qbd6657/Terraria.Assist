using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.IO;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        private enum AnglerStep { Idle, Visit, Talk, QuestReply, FindPond, StartFishing, Fishing, Return, UnloadAtSpawn, ResumeAfterUnload }
        public static bool AnglerUnloadEnabled = true;
        private static AnglerStep anglerStep;
        private static Player anglerPlayer;
        private static WorldFileData anglerWorld;
        private static AnglerPonds ponds;
        private static readonly Dictionary<int, AnglerPonds.Spot> knownPonds = new Dictionary<int, AnglerPonds.Spot>();
        private static AnglerPonds.Spot anglerSpot;
        private static Vector2 anglerCastOrigin;
        private static int anglerFish, anglerNpc, anglerWait, anglerFishFrames, anglerDryFrames, anglerHeldRod;
        private static int anglerQuestsBefore;
        private static int anglerApproachTries;
        private static bool anglerTurningIn;
        private static bool anglerBobberChecked;
        private static string anglerPondPath;
        private static bool anglerFixedPointsChecked;
        private static bool anglerResumePond;
        private static Vector2 anglerUnloadPosition;
        private static string anglerStatus = "手持鱼竿，在单人世界启动任务循环。";
        private static bool AnglerLoopActive { get { return anglerStep != AnglerStep.Idle; } }

        private static void StopAnglerLoop(string reason)
        {
            if ((anglerStep == AnglerStep.Talk || anglerStep == AnglerStep.QuestReply) &&
                !Main.gameMenu && Main.LocalPlayer == anglerPlayer && anglerPlayer.talkNPC == anglerNpc)
                Main.CloseNPCChatOrSign(quiet:true);
            if (anglerStep == AnglerStep.StartFishing || anglerStep == AnglerStep.Fishing)
            {
                FishingActive = false;
                fishRequiresCast = true;
            }
            anglerStep = AnglerStep.Idle;
            anglerPlayer = null;
            anglerWorld = null;
            ponds = null;
            anglerPondPath = null;
            knownPonds.Clear();
            anglerStatus = reason;
            if (!Main.gameMenu) WorldTeleportNotice(reason, 4500);
        }

        private static void DrawAnglerLoopControls(SpriteBatch sb, int x, int y)
        {
            bool running = AnglerLoopActive;
            if (Button(sb, new Rectangle(x,y,SettingsContentWidth,38), running ? "停止钓鱼任务循环" : "开始钓鱼任务循环（单人）",running))
            {
                if (running) StopAnglerLoop("钓鱼任务循环已停止。");
                else if (!Playable() || Main.netMode != 0 || Main.LocalPlayer.ghost)
                    anglerStatus = "请先进入单人世界。";
                else if (!FishingEnabled || !UnlimitedAnglerQuestsEnabled)
                    anglerStatus = "请先开启自动钓鱼和渔夫任务不限次数。";
                else if (Main.LocalPlayer.HeldItem.fishingPole <= 0)
                    anglerStatus = "请手持鱼竿后开始。";
                else
                {
                    anglerWorld = Main.ActiveWorldFileData;
                    anglerPlayer = Main.LocalPlayer;
                    anglerHeldRod = anglerPlayer.HeldItem.type;
                    anglerPondPath = anglerWorld != null && anglerWorld.UniqueId != Guid.Empty ?
                        Path.Combine(Path.GetDirectoryName(ConfigPath),"angler-ponds",anglerWorld.UniqueId.ToString("N")+".csv") : null;
                    AnglerPonds.ReadSaved(anglerPondPath,knownPonds);
                    anglerStep = AnglerStep.Visit;
                    anglerNpc = -1;
                    anglerApproachTries = 0;
                    anglerWait = 0;
                    anglerStatus = "关闭设置后开始，换下鱼竿可停止。";
                }
            }
            Text(sb, anglerStatus, x, y + 43);
        }

        private static bool AnglerNpcAvailable(int index)
        {
            if (index < 0 || index >= Main.maxNPCs) return false;
            var npc = Main.npc[index];
            return npc != null && npc.active && npc.life > 0 && npc.type == NPCID.Angler;
        }

        private static bool IsNearAngler(Player player, NPC npc)
        {
            return TileReachCheckSettings.Simple.GetWorldRegion(player).Intersects(npc.Hitbox) && Collision.CanHit(player,npc);
        }

        private static bool TravelToAngler(Player player, NPC npc)
        {
            for (int distance = 2; distance <= 4; distance++)
            for (int y = -1; y <= 1; y++)
            for (int side = 1; side >= -1; side -= 2)
            {
                var foot = new Vector2(npc.Bottom.X + side * distance * 16, (float)System.Math.Round(npc.Bottom.Y / 16f) * 16 + y * 16);
                Vector2 dest;
                if (!AnglerPonds.Landing(player,foot,out dest)) continue;
                if (!Collision.CanHit(dest,player.width,player.height,npc.position,npc.width,npc.height)) continue;
                return TeleportForAngler(player,dest);
            }
            return false;
        }

        private static bool TeleportForAngler(Player player, Vector2 destination)
        {
            player.Teleport(destination,1);
            if (Vector2.DistanceSquared(player.position,destination)>1f) return false;
            player.velocity = Vector2.Zero;
            player.ResetFallDamage();
            anglerWait = 20;
            return true;
        }

        private static void VisitAngler(Player player)
        {
            if (!AnglerNpcAvailable(anglerNpc))
            {
                for (int i = 0; i < Main.maxNPCs; i++)
                    if (AnglerNpcAvailable(i)) { anglerNpc = i; break; }
                if (!AnglerNpcAvailable(anglerNpc)) { StopAnglerLoop("找不到渔夫，请先救出渔夫并等他出现。"); return; }
            }
            var npc = Main.npc[anglerNpc];
            if (!IsNearAngler(player,npc))
            {
                if (++anglerApproachTries>3 || !TravelToAngler(player,npc))
                    StopAnglerLoop("无法走到渔夫的对话范围，任务循环停止。");
                return;
            }
            anglerApproachTries = 0;
            anglerQuestsBefore = player.anglerQuestsFinished;
            anglerTurningIn = anglerStep == AnglerStep.Return;
            player.SetTalkNPC(anglerNpc);
            Main.npcChatCornerItem = 0;
            Main.npcChatText = npc.GetChat();
            SoundEngine.PlaySound(24);
            anglerStep = AnglerStep.Talk;
            anglerWait = 36;
            anglerStatus = "正在和渔夫对话。";
        }

        private static void UpdateAnglerConversation(Player player)
        {
            if (player.talkNPC != anglerNpc || !AnglerNpcAvailable(anglerNpc))
            {
                StopAnglerLoop("渔夫对话已关闭，任务循环停止。");
                return;
            }
            if (anglerStep == AnglerStep.Talk)
            {
                if (player.anglerQuestsFinished == anglerQuestsBefore && Main.npcChatCornerItem == 0)
                    Main.NPCChatText_DoAnglerQuest();
                anglerStep = AnglerStep.QuestReply;
                anglerWait = 90;
                return;
            }
            if (player.anglerQuestsFinished > anglerQuestsBefore)
            {
                anglerQuestsBefore = player.anglerQuestsFinished;
                anglerTurningIn = false;
                anglerStep = AnglerStep.Talk;
                return;
            }
            int questFish = Main.anglerQuestItemNetIDs[Main.anglerQuest];
            if (anglerTurningIn && anglerFish == questFish)
            { StopAnglerLoop("交鱼未完成，请检查任务和背包。"); return; }
            if (Main.anglerQuestFinished || Main.npcChatCornerItem != questFish)
            { StopAnglerLoop("没有读到渔夫给出的任务鱼，已停止。"); return; }

            anglerFish = Main.npcChatCornerItem;
            Main.CloseNPCChatOrSign(quiet:true);
            ponds = new AnglerPonds(player.Center);
            anglerFixedPointsChecked = false;
            anglerStep = AnglerStep.FindPond;
            anglerStatus = "正在寻找钓点：" + Lang.GetItemNameValue(anglerFish);
            WorldTeleportNotice(anglerStatus,4500);
        }

        private static void UpdateAnglerLoop()
        {
            if (!AnglerLoopActive) return;
            if (!Playable() || Main.LocalPlayer != anglerPlayer || Main.ActiveWorldFileData != anglerWorld ||
                Main.netMode != 0 || anglerPlayer.ghost || anglerPlayer.gravDir != 1f)
            { StopAnglerLoop("角色状态或世界已变化，钓鱼任务循环停止。"); return; }
            if (!FishingEnabled || !UnlimitedAnglerQuestsEnabled || anglerPlayer.HeldItem.type != anglerHeldRod)
            { StopAnglerLoop("鱼竿或相关选项已切换，任务循环停止。"); return; }
            bool inAnglerChat = anglerStep == AnglerStep.Talk || anglerStep == AnglerStep.QuestReply;
            if (Main.ingameOptionsWindow || panelOpen || Main.mapFullscreen || Main.inFancyUI ||
                (Main.playerInventory && anglerStep != AnglerStep.ResumeAfterUnload) ||
                Main.blockInput || TextInput() || (!inAnglerChat && anglerPlayer.talkNPC >= 0) || anglerPlayer.chest != -1 ||
                (Main.instance != null && !Main.instance.IsActive))
            {
                if (anglerStep == AnglerStep.Fishing)
                {
                    FishingActive = false;
                    fishRequiresCast = true;
                    anglerStep = AnglerStep.StartFishing;
                }
                return;
            }
            if (anglerWait > 0) { anglerWait--; return; }
            var player = anglerPlayer;
            if (anglerStep == AnglerStep.UnloadAtSpawn || anglerStep == AnglerStep.ResumeAfterUnload)
            {
                UpdateAnglerUnload(player);
                return;
            }
            if (inAnglerChat)
            {
                UpdateAnglerConversation(player);
                return;
            }
            if (anglerStep == AnglerStep.Visit || anglerStep == AnglerStep.Return)
            {
                if (HasAnglerBobber(player,false))
                {
                    if (anglerStep == AnglerStep.Visit) StopAnglerLoop("请先收回已有浮标，再启动任务循环。");
                    else if (++anglerFishFrames > 5700) StopAnglerLoop("浮标还没收完，请手动收竿。");
                    return;
                }
                VisitAngler(player);
                return;
            }

            if (Main.anglerQuestFinished || Main.anglerQuestItemNetIDs[Main.anglerQuest] != anglerFish)
            {
                FishingActive = false;
                fishRequiresCast = true;
                anglerStep = AnglerStep.Visit;
                if (HasAnglerBobber(player,false)) player.RemoveAllFishingBobbers();
                return;
            }
            if (player.FindItem(anglerFish) >= 0)
            {
                if (anglerStep == AnglerStep.Fishing && anglerFishFrames > 0)
                {
                    knownPonds[anglerFish] = anglerSpot;
                    AnglerPonds.Save(anglerPondPath,knownPonds);
                }
                FishingActive = false;
                fishRequiresCast = true;
                anglerStep = AnglerStep.Return;
                anglerStatus = "已钓到任务鱼，准备返回渔夫。";
                return;
            }
            if (anglerStep == AnglerStep.Fishing)
            {
                if (!FishingActive) { StopAnglerLoop(Status); return; }
                if (StopFishingOnHurt && player.statLife < fishLife)
                { StopAnglerLoop("受到伤害，钓鱼任务循环停止。"); return; }
            }
            int bait = player.GetFishingConditions().BaitItemType;
            if (bait == 0 || bait == ItemID.TruffleWorm)
            { StopAnglerLoop("请准备普通鱼饵，钓鱼任务循环已停止。"); return; }
            if (!HasRoom(player))
            {
                if (AnglerUnloadEnabled) StartAnglerUnload(player);
                else StopAnglerLoop("背包已满，钓鱼任务循环停止。");
                return;
            }

            switch (anglerStep)
            {
                case AnglerStep.FindPond:
                    if (HasAnglerBobber(player,false))
                    { StopAnglerLoop("请先收回已有浮标，再启动任务循环。"); return; }
                    bool exhausted = false;
                    if (FindFixedAnglerPond(player,out anglerSpot) ||
                        ponds.Find(player,anglerFish,out anglerSpot,out exhausted))
                    {
                        if (!EnterAnglerPond(player)) knownPonds.Remove(anglerFish);
                    }
                    else if (exhausted) StopAnglerLoop("没有找到符合任务的水域和可落脚的岸边。");
                    break;
                case AnglerStep.StartFishing:
                    if (player.itemAnimation != 0 || player.itemTime != 0) return;
                    if (Vector2.DistanceSquared(player.Bottom,anglerSpot.Foot) > 48*48)
                    { StopAnglerLoop("角色离开钓点，任务循环停止。"); return; }
                    anglerCastOrigin = FishingCast.Origin(player);
                    Vector2 aim;
                    if (!ponds.TryCastAt(player, anglerFish, anglerSpot, anglerCastOrigin, out aim))
                    { RetryAnglerPond(player,"站在这里无法把浮标抛进任务水域，正在找下一个钓点。"); return; }
                    BeginFishingAt(player,aim);
                    anglerStep = AnglerStep.Fishing;
                    anglerStatus = "钓鱼中：" + Lang.GetItemNameValue(anglerFish);
                    break;
                case AnglerStep.Fishing:
                    Projectile wetBobber = FindWetAnglerBobber(player);
                    bool wet = wetBobber != null;
                    if (wet && !anglerBobberChecked)
                    {
                        anglerBobberChecked = true;
                        if (!ponds.HasCatchableBobber(player,anglerFish,wetBobber.Center))
                        { RetryAnglerPond(player,"浮标没有落在符合任务的水域，正在找下一个。"); return; }
                    }
                    if (!wet) anglerBobberChecked = false;
                    anglerDryFrames = wet ? 0 : anglerDryFrames + 1;
                    if (++anglerFishFrames < 5400 && anglerDryFrames < 360) break;
                    RetryAnglerPond(player,"该钓点没有钓到任务鱼，正在找下一个。");
                    break;
            }
        }

        private static bool EnterAnglerPond(Player player)
        {
            Vector2 destination;
            if (!AnglerPonds.Landing(player, anglerSpot.Foot, out destination) || !TeleportForAngler(player, destination))
                return false;
            anglerStep = AnglerStep.StartFishing;
            anglerFishFrames = anglerDryFrames = 0;
            anglerBobberChecked = false;
            anglerStatus = "已到" + AnglerPonds.Location(anglerSpot.Aim) + "钓点：" + Lang.GetItemNameValue(anglerFish);
            WorldTeleportNotice(anglerStatus,4500);
            return true;
        }

        private static void StartAnglerUnload(Player player)
        {
            if (player.HasLockedInventory() || Main.mouseItem != null && !Main.mouseItem.IsAir) return;
            // Let an already reeled-in catch finish Terraria's native delivery before leaving.
            foreach (var bobber in Main.projectile)
                if (bobber != null && bobber.active && bobber.bobber && bobber.owner == player.whoAmI && bobber.ai[0] > 0f)
                    return;
            Vector2 destination;
            if (!TryAnglerUnloadDestination(player, out destination) || !TeleportForAngler(player, destination))
            { StopAnglerLoop("背包已满，出生点没有安全的落脚位置。"); return; }

            if (HasAnglerBobber(player,false)) player.RemoveAllFishingBobbers();
            FishingActive = false;
            fishRequiresCast = true;
            anglerResumePond = anglerStep == AnglerStep.StartFishing || anglerStep == AnglerStep.Fishing;
            anglerUnloadPosition = destination;
            anglerStep = AnglerStep.UnloadAtSpawn;
            anglerStatus = "背包已满，已回出生点整理。";
            WorldTeleportNotice(anglerStatus, 2500);
        }

        private static bool TryAnglerUnloadDestination(Player player, out Vector2 destination)
        {
            player.FindSpawn();
            int x = player.SpawnX, y = player.SpawnY;
            if (!WorldGen.InWorld(x, y, 10) || !Player.CheckSpawn(x, y))
            {
                Point teamSpawn;
                if (Main.teamBasedSpawnsSeed && ExtraSpawnPointManager.TryGetExtraSpawnPointForTeam(player.team, out teamSpawn))
                {
                    x = teamSpawn.X;
                    y = teamSpawn.Y;
                    player.Spawn_GetPositionAtSpawn(x, y, ref x, ref y);
                }
                else
                {
                    x = Main.spawnTileX;
                    y = Main.spawnTileY;
                    player.Spawn_GetPositionAtWorldSpawn(ref x, ref y);
                }
            }
            string reason;
            var foot = new Vector2(x * 16 + 8, y * 16);
            return MapDestination(player, foot, Vector2.Zero, 16, out destination, out reason) &&
                Player.Spawn_IsAreaValidSpawn(x,y) &&
                !Collision.WetCollision(destination, player.width, player.height);
        }

        private static void UpdateAnglerUnload(Player player)
        {
            if (!AnglerUnloadEnabled)
            { StopAnglerLoop("已关闭背包满时回城堆叠，任务循环停止。"); return; }
            if (player.HasLockedInventory() || Main.mouseItem != null && !Main.mouseItem.IsAir) return;
            if (Vector2.DistanceSquared(player.position, anglerUnloadPosition) > 64 * 64)
            { StopAnglerLoop("角色离开了出生点，任务循环停止。"); return; }
            if (anglerStep == AnglerStep.UnloadAtSpawn)
            {
                Player.OpenInventory();
                QuickStackAnglerItems(player);
                if (!HasRoom(player))
                {
                    const string message = "附近宝箱没能腾出空位，请手动整理后再开始。";
                    StopAnglerLoop(message);
                    Main.NewText(message);
                    return;
                }
                anglerStep = AnglerStep.ResumeAfterUnload;
                anglerWait = 35;
                anglerStatus = "快速堆叠完成，继续渔夫任务。";
                WorldTeleportNotice(anglerStatus, 2500);
                return;
            }

            if (!HasRoom(player))
            {
                const string message = "背包又被装满，请手动整理后再开始。";
                StopAnglerLoop(message);
                Main.NewText(message);
                return;
            }
            if (Main.playerInventory)
            {
                Main.playerInventory = false;
                Main.ResetInventoryState();
            }
            if (Main.anglerQuestFinished || Main.anglerQuestItemNetIDs[Main.anglerQuest] != anglerFish)
            {
                anglerStep = AnglerStep.Visit;
                return;
            }
            if (anglerResumePond && ponds.IsUsable(player, anglerFish, anglerSpot) && EnterAnglerPond(player)) return;
            anglerStep = AnglerStep.FindPond;
        }

        private static void QuickStackAnglerItems(Player player)
        {
            var protectedItems = new List<Item>();
            try
            {
                ProtectAnglerSupplies(player.inventory, protectedItems);
                ProtectAnglerSupplies(player.bank4.item, protectedItems);
                QuickStacking.QuickStackToNearbyChests(player);
                SoundEngine.PlaySound(12);
            }
            finally
            {
                foreach (Item item in protectedItems) item.favorited = false;
            }
        }

        private static void ProtectAnglerSupplies(Item[] inventory, List<Item> protectedItems)
        {
            foreach (Item item in inventory)
            {
                if (item == null || item.IsAir || item.favorited || (item.bait <= 0 && !item.questItem)) continue;
                protectedItems.Add(item);
                item.favorited = true;
            }
        }

        private static void RetryAnglerPond(Player player,string reason)
        {
            FishingActive = false;
            fishRequiresCast = true;
            if (HasAnglerBobber(player,false)) player.RemoveAllFishingBobbers();
            ponds.RejectPond(anglerFish,anglerSpot);
            if (knownPonds.Remove(anglerFish)) AnglerPonds.Save(anglerPondPath,knownPonds);
            anglerStep = AnglerStep.FindPond;
            anglerStatus = reason;
            WorldTeleportNotice(reason,4500);
        }

        private static bool RefreshAnglerCast(Player player)
        {
            Vector2 origin = FishingCast.Origin(player);
            if (Vector2.DistanceSquared(origin, anglerCastOrigin) <= 1f) return true;
            Vector2 aim;
            if (!ponds.TryCastAt(player, anglerFish, anglerSpot, origin, out aim))
            {
                RetryAnglerPond(player,"当前站位无法把浮标抛进任务水域，正在找下一个钓点。");
                return false;
            }
            anglerCastOrigin = origin;
            fishingAim = aim;
            return true;
        }

        private static bool FindFixedAnglerPond(Player player,out AnglerPonds.Spot spot)
        {
            spot = default(AnglerPonds.Spot);
            if (anglerFixedPointsChecked) return false;
            anglerFixedPointsChecked = true;
            if (knownPonds.TryGetValue(anglerFish,out spot) && !ponds.IsRejectedPond(spot.Aim) &&
                ponds.IsUsable(player,anglerFish,spot)) return true;
            foreach (var entry in knownPonds)
            {
                if (entry.Key == anglerFish || ponds.IsRejectedPond(entry.Value.Aim) ||
                    !ponds.IsUsable(player,anglerFish,entry.Value)) continue;
                spot = entry.Value;
                return true;
            }
            return false;
        }

        private static bool HasAnglerBobber(Player player, bool wetOnly)
        {
            foreach (var bobber in Main.projectile)
                if (bobber != null && bobber.active && bobber.bobber && bobber.owner == player.whoAmI && (!wetOnly || bobber.wet))
                    return true;
            return false;
        }

        private static Projectile FindWetAnglerBobber(Player player)
        {
            foreach (var bobber in Main.projectile)
                if (bobber != null && bobber.active && bobber.bobber && bobber.owner == player.whoAmI &&
                    bobber.wet && bobber.ai[0] == 0f && Math.Abs(bobber.velocity.Y) < 0.2f)
                    return bobber;
            return null;
        }
    }
}
