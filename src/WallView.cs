using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.Graphics;
using Terraria.GameContent.Drawing;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool WallViewEnabled=false;
        public static Keys WallViewKey=Keys.None;
        private static bool wallViewBinding;
        private static bool wallViewDrawing;
        private static bool WallViewKeyAllowed(Keys key)
        {
            return Enum.IsDefined(typeof(Keys),key) && key!=Keys.Escape && key!=Keys.Enter && key!=Keys.Back && key!=Keys.Delete
                && key!=Keys.LeftShift && key!=Keys.RightShift && key!=Keys.LeftControl && key!=Keys.RightControl
                && key!=Keys.LeftAlt && key!=Keys.RightAlt && key!=Keys.LeftWindows && key!=Keys.RightWindows;
        }
        public static bool SetWallViewKey(int value)
        {
            Keys key=(Keys)value;if(!WallViewKeyAllowed(key))return false;
            WallViewKey=key;return true;
        }
        private static bool WallViewModifiers(KeyboardState state)
        {
            return state.IsKeyDown(Keys.LeftShift) || state.IsKeyDown(Keys.RightShift) || state.IsKeyDown(Keys.LeftControl)
                || state.IsKeyDown(Keys.RightControl) || state.IsKeyDown(Keys.LeftAlt) || state.IsKeyDown(Keys.RightAlt)
                || state.IsKeyDown(Keys.LeftWindows) || state.IsKeyDown(Keys.RightWindows);
        }
        public static void UpdateWallViewHotkey(KeyboardState state,KeyboardState previous)
        {
            if(wallViewBinding && (!panelOpen || tab!=9))wallViewBinding=false;
            if(Main.instance!=null && !Main.instance.IsActive)return;
            if(wallViewBinding)
            {
                if(state.IsKeyDown(Keys.Escape) && previous.IsKeyUp(Keys.Escape)){wallViewBinding=false;return;}
                if(WallViewModifiers(state))return;
                foreach(Keys key in state.GetPressedKeys())
                {
                    if(previous.IsKeyDown(key))continue;
                    if(key==Keys.Back || key==Keys.Delete){WallViewKey=Keys.None;wallViewBinding=false;Save();return;}
                    if(key!=Keys.None && SetWallViewKey((int)key)){wallViewBinding=false;Save();return;}
                }
                return;
            }
            if(WallViewKey==Keys.None || !Playable() || Main.netMode==2 || Main.LocalPlayer.ghost || panelOpen
                || Main.ingameOptionsWindow || Main.inFancyUI || Main.blockInput || TextInput() || limitEditing
                || PlayerInput.WritingText || Main.CurrentInputTextTakerOverride!=null || WallViewModifiers(state))return;
            if(state.IsKeyDown(WallViewKey) && previous.IsKeyUp(WallViewKey))
            {WallViewEnabled=!WallViewEnabled;Save();}
        }
        public static bool WallViewActive()
        {return WallViewEnabled && !Main.gameMenu && Main.netMode!=2 && Main.LocalPlayer!=null && Main.LocalPlayer.active;}
        public static bool SkipWallViewTiles(bool intoRenderTargets)
        {return WallViewActive() && !intoRenderTargets;}
        public static bool ForceDirectWallView(bool original)
        {return original || WallViewActive();}
        public static void BeginWallViewDraw(bool intoRenderTargets)
        {wallViewDrawing=WallViewActive() && !intoRenderTargets;}
        public static void EndWallViewDraw(){wallViewDrawing=false;}
        public static bool RevealWallView(){return wallViewDrawing;}
        public static void WallViewScreenDrawArea(bool useOffscreenRange,out Vector2 drawOffset,out int firstX,out int lastX,out int firstY,out int lastY)
        {
            // Inspection draws directly to the screen even when normal walls use a render target.
            // Keep the native camera/zoom bounds, without that target's padding in this scope.
            TileDrawing.GetScreenDrawArea(useOffscreenRange && !wallViewDrawing,out drawOffset,out firstX,out lastX,out firstY,out lastY);
        }
        public static Color WallViewColor(int x,int y)
        {return wallViewDrawing?Color.White:Lighting.GetColor(x,y);}
        public static void WallViewCornerColors(int x,int y,out VertexColors colors,float scale)
        {if(wallViewDrawing)colors=new VertexColors(Color.White*scale);else Lighting.GetCornerColors(x,y,out colors,scale);}
        public static void DrawVisibleTileLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Color color)
        {if(!WallViewActive())batch.Draw(texture,position,color);}
    }
}
