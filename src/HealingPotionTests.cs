using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics;
using Terraria.ID;

namespace TerrariaAssist
{
    public static class HealingPotionTests
    {
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            var oldPlayer=Main.LocalPlayer;var oldMatrix=Main.GameViewMatrix;var oldCombatText=Main.combatText;
            bool oldEnabled=Runtime.HealingNoCooldownEnabled,oldServer=Main.dedServ,oldMenu=Main.gameMenu,oldInventory=Main.playerInventory;
            int oldMode=Main.netMode;string oldConfig=Runtime.ConfigOverride;
            var p=new Player(){whoAmI=Main.myPlayer,active=true,statLife=10,statLifeMax2=1000,position=new Vector2(240,240)};
            Main.player[Main.myPlayer]=p;
            var canUse=typeof(Player).GetMethod("ItemCheck_CheckCanUse_Inner",BindingFlags.NonPublic|BindingFlags.Instance);
            var apply=typeof(Player).GetMethod("ApplyPotionDelay",BindingFlags.NonPublic|BindingFlags.Instance);
            Action sickness=()=>{p.potionDelay=3600;p.AddBuff(BuffID.PotionSickness,3600);};
            Action<int> stock=type=>{foreach(var item in p.inventory)item.TurnToAir();p.inventory[0].SetDefaults(type);p.inventory[0].stack=10;};
            try
            {
                Main.dedServ=true;Main.netMode=0;Main.gameMenu=Main.playerInventory=false;
                // Suppress only graphical floating text in this headless fixture.
                Main.combatText=new CombatText[100];for(int i=0;i<100;i++)Main.combatText[i]=new CombatText(){active=true};
                Main.GameViewMatrix=new SpriteViewMatrix(null);Main.GameViewMatrix.SetViewportOverride(new Viewport(0,0,800,600));
                Runtime.HealingNoCooldownEnabled=true;
                stock(ItemID.HealingPotion);sickness();p.AddBuff(BuffID.Ironskin,2400);p.AddBuff(BuffID.ManaSickness,900);
                p.QuickHeal();
                check(p.statLife==110 && p.inventory[0].stack==9 && p.potionDelay==0 && !(p.FindBuffIndex(BuffID.PotionSickness)>=0),"native quick heal clears existing sickness, heals vanilla 100 life and consumes exactly one potion");
                p.QuickHeal();p.QuickHeal();
                check(p.statLife==310 && p.inventory[0].stack==7 && p.potionDelay==0,"consecutive native quick heals succeed with no cooldown or extra consumption");
                check((p.FindBuffIndex(BuffID.Ironskin)>=0) && (p.FindBuffIndex(BuffID.ManaSickness)>=0),"healing cooldown removal preserves other buffs including mana sickness");
                foreach(int type in new[]{ItemID.LesserHealingPotion,ItemID.HealingPotion,ItemID.GreaterHealingPotion,ItemID.SuperHealingPotion,ItemID.RestorationPotion,ItemID.StrangeBrew,ItemID.Mushroom})
                {
                    stock(type);sickness();
                    check((bool)canUse.Invoke(p,new object[]{p.HeldItem,false}),"native manual-use gate allows healing item "+type+" during old sickness");
                    apply.Invoke(p,new object[]{p.HeldItem});
                    check(p.potionDelay==0 && !(p.FindBuffIndex(BuffID.PotionSickness)>=0),"native potion-delay application leaves no sickness for healing item "+type);
                }
                stock(ItemID.HealingPotion);p.statLife=10;p.itemTime=p.itemAnimation=0;p.controlUseItem=p.releaseUseItem=true;p.lastVisualizedSelectedItem=p.HeldItem.Clone();sickness();
                for(int frame=0;frame<45;frame++){p.controlUseItem=frame==0;p.ItemCheck();}
                check(p.statLife==110 && p.inventory[0].stack==9 && p.potionDelay==0 && !(p.FindBuffIndex(BuffID.PotionSickness)>=0),"actual manual ItemCheck drink heals and consumes once without a cooldown");
                Runtime.HealingNoCooldownEnabled=false;stock(ItemID.HealingPotion);p.statLife=10;p.itemTime=p.itemAnimation=0;sickness();p.QuickHeal();
                check(p.statLife==10 && p.inventory[0].stack==10 && !(bool)canUse.Invoke(p,new object[]{p.HeldItem,false}),"disabled feature restores native quick-heal and manual cooldown gates");
                p.ClearBuff(BuffID.PotionSickness);p.potionDelay=0;p.QuickHeal();
                check(p.statLife==110 && p.inventory[0].stack==9 && p.potionDelay>0 && (p.FindBuffIndex(BuffID.PotionSickness)>=0),"next native drink after disabling adds vanilla sickness again");
                Runtime.HealingNoCooldownEnabled=true;sickness();p.whoAmI=Main.myPlayer+1;Runtime.ClearHealingPotionCooldown(p);
                check(p.potionDelay==3600 && (p.FindBuffIndex(BuffID.PotionSickness)>=0),"remote player cooldown is never cleared");p.whoAmI=Main.myPlayer;
                Main.netMode=2;Runtime.ClearHealingPotionCooldown(p);check(p.potionDelay==3600,"dedicated-server cooldown is untouched");Main.netMode=0;
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-healing.ini");
                Runtime.HealingNoCooldownEnabled=false;Runtime.Save();Runtime.HealingNoCooldownEnabled=true;Runtime.Load();check(!Runtime.HealingNoCooldownEnabled,"healing cooldown switch persists in settings independently");
            }
            finally
            {
                Main.player[Main.myPlayer]=oldPlayer;Main.GameViewMatrix=oldMatrix;Main.combatText=oldCombatText;Main.dedServ=oldServer;Main.netMode=oldMode;Main.gameMenu=oldMenu;Main.playerInventory=oldInventory;
                Runtime.HealingNoCooldownEnabled=oldEnabled;Runtime.ConfigOverride=oldConfig;
            }
            return results.ToArray();
        }
    }
}
