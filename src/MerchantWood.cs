using System;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.UI;

namespace TerrariaAssist
{
    // Shop/hover copies only; purchases create ordinary vanilla Item instances.
    public sealed class MerchantWoodBundle : Item
    {
        public MerchantWoodBundle(int wood)
        {
            SetDefaults(wood);stack=100;isAShopItem=true;shopCustomPrice=1;
            SetNameOverride(Name+"（100个/组）");
        }
    }
    public abstract class MerchantFixedPriceStock : Item
    {
        public readonly int Group;
        protected MerchantFixedPriceStock(int type,int price,int group)
        {SetDefaults(type);stack=1;isAShopItem=true;shopCustomPrice=price;Group=group;}
        public bool Enabled {get{return Group==1?Runtime.MerchantBaitEnabled:Runtime.MerchantMaterialsEnabled;}}
    }
    public sealed class MerchantBaitStock : MerchantFixedPriceStock
    {
        public MerchantBaitStock(int type,int price):base(type,price,1){}
    }
    public sealed class MerchantMaterialStock : MerchantFixedPriceStock
    {
        public MerchantMaterialStock(int type,int price):base(type,price,2){}
    }
    public static partial class Runtime
    {
        public static bool MerchantWoodEnabled=true;
        public static bool MerchantBaitEnabled=true;
        public static bool MerchantMaterialsEnabled=true;
        private static readonly int[] merchantBaits={ItemID.ApprenticeBait,ItemID.JourneymanBait,ItemID.MasterBait};
        private static readonly int[] merchantBaitPrices={200,400,1000};
        private static readonly int[] merchantMaterials={ItemID.SoulofLight,ItemID.SoulofNight,ItemID.GuideVoodooDoll};
        private static readonly int[] merchantMaterialPrices={300,300,10000};
        private static readonly int[] merchantWoods={ItemID.Wood,ItemID.Ebonwood,ItemID.RichMahogany,
            ItemID.Pearlwood,ItemID.Shadewood,ItemID.BorealWood,ItemID.PalmWood,ItemID.AshWood,
            ItemID.DynastyWood,ItemID.SpookyWood};

        public static void AddMerchantWoods(Chest shop,int shopType)
        {
            if((!MerchantWoodEnabled && !MerchantBaitEnabled && !MerchantMaterialsEnabled) || shopType!=1 || Main.netMode==2 || shop==null || shop.item==null)return;
            int empty=0,needed=0;
            for(int j=0;j<shop.maxItems-1;j++)if(shop.item[j]==null || shop.item[j].IsAir)empty++;
            if(MerchantWoodEnabled)foreach(int wood in merchantWoods)if(!HasMerchantStock(shop,wood,0))needed++;
            if(MerchantBaitEnabled)foreach(int bait in merchantBaits)if(!HasMerchantStock(shop,bait,1))needed++;
            if(MerchantMaterialsEnabled)foreach(int material in merchantMaterials)if(!HasMerchantStock(shop,material,2))needed++;
            // Our native shop-grid hook shows additional rows when needed.
            if(empty<needed)
            {
                int old=shop.maxItems;
                Item buyback=shop.item[old-1];
                shop.Resize(((old+needed-empty+9)/10)*10);
                for(int j=old;j<shop.maxItems;j++)if(shop.item[j]==null)shop.item[j]=new Item();
                if(buyback!=null && !buyback.IsAir){shop.item[shop.maxItems-1]=buyback;shop.item[old-1]=new Item();}
            }
            if(MerchantWoodEnabled)foreach(int wood in merchantWoods)if(!HasMerchantStock(shop,wood,0))InsertMerchantStock(shop,new MerchantWoodBundle(wood));
            if(MerchantBaitEnabled)for(int i=0;i<merchantBaits.Length;i++)if(!HasMerchantStock(shop,merchantBaits[i],1))InsertMerchantStock(shop,new MerchantBaitStock(merchantBaits[i],merchantBaitPrices[i]));
            if(MerchantMaterialsEnabled)for(int i=0;i<merchantMaterials.Length;i++)if(!HasMerchantStock(shop,merchantMaterials[i],2))InsertMerchantStock(shop,new MerchantMaterialStock(merchantMaterials[i],merchantMaterialPrices[i]));
        }
        private static bool HasMerchantStock(Chest shop,int type,int group)
        {for(int j=0;j<shop.maxItems-1;j++)if(shop.item[j]!=null && shop.item[j].type==type && (group==0?shop.item[j] is MerchantWoodBundle:shop.item[j] is MerchantFixedPriceStock && ((MerchantFixedPriceStock)shop.item[j]).Group==group))return true;return false;}
        private static void InsertMerchantStock(Chest shop,Item stock)
        {for(int j=0;j<shop.maxItems-1;j++)if(shop.item[j]==null || shop.item[j].IsAir){shop.item[j]=stock;return;}}
        public static int WoodShopRows(Chest shop)
        {return Math.Max(4,(shop.maxItems+9)/10);}
        public static int MerchantShopRows()
        {return Main.npcShop==1 && Main.instance!=null ? WoodShopRows(Main.instance.shop[1]) : 4;}
        public static float MerchantShopHeight(){return MerchantShopRows()*56f;}
        public static int WoodShopGamepadPoint(int original,int context,int slot)
        {return context==15 && slot>=40 ? -1 : original;}
        public static void PriceWoodBundle(Item item,ref long selling,ref long buying)
        {if(item is MerchantWoodBundle){selling=buying=1;}else if(item is MerchantFixedPriceStock){selling=buying=item.shopCustomPrice.Value;}}
        public static int WoodBundleDisplayCount(int original,Item item)
        {return item is MerchantWoodBundle ? (ItemSlot.CanBulkBuy(item)?10:1) : original;}
        public static bool TryBuyWoodBundle(Item[] inv,int slot,bool rightClickIsValid,bool leftClickIsValid)
        {
            if(inv!=null && slot>=0 && slot<inv.Length && inv[slot] is MerchantFixedPriceStock)return !((MerchantFixedPriceStock)inv[slot]).Enabled || Main.netMode==2 || Main.npcShop!=1;
            if(inv==null || slot<0 || slot>=inv.Length || !(inv[slot] is MerchantWoodBundle))return false;
            if(!MerchantWoodEnabled || Main.netMode==2 || Main.npcShop!=1 || Main.cursorOverride==2)return true;
            bool click=(Main.mouseRight && rightClickIsValid) || (Main.mouseLeft && leftClickIsValid);
            Item stock=inv[slot],held=Main.mouseItem;
            if(Main.stackSplit>1 || !click || (!held.IsAir && !Item.CanStack(held,stock)))return true;
            int room=held.IsAir?stock.maxStack:held.maxStack-held.stack;
            int wanted=Math.Min((Main.superFastStack+1)*(ItemSlot.CanBulkBuy(stock)?10:1),room/100);
            Player player=Main.LocalPlayer;int bought=AffordableWoodBundles(player,wanted);
            if(bought>0 && player.BuyItem(bought))
            {
                if(held.IsAir){held.SetDefaults(stock.type);held.stack=0;}
                held.stack+=100*bought;
                SoundEngine.PlaySound(18);ItemSlot.RefreshStackSplitCooldown();
                ItemSlot.AnnounceTransfer(new ItemSlot.ItemTransferInfo(held,15,21,bought*100));
            }
            return true;
        }
        private static int AffordableWoodBundles(Player player,int wanted)
        {
            if(wanted<=0)return 0;
            long available=Math.Min(wanted,Utils.CoinsCount(player.inventory,58,57,56,55,54));
            if(available<wanted)available+=Math.Min(wanted-available,Utils.CoinsCount(player.bank.item));
            if(available<wanted)available+=Math.Min(wanted-available,Utils.CoinsCount(player.bank2.item));
            if(available<wanted)available+=Math.Min(wanted-available,Utils.CoinsCount(player.bank3.item));
            if(available<wanted)available+=Math.Min(wanted-available,Utils.CoinsCount(player.bank4.item));
            return (int)available;
        }
    }
}
