using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.ID;
using Terraria.UI;

namespace TerrariaAssist
{
    public static class MerchantBaitTests
    {
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            var oldPlayer=Main.LocalPlayer;var oldInstance=Main.instance;var oldMouse=Main.mouseItem;var oldKeys=Main.keyState;var oldTiles=Main.tile;
            bool oldWood=Runtime.MerchantWoodEnabled,oldBait=Runtime.MerchantBaitEnabled,oldMaterials=Runtime.MerchantMaterialsEnabled,oldLeft=Main.mouseLeft,oldRight=Main.mouseRight;int oldShop=Main.npcShop;string oldConfig=Runtime.ConfigOverride;
            var p=new Player(){whoAmI=Main.myPlayer,active=true};Main.player[Main.myPlayer]=p;
            try
            {
                Main.netMode=0;Main.gameMenu=false;Main.SetNPCShopIndex(1);Main.cursorOverride=0;Main.superFastStack=0;Main.keyState=new KeyboardState();ItemSlot.ShiftForcedOn=false;
                Runtime.MerchantWoodEnabled=false;Runtime.MerchantBaitEnabled=true;Main.tile=null;
                Runtime.MerchantMaterialsEnabled=false;
                var shop=Chest.CreateShop();shop.FillWithEmptyInstances();Runtime.AddMerchantWoods(shop,1);
                check(shop.item.OfType<MerchantBaitStock>().Count()==3 && !shop.item.Any(i=>i is MerchantWoodBundle),"merchant sells all three bait grades independently of wood and without a world scan");
                Runtime.AddMerchantWoods(shop,1);check(shop.item.OfType<MerchantBaitStock>().Count()==3,"repeated catalog setup never duplicates bait entries");
                Runtime.MerchantWoodEnabled=true;var crowded=Chest.CreateShop();crowded.FillWithEmptyInstances();for(int i=0;i<39;i++)crowded.item[i].SetDefaults(ItemID.Torch);
                Item buyback=new Item();buyback.SetDefaults(ItemID.StoneBlock);buyback.buyOnce=true;crowded.item[39]=buyback;
                Runtime.AddMerchantWoods(crowded,1);
                check(crowded.item.Count(i=>i.type==ItemID.Torch)==39 && crowded.item.OfType<MerchantWoodBundle>().Count()==10 && crowded.item.OfType<MerchantBaitStock>().Count()==3 && Object.ReferenceEquals(crowded.item[crowded.maxItems-1],buyback),"expanded catalog retains native stock, all wood/bait and the reserved buyback slot");
                var other=Chest.CreateShop();Runtime.AddMerchantWoods(other,2);check(!other.item.Any(i=>i is MerchantBaitStock),"bait additions affect only the merchant");
                Main.tile=oldTiles;var native=Chest.CreateShop();native.SetupShop(1);check(native.item.OfType<MerchantBaitStock>().Count()==3,"actual merchant SetupShop hook includes three bait grades");
                var dummy=(Main)FormatterServices.GetUninitializedObject(typeof(Main));dummy.shop=new Chest[100];dummy.shop[1]=native;Main.instance=dummy;
                var handle=typeof(ItemSlot).GetMethod("HandleShopSlot",BindingFlags.NonPublic|BindingFlags.Static);
                int[] types={ItemID.ApprenticeBait,ItemID.JourneymanBait,ItemID.MasterBait},prices={200,400,1000};
                for(int i=0;i<types.Length;i++)
                {
                    var stock=native.item.First(item=>item is MerchantBaitStock && item.type==types[i]);int slot=Array.IndexOf(native.item,stock);
                    foreach(float adjustment in new[]{0.75f,1f,1.5f})
                    {p.currentShoppingSettings.PriceAdjustment=adjustment;p.discountAvailable=true;long sell,buy;p.GetItemExpectedPrice(stock,out sell,out buy);check(buy==prices[i],"bait type "+types[i]+" keeps exact copper price "+prices[i]+" at shop adjustment "+adjustment);}
                    p.inventory[50].SetDefaults(ItemID.SilverCoin);p.inventory[50].stack=100;Main.mouseItem=new Item();Main.mouseLeft=true;Main.mouseRight=false;Main.stackSplit=0;
                    long before=Utils.CoinsCount(p.inventory);handle.Invoke(null,new object[]{native.item,slot,false,true});long after=Utils.CoinsCount(p.inventory);
                    check(before-after==prices[i] && Main.mouseItem.type==types[i] && Main.mouseItem.stack==1,"native purchase charges the specified unit price and grants one bait of type "+types[i]);
                    check(!(Main.mouseItem is MerchantBaitStock) && !Main.mouseItem.isAShopItem && Main.mouseItem.shopCustomPrice==null,"purchased bait remains a normal vanilla item with no shop metadata");
                }
                int masterSlot=Array.FindIndex(native.item,item=>item is MerchantBaitStock && item.type==ItemID.MasterBait);
                p.inventory[50].SetDefaults(ItemID.SilverCoin);p.inventory[50].stack=100;Main.mouseItem=new Item();Main.keyState=new KeyboardState(Keys.LeftShift);Main.stackSplit=0;
                long coins=Utils.CoinsCount(p.inventory);handle.Invoke(null,new object[]{native.item,masterSlot,false,true});
                check(coins-Utils.CoinsCount(p.inventory)==10000 && Main.mouseItem.stack==10,"native Shift purchase grants ten master bait for one gold");
                Main.keyState=new KeyboardState();Main.mouseLeft=false;Main.mouseRight=true;Main.stackSplit=0;p.inventory[50].SetDefaults(ItemID.SilverCoin);p.inventory[50].stack=20;
                coins=Utils.CoinsCount(p.inventory);handle.Invoke(null,new object[]{native.item,masterSlot,true,false});check(coins-Utils.CoinsCount(p.inventory)==1000 && Main.mouseItem.stack==11,"native right-click purchases one additional master bait for ten silver");
                Runtime.MerchantBaitEnabled=false;Main.stackSplit=0;coins=Utils.CoinsCount(p.inventory);handle.Invoke(null,new object[]{native.item,masterSlot,true,false});
                check(Utils.CoinsCount(p.inventory)==coins && Main.mouseItem.stack==11,"disabling bait sales blocks stale stock from further purchases");
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-merchant-bait.ini");Runtime.Save();Runtime.MerchantBaitEnabled=true;Runtime.Load();check(!Runtime.MerchantBaitEnabled,"merchant bait toggle persists independently of wood sales");
            }
            finally
            {
                Runtime.ConfigOverride=oldConfig;Runtime.MerchantWoodEnabled=oldWood;Runtime.MerchantBaitEnabled=oldBait;Runtime.MerchantMaterialsEnabled=oldMaterials;
                Main.player[Main.myPlayer]=oldPlayer;Main.instance=oldInstance;Main.mouseItem=oldMouse;Main.keyState=oldKeys;Main.tile=oldTiles;Main.SetNPCShopIndex(oldShop);Main.mouseLeft=oldLeft;Main.mouseRight=oldRight;
            }
            return results.ToArray();
        }
    }
}
