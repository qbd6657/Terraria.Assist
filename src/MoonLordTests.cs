using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class MoonLordTests
    {
        private const int ArenaRowOffset = 65;

        private static float ArenaHeight(int row) { return (row + ArenaRowOffset) * 16f; }

        private static int StartOfRay(bool head)
        {
            int start = 0;
            int count = head ? NPC.MoonLordAttacksArray.GetLength(2) : NPC.MoonLordAttacksArray2.GetLength(1);
            for (int i = 0; i < count; i++)
            {
                int state = head ? NPC.MoonLordAttacksArray[2,0,i] : NPC.MoonLordAttacksArray2[0,i];
                if (state == (head ? 1 : 4)) return start;
                start += head ? NPC.MoonLordAttacksArray[2,1,i] : NPC.MoonLordAttacksArray2[1,i];
            }
            throw new InvalidOperationException("Missing native deathray phase.");
        }

        public static string[] Run()
        {
            var results = new List<string>();
            Action<bool,string> check = (ok,message) => {
                if (!ok) throw new Exception("FAIL " + message);
                results.Add("PASS " + message);
            };
            var oldPlayer = Main.LocalPlayer;
            var oldNpcs = Main.npc;
            var oldShots = Main.projectile;
            var oldTiles = Main.tile;
            var oldMatrix = Main.GameViewMatrix;
            var oldScreen = Main.screenPosition;
            int oldWidth = Main.maxTilesX, oldHeight = Main.maxTilesY, oldMode = Main.netMode;
            int oldX = Main.mouseX, oldY = Main.mouseY;
            bool oldMenu = Main.gameMenu, oldServer = Main.dedServ, oldInventory = Main.playerInventory;
            bool oldEnabled = Runtime.MoonLordAssistEnabled, oldFishing = Runtime.FishingActive;
            bool oldStone = Main.tileSolid[TileID.Stone];
            string oldConfig = Runtime.ConfigOverride;
            var player = new Player { whoAmI = Main.myPlayer, active = true, position = new Vector2(800,600), chest = -1 };
            try
            {
                Main.player[Main.myPlayer] = player;
                typeof(Player).GetProperty("talkNPC").SetValue(player,-1,null);
                Main.gameMenu = Main.playerInventory = false;
                Main.dedServ = true;
                Main.netMode = 0;
                Main.maxTilesX = Main.maxTilesY = 150;
                Main.tile = new Tile[150,150];
                for (int x = 0; x < 150; x++)
                for (int y = 0; y < 150; y++) Main.tile[x,y] = new Tile();
                Main.npc = new NPC[Main.maxNPCs+1];
                for (int i = 0; i < Main.npc.Length; i++) Main.npc[i] = new NPC();
                Main.projectile = new Projectile[1000];
                for (int i = 0; i < Main.projectile.Length; i++) Main.projectile[i] = new Projectile();
                Main.screenPosition = Vector2.Zero;
                Main.GameViewMatrix = new Terraria.Graphics.SpriteViewMatrix(null);
                Main.GameViewMatrix.SetViewportOverride(new Viewport(0,0,1280,720));

                var core = new NPC { whoAmI = 0, type = NPCID.MoonLordCore, active = true, life = 1000, lifeMax = 1000,
                    width = 60, height = 60, position = new Vector2(1190,610), dontTakeDamage = true };
                var head = new NPC { whoAmI = 1, type = NPCID.MoonLordHead, active = true, life = 500, lifeMax = 500,
                    width = 60, height = 60, position = new Vector2(1180,330) };
                var eye = new NPC { whoAmI = 2, type = NPCID.MoonLordFreeEye, active = true, life = 500,
                    width = 40, height = 40, position = new Vector2(1000,350) };
                Main.npc[0] = core; Main.npc[1] = head; Main.npc[2] = eye;
                head.ai[0] = 1; head.ai[1] = StartOfRay(true) + 150;
                eye.ai[0] = 4; eye.ai[1] = StartOfRay(false) + 167;
                check(MoonLordMovement.RayWindup(head) == 30 && MoonLordMovement.RayWindup(eye) == 13,
                    "head and detached eye deathray windups come from the actual NPC attack schedules");
                head.ai[1] += 30; eye.ai[1] += 13;
                check(MoonLordMovement.RayWindup(head) == -1 && MoonLordMovement.RayWindup(eye) == -1,
                    "the attack forecast hands off to the real laser projectile at firing time");
                check(Vector2.Distance(MoonLordMovement.RayEyeOffset(Vector2.UnitY,0.8f,true),
                        new Vector2(0,12)) < 0.01f &&
                    Vector2.Distance(MoonLordMovement.RayEyeOffset(Vector2.UnitY,1f,false),
                        new Vector2(0,29.5f)) < 0.01f,
                    "head and detached-eye lasers are forecast from the rotating pupils at native offsets");
                check(Runtime.ChooseMoonLordTarget(player,core) == head,
                    "combat targets the open head and skips the closed core and detached eye");
                head.dontTakeDamage = true;
                core.dontTakeDamage = false; core.ai[0] = 1;
                check(Runtime.ChooseMoonLordTarget(player,core) == core,
                    "combat switches to the now-vulnerable core");

                var planner = new MoonLordMovement();
                var neutral = default(MoonLordMovement.Move);
                player.wingsLogic = 45;
                player.wingTimeMax = 180;
                player.wingTime = 90;
                player.velocity = new Vector2(0,1);
                Vector2 desired = player.Center + new Vector2(0,180);
                check(!planner.Choose(player,core,desired,neutral).Jump,
                    "with a clear descent the planner saves wing time");
                Projectile ray = Main.projectile[0];
                ray.SetDefaults(ProjectileID.PhantasmalDeathray);
                ray.active = true;
                ray.Center = player.Center + new Vector2(-400,80);
                ray.velocity = Vector2.UnitX;
                ray.ai[1] = head.whoAmI;
                ray.localAI[1] = 1200;
                var withWings = planner.Choose(player,core,desired,neutral);
                check(withWings.Jump && player.wingTime == 90,
                    "forecasting an active deathray changes the decision to flight without spending actual wings");
                ray.ai[1] = eye.whoAmI;
                ray.Center = player.Center + new Vector2(-400,34);
                ray.localAI[0] = 25;
                ray.ai[0] = -MathHelper.TwoPi / 540f;
                check(MoonLordMovement.HasImminentBarrage(player),
                    "a narrow sweeping True Eye laser interrupts the regular three-tick replanning delay");
                ray.ai[1] = head.whoAmI;
                ray.Center = player.Center + new Vector2(-400,80);
                ray.localAI[0] = ray.ai[0] = 0;
                player.wingTime = 0;
                check(!planner.Choose(player,core,desired,neutral).Jump,
                    "the same ray never requests midair flight when the wings are exhausted");
                ray.active = false;

                Main.tileSolid[TileID.Stone] = true;
                for (int x = 36; x <= 86; x++)
                {
                    Main.tile[x,42].type = TileID.Stone;
                    Main.tile[x,42].active(true);
                }
                player.Bottom = new Vector2(800,42*16);
                player.velocity = Vector2.Zero;
                player.releaseJump = true;
                player.wingsLogic = 0;
                Projectile bolt = Main.projectile[1];
                bolt.SetDefaults(ProjectileID.PhantasmalBolt);
                bolt.active = true;
                bolt.Center = player.Center + new Vector2(280,0);
                bolt.velocity = new Vector2(-8,0);
                var dodge = planner.Choose(player,core,player.Center,neutral);
                check(dodge.Direction != 0 || dodge.Jump,"an incoming native bolt causes evasive ground movement without wings");
                bolt.active = false;

                Runtime.MoonLordAssistEnabled = true;
                Runtime.FishingActive = false;
                player.controlLeft = true;
                player.inventory[0].SetDefaults(ItemID.RubyStaff);
                player.lastVisualizedSelectedItem = player.HeldItem.Clone();
                player.statMana = player.statManaMax2 = 200;
                Main.mouseX = 217; Main.mouseY = 170;
                Runtime.BeforeMoonLordMovement(player);
                check(player.controlLeft && !player.controlRight && !player.controlJump,
                    "manual movement takes priority while the Moon Lord is active");
                player.controlUseItem = true;
                Runtime.BeforeItemCheck(player);
                check(Main.mouseX == 217 && Main.mouseY == 170,"manual attacks keep their aim");
                player.controlUseItem = false;
                player.itemAnimation = player.itemTime = 0;
                player.ItemCheck();
                check(Main.projectile.Any(projectile => projectile.active && projectile.owner == player.whoAmI &&
                    projectile.friendly && projectile.velocity.X > 0) && player.statMana < 200 &&
                    Main.mouseX == 217 && Main.mouseY == 170,
                    "native ItemCheck fires the held magic weapon at the core, consumes mana and restores the cursor");
                CheckSolarEruptionAndVisibleAim(player,core,check);
                Main.playerInventory = true;
                player.controlLeft = player.controlRight = player.controlJump = false;
                Runtime.BeforeMoonLordMovement(player);
                check(!player.controlLeft && !player.controlRight && !player.controlJump,
                    "opening inventory suspends movement control");
                Main.playerInventory = false;
                Main.netMode = 1;
                Runtime.BeforeMoonLordMovement(player);
                check(!player.controlLeft && !player.controlRight && !player.controlJump,
                    "Moon Lord movement remains disabled in multiplayer");
                Runtime.ConfigOverride = AssistTests.FixturePath("self-test-moon-lord.ini");
                Runtime.Save(); Runtime.MoonLordAssistEnabled = false; Runtime.Load();
                check(Runtime.MoonLordAssistEnabled,"Moon Lord assist setting persists");
                Main.netMode = 0;
                CheckHitTrace(player,bolt,check);
                CheckHealing(player,check);
                CheckTargetLock(player,core,head,check);
                CheckDaybreak(player,core,head,check);
                CheckArena(core,head,eye,check);
                CheckCultistEntry(player,check);
            }
            finally
            {
                Runtime.AfterItemCheck(player);
                Runtime.ConfigOverride = oldConfig;
                Runtime.MoonLordAssistEnabled = oldEnabled;
                Runtime.FishingActive = oldFishing;
                Main.player[Main.myPlayer] = oldPlayer;
                Main.npc = oldNpcs; Main.projectile = oldShots; Main.tile = oldTiles;
                Main.GameViewMatrix = oldMatrix; Main.screenPosition = oldScreen;
                Main.mouseX = oldX; Main.mouseY = oldY;
                Main.maxTilesX = oldWidth; Main.maxTilesY = oldHeight; Main.netMode = oldMode;
                Main.gameMenu = oldMenu; Main.playerInventory = oldInventory; Main.dedServ = oldServer;
                Main.tileSolid[TileID.Stone] = oldStone;
            }
            return results.ToArray();
        }

        private static void CheckCultistEntry(Player player,Action<bool,string> check)
        {
            bool wasMoon=Runtime.MoonLordAssistEnabled,wasCultist=Runtime.CultistAssistEnabled;
            int oldX=Main.mouseX,oldY=Main.mouseY;
            var oldDust=Main.dust;
            int savedLife=player.statLife;
            bool savedPause=Main.gamePaused;
            const int swordBeam=985;
            try
            {
                Runtime.MoonLordAssistEnabled=false;
                Runtime.CultistAssistEnabled=true;
                player.statLife=player.statLifeMax2;
                player.inventory[0].SetDefaults(ItemID.TerraBlade);
                player.lastVisualizedSelectedItem=player.HeldItem.Clone();
                player.Center=new Vector2(850f,1000f);
                player.controlJump=player.controlLeft=player.controlRight=player.controlDown=player.controlUseItem=false;
                player.itemAnimation=player.itemTime=0;
                Main.mouseX=253;
                Main.mouseY=168;
                for (int i=30;i<34;i++)
                    Main.npc[i]=new NPC { whoAmI=i, active=true,life=160,
                        type=i<32?NPCID.CultistArcherBlue:NPCID.CultistDevote, Center=player.Center+new Vector2(24+i*8,-30) };
                Runtime.BeforeMoonLordMovement(player);
                Runtime.BeforeItemCheck(player);
                check(!player.controlUseItem && !player.controlLeft && !player.controlRight && !player.controlJump &&
                    Main.mouseX==253 && Main.mouseY==168,
                    "the Cultist switch leaves the four dungeon guards and player input alone");
                for (int i=30;i<34;i++) Main.npc[i].active=false;
                var boss=new NPC { whoAmI=35,type=NPCID.CultistBoss,active=true,width=42,height=54,
                    life=3000,lifeMax=3000,Center=player.Center+new Vector2(430f,-66f) };
                Main.npc[35]=boss;
                boss.ai[0]=-1f;
                boss.localAI[0]=1f;
                Runtime.BeforeMoonLordMovement(player);
                Runtime.BeforeItemCheck(player);
                check(!player.controlUseItem && !player.controlLeft && !player.controlRight && !player.controlJump,
                    "Cultist assistance waits for the real boss to finish the spawn animation");
                boss.ai[0]=3f;
                player.controlLeft=true;
                Runtime.BeforeMoonLordMovement(player);
                check(player.controlLeft,"Cultist assistance preserves manual movement");
                Main.dust=new Dust[Main.maxDust+1];
                Main.dust[Main.maxDust]=new Dust();
                player.ItemCheck();
                Projectile beam=Main.projectile.FirstOrDefault(p=>p.active && p.type==swordBeam);
                check(beam!=null && beam.friendly && Main.mouseX==253 && Main.mouseY==168,
                    "Cultist combat uses native ItemCheck to fire Terra Blade and restores the regular cursor");
                var advance=typeof(Projectile).GetMethod("AI_191_TrueNightsEdge",BindingFlags.NonPublic|BindingFlags.Instance);
                bool touchedBoss=false;
                Main.gamePaused=true;
                for (int i=0;i<24 && beam.active;i++)
                {
                    advance.Invoke(beam,null);
                    beam.HandleMovement(beam.velocity);
                    touchedBoss|=beam.Colliding(beam.Hitbox,boss.Hitbox);
                }
                beam.active=false;
                Main.gamePaused=savedPause;
                check(touchedBoss,"the native Terra Blade wave reaches the selected Cultist hitbox");

                Vector2 aim;
                boss.ai[0]=0f;
                boss.ai[3]=11f;
                check(CultistTerraBlade.TryAim(player,boss,out aim),"Terra Blade keeps firing before ritual invulnerability; its wave expires before clones can be damaged");
                boss.ai[0]=5f;
                boss.ai[1]=119f;
                check(!CultistTerraBlade.TryAim(player,boss,out aim),"the ritual cannot be hit before the real Cultist opens");
                boss.ai[1]=150f;
                var clone=new NPC { whoAmI=36,type=NPCID.CultistBossClone,active=true,width=42,height=54,
                    life=3000,Center=Vector2.Lerp(player.Center,boss.Center,0.4f) };
                clone.ai[3]=boss.whoAmI;
                Main.npc[36]=clone;
                check(!CultistTerraBlade.TryAim(player,boss,out aim),"the direct sword swing and broad wave are blocked near a linked clone");
                clone.Center=boss.Center+new Vector2(0,-235);
                check(CultistTerraBlade.TryAim(player,boss,out aim),"ritual aiming accepts an open angle when the clone is clear");
                clone.Center=boss.Center;
                clone.height=105;
                check(!CultistTerraBlade.TryAim(player,boss,out aim),"a clone overlapping the real target's entire hitbox blocks every piercing wave angle");
                boss.ai[0]=3f;
                boss.ai[1]=0f;
                var dragonHead=new NPC();
                dragonHead.SetDefaults(NPCID.CultistDragonHead);
                dragonHead.whoAmI=38;
                dragonHead.active=true;
                dragonHead.Center=player.Center+new Vector2(-380,-85);
                dragonHead.velocity=new Vector2(10,2);
                Main.npc[38]=dragonHead;
                player.itemAnimation=player.itemTime=0;
                player.controlUseItem=false;
                Runtime.BeforeMoonLordMovement(player);
                player.ItemCheck();
                check(Main.projectile.Any(p=>p.active && p.type==985 && p.velocity.X<0),
                    "native Terra Blade fire prioritizes an approaching dragon head while the Cultist is on the other side");
                Runtime.AfterItemCheck(player);
                dragonHead.active=false;
                foreach(Projectile activeShot in Main.projectile)activeShot.active=false;
                var eventEnemy=new NPC();
                eventEnemy.SetDefaults(NPCID.SwampThing);
                eventEnemy.whoAmI=39;
                eventEnemy.active=true;
                eventEnemy.Center=player.Center+new Vector2(-180f,0f);
                eventEnemy.velocity=new Vector2(3f,0f);
                Main.npc[39]=eventEnemy;
                boss.dontTakeDamage=true;
                player.itemAnimation=player.itemTime=0;
                player.controlUseItem=player.controlLeft=player.controlRight=player.controlJump=player.controlDown=false;
                Runtime.BeforeMoonLordMovement(player);
                player.ItemCheck();
                check(Main.projectile.Any(p=>p.active && p.type==985 && p.velocity.X<0),
                    "native attack clears an approaching eclipse enemy while the Cultist is invulnerable");
                Runtime.AfterItemCheck(player);
                foreach(Projectile activeShot in Main.projectile)activeShot.active=false;
                eventEnemy.Center=player.Center+new Vector2(-530f,0f);
                eventEnemy.velocity=Vector2.Zero;
                player.itemAnimation=player.itemTime=0;
                player.controlUseItem=player.controlLeft=player.controlRight=player.controlJump=player.controlDown=false;
                Runtime.BeforeMoonLordMovement(player);
                player.ItemCheck();
                check(Main.projectile.Any(p=>p.active && p.type==985 && p.velocity.X<0),
                    "an unavailable boss falls back to a safe distant add instead of idling");
                Runtime.AfterItemCheck(player);
                eventEnemy.active=false;
                boss.dontTakeDamage=false;
                boss.ai[0]=5f;
                boss.ai[1]=150f;
                clone.Center=boss.Center+new Vector2(0,-360f);
                clone.height=54;
                player.velocity=new Vector2(-3f,0f);
                player.itemAnimation=player.itemTime=0;
                player.controlUseItem=false;
                check(CultistTerraBlade.TryAim(player,boss,out aim),
                    "a safe ritual shot remains available while strafing away from a distant clone");
                clone.Center=Vector2.Lerp(player.Center,eventEnemy.Center,0.5f);
                eventEnemy.active=true;
                check(!CultistTerraBlade.TryEnemyAim(player,eventEnemy,boss,out aim),
                    "clearing adds during a ritual rejects a wave passing through a clone");
                eventEnemy.active=false;
                clone.active=false;
                boss.ai[0]=3f;
                player.velocity=Vector2.Zero;

                Main.netMode=1;
                player.controlLeft=player.controlRight=player.controlJump=player.controlUseItem=false;
                player.itemAnimation=player.itemTime=0;
                Runtime.BeforeMoonLordMovement(player);
                Runtime.BeforeItemCheck(player);
                check(!player.controlLeft && !player.controlRight && !player.controlJump && !player.controlUseItem,
                    "Cultist assistance is inactive in multiplayer");
                Runtime.Save();
                Runtime.CultistAssistEnabled=false;
                Runtime.Load();
                check(Runtime.CultistAssistEnabled && !Runtime.MoonLordAssistEnabled,
                    "the Cultist toggle is saved independently from the Moon Lord");
            }
            finally
            {
                Runtime.AfterItemCheck(player);
                Main.netMode=0;
                Main.mouseX=oldX;
                Main.mouseY=oldY;
                Main.dust=oldDust;
                player.statLife=savedLife;
                Main.gamePaused=savedPause;
                Runtime.MoonLordAssistEnabled=wasMoon;
                Runtime.CultistAssistEnabled=wasCultist;
            }
        }

        private static void CheckHitTrace(Player player,Projectile bolt,Action<bool,string> check)
        {
            Runtime.BeforeMoonLordMovement(player);
            string path = AssistTests.FixturePath("moon-lord-hits.log");
            int life = player.statLife;
            PlayerDeathReason reason = PlayerDeathReason.ByProjectile(-1,1);
            Runtime.RecordMoonLordDamage(12,player,reason);
            string result = File.ReadAllText(path);
            check(result.Contains("damage=12") && result.Contains("projectile="+bolt.type) &&
                result.Contains("velocity=") && result.Contains("move=") && player.statLife==life,
                "Moon Lord trace captures the actual source and recent controller input without altering life");
            Main.netMode = 1;
            try { Runtime.RecordMoonLordDamage(12,player,reason); }
            finally { Main.netMode = 0; }
            check(File.ReadAllText(path)==result,"Moon Lord hit tracing stays disabled in multiplayer");
        }

        private static void CheckHealing(Player player, Action<bool,string> check)
        {
            var oldText = Main.combatText;
            bool noCooldown = Runtime.HealingNoCooldownEnabled;
            try
            {
                Main.combatText = Enumerable.Range(0,100).Select(i => new CombatText { active = true }).ToArray();
                Runtime.HealingNoCooldownEnabled = false;
                var potion = player.inventory[10];
                potion.SetDefaults(ItemID.HealingPotion);
                potion.stack = 3;
                player.statLifeMax2 = 500;
                player.statLife = 326;
                player.potionDelay = 0;
                player.controlLeft = true;
                Runtime.BeforeMoonLordMovement(player);
                check(potion.stack == 3,"Moon Lord assist saves healing potions above 65 percent life");
                player.statLife = 325;
                Runtime.BeforeMoonLordMovement(player);
                check(player.statLife == 425 && potion.stack == 2 && player.potionDelay > 0 && player.controlLeft,
                    "the combat entry auto-drinks one native potion at 65 percent life while manual movement is held" +
                    (player.statLife == 425 ? "" : " (life " + player.statLife + ", stack " + potion.stack + ")"));
                player.statLife = 150;
                Runtime.TryMoonLordHeal(player);
                check(player.statLife == 150 && potion.stack == 2,
                    "Moon Lord auto-healing respects native Potion Sickness when the no-cooldown setting is off");
            }
            finally
            {
                Main.combatText = oldText;
                Runtime.HealingNoCooldownEnabled = noCooldown;
            }
        }

        private static void CheckArena(NPC core, NPC head, NPC eye, Action<bool,string> check)
        {
            ushort platform = TileID.Platforms, wood = TileID.LivingWood;
            bool solid = Main.tileSolid[platform], top = Main.tileSolidTop[platform], living = Main.tileSolid[wood];
            try
            {
                Main.tileSolid[platform] = Main.tileSolidTop[platform] = Main.tileSolid[wood] = true;
                // Isolate the arena from other fixtures and leave room for ascent into the sky.
                Main.maxTilesX = Main.maxTilesY = 240;
                Main.tile = new Tile[240,240];
                for (int x = 0; x < 240; x++)
                for (int y = 0; y < 240; y++) Main.tile[x,y] = new Tile();
                for (int x = 32; x < 100; x++)
                for (int y = 51; y <= 79; y += 14)
                {
                    Tile tile = Main.tile[x,y + ArenaRowOffset];
                    tile.type = platform;
                    tile.frameY = 18;
                    tile.active(true);
                }
                for (int y = 47; y < 80; y++)
                {
                    Main.tile[101,y + ArenaRowOffset].type = wood;
                    Main.tile[101,y + ArenaRowOffset].active(true);
                }
                core.damage = head.damage = eye.damage = 0;
                head.ai[0] = 0;
                head.ai[1] = 0;
                eye.active = false;
                var player = new Player { maxRunSpeed = 6f, accRunSpeed = 6f, runAcceleration = 0.35f,
                    runSlowdown = 0.3f, maxFallSpeed = 10f, gravity = 0.4f };
                player.Bottom = new Vector2(980,ArenaHeight(65));
                var arena = new MoonLordArena(player);
                check(arena.HasPlatforms && arena.CanDrop(player),
                    "arena finds styled platforms on multiple levels with a lower landing lane");
                var planner = new MoonLordMovement();
                player.Bottom = new Vector2(1540,ArenaHeight(65));
                var turnLeft = planner.Choose(player,core,player.Center + new Vector2(650,0),
                    new MoonLordMovement.Move { Direction = 1 },arena: arena);
                player.Bottom = new Vector2(555,ArenaHeight(65));
                var turnRight = planner.Choose(player,core,player.Center - new Vector2(650,0),
                    new MoonLordMovement.Move { Direction = -1 },arena: arena);
                check(turnLeft.Direction == -1 && turnRight.Direction == 1 && !turnLeft.Jump && !turnRight.Jump,
                    "the planner turns inward at both ends even when combat aims beyond the platform");
                for (int y = 61; y < 71; y++)
                {
                    Main.tile[79,y + ArenaRowOffset].type = wood;
                    Main.tile[79,y + ArenaRowOffset].active(true);
                }
                player.Bottom = new Vector2(1236,ArenaHeight(65));
                var wall = planner.Choose(player,core,player.Center + new Vector2(550,0),
                    new MoonLordMovement.Move { Direction = 1 },arena: arena);
                check(wall.Direction == -1 && !wall.Jump,
                    "a living wood obstruction inside the arena prompts a retreat instead of holding into the wall");
                head.ai[1] = StartOfRay(true) - 12;
                check(MoonLordMovement.NextRayIn(head) == 192,
                    "the next deathray time is known before the head enters its attack animation");
                head.ai[0] = 1;
                head.ai[1] = StartOfRay(true) + 61;
                player.Bottom = new Vector2(980,ArenaHeight(65) - 107);
                player.velocity = new Vector2(0,1f);
                player.wingsLogic = 45;
                player.wingTimeMax = 120;
                player.wingTime = 18;
                Vector2 above = player.Center - new Vector2(0,220);
                var landing = planner.Choose(player,core,above,new MoonLordMovement.Move { Jump = true },
                    arena);
                check(MoonLordMovement.NextRayIn(head) == 119 && !landing.Jump && !landing.Drop && player.wingTime == 18,
                    "a low flight reserve starts a platform landing well before the deathray without modifying real wings");
                player.Bottom = new Vector2(980,ArenaHeight(65));
                player.velocity = Vector2.Zero;
                player.wingTime = player.wingTimeMax;
                check(MoonLordMovement.IsGrounded(player) &&
                    !planner.Choose(player,core,above,landing,arena).Jump,
                    "on the landing platform the planner saves the restored wings during the windup");
                string focus=Environment.GetEnvironmentVariable("TERRARIA_ASSIST_TEST_FOCUS");
                if(ArmorIDs.Wing.Sets.Stats==null)Terraria.Initializers.WingStatsInitializer.Load();
                if(focus=="plantera" || String.IsNullOrEmpty(focus))CheckPlantera(check);
                if(focus=="plantera")return;
                if(focus=="phases" || focus=="geometry" || focus=="pillars") { CheckPillarCombat(check);return; }
                if(focus=="moon" || String.IsNullOrEmpty(focus))CheckMoonFiringRoute(check);
                CheckMoonLiveProjectileApproach(core,head,eye,check);
                if(focus=="moon")
                {
                    CheckBarrage(core,head,eye,check);
                    CheckLockedVolley(core,head,eye,check);
                    CheckHorizontalForecast(check);
                    CheckSolarWingSweeps(core,head,eye,check);
                    CheckDetachedRayCrossfire(core,head,eye,check);
                    return;
                }
                if(focus=="ritual-route"){CheckCultistRitualLedge(check);return;}
                if(focus=="cultist")
                { CheckCultistNativeMotion(check);CheckCultistDodge(check);CheckCultistAmbientDodge(check);return; }
                CheckBarrage(core,head,eye,check);
                CheckLockedVolley(core,head,eye,check);
                CheckHorizontalForecast(check);
                CheckSolarWingSweeps(core,head,eye,check);
                CheckDetachedRayCrossfire(core,head,eye,check);
                CheckCultistTerrain(check);
                CheckCultistRitualLedge(check);
                CheckCultistNativeMotion(check);
                CheckCultistDodge(check);
                CheckCultistAmbientDodge(check);
                CheckPillarCombat(check);
            }
            finally
            {
                Main.tileSolid[platform] = solid;
                Main.tileSolidTop[platform] = top;
                Main.tileSolid[wood] = living;
            }
        }

        private static void CheckTargetLock(Player player, NPC core, NPC head, Action<bool,string> check)
        {
            var hand = new NPC { whoAmI = 3, active = true, type = NPCID.MoonLordHand, life = 500,
                lifeMax = 500, width = 44, height = 44 };
            hand.ai[3] = core.whoAmI;
            Main.npc[3] = hand;
            try
            {
                player.inventory[0].SetDefaults(ItemID.SolarEruption);
                core.dontTakeDamage = true;
                head.dontTakeDamage = false;
                head.Center = player.Center + new Vector2(258,-110);
                hand.Center = player.Center + new Vector2(244,-110);
                check(Runtime.ChooseMoonLordTarget(player,core,head) == head,
                    "lock sticks to a reachable weak point across small distance changes");
                head.Center = player.Center + new Vector2(55,-525);
                check(Runtime.ChooseMoonLordTarget(player,core,head) == hand,
                    "Solar Eruption switches from an overhead weak point out of reach to a reachable hand");
                head.Center = player.Center + new Vector2(185,-65);
                hand.dontTakeDamage = true;
                check(Runtime.ChooseMoonLordTarget(player,core,hand) == head,
                    "lock immediately switches away from a closed eye");

                hand.ai[0] = 2f;
                hand.ai[1] = 120 + 274;
                check(MoonLordMovement.SphereRushIn(hand) == 18,
                    "hand-eye sphere rush is timed from the actual hand attack phase");

                Projectile ray = Main.projectile[0];
                ray.SetDefaults(ProjectileID.PhantasmalDeathray);
                ray.active = true;
                ray.ai[1] = head.whoAmI;
                ray.Center = player.Center + new Vector2(750,-80);
                ray.velocity = Vector2.UnitY;
                player.controlLeft = player.controlRight = player.controlJump = player.controlDown = false;
                Runtime.BeforeMoonLordMovement(player);
                Vector2 aim;
                check(Runtime.TryMoonLordAim(player,out aim),
                    "a live deathray does not shut off an in-range attack while moving along a safe lane");
                var planner = new MoonLordMovement();
                planner.Observe(player,core);
                check(planner.ShouldPauseFire(new MoonLordMovement.Move { Jump = true }) &&
                    !planner.ShouldPauseFire(new MoonLordMovement.Move { Direction = -1 }),
                    "attack pauses for evasive flight and resumes during lateral movement");
                CheckNativeFollowupSwing(player,head,check);
                ray.active = false;
                core.dontTakeDamage = false;
                head.dontTakeDamage = true;
                core.Center = player.Center + new Vector2(215,45);
                player.controlUseItem = false;
                player.controlLeft = true;
                typeof(Runtime).GetField("moonPlanTick",BindingFlags.NonPublic | BindingFlags.Static).SetValue(null,0);
                Runtime.BeforeMoonLordMovement(player);
                check(Runtime.TryMoonLordAim(player,out aim) && aim == core.Center,
                    "aim retargets the exposed core when the remaining eye closes");
            }
            finally
            {
                Main.npc[3] = new NPC();
            }
        }

        private static void CheckNativeFollowupSwing(Player player, NPC target, Action<bool,string> check)
        {
            foreach (Projectile existing in Main.projectile)
                if (existing.active && existing.type == ProjectileID.SolarWhipSword) existing.active = false;
            player.lastVisualizedSelectedItem = player.HeldItem.Clone();
            player.itemAnimation = player.itemTime = 0;
            player.controlUseItem = false;
            player.releaseUseItem = true;
            player.ItemCheck();
            Projectile chain = Main.projectile.FirstOrDefault(p => p.active && p.type == ProjectileID.SolarWhipSword);
            check(chain != null,"native ItemCheck starts another Solar Eruption swing during the safe window");
            var oldDust = Main.dust;
            bool oldPaused = Main.gamePaused;
            try
            {
                Main.gamePaused = true;
                Main.dust = new Dust[Main.maxDust + 1];
                Main.dust[Main.maxDust] = new Dust();
                var advance = typeof(Projectile).GetMethod("AI_075",BindingFlags.Instance | BindingFlags.NonPublic);
                bool hit = false;
                for (int t = 0; t < 29 && chain.active; t++)
                {
                    advance.Invoke(chain,null);
                    if (!chain.active) break;
                    chain.HandleMovement(chain.velocity);
                    hit |= chain.Colliding(chain.Hitbox,target.Hitbox);
                }
                check(hit,"the native Solar Eruption chain reaches the vulnerable eye during the safe window");
            }
            finally { Main.dust = oldDust; Main.gamePaused = oldPaused; }
        }

        private static void CheckDaybreak(Player player, NPC core, NPC head, Action<bool,string> check)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var replan = typeof(Runtime).GetField("moonPlanTick",flags);
            var advance = typeof(Projectile).GetMethod("AI_113_TargetSticker",BindingFlags.NonPublic | BindingFlags.Instance);
            var damage = typeof(Projectile).GetMethod("Damage_PVE",BindingFlags.NonPublic | BindingFlags.Instance);
            var oldPosition = player.position;
            var oldDust = Main.dust;
            var oldText = Main.combatText;
            bool oldPaused = Main.gamePaused;
            float oldMeleeSpeed = player.meleeSpeed;
            int wallX = -1, wallTop = 4, wallBottom = 130;
            try
            {
                player.position = new Vector2(480,450);
                player.velocity = Vector2.Zero;
                player.inventory[0].SetDefaults(ItemID.DayBreak);
                player.lastVisualizedSelectedItem = player.HeldItem.Clone();
                check(Runtime.MoonLordAutoWeapon(player.HeldItem),"Daybreak is recognized by the Moon Lord weapon dispatch");
                head.dontTakeDamage = true;
                core.dontTakeDamage = false;
                core.ai[0] = 1f;
                core.velocity = new Vector2(1.35f,-0.15f);
                Vector2 origin = MoonLordDaybreak.ShotOrigin(player);
                Vector2 initialCenter = origin + new Vector2(750f,22f);
                core.Center = initialCenter;
                Main.dust = new Dust[Main.maxDust + 1];
                Main.dust[Main.maxDust] = new Dust();
                Main.combatText = Enumerable.Range(0,100).Select(i => new CombatText { active = true }).ToArray();
                foreach (float meleeSpeed in new[] { 1f,0.78f })
                {
                    foreach (Projectile obsolete in Main.projectile)
                        if (obsolete.type == ProjectileID.Daybreak) obsolete.active = false;
                    core.Center = initialCenter;
                    core.life = core.lifeMax = 4000;
                    core.immune[player.whoAmI] = 0;
                    player.meleeSpeed = meleeSpeed;
                    player.controlLeft = true;
                    player.controlUseItem = false;
                    player.itemTime = player.itemAnimation = 0;
                    replan.SetValue(null,0);
                    Runtime.BeforeMoonLordMovement(player);
                    Vector2 aim;
                    check(Runtime.TryMoonLordAim(player,out aim) && aim.Y < origin.Y && aim.X > initialCenter.X,
                        "Daybreak leads the moving weak point and compensates for gravity at melee speed " + meleeSpeed);
                    int x = Main.mouseX, y = Main.mouseY;
                    player.ItemCheck();
                    Projectile spear = Main.projectile.FirstOrDefault(p => p.active && p.type == ProjectileID.Daybreak);
                    check(spear != null && !spear.hostile && spear.tileCollide && Main.mouseX == x && Main.mouseY == y &&
                        Math.Abs(spear.velocity.Length() - player.HeldItem.shootSpeed / meleeSpeed) < 0.02f,
                        "native ItemCheck throws Daybreak at the player's actual melee-adjusted speed " + meleeSpeed);

                    Main.gamePaused = true;
                    for (int update = 1; update <= 144 && spear.active && !spear.IsAttachedTo(core); update++)
                    {
                        core.Center = initialCenter + core.velocity * ((update + 1) / 2);
                        advance.Invoke(spear,null);
                        spear.HandleMovement(spear.velocity);
                        if (spear.active && spear.Colliding(spear.Hitbox,core.Hitbox))
                            damage.Invoke(spear,new object[] { spear.Hitbox,1f });
                    }
                    Main.gamePaused = oldPaused;
                    check(spear.IsAttachedTo(core) && core.life < core.lifeMax,
                        "the native Daybreak spear hits and attaches to the moving core at melee speed " + meleeSpeed);
                    spear.active = false;
                }

                player.meleeSpeed = 1f;
                core.Center = initialCenter;
                core.velocity = Vector2.Zero;
                wallX = (int)(origin.X + 270f) / 16;
                wallTop = (int)(origin.Y + 8f) / 16;
                wallBottom = wallTop + 1;
                Main.tile[wallX,wallTop].type = TileID.Stone;
                Main.tile[wallX,wallTop].active(true);
                Vector2 arcAim;
                int arcTravel;
                check(!Collision.CanHitLine(origin,1,1,core.Center,1,1) &&
                    MoonLordDaybreak.TryAim(player,core,core,out arcAim,out arcTravel),
                    "Daybreak can arc over a low block that obstructs the straight aiming line");
                Main.tile[wallX,wallTop].active(false);
                wallTop = 4;
                wallBottom = 130;
                for (int y = wallTop; y < wallBottom; y++)
                {
                    Main.tile[wallX,y].type = TileID.Stone;
                    Main.tile[wallX,y].active(true);
                }
                Vector2 blockedAim;
                int travel;
                check(!MoonLordDaybreak.TryAim(player,core,core,out blockedAim,out travel),
                    "Daybreak rejects a throw through an arena wall");
                player.controlUseItem = false;
                player.itemTime = player.itemAnimation = 0;
                replan.SetValue(null,0);
                Runtime.BeforeMoonLordMovement(player);
                Runtime.BeforeItemCheck(player);
                check(!player.controlUseItem,"the native attack hook holds Daybreak fire when the trajectory is blocked");
                for (int y = wallTop; y < wallBottom; y++) Main.tile[wallX,y].active(false);
                wallX = -1;

                var hand = new NPC { whoAmI = 3, type = NPCID.MoonLordHand, active = true,
                    life = 500, lifeMax = 500, width = 46, height = 66 };
                hand.ai[3] = core.whoAmI;
                head.dontTakeDamage = false;
                core.dontTakeDamage = true;
                head.Center = origin + new Vector2(340,-40);
                hand.Center = origin + new Vector2(-355,-40);
                Main.npc[3] = hand;
                check(Runtime.ChooseMoonLordTarget(player,core) == head,"Daybreak can target either accessible open weak point");
                for (int i = 0; i < 6; i++)
                {
                    Projectile attached = Main.projectile[30 + i];
                    attached.SetDefaults(ProjectileID.Daybreak);
                    attached.active = true;
                    attached.owner = player.whoAmI;
                    attached.ai[0] = 1f;
                    attached.ai[1] = hand.whoAmI;
                }
                check(Runtime.ChooseMoonLordTarget(player,core) == hand,
                    "Daybreak prefers sustaining its existing spear stacks on an accessible weak point");
                hand.dontTakeDamage = true;
                check(Runtime.ChooseMoonLordTarget(player,core,hand) == head,
                    "Daybreak switches away from a closed eye even when it still has spear stacks");

                head.dontTakeDamage = true;
                core.dontTakeDamage = false;
                player.Bottom = new Vector2(800,42 * 16);
                core.Center = MoonLordDaybreak.ShotOrigin(player) + new Vector2(700,-30);
                player.controlLeft = player.controlRight = player.controlJump = player.controlDown = false;
                replan.SetValue(null,0);
                Runtime.BeforeMoonLordMovement(player);
                check(Runtime.TryMoonLordAim(player,out arcAim) && !player.controlLeft && !player.controlRight && !player.controlJump,
                    "Daybreak keeps the current platform firing position when the distant core is already reachable");
            }
            finally
            {
                if (wallX >= 0)
                    for (int y = wallTop; y < wallBottom; y++) Main.tile[wallX,y].active(false);
                for (int i = 30; i < 36; i++) Main.projectile[i].active = false;
                Main.npc[3] = new NPC();
                Main.gamePaused = oldPaused;
                Main.dust = oldDust;
                Main.combatText = oldText;
                player.position = oldPosition;
                player.meleeSpeed = oldMeleeSpeed;
            }
        }

        private static void CheckMoonFiringRoute(Action<bool,string> check)
        {
            var previousPlayer=Main.LocalPlayer;
            var previousTiles=Main.tile;
            var previousNpcs=Main.npc;
            var previousShots=Main.projectile;
            var clock=typeof(Runtime).GetField("ticks",BindingFlags.Static|BindingFlags.NonPublic);
            int previousTick=(int)clock.GetValue(null);
            bool previousPause=Main.gamePaused;
            try
            {
                Main.gamePaused=false;
                var p=new Player {whoAmI=Main.myPlayer,active=true,chest=-1,releaseJump=true,
                    gravity=0.4f,maxFallSpeed=10f,maxRunSpeed=6f,accRunSpeed=6f,
                    runAcceleration=0.22f,runSlowdown=0.3f,statLife=500,statLifeMax2=500};
                typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                Main.player[Main.myPlayer]=p;
                p.inventory[0].SetDefaults(ItemID.TerraBlade);
                p.Bottom=new Vector2(60*16f,100*16f);
                Main.tile=new Tile[Main.maxTilesX,Main.maxTilesY];
                for(int x=0;x<Main.maxTilesX;x++)
                for(int y=0;y<Main.maxTilesY;y++)
                {
                    var tile=new Tile {type=TileID.Stone};
                    tile.active(y>=115 || x>=40 && x<=73 && y>=100 && y<103);
                    Main.tile[x,y]=tile;
                }
                Main.npc=new NPC[Main.maxNPCs+1];
                var boss=new NPC {whoAmI=0,type=NPCID.MoonLordCore,active=true,life=1200,lifeMax=1200,width=60,height=60};
                Main.npc[0]=boss;boss.Center=new Vector2(60*16f,112*16f);
                Main.projectile=new Projectile[1000];
                check(!CombatGeometry.ClearPath(p.MountedCenter,boss.Center),"Moon Lord shelf starts without a firing angle");
                int firstShot=-1,shotFrames=0;
                float maxLateral=0f;
                var trace=new List<string>();
                var pilot=(MoonLordMovement)typeof(Runtime).GetField("moonMovement",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
                for(int frame=0;frame<200;frame++)
                {
                    clock.SetValue(null,previousTick+1+frame);
                    p.controlLeft=p.controlRight=p.controlDown=p.controlJump=p.controlUseItem=false;
                    Runtime.BeforeMoonLordMovement(p);
                    Runtime.BeforeItemCheck(p);
                    if(p.controlUseItem){if(firstShot<0)firstShot=frame;shotFrames++;}
                    Runtime.AfterItemCheck(p);
                    var move=new MoonLordMovement.Move {Direction=p.controlRight?1:p.controlLeft?-1:0,Drop=p.controlDown,Jump=p.controlJump};
                    StepNativeCultistPilot(p,move);
                    if(frame%5==0)trace.Add(frame+" "+p.Center+" "+p.velocity+" goal="+pilot.LastGoal+" next="+pilot.MoonFollowingWaypoint+" move="+move.Direction+","+move.Jump);
                    maxLateral=Math.Max(maxLateral,Math.Abs(p.Center.X-60*16));
                }
                System.IO.File.WriteAllLines(AssistTests.FixturePath("moon-firing-route.txt"),trace);
                check(firstShot>=0 && shotFrames>=12 && maxLateral>128f,
                    "Moon Lord pilot rounds a solid shelf and regains a Terra Blade firing angle (first frame "+firstShot+", attack frames "+shotFrames+", lateral travel "+(int)maxLateral+")");
            }
            finally
            {
                Main.tile=previousTiles;Main.npc=previousNpcs;Main.projectile=previousShots;
                Main.player[Main.myPlayer]=previousPlayer;Main.gamePaused=previousPause;clock.SetValue(null,previousTick);
            }
        }

        private static void CheckMoonLiveProjectileApproach(NPC core,NPC head,NPC eye,Action<bool,string> check)
        {
            head.ai[0]=head.ai[1]=0f;eye.active=false;
            foreach(int type in new[]{ProjectileID.PhantasmalBolt,ProjectileID.PhantasmalEye})
            {
                var p=new Player { maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.38f,
                    runSlowdown=0.3f,gravity=0.4f,maxFallSpeed=10f,releaseJump=true,
                    wingsLogic=29,wingTimeMax=180,wingTime=180 };
                p.inventory[0].SetDefaults(ItemID.TerraBlade);
                p.Center=new Vector2(980,ArenaHeight(65)-114f);
                p.velocity=new Vector2(2f,0f);
                var shot=Main.projectile[24];shot.SetDefaults(type);shot.active=true;
                bool tracking=type==ProjectileID.PhantasmalEye;
                shot.Center=p.Center+(tracking?new Vector2(55f,-168f):new Vector2(388f,-45f));
                shot.velocity=tracking?new Vector2(-4.88f,12.91f):new Vector2(-7.92f,1.14f);
                if(tracking){shot.ai[0]=2;shot.ai[2]=28;}
                else shot.ai[1]=1;
                check(MoonLordMovement.HasImminentBarrage(p),"an approaching live Moon Lord projectile "+type+
                    " triggers an early replan before it enters the old seven-tick window");
                var planner=new MoonLordMovement();
                var arena=new MoonLordArena(p);
                var move=new MoonLordMovement.Move { Direction=-1,Jump=true };
                int lastPlan=-3, contacts=0;
                var trace=new System.Collections.Generic.List<string>();
                for(int frame=0;frame<32 && shot.active;frame++)
                {
                    int elapsed=frame-lastPlan;
                    if(elapsed>=3 || MoonLordMovement.HasImminentBarrage(p))
                    {
                        planner.Observe(p,core);
                        move=planner.Plan(p,core,p.Center+new Vector2(-55f,0f),move,arena,elapsed);
                        lastPlan=frame;
                    }
                    Vector2 previous=p.Center, start=shot.Center;
                    var controls=planner.FollowRoute(move,frame-lastPlan);
                    StepPilot(p,controls);
                    trace.Add(frame+" p="+p.Center+" v="+p.velocity+" t="+start+" move="+controls.Direction+","+controls.Jump+
                        " expected="+planner.ExpectedCenter(frame-lastPlan+1)+" risk="+planner.LastProjectedRisk+" ttl="+shot.timeLeft);
                    bool blast=tracking && Vector2.DistanceSquared(start,p.Center)<30f*30f;
                    if(tracking)shot.velocity=MoonLordMovement.HomePhantasmalEye(shot.velocity,p.Center-start,(int)++shot.ai[2]);
                    if(!blast)shot.Center+=shot.velocity*(1+shot.extraUpdates);
                    if(MoonLordMovement.SweptHit(start-previous,shot.Center-p.Center,
                        p.Size*0.5f+(blast?new Vector2(15f):shot.Size*0.5f)))contacts++;
                    if(blast)shot.active=false;
                }
                shot.active=false;
                System.IO.File.WriteAllLines(AssistTests.FixturePath("moon-projectile-"+type+".txt"),trace);
                check(contacts==0,"Terra Blade movement clears live Moon Lord projectile "+type+
                    " while braking before a turn ("+contacts+" contacts)");
            }
        }

        private static void CheckBarrage(NPC core, NPC head, NPC eye, Action<bool,string> check)
        {
            var player = new Player { maxRunSpeed = 6f, accRunSpeed = 6f, runAcceleration = 0.38f,
                runSlowdown = 0.3f, maxFallSpeed = 10f, gravity = 0.4f, releaseJump = true,
                wingsLogic = 29, wingTimeMax = 180, wingTime = 180 };
            player.Bottom = new Vector2(940,ArenaHeight(65));
            var arena = new MoonLordArena(player);
            var planner = new MoonLordMovement();
            eye.active = true;
            eye.Center = player.Center;
            eye.damage = 60;
            eye.ai[0] = -2;
            head.ai[0] = head.ai[1] = 0;
            var neutral = default(MoonLordMovement.Move);
            var stay = planner.Choose(player,core,player.Center,neutral,arena);
            check(!stay.Jump && !stay.Drop && stay.Direction == 0,
                "a detached True Eye touching the player does not create a false contact dodge");
            check(MoonLordMovement.SweptHit(new Vector2(-24,0),new Vector2(16,0),new Vector2(10,22)) &&
                !MoonLordMovement.SweptHit(new Vector2(-24,40),new Vector2(16,40),new Vector2(10,22)),
                "a fast bolt crossing the whole hitbox between ticks is detected, while a different lane stays safe");
            eye.active = false;

            var bolts = new Projectile[6];
            for (int i = 0; i < bolts.Length; i++)
            {
                Projectile bolt = Main.projectile[10 + i];
                bolt.SetDefaults(ProjectileID.PhantasmalBolt);
                int side = i % 2 == 0 ? 1 : -1;
                bolt.Center = player.Center + new Vector2(side * (430 + i / 2 * 80f),i < 4 ? 0f : -52f);
                bolt.velocity = new Vector2(-side * 8f,0f);
                bolt.active = true;
                bolts[i] = bolt;
            }
            int hits = 0, actions = 0, airborne = 0;
            var move = neutral;
            for (int t = 0; t < 95; t++)
            {
                if (t % 3 == 0)
                    move = planner.Choose(player,core,player.Center,move,arena);
                if (move.Jump || move.Drop) actions++;
                Vector2 previous = player.Center;
                StepPilot(player,move);
                if (!MoonLordMovement.IsGrounded(player)) airborne++;
                foreach (Projectile bolt in bolts)
                {
                    Vector2 start = bolt.Center - previous;
                    bolt.Center += bolt.velocity * (1 + bolt.extraUpdates);
                    Vector2 end = bolt.Center - player.Center;
                    if (MoonLordMovement.SweptHit(start,end,(player.Size + bolt.Size) * 0.5f)) hits++;
                    if (t == 35) bolt.active = false;
                }
            }
            check(hits == 0 && actions > 0,"the pilot changes platform levels to clear a fast two-sided barrage (" + hits + " impacts)");
            check(MoonLordMovement.IsGrounded(player) && player.wingTime == player.wingTimeMax && airborne < 85,
                "after the barrage the pilot lands, refills flight and stops tapping jump");
        }

        private static void CheckLockedVolley(NPC core, NPC head, NPC eye, Action<bool,string> check)
        {
            int aim, first, second;
            var hand = new NPC { whoAmI = 3, type = NPCID.MoonLordHand, active = true, life = 500 };
            hand.ai[3] = core.whoAmI;
            hand.ai[0] = 3f;
            hand.ai[1] = 510 + 55;
            check(MoonLordMovement.BoltVolleyTiming(hand,out aim,out first,out second) && aim == 16 && first == 21 && second == 28,
                "the left hand's native 600-tick schedule predicts aim lock and both bolts before launch");
            hand.ai[2] = 1f;
            hand.ai[1] = 120 + 71;
            check(MoonLordMovement.BoltVolleyTiming(hand,out aim,out first,out second) && aim == 0 && first == 5 && second == 12,
                "the right hand retains the observed locked angle for two bolts five and twelve ticks later");
            head.ai[0] = 3f;
            head.ai[1] = 645 + 161;
            check(MoonLordMovement.BoltVolleyTiming(head,out aim,out first,out second) && aim == 0 && first == 5 && second == 12,
                "the second forehead volley uses its own 1200-tick attack clock");
            eye.ai[0] = 1f;
            eye.ai[1] = 53 + 72;
            check(MoonLordMovement.BoltVolleyTiming(eye,out aim,out first,out second) && aim == -1 && first == 4 && second == 11,
                "the detached True Eye uses its actual offset clock for the locked volley");
            check(MoonLordMovement.HomePhantasmalEye(new Vector2(0,4),new Vector2(-60,20),18).X < 0f &&
                MoonLordMovement.HomePhantasmalEye(new Vector2(0,4),new Vector2(60,20),18).X > 0f &&
                MoonLordMovement.HomePhantasmalEye(new Vector2(0,4),new Vector2(60,-50),90) == new Vector2(0,4),
                "the pursuit eye changes course with the predicted side and stops steering after 90 ticks");
            check(MoonLordMovement.SphereRushVelocity(Vector2.Zero,new Vector2(40,-180),true).Y > 0f &&
                MoonLordMovement.SphereRushVelocity(Vector2.Zero,new Vector2(40,-180),false).Y < 0f,
                "the hand releases spheres diagonally below the player while a detached eye aims directly");

            var player = new Player { maxRunSpeed = 5.5f, accRunSpeed = 5.5f, runAcceleration = 0.28f,
                runSlowdown = 0.26f, maxFallSpeed = 10f, gravity = 0.4f, releaseJump = true,
                wingsLogic = 29, wingTimeMax = 180, wingTime = 180 };
            player.Bottom = new Vector2(920,ArenaHeight(65));
            player.velocity = new Vector2(4f,0f);
            var arena = new MoonLordArena(player);
            var planner = new MoonLordMovement();
            head.ai[0] = head.ai[1] = 0;
            eye.active = false;
            hand.ai[2] = 0f;
            hand.Center = player.Center + new Vector2(370,-32);
            hand.localAI[0] = MathHelper.Pi;
            hand.localAI[1] = 0.8f;
            Main.npc[3] = hand;
            var shots = new[] { Main.projectile[20],Main.projectile[21],Main.projectile[22] };
            foreach (Projectile bolt in shots)
            {
                bolt.SetDefaults(ProjectileID.PhantasmalBolt);
                bolt.active = false;
            }
            var seeker = Main.projectile[23];
            seeker.SetDefaults(ProjectileID.PhantasmalEye);
            seeker.Center = player.Center + new Vector2(-165,-175);
            seeker.velocity = new Vector2(3f,5f);
            seeker.ai[0] = 2f;
            seeker.active = true;
            var move = default(MoonLordMovement.Move);
            int lastPlan = -3;
            int impacts = 0;
            try
            {
                for (int t = 0; t < 86; t++)
                {
                    int phase = 56 + t;
                    hand.ai[0] = phase < 90 ? 3f : 0f;
                    hand.ai[1] = 510 + phase;
                    if (t == 23)
                    {
                        shots[2].Center = player.Center + new Vector2(-160,-52);
                        shots[2].velocity = new Vector2(8f,0f);
                        shots[2].active = true;
                    }
                    int elapsed = t - lastPlan;
                    if (elapsed >= 3 || MoonLordMovement.HasImminentBarrage(player))
                    {
                        planner.Observe(player,core);
                        move = planner.Plan(player,core,player.Center,move,arena,elapsed);
                        lastPlan = t;
                    }
                    Vector2 previous = player.Center;
                    StepPilot(player,planner.FollowRoute(move,t - lastPlan));
                    if (phase + 1 < 71)
                    {
                        Vector2 lead = player.Center + player.velocity * 20f - hand.Center;
                        hand.localAI[0] += MathHelper.WrapAngle((float)Math.Atan2(lead.Y,lead.X) - hand.localAI[0]) * 0.5f;
                    }
                    if (phase + 1 == 76 || phase + 1 == 83)
                    {
                        Projectile bolt = shots[phase + 1 == 76 ? 0 : 1];
                        float angle = hand.localAI[0];
                        var direction = new Vector2((float)Math.Cos(angle),(float)Math.Sin(angle));
                        bolt.Center = hand.Center + Utils.Vector2FromElipse(direction,new Vector2(30f,66f) * hand.localAI[1]);
                        bolt.velocity = direction * 8f;
                        bolt.active = true;
                    }
                    foreach (Projectile bolt in shots)
                    {
                        if (!bolt.active) continue;
                        Vector2 start = bolt.Center;
                        bolt.Center += bolt.velocity * (1 + bolt.extraUpdates);
                        if (MoonLordMovement.SweptHit(start - previous,bolt.Center - player.Center,(bolt.Size + player.Size) * 0.5f))
                            impacts++;
                    }
                    if (seeker.active)
                    {
                        Vector2 start = seeker.Center;
                        Vector2 relative = player.Center - start;
                        bool exploded = relative.LengthSquared() < 900f;
                        seeker.ai[2]++;
                        if (!exploded)
                        {
                            seeker.velocity = MoonLordMovement.HomePhantasmalEye(seeker.velocity,relative,(int)seeker.ai[2]);
                            seeker.Center += seeker.velocity;
                        }
                        Vector2 halfSize = (exploded ? new Vector2(15f) : seeker.Size * 0.5f) + player.Size * 0.5f;
                        if (MoonLordMovement.SweptHit(start - previous,seeker.Center - player.Center,halfSize)) impacts++;
                        seeker.active = !exploded;
                    }
                }
                check(impacts == 0,"a tracked-eye and locked double-bolt crossfire clears the moving player (" + impacts + " impacts)");
                foreach (Projectile bolt in shots) bolt.active = false;
                seeker.active = false;
                shots[0].Center = player.Center + new Vector2(120,0);
                shots[0].velocity = new Vector2(-8f,0f);
                shots[0].active = true;
                check(MoonLordMovement.HasImminentBarrage(player),
                    "a close fast bolt interrupts the usual three-tick replanning delay");
            }
            finally
            {
                foreach (Projectile bolt in shots) bolt.active = false;
                seeker.active = false;
                Main.npc[3] = new NPC();
            }
        }

        private static void CheckHorizontalForecast(Action<bool,string> check)
        {
            // At these speeds the native control function covers braking, acceleration and air coasting.
            foreach (bool grounded in new[] { false,true })
            foreach (int direction in new[] { -1,0,1 })
            foreach (float speed in new[] { -5.6f, -3f, 3f, 5.6f })
            {
                var player = new Player { maxRunSpeed = 5f, accRunSpeed = 7f, runAcceleration = 0.3f,
                    runSlowdown = 0.2f, wingsLogic = 29, velocity = new Vector2(speed,grounded ? 0f : 2f),
                    controlLeft = direction < 0, controlRight = direction > 0 };
                float expected = MoonLordMovement.ForecastHorizontal(speed,direction,grounded,true,true,5f,7f,0.3f,0.2f);
                player.HorizontalMovement();
                if (Math.Abs(player.velocity.X - expected) > 0.001f)
                    throw new Exception("FAIL predicted horizontal control diverged from native movement.");
            }
            check(true,"horizontal forecasting matches native acceleration, reversal and airborne friction");
        }

        private static void CheckSolarWingSweeps(NPC core, NPC head, NPC eye, Action<bool,string> check)
        {
            if (ArmorIDs.Wing.Sets.Stats == null) Terraria.Initializers.WingStatsInitializer.Load();
            Item wings = new Item();
            wings.SetDefaults(ItemID.WingsSolar);
            Projectile ray = Main.projectile[0];
            eye.active = false;
            for (int side = -1; side <= 1; side += 2)
            {
                var player = new Player { maxRunSpeed = 6.7f, accRunSpeed = 6.7f, runAcceleration = 0.38f,
                    runSlowdown = 0.32f, maxFallSpeed = 10f, gravity = 0.4f, releaseJump = true,
                    wingsLogic = wings.wingSlot };
                var stats = player.GetWingStats(wings.wingSlot);
                player.wingTimeMax = stats.FlyTime;
                player.wingTime = 14f;
                player.Bottom = new Vector2(side > 0 ? 1230 : 615,ArenaHeight(65) - 110);
                player.velocity = new Vector2(side * 3f,-2f);
                var arena = new MoonLordArena(player);
                var planner = new MoonLordMovement();
                var move = default(MoonLordMovement.Move);
                core.Center = player.Center + new Vector2(side * 78f,130f);
                core.velocity = Vector2.Zero;
                head.ai[0] = 1f;
                head.Center = core.Center - new Vector2(0,400f);
                ray.SetDefaults(ProjectileID.PhantasmalDeathray);
                ray.localAI[1] = 2400;
                ray.ai[1] = head.whoAmI;
                ray.active = false;
                int hitFrames = 0, firstHit = -1;
                var trace = new List<string>();
                float beforeRay = 0f;
                float replenished = player.wingTime;
                for (int tick = -105; tick < 180; tick++)
                {
                    bool onPlatform = MoonLordMovement.IsGrounded(player);
                    player.accRunSpeed = onPlatform ? player.maxRunSpeed : Math.Max(player.maxRunSpeed,stats.AccRunSpeedOverride);
                    player.runAcceleration = onPlatform ? 0.38f : 0.38f * stats.AccRunAccelerationMult;
                    head.ai[1] = StartOfRay(true) + 180 + tick;
                    if (tick == 0)
                    {
                        beforeRay = player.wingTime;
                        Vector2 relative = player.Center - head.Center;
                        int sign = relative.X < 0f ? 1 : -1;
                        ray.ai[0] = sign * MathHelper.TwoPi / 540f;
                        ray.velocity = Vector2.Transform(Vector2.Normalize(relative),Matrix.CreateRotationZ(-sign * MathHelper.Pi / 3f));
                        ray.Center = head.Center;
                        ray.active = true;
                    }
                    if (tick % 3 == 0)
                    {
                        Vector2 bait = player.Center + new Vector2(side * 700f,-500f);
                        move = planner.Choose(player,core,bait,move,arena);
                    }
                    StepPilot(player,planner.FollowRoute(move,(tick + 105) % 3));
                    if (tick < 0) replenished = Math.Max(replenished,player.wingTime);
                    Vector2 follow = player.Center + new Vector2(0,130f) - core.Center;
                    if (follow.LengthSquared() > 400f)
                    {
                        Vector2 previous = core.velocity;
                        core.SimpleFlyMovement(Vector2.Normalize(follow - previous) * 8f,0.5f);
                        core.velocity = Vector2.Lerp(previous,core.velocity,0.5f);
                    }
                    core.Center += core.velocity;
                    head.Center = core.Center - new Vector2(0,400f);
                    if (!ray.active) continue;
                    ray.Center = head.Center;
                    ray.velocity = Vector2.Transform(ray.velocity,Matrix.CreateRotationZ(ray.ai[0]));
                    ray.localAI[0] = tick + 1;
                    ray.scale = Math.Min(1f,(float)Math.Sin((tick + 1) * MathHelper.Pi / 180f) * 10f);
                    if (tick % 6 == 0)
                        trace.Add(string.Format("{0}: {1:0},{2:0} v{3:0.0},{4:0.0} d{5} j{6} s{7} w{8:0} r{9:0}",
                            tick,player.Center.X,player.Center.Y,player.velocity.X,player.velocity.Y,
                            move.Direction,move.Jump ? 1 : 0,move.Drop ? 1 : 0,player.wingTime,planner.LastProjectedSevereHits));
                    if (ray.localAI[0] < 180 && ray.Colliding(ray.Hitbox,player.Hitbox))
                    {
                        if (firstHit < 0) firstHit = tick;
                        hitFrames++;
                    }
                }
                ray.active = false;
                check(replenished == player.wingTimeMax && beforeRay >= player.wingTimeMax * 0.5f,
                    "Solar wings refill before evasive takeoff and have reserve when the beam spawns (" +
                    side + ", " + beforeRay + " of " + player.wingTimeMax + ")");
                check(hitFrames == 0,"Solar wings avoid the moving head's complete sweep in a layered arena (" +
                    side + ", collision frames " + hitFrames + ", first " + firstHit + ") " +
                    (hitFrames == 0 ? "" : String.Join(" | ",trace)));
            }
        }

        private static void CheckCultistDodge(Action<bool,string> check)
        {
            var oldPlayer=Main.LocalPlayer;
            var oldNpcs=Main.npc;
            var oldShots=Main.projectile;
            var oldRandom=Main.rand;
            var oldWorld=Main.ActiveWorldFileData;
            var oldText=Main.combatText;
            var oldGore=Main.gore;
            bool oldMoon=Runtime.MoonLordAssistEnabled,oldCultist=Runtime.CultistAssistEnabled,oldPaused=Main.gamePaused;
            var tickField=typeof(Runtime).GetField("ticks",BindingFlags.NonPublic|BindingFlags.Static);
            int oldTick=(int)tickField.GetValue(null);
            try
            {
                Main.gamePaused=false;
                Runtime.MoonLordAssistEnabled=false;
                Runtime.CultistAssistEnabled=true;
                Main.combatText=Enumerable.Range(0,100).Select(i=>new CombatText { active=true }).ToArray();
                Main.gore=Enumerable.Range(0,Main.maxGore+1).Select(i=>new Gore { active=true }).ToArray();
                foreach (int mode in new[]{0,1,2})
                foreach (int wingItem in new[]{ItemID.SteampunkWings,ItemID.WingsSolar})
                foreach (int phase in new[]{3,2,4,7,8,5,9,10})
                foreach (int side in new[]{-1,1})
                {
                    if(phase==10 && mode!=0)continue;
                    Main.ActiveWorldFileData=new Terraria.IO.WorldFileData { GameMode=mode };
                    Main.rand=new Terraria.Utilities.UnifiedRandom(2300+phase*7+side);
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    var player=new Player { whoAmI=Main.myPlayer,active=true,chest=-1,maxRunSpeed=6f,accRunSpeed=6f,
                        runAcceleration=0.35f,runSlowdown=0.3f,maxFallSpeed=10f,gravity=0.4f,releaseJump=true,
                        statLife=500,statLifeMax2=500 };
                    typeof(Player).GetProperty("talkNPC").SetValue(player,-1,null);
                    var wings=new Item();
                    wings.SetDefaults(wingItem);
                    player.wingsLogic=wings.wingSlot;
                    var stats=player.GetWingStats(wings.wingSlot);
                    player.wingTime=player.wingTimeMax=stats.FlyTime;
                    player.inventory[0].SetDefaults(ItemID.TerraBlade);
                    player.Bottom=new Vector2(1050,ArenaHeight(65));
                    Main.player[Main.myPlayer]=player;
                    var boss=new NPC();
                    boss.SetDefaults(NPCID.CultistBoss);
                    boss.whoAmI=1;
                    boss.active=true;
                    boss.localAI[0]=1f;
                    boss.target=player.whoAmI;
                    boss.life=boss.lifeMax=10000;
                    if(phase==10)boss.life=boss.lifeMax=32000;
                    if(phase==7 || phase==8)boss.life=2000;
                    boss.Center=player.Center+new Vector2(side*175,-205);
                    Main.npc[1]=boss;
                    if(phase==5)boss.ai[0]=5f;
                    if(phase==9)
                    {
                        for(int segment=0;segment<30;segment++)
                        {
                            var part=new NPC();
                            part.SetDefaults(segment==0?NPCID.CultistDragonHead:
                                segment==29?NPCID.CultistDragonTail:NPCID.CultistDragonBody1+segment%4);
                            part.whoAmI=10+segment;
                            part.active=true;
                            part.alpha=0;
                            part.localAI[3]=1;
                            part.target=player.whoAmI;
                            part.realLife=10;
                            part.ai[0]=segment<29?part.whoAmI+1:0;
                            part.ai[1]=segment>0?part.whoAmI-1:0;
                            part.Center=player.Center+new Vector2(side*(540f+segment*36f),-160f);
                            part.velocity=segment==0?new Vector2(-side*16f,2f):Vector2.Zero;
                            Main.npc[part.whoAmI]=part;
                        }
                    }
                    int impacts=0,first=-1,attacks=0,addHits=0,rituals=0;
                    float closestRitual=float.MaxValue;
                    bool ritualBroken=false;
                    var nativeDamage=typeof(Projectile).GetMethod("Damage_PVE",BindingFlags.NonPublic|BindingFlags.Instance);
                    var details=new List<string>();
                    var steps=new List<string>();
                    var opening=new List<string>();
                    var addHealth=new int[Main.npc.Length];
                    for(int tick=0;tick<(phase==10?1800:320);tick++)
                    {
                        Main.gamePaused=false;
                        bool floor=MoonLordMovement.IsGrounded(player);
                        player.accRunSpeed=floor?player.maxRunSpeed:Math.Max(player.maxRunSpeed,stats.AccRunSpeedOverride);
                        float acceleration=phase==10?0.12f:0.35f;
                        player.runAcceleration=floor?acceleration:acceleration*stats.AccRunAccelerationMult;
                        tickField.SetValue(null,oldTick+tick+1);
                        player.controlLeft=player.controlRight=player.controlJump=player.controlDown=false;
                        bool casting=tick< (phase==3?41:phase==2?5:phase==4?21:45);
                        if(phase!=5 && phase!=10)
                        {
                            boss.ai[0]=casting && phase!=9?phase:0;
                            boss.ai[1]=casting?tick:-1000;
                            boss.ai[3]=0;
                        }
                        if(phase==10 && (tick==80 || tick==260 || tick==440))
                        {
                            int index=50+tick/180;
                            var extra=new NPC();
                            extra.SetDefaults(tick==260?NPCID.DeadlySphere:tick==440?NPCID.Eyezor:NPCID.SwampThing);
                            extra.whoAmI=index;extra.active=true;extra.target=player.whoAmI;
                            addHealth[index]=extra.lifeMax;extra.life=extra.lifeMax=20000;
                            extra.Center=player.Center+new Vector2(-side*310f,tick==260?-100f:0f);
                            extra.velocity=new Vector2(side*3f,0f);
                            Main.npc[index]=extra;
                        }
                        Runtime.BeforeMoonLordMovement(player);
                        var move=new MoonLordMovement.Move { Direction=player.controlLeft?-1:player.controlRight?1:0,
                            Jump=player.controlJump,Drop=player.controlDown };
                        StepNativeCultistPilot(player,move);
                        if(phase==5 || phase==10)
                        {
                            player.itemTime=Math.Max(0,player.itemTime-1);
                            player.itemAnimation=Math.Max(0,player.itemAnimation-1);
                            player.controlUseItem=false;
                            player.lastVisualizedSelectedItem=player.HeldItem.Clone();
                            int before=Main.projectile.Count(p=>p.active && p.type==985);
                            player.ItemCheck();
                            if(Main.projectile.Count(p=>p.active && p.type==985)>before)attacks++;
                            player.controlUseItem=false;
                            if((phase==5 || phase==10 && boss.ai[0]==5f) && tick%30==0)
                            {
                                Vector2 shotAim;
                                bool canAim=CultistTerraBlade.TryAim(player,boss,out shotAim);
                                details.Add(tick+" player="+player.Center+" boss="+boss.Center+" life="+boss.life+
                                    " stage="+boss.ai[0]+","+boss.ai[1]+" invul="+boss.dontTakeDamage+" aim="+canAim+
                                    " beams="+Main.projectile.Count(p=>p.active && p.friendly)+" wing="+player.wingTime+
                                    " move="+move.Direction+","+move.Jump+","+move.Drop+" jump="+player.jump+" release="+player.releaseJump+
                                    " risk="+((MoonLordMovement)typeof(Runtime).GetField("cultistMovement",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)).LastProjectedRisk+
                                    " goal="+typeof(Runtime).GetField("cultistRitualGoal",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null));
                                foreach(NPC clone in Main.npc)
                                    if(clone.active && clone.type==NPCID.CultistBossClone)details.Add("clone "+clone.Center);
                            }
                        }
                        if(impacts==0 || phase==10)
                        {
                            var forecast=(MoonLordMovement)typeof(Runtime).GetField("cultistMovement",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
                            steps.Add(tick+" "+player.Center+" v="+player.velocity+" m="+move.Direction+","+move.Jump+" risk="+forecast.LastProjectedRisk+" wing="+player.wingTime+" phase="+boss.ai[0]+":"+boss.ai[1]);
                            if(phase==10 && tick<120)opening.Add(steps[steps.Count-1]);
                            if(steps.Count>25)steps.RemoveAt(0);
                        }
                        Main.gamePaused=true;
                        foreach(NPC nativeNpc in Main.npc)
                            if(nativeNpc.active)for(int immune=0;immune<nativeNpc.immune.Length;immune++)if(nativeNpc.immune[immune]>0)nativeNpc.immune[immune]--;
                        bool wasRitual=boss.ai[0]==5f;
                        boss.AI();
                        if(phase==10)boss.position+=boss.velocity;
                        if(phase==5)
                        {
                            foreach(NPC clone in Main.npc)
                                if(clone.active && clone.type==NPCID.CultistBossClone)clone.AI();
                            if(boss.ai[0]==6f)
                                throw new Exception("FAIL Cultist ritual hit a decoy in mode "+mode+" wing "+wingItem+" side "+side);
                            if(tick>120 && boss.ai[0]==0f)
                            {
                                ritualBroken=true;
                                break;
                            }
                        }
                        boss.justHit=false;
                        if(phase==10 && wasRitual && boss.ai[0]==0f)rituals++;
                        if(phase==5 || phase==10)
                        {
                            if(boss.ai[0]==5f && boss.ai[1]>=120f)
                            {
                                var circle=Main.projectile.FirstOrDefault(p=>p.active && p.type==490 && p.ai[1]==boss.whoAmI);
                                if(circle!=null)closestRitual=Math.Min(closestRitual,Vector2.Distance(player.Center,circle.Center));
                            }
                        }
                        foreach(NPC npc in Main.npc)
                        {
                            if(phase==10 && npc.active && npc.type==NPCID.CultistBossClone)
                            { npc.AI();npc.position+=npc.velocity;if(boss.ai[0]==6f)throw new Exception("continuous Cultist ritual hit a decoy");continue; }
                            bool dragon=npc.type>=NPCID.CultistDragonHead && npc.type<=NPCID.CultistDragonTail;
                            if(dragon && npc.type!=NPCID.CultistDragonHead &&
                                (npc.realLife>=0 && !Main.npc[npc.realLife].active || !Main.npc[(int)npc.ai[1]].active))
                            { npc.active=false;continue; }
                            if(dragon && npc.type!=NPCID.CultistDragonTail && npc.localAI[3]!=0f &&
                                (!Main.npc[(int)npc.ai[0]].active || Main.npc[(int)npc.ai[0]].aiStyle!=npc.aiStyle))
                            { npc.active=false;continue; }
                            if(npc==boss || !npc.active || (npc.type!=NPCID.AncientLight && npc.type!=NPCID.AncientDoom && !dragon &&
                                !(phase==10 && MoonLordMovement.AmbientHostile(npc))))continue;
                            if(npc.type==NPCID.CultistDragonHead)
                            {
                                Vector2 expected=MoonLordMovement.ForecastDragonVelocity(npc.Center,npc.velocity,
                                    player.Center,npc.height*0.5f,player.height*0.5f,npc.direction);
                                npc.AI();
                                if(Vector2.DistanceSquared(expected,npc.velocity)>0.01f)
                                    throw new Exception("FAIL dragon steering disagrees with native AI: "+expected+" / "+npc.velocity);
                            }
                            else
                            npc.AI();
                            npc.justHit=false;if(!npc.active)continue;
                            if(phase==10 && !npc.noGravity)npc.velocity.Y=Math.Min(10f,npc.velocity.Y+0.3f);
                            if(phase==10)StepNativeNpcCollision(npc);else npc.position+=npc.velocity;
                            if(npc.damage>0 && npc.Hitbox.Intersects(player.Hitbox))
                            {
                                impacts++;
                                if(first<0)first=tick;
                                details.Add("npc "+npc.type+" at "+tick);
                                npc.active=false;
                            }
                        }
                        foreach(Projectile shot in Main.projectile)
                        {
                            if(!shot.active || (!shot.hostile && !((phase==5 || phase==10) && shot.friendly))) continue;
                            Vector2? expectedArc=null;
                            if(shot.type==466)
                            {
                                var planning=(MoonLordMovement)typeof(Runtime).GetField("cultistMovement",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
                                int age=(int)tickField.GetValue(null)-(int)typeof(Runtime).GetField("cultistPlanTick",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)+1;
                                var traces=(Array)typeof(MoonLordMovement).GetField("cultistArcs",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(planning);
                                int count=(int)typeof(MoonLordMovement).GetField("cultistArcCount",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(planning);
                                for(int index=0;index<count;index++)
                                {
                                    object trace=traces.GetValue(index);
                                    if((int)trace.GetType().GetField("SourceIndex").GetValue(trace)==shot.whoAmI)
                                        expectedArc=((Vector2[])trace.GetType().GetField("Head").GetValue(trace))[age];
                                }
                            }
                            for(int sub=0;sub<=shot.extraUpdates && shot.active;sub++)
                            {
                                for(int immune=0;immune<shot.localNPCImmunity.Length;immune++)if(shot.localNPCImmunity[immune]>0)shot.localNPCImmunity[immune]--;
                                if(shot.hostile && shot.damage>0 && shot.Colliding(shot.Hitbox,player.Hitbox))
                                {
                                    impacts++;
                                    if(first<0)first=tick;
                                    details.Add("hit "+shot.type+" at "+tick+" move="+move.Direction+","+move.Jump+
                                        " source="+shot.Center+" velocity="+shot.velocity+" age="+shot.ai[0]+","+shot.ai[1]+
                                        " risk="+((MoonLordMovement)typeof(Runtime).GetField("cultistMovement",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)).LastProjectedRisk+
                                        (phase==10?" HISTORY "+String.Join(" ; ",steps):""));
                                    shot.active=false;
                                    break;
                                }
                                int beforeLife=player.statLife;
                                shot.AI();
                                if(player.statLife<beforeLife)
                                { impacts++;if(first<0)first=tick;details.Add("native explosion hurt at "+tick+" type="+shot.type); }
                                if(!shot.active)break;
                                Vector2 allowed=shot.tileCollide?Collision.TileCollision(shot.position,shot.velocity,shot.width,shot.height,true,true):shot.velocity;
                                shot.position+=allowed;
                                if((phase==5 || phase==10) && shot.friendly)
                                {
                                    int oldAddLife=phase==10?Main.npc.Where(n=>n.active && n.whoAmI>=50).Sum(n=>Math.Max(0,n.life)):0;
                                    nativeDamage.Invoke(shot,new object[]{shot.Hitbox,1f});
                                    if(phase==10 && Main.npc.Where(n=>n.active && n.whoAmI>=50).Sum(n=>Math.Max(0,n.life))<oldAddLife)addHits++;
                                    if(phase==10)foreach(NPC add in Main.npc)
                                        if(add.active && addHealth[add.whoAmI]>0 && add.life<=20000-addHealth[add.whoAmI])
                                        { add.life=0;add.HitEffect(0,1.0);add.active=false; }
                                }
                                if(Vector2.DistanceSquared(allowed,shot.velocity)>0.01f)
                                {
                                    if(shot.type==466) { shot.position+=shot.velocity;shot.velocity=Vector2.Zero; }
                                    else shot.active=false;
                                }
                                if(shot.type==466 && shot.frameCounter==0)
                                {
                                    for(int p=shot.oldPos.Length-1;p>0;p--)shot.oldPos[p]=shot.oldPos[p-1];
                                    shot.oldPos[0]=shot.position;
                                }
                                if(--shot.timeLeft<=0)shot.active=false;
                            }
                            if(shot.type==466 && shot.active && expectedArc.HasValue && Vector2.DistanceSquared(expectedArc.Value,shot.Center)>1f)
                                throw new Exception("Lightning forecast differs from native AI at "+tick+" phase "+phase+": "+expectedArc+" actual "+shot.Center);
                        }
                    }
                    if(phase==10)
                        check(attacks>=12 && addHits>0,"continuous native Cultist AI with eclipse adds keeps firing ("+attacks+
                            " sword waves, "+addHits+" native add hits, "+impacts+" incoming contacts, "+rituals+" interrupted rituals)");
                    if(phase==10)check(rituals>0,"slow-acceleration continuous Cultist fight completes a native ritual from outside the circle");
                    if(phase==5 || phase==10)check(closestRitual>=300f,
                        "Cultist stays outside the ritual summon zone while the real target is vulnerable (mode "+mode+", wing "+wingItem+", phase "+phase+", side "+side+", minimum distance "+closestRitual+")");
                    if(phase==5)
                        check(ritualBroken,"Cultist native ritual is interrupted with Terra Blade before summoning a dragon (mode "+
                            mode+", wing "+wingItem+", side "+side+") "+(ritualBroken?"":String.Join(" | ",details)));
                    check(impacts==0,"Cultist mode "+mode+" wing item "+wingItem+" native cast "+phase+" side "+side+" clears a platform pilot ("+
                        impacts+" hits, first "+first+") "+String.Join(" | ",details)+
                        (impacts==0?"":" STEPS "+String.Join(" | ",steps)+" OPENING "+String.Join(" | ",opening)));
                }
            }
            finally
            {
                Main.npc=oldNpcs;
                Main.projectile=oldShots;
                Main.player[Main.myPlayer]=oldPlayer;
                Main.rand=oldRandom;
                Main.ActiveWorldFileData=oldWorld;
                Main.combatText=oldText;
                Main.gore=oldGore;
                Main.gamePaused=oldPaused;
                Runtime.MoonLordAssistEnabled=oldMoon;
                Runtime.CultistAssistEnabled=oldCultist;
                tickField.SetValue(null,oldTick);
            }
        }

        private static void CheckCultistAmbientDodge(Action<bool,string> check)
        {
            var oldNpcs=Main.npc;
            var oldShots=Main.projectile;
            var original=Main.LocalPlayer;
            bool paused=Main.gamePaused;
            try
            {
                foreach(int side in new[]{-1,1})
                foreach(int kind in new[]{0,1,2,3})
                {
                    Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                    Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                    var wings=new Item();wings.SetDefaults(ItemID.WingsSolar);
                    var player=new Player { active=true,whoAmI=Main.myPlayer,maxRunSpeed=6f,accRunSpeed=6f,
                        runAcceleration=0.35f,runSlowdown=0.3f,gravity=0.4f,maxFallSpeed=10f,
                        releaseJump=true,wingsLogic=wings.wingSlot };
                    player.wingTime=player.wingTimeMax=player.GetWingStats(wings.wingSlot).FlyTime;
                    player.Bottom=new Vector2(1050,ArenaHeight(65));
                    Main.player[Main.myPlayer]=player;
                    var boss=new NPC { active=true,life=1000,lifeMax=1000,whoAmI=1,type=NPCID.CultistBoss,
                        Center=player.Center+new Vector2(450f,-200f) };
                    Main.npc[1]=boss;
                    NPC enemy=null;
                    Projectile shot=null;
                    if(kind<2)
                    {
                        enemy=new NPC();enemy.SetDefaults(kind==0?NPCID.SwampThing:NPCID.DeadlySphere);
                        enemy.whoAmI=2;enemy.active=true;enemy.target=player.whoAmI;
                        enemy.Center=player.Center+new Vector2(side*210f,kind==0?0f:-40f);
                        enemy.velocity=new Vector2(-side*(kind==0?3f:5f),0f);
                        enemy.ai[0]=1f;
                        Main.npc[2]=enemy;
                    }
                    else
                    {
                        shot=Main.projectile[0];shot.SetDefaults(kind==2?83:501);
                        shot.active=true;shot.hostile=true;shot.damage=60;shot.timeLeft=300;
                        shot.Center=player.Center+new Vector2(side*240f,kind==2?0f:-65f);
                        shot.velocity=new Vector2(-side*(kind==2?5f:8f),kind==2?0f:0.5f);
                    }
                    var planner=new MoonLordMovement();
                    var arena=new MoonLordArena(player);
                    var previous=default(MoonLordMovement.Move);
                    int hits=0;
                    for(int tick=0;tick<60;tick++)
                    {
                        bool floor=MoonLordMovement.IsGrounded(player);
                        var stats=player.GetWingStats(player.wingsLogic);
                        player.accRunSpeed=floor?6f:Math.Max(6f,stats.AccRunSpeedOverride);
                        player.runAcceleration=floor?0.35f:0.35f*stats.AccRunAccelerationMult;
                        planner.ObserveCultist(player,boss);
                        previous=planner.Plan(player,boss,player.Center,previous,arena,1);
                        StepNativeCultistPilot(player,previous);
                        Main.gamePaused=true;
                        if(enemy!=null && enemy.active)
                        {
                            if(kind==1)enemy.AI();
                            else enemy.velocity.Y=Math.Min(10f,enemy.velocity.Y+0.3f);
                            enemy.position+=enemy.noTileCollide?enemy.velocity:
                                Collision.TileCollision(enemy.position,enemy.velocity,enemy.width,enemy.height,false);
                            if(enemy.Hitbox.Intersects(player.Hitbox)){hits++;enemy.active=false;}
                        }
                        if(shot!=null && shot.active)
                        {
                            for(int sub=0;sub<=shot.extraUpdates;sub++)
                            {
                                shot.AI();shot.position+=shot.velocity;
                                if(shot.Colliding(shot.Hitbox,player.Hitbox)){hits++;shot.active=false;break;}
                            }
                        }
                    }
                    check(hits==0,"Cultist dodges eclipse "+(kind<2?"NPC "+enemy.type:"projectile "+shot.type)+
                        " from side "+side+" while the boss is idle");
                }
            }
            finally
            {
                Main.npc=oldNpcs;Main.projectile=oldShots;
                Main.player[Main.myPlayer]=original;Main.gamePaused=paused;
            }
        }

        private static void StepPilot(Player player, MoonLordMovement.Move move)
        {
            bool grounded = MoonLordMovement.IsGrounded(player);
            player.velocity.X = MoonLordMovement.ForecastHorizontal(player.velocity.X,move.Direction,grounded,
                player.wingsLogic > 0,player.dashDelay >= 0,player.maxRunSpeed,
                Math.Max(player.accRunSpeed,player.maxRunSpeed),player.runAcceleration,player.runSlowdown);
            bool jump = move.Jump && (!grounded || player.releaseJump);
            if (grounded && player.releaseJump)
            {
                player.wingTime = player.wingTimeMax;
                if (jump) player.jump = Player.jumpHeight;
            }
            if (jump && player.jump > 0)
            {
                player.velocity.Y = -Player.jumpSpeed;
                player.jump--;
            }
            else if (jump && player.wingTime > 0f && player.velocity.Y != 0f) player.WingMovement();
            else
            {
                player.jump = 0;
                player.velocity.Y = Math.Min(player.maxFallSpeed,player.velocity.Y + player.gravity);
            }
            player.releaseJump = !jump;
            Vector2 allowed = Collision.TileCollision(player.position,player.velocity,player.width,player.height,move.Drop && grounded);
            if (player.velocity.Y < 0f && allowed.Y != player.velocity.Y) player.jump = 0;
            player.position += allowed;
            player.velocity = allowed;
        }

        private static void CheckDetachedRayCrossfire(NPC core,NPC head,NPC eye,Action<bool,string> check)
        {
            var wings = new Item();
            wings.SetDefaults(ItemID.WingsSolar);
            var player = new Player { maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.38f,
                runSlowdown=0.3f,maxFallSpeed=10f,gravity=0.4f,releaseJump=true,wingsLogic=wings.wingSlot };
            var wingStats = player.GetWingStats(wings.wingSlot);
            player.wingTime = player.wingTimeMax = wingStats.FlyTime;
            player.Bottom = new Vector2(1075,ArenaHeight(65));
            var arena = new MoonLordArena(player);
            var planner = new MoonLordMovement();
            var move = default(MoonLordMovement.Move);
            head.ai[0] = head.ai[1] = 0f;
            eye.active = true;
            eye.ai[0] = 4f;
            eye.Center = player.Center + new Vector2(350f,-215f);
            eye.velocity = new Vector2(-6f,-2f);
            var ray = Main.projectile[0];
            ray.SetDefaults(ProjectileID.PhantasmalDeathray);
            ray.ai[1] = eye.whoAmI;
            ray.localAI[1] = 2400f;
            ray.active = false;
            var bolt = Main.projectile[26];
            bolt.SetDefaults(ProjectileID.PhantasmalBolt);
            bolt.active = false;
            int lastPlan = -49, rayHits = 0, boltHits = 0;
            var crossing = new List<string>();
            try
            {
                for (int tick = -46; tick < 179; tick++)
                {
                    bool onPlatform=MoonLordMovement.IsGrounded(player);
                    player.accRunSpeed=onPlatform?player.maxRunSpeed:Math.Max(player.maxRunSpeed,wingStats.AccRunSpeedOverride);
                    player.runAcceleration=onPlatform?0.38f:0.38f*wingStats.AccRunAccelerationMult;
                    eye.ai[1] = StartOfRay(false)+180+tick-1;
                    int elapsed = tick-lastPlan;
                    if (elapsed>=3 || MoonLordMovement.HasImminentBarrage(player))
                    {
                        planner.Observe(player,core);
                        move = planner.Plan(player,core,player.Center,move,arena,elapsed);
                        lastPlan=tick;
                    }
                    Vector2 previous=player.Center;
                    var step=planner.FollowRoute(move,tick-lastPlan);
                    StepPilot(player,step);
                    eye.velocity *= tick<0 ? 0.95f : 0.93f;
                    if (tick<0 && eye.velocity.LengthSquared()<1f) eye.velocity=Vector2.Zero;
                    if (tick==0)
                    {
                        Vector2 relative = player.Center-eye.Center;
                        int sign=relative.X<0f ? 1 : -1;
                        ray.ai[0]=sign*MathHelper.TwoPi/540f;
                        ray.velocity=Vector2.Transform(Vector2.Normalize(relative),Matrix.CreateRotationZ(-sign*MathHelper.Pi/3f));
                        ray.active=true;
                    }
                    eye.Center+=eye.velocity;
                    if (ray.active)
                    {
                        ray.velocity=Vector2.Transform(ray.velocity,Matrix.CreateRotationZ(ray.ai[0]));
                        eye.localAI[0]=(float)Math.Atan2(ray.velocity.Y,ray.velocity.X);
                        eye.localAI[1]=Math.Min(1f,eye.localAI[1]+0.05f);
                        ray.Center=eye.Center+Utils.Vector2FromElipse(ray.velocity,new Vector2(30f)*eye.localAI[1]);
                        ray.localAI[0]=tick+1;
                        ray.scale=Math.Min(0.4f,(float)Math.Sin((tick+1)*MathHelper.Pi/180f)*4f);
                        if (ray.Colliding(ray.Hitbox,player.Hitbox)) rayHits++;
                    }
                    if (tick==36)
                    {
                        bolt.Center=player.Center+new Vector2(-290f,3f);
                        bolt.velocity=new Vector2(8f,0f);
                        bolt.active=true;
                    }
                    if (bolt.active)
                    {
                        Vector2 start=bolt.Center;
                        bolt.Center+=bolt.velocity*(bolt.extraUpdates+1);
                        if (MoonLordMovement.SweptHit(start-previous,bolt.Center-player.Center,(bolt.Size+player.Size)*0.5f))
                            boltHits++;
                        if(tick<55)crossing.Add(string.Format("{0} y={1:0.0} gap={2:0.0},{3:0.0} dir={4} jump={5} drop={6} rays={7:0.0}",
                            tick,player.Center.Y,bolt.Center.X-player.Center.X,bolt.Center.Y-player.Center.Y,
                            step.Direction,step.Jump,step.Drop,planner.LastProjectedSevereHits));
                    }
                }
                check(rayHits==0 && boltHits==0,"Solar wings avoid a narrow True Eye sweep and a simultaneous fast bolt on a multi-level arena ("
                    +rayHits+" ray frames, "+boltHits+" bolt impacts) "+(boltHits==0?"":String.Join(" | ",crossing)));
            }
            finally { ray.active=bolt.active=eye.active=false; }
        }

        private static void CheckSolarEruptionAndVisibleAim(Player player, NPC core, Action<bool,string> check)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var uiMatrix = typeof(Main).GetField("_uiScaleMatrix",flags);
            var previousMatrix = uiMatrix.GetValue(null);
            var previousZoom = Main.GameViewMatrix.Zoom;
            try
            {
                var standing = player.position;
                player.controlLeft = player.controlRight = player.controlJump = player.controlUseItem = false;
                player.maxRunSpeed = 4f;
                player.accRunSpeed = 6f;
                player.runAcceleration = 0.24f;
                player.inventory[0].SetDefaults(ItemID.SolarEruption);
                player.lastVisualizedSelectedItem = player.HeldItem.Clone();
                player.itemAnimation = player.itemTime = 0;
                core.position = new Vector2(1450,610);
                Runtime.BeforeMoonLordMovement(player);
                check(player.controlRight && !player.controlJump,
                    "Solar Eruption closes the gap on foot when the lane is open and the target is outside chain range");
                Runtime.BeforeItemCheck(player);
                check(!player.controlUseItem,"Solar Eruption saves attacks until a weak point is within chain range");

                for (int y = 36; y < 42; y++)
                {
                    Main.tile[58,y].type = TileID.Stone;
                    Main.tile[58,y].active(true);
                }
                core.position = new Vector2(1090,610);
                player.position = standing;
                player.controlRight = true;
                // Replan when the held weapon and target geometry change in a live tick.
                typeof(Runtime).GetField("moonPlanTick",flags).SetValue(null,Int32.MinValue / 2);
                Runtime.BeforeMoonLordMovement(player);
                Vector2 aim;
                check(Runtime.TryMoonLordAim(player,out aim) && aim == core.Center &&
                    !Collision.CanHitLine(player.MountedCenter,1,1,core.Center,1,1),
                    "Solar Eruption locks onto a vulnerable part through a wall");
                uiMatrix.SetValue(null,Matrix.CreateScale(1.25f));
                Main.GameViewMatrix.Zoom = new Vector2(1.5f);
                Vector2 expected = Vector2.Transform(aim - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
                Vector2 rendered = Runtime.MoonLordCursorPosition(aim) * 1.25f;
                check(Vector2.DistanceSquared(expected,rendered) < 0.01f && Main.mouseX == 217 && Main.mouseY == 170,
                    "visible boss aim aligns with the world target at non-default game zoom and UI scale");
                RuntimeHelpers.PrepareMethod(typeof(Main).GetMethod("DrawInterface_36_Cursor",flags).MethodHandle);
                player.ItemCheck();
                check(Main.projectile.Any(projectile => projectile.active && projectile.owner == player.whoAmI &&
                    projectile.type == ProjectileID.SolarWhipSword && !projectile.tileCollide && projectile.velocity.X > 0),
                    "the real held Solar Eruption fires its native chain towards the boss through a wall");

                check(Main.mouseX == 217 && Main.mouseY == 170,"Solar Eruption restores the underlying mouse input after the swing");
            }
            finally
            {
                for (int y = 36; y < 42; y++) Main.tile[58,y].active(false);
                uiMatrix.SetValue(null,previousMatrix);
                Main.GameViewMatrix.Zoom = previousZoom;
            }
        }
    }
}
