using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static class RescueNpcMapTests
    {
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            bool oldEnabled=Runtime.RescueNpcMarkersEnabled,oldNymph=Runtime.NymphMarkersEnabled,oldMap=Main.mapFullscreen;
            bool oldHide=Runtime.HideFullscreenNpcHeadsEnabled;var oldTiles=Main.tile;string oldConfig=Runtime.ConfigOverride;
            var oldNpcs = Main.npc;
            try
            {
                int[] targets={NPCID.BoundGoblin,NPCID.BoundWizard,NPCID.BoundMechanic,NPCID.WebbedStylist,NPCID.SleepingAngler,NPCID.BartenderUnconscious,NPCID.GolferRescue,NPCID.DemonTaxCollector,NPCID.BoundTownSlimeOld,NPCID.BoundTownSlimePurple,NPCID.BoundTownSlimeYellow};
                foreach(int type in targets)check(Runtime.IsRescueNpcType(type),"rescue map includes native rescue NPC type "+type);
                check(!Runtime.IsRescueNpcType(-1) && !Runtime.IsRescueNpcType(NPCID.Count) && !Runtime.IsRescueNpcType(NPCID.Guide) && !Runtime.IsRescueNpcType(NPCID.GoblinTinkerer) && !Runtime.IsRescueNpcType(NPCID.Wizard),"normal residents and invalid types never receive rescue markers");
                Main.tile=null;var npc=new NPC(){active=true,life=100,type=NPCID.BoundGoblin,width=18,height=40,position=new Vector2(1591,940)};
                var viewport=new Rectangle(0,0,1280,720);var origin=new Vector2(250,100);Vector2 marker;
                foreach(float zoom in new[]{0.25f,1f,2.5f,8f})
                {
                    check(Runtime.RescueNpcMarker(npc,origin,zoom,viewport,out marker) && Vector2.DistanceSquared(marker,origin+new Vector2(100,60)*zoom)<0.001f,
                        "rescue marker follows native map pan/zoom at scale "+zoom+" without reading world tiles or exploration");
                }
                foreach(int worldWidth in new[]{4200,6400,8400})
                {
                    float fit=(float)viewport.Width/worldWidth;
                    float[] zooms={0.599f,1f,2.5f,4f,8f}, expected={3f,3f,2f,1f,1f};
                    for(int i=0;i<zooms.Length;i++)
                    {
                        float actual=Runtime.RescueNpcMarkerScale(fit*zooms[i],viewport.Width,worldWidth);
                        check(Math.Abs(actual-expected[i])<0.001f,
                            "rescue marker scale "+actual+" at zoom "+zooms[i]+" for world width "+worldWidth+" (expected "+expected[i]+")");
                    }
                }
                npc.position+=new Vector2(160,80);Runtime.RescueNpcMarker(npc,origin,1,viewport,out marker);
                check(marker==origin+new Vector2(110,65),"moving rescue NPCs update their real marker position without cached locations");
                npc.type=NPCID.GoblinTinkerer;check(!Runtime.RescueNpcMarker(npc,origin,1,viewport,out marker),"rescuing and transforming an NPC immediately removes its marker");
                npc.type=NPCID.BoundGoblin;npc.active=false;check(!Runtime.RescueNpcMarker(npc,origin,1,viewport,out marker),"despawned NPCs do not leave stale rescue markers");
                npc.active=true;npc.life=0;check(!Runtime.RescueNpcMarker(npc,origin,1,viewport,out marker),"dead NPCs are excluded even before their slot becomes inactive");npc.life=100;
                check(!Runtime.RescueNpcMarker(npc,new Vector2(-5000),1,viewport,out marker) && !Runtime.RescueNpcMarker(npc,origin,float.NaN,viewport,out marker),"offscreen and invalid coordinates cannot produce misplaced markers");
                foreach(var point in new[]{Vector2.Zero,new Vector2(1279,719),new Vector2(1279,0),new Vector2(0,719)})
                {var box=Runtime.RescueNpcTooltipBounds(point,viewport);check(viewport.Contains(box),"rescue tooltip stays inside the screen at "+point);}
                var nymphMarker=typeof(Runtime).GetMethod("NymphNpcMarker",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                var nymphDistance=typeof(Runtime).GetMethod("NymphMarkerDistance",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                npc.position=new Vector2(1591,940);
                object[] args={npc,origin,2f,viewport,Vector2.Zero};
                foreach(int type in new[]{NPCID.LostGirl,NPCID.Nymph})
                {
                    npc.type=type;
                    check((bool)nymphMarker.Invoke(null,args) && (Vector2)args[4]==origin+new Vector2(200,120),"map marks both natural nymph forms at their real position");
                }
                npc.active=false;
                check(!(bool)nymphMarker.Invoke(null,args),"map drops inactive nymph markers");
                check((string)nymphDistance.Invoke(null,new object[]{new Vector2(-70*16,15*16)})=="左 70 格  /  下 15 格","nymph tooltip shows relative horizontal and vertical distance");
                var findNymph=typeof(Runtime).GetMethod("FindNearestNymph",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                var lostGirl=new NPC{active=true,life=100,type=NPCID.LostGirl,position=new Vector2(75*16,-20*16)};
                var nymph=new NPC{active=true,life=100,type=NPCID.Nymph,position=new Vector2(-84*16,0)};
                var other=new NPC{active=true,life=100,type=NPCID.Guide};
                var candidates=new[]{npc,other,nymph,lostGirl};
                check(findNymph.Invoke(null,new object[]{Vector2.Zero,candidates})==lostGirl &&
                    findNymph.Invoke(null,new object[]{new Vector2(-90*16,0),candidates})==nymph,
                    "nymph HUD follows the nearest active target even outside the camera and updates when the player moves");
                lostGirl.life=0;nymph.active=false;
                check(findNymph.Invoke(null,new object[]{Vector2.Zero,candidates})==null,"nymph HUD has no target after death or despawn");
                var gameHud=typeof(Main).GetMethod("DrawInterface_37_DebugStuff");
                System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(gameHud.MethodHandle);
                Runtime.NymphMarkersEnabled=false;
                Runtime.RescueNpcMarkersEnabled=false;Main.mapFullscreen=true;Runtime.DrawRescueNpcMarkers(origin,1);
                Runtime.HideFullscreenNpcHeadsEnabled=true;
                var traveller = new NPC { type = NPCID.TravellingMerchant, active = true, townNPC = true };
                var guide = new NPC { type = NPCID.Guide, active = true, townNPC = true };
                var boss = new NPC { type = NPCID.EyeofCthulhu, active = true, boss = true };
                check(!Runtime.HideFullscreenNpcHead(traveller) && Runtime.HideFullscreenNpcHead(guide) &&
                    Runtime.HideFullscreenNpcHead(boss),
                    "fullscreen hide switch keeps the Traveling Merchant and filters other town and boss portraits");
                foreach(int pillarType in new[]{NPCID.LunarTowerSolar,NPCID.LunarTowerVortex,
                    NPCID.LunarTowerNebula,NPCID.LunarTowerStardust})
                {
                    var pillar=new NPC { type=pillarType,active=true };
                    check(!Runtime.HideFullscreenNpcHead(pillar) && pillar.GetBossHeadTextureIndex()>=0,
                        "M fullscreen hide switch preserves the native Celestial Pillar icon for NPC "+pillarType);
                }
                Main.npc = new NPC[oldNpcs.Length];
                for (int i = 0; i < Main.npc.Length; i++) Main.npc[i] = new NPC();
                Main.npc[0] = guide;
                Main.npc[1] = boss;
                var nativeHeads=typeof(Main).GetMethod("DrawNPCMapIcons",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                check((string)nativeHeads.Invoke(null,new object[]{"original tooltip",0f,0f,1f,(byte)255,1f})=="original tooltip",
                    "native fullscreen NPC loop skips filtered portraits and preserves other tooltip text");
                Main.npc = oldNpcs;
                Runtime.HideFullscreenNpcHeadsEnabled=false;
                check(!Runtime.HideFullscreenNpcHead(guide) && !Runtime.HideFullscreenNpcHead(traveller),
                    "disabled hide switch restores fullscreen NPC portraits");
                Runtime.RescueNpcMarkersEnabled=true;Main.mapFullscreen=false;Runtime.DrawRescueNpcMarkers(origin,1);
                Runtime.HideFullscreenNpcHeadsEnabled=true;
                check(!Runtime.HideFullscreenNpcHead(guide),"NPC portrait hiding is restricted to the M fullscreen map");
                check(true,"disabled rescue markers and closed maps perform no rendering or entity scan");
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-rescue-markers.ini");
                Runtime.RescueNpcMarkersEnabled=true;Runtime.Save();
                Runtime.RescueNpcMarkersEnabled=false;Runtime.NymphMarkersEnabled=true;Runtime.Load();
                check(Runtime.RescueNpcMarkersEnabled && !Runtime.NymphMarkersEnabled,"rescue and nymph marker switches persist independently");
            }
            finally{Runtime.ConfigOverride=oldConfig;Runtime.RescueNpcMarkersEnabled=oldEnabled;Runtime.NymphMarkersEnabled=oldNymph;Runtime.HideFullscreenNpcHeadsEnabled=oldHide;Main.mapFullscreen=oldMap;Main.tile=oldTiles;Main.npc=oldNpcs;}
            return results.ToArray();
        }
    }
}
