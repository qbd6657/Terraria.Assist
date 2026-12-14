using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static class MinimapTests
    {
        public static string[] Run()
        {
            var result=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);result.Add("PASS "+name);};
            Player p=Main.LocalPlayer;Vector2 oldPosition=p.position;bool oldMap=Main.mapFullscreen,oldMapEnabled=Main.mapEnabled,oldFeature=Runtime.MapTeleportEnabled,oldRight=Main.mouseRight;
            int oldStyle=Main.mapStyle,oldMode=Main.netMode;float oldMapScale=Main.MapScale;var oldSections=Main.sectionManager;
            var uiMatrix=typeof(Main).GetField("_uiScaleMatrix",BindingFlags.NonPublic|BindingFlags.Static);object oldUiMatrix=uiMatrix.GetValue(null);
            bool oldStoneSolid=Main.tileSolid[TileID.Stone];Main.tileSolid[TileID.Stone]=true;
            try
            {
                Main.gameMenu=false;Main.mapFullscreen=false;Main.mapEnabled=true;Main.mapStyle=1;Main.netMode=0;Main.ingameOptionsWindow=false;Runtime.MapTeleportEnabled=true;
                Rectangle clip=new Rectangle(100,100,240,240);Vector2 cursor=new Vector2(220,220),offset=new Vector2(100,100),foot;
                Vector2 expected=new Vector2(32*16,35*16);
                foreach(float scale in new[]{0.2f,0.5f,1f,2f,3f})
                {
                    Vector2 root=expected/16-(cursor-offset)/scale;
                    check(Runtime.MinimapFoot(cursor,root,offset,clip,scale,out foot) && Vector2.DistanceSquared(foot,expected)<0.001f,"minimap camera/zoom conversion hits exact target at scale "+scale);
                }
                check(!Runtime.MinimapFoot(new Vector2(104,200),Vector2.Zero,offset,clip,1,out foot)
                    && !Runtime.MinimapFoot(new Vector2(220,345),Vector2.Zero,offset,clip,1,out foot),"minimap frame and lower control buttons are excluded from teleport hits");
                check(!Runtime.MinimapFoot(cursor,Vector2.Zero,offset,clip,0,out foot),"invalid minimap zoom cannot produce a destination");
                uiMatrix.SetValue(null,Matrix.CreateScale(1.5f));Main.MapScale=0.5f;Runtime.RecordMinimapGeometry(Vector2.Zero,offset,clip,2);
                Vector2 raw=Vector2.Transform(cursor,Main.UIScaleMatrix*Matrix.CreateScale(Main.MapScale));Main.mouseRight=true;
                check(Runtime.SuppressMinimapRightClick((int)raw.X,(int)raw.Y,true) && !Main.mouseRight && !p.controlUseTile,"scaled minimap right-click suppresses simultaneous world interaction");
                Main.mouseRight=true;check(!Runtime.SuppressMinimapRightClick(1,1,true) && Main.mouseRight,"clicks outside the minimap retain native world controls");Main.MapScale=oldMapScale;
                Runtime.CaptureMapTeleportClick(false);Runtime.CaptureMapTeleportClick(true);check(Runtime.TakeMapTeleportClick(),"right-click edge capture also works with only the minimap open");
                Runtime.CaptureMapTeleportClick(true);check(!Runtime.TakeMapTeleportClick(),"holding minimap right-click cannot repeatedly teleport");Runtime.CaptureMapTeleportClick(false);
                Vector2 rootPosition=expected/16-(cursor-offset)/2;string reason;
                for(int x=30;x<=33;x++)for(int y=31;y<=35;y++)Main.tile[x,y]=new Tile();
                p.gravDir=1;p.dead=false;p.ghost=false;
                check(Runtime.TryMinimapTeleport(cursor,rootPosition,offset,clip,2,out reason)
                    && Vector2.DistanceSquared(p.position,expected-new Vector2(p.width/2,p.height))<0.01f && Main.mapStyle==1 && !Main.mapFullscreen,"minimap click executes teleport without opening or hiding the minimap");
                Vector2 before=p.position;Main.tile[31,32].type=TileID.Stone;Main.tile[31,32].active(true);
                check(!Runtime.TryMinimapTeleport(cursor,rootPosition,offset,clip,2,out reason) && reason.Contains("实心") && p.position==before,"minimap uses the same full-body obstruction checks as fullscreen map");Main.tile[31,32].active(false);
                Runtime.MapTeleportEnabled=false;check(!Runtime.TryMinimapTeleport(cursor,rootPosition,offset,clip,2,out reason),"disabling map teleport disables minimap teleport too");Runtime.MapTeleportEnabled=true;
                bool oldTerminating=Netplay.Connection.PendingTermination;Netplay.Connection.PendingTermination=true;
                if(NetMessage.buffer[256]==null)NetMessage.buffer[256]=new MessageBuffer();
                try
                {
                    Main.netMode=1;Main.sectionManager=new WorldSections(1,1);
                    check(!Runtime.TryMinimapTeleport(cursor,rootPosition,offset,clip,2,out reason) && Runtime.MapTeleportPending,"minimap requests missing multiplayer terrain without requiring fullscreen map");
                    Runtime.UpdateMapTeleportRequest();check(Runtime.MapTeleportPending,"minimap pending request remains active while fullscreen map is closed");
                    Main.mapStyle=0;Runtime.UpdateMapTeleportRequest();check(!Runtime.MapTeleportPending,"hiding the minimap cancels its pending teleport");Main.mapStyle=1;
                    Runtime.TryMinimapTeleport(cursor,rootPosition,offset,clip,2,out reason);Main.sectionManager.SetSectionLoaded(0,0);Runtime.UpdateMapTeleportRequest();
                    check(!Runtime.MapTeleportPending && !Main.mapFullscreen && Main.mapStyle==1,"minimap multiplayer loading completes into teleport while preserving the minimap view");
                }
                finally{Netplay.Connection.PendingTermination=oldTerminating;}
            }
            finally
            {
                Runtime.CancelMapTeleportRequest();Main.netMode=oldMode;Main.sectionManager=oldSections;
                Main.mapFullscreen=oldMap;Main.mapEnabled=oldMapEnabled;Main.mapStyle=oldStyle;Main.MapScale=oldMapScale;uiMatrix.SetValue(null,oldUiMatrix);Main.mouseRight=oldRight;
                Runtime.MapTeleportEnabled=oldFeature;Main.tileSolid[TileID.Stone]=oldStoneSolid;p.position=oldPosition;
            }
            return result.ToArray();
        }
    }
}
