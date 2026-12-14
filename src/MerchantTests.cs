using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.ID;
using Terraria.UI;

namespace TerrariaAssist
{
    public static class MerchantTests
    {
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            var oldPlayer=Main.LocalPlayer;var oldTiles=Main.tile;var oldMouse=Main.mouseItem;int oldShop=Main.npcShop;
            bool oldEnabled=Runtime.MerchantWoodEnabled,oldBait=Runtime.MerchantBaitEnabled,oldMaterials=Runtime.MerchantMaterialsEnabled,oldLeft=Main.mouseLeft,oldRight=Main.mouseRight;var oldKeys=Main.keyState;
            var p=new Player(){whoAmI=Main.myPlayer,active=true};Main.player[Main.myPlayer]=p;
            try
            {
                Main.gameMenu=false;Main.netMode=0;Main.SetNPCShopIndex(1);Main.cursorOverride=0;Main.superFastStack=0;Main.keyState=new KeyboardState();ItemSlot.ShiftForcedOn=false;
                for(int i=0;i<Main.npc.Length;i++)if(Main.npc[i]==null)Main.npc[i]=new NPC();
                Runtime.MerchantWoodEnabled=true;
                Runtime.MerchantBaitEnabled=false;
                Runtime.MerchantMaterialsEnabled=false;
                Main.tile=null;
                var shop=Chest.CreateShop();shop.FillWithEmptyInstances();shop.item[0].SetDefaults(ItemID.Torch);Item original=shop.item[0];
                Runtime.AddMerchantWoods(shop,1);
                check(Object.ReferenceEquals(original,shop.item[0]) && shop.item.OfType<MerchantWoodBundle>().Count()==10,"fixed ten-wood catalog is added without reading any world tiles or replacing native stock");
                Runtime.AddMerchantWoods(shop,1);check(shop.item.OfType<MerchantWoodBundle>().Count()==10,"reopening merchant stock does not duplicate entries");
                var fullShop=Chest.CreateShop();fullShop.FillWithEmptyInstances();for(int i=0;i<39;i++)fullShop.item[i].SetDefaults(ItemID.Torch);
                Runtime.AddMerchantWoods(fullShop,1);
                check(fullShop.item.Count(i=>i is MerchantWoodBundle)==10 && fullShop.item.Count(i=>i.type==ItemID.Torch)==39 && Runtime.WoodShopRows(fullShop)==5,"crowded merchant stock retains all native goods and exposes its added fifth row");
                var gamepad=typeof(ItemSlot).GetMethod("GetGamepadPointForSlot",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
                check((int)gamepad.Invoke(null,new object[]{fullShop.item,15,40})==-1,"additional mouse-accessible shop row cannot index nonexistent vanilla gamepad links");
                var other=Chest.CreateShop();Runtime.AddMerchantWoods(other,2);check(!other.item.Any(i=>i is MerchantWoodBundle),"other NPC shops do not receive wood bundles");
                Main.netMode=1;var clientShop=Chest.CreateShop();Runtime.AddMerchantWoods(clientShop,1);
                check(clientShop.item.OfType<MerchantWoodBundle>().Count()==10,"fixed wood catalog also works in host-and-play clients without world scanning");Main.netMode=0;
                Main.tile=oldTiles;
                var nativeShop=Chest.CreateShop();nativeShop.SetupShop(1);
                check(nativeShop.item.OfType<MerchantWoodBundle>().Count()==10,"actual vanilla merchant SetupShop hook includes every fixed catalog entry");
                Item bundle=nativeShop.item.First(i=>i is MerchantWoodBundle && i.type==ItemID.Shadewood);int slot=Array.IndexOf(nativeShop.item,bundle);
                long sell,buy;p.currentShoppingSettings.PriceAdjustment=0.75f;p.discountAvailable=true;p.GetItemExpectedPrice(bundle,out sell,out buy);
                check(buy==1,"wood bundle remains exactly one copper under happiness and discount bonuses");
                p.currentShoppingSettings.PriceAdjustment=1.5f;p.GetItemExpectedPrice(bundle,out sell,out buy);check(buy==1,"wood bundle remains one copper under an unfavorable shop price adjustment");
                Item hover=bundle.Clone();check(hover is MerchantWoodBundle && ItemSlot.EstimateDisplayStack(hover)==1,"shop hover clone preserves bundle pricing and displays the price for one 100-item group");
                Main.keyState=new KeyboardState(Keys.LeftShift);check(ItemSlot.EstimateDisplayStack(hover)==10,"shift price display counts ten groups rather than charging per individual wood");Main.keyState=new KeyboardState();
                p.inventory[50].SetDefaults(ItemID.CopperCoin);p.inventory[50].stack=20;Main.mouseItem=new Item();Main.mouseLeft=true;Main.mouseRight=false;Main.stackSplit=0;
                var handle=typeof(ItemSlot).GetMethod("HandleShopSlot",BindingFlags.NonPublic|BindingFlags.Static);
                Action purchase=()=>handle.Invoke(null,new object[]{nativeShop.item,slot,false,true});
                long before=Utils.CoinsCount(p.inventory);purchase();long after=Utils.CoinsCount(p.inventory);
                check(before-after==1 && Main.mouseItem.type==ItemID.Shadewood && Main.mouseItem.stack==100,"actual shop purchase charges one copper and grants exactly 100 wood");
                check(!(Main.mouseItem is MerchantWoodBundle) && !Main.mouseItem.isAShopItem && Main.mouseItem.shopCustomPrice==null,"purchased wood is an ordinary vanilla item without shop price or bundle metadata");
                Main.mouseLeft=false;Main.mouseRight=true;Main.stackSplit=0;handle.Invoke(null,new object[]{nativeShop.item,slot,true,false});
                check(Main.mouseItem.stack==200 && Utils.CoinsCount(p.inventory)==after-1,"native right-click purchases the same 100-wood group for one copper");
                Main.mouseLeft=true;Main.mouseRight=false;after=Utils.CoinsCount(p.inventory);
                Main.keyState=new KeyboardState(Keys.LeftShift);Main.stackSplit=0;before=after;purchase();after=Utils.CoinsCount(p.inventory);
                check(before-after==10 && Main.mouseItem.stack==1200,"shift purchase charges ten copper and grants exactly 1000 additional wood");Main.keyState=new KeyboardState();
                Main.mouseItem=new Item();p.inventory[50].stack=3;p.bank2.item[0].SetDefaults(ItemID.CopperCoin);p.bank2.item[0].stack=2;
                p.inventory[58].SetDefaults(ItemID.CopperCoin);p.inventory[58].stack=100;Main.keyState=new KeyboardState(Keys.LeftShift);Main.stackSplit=0;purchase();
                check(Main.mouseItem.stack==500 && p.inventory[50].IsAir && p.bank2.item[0].IsAir && p.inventory[58].stack==100,"one aggregate payment buys the affordable five groups across wallets and excludes the cursor coin slot");
                Main.keyState=new KeyboardState();p.inventory[58].TurnToAir();p.inventory[50].SetDefaults(ItemID.CopperCoin);p.inventory[50].stack=8;after=8;
                Main.mouseItem.stack=Main.mouseItem.maxStack-99;Main.stackSplit=0;before=after;purchase();
                check(Utils.CoinsCount(p.inventory)==before && Main.mouseItem.stack==Main.mouseItem.maxStack-99,"less than one full group of cursor capacity causes no charge or partial purchase");
                Main.mouseItem=new Item();Main.mouseItem.SetDefaults(ItemID.StoneBlock);Main.stackSplit=0;purchase();check(Utils.CoinsCount(p.inventory)==before && Main.mouseItem.type==ItemID.StoneBlock,"incompatible cursor item prevents purchase without taking coins");
                Main.mouseItem=new Item();p.inventory[50].TurnToAir();Main.stackSplit=0;purchase();check(Main.mouseItem.IsAir,"insufficient coins cannot create free wood");
                p.inventory[50].SetDefaults(ItemID.CopperCoin);p.inventory[50].stack=5;Runtime.MerchantWoodEnabled=false;Main.stackSplit=0;purchase();
                check(Main.mouseItem.IsAir && p.inventory[50].stack==5,"disabling the wood shop blocks stale shop stock without falling through to native per-item purchases");
                check(!Runtime.TryBuyWoodBundle(new[]{new Item()},0,false,true),"ordinary shop goods retain the native purchase handler");
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-merchant-settings.ini");
                Runtime.Save();Runtime.MerchantWoodEnabled=true;Runtime.Load();check(!Runtime.MerchantWoodEnabled,"merchant wood switch persists independently of tree wood multiplier");
            }
            finally
            {
                Runtime.ConfigOverride=null;Runtime.MerchantWoodEnabled=oldEnabled;Runtime.MerchantBaitEnabled=oldBait;Runtime.MerchantMaterialsEnabled=oldMaterials;
                Main.player[Main.myPlayer]=oldPlayer;Main.tile=oldTiles;Main.SetNPCShopIndex(oldShop);
                Main.mouseItem=oldMouse;Main.mouseLeft=oldLeft;Main.mouseRight=oldRight;Main.keyState=oldKeys;
            }
            return results.ToArray();
        }
    }
}
