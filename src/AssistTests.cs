using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static class AssistTests
    {
        private static string testDirectory;
        internal static string FixturePath(string file)
        {
            return Path.Combine(testDirectory,file);
        }
        public static string[] Run(string directory)
        {
            testDirectory=directory;
            var settingsPath=typeof(Runtime).GetProperty("ConfigPath",BindingFlags.NonPublic | BindingFlags.Static);
            if(!String.Equals((string)settingsPath.GetValue(null,null),FixturePath("self-test-default.ini"),StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The test launcher did not isolate its default settings path.");
            List<string> results = new List<string>();
            Action<bool,string> check=(condition,name)=>{if(!condition)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            Type main=typeof(Main), playerType=typeof(Player);
            foreach(string name in new[]{"DoUpdate_HandleInput","DrawMenu","DrawInventory","DrawMap","RunGame"})
            {
                Type owner=name=="RunGame"?typeof(Program):main;
                RuntimeHelpers.PrepareMethod(owner.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static).MethodHandle);
            }
            RuntimeHelpers.PrepareMethod(playerType.GetMethod("ItemCheck").MethodHandle);
            RuntimeHelpers.PrepareMethod(playerType.GetMethod("PickTile").MethodHandle);
            RuntimeHelpers.PrepareMethod(typeof(IngameOptions).GetMethod("Draw").MethodHandle);
            foreach(MethodInfo method in typeof(Runtime).GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic))
                if(!method.ContainsGenericParameters)RuntimeHelpers.PrepareMethod(method.MethodHandle);
            results.Add("PASS all injected hooks and assistance methods JIT compile");

            Runtime.RecoveryEnabled=false;
            check(Runtime.RecoveryLifetime()==60,"disabled recovery uses vanilla lifetime");
            HitTile hit=new HitTile();int slot=hit.HitObject(1,1,1);hit.AddDamage(slot,50);
            typeof(HitTile).GetMethod("BlockRecovery_Tick").Invoke(null,new object[]{hit});
            check(hit.data[slot].damage==50 && hit.data[slot].timeToLive==60,"disabled recovery does not advance by time");
            hit.Prune();check(hit.data[slot].timeToLive==59,"disabled recovery restores original mining-based pruning");
            Runtime.RecoveryEnabled=true;

            Projectile bobber=new Projectile();bobber.active=true;bobber.owner=0;bobber.bobber=true;bobber.ai[0]=0;bobber.ai[1]=-30;bobber.localAI[1]=2290;
            check(Runtime.ReadyBite(bobber,0),"fishing recognizes a real ready bite");
            check(!Runtime.ReadyBite(bobber,1),"fishing ignores another player's bobber");
            bobber.ai[0]=1;check(!Runtime.ReadyBite(bobber,0),"fishing does not reel in an already returning bobber");
            bobber.ai[0]=0;bobber.localAI[1]=0;check(!Runtime.ReadyBite(bobber,0),"fishing ignores expired catches");
            bobber.localAI[1]=-619;check(Runtime.ReadyBite(bobber,0),"normal fishing monster catches remain valid");

            Player player=new Player();Main.player[0]=player;Main.myPlayer=0;player.whoAmI=0;player.active=true;player.dead=false;
            Item item=new Item();item.SetDefaults(ItemID.TerraBlade);
            player.currentShoppingSettings.PriceAdjustment=0.75f;
            player.discountAvailable=true;
            long expected=(long)((float)(long)((long)item.value*item.stack*0.8)*0.75)/3;
            check(Runtime.ReforgePrice(item,player)==expected,"reforge price follows original discount and happiness rounding");
            check(Runtime.WithinBudget(900,100,1000) && !Runtime.WithinBudget(901,100,1000),"reforge budget allows exact boundary and rejects overspend");
            check(!Runtime.WithinBudget(0,-1,1000),"negative reforge price is rejected");
            item.ResetPrefix();item.Prefix(81);
            check(Runtime.MatchesTarget(item,81),"explicit reforge target matches correctly");
            check(Runtime.MatchesTarget(item,0),"automatic top quality target recognizes legendary sword");
            check(!Runtime.ValidTargets(item).Contains(83),"sword cannot select magic-only prefix");
            int before=item.prefix;Runtime.ValidTargets(item);check(item.prefix==before,"target selection never alters the item");

            Main.gameMenu=false;Main.showItemText=false;Main.InReforgeMenu=true;typeof(Player).GetProperty("talkNPC").SetValue(player,0,null);player.chest=-1;Main.reforgeItem=item;
            Runtime.ReforgeTarget=81;Runtime.ToggleReforge();check(!Runtime.ReforgeActive,"already achieved target stops without paying");
            Runtime.ReforgeTarget=83;Runtime.ToggleReforge();check(!Runtime.ReforgeActive,"impossible target stops before paying");
            Runtime.ReforgeTarget=81;item.ResetPrefix();Runtime.ToggleReforge();
            check(Runtime.ReforgeActive,"valid reforge session starts explicitly: "+Runtime.Status+" type="+item.type+" prefix="+item.prefix+" active="+player.active+" dead="+player.dead);
            Main.InReforgeMenu=false;
            typeof(Runtime).GetMethod("StepReforge",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null);
            check(!Runtime.ReforgeActive && Runtime.ReforgeSpent==0,"closing reforge UI cancels before any charge");

            check(Runtime.IsOre(TileID.Copper) && Runtime.IsOre(TileID.Chlorophyte),"vein mining accepts real ores");
            check(!Runtime.IsOre(TileID.Dirt) && !Runtime.IsOre(TileID.Stone) && !Runtime.IsOre(TileID.WoodBlock),"vein mining excludes terrain and building blocks");
            Main.maxTilesX=8;Main.maxTilesY=8;Main.tile[2,2].type=TileID.Copper;
            Main.keyState=new KeyboardState();check(Runtime.BeforePick(player,2,2,50)==TileID.Copper,"enabled vein mining activates without any hotkey");
            Main.keyState=new KeyboardState(Keys.OemTilde);Main.netMode=0;
            check(Runtime.BeforePick(player,2,2,50)==TileID.Copper,"normal key state does not alter automatic ore detection");
            Main.netMode=1;check(Runtime.BeforePick(player,2,2,50)==-1,"unverified multiplayer chain mining is disabled");Main.netMode=0;
            Runtime.VeinEnabled=false;check(Runtime.BeforePick(player,2,2,50)==-1,"vein toggle takes effect immediately");Runtime.VeinEnabled=true;
            check(Runtime.TrySetVeinLimit("1") && Runtime.VeinLimit==1,"manual vein limit accepts lower boundary 1");
            check(Runtime.TrySetVeinLimit("256") && Runtime.VeinLimit==256,"manual vein limit accepts upper boundary 256");
            check(!Runtime.TrySetVeinLimit("0") && !Runtime.TrySetVeinLimit("257") && !Runtime.TrySetVeinLimit("abc") && !Runtime.TrySetVeinLimit("") && Runtime.VeinLimit==256,"invalid vein limits do not change the saved value");
            Item gun=new Item();gun.SetDefaults(ItemID.FlintlockPistol);check(Runtime.RecommendedPrefix(gun)==82,"gun recommendation is Unreal");
            Item magic=new Item();magic.SetDefaults(ItemID.WaterBolt);check(Runtime.RecommendedPrefix(magic)==83,"magic weapon recommendation is Mythical");
            int[,] exceptions={{ItemID.Terrarian,84},{ItemID.ChainGun,17},{ItemID.Minishark,60},{ItemID.Harpoon,59},{ItemID.ImpStaff,85},{ItemID.Smolstar,96}};
            for(int n=0;n<exceptions.GetLength(0);n++){Item weapon=new Item();weapon.SetDefaults(exceptions[n,0]);check(Runtime.RecommendedPrefix(weapon)==exceptions[n,1],"special-case recommendation for item "+exceptions[n,0]+" actual="+Runtime.RecommendedPrefix(weapon));}
            int audited=0;var audit=new List<string>{"ItemID,RecommendedPrefix,ValidPrefixes"};
            var metadata=new List<string>{"ItemID,Melee,Ranged,Magic,Summon,Pick,Axe,Hammer,UseTime,KnockBack"};
            for(int id=1;id<ItemID.Count;id++)
            {
                Item weapon=new Item();weapon.SetDefaults(id);
                if(weapon.damage<=0 || !weapon.CanHavePrefixes() || weapon.accessory)continue;
                var valid=Runtime.ValidTargets(weapon);int recommended=Runtime.RecommendedPrefix(weapon);
                if(recommended==0 || Runtime.RecommendedTargets(weapon).Any(p=>!valid.Contains(p)))throw new Exception("Invalid recommended prefix for weapon "+id);
                foreach(int candidate in Runtime.RecommendedTargets(weapon))
                {
                    Item prefixed=weapon.Clone();prefixed.ResetPrefix();prefixed.Prefix(candidate);
                    if(prefixed.prefix!=candidate || !Runtime.MatchesTarget(prefixed,0))throw new Exception("Default set does not accept Wiki target "+id+":"+candidate);
                }
                audit.Add(id+","+recommended+",\""+String.Join(" ",valid)+"\"");audited++;
                metadata.Add(String.Join(",",new object[]{id,weapon.melee,weapon.ranged,weapon.magic,weapon.summon,weapon.pick,weapon.axe,weapon.hammer,weapon.useTime,weapon.knockBack.ToString(System.Globalization.CultureInfo.InvariantCulture)}));
            }
            File.WriteAllLines(AssistTests.FixturePath("weapon-prefix-audit.csv"),audit);
            File.WriteAllLines(AssistTests.FixturePath("weapon-metadata.csv"),metadata);
            check(audited==WikiDefaults.Targets.Count && audited==538,"every prefixable damaging item has a reachable recommendation: "+audited+" items audited");
            check(!WikiDefaults.Targets.ContainsKey(ItemID.EoCShield),"damaging accessory is not misclassified as a weapon default");
            int[,] corrected={{ItemID.SolarEruption,PrefixID.Ruthless},{ItemID.DayBreak,PrefixID.Ruthless},{ItemID.Mace,PrefixID.Ruthless},{ItemID.FlamingMace,PrefixID.Ruthless},{ItemID.Vilethorn,PrefixID.Ruthless},{3006,PrefixID.Celestial},{ItemID.VortexBeater,PrefixID.Demonic},{ItemID.Phantasm,PrefixID.Godly},{ItemID.GrenadeLauncher,PrefixID.Rapid}};
            for(int n=0;n<corrected.GetLength(0);n++){Item weapon=new Item();weapon.SetDefaults(corrected[n,0]);check(Runtime.RecommendedTargets(weapon).Contains(corrected[n,1]),"reviewed Wiki exception is included: "+corrected[n,0]+":"+corrected[n,1]);}
            foreach(int id in new[]{ItemID.RainbowGun,ItemID.MagnetSphere,ItemID.ClingerStaff})
            {Item weapon=new Item();weapon.SetDefaults(id);check(Runtime.RecommendedTargets(weapon).SequenceEqual(new[]{PrefixID.Ruthless}),"persistent magic weapon uses Wiki Ruthless target: "+id);}
            Item prism=new Item();prism.SetDefaults(ItemID.LastPrism);
            check(Runtime.RecommendedTargets(prism).Contains(PrefixID.Mythical) && Runtime.RecommendedTargets(prism).Contains(PrefixID.Masterful),"Last Prism accepts both Wiki alternatives");
            foreach(int prefix in Runtime.RecommendedTargets(prism))
            {Item copy=prism.Clone();copy.Prefix(prefix);check(Runtime.MatchesTarget(copy,0),"each accepted Last Prism prefix satisfies default target: "+prefix);}

            Runtime.ConfigOverride=AssistTests.FixturePath("self-test-settings.ini");
            Runtime.BudgetGold=325;Runtime.VeinLimit=128;Runtime.RecoveryEnabled=false;Runtime.Save();
            Runtime.BudgetGold=100;Runtime.VeinLimit=64;Runtime.RecoveryEnabled=true;Runtime.Load();
            check(Runtime.BudgetGold==325 && Runtime.VeinLimit==128 && !Runtime.RecoveryEnabled,"settings persist across save/load");
            Runtime.ConfigOverride=null;Runtime.BudgetGold=100;Runtime.VeinLimit=64;Runtime.RecoveryEnabled=true;Runtime.ReforgeTarget=0;
            Runtime.FishingActive=Runtime.ReforgeActive=false;Main.gameMenu=true;
            string[] nativeLabels=new string[9];int nativeIndex=7;
            Runtime.NativeSettingsRow(-1,nativeLabels,ref nativeIndex);
            check(nativeLabels[7]=="辅助功能" && nativeIndex==8,"native settings row occupies slot below Language and before Return");
            Main.dedServ=true;Main.gameMenu=false;Main.maxTilesX=96;Main.maxTilesY=96;
            Main.tile=new Tile[96,96];for(int x=0;x<96;x++)for(int y=0;y<96;y++)Main.tile[x,y]=new Tile();
            for(int i=0;i<Main.item.Length;i++)if(Main.item[i]==null)Main.item[i]=new WorldItem();
            for(int i=0;i<Main.projectile.Length;i++)Main.projectile[i]=new Projectile();
            for(int i=0;i<Main.dust.Length;i++)Main.dust[i]=new Dust();
            for(int i=0;i<PopupText.popupText.Length;i++)PopupText.popupText[i]=new PopupText();
            for(int i=0;i<Main.player.Length;i++)if(Main.player[i]==null)Main.player[i]=new Player { whoAmI=i,active=false };
            player.position=new Vector2(40*16,40*16);player.inventory[0].SetDefaults(ItemID.CopperPickaxe);
            typeof(Player).GetProperty("talkNPC").SetValue(player,-1,null);
            player.hitTile=new HitTile();Main.keyState=new KeyboardState();
            for(int x=40;x<45;x++){Main.tile[x,40].active(true);Main.tile[x,40].type=TileID.Copper;}
            for(int i=0;i<10 && Main.tile[40,40].active();i++)player.PickTile(40,40,35);
            Runtime.BeforeItemCheck(player);
            check(Main.tile[41,40].active(),"harder ore work is spread across frames instead of a single-frame hit loop");
            for(int i=0;i<30;i++)Runtime.BeforeItemCheck(player);
            check(Enumerable.Range(40,5).All(x=>!Main.tile[x,40].active()),"actual PickTile hook mines an adjacent ore chain");
            Runtime.VeinLimit=1;
            for(int x=40;x<43;x++){Main.tile[x,42].active(true);Main.tile[x,42].type=TileID.Copper;}
            for(int i=0;i<10 && Main.tile[40,42].active();i++)player.PickTile(40,42,35);
            Runtime.BeforeItemCheck(player);
            check(!Main.tile[40,42].active() && Main.tile[41,42].active() && Main.tile[42,42].active(),"limit of one breaks only the manually mined first block");
            Runtime.VeinLimit=64;
            Main.tile[45,40].active(true);Main.tile[45,40].type=TileID.Chlorophyte;
            for(int i=0;i<10;i++)player.PickTile(45,40,35);
            check(Main.tile[45,40].active(),"actual mining cannot bypass chlorophyte pickaxe requirement");

            player.inventory[0].SetDefaults(ItemID.WoodFishingPole);player.inventory[54].SetDefaults(ItemID.MasterBait);player.inventory[54].stack=10;player.accFishingLine=true;
            for (int x = 48; x < 55; x++)
            for (int y = 45; y < 58; y++) Main.tile[x,y].liquid = 255;
            bobber = new Projectile();
            bobber.SetDefaults(player.HeldItem.shoot);
            bobber.Center = new Vector2(51 * 16 + 8, 45 * 16);
            bobber.wet = bobber.active = true;
            bobber.owner=0;bobber.ai[1]=-30;bobber.localAI[1]=ItemID.Bass;bobber.localAI[2]=ItemID.MasterBait;Main.projectile[0]=bobber;
            typeof(Player).GetMethod("ItemCheck_PullFishingBobbers",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(player,new object[]{player.HeldItem});
            check(bobber.ai[0]==1 && bobber.ai[1]==ItemID.Bass,"original fishing reel code processes the catch");
            check(player.inventory[54].stack>=9 && player.inventory[54].stack<=10,"original fishing bait consumption remains intact");
            bobber.ai[0]=0;bobber.ai[1]=-20;bobber.localAI[1]=ItemID.Bass;
            Runtime.FishingActive=false;Main.keyState=new KeyboardState();
            Runtime.BeforeItemCheck(player);
            check(Runtime.FishingActive,"enabled fishing automatically adopts an existing biting bobber without a hotkey");
            typeof(Runtime).GetField("fishNext",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,0);
            player.controlUseItem=false;player.itemAnimation=0;player.itemTime=0;
            Runtime.BeforeItemCheck(player);
            check(Runtime.FishingActive && player.controlUseItem,"auto fishing input hook reels when a catch is ready");
            Runtime.AfterItemCheck(player);check(!player.controlUseItem,"auto fishing releases synthetic item-use input after the action");
            bobber.active=false;typeof(Runtime).GetField("fishNext",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,0);
            Runtime.BeforeItemCheck(player);check(player.controlUseItem,"automatic fishing recasts after the bobber returns without a keypress");Runtime.AfterItemCheck(player);
            bobber.active=true;player.statLife--;
            Runtime.BeforeItemCheck(player);Runtime.BeforeItemCheck(player);
            check(!Runtime.FishingActive,"damage stop cannot immediately rearm the same bobber");
            Runtime.FishingActive=false;

            Main.showItemText=false;Main.InReforgeMenu=true;typeof(Player).GetProperty("talkNPC").SetValue(player,0,null);
            Main.reforgeItem=new Item();Main.reforgeItem.SetDefaults(ItemID.CopperBroadsword);
            player.inventory[50].SetDefaults(ItemID.GoldCoin);player.inventory[50].stack=100;
            Runtime.ReforgeTarget=0;Runtime.ToggleReforge();
            typeof(Runtime).GetField("reforgeNext",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,0);
            typeof(Main).GetField("reforgeCooldown",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,0);
            long cost=Runtime.ReforgePrice(Main.reforgeItem,player);
            long coinsBefore=Utils.CoinsCount(player.inventory);
            Main.rand=new Terraria.Utilities.UnifiedRandom(123456);
            typeof(Runtime).GetMethod("StepReforge",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null);
            long coinsAfter=Utils.CoinsCount(player.inventory);
            check(Runtime.ReforgeCount==1 && Runtime.ReforgeSpent==cost && coinsBefore-coinsAfter==cost,"actual auto reforge rolls once and deducts exactly the original price");
            Runtime.ReforgeActive=false;Runtime.ReforgeEnabled=false;Runtime.UpdateAutomaticReforge();Runtime.ReforgeEnabled=true;
            Main.reforgeItem=new Item();Main.reforgeItem.SetDefaults(ItemID.CopperBroadsword);Main.keyState=new KeyboardState();
            Runtime.UpdateAutomaticReforge();check(Runtime.ReforgeActive,"enabled auto reforge starts on slot insertion with no keypress");
            Runtime.ReforgeSpent=(long)Runtime.BudgetGold*10000;
            typeof(Runtime).GetField("reforgeNext",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,0);
            typeof(Main).GetField("reforgeCooldown",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,0);
            Runtime.UpdateAutomaticReforge();Runtime.UpdateAutomaticReforge();Runtime.UpdateAutomaticReforge();
            check(!Runtime.ReforgeActive && Runtime.ReforgeSpent==(long)Runtime.BudgetGold*10000,"reaching the budget cannot automatically reset and restart the same item");
            Main.reforgeItem=new Item();Runtime.UpdateAutomaticReforge();
            Main.reforgeItem=new Item();Main.reforgeItem.SetDefaults(ItemID.CopperBroadsword);Runtime.UpdateAutomaticReforge();
            check(Runtime.ReforgeActive && Runtime.ReforgeSpent==0,"removing and reinserting an item begins a new explicit slot session");
            Runtime.ReforgeEnabled=false;Runtime.UpdateAutomaticReforge();check(!Runtime.ReforgeActive,"turning off auto reforge stops immediately");Runtime.ReforgeEnabled=true;
            Main.reforgeItem=new Item();Main.reforgeItem.SetDefaults(ItemID.Harpoon);Runtime.ReforgeTarget=0;Runtime.ReforgeActive=false;
            check(Runtime.RecommendedTargets(Main.reforgeItem).Contains(PrefixID.Godly) && Runtime.RecommendedTargets(Main.reforgeItem).Contains(PrefixID.Demonic),"non-swing melee category accepts Godly and Demonic");
            Runtime.ToggleReforge();Main.reforgeItem.Prefix(PrefixID.Demonic);
            coinsBefore=Utils.CoinsCount(player.inventory);
            typeof(Runtime).GetMethod("StepReforge",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null);
            coinsAfter=Utils.CoinsCount(player.inventory);
            check(!Runtime.ReforgeActive && Runtime.ReforgeCount==0 && coinsBefore==coinsAfter,"reaching second accepted target stops immediately without another paid roll");
            player.inventory[0].SetDefaults(ItemID.CopperBroadsword);Runtime.FishingActive=false;
            var recover=(Action<HitTile>)Delegate.CreateDelegate(typeof(Action<HitTile>),typeof(HitTile).GetMethod("BlockRecovery_Tick"));
            var emptyHit=new HitTile();
            var clock=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<200000;i++)recover(emptyHit);clock.Stop();
            results.Add("BENCH 200000 idle recovery updates: "+clock.Elapsed.TotalMilliseconds.ToString("0.###")+" ms");
            clock.Restart();for(int i=0;i<100000;i++)Runtime.BeforeItemCheck(player);clock.Stop();
            results.Add("BENCH 100000 non-fishing player hooks: "+clock.Elapsed.TotalMilliseconds.ToString("0.###")+" ms");
            var cached=Runtime.RecommendedTargets(player.HeldItem);
            clock.Restart();for(int i=0;i<100000;i++)if(!Object.ReferenceEquals(cached,Runtime.RecommendedTargets(player.HeldItem)))throw new Exception("target cache rebuilt");clock.Stop();
            results.Add("BENCH 100000 cached target lookups: "+clock.Elapsed.TotalMilliseconds.ToString("0.###")+" ms");
            check(AppDomain.CurrentDomain.GetAssemblies().Count(a=>a.GetType("Terraria.Main",false)!=null)==1,"only one Terraria code assembly is loaded in the process");
            results.AddRange(DeathTests.Run());
            results.AddRange(MapTeleportTests.Run());
            results.AddRange(LootTests.Run());
            results.AddRange(ExtraTests.Run());
            results.AddRange(MerchantTests.Run());
            results.AddRange(ReviewTests.Run());
            foreach(Point viewport in new[]{new Point(1440,900),new Point(800,600),new Point(480,320),new Point(1100,390)})
            {
                var layout=Runtime.SettingsPanelLayout.Fit(viewport.X,viewport.Y);
                check(layout.Offset.X>=12f-0.001f && layout.Offset.Y>=12f-0.001f &&
                    layout.Offset.X+Runtime.SettingsPanelLayout.Width*layout.Scale<=viewport.X-12f+0.001f &&
                    layout.Offset.Y+layout.PanelHeight*layout.Scale<=viewport.Y-12f+0.001f,
                    "settings panel fits inside "+viewport.X+"x"+viewport.Y+" logical viewport");
                Vector2 drawnControl=layout.Offset+new Vector2(102,220)*layout.Scale;
                Point click=layout.Unproject((int)Math.Round(drawnControl.X),(int)Math.Round(drawnControl.Y));
                check(new Rectangle(27,199,148,33).Contains(click) &&
                    layout.Unproject((int)layout.Offset.X-1,(int)layout.Offset.Y).X<0,
                    "settings controls retain their hit areas after fitting "+viewport.X+"x"+viewport.Y);
            }
            var compactLayout=Runtime.SettingsPanelLayout.Fit(1100,390);
            check(compactLayout.PanelHeight<Runtime.SettingsPanelLayout.Height &&
                compactLayout.Sidebar.Bottom==compactLayout.Content.Bottom && compactLayout.Content.Height<350,
                "compact settings keep separate scrollable viewports above the fixed footer");
            var scroll=new Runtime.SettingsScroll();
            scroll.Advance(-120,80,0.016f);
            check(scroll.Target==54f && scroll.Offset>0f && scroll.Offset<54f,
                "settings wheel eases toward its target instead of moving the entire distance in one frame");
            scroll.Advance(-120,80,0.5f);
            check(scroll.Offset==80f && scroll.Target==80f,"settings wheel stops at the content end");
            scroll.MoveTo(115,65);
            scroll.Advance(0,0,0.016f);
            check(scroll.Offset==0f && scroll.Target==0f,"scroll offsets clamp when a pane has no remaining overflow");
            results.AddRange(AccessoryTests.Run());
            results.AddRange(MinimapTests.Run());
            results.AddRange(BuildingTests.Run());
            results.AddRange(FastFishingTests.Run());
            results.AddRange(RescueNpcMapTests.Run());
            results.AddRange(LostGirlProtectionTests.Run());
            results.AddRange(MerchantBaitTests.Run());
            results.AddRange(MapRevealTests.Run());
            results.AddRange(WorldTeleportTests.Run());
            results.AddRange(MerchantMaterialTests.Run());
            results.AddRange(HealingPotionTests.Run());
            results.AddRange(AnglerQuestTests.Run());
            results.AddRange(AnglerAutomationTests.Run());
            results.AddRange(ChestRangeTests.Run());
            results.AddRange(MoonLordTests.Run());
            Main.gameMenu=true;Runtime.ReforgeActive=false;
            return results.ToArray();
        }
    }
}








