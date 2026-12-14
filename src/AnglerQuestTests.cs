using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using Terraria;
using Terraria.Achievements;
using Terraria.GameContent.Achievements;
using Terraria.GameContent.UI;
using Terraria.ID;
using Terraria.IO;

namespace TerrariaAssist
{
    public static class AnglerQuestTests
    {
        public static string[] Run()
        {
            var results = new List<string>();
            Action<bool, string> check = (ok, name) => {
                if (!ok) throw new Exception("FAIL " + name);
                results.Add("PASS " + name);
            };
            var oldWorld = Main.ActiveWorldFileData;
            var oldPlayer = Main.LocalPlayer;
            var oldNpc = Main.npc[0];
            var oldInstance = Main.instance;
            var oldFinishedPlayers = Main.anglerWhoFinishedToday;
            int oldQuest = Main.anglerQuest, oldMode = Main.netMode;
            int oldCorner = Main.npcChatCornerItem;
            string oldChat = Main.npcChatText, oldConfig = Runtime.ConfigOverride;
            bool oldFinished = Main.anglerQuestFinished, oldMenu = Main.gameMenu, oldDedicated = Main.dedServ;
            bool oldShowText = Main.showItemText, oldEnabled = Runtime.UnlimitedAnglerQuestsEnabled;
            string fixture = Path.Combine(AssistTests.FixturePath("fixtures"), "terraria-assist-angler-" + Guid.NewGuid().ToString("N"));
            var world = new WorldFileData(Path.Combine(fixture, "world.wld"), false);
            var player = new Player { whoAmI = Main.myPlayer, name = "Angler fixture", active = true, anglerQuestsFinished = 3 };
            typeof(Player).GetProperty("talkNPC").SetValue(player, 0, null);
            try
            {
                Main.ActiveWorldFileData = world;
                Main.netMode = 0;
                Main.gameMenu = Main.showItemText = false;
                Main.dedServ = true;
                Main.player[Main.myPlayer] = player;
                Main.npc[0] = new NPC { type = NPCID.Angler, active = true };
                Main.instance = (Main)FormatterServices.GetUninitializedObject(typeof(Main));
                var achievements = new AchievementManager();
                typeof(Main).GetField("_achievements", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(Main.instance, achievements);
                string[] achievementNames = { "SERVANT_IN_TRAINING", "GOOD_LITTLE_SLAVE", "TROUT_MONKEY", "FAST_AND_FISHIOUS", "SUPREME_HELPER_MINION" };
                foreach (string name in achievementNames)
                {
                    var achievement = new Achievement(name);
                    // Avoid saving an achievement file from this in-memory fixture.
                    var condition = name == achievementNames[0] ? CustomFlagCondition.Create("Finish") : CustomIntCondition.Create("Finish", 200);
                    if (name == achievementNames[0]) condition.Complete();
                    achievement.AddCondition(condition);
                    achievements.Register(achievement);
                }
                Runtime.ConfigOverride = Path.Combine(fixture, "assist-settings.ini");
                Main.anglerWhoFinishedToday = new List<string> { player.name };
                Main.anglerQuestFinished = true;
                Runtime.UnlimitedAnglerQuestsEnabled = true;
                var characterLabel = typeof(Runtime).GetMethod("AnglerCharacterCountLabel", BindingFlags.Static | BindingFlags.NonPublic);
                check((string)characterLabel.Invoke(null, null) == "当前角色已完成渔夫任务：3 次",
                    "angler count already includes the character's historical quests");
                Main.NPCChatText_DoAnglerQuest();
                check(!Main.anglerQuestFinished && Main.anglerWhoFinishedToday.Count == 0 &&
                    Main.npcChatCornerItem == Main.anglerQuestItemNetIDs[Main.anglerQuest] && player.anglerQuestsFinished == 3,
                    "angler resumes a previously completed day without counting a dialog");

                for (int count = 1; count <= 2; count++)
                {
                    int fish = Main.anglerQuestItemNetIDs[Main.anglerQuest];
                    player.inventory[0].SetDefaults(fish);
                    player.inventory[0].stack = 2;
                    Main.NPCChatText_DoAnglerQuest();
                    check(player.inventory[0].type == fish && player.inventory[0].stack == 1 &&
                        player.anglerQuestsFinished == count + 3 && !Main.anglerQuestFinished,
                        "native angler turn-in " + count + " consumes one fish and opens the next quest the same day");
                }
                check(player.HasItem(2428) && ((CustomIntCondition)achievements.GetCondition(achievementNames[1], "Finish")).Value == 2,
                    "native milestone reward and achievements still advance");
                player.inventory[0].TurnToAir();
                int nextFish = Main.anglerQuestItemNetIDs[Main.anglerQuest];
                Main.NPCChatText_DoAnglerQuest();
                check(Main.npcChatCornerItem == nextFish && player.anglerQuestsFinished == 5, "angler shows the next quest without adding a completion");

                CheckAutomatedConversation(player,nextFish,check);

                Main.ActiveWorldFileData = new WorldFileData(Path.Combine(fixture, "another.wld"), false) { UniqueId = Guid.NewGuid() };
                check((string)characterLabel.Invoke(null, null) == "当前角色已完成渔夫任务：5 次",
                    "angler counter follows the same character across worlds");
                Runtime.UnlimitedAnglerQuestsEnabled = false;
                player.inventory[0].SetDefaults(nextFish);
                player.inventory[0].stack = 2;
                Main.NPCChatText_DoAnglerQuest();
                Main.NPCChatText_DoAnglerQuest();
                check(Main.anglerQuestFinished && player.anglerQuestsFinished == 6 && player.inventory[0].stack == 1 &&
                    (string)characterLabel.Invoke(null, null) == "当前角色已完成渔夫任务：6 次",
                    "disabled switch retains the vanilla daily cap and the display updates after turn-in");
                Main.player[Main.myPlayer] = new Player { whoAmI = Main.myPlayer, anglerQuestsFinished = 19 };
                check((string)characterLabel.Invoke(null, null) == "当前角色已完成渔夫任务：19 次",
                    "angler counter reads the newly selected character");
                Main.player[Main.myPlayer] = player;

                Runtime.Save();
                Runtime.UnlimitedAnglerQuestsEnabled = true;
                Runtime.Load();
                check(!Runtime.UnlimitedAnglerQuestsEnabled, "angler quest switch persists in the existing settings");
                Runtime.UnlimitedAnglerQuestsEnabled = true;
                foreach (int mode in new[] { 1, 2 })
                {
                    Main.netMode = mode;
                    Main.NPCChatText_DoAnglerQuest();
                    Runtime.AfterAnglerQuestTurnIn();
                    check(Main.anglerQuestFinished && player.anglerQuestsFinished == 6, "network mode " + mode + " leaves the daily angler limit untouched");
                }
            }
            finally
            {
                Main.ActiveWorldFileData = oldWorld;
                Main.player[Main.myPlayer] = oldPlayer;
                Main.npc[0] = oldNpc;
                Main.instance = oldInstance;
                Main.anglerWhoFinishedToday = oldFinishedPlayers;
                Main.anglerQuest = oldQuest;
                Main.anglerQuestFinished = oldFinished;
                Main.npcChatCornerItem = oldCorner;
                Main.npcChatText = oldChat;
                Main.netMode = oldMode;
                Main.gameMenu = oldMenu;
                Main.dedServ = oldDedicated;
                Main.showItemText = oldShowText;
                Runtime.UnlimitedAnglerQuestsEnabled = oldEnabled;
                Runtime.ConfigOverride = oldConfig;
            }
            return results.ToArray();
        }

        private static void CheckAutomatedConversation(Player player,int fish,Action<bool,string> check)
        {
            const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
            var runtime=typeof(Runtime);
            var phase=runtime.GetField("anglerStep",flags);
            var actor=runtime.GetField("anglerPlayer",flags);
            var world=runtime.GetField("anglerWorld",flags);
            var wait=runtime.GetField("anglerWait",flags);
            var conversation=runtime.GetMethod("UpdateAnglerConversation",flags);
            var portrait=typeof(Main).GetField("_newChatPanel",BindingFlags.Instance|BindingFlags.NonPublic);
            portrait.SetValue(Main.instance,new NPCChatPanel());
            actor.SetValue(null,player);world.SetValue(null,Main.ActiveWorldFileData);
            runtime.GetField("anglerNpc",flags).SetValue(null,0);
            runtime.GetField("anglerHeldRod",flags).SetValue(null,player.HeldItem.type);
            runtime.GetField("anglerQuestsBefore",flags).SetValue(null,player.anglerQuestsFinished);
            runtime.GetField("anglerTurningIn",flags).SetValue(null,false);
            try
            {
                // Exercise the task-button response after the native greeting has opened.
                Main.npc[0].life=100;
                Main.npcChatCornerItem=0;
                Main.npcChatText="Angler greeting";
                phase.SetValue(null,Enum.Parse(phase.FieldType,"Talk"));
                wait.SetValue(null,2);
                conversation.Invoke(null,new object[]{player});
                check(phase.GetValue(null).ToString()=="QuestReply" && Main.npcChatCornerItem==fish &&
                    player.talkNPC==0 && !String.IsNullOrEmpty(Main.npcChatText),
                    "automation leaves the native task reply visible after invoking the quest button");
                check((int)wait.GetValue(null)==90,"automation reserves time to read the native quest reply");
                conversation.Invoke(null,new object[]{player});
                check(phase.GetValue(null).ToString()=="FindPond" && player.talkNPC==-1 &&
                    (int)runtime.GetField("anglerFish",flags).GetValue(null)==fish,
                    "only a confirmed native task reply enters the pond selection stage");
            }
            finally
            {
                phase.SetValue(null,Enum.Parse(phase.FieldType,"Idle"));
                actor.SetValue(null,null);world.SetValue(null,null);wait.SetValue(null,0);
                runtime.GetField("ponds",flags).SetValue(null,null);
                typeof(Player).GetProperty("talkNPC").SetValue(player,0,null);
            }
        }
    }
}
