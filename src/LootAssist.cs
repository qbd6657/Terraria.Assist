using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool GatherVeinDropsEnabled=true,ScreenPickupEnabled=true;
        private static bool veinDropCapture;
        private static Vector2 veinGatherPoint;
        private static readonly Dictionary<int,WorldItem> veinGatherStacks=new Dictionary<int,WorldItem>();
        private static readonly List<WorldItem> veinNewDrops=new List<WorldItem>();
        private static Player lootScanPlayer;
        private static bool lootScanActive,lootLastVisible;
        private static Matrix lootScanView;
        private static Vector2 lootScanPosition;
        private static int lootScanWidth,lootScanHeight;
        private static WorldItem lootLastItem;

        public static void CancelVeinDropCapture()
        {veinDropCapture=false;veinNewDrops.Clear();}
        public static void BeginLootScan(Player player)
        {
            lootScanActive=ScreenLootActive(player) && Main.GameViewMatrix!=null;
            lootScanPlayer=player;lootLastItem=null;
            if(!lootScanActive)return;
            lootScanView=Main.GameViewMatrix.TransformationMatrix;lootScanPosition=Main.screenPosition;
            lootScanWidth=Main.screenWidth;lootScanHeight=Main.screenHeight;
        }
        public static void EndLootScan()
        {lootScanPlayer=null;lootLastItem=null;lootScanActive=false;}
        private static bool ScreenLootFor(Player player)
        {return Object.ReferenceEquals(lootScanPlayer,player)?lootScanActive:ScreenLootActive(player);}

        private static void BeginVeinDropCapture(Player player,int x,int y,int power)
        {
            veinDropCapture=false;
            veinNewDrops.Clear();
            if(!GatherVeinDropsEnabled || Main.netMode!=0 || player.whoAmI!=Main.myPlayer
                || power<=0 || !WorldGen.InWorld(x,y,1) || (!veinBusy && veinQueue.Count!=0))return;
            Tile tile=Main.tile[x,y];
            if(tile==null || !tile.active() || !CanStartChain(tile.type))return;
            if(!veinBusy){veinGatherPoint=new Vector2(x*16+8,y*16+8);veinGatherStacks.Clear();}
            veinDropCapture=true;
        }
        // Runs only at the original item-spawn return. Never searches or moves
        // pre-existing drops in the world, and retains original spawn quantities.
        public static int GatherVeinDrop(int index)
        {
            if(!veinDropCapture || !GatherVeinDropsEnabled || Main.netMode!=0 || index<0 || index>=400)return index;
            WorldItem drop=Main.item[index];
            if(drop==null || !drop.active)return index;
            veinNewDrops.Add(drop);return index;
        }
        private static void EndVeinDropCapture()
        {
            veinDropCapture=false;
            if(GatherVeinDropsEnabled && Main.netMode==0)
                foreach(WorldItem drop in veinNewDrops)ConsolidateVeinDrop(drop);
            veinNewDrops.Clear();
        }
        private static void ConsolidateVeinDrop(WorldItem drop)
        {
            if(!drop.active || !Object.ReferenceEquals(Main.item[drop.whoAmI],drop))return;
            drop.Center=veinGatherPoint;drop.velocity=Vector2.Zero;
            int key=(drop.type<<8)|drop.prefix;WorldItem pile;veinGatherStacks.TryGetValue(key,out pile);
            if(pile!=null && pile!=drop && pile.active && pile.whoAmI>=0 && pile.whoAmI<400
                && Object.ReferenceEquals(Main.item[pile.whoAmI],pile) && Item.CanStack(pile.inner,drop.inner)
                && pile.inner.CanPassivelyStackInWorld() && drop.inner.CanPassivelyStackInWorld())
            {
                int transfer=Math.Min(drop.stack,pile.maxStack-pile.stack);
                if(transfer>0){pile.stack+=transfer;drop.stack-=transfer;if(drop.stack==0)drop.TurnToAir();}
            }
            if(drop.active)veinGatherStacks[key]=drop;
        }
        public static bool ScreenLootActive(Player player)
        {
            return ScreenPickupEnabled && player!=null && player.whoAmI==Main.myPlayer && player.active
                && !player.dead && !player.ghost && Main.netMode!=2 && !Main.gameMenu && !Main.mapFullscreen
                && !Main.ingameOptionsWindow && !Main.inFancyUI && !panelOpen;
        }
        public static bool LootOnScreen(WorldItem item)
        {
            if(item==null || !item.active || Main.GameViewMatrix==null)return false;
            bool cached=lootScanPlayer!=null && lootScanActive;
            if(cached && Object.ReferenceEquals(lootLastItem,item))return lootLastVisible;
            Matrix view=cached?lootScanView:Main.GameViewMatrix.TransformationMatrix;
            Vector2 center=Vector2.Transform(item.Center-(cached?lootScanPosition:Main.screenPosition),view);
            float halfWidth=(Math.Abs(view.M11)*item.width+Math.Abs(view.M21)*item.height)*0.5f;
            float halfHeight=(Math.Abs(view.M12)*item.width+Math.Abs(view.M22)*item.height)*0.5f;
            bool visible=center.X+halfWidth>=0 && center.X-halfWidth<=(cached?lootScanWidth:Main.screenWidth)
                && center.Y+halfHeight>=0 && center.Y-halfHeight<=(cached?lootScanHeight:Main.screenHeight);
            if(cached){lootLastItem=item;lootLastVisible=visible;}
            return visible;
        }
        // Called by the native per-item pickup scan, retaining its ownership,
        // shimmer, grab delay, ItemSpace and inventory insertion checks.
        public static int ScreenGrabRange(int originalRange,Player player,WorldItem item)
        {
            if(!ScreenLootFor(player) || !LootOnScreen(item))return originalRange;
            Vector2 offset=item.Center-player.Center;
            return Math.Max(originalRange,(int)Math.Ceiling(Math.Max(Math.Abs(offset.X),Math.Abs(offset.Y)))+32);
        }
        public static void BoostScreenPull(Player player,WorldItem item)
        {
            if(!ScreenLootFor(player) || !LootOnScreen(item))return;
            Vector2 offset=player.Center-item.Center;float distance=offset.Length();
            item.velocity=distance>0.001f ? offset*(Math.Min(distance,24f)/distance) : Vector2.Zero;
        }
    }
}
