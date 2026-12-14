using Terraria;
using Terraria.Map;
using Terraria.Testing;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        private static WorldMap revealRequestedMap;
        public static bool MapRevealRunning {get{return revealRequestedMap!=null && object.ReferenceEquals(revealRequestedMap,Main.Map) && DebugOptions.unlockMap==1;}}
        public static bool RevealCurrentMap()
        {
            if(!Playable() || Main.netMode==2 || Main.Map==null || Main.sectionManager==null || !Main.mapEnabled || Main.loadMap || WorldGen.generatingWorld)return false;
            if(MapRevealRunning)return true;
            // The original draw loop unlocks and renders sections within its existing time budget.
            // It keeps native map coordinates, colours, black borders, saving and client load checks.
            revealRequestedMap=Main.Map;Main.sectionManager.ClearMapDraw();DebugOptions.unlockMap=1;return true;
        }
        public static void UpdateMapRevealRequest()
        {
            if(revealRequestedMap==null)return;
            if(Main.gameMenu || !object.ReferenceEquals(revealRequestedMap,Main.Map) || Main.netMode==2)
            {if(DebugOptions.unlockMap==1)DebugOptions.unlockMap=0;revealRequestedMap=null;}
            else if(DebugOptions.unlockMap!=1)revealRequestedMap=null;
        }
    }
}
