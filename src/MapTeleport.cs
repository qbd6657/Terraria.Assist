using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Capture;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool MapTeleportEnabled=true;
        private static bool lastMapRightDown,mapRightPressed;
        private static string mapTeleportNotice;
        private static int mapTeleportNoticeUntil;
        private static bool mapTeleportPending;
        private static Vector2 pendingTeleportFoot;
        private static int pendingTeleportWorld,pendingTeleportUntil;
        private static Point[] pendingTeleportSections;
        private static int pendingTeleportContext; // 0 fullscreen map, 1 minimap, 2 gameplay view.
        public static bool MapTeleportPending {get{return mapTeleportPending;}}

        // Edge-triggered input prevents held right-clicks or opening the map while
        // right-click is already held from issuing repeated teleports.
        public static void CaptureMapTeleportClick(bool down)
        {
            mapRightPressed=down && !lastMapRightDown && (Main.mapFullscreen || (Main.mapEnabled && Main.mapStyle==1)) && !Main.gameMenu;
            lastMapRightDown=down;
        }
        public static bool TakeMapTeleportClick()
        {
            bool result=mapRightPressed;mapRightPressed=false;return result;
        }
        public static bool MapDestination(Player player,Vector2 cursor,Vector2 mapOrigin,float scale,out Vector2 destination,out string reason)
        {
            destination=Vector2.Zero;reason="无法传送：目标位置无效";
            if(player==null || scale<=0 || Single.IsNaN(scale) || Single.IsInfinity(scale))return false;
            Vector2 world=(cursor-mapOrigin)*(16f/scale);
            if(Single.IsNaN(world.X) || Single.IsNaN(world.Y) || Single.IsInfinity(world.X) || Single.IsInfinity(world.Y))return false;
            destination=world-new Vector2(player.width/2,player.gravDir==1f?player.height:0);
            // Match the playable map bounds; SolidCollision omits the bottom
            // forty tile rows, so exclude that engine-reserved region explicitly.
            if(destination.X<160 || destination.Y<160 || destination.X+player.width>(Main.maxTilesX-10)*16f
                || destination.Y+player.height>(Main.maxTilesY-40)*16f)
            {reason="无法传送：目标超出世界安全边界";return false;}
            if(!MapTerrainReady(player,destination))
            {reason="无法传送：目标区域尚未加载";return false;}
            if(Collision.SolidCollision(destination,player.width,player.height))
            {reason="无法传送：目标有实心方块或空间不足";return false;}
            reason=null;return true;
        }
        public static bool MapTerrainReady(Player player,Vector2 destination)
        {
            if(Main.tile==null)return false;
            int left=(int)(destination.X/16),right=(int)Math.Ceiling((destination.X+player.width)/16f)-1;
            int top=(int)(destination.Y/16),bottom=(int)Math.Ceiling((destination.Y+player.height)/16f)-1;
            if(left<0 || top<0 || right>=Main.tile.GetLength(0) || bottom>=Main.tile.GetLength(1))return false;
            // Map exploration survives a reconnect; client tile sections do not.
            // Use the engine's section state, rather than individual null cells.
            if(Main.netMode==1)
                return Main.sectionManager!=null && Main.sectionManager.TileLoaded(left,top)
                    && Main.sectionManager.TileLoaded(right,top) && Main.sectionManager.TileLoaded(left,bottom)
                    && Main.sectionManager.TileLoaded(right,bottom);
            return true;
        }
        public static Point[] MissingTeleportSections(Vector2 foot)
        {
            int sx=Netplay.GetSectionX((int)foot.X/16),sy=Netplay.GetSectionY((int)foot.Y/16);
            int width=(Main.maxTilesX+199)/200,height=(Main.maxTilesY+149)/150;
            var missing=new List<Point>(9);
            for(int x=Math.Max(0,sx-1);x<=Math.Min(width-1,sx+1);x++)
                for(int y=Math.Max(0,sy-1);y<=Math.Min(height-1,sy+1);y++)
                    if(Main.sectionManager==null || !Main.sectionManager.SectionLoaded(x,y))missing.Add(new Point(x,y));
            return missing.ToArray();
        }
        public static void CancelMapTeleportRequest()
        {if(mapTeleportPending && pendingTeleportContext==2)worldTeleportNotice=null;mapTeleportPending=false;pendingTeleportSections=null;}
        private static void RequestMapTeleport(Vector2 foot,int context)
        {
            if(mapTeleportPending && pendingTeleportContext==context && pendingTeleportWorld==Main.worldID && Vector2.DistanceSquared(foot,pendingTeleportFoot)<1)return;
            pendingTeleportContext=context;
            pendingTeleportFoot=foot;pendingTeleportWorld=Main.worldID;
            pendingTeleportUntil=unchecked(Environment.TickCount+10000);
            pendingTeleportSections=MissingTeleportSections(foot);mapTeleportPending=true;
            foreach(Point section in pendingTeleportSections)
                NetMessage.SendData(159,-1,-1,null,section.X,section.Y);
        }
        private static void MapNotice(string text,int milliseconds)
        {mapTeleportNotice=text;mapTeleportNoticeUntil=unchecked(Environment.TickCount+milliseconds);}
        public static void UpdateMapTeleportRequest()
        {
            if(!mapTeleportPending)return;
            if(!TeleportFeatureEnabled(pendingTeleportContext) || Main.gameMenu || Main.netMode!=1 || !TeleportContextActive(pendingTeleportContext)
                || pendingTeleportWorld!=Main.worldID || !Playable() || Main.LocalPlayer.ghost)
            {if(pendingTeleportContext==2)worldTeleportNotice=null;CancelMapTeleportRequest();mapTeleportNotice=null;return;}
            if(unchecked(Environment.TickCount-pendingTeleportUntil)>=0)
            {int context=pendingTeleportContext;CancelMapTeleportRequest();TeleportNotice("无法传送：目标区域加载超时，请重试",2600,context);return;}
            foreach(Point section in pendingTeleportSections)
                if(Main.sectionManager==null || !Main.sectionManager.SectionLoaded(section.X,section.Y))return;
            Player player=Main.LocalPlayer;Vector2 destination;string reason;
            Vector2 foot=pendingTeleportFoot;int mode=pendingTeleportContext;CancelMapTeleportRequest();
            if(!MapDestination(player,foot,Vector2.Zero,16,out destination,out reason))
            {TeleportNotice(reason,2600,mode);return;}
            if(!TryMapTeleportCore(foot,Vector2.Zero,16,mode,out reason))TeleportNotice(reason,2600,mode);
        }
        public static bool TryMapTeleport(Vector2 cursor,Vector2 mapOrigin,float scale,out string reason)
        {return TryMapTeleportCore(cursor,mapOrigin,scale,0,out reason);}
        private static bool MapTeleportContext(bool mini)
        {return TeleportContextActive(mini?1:0);}
        private static bool TeleportFeatureEnabled(int context)
        {return context==2?WorldTeleportEnabled:MapTeleportEnabled;}
        private static bool TeleportContextActive(int context)
        {return context==2?WorldTeleportContext():context==1?!Main.mapFullscreen && Main.mapEnabled && Main.mapStyle==1:Main.mapFullscreen;}
        private static void TeleportNotice(string text,int milliseconds,int context)
        {if(context==2)WorldTeleportNotice(text,milliseconds);else MapNotice(text,milliseconds);}
        private static bool TryMapTeleportCore(Vector2 cursor,Vector2 mapOrigin,float scale,int context,out string reason)
        {
            reason="无法传送：请先开启地图传送";
            if(!TeleportFeatureEnabled(context))return false;
            if(!TeleportContextActive(context) || !Playable() || Main.LocalPlayer.ghost || Main.netMode==2
                || Main.ingameOptionsWindow || panelOpen || TextInput() || Main.inFancyUI)
            {reason="无法传送：当前无法操作角色";return false;}
            Player player=Main.LocalPlayer;Vector2 destination;
            if(!MapDestination(player,cursor,mapOrigin,scale,out destination,out reason))
            {
                if(Main.netMode==1 && reason=="无法传送：目标区域尚未加载")
                {
                    RequestMapTeleport((cursor-mapOrigin)*(16f/scale),context);
                    reason="正在加载目标区域，收到地形后自动传送…";
                }
                return false;
            }
            CancelMapTeleportRequest();
            player.Teleport(destination,1);
            if(Vector2.DistanceSquared(player.position,destination)>1f)
            {reason="无法传送：传送未完成，请重试";return false;}
            player.velocity=Vector2.Zero;player.ResetFallDamage();
            if(Main.netMode==1)NetMessage.SendData(65,-1,-1,null,0,player.whoAmI,destination.X,destination.Y,1);
            StopAll("地图传送，自动操作已停止");fishRequiresCast=true;
            Main.mapFullscreen=false;mapTeleportNotice=null;if(context==2)worldTeleportNotice=null;reason=null;return true;
        }
        public static void DrawMapTeleport(Vector2 mapOrigin,float scale)
        {
            if(!Main.mapFullscreen || Main.gameMenu)return;
            if(AreaWallToolActive){DrawAreaWallMap(mapOrigin,scale);return;}
            bool click=TakeMapTeleportClick();
            if(CaptureManager.Instance!=null && CaptureManager.Instance.Active)return;
            if(Main.instance!=null && !Main.instance.IsActive)return;
            if(click && MapTeleportEnabled)
            {
                Main.mouseRightRelease=false;
                string reason;
                if(!TryMapTeleport(new Vector2(Main.mouseX,Main.mouseY),mapOrigin,scale,out reason))
                {MapNotice(reason,mapTeleportPending?10000:2600);}
            }
            if(mapTeleportNotice==null || unchecked(mapTeleportNoticeUntil-Environment.TickCount)<=0)return;
            // The native callback runs with no active SpriteBatch and gives the
            // actual world-map origin after pan/zoom and border adjustment.
            SpriteBatch sb=Main.spriteBatch;CleanUi.BeginFrame();
            int width=Math.Min(560,Main.screenWidth-32);
            Rectangle box=new Rectangle((Main.screenWidth-width)/2,Main.screenHeight-108,width,48);
            sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone);
            try
            {
                CleanUi.Card(sb,box,new Color(255,244,238,245));
                CleanUi.Text(sb,mapTeleportNotice,new Rectangle(box.X+12,box.Y+8,box.Width-24,32),18,new Color(158,52,43),true);
            }
            finally{sb.End();}
        }
    }
}
