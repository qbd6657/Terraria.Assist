using Terraria;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool UnlimitedAnglerQuestsEnabled = true;

        public static void PrepareAnglerQuest()
        {
            // A saved world may already have a completed daily quest.
            if (UnlimitedAnglerQuestsEnabled && Main.netMode == 0 &&
                (Main.anglerQuestFinished || Main.anglerWhoFinishedToday.Contains(Main.LocalPlayer.name)))
                Main.AnglerQuestSwap();
        }

        public static void AfterAnglerQuestTurnIn()
        {
            // The reward and achievement have already been processed by the game.
            if (UnlimitedAnglerQuestsEnabled && Main.netMode == 0) Main.AnglerQuestSwap();
        }

        private static string AnglerCharacterCountLabel()
        {
            var player = Main.LocalPlayer;
            if (Main.gameMenu || player == null) return "进入游戏后显示角色总次数。";
            return "当前角色已完成渔夫任务：" + player.anglerQuestsFinished + " 次";
        }
    }
}
