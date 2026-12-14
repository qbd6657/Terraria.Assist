using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        private static int areaWallMode,areaWallPhase,areaWallWorld,areaMaterialType,areaWallType,areaMaterialSlot;
        private static Point areaFirst,areaSecond,areaCursor;
        private static Rectangle areaRect,areaHudRaw;
        private static int areaScanned,areaChanged,areaPercent=-1;
        private static bool areaBatchBusy,areaRightPressed,areaLastRight;
        private static string areaHudText,areaError,areaMaterialName;
        public static bool AreaWallToolActive {get{return areaWallMode!=0;}}
        public static bool IsAreaWallEdit(){return areaBatchBusy;}
        public static int AreaWallsChanged {get{return areaChanged;}}
        public static Rectangle AreaWallRectangle {get{return areaRect;}}
        public static bool IsNaturalDirtWall(int wall)
        {return wall==WallID.DirtUnsafe || (wall>=WallID.DirtUnsafe1 && wall<=WallID.DirtUnsafe4);}
        public static bool BeginAreaWallTool(bool place)
        {
            areaError=null;
            if(!Playable() || Main.netMode!=0){areaError="请进入单人世界使用批量墙壁工具。";return false;}
            Item held=Main.LocalPlayer.HeldItem;
            if(place && (held.IsAir || held.createWall<=0 || held.createWall>=WallID.Count || !held.consumable))
            {areaError="请先手持需要铺设的墙材，再进入此工具。";return false;}
            areaMaterialType=place?held.type:0;areaWallType=place?held.createWall:0;areaMaterialName=place?held.Name:null;areaMaterialSlot=-1;
            areaWallMode=place?2:1;areaWallPhase=0;areaWallWorld=Main.worldID;areaScanned=areaChanged=0;areaPercent=-1;
            areaRect=Rectangle.Empty;areaHudText="右键选择第一个角点；也可按 M 在大地图选点";
            CancelMapTeleportRequest();StopAll("进入区域墙壁工具");
            panelOpen=false;limitEditing=false;Main.ingameOptionsWindow=false;Main.playerInventory=false;
            Main.mouseLeftRelease=false;return true;
        }
        public static void CancelAreaWallTool()
        {areaWallMode=0;areaBatchBusy=false;areaRightPressed=false;areaHudText=null;}
        public static void ReselectAreaWalls()
        {if(areaWallMode!=0 && areaWallPhase!=3){areaWallPhase=0;areaRect=Rectangle.Empty;areaHudText="右键重新选择第一个角点";}}
        public static bool SetAreaWallPoint(Vector2 world)
        {
            if(!AreaWallToolActive || areaWallPhase>1 || Single.IsNaN(world.X) || Single.IsNaN(world.Y) || Single.IsInfinity(world.X) || Single.IsInfinity(world.Y))return false;
            int x=(int)Math.Floor(world.X/16),y=(int)Math.Floor(world.Y/16);
            if(x<2 || y<2 || x>=Main.maxTilesX-2 || y>=Main.maxTilesY-2)
            {areaHudText="选点超出世界边界，请重新右键选点";return false;}
            if(areaWallPhase==0){areaFirst=new Point(x,y);areaWallPhase=1;areaHudText="已选第一个角点，右键选择对角点";}
            else
            {
                areaSecond=new Point(x,y);areaWallPhase=2;
                areaRect=new Rectangle(Math.Min(areaFirst.X,x),Math.Min(areaFirst.Y,y),Math.Abs(areaFirst.X-x)+1,Math.Abs(areaFirst.Y-y)+1);
                areaHudText=(areaWallMode==1?"清除天然土墙":"铺设 "+areaMaterialName)+" · "+areaRect.Width+" × "+areaRect.Height+" 格，请确认范围";
            }
            return true;
        }
        public static bool ConfirmAreaWalls()
        {
            if(!AreaWallToolActive || Main.netMode!=0 || !Playable() || areaWallWorld!=Main.worldID)return false;
            if(areaWallPhase==4 && areaCursor.X<areaRect.Right){areaWallPhase=3;areaHudText="继续处理选区";return true;}
            if(areaWallPhase!=2)return false;
            areaWallPhase=3;areaCursor=areaRect.Location;areaScanned=areaChanged=0;areaPercent=-1;areaHudText="正在处理选区 · 0%";return true;
        }
        private static int FindAreaWallMaterial(Player player)
        {
            if(areaMaterialSlot>=0 && areaMaterialSlot<58 && player.inventory[areaMaterialSlot].type==areaMaterialType && player.inventory[areaMaterialSlot].stack>0)return areaMaterialSlot;
            for(int i=0;i<58;i++)if(player.inventory[i].type==areaMaterialType && player.inventory[i].stack>0)return areaMaterialSlot=i;
            return -1;
        }
        public static void UpdateAreaWalls()
        {
            if(!AreaWallToolActive || areaWallPhase!=3)return;
            if(Main.gameMenu || Main.netMode!=0 || !Playable() || Main.worldID!=areaWallWorld || Main.ingameOptionsWindow || TextInput())
            {CancelAreaWallTool();return;}
            if(Main.instance!=null && !Main.instance.IsActive)return;
            int examined=0,changed=0,total=areaRect.Width*areaRect.Height;
            long deadline=Stopwatch.GetTimestamp()+Math.Max(1,Stopwatch.Frequency/1000);
            areaBatchBusy=true;
            try
            {
                while(areaCursor.X<areaRect.Right && examined<256 && changed<64)
                {
                    int x=areaCursor.X,y=areaCursor.Y;Tile tile=Main.tile[x,y];
                    if(areaWallMode==1)
                    {
                        if(tile!=null && IsNaturalDirtWall(tile.wall))
                        {WorldGen.KillWall(x,y);if(tile.wall==0){areaChanged++;changed++;}}
                    }
                    else if(tile==null || tile.wall==0)
                    {
                        Player player=Main.LocalPlayer;int material=FindAreaWallMaterial(player);
                        if(material<0){areaWallPhase=4;areaHudText="墙材不足，已铺设 "+areaChanged+" 格；未处理部分保持原样";return;}
                        WorldGen.PlaceWall(x,y,areaWallType,mute:true);
                        if(Main.tile[x,y]!=null && Main.tile[x,y].wall==areaWallType)
                        {
                            Item item=player.inventory[material];if(--item.stack<=0)item.TurnToAir();areaChanged++;changed++;
                        }
                    }
                    areaScanned++;examined++;
                    if(++areaCursor.Y>=areaRect.Bottom){areaCursor.Y=areaRect.Top;areaCursor.X++;}
                    if((changed>0 || (examined&15)==0) && Stopwatch.GetTimestamp()>=deadline)break;
                }
                int percent=total==0?100:(int)((long)areaScanned*100/total);
                if(percent!=areaPercent){areaPercent=percent;areaHudText="正在处理选区 · "+percent+"%";}
                if(areaCursor.X>=areaRect.Right){areaWallPhase=4;areaHudText="操作完成 · 实际"+(areaWallMode==1?"清除 ":"铺设 ")+areaChanged+" 格";}
            }
            finally{areaBatchBusy=false;}
        }
        private static bool AreaMiniHover(int x,int y)
        {return MapTeleportContext(true) && minimapGeometryValid && unchecked(ticks-minimapDrawTick)<=1 && minimapInputBounds.Contains(x,y);}
        private static void UpdateAreaWallInput(MouseState mouse)
        {
            bool down=mouse.RightButton==ButtonState.Pressed;areaRightPressed=down && !areaLastRight;areaLastRight=down;
            if(!AreaWallToolActive)return;
            if(Main.instance!=null && !Main.instance.IsActive){areaRightPressed=false;return;}
            if(Main.gameMenu || !Playable() || Main.netMode!=0 || Main.worldID!=areaWallWorld || Main.ingameOptionsWindow || TextInput())
            {CancelAreaWallTool();return;}
            Player player=Main.LocalPlayer;
            // Right-clicking tool controls must not select a world/map tile behind the HUD.
            if(areaHudRaw.Contains(mouse.X,mouse.Y))areaRightPressed=false;
            if(down)
            {Main.mouseRight=false;Main.mouseRightRelease=false;PlayerInput.Triggers.Current.MouseRight=false;player.controlUseTile=false;}
            // Selection/confirmation must not also mine or place a block. Keep
            // fullscreen-map dragging available away from the tool's buttons.
            if(mouse.LeftButton==ButtonState.Pressed && ((!Main.mapFullscreen && areaWallPhase<4) || areaHudRaw.Contains(mouse.X,mouse.Y)))
            {Main.mouseLeft=false;PlayerInput.Triggers.Current.MouseLeft=false;player.controlUseItem=false;player.mouseInterface=true;}
            if(areaRightPressed && !Main.mapFullscreen && !AreaMiniHover(mouse.X,mouse.Y))
            {
                Vector2 world=Vector2.Transform(new Vector2(mouse.X,mouse.Y),Matrix.Invert(Main.GameViewMatrix.TransformationMatrix))+Main.screenPosition;
                SetAreaWallPoint(world);areaRightPressed=false;
            }
            UpdateAreaWalls();
        }
        private static void DrawAreaSelection(SpriteBatch sb,bool map,Vector2 origin,float scale,float ui)
        {
            if(areaWallPhase==0)return;
            Rectangle tiles=areaWallPhase==1?new Rectangle(areaFirst.X,areaFirst.Y,1,1):areaRect;
            Vector2 a=new Vector2(tiles.Left,tiles.Top),b=new Vector2(tiles.Right,tiles.Bottom);
            if(map){a=(a*scale+origin)/ui;b=(b*scale+origin)/ui;}
            else{a=Vector2.Transform(a*16-Main.screenPosition,Main.GameViewMatrix.TransformationMatrix)/ui;b=Vector2.Transform(b*16-Main.screenPosition,Main.GameViewMatrix.TransformationMatrix)/ui;}
            int width=(int)(PlayerInput.RealScreenWidth/ui),height=(int)(PlayerInput.RealScreenHeight/ui);
            Rectangle rect=new Rectangle((int)Math.Min(a.X,b.X),(int)Math.Min(a.Y,b.Y),Math.Max(1,(int)Math.Abs(a.X-b.X)),Math.Max(1,(int)Math.Abs(a.Y-b.Y)));
            rect=Rectangle.Intersect(rect,new Rectangle(0,0,width,height));if(rect.Width<=0 || rect.Height<=0)return;
            Color color=areaWallMode==1?new Color(223,99,76):new Color(32,167,135);
            CleanUi.Fill(sb,rect,color*0.16f);CleanUi.Fill(sb,new Rectangle(rect.X,rect.Y,rect.Width,2),color);
            CleanUi.Fill(sb,new Rectangle(rect.X,rect.Bottom-2,rect.Width,2),color);CleanUi.Fill(sb,new Rectangle(rect.X,rect.Y,2,rect.Height),color);CleanUi.Fill(sb,new Rectangle(rect.Right-2,rect.Y,2,rect.Height),color);
        }
        private static void DrawAreaHud(SpriteBatch sb,float ui)
        {
            int screenWidth=(int)(PlayerInput.RealScreenWidth/ui),screenHeight=(int)(PlayerInput.RealScreenHeight/ui),width=Math.Min(740,screenWidth-24);
            Rectangle panel=new Rectangle((screenWidth-width)/2,screenHeight-108,width,88);
            areaHudRaw=new Rectangle((int)(panel.X*ui),(int)(panel.Y*ui),(int)(panel.Width*ui),(int)(panel.Height*ui));
            CleanUi.Card(sb,panel,new Color(244,248,252,246));
            CleanUi.Text(sb,areaHudText??"右键选择两个对角点",new Rectangle(panel.X+12,panel.Y+8,panel.Width-24,25),17,new Color(36,57,71),true);
            if(Main.instance!=null && !Main.instance.IsActive)return;
            int oldX=Main.mouseX,oldY=Main.mouseY;var mouse=Mouse.GetState();Main.mouseX=(int)(mouse.X/ui);Main.mouseY=(int)(mouse.Y/ui);
            try
            {
                if((areaWallPhase==2 || (areaWallPhase==4 && areaCursor.X<areaRect.Right)) && Button(sb,new Rectangle(panel.X+12,panel.Y+42,150,32),areaWallPhase==2?"确认执行":"继续执行",true))ConfirmAreaWalls();
                if(areaWallPhase!=3 && Button(sb,new Rectangle(panel.X+174,panel.Y+42,130,32),"重新选区"))ReselectAreaWalls();
                if(Button(sb,new Rectangle(panel.Right-142,panel.Y+42,130,32),areaWallPhase==3?"停止操作":"关闭工具"))CancelAreaWallTool();
            }
            finally{Main.mouseX=oldX;Main.mouseY=oldY;}
        }
        public static void DrawAreaWallOverlay()
        {
            if(!AreaWallToolActive || Main.gameMenu || Main.mapFullscreen)return;
            SpriteBatch sb=Main.spriteBatch;float ui=Main.UIScale;CleanUi.BeginFrame();
            sb.End();sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,null,Main.UIScaleMatrix);
            DrawAreaSelection(sb,false,Vector2.Zero,1,ui);DrawAreaHud(sb,ui);
            sb.End();sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,Main.SamplerStateForCursor,DepthStencilState.None,RasterizerState.CullCounterClockwise,null,Main.UIScaleMatrix);
        }
        private static void DrawAreaWallMap(Vector2 origin,float scale)
        {
            TakeMapTeleportClick();
            if(areaRightPressed){SetAreaWallPoint((new Vector2(Main.mouseX,Main.mouseY)-origin)*(16f/scale));areaRightPressed=false;}
            SpriteBatch sb=Main.spriteBatch;float ui=Main.UIScale;CleanUi.BeginFrame();
            sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,null,Main.UIScaleMatrix);
            try{DrawAreaSelection(sb,true,origin,scale,ui);DrawAreaHud(sb,ui);}finally{sb.End();}
        }
        private static void DrawBuildingSettings(SpriteBatch sb,int cx,int cy)
        {
            Toggle(sb,"只显示墙壁",ref WallViewEnabled,cx,cy);
            Text(sb,"切换墙面快捷键",cx,cy+47);
            if(Button(sb,new Rectangle(cx+SettingsContentWidth-244,cy+47,158,34),wallViewBinding?"请按一个键…":WallViewKey==Keys.None?"未设置":WallViewKey.ToString(),wallViewBinding))wallViewBinding=!wallViewBinding;
            if(Button(sb,new Rectangle(cx+SettingsContentWidth-78,cy+47,78,34),"清除")){WallViewKey=Keys.None;wallViewBinding=false;Save();}
            Text(sb,wallViewBinding?"按键绑定 · Esc 取消 · 退格 / Delete 清除":"单键切换；聊天输入时停用，原版同键操作保留。",cx,cy+87,0.7f);
            if(Button(sb,new Rectangle(cx,cy+123,SettingsContentWidth,38),"框选移除天然土墙（单人）")){wallViewBinding=false;BeginAreaWallTool(false);}
            if(Button(sb,new Rectangle(cx,cy+171,SettingsContentWidth,38),"框选铺设手持墙材（单人）")){wallViewBinding=false;BeginAreaWallTool(true);}
            Text(sb,"右键两个对角点 → 预览 → 确认执行。",cx,cy+220);
            Text(sb,"大地图也可选区，无距离限制；铺墙耗材。",cx,cy+255);
            if(areaError!=null)CleanUi.Text(sb,areaError,new Rectangle(cx,cy+289,SettingsContentWidth,24),16,new Color(172,54,45));
        }
    }
}
