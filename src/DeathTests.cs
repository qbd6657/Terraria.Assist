using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.Localization;

namespace TerrariaAssist
{
    public static class DeathTests
    {
        private static string Inventory(Player player)
        {
            IEnumerable<Item> all=player.inventory.Concat(player.armor).Concat(player.dye).Concat(player.miscEquips).Concat(player.miscDyes).Concat(new[]{player.trashItem});
            foreach(var loadout in player.Loadouts)all=all.Concat(loadout.Armor).Concat(loadout.Dye);
            return String.Join(";",all.Select(i=>i.type+":"+i.stack+":"+i.prefix+":"+i.favorited));
        }
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(test,name)=>{if(!test)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            var oldPlayer=Main.player[Main.myPlayer];bool oldProtection=Runtime.DeathProtectionEnabled;
            bool oldBlock=Main.blockInput,oldAnniversary=Main.tenthAnniversaryWorld,oldStarve=Main.dontStarveWorld,oldGood=Main.getGoodWorld;
            var p=new Player();p.whoAmI=Main.myPlayer;p.active=true;Main.player[Main.myPlayer]=p;
            try
            {
                Runtime.DeathProtectionEnabled=true;
                p.inventory[0].SetDefaults(ItemID.PlatinumCoin);p.inventory[0].stack=7;
                p.inventory[1].SetDefaults(ItemID.TerraBlade);p.inventory[1].Prefix(PrefixID.Legendary);p.inventory[1].favorited=true;
                p.inventory[50].SetDefaults(ItemID.GoldCoin);p.inventory[50].stack=123;
                p.inventory[58].SetDefaults(ItemID.SilverCoin);p.inventory[58].stack=15;
                p.armor[0].SetDefaults(ItemID.CopperHelmet);p.miscEquips[0].SetDefaults(ItemID.SlimySaddle);
                p.Loadouts[1].Armor[0].SetDefaults(ItemID.IronHelmet);p.trashItem.SetDefaults(ItemID.IronOre);
                for(byte role=0;role<=3;role++)
                {
                    p.difficulty=role;string before=Inventory(p);
                    long dropped=p.DropCoins();p.DropItems(false);p.DropItems(true);
                    check(dropped==0 && Inventory(p)==before,"death protection preserves all item groups and coin slots for character mode "+role);
                }
                int projectiles=Main.projectile.Count(x=>x!=null && x.active);
                p.DropTombstone(10000,NetworkText.FromLiteral("isolated death test"),0);
                check(Main.projectile.Count(x=>x!=null && x.active)==projectiles,"protected death does not spawn a tombstone");
                p.difficulty=2;p.statLifeMax=400;p.statLifeMax2=400;
                Main.dontStarveWorld=Main.tenthAnniversaryWorld=true;Main.getGoodWorld=false;
                var playerFile=Main.ActivePlayerFileData;
                p.HardcoreDeathPenalty();p.KillMeForGood();
                check(p.statLifeMax==400 && Object.ReferenceEquals(playerFile,Main.ActivePlayerFileData),"hardcore protection bypasses max-life penalty and character deletion");
                check(Runtime.DeathDifficulty(p)==0 && p.difficulty==2,"hardcore uses normal respawn branch while its stored difficulty stays hardcore");
                p.dead=true;p.ghost=false;p.respawnTimer=2;Main.blockInput=true;
                p.UpdateDead();check(p.respawnTimer==1 && !p.ghost && p.difficulty==2,"protected hardcore death advances the ordinary respawn countdown without becoming a ghost");
                p.lostCoins=50000;p.lostCoinString="old loss";Runtime.AfterDeath(p);
                check(p.lostCoins==0 && p.lostCoinString=="","death screen reports zero lost coins");
                Runtime.DeathProtectionEnabled=false;
                check(!Runtime.ProtectDeath(p) && Runtime.DeathDifficulty(p)==2,"disabling protection restores original hardcore branch selection");
                p.inventory[0].TurnToAir();p.inventory[50].SetDefaults(ItemID.GoldCoin);p.inventory[50].stack=100;p.inventory[58].TurnToAir();
                long beforeCoins=Utils.CoinsCount(p.inventory);long vanillaDropped=p.DropCoins();long afterCoins=Utils.CoinsCount(p.inventory);
                check(vanillaDropped>0 && beforeCoins-afterCoins==vanillaDropped,"disabled coin protection executes original coin deduction and drop accounting");
                Runtime.DeathProtectionEnabled=true;
                var other=new Player();other.whoAmI=Main.myPlayer==0?1:0;
                check(!Runtime.ProtectDeath(other),"local protection does not alter other players' deaths");
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-death-settings.ini");
                Runtime.DeathProtectionEnabled=false;Runtime.Save();Runtime.DeathProtectionEnabled=true;Runtime.Load();
                check(!Runtime.DeathProtectionEnabled,"death protection toggle persists in settings");Runtime.ConfigOverride=null;
            }
            finally
            {
                Main.player[Main.myPlayer]=oldPlayer;Runtime.DeathProtectionEnabled=oldProtection;
                Main.blockInput=oldBlock;Main.tenthAnniversaryWorld=oldAnniversary;Main.dontStarveWorld=oldStarve;Main.getGoodWorld=oldGood;
            }
            return results.ToArray();
        }
    }
}
