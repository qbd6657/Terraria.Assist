using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ID;
using Terraria.Graphics;

namespace TerrariaAssist
{
    public static class BuildingTests
    {
        private static void PointAt(int x,int y){if(!Runtime.SetAreaWallPoint(new Vector2(x*16+8,y*16+8)))throw new Exception("Could not select area point");}
        private static void Finish(){for(int i=0;i<400;i++)Runtime.UpdateAreaWalls();}
        private static void CheckWallHotkey(Action<bool,string> check)
        {
            BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
            var panel=typeof(Runtime).GetField("panelOpen",flags);var tab=typeof(Runtime).GetField("tab",flags);var binding=typeof(Runtime).GetField("wallViewBinding",flags);
            bool oldPanel=(bool)panel.GetValue(null),oldBinding=(bool)binding.GetValue(null),oldView=Runtime.WallViewEnabled;int oldTab=(int)tab.GetValue(null);var oldKey=Runtime.WallViewKey;
            string oldConfig=Runtime.ConfigOverride;bool oldWriting=Terraria.GameInput.PlayerInput.WritingText,oldFancy=Main.inFancyUI,oldBlock=Main.blockInput;
            try
            {
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-wall-hotkey.ini");
                panel.SetValue(null,false);binding.SetValue(null,false);Main.inFancyUI=Main.blockInput=Terraria.GameInput.PlayerInput.WritingText=false;
                Main.drawingPlayerChat=Main.editSign=Main.editChest=false;
                var idle=new KeyboardState();var down=new KeyboardState(Keys.K);
                check(Runtime.SetWallViewKey((int)Keys.K) && !Runtime.SetWallViewKey(99999) && !Runtime.SetWallViewKey((int)Keys.Enter),"wall shortcut accepts real single keys and rejects invalid/reserved keys");
                Runtime.WallViewEnabled=false;Runtime.UpdateWallViewHotkey(down,idle);
                check(Runtime.WallViewEnabled,"wall shortcut enables inspection on the press edge");Runtime.UpdateWallViewHotkey(down,down);
                check(Runtime.WallViewEnabled,"holding wall shortcut does not repeatedly toggle or save");
                Runtime.UpdateWallViewHotkey(idle,down);Runtime.UpdateWallViewHotkey(down,idle);check(!Runtime.WallViewEnabled,"releasing and pressing wall shortcut disables inspection");
                Main.drawingPlayerChat=true;Runtime.UpdateWallViewHotkey(down,idle);Main.drawingPlayerChat=false;
                Main.editSign=true;Runtime.UpdateWallViewHotkey(down,idle);Main.editSign=false;
                Main.editChest=true;Runtime.UpdateWallViewHotkey(down,idle);Main.editChest=false;
                Terraria.GameInput.PlayerInput.WritingText=true;Runtime.UpdateWallViewHotkey(down,idle);Terraria.GameInput.PlayerInput.WritingText=false;
                Main.inFancyUI=true;Runtime.UpdateWallViewHotkey(down,idle);Main.inFancyUI=false;
                Main.blockInput=true;Runtime.UpdateWallViewHotkey(down,idle);Main.blockInput=false;
                Main.ingameOptionsWindow=true;Runtime.UpdateWallViewHotkey(down,idle);Main.ingameOptionsWindow=false;
                Runtime.UpdateWallViewHotkey(new KeyboardState(Keys.K,Keys.LeftControl),idle);
                check(!Runtime.WallViewEnabled,"chat, sign/chest edits, text entry, menus and modified shortcuts cannot toggle wall inspection");
                panel.SetValue(null,true);tab.SetValue(null,9);binding.SetValue(null,true);
                Runtime.UpdateWallViewHotkey(new KeyboardState(Keys.L),idle);
                check(Runtime.WallViewKey==Keys.L && !Runtime.WallViewEnabled && !(bool)binding.GetValue(null),"settings capture binds the selected key without toggling the wall view");
                binding.SetValue(null,true);Runtime.UpdateWallViewHotkey(new KeyboardState(Keys.Escape),idle);
                check(Runtime.WallViewKey==Keys.L && !(bool)binding.GetValue(null),"Escape cancels rebinding and preserves the old shortcut");
                binding.SetValue(null,true);Runtime.UpdateWallViewHotkey(new KeyboardState(Keys.Delete),idle);
                check(Runtime.WallViewKey==Keys.None && !(bool)binding.GetValue(null),"Delete clears the shortcut while rebinding");
                binding.SetValue(null,true);panel.SetValue(null,false);Runtime.UpdateWallViewHotkey(new KeyboardState(Keys.J),idle);
                check(Runtime.WallViewKey==Keys.None && !(bool)binding.GetValue(null),"closing settings cancels key capture without binding a later gameplay key");
                Runtime.SetWallViewKey((int)Keys.K);Runtime.WallViewEnabled=true;Runtime.Save();Runtime.WallViewKey=Keys.None;Runtime.WallViewEnabled=false;Runtime.Load();
                check(Runtime.WallViewKey==Keys.K && Runtime.WallViewEnabled,"wall shortcut and view state both persist across settings reloads");
            }
            finally
            {
                Runtime.ConfigOverride=oldConfig;Runtime.WallViewKey=oldKey;Runtime.WallViewEnabled=oldView;
                panel.SetValue(null,oldPanel);tab.SetValue(null,oldTab);binding.SetValue(null,oldBinding);
                Main.drawingPlayerChat=Main.editSign=Main.editChest=false;Main.ingameOptionsWindow=false;
                Main.inFancyUI=oldFancy;Main.blockInput=oldBlock;Terraria.GameInput.PlayerInput.WritingText=oldWriting;
            }
        }
        private static void CheckWallDrawCoordinates(Action<bool,string> check)
        {
            var oldMatrix=Main.GameViewMatrix;var oldScreen=Main.screenPosition;var oldSections=Main.sectionManager;
            int oldWidth=Main.screenWidth,oldHeight=Main.screenHeight,oldPadding=Main.offScreenRange;
            try
            {
                Main.GameViewMatrix=new SpriteViewMatrix(null);Main.GameViewMatrix.SetViewportOverride(new Viewport(0,0,800,600));
                Main.screenWidth=800;Main.screenHeight=600;Main.screenPosition=new Vector2(251.25f,173.75f);Main.sectionManager=new WorldSections(1,1);
                foreach(float zoom in new[]{0.75f,1f,2f})foreach(int padding in new[]{0,128,200})
                {
                    Main.GameViewMatrix.Zoom=new Vector2(zoom);Main.offScreenRange=padding;
                    Vector2 expected,actual;int x1,x2,y1,y2,a1,a2,b1,b2;
                    TileDrawing.GetScreenDrawArea(false,out expected,out x1,out x2,out y1,out y2);
                    Runtime.BeginWallViewDraw(false);
                    Runtime.WallViewScreenDrawArea(true,out actual,out a1,out a2,out b1,out b2);
                    check(actual==Vector2.Zero && actual==expected && a1==x1 && a2==x2 && b1==y1 && b2==y2,
                        "direct inspection matches native screen coordinates and bounds: zoom="+zoom+", padding="+padding);
                    Runtime.EndWallViewDraw();
                    TileDrawing.GetScreenDrawArea(true,out expected,out x1,out x2,out y1,out y2);
                    Runtime.BeginWallViewDraw(true);
                    Runtime.WallViewScreenDrawArea(true,out actual,out a1,out a2,out b1,out b2);
                    check(actual==expected && a1==x1 && a2==x2 && b1==y1 && b2==y2,
                        "cached wall rendering retains native padding and camera bounds: zoom="+zoom+", padding="+padding);
                    Runtime.EndWallViewDraw();
                }
                Runtime.WallViewEnabled=false;Runtime.BeginWallViewDraw(false);
                Vector2 offset;int firstX,lastX,firstY,lastY;
                Runtime.WallViewScreenDrawArea(true,out offset,out firstX,out lastX,out firstY,out lastY);
                check(offset==new Vector2(Main.offScreenRange),"disabled inspection preserves original offscreen padding");
                Runtime.WallViewScreenDrawArea(false,out offset,out firstX,out lastX,out firstY,out lastY);
                check(offset==Vector2.Zero,"native direct rendering keeps zero padding when inspection is disabled");
            }
            finally
            {
                Runtime.EndWallViewDraw();Runtime.WallViewEnabled=true;
                Main.GameViewMatrix=oldMatrix;Main.screenPosition=oldScreen;Main.sectionManager=oldSections;
                Main.screenWidth=oldWidth;Main.screenHeight=oldHeight;Main.offScreenRange=oldPadding;
            }
        }
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
            foreach(string name in new[]{"DrawTiles","DrawBlack","DrawTileEntities","DrawWalls","DoDraw_Tiles_Solid","DoDraw_Tiles_NonSolid","DoDraw_WallsAndBlacks","DrawInterface_36_Cursor"})
            {try{RuntimeHelpers.PrepareMethod(typeof(Main).GetMethod(name,flags).MethodHandle);}catch(Exception ex){throw new Exception("JIT Main."+name,ex);}}
            foreach(string name in new[]{"DrawWalls","FullTile"})
            {try{RuntimeHelpers.PrepareMethod(typeof(WallDrawing).GetMethod(name,flags).MethodHandle);}catch(Exception ex){throw new Exception("JIT WallDrawing."+name,ex);}}
            foreach(string name in new[]{"KillWall_PlaySounds","KillWall_MakeWallDust"})
            {try{RuntimeHelpers.PrepareMethod(typeof(WorldGen).GetMethod(name,flags).MethodHandle);}catch(Exception ex){throw new Exception("JIT WorldGen."+name,ex);}}
            results.Add("PASS wall-view render hooks and bulk-wall hooks JIT compile including nested finally");
            var oldPlayer=Main.LocalPlayer;var oldTiles=Main.tile;bool oldView=Runtime.WallViewEnabled;int oldMode=Main.netMode;
            var p=new Player(){whoAmI=Main.myPlayer,active=true,position=new Vector2(160,160)};Main.player[Main.myPlayer]=p;
            try
            {
                Main.gameMenu=false;Main.netMode=0;Main.ingameOptionsWindow=false;Main.mapFullscreen=false;
                Framing.Initialize();
                Main.tile=new Tile[96,96];for(int x=0;x<96;x++)for(int y=0;y<96;y++)Main.tile[x,y]=new Tile();
                var tile=Main.tile[20,20];tile.type=TileID.Stone;tile.active(true);tile.wall=WallID.Wood;
                Runtime.WallViewEnabled=true;
                CheckWallDrawCoordinates(check);
                CheckWallHotkey(check);
                check(Runtime.WallViewActive() && Runtime.SkipWallViewTiles(false) && !Runtime.SkipWallViewTiles(true),"wall view hides visible foreground while preserving normal cached render targets");
                Runtime.BeginWallViewDraw(false);check(Runtime.RevealWallView() && Runtime.WallViewColor(20,20)==Color.White,"wall view reveals occluded walls and supplies full brightness only in its draw scope");
                Runtime.EndWallViewDraw();check(!Runtime.RevealWallView() && tile.active() && tile.type==TileID.Stone && tile.wall==WallID.Wood,"ending wall view never changes foreground collision or wall data");
                Runtime.BeginWallViewDraw(true);check(!Runtime.RevealWallView(),"offscreen wall render caches retain original occlusion and lighting");Runtime.EndWallViewDraw();
                Runtime.WallViewEnabled=false;check(!Runtime.SkipWallViewTiles(false) && !Runtime.ForceDirectWallView(false),"disabling wall view restores the original rendering choices");
                Runtime.WallViewEnabled=true;var dummy=(Main)FormatterServices.GetUninitializedObject(typeof(Main));
                typeof(Main).GetMethod("DrawTiles",flags).Invoke(dummy,new object[]{true,false,-1});
                typeof(Main).GetMethod("DrawBlack",flags).Invoke(dummy,new object[]{false,false});
                typeof(Main).GetMethod("DrawTileEntities",flags).Invoke(dummy,new object[]{true});
                bool failed=false;try{typeof(Main).GetMethod("DrawWalls",flags).Invoke(dummy,new object[]{false});}catch(TargetInvocationException){failed=true;}
                check(failed && !Runtime.RevealWallView(),"native wall renderer failure still clears its scoped lighting override through nested finally");
                results.Add("PASS active wall view bypasses original foreground drawing without requiring graphics or touching tile data");
                Runtime.WallViewEnabled=false;
                check(Runtime.IsNaturalDirtWall(2) && Enumerable.Range(196,4).All(Runtime.IsNaturalDirtWall) && !Runtime.IsNaturalDirtWall(WallID.Dirt) && !Runtime.IsNaturalDirtWall(WallID.BlueDungeonUnsafe),"natural dirt whitelist includes underground variants and excludes player dirt/dungeon walls");
                Main.tile[60,60].wall=WallID.DirtUnsafe;Main.tile[61,60].wall=WallID.DirtUnsafe1;
                Main.tile[60,61].wall=WallID.Dirt;Main.tile[61,61].wall=WallID.Wood;Main.tile[62,60].wall=WallID.DirtUnsafe;
                Main.tile[60,60].type=TileID.Stone;Main.tile[60,60].active(true);
                check(Runtime.BeginAreaWallTool(false),"natural dirt selection tool starts in singleplayer");PointAt(61,61);PointAt(60,60);
                check(Runtime.AreaWallRectangle==new Rectangle(60,60,2,2) && Main.tile[60,60].wall==WallID.DirtUnsafe,"reversed corner selection is inclusive and preview never edits terrain");
                check(Runtime.ConfirmAreaWalls(),"explicit confirmation begins bulk removal");Finish();
                check(Runtime.AreaWallsChanged==2 && Main.tile[60,60].wall==0 && Main.tile[61,60].wall==0 && Main.tile[60,61].wall==WallID.Dirt && Main.tile[61,61].wall==WallID.Wood && Main.tile[62,60].wall==WallID.DirtUnsafe,
                    "far-away rectangle clears only natural dirt walls and preserves manual/outside walls");
                check(Main.tile[60,60].active() && Main.tile[60,60].type==TileID.Stone && !Runtime.IsAreaWallEdit(),"bulk removal preserves foreground blocks and releases its no-effects scope");Runtime.CancelAreaWallTool();
                p.inventory[0].SetDefaults(ItemID.WoodWall);p.inventory[0].stack=10;int wall=p.inventory[0].createWall;
                Main.tile[70,70].wall=WallID.Stone;Runtime.BeginAreaWallTool(true);PointAt(70,70);PointAt(72,72);Runtime.ConfirmAreaWalls();Finish();
                int placed=0;for(int x=70;x<=72;x++)for(int y=70;y<=72;y++)if(Main.tile[x,y].wall==wall)placed++;
                check(placed==8 && Runtime.AreaWallsChanged==8 && p.inventory[0].stack==2 && Main.tile[70,70].wall==WallID.Stone,"far-away wall placement fills only empty cells and consumes exactly one material per placed wall");Runtime.CancelAreaWallTool();
                p.inventory[0].SetDefaults(ItemID.WoodWall);p.inventory[0].stack=3;Runtime.BeginAreaWallTool(true);PointAt(75,70);PointAt(77,72);Runtime.ConfirmAreaWalls();Finish();
                check(Runtime.AreaWallsChanged==3 && p.inventory[0].IsAir,"material shortage stops without placing free walls");
                p.inventory[0].SetDefaults(ItemID.WoodWall);p.inventory[0].stack=6;check(Runtime.ConfirmAreaWalls(),"restocked materials can resume the same partially processed rectangle");Finish();
                check(Runtime.AreaWallsChanged==9 && p.inventory[0].IsAir,"resuming a partial job charges only newly placed walls");Runtime.CancelAreaWallTool();
                p.inventory[0].SetDefaults(ItemID.WoodWall);p.inventory[0].stack=2;p.inventory[1].SetDefaults(ItemID.WoodWall);p.inventory[1].stack=3;
                Runtime.BeginAreaWallTool(true);PointAt(80,75);PointAt(81,76);Runtime.ConfirmAreaWalls();Finish();
                check(Runtime.AreaWallsChanged==4 && p.inventory[0].IsAir && p.inventory[1].stack==1,"bulk placement crosses material stacks with exact total consumption");Runtime.CancelAreaWallTool();
                p.inventory[0].SetDefaults(ItemID.WoodWall);p.inventory[0].stack=1;Runtime.BeginAreaWallTool(true);PointAt(80,75);PointAt(81,76);Runtime.ConfirmAreaWalls();Finish();
                check(Runtime.AreaWallsChanged==0 && p.inventory[0].stack==1 && !Runtime.ConfirmAreaWalls(),"already filled rectangles consume no materials and completed work cannot be rerun");Runtime.CancelAreaWallTool();
                p.inventory[0].SetDefaults(ItemID.WoodWall);p.inventory[0].stack=1;p.inventory[1].SetDefaults(ItemID.WoodWall);p.inventory[1].stack=4;
                Runtime.BeginAreaWallTool(true);PointAt(83,75);PointAt(84,76);p.inventory[0].SetDefaults(ItemID.StoneBlock);p.inventory[0].stack=12;Runtime.ConfirmAreaWalls();Finish();
                check(Runtime.AreaWallsChanged==4 && p.inventory[0].type==ItemID.StoneBlock && p.inventory[0].stack==12 && p.inventory[1].IsAir,"changing held items after selection never changes the wall material or consumes unrelated items");Runtime.CancelAreaWallTool();
                Runtime.BeginAreaWallTool(false);
                check(!Runtime.SetAreaWallPoint(new Vector2(float.NaN,100)) && !Runtime.SetAreaWallPoint(Vector2.Zero) && Runtime.AreaWallRectangle==Rectangle.Empty,"invalid and world-edge points never form an editable rectangle");
                var hudField=typeof(Runtime).GetField("areaHudRaw",flags);hudField.SetValue(null,new Rectangle(90,90,50,50));
                typeof(Runtime).GetField("areaLastRight",flags).SetValue(null,false);
                typeof(Runtime).GetMethod("UpdateAreaWallInput",flags).Invoke(null,new object[]{new MouseState(100,100,0,ButtonState.Released,ButtonState.Released,ButtonState.Pressed,ButtonState.Released,ButtonState.Released)});
                check((int)typeof(Runtime).GetField("areaWallPhase",flags).GetValue(null)==0,"right-clicking the bulk-wall HUD does not select the tile behind it");Runtime.CancelAreaWallTool();
                Main.tile[85,75].wall=WallID.DirtUnsafe;Runtime.BeginAreaWallTool(false);PointAt(85,75);PointAt(85,75);Runtime.ConfirmAreaWalls();
                Main.drawingPlayerChat=true;Runtime.UpdateAreaWalls();Main.drawingPlayerChat=false;
                check(!Runtime.AreaWallToolActive && Main.tile[85,75].wall==WallID.DirtUnsafe,"entering chat cancels queued wall edits before any modification");
                Runtime.BeginAreaWallTool(false);PointAt(85,75);PointAt(85,75);Runtime.ConfirmAreaWalls();typeof(Runtime).GetField("areaWallWorld",flags).SetValue(null,Main.worldID+1);Runtime.UpdateAreaWalls();
                check(!Runtime.AreaWallToolActive && Main.tile[85,75].wall==WallID.DirtUnsafe,"changing worlds invalidates the previous rectangle before processing");
                Main.tile[80,70].wall=WallID.DirtUnsafe;Runtime.BeginAreaWallTool(false);PointAt(80,70);PointAt(80,70);Runtime.CancelAreaWallTool();Runtime.UpdateAreaWalls();
                check(Main.tile[80,70].wall==WallID.DirtUnsafe,"cancelling a preview never changes walls");
                for(int x=40;x<50;x++)for(int y=60;y<70;y++)Main.tile[x,y].wall=WallID.DirtUnsafe;
                Runtime.BeginAreaWallTool(false);PointAt(40,60);PointAt(49,69);Runtime.ConfirmAreaWalls();Runtime.UpdateAreaWalls();int count=Runtime.AreaWallsChanged;
                Runtime.CancelAreaWallTool();Runtime.UpdateAreaWalls();check(count>0 && count<=64 && Runtime.AreaWallsChanged==count,"large jobs are bounded per frame and stop immediately on cancellation");
                Main.netMode=1;check(!Runtime.BeginAreaWallTool(false),"bulk world edits cannot silently run in an unmodified multiplayer server");Main.netMode=0;
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-building-settings.ini");
                Runtime.WallViewEnabled=true;Runtime.Save();Runtime.WallViewEnabled=false;Runtime.Load();check(Runtime.WallViewEnabled,"wall-view toggle persists while destructive area selections are not saved");
            }
            finally
            {
                Runtime.ConfigOverride=null;Runtime.CancelAreaWallTool();Runtime.EndWallViewDraw();Runtime.WallViewEnabled=oldView;
                Main.player[Main.myPlayer]=oldPlayer;Main.tile=oldTiles;Main.netMode=oldMode;
            }
            return results.ToArray();
        }
    }
}
