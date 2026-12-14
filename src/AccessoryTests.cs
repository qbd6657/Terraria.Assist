using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static class AccessoryTests
    {
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            int oldTarget=Runtime.AccessoryTarget;var oldPlayer=Main.LocalPlayer;var oldItem=Main.reforgeItem;bool oldMenu=Main.InReforgeMenu;int oldBudget=Runtime.BudgetGold;
            var p=new Player(){whoAmI=Main.myPlayer,active=true};Main.player[Main.myPlayer]=p;
            try
            {
                int[] prefixes={65,72,68,76,80};int accessories=0;
                for(int id=1;id<ItemID.Count;id++)
                {
                    var item=new Item();item.SetDefaults(id);
                    if(!item.accessory || !item.CanHavePrefixes())continue;
                    var valid=Runtime.ValidTargets(item);accessories++;
                    foreach(int prefix in prefixes)
                    {
                        Runtime.SetAccessoryTarget(prefix);
                        if(!valid.Contains(prefix) || !Runtime.RecommendedTargets(item).SequenceEqual(new[]{prefix}))throw new Exception("Accessory target unavailable: item="+item.type+" prefix="+prefix);
                    }
                }
                check(accessories>0,"all "+accessories+" prefixable accessories accept each of the five highest-tier choices");
                check(!Runtime.SetAccessoryTarget(42) && !Runtime.SetAccessoryTarget(81),"weapon Quick and Legendary IDs cannot be selected as accessory targets");
                var gun=new Item();gun.SetDefaults(ItemID.FlintlockPistol);check(Runtime.RecommendedTargets(gun).SequenceEqual(new[]{82}),"accessory choice never replaces the weapon Wiki recommendation");
                var shield=new Item();shield.SetDefaults(ItemID.EoCShield);Runtime.SetAccessoryTarget(72);
                check(Runtime.RecommendedTargets(shield).SequenceEqual(new[]{72}),"damaging Shield of Cthulhu follows accessory selection rather than weapon defaults");
                Main.gameMenu=false;Main.InReforgeMenu=true;typeof(Player).GetProperty("talkNPC").SetValue(p,0,null);p.chest=-1;
                p.currentShoppingSettings.PriceAdjustment=1f;p.inventory[50].SetDefaults(ItemID.PlatinumCoin);p.inventory[50].stack=10;
                Runtime.ReforgeEnabled=true;Runtime.ReforgeTarget=0;Runtime.BudgetGold=100;Runtime.SetAccessoryTarget(65);Runtime.ReforgeActive=false;
                Main.reforgeItem=new Item();Main.reforgeItem.SetDefaults(ItemID.HermesBoots);Main.reforgeItem.Prefix(65);
                long before=Utils.CoinsCount(p.inventory);Runtime.UpdateAutomaticReforge();
                check(!Runtime.ReforgeActive && Utils.CoinsCount(p.inventory)==before,"already-selected accessory prefix stops immediately without spending");
                Main.reforgeItem=new Item();Main.reforgeItem.SetDefaults(ItemID.HermesBoots);Runtime.UpdateAutomaticReforge();
                check(Runtime.ReforgeActive,"inserting an accessory automatically starts its selected target with no hotkey");
                long expected=Runtime.ReforgePrice(Main.reforgeItem,p);typeof(Runtime).GetField("reforgeNext",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,-1);
                Main.rand=new Terraria.Utilities.UnifiedRandom(123456);
                var step=typeof(Runtime).GetMethod("StepReforge",BindingFlags.NonPublic|BindingFlags.Static);step.Invoke(null,null);
                long after=Utils.CoinsCount(p.inventory);
                check(before-after==expected && Runtime.ReforgeCount==1,"actual accessory reforge rolls once and pays the exact native price");
                Main.reforgeItem.ResetPrefix();Main.reforgeItem.Prefix(65);step.Invoke(null,null);
                check(!Runtime.ReforgeActive && Utils.CoinsCount(p.inventory)==after,"reaching the selected accessory prefix stops before another paid roll");
                Runtime.SetAccessoryTarget(72);Runtime.UpdateAutomaticReforge();
                check(Runtime.ReforgeActive && Runtime.ReforgeCount==0 && Runtime.ReforgeSpent==0,"changing accessory target creates a fresh session for the same slot item");
                var targets=(HashSet<int>)typeof(Runtime).GetField("sessionTargets",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
                check(targets.SetEquals(new[]{72}),"new accessory session accepts only the explicitly selected prefix");
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-accessory-settings.ini");
                Runtime.SetAccessoryTarget(80);Runtime.Save();Runtime.SetAccessoryTarget(65);Runtime.Load();
                check(Runtime.AccessoryTarget==80,"accessory target persists across settings reload");
            }
            finally
            {
                Runtime.ConfigOverride=null;Runtime.SetAccessoryTarget(oldTarget);Runtime.ReforgeActive=false;Runtime.BudgetGold=oldBudget;
                Main.player[Main.myPlayer]=oldPlayer;Main.reforgeItem=oldItem;Main.InReforgeMenu=oldMenu;
            }
            return results.ToArray();
        }
    }
}
