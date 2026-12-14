using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Items;
using Terraria.Graphics;
using Terraria.ID;

namespace TerrariaAssist
{
    public static class LostGirlProtectionTests
    {
        public static string[] Run()
        {
            var results = new List<string>();
            Action<bool,string> check = (ok,name) => {
                if (!ok) throw new Exception("FAIL " + name);
                results.Add("PASS " + name);
            };
            var oldNpcs = Main.npc;
            var oldView = Main.GameViewMatrix;
            Vector2 oldScreen = Main.screenPosition;
            int oldX = Main.mouseX, oldY = Main.mouseY, oldMode = Main.netMode;
            bool oldEnabled = Runtime.ProtectLostGirlFromSummonsEnabled;
            bool oldServer = Main.dedServ, oldMarkers = Runtime.NymphMarkersEnabled;
            string oldConfig = Runtime.ConfigOverride;
            var oldPlayer = Main.player[Main.myPlayer];
            var player = new Player { whoAmI = Main.myPlayer, active = true, position = new Vector2(320,320) };
            var girl = new NPC { whoAmI = 0, type = NPCID.LostGirl, active = true, chaseable = true,
                life = 250, lifeMax = 250, width = 18, height = 40, position = new Vector2(400,350) };
            var other = new NPC { whoAmI = 1, type = NPCID.BlueSlime, active = true, chaseable = true,
                life = 100, lifeMax = 100, width = 24, height = 18, position = new Vector2(520,350), realLife = -1 };
            try
            {
                Main.netMode = 0;
                Main.dedServ = true;
                Main.player[Main.myPlayer] = player;
                Main.npc = new NPC[oldNpcs.Length];
                for (int i = 0; i < Main.npc.Length; i++) Main.npc[i] = new NPC();
                Main.npc[0] = girl;
                Main.npc[1] = other;
                Main.screenPosition = Vector2.Zero;
                Main.GameViewMatrix = new SpriteViewMatrix(null);
                Main.GameViewMatrix.SetViewportOverride(new Viewport(0,0,800,600));
                Main.mouseX = (int)girl.Center.X;
                Main.mouseY = (int)girl.Center.Y;
                Runtime.ProtectLostGirlFromSummonsEnabled = true;

                foreach (int type in new[] { ProjectileID.DeadlySphere, ProjectileID.ImpFireball,
                    ProjectileID.DD2FlameBurstTowerT1, ProjectileID.DD2FlameBurstTowerT1Shot,
                    ProjectileID.BlandWhip, ProjectileID.CoolWhipProj, ProjectileID.ConstellationStar,
                    ProjectileID.StardustGuardianExplosion })
                {
                    Projectile attack = CreateAttack(type,player.whoAmI);
                    check(!girl.CanBeChasedBy(attack) && !player.CanNPCBeHitByPlayerOrPlayerProjectile(girl,attack)
                        && other.CanBeChasedBy(attack) && player.CanNPCBeHitByPlayerOrPlayerProjectile(other,attack),
                        "Lost Girl is skipped by native summon chase and hit gates for projectile " + type);
                }
                Projectile minion = CreateAttack(ProjectileID.DeadlySphere,player.whoAmI);
                Projectile arrow = CreateAttack(ProjectileID.WoodenArrowFriendly,player.whoAmI);
                Projectile solar = CreateAttack(ProjectileID.SolarWhipSword,player.whoAmI);
                Projectile magic = CreateAttack(ProjectileID.ArcSurge,player.whoAmI);
                check(girl.CanBeChasedBy(arrow) && player.CanNPCBeHitByPlayerOrPlayerProjectile(girl,arrow) &&
                    player.CanNPCBeHitByPlayerOrPlayerProjectile(girl,solar) &&
                    player.CanNPCBeHitByPlayerOrPlayerProjectile(girl,magic) &&
                    player.CanNPCBeHitByPlayerOrPlayerProjectile(girl),
                    "Lost Girl protection preserves ordinary arrows, magic, the Solar Eruption and direct attacks");

                player.MinionNPCTargetAim(true);
                check(player.MinionAttackTargetNPC == other.whoAmI,
                    "native summon staff targeting skips the Lost Girl even at the cursor");
                player.MinionAttackTargetNPC = girl.whoAmI;
                player.UpdateMinionTarget();
                check(player.MinionAttackTargetNPC == -1,"native minion target update clears an existing Lost Girl mark");

                var damage = typeof(Projectile).GetMethod("Damage_PVE",BindingFlags.Instance | BindingFlags.NonPublic);
                minion.damage = 70;
                minion.Center = girl.Center;
                damage.Invoke(minion,new object[] { minion.Hitbox, 1f });
                check(girl.life == 250 && girl.immune[player.whoAmI] == 0,
                    "native projectile damage loop skips the Lost Girl even during direct summon contact");
                var lightningDamage = new TagDamageChanges();
                WhipTagEffect_ElectricEel.CreateLightningBlast(player,other,ref lightningDamage);
                check(girl.life == 250 && lightningDamage.AddedFlatDamage == 50,
                    "native Electric Eel chain lightning skips the Lost Girl next to its actual victim");

                girl.type = NPCID.Nymph;
                player.MinionNPCTargetAim(true);
                check(girl.CanBeChasedBy(minion) && player.CanNPCBeHitByPlayerOrPlayerProjectile(girl,minion) &&
                    player.MinionAttackTargetNPC == girl.whoAmI,
                    "the same slot can be targeted and hit normally after the Lost Girl becomes a Nymph");
                girl.type = NPCID.LostGirl;
                Main.netMode = 1;
                Projectile remote = CreateAttack(ProjectileID.DeadlySphere,(player.whoAmI + 1) % 255);
                check(!girl.CanBeChasedBy(minion) && girl.CanBeChasedBy(remote) &&
                    player.CanNPCBeHitByPlayerOrPlayerProjectile(girl,remote),
                    "Lost Girl protection filters the local owner's projectiles only");
                Main.netMode = 2;
                check(girl.CanBeChasedBy(minion) && player.CanNPCBeHitByPlayerOrPlayerProjectile(girl,minion),
                    "Lost Girl protection leaves a dedicated server's game rules alone");
                Main.netMode = 0;

                Runtime.ConfigOverride = AssistTests.FixturePath("self-test-lost-girl.ini");
                File.WriteAllText(Runtime.ConfigOverride,"NymphMarkers=1");
                Runtime.Load();
                check(Runtime.ProtectLostGirlFromSummonsEnabled,"an old settings file keeps Lost Girl protection enabled by default");
                Runtime.ProtectLostGirlFromSummonsEnabled = false;
                Runtime.Save();
                Runtime.ProtectLostGirlFromSummonsEnabled = true;
                Runtime.Load();
                check(!Runtime.ProtectLostGirlFromSummonsEnabled && girl.CanBeChasedBy(minion) &&
                    player.CanNPCBeHitByPlayerOrPlayerProjectile(girl,minion),
                    "turning Lost Girl protection off restores native summon targeting and damage and persists");
            }
            finally
            {
                Main.npc = oldNpcs;
                Main.GameViewMatrix = oldView;
                Main.screenPosition = oldScreen;
                Main.mouseX = oldX;
                Main.mouseY = oldY;
                Main.netMode = oldMode;
                Main.dedServ = oldServer;
                Main.player[Main.myPlayer] = oldPlayer;
                Runtime.ProtectLostGirlFromSummonsEnabled = oldEnabled;
                Runtime.NymphMarkersEnabled = oldMarkers;
                Runtime.ConfigOverride = oldConfig;
            }
            return results.ToArray();
        }

        private static Projectile CreateAttack(int type, int owner)
        {
            var projectile = new Projectile();
            projectile.SetDefaults(type);
            projectile.owner = owner;
            projectile.active = true;
            return projectile;
        }
    }
}
