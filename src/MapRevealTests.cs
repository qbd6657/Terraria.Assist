using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Map;
using Terraria.Testing;

namespace TerrariaAssist
{
    public static class MapRevealTests
    {
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            var oldMap=Main.Map;var oldSections=Main.sectionManager;var oldTiles=Main.tile;var oldPlayer=Main.LocalPlayer;
            bool oldMenu=Main.gameMenu,oldEnabled=Main.mapEnabled,oldLoad=Main.loadMap,oldGenerating=WorldGen.generatingWorld;
            int oldMode=Main.netMode,oldX=Main.maxTilesX,oldY=Main.maxTilesY,oldUnlock=DebugOptions.unlockMap;
            var p=new Player(){active=true,whoAmI=Main.myPlayer,position=new Vector2(200*16,150*16)};Main.player[Main.myPlayer]=p;
            try
            {
                Main.gameMenu=false;Main.mapEnabled=true;Main.loadMap=false;WorldGen.generatingWorld=false;Main.netMode=0;
                Main.maxTilesX=400;Main.maxTilesY=300;Main.Map=new WorldMap(400,300);Main.sectionManager=new WorldSections(2,2);Main.sectionManager.SetAllSectionsLoaded();
                Main.tile=new Tile[400,300];for(int x=0;x<400;x++)for(int y=0;y<300;y++){Main.tile[x,y]=new Tile(){type=TileID.Stone};Main.tile[x,y].active(true);}
                MapHelper.Initialize();
                check(Runtime.RevealCurrentMap() && Runtime.MapRevealRunning && DebugOptions.unlockMap==1,"map reveal schedules the original section-based unlock process");
                check(Main.Map[100,100].Light==0 && Main.Map[300,200].Light==0,"requesting reveal performs no immediate full-world tile loop");
                int sx,sy;var seen=new HashSet<int>();
                check(Main.sectionManager.GetNextMapDraw(p.position,out sx,out sy),"native map queue yields the first section");
                seen.Add(sx+sy*2);Main.Map.UnlockMapSection(sx,sy);
                check(Runtime.RevealCurrentMap(),"repeated clicks leave the current reveal job running");
                while(Main.sectionManager.GetNextMapDraw(p.position,out sx,out sy))
                {if(!seen.Add(sx+sy*2))throw new Exception("Map reveal restarted an already processed section");if(Main.sectionManager.SectionLoaded(sx,sy))Main.Map.UnlockMapSection(sx,sy);}
                check(seen.Count==4 && Main.Map[100,100].Light==255 && Main.Map[300,200].Light==255,"native singleplayer reveal lights all sections without restarting completed work");
                check(Main.Map[39,100].Light==0 && Main.Map[40,100].Light==255 && Main.Map[359,200].Light==255 && Main.Map[360,200].Light==0,"map reveal preserves the original 40-tile black world boundary");
                check(Main.tile[100,100].active() && Main.tile[100,100].type==TileID.Stone && Main.tile[100,100].wall==0,"revealing map colours never edits actual terrain or walls");
                DebugOptions.unlockMap=0;Runtime.UpdateMapRevealRequest();
                check(!Runtime.MapRevealRunning && Main.Map[100,100].Light==255,"finishing reveal preserves the explored map state for native saving");
                Main.netMode=1;Main.Map=new WorldMap(400,300);Main.sectionManager=new WorldSections(2,2);Main.sectionManager.SetSectionLoaded(0,0);
                Runtime.RevealCurrentMap();
                while(Main.sectionManager.GetNextMapDraw(p.position,out sx,out sy))if(Main.sectionManager.SectionLoaded(sx,sy))Main.Map.UnlockMapSection(sx,sy);
                check(Main.Map[100,100].Light==255 && Main.Map[300,200].Light==0 && !Main.sectionManager.SectionLoaded(1,1),"multiplayer reveal only lights already loaded sections and never fabricates remote terrain");
                Main.Map=new WorldMap(400,300);Runtime.UpdateMapRevealRequest();check(!Runtime.MapRevealRunning && DebugOptions.unlockMap==0,"changing worlds cancels a pending unlock before it affects the next map");
                Runtime.RevealCurrentMap();Main.gameMenu=true;Runtime.UpdateMapRevealRequest();check(!Runtime.MapRevealRunning && DebugOptions.unlockMap==0 && !Runtime.RevealCurrentMap(),"leaving the world cancels pending reveal and menu activation is rejected");Main.gameMenu=false;
                Main.loadMap=true;check(!Runtime.RevealCurrentMap(),"map reveal waits for native map loading to finish");Main.loadMap=false;
                Main.mapEnabled=false;check(!Runtime.RevealCurrentMap(),"map reveal respects the native map-enabled setting");Main.mapEnabled=true;
                Main.netMode=2;check(!Runtime.RevealCurrentMap(),"dedicated servers cannot start a client map-reveal job");
            }
            finally
            {
                Main.gameMenu=true;Runtime.UpdateMapRevealRequest();Main.Map=oldMap;Main.sectionManager=oldSections;Main.tile=oldTiles;Main.player[Main.myPlayer]=oldPlayer;
                Main.gameMenu=oldMenu;Main.mapEnabled=oldEnabled;Main.loadMap=oldLoad;WorldGen.generatingWorld=oldGenerating;Main.netMode=oldMode;Main.maxTilesX=oldX;Main.maxTilesY=oldY;DebugOptions.unlockMap=oldUnlock;
            }
            return results.ToArray();
        }
    }
}
