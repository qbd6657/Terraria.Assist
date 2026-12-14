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
    public static class MerchantMaterialTests
    {
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            var oldPlayer=Main.LocalPlayer;var oldInstance=Main.instance;var oldMouse=Main.mouseItem;var oldKeys=Main.keyState;var oldTiles=Main.tile;
            bool oldWood=Runtime.MerchantWoodEnabled,oldBait=Runtime.MerchantBaitEnabled,oldMaterials=Runtime.MerchantMaterialsEnabled,oldLeft=Main.mouseLeft,oldRight=Main.mouseRight;
            int oldShop=Main.npcShop;string oldConfig=Runtime.ConfigOverride;var p=new Player(){whoAmI=Main.myPlayer,active=true};Main.player[Main.myPlayer]=p;
            Action fund=()=>{foreach(var wallet in new[]{p.inventory,p.bank.item,p.bank2.item,p.bank3.item,p.bank4.item})foreach(var item in wallet)if(item.IsACoin)item.TurnToAir();p.inventory[50].SetDefaults(ItemID.GoldCoin);p.inventory[50].stack=20;};
            try
            {
                Main.netMode=0;Main.gameMenu=false;Main.SetNPCShopIndex(1);Main.cursorOverride=0;Main.superFastStack=0;Main.keyState=new KeyboardState();ItemSlot.ShiftForcedOn=false;
                Runtime.MerchantWoodEnabled=false;Runtime.MerchantBaitEnabled=false;Runtime.MerchantMaterialsEnabled=true;Main.tile=null;
                var shop=Chest.CreateShop();shop.FillWithEmptyInstances();Runtime.AddMerchantWoods(shop,1);Runtime.AddMerchantWoods(shop,1);
                check(shop.item.OfType<MerchantMaterialStock>().Count()==3 && !shop.item.Any(i=>i is MerchantWoodBundle || i is MerchantBaitStock),"light/night/doll catalog works without world scanning, wood or bait sales, and does not duplicate entries");
                var other=Chest.CreateShop();Runtime.AddMerchantWoods(other,2);check(!other.item.Any(i=>i is MerchantMaterialStock),"soul/doll stock is restricted to the merchant");
                Runtime.MerchantWoodEnabled=true;Runtime.MerchantBaitEnabled=true;
                var full=Chest.CreateShop();full.FillWithEmptyInstances();for(int i=0;i<39;i++)full.item[i].SetDefaults(ItemID.Torch);
                var buyback=new Item();buyback.SetDefaults(ItemID.StoneBlock);buyback.buyOnce=true;full.item[39]=buyback;Runtime.AddMerchantWoods(full,1);
                check(full.item.Count(i=>i.type==ItemID.Torch)==39 && full.item.OfType<MerchantWoodBundle>().Count()==10 && full.item.OfType<MerchantBaitStock>().Count()==3 && full.item.OfType<MerchantMaterialStock>().Count()==3 && Object.ReferenceEquals(full.item[full.maxItems-1],buyback),"all sixteen additions coexist with native goods and the reserved buyback slot");
                Main.tile=oldTiles;var native=Chest.CreateShop();native.SetupShop(1);check(native.item.OfType<MerchantMaterialStock>().Count()==3,"actual merchant SetupShop includes Soul of Light, Soul of Night and Guide Voodoo Doll");
                var dummy=(Main)FormatterServices.GetUninitializedObject(typeof(Main));dummy.shop=new Chest[100];dummy.shop[1]=native;Main.instance=dummy;
                var handle=typeof(ItemSlot).GetMethod("HandleShopSlot",BindingFlags.NonPublic|BindingFlags.Static);
                int[] types={ItemID.SoulofLight,ItemID.SoulofNight,ItemID.GuideVoodooDoll},prices={300,300,10000};
                for(int i=0;i<types.Length;i++)
                {
                    int slot=Array.FindIndex(native.item,item=>item is MerchantMaterialStock && item.type==types[i]);Item stock=native.item[slot];
                    foreach(float adjustment in new[]{0.75f,1f,1.5f})
                    {p.currentShoppingSettings.PriceAdjustment=adjustment;p.discountAvailable=true;long sell,buy;p.GetItemExpectedPrice(stock,out sell,out buy);check(buy==prices[i],"material "+types[i]+" keeps fixed copper price "+prices[i]+" at adjustment "+adjustment);}
                    fund();Main.mouseItem=new Item();Main.mouseLeft=true;Main.mouseRight=false;Main.stackSplit=0;long before=Utils.CoinsCount(p.inventory);
                    handle.Invoke(null,new object[]{native.item,slot,false,true});
                    var vanilla=new Item();vanilla.SetDefaults(types[i]);
                    check(before-Utils.CoinsCount(p.inventory)==prices[i] && Main.mouseItem.type==types[i] && Main.mouseItem.stack==1,"native purchase grants one item and deducts its exact price for material "+types[i]);
                    check(!(Main.mouseItem is MerchantFixedPriceStock) && !Main.mouseItem.isAShopItem && Main.mouseItem.shopCustomPrice==null && Main.mouseItem.accessory==vanilla.accessory && Main.mouseItem.maxStack==vanilla.maxStack,"purchased material retains vanilla item properties without shop metadata");
                    Main.stackSplit=0;Main.mouseLeft=false;Main.mouseRight=true;before=Utils.CoinsCount(p.inventory);handle.Invoke(null,new object[]{native.item,slot,true,false});
                    check(before-Utils.CoinsCount(p.inventory)==prices[i] && Main.mouseItem.stack==2,"native right-click buys one additional material "+types[i]);
                    fund();Main.mouseItem=new Item();Main.keyState=new KeyboardState(Keys.LeftShift);Main.stackSplit=0;Main.mouseLeft=true;Main.mouseRight=false;before=Utils.CoinsCount(p.inventory);
                    handle.Invoke(null,new object[]{native.item,slot,false,true});check(before-Utils.CoinsCount(p.inventory)==prices[i]*10 && Main.mouseItem.stack==10,"native Shift purchase buys ten at the fixed unit price for material "+types[i]);Main.keyState=new KeyboardState();
                }
                int soulSlot=Array.FindIndex(native.item,item=>item is MerchantMaterialStock && item.type==ItemID.SoulofLight);
                fund();Main.mouseItem=new Item();Main.mouseItem.SetDefaults(ItemID.SoulofLight);Main.mouseItem.stack=Main.mouseItem.maxStack-1;Main.keyState=new KeyboardState(Keys.LeftShift);Main.stackSplit=0;
                long coins=Utils.CoinsCount(p.inventory);handle.Invoke(null,new object[]{native.item,soulSlot,false,true});
                check(coins-Utils.CoinsCount(p.inventory)==300 && Main.mouseItem.stack==Main.mouseItem.maxStack,"near-full cursor purchases only the one soul that fits and charges only three silver");
                Main.keyState=new KeyboardState();fund();p.inventory[50].TurnToAir();Main.mouseItem=new Item();Main.stackSplit=0;handle.Invoke(null,new object[]{native.item,soulSlot,false,true});check(Main.mouseItem.IsAir,"insufficient money cannot create free souls");
                fund();Runtime.MerchantMaterialsEnabled=false;Main.stackSplit=0;coins=Utils.CoinsCount(p.inventory);handle.Invoke(null,new object[]{native.item,soulSlot,false,true});
                check(Main.mouseItem.IsAir && coins==Utils.CoinsCount(p.inventory),"disabling the material switch blocks purchases from stale stock");
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-merchant-materials.ini");Runtime.Save();Runtime.MerchantMaterialsEnabled=true;Runtime.Load();check(!Runtime.MerchantMaterialsEnabled && Runtime.MerchantBaitEnabled && Runtime.MerchantWoodEnabled,"material sales toggle persists independently of bait and wood");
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
