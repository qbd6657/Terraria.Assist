using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Graphics.Capture;
using Terraria.Map;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        private static Vector2 minimapPosition,minimapOffset;
        private static float minimapScale;
        private static Rectangle minimapInner,minimapInputBounds,minimapUiBounds;
        private static int minimapDrawTick;
        private static bool minimapGeometryValid;

        public static bool MinimapFoot(Vector2 cursor,Vector2 position,Vector2 offset,Rectangle clip,float scale,out Vector2 foot)
        {
            foot=Vector2.Zero;
            if(scale<=0 || Single.IsNaN(scale) || Single.IsInfinity(scale) || clip.Width<=12 || clip.Height<=12)return false;
            Rectangle inner=new Rectangle(clip.X+6,clip.Y+6,clip.Width-12,clip.Height-12);
            if(cursor.X<inner.Left || cursor.X>=inner.Right || cursor.Y<inner.Top || cursor.Y>=inner.Bottom)return false;
            foot=((cursor-offset)/scale+position)*16;
            return !Single.IsNaN(foot.X) && !Single.IsNaN(foot.Y) && !Single.IsInfinity(foot.X) && !Single.IsInfinity(foot.Y);
        }
        // Reuse exactly the coordinates used by vanilla minimap icons, including
        // fractional camera offsets and the native UI/minimap scaling transforms.
        public static void DrawMapIconsWithTeleport(MapIconOverlay overlay,Vector2 position,Vector2 offset,Rectangle? clip,float scale,float drawScale,int alpha,ref string text)
        {
            overlay.Draw(position,offset,clip,scale,drawScale,alpha,ref text);
            minimapGeometryValid=false;
            if(!Main.mapFullscreen && Main.mapStyle==1 && clip.HasValue)RecordMinimapGeometry(position,offset,clip.Value,scale);
        }
        public static void RecordMinimapGeometry(Vector2 position,Vector2 offset,Rectangle clip,float scale)
        {
            minimapPosition=position;minimapOffset=offset;minimapScale=scale;minimapDrawTick=ticks;
            minimapInner=clip;minimapInner.Inflate(-6,-6);
            Matrix transform=Main.UIScaleMatrix*Matrix.CreateScale(Main.MapScale);
            Vector2 a=Vector2.Transform(new Vector2(minimapInner.Left,minimapInner.Top),transform);
            Vector2 b=Vector2.Transform(new Vector2(minimapInner.Right,minimapInner.Bottom),transform);
            minimapInputBounds=new Rectangle((int)Math.Ceiling(a.X),(int)Math.Ceiling(a.Y),Math.Max(0,(int)Math.Floor(b.X)-(int)Math.Ceiling(a.X)),Math.Max(0,(int)Math.Floor(b.Y)-(int)Math.Ceiling(a.Y)));
            Rectangle ui=clip;ui.Inflate(12,12);ui.Height+=40;
            a=Vector2.Transform(new Vector2(ui.Left,ui.Top),transform);b=Vector2.Transform(new Vector2(ui.Right,ui.Bottom),transform);
            minimapUiBounds=new Rectangle((int)Math.Floor(a.X),(int)Math.Floor(a.Y),Math.Max(0,(int)Math.Ceiling(b.X-a.X)),Math.Max(0,(int)Math.Ceiling(b.Y-a.Y)));
            minimapGeometryValid=scale>0 && clip.Width>12 && clip.Height>12;
        }
        public static bool SuppressMinimapRightClick(int x,int y,bool down)
        {
            if(!down || !MapTeleportEnabled || !minimapGeometryValid || unchecked(ticks-minimapDrawTick)>1
                || !MapTeleportContext(true) || Main.gameMenu || Main.ingameOptionsWindow || panelOpen
                || !minimapInputBounds.Contains(x,y))return false;
            Main.mouseRight=false;Main.mouseRightRelease=false;
            if(PlayerInput.Triggers.Current!=null)PlayerInput.Triggers.Current.MouseRight=false;
            if(Main.LocalPlayer!=null){Main.LocalPlayer.controlUseTile=false;Main.LocalPlayer.mouseInterface=true;}
            return true;
        }
        public static bool TryMinimapTeleport(Vector2 cursor,Vector2 position,Vector2 offset,Rectangle clip,float scale,out string reason)
        {
            Vector2 foot;reason=null;
            if(!MinimapFoot(cursor,position,offset,clip,scale,out foot))return false;
            return TryMapTeleportCore(foot,Vector2.Zero,16,1,out reason);
        }
        public static void CompleteMinimapTeleport(ref string text)
        {
            if(!minimapGeometryValid || !MapTeleportContext(true) || Main.gameMenu)return;
            bool click=TakeMapTeleportClick();
            Vector2 cursor=new Vector2(Main.mouseX,Main.mouseY);
            if(AreaWallToolActive)
            {
                if(minimapInner.Contains(Main.mouseX,Main.mouseY))
                {
                    Vector2 foot;Rectangle clip=minimapInner;clip.Inflate(6,6);
                    if(areaRightPressed && MinimapFoot(cursor,minimapPosition,minimapOffset,clip,minimapScale,out foot))SetAreaWallPoint(foot);
                    areaRightPressed=false;text=areaHudText;
                }
                return;
            }
            if(!MapTeleportEnabled || !minimapInner.Contains(Main.mouseX,Main.mouseY))return;
            if(Main.ingameOptionsWindow || panelOpen || TextInput() || Main.inFancyUI)return;
            if(CaptureManager.Instance!=null && CaptureManager.Instance.Active)return;
            if(Main.instance!=null && !Main.instance.IsActive)return;
            if(Main.LocalPlayer!=null)Main.LocalPlayer.mouseInterface=true;
            if(click)
            {
                Main.mouseRightRelease=false;string reason;
                Rectangle clip=minimapInner;clip.Inflate(6,6);
                if(!TryMinimapTeleport(cursor,minimapPosition,minimapOffset,clip,minimapScale,out reason) && reason!=null)
                    MapNotice(reason,mapTeleportPending?10000:2600);
            }
            if(mapTeleportNotice!=null && unchecked(mapTeleportNoticeUntil-Environment.TickCount)>0)text=mapTeleportNotice;
        }
    }
}
