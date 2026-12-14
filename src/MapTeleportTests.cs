using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static class MapTeleportTests
    {
        public static string[] Run()
        {
            var result=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);result.Add("PASS "+name);};
            var p=Main.LocalPlayer;Vector2 oldPosition=p.position,oldVelocity=p.velocity;
            bool oldMap=Main.mapFullscreen,oldEnabled=Runtime.MapTeleportEnabled;float oldGravity=p.gravDir;
            bool oldStoneSolid=Main.tileSolid[TileID.Stone];Main.tileSolid[TileID.Stone]=true;
            try
            {
                Main.mapFullscreen=true;Runtime.MapTeleportEnabled=true;p.gravDir=1;
                Vector2 origin=new Vector2(-213.75f,107.5f),foot=new Vector2(32*16,35*16),destination;string reason;
                foreach(float scale in new[]{0.6f,2.5f,8f,31.18f})
                {
                    Vector2 cursor=origin+foot*(scale/16);
                    check(Runtime.MapDestination(p,cursor,origin,scale,out destination,out reason)
                        && Vector2.DistanceSquared(destination,foot-new Vector2(p.width/2,p.height))<0.01f,
                        "map pan and zoom preserve the exact foot destination at scale "+scale);
                }
                Vector2 click=origin+foot*(2.5f/16);
                // Main.Map exploration data is deliberately not initialized here.
                check(Runtime.MapDestination(p,click,origin,2.5f,out destination,out reason),"unexplored destination does not require minimap exploration data");
                Tile obstacle=Main.tile[31,32];obstacle.type=TileID.Stone;obstacle.active(true);
                check(!Runtime.MapDestination(p,click,origin,2.5f,out destination,out reason) && reason.Contains("实心"),"full body collision rejects a block touching only the head-side of the target");
                Vector2 before=p.position;
                check(!Runtime.TryMapTeleport(click,origin,2.5f,out reason) && p.position==before && Main.mapFullscreen,"blocked map click preserves position and keeps the map open");
                obstacle.inActive(true);
                check(Runtime.MapDestination(p,click,origin,2.5f,out destination,out reason),"actuated non-solid blocks allow map teleport");
                obstacle.inActive(false);obstacle.active(false);
                var savedTile=Main.tile[32,33];Main.tile[32,33]=null;
                check(Runtime.MapDestination(p,click,origin,2.5f,out destination,out reason),"singleplayer empty tile cells do not falsely reject safe map destinations");
                var oldSections=Main.sectionManager;Main.sectionManager=new WorldSections(1,1);Main.netMode=1;
                check(!Runtime.MapDestination(p,click,origin,2.5f,out destination,out reason) && reason.Contains("未加载"),"multiplayer destination requires downloaded sections independently of map exploration");
                check(Runtime.MissingTeleportSections(foot).SequenceEqual(new[]{new Point(0,0)}),"client requests only the missing target section within world bounds");
                Main.sectionManager.SetSectionLoaded(0,0);
                check(Runtime.MapDestination(p,click,origin,2.5f,out destination,out reason) && Runtime.MissingTeleportSections(foot).Length==0,"downloaded multiplayer section permits empty cells and stops issuing requests");
                Main.netMode=0;Main.sectionManager=oldSections;Main.tile[32,33]=savedTile;
                // Packet serialization only: this isolated test never connects
                // to the user's running server or operates their live game.
                bool oldTerminating=Netplay.Connection.PendingTermination;Netplay.Connection.PendingTermination=true;
                if(NetMessage.buffer[256]==null)NetMessage.buffer[256]=new MessageBuffer();
                try
                {
                    Main.netMode=1;Main.sectionManager=new WorldSections(1,1);Main.mapFullscreen=true;
                    check(!Runtime.TryMapTeleport(click,origin,2.5f,out reason) && Runtime.MapTeleportPending && p.position==before,"unloaded multiplayer map target queues loading without moving the player");
                    byte[] packet=NetMessage.buffer[256].writeBuffer;
                    check(packet[2]==159 && BitConverter.ToUInt16(packet,0)==7 && BitConverter.ToUInt16(packet,3)==0 && BitConverter.ToUInt16(packet,5)==0,"queued loading serializes the native request-section packet with correct coordinates");
                    Runtime.UpdateMapTeleportRequest();check(Runtime.MapTeleportPending && p.position==before,"pending teleport waits for actual section data");
                    Main.mapFullscreen=false;Runtime.UpdateMapTeleportRequest();check(!Runtime.MapTeleportPending && p.position==before,"closing the map cancels queued teleport");
                    Main.mapFullscreen=true;Runtime.TryMapTeleport(click,origin,2.5f,out reason);
                    obstacle.active(true);Main.sectionManager.SetSectionLoaded(0,0);Runtime.UpdateMapTeleportRequest();
                    check(!Runtime.MapTeleportPending && p.position==before && Main.mapFullscreen,"download completion still rejects an obstructed destination");obstacle.active(false);
                    Main.sectionManager=new WorldSections(1,1);Runtime.TryMapTeleport(click,origin,2.5f,out reason);
                    Main.sectionManager.SetSectionLoaded(0,0);Runtime.UpdateMapTeleportRequest();
                    check(!Runtime.MapTeleportPending && !Main.mapFullscreen && Vector2.DistanceSquared(p.position,foot-new Vector2(p.width/2,p.height))<0.01f,"download completion rechecks collision then executes multiplayer teleport");
                    p.position=before;Main.mapFullscreen=true;Main.sectionManager=new WorldSections(1,1);Runtime.TryMapTeleport(click,origin,2.5f,out reason);
                    typeof(Runtime).GetField("pendingTeleportUntil",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,unchecked(Environment.TickCount-1));Runtime.UpdateMapTeleportRequest();
                    check(!Runtime.MapTeleportPending && p.position==before,"load timeout cancels pending teleport without changing position");
                }
                finally{Runtime.CancelMapTeleportRequest();Main.netMode=0;Main.sectionManager=oldSections;Netplay.Connection.PendingTermination=oldTerminating;}
                check(!Runtime.MapDestination(p,origin,origin,2.5f,out destination,out reason),"world edge is rejected before collision lookup");
                check(!Runtime.MapDestination(p,click,origin,0,out destination,out reason)
                    && !Runtime.MapDestination(p,new Vector2(Single.NaN,0),origin,2.5f,out destination,out reason),"invalid scale and nonfinite coordinates cannot teleport");
                p.gravDir=-1;
                check(Runtime.MapDestination(p,click,origin,2.5f,out destination,out reason) && Math.Abs(destination.Y-foot.Y)<0.01f,"reverse gravity anchors the correct side of the character at the cursor");p.gravDir=1;
                Runtime.CaptureMapTeleportClick(false);Runtime.CaptureMapTeleportClick(true);
                check(Runtime.TakeMapTeleportClick() && !Runtime.TakeMapTeleportClick(),"one right press is consumed once");
                Runtime.CaptureMapTeleportClick(true);check(!Runtime.TakeMapTeleportClick(),"holding right mouse does not repeat teleport");
                Main.mapFullscreen=false;Runtime.CaptureMapTeleportClick(false);Runtime.CaptureMapTeleportClick(true);Main.mapFullscreen=true;Runtime.CaptureMapTeleportClick(true);
                check(!Runtime.TakeMapTeleportClick(),"opening the map while right mouse is held does not teleport");Runtime.CaptureMapTeleportClick(false);
                Runtime.MapTeleportEnabled=false;
                check(!Runtime.TryMapTeleport(click,origin,2.5f,out reason) && p.position==before,"disabled map teleport cannot move the player");Runtime.MapTeleportEnabled=true;
                p.dead=true;check(!Runtime.TryMapTeleport(click,origin,2.5f,out reason),"dead player cannot use map teleport");p.dead=false;
                p.velocity=new Vector2(8,15);Runtime.FishingActive=true;
                check(Runtime.TryMapTeleport(click,origin,2.5f,out reason),"map click executes original Player.Teleport successfully");
                check(Vector2.DistanceSquared(p.position,foot-new Vector2(p.width/2,p.height))<0.01f
                    && p.velocity==Vector2.Zero && !Main.mapFullscreen && !Runtime.FishingActive
                    && p.fallStart==(int)(p.position.Y/16) && p.fallStart2==p.fallStart,
                    "successful teleport closes map, clears momentum and fall distance, and cancels fishing");
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-map-settings.ini");
                Runtime.MapTeleportEnabled=false;Runtime.Save();Runtime.MapTeleportEnabled=true;Runtime.Load();
                check(!Runtime.MapTeleportEnabled,"map teleport toggle persists across settings reload");
            }
            finally
            {
                Runtime.ConfigOverride=null;Main.mapFullscreen=oldMap;Runtime.MapTeleportEnabled=oldEnabled;
                p.position=oldPosition;p.velocity=oldVelocity;p.gravDir=oldGravity;p.dead=false;
                Main.tileSolid[TileID.Stone]=oldStoneSolid;
            }
            return result.ToArray();
        }
    }
}
