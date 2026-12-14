using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Microsoft.Xna.Framework.Graphics;
using XColor=Microsoft.Xna.Framework.Color;
using XRect=Microsoft.Xna.Framework.Rectangle;
using Vector2=Microsoft.Xna.Framework.Vector2;

namespace TerrariaAssist
{
    internal static class CleanUi
    {
        private static Texture2D pixel;
        private static readonly Dictionary<string,Texture2D> glyphs=new Dictionary<string,Texture2D>();
        private static readonly Dictionary<string,int> lastUsed=new Dictionary<string,int>();
        private static readonly List<Texture2D> retired=new List<Texture2D>();
        private static int frame;
        private static int measuredBottom;
        private static bool measuring;
        internal static void BeginMeasure(int top)
        {
            measuredBottom=top;
            measuring=true;
        }
        internal static int EndMeasure()
        {
            measuring=false;
            return measuredBottom;
        }
        private static void Measure(XRect box)
        {
            if(measuring)measuredBottom=Math.Max(measuredBottom,box.Bottom);
        }
        public static void BeginFrame()
        {
            frame++;
            foreach(var texture in retired)texture.Dispose();retired.Clear();
        }
        public static void Fill(SpriteBatch sb,XRect rect,XColor color)
        {
            Measure(rect);
            if(pixel==null || pixel.IsDisposed || pixel.GraphicsDevice!=sb.GraphicsDevice)
            {if(pixel!=null && !pixel.IsDisposed)retired.Add(pixel);pixel=new Texture2D(sb.GraphicsDevice,1,1);pixel.SetData(new[]{XColor.White});}
            sb.Draw(pixel,rect,color);
        }
        public static void Card(SpriteBatch sb,XRect rect,XColor background)
        {
            Fill(sb,rect,new XColor(204,216,229));
            Fill(sb,new XRect(rect.X+1,rect.Y+1,rect.Width-2,rect.Height-2),background);
        }
        public static void Text(SpriteBatch sb,string text,XRect box,int size,XColor color,bool centered=false,bool bold=false)
        {
            if(String.IsNullOrEmpty(text) || box.Width<=0 || box.Height<=0)return;
            Measure(box);
            string key=size+"|"+bold+"|"+text;Texture2D texture;
            if(!glyphs.TryGetValue(key,out texture) || texture.IsDisposed || texture.GraphicsDevice!=sb.GraphicsDevice)
            {
                if(texture!=null){if(!texture.IsDisposed)retired.Add(texture);glyphs.Remove(key);lastUsed.Remove(key);}
                if(glyphs.Count>=256)
                {
                    string oldest=null;int oldestFrame=int.MaxValue;
                    foreach(var entry in lastUsed)if(entry.Value<frame-1 && entry.Value<oldestFrame){oldest=entry.Key;oldestFrame=entry.Value;}
                    if(oldest!=null){retired.Add(glyphs[oldest]);glyphs.Remove(oldest);lastUsed.Remove(oldest);}
                }
                using(var font=new Font("Microsoft YaHei UI",size*2,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                using(var probe=new Bitmap(1,1))
                using(var measure=Graphics.FromImage(probe))
                {
                    var metrics=measure.MeasureString(text,font,8192,StringFormat.GenericTypographic);
                    using(var bitmap=new Bitmap((int)Math.Ceiling(metrics.Width)+16,(int)Math.Ceiling(metrics.Height)+16,PixelFormat.Format32bppArgb))
                    {
                        using(var g=Graphics.FromImage(bitmap))
                        {g.Clear(System.Drawing.Color.Transparent);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.DrawString(text,font,Brushes.White,8,8,StringFormat.GenericTypographic);}
                        int left=bitmap.Width,top=bitmap.Height,right=0,bottom=0;
                        var data=bitmap.LockBits(new System.Drawing.Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                        byte[] bytes=new byte[data.Stride*data.Height];System.Runtime.InteropServices.Marshal.Copy(data.Scan0,bytes,0,bytes.Length);bitmap.UnlockBits(data);
                        for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++)if(bytes[y*data.Stride+x*4+3]>0)
                        {left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x);bottom=Math.Max(bottom,y);}
                        if(left>right)return;
                        int width=right-left+1,height=bottom-top+1;
                        XColor[] pixels=new XColor[width*height];
                        for(int row=0;row<height;row++)for(int col=0;col<width;col++)
                        {byte alpha=bytes[(top+row)*data.Stride+(left+col)*4+3];pixels[row*width+col]=new XColor(alpha,alpha,alpha,alpha);}
                        texture=new Texture2D(sb.GraphicsDevice,width,height);texture.SetData(pixels);
                    }
                }
                glyphs[key]=texture;
            }
            lastUsed[key]=frame;
            float scale=Math.Min(0.5f,Math.Min((float)box.Width/texture.Width,(float)box.Height/texture.Height));
            float drawX=box.X+(centered?(box.Width-texture.Width*scale)/2:0);
            float drawY=box.Y+(box.Height-texture.Height*scale)/2;
            sb.Draw(texture,new Vector2((float)Math.Floor(drawX),(float)Math.Floor(drawY)),null,color,0,Vector2.Zero,scale,SpriteEffects.None,0);
        }
    }
}

