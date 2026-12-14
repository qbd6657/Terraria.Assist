using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameInput;
using Terraria.Graphics.Capture;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool RescueNpcMarkersEnabled=true;
        public static bool NymphMarkersEnabled=true;
        public static bool HideFullscreenNpcHeadsEnabled=true;

        public static bool HideFullscreenNpcHead(NPC npc)
        {
            return HideFullscreenNpcHeadsEnabled && Main.mapFullscreen &&
                (npc == null || (npc.type != NPCID.TravellingMerchant &&
                    npc.type != NPCID.LunarTowerSolar && npc.type != NPCID.LunarTowerVortex &&
                    npc.type != NPCID.LunarTowerNebula && npc.type != NPCID.LunarTowerStardust));
        }
        public static bool IsRescueNpcType(int type)
        {
            return type==NPCID.DemonTaxCollector || (type>=0 && type<NPCID.Sets.BoundTownNPCs.Length && NPCID.Sets.BoundTownNPCs[type]);
        }
        public static bool RescueNpcMarker(NPC npc,Vector2 mapOrigin,float scale,Rectangle viewport,out Vector2 position)
        {
            return NpcMarkerPosition(npc,npc!=null && IsRescueNpcType(npc.type),mapOrigin,scale,viewport,out position);
        }
        private static bool NymphNpcMarker(NPC npc,Vector2 mapOrigin,float scale,Rectangle viewport,out Vector2 position)
        {
            return NpcMarkerPosition(npc,IsLiveNymph(npc),mapOrigin,scale,viewport,out position);
        }
        private static bool IsLiveNymph(NPC npc)
        {
            return npc!=null && npc.active && npc.life>0 && (npc.type==NPCID.LostGirl || npc.type==NPCID.Nymph);
        }
        private static NPC FindNearestNymph(Vector2 origin,NPC[] npcs)
        {
            NPC nearest=null;
            float closest=float.PositiveInfinity;
            for(int i=0;i<Math.Min(Main.maxNPCs,npcs.Length);i++)
            {
                NPC npc=npcs[i];
                if(!IsLiveNymph(npc))continue;
                float distance=Vector2.DistanceSquared(npc.Center,origin);
                if(!(distance<closest))continue;
                closest=distance;
                nearest=npc;
            }
            return nearest;
        }
        public static void DrawNymphHud()
        {
            if(!NymphMarkersEnabled || Main.netMode!=0 || Main.gameMenu || Main.mapFullscreen ||
                Main.ingameOptionsWindow || Main.inFancyUI || panelOpen || Main.playerInventory ||
                TextInput() || !Playable() || Main.npc==null ||
                (CaptureManager.Instance!=null && CaptureManager.Instance.Active))return;
            var player=Main.LocalPlayer;
            NPC npc=FindNearestNymph(player.Center,Main.npc);
            if(npc==null)return;

            int width=(int)(PlayerInput.RealScreenWidth/Main.UIScale);
            int height=(int)(PlayerInput.RealScreenHeight/Main.UIScale);
            if(width<144 || height<180)return;
            int cardWidth=Math.Min(width-24,290);
            var card=new Rectangle((width-cardWidth)/2,height-162,cardWidth,40);
            var sb=Main.spriteBatch;
            CleanUi.BeginFrame();
            CleanUi.Card(sb,card,new Color(40,24,53,235));
            string name=npc.type==NPCID.LostGirl?"迷失女孩":"宁芙";
            string text=name+"   "+NymphMarkerDistance(npc.Center-player.Center);
            CleanUi.Text(sb,text,new Rectangle(card.X+8,card.Y+4,card.Width-16,card.Height-8),18,new Color(244,223,255),true);
        }
        private static bool NpcMarkerPosition(NPC npc,bool eligible,Vector2 mapOrigin,float scale,Rectangle viewport,out Vector2 position)
        {
            position=Vector2.Zero;
            if(!eligible || !npc.active || npc.life<=0 || scale<=0 || Single.IsNaN(scale) || Single.IsInfinity(scale))return false;
            position=mapOrigin+npc.Center*(scale/16f);
            if(Single.IsNaN(position.X) || Single.IsInfinity(position.X) || Single.IsNaN(position.Y) || Single.IsInfinity(position.Y))return false;
            return position.X>=viewport.Left && position.X<viewport.Right && position.Y>=viewport.Top && position.Y<viewport.Bottom;
        }
        private static string NymphMarkerDistance(Vector2 offset)
        {
            int x=(int)Math.Round(offset.X/16f),y=(int)Math.Round(offset.Y/16f);
            string horizontal=x==0?"":(x<0?"左 ":"右 ")+Math.Abs(x)+" 格";
            string vertical=y==0?"":(y<0?"上 ":"下 ")+Math.Abs(y)+" 格";
            if(x==0 && y==0)return "就在当前位置";
            return horizontal+(x!=0 && y!=0?"  /  ":"")+vertical;
        }
        internal static float RescueNpcMarkerScale(float mapScale,int viewportWidth,int worldWidth)
        {
            if(viewportWidth<=0 || worldWidth<=0)return 1f;
            float worldFitScale=(float)viewportWidth/worldWidth;
            // Stay at full size while the map fits on screen, then ease back to normal
            // as the visible span falls from the full world toward one quarter.
            float progress=MathHelper.Clamp((mapScale/worldFitScale-1f)/3f,0f,1f);
            return 3f-2f*progress*progress*(3f-2f*progress);
        }

        private static Rectangle MarkerRect(int x,int y,float scale,int left,int top,int width,int height)
        {
            int l=(int)Math.Round(left*scale), t=(int)Math.Round(top*scale);
            int r=(int)Math.Round((left+width)*scale), b=(int)Math.Round((top+height)*scale);
            return new Rectangle(x+l,y+t,r-l,b-t);
        }

        public static Rectangle RescueNpcTooltipBounds(Vector2 marker,Rectangle viewport)
        {
            return RescueNpcTooltipBounds(marker,viewport,16);
        }

        private static Rectangle RescueNpcTooltipBounds(Vector2 marker,Rectangle viewport,int gap)
        {
            int width=Math.Min(244,Math.Max(1,viewport.Width-16)),height=Math.Min(54,Math.Max(1,viewport.Height-16));
            int x=(int)marker.X+gap;if(x+width>viewport.Right-8)x=(int)marker.X-width-gap;
            x=Math.Max(viewport.Left+8,Math.Min(x,viewport.Right-width-8));
            int y=Math.Max(viewport.Top+8,Math.Min((int)marker.Y-height/2,viewport.Bottom-height-8));
            return new Rectangle(x,y,width,height);
        }
        public static void DrawRescueNpcMarkers(Vector2 mapOrigin,float scale)
        {
            if(!Main.mapFullscreen || Main.gameMenu || Main.netMode==2 || Main.npc==null)return;
            var player=Main.LocalPlayer;
            bool markNymphs=NymphMarkersEnabled && Main.netMode==0 && player!=null && player.active;
            if(!RescueNpcMarkersEnabled && !markNymphs)return;
            if(CaptureManager.Instance!=null && CaptureManager.Instance.Active)return;
            Rectangle viewport=new Rectangle(0,0,Main.screenWidth,Main.screenHeight);
            SpriteBatch sb=Main.spriteBatch;bool begun=false,hoveredNymph=false;NPC hovered=null;Vector2 hoveredPosition=Vector2.Zero;
            float rescueScale=RescueNpcMarkerScale(scale,viewport.Width,Main.maxTilesX);
            float closest=float.PositiveInfinity;Vector2 cursor=new Vector2(Main.mouseX,Main.mouseY);
            try
            {
                // Read only the current entity slots, without a world-tile scan or stale position cache.
                for(int i=0;i<Math.Min(Main.maxNPCs,Main.npc.Length);i++)
                {
                    NPC npc=Main.npc[i];Vector2 position=Vector2.Zero;
                    bool nymph=markNymphs && NymphNpcMarker(npc,mapOrigin,scale,viewport,out position);
                    if(!nymph && (!RescueNpcMarkersEnabled || !RescueNpcMarker(npc,mapOrigin,scale,viewport,out position)))continue;
                    if(!begun)
                    {
                        CleanUi.BeginFrame();sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone);begun=true;
                    }
                    int x=(int)position.X,y=(int)position.Y;
                    float size=nymph?1f:rescueScale;
                    Rectangle marker=MarkerRect(x,y,size,-7,-9,14,18);
                    float distance=Vector2.DistanceSquared(cursor,position);
                    bool hover=distance<=15*15 || marker.Contains(Main.mouseX,Main.mouseY);
                    if(hover && distance<=closest){closest=distance;hovered=npc;hoveredPosition=position;hoveredNymph=nymph;}
                    Color background=nymph
                        ? (hover?new Color(240,202,255):new Color(216,156,244))
                        : (hover?new Color(255,236,161):Color.Lerp(new Color(244,193,61),new Color(255,218,83),(size-1f)*0.5f));
                    CleanUi.Fill(sb,marker,new Color(48,35,13));
                    CleanUi.Fill(sb,MarkerRect(x,y,size,-6,-8,12,16),background);
                    var glyph=new Color(61,43,15);
                    CleanUi.Fill(sb,MarkerRect(x,y,size,-1,-5,2,6),glyph);
                    CleanUi.Fill(sb,MarkerRect(x,y,size,-1,3,2,2),glyph);
                }
                if(hovered!=null)
                {
                    int gap=hoveredNymph?16:(int)Math.Ceiling(7*rescueScale)+9;
                    Rectangle box=RescueNpcTooltipBounds(hoveredPosition,viewport,gap);CleanUi.Card(sb,box,new Color(255,248,226,248));
                    CleanUi.Text(sb,Lang.GetNPCNameValue(hovered.type),new Rectangle(box.X+10,box.Y+5,box.Width-20,23),17,new Color(79,56,19),true);
                    string detail=hoveredNymph?NymphMarkerDistance(hovered.Center-player.Center):hovered.type==NPCID.DemonTaxCollector?"使用净化粉解救":"尚未解救";
                    CleanUi.Text(sb,detail,new Rectangle(box.X+10,box.Y+29,box.Width-20,18),13,new Color(112,91,55),true);
                }
            }
            finally{if(begun)sb.End();}
        }
    }
}
