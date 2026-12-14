using System;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class MoonLordTests
    {
        private static void CheckCombatGeometry(Action<bool,string> check,int oldTick)
        {
            var tiles=Main.tile;var playerBefore=Main.LocalPlayer;var npcs=Main.npc;var shots=Main.projectile;
            bool solid=Main.tileSolid[TileID.WoodBlock],platform=Main.tileSolid[TileID.Platforms],top=Main.tileSolidTop[TileID.Platforms];
            bool oldMoon=Runtime.MoonLordAssistEnabled,oldCultist=Runtime.CultistAssistEnabled,oldPillar=Runtime.PillarAssistEnabled,paused=Main.gamePaused;
            int sun=NPC.ShieldStrengthTowerSolar, vortex=NPC.ShieldStrengthTowerVortex;
            int nebulaShield=NPC.ShieldStrengthTowerNebula, stardust=NPC.ShieldStrengthTowerStardust;
            var tickField=typeof(Runtime).GetField("ticks",BindingFlags.NonPublic|BindingFlags.Static);
            try
            {
                Main.tileSolid[TileID.WoodBlock]=true;Main.tileSolid[TileID.Platforms]=Main.tileSolidTop[TileID.Platforms]=true;
                Main.tile=new Tile[240,240];
                for(int x=0;x<240;x++)for(int y=0;y<240;y++)Main.tile[x,y]=new Tile();
                Main.npc=Enumerable.Range(0,Main.maxNPCs+1).Select(i=>new NPC()).ToArray();
                Main.projectile=Enumerable.Range(0,1000).Select(i=>new Projectile { whoAmI=i }).ToArray();
                var p=new Player { active=true,whoAmI=Main.myPlayer,chest=-1,releaseJump=true,gravity=0.4f,
                    maxFallSpeed=10f,maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.12f,runSlowdown=0.2f,statLife=500,statLifeMax2=500 };
                typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                p.inventory[0].SetDefaults(ItemID.TerraBlade);p.Center=new Vector2(1000,1200);Main.player[Main.myPlayer]=p;
                var enemy=new NPC();enemy.SetDefaults(423);enemy.active=true;enemy.whoAmI=20;enemy.Center=new Vector2(1000,1560);Main.npc[20]=enemy;
                for(int x=52;x<=74;x++)for(int y=82;y<=92;y++)
                { Main.tile[x,y].wall=WallID.Wood;if(y==82 || y==92){Main.tile[x,y].type=TileID.WoodBlock;Main.tile[x,y].active(true);} }
                Vector2 aim;
                check(!PillarRules.TryAim(p,enemy,out aim),"house roof and floor reject Terra Blade targeting below the house");
                check(!CultistTerraBlade.TryEnemyAim(p,enemy,null,out aim),"Cultist add targeting rejects the same two solid house layers");
                var boss=new NPC();boss.SetDefaults(NPCID.CultistBoss);boss.active=true;boss.whoAmI=30;boss.Center=enemy.Center;boss.ai[0]=3f;
                check(!CultistTerraBlade.TryAim(p,boss,out aim),"Cultist boss targeting rejects the same two solid house layers");
                Runtime.MoonLordAssistEnabled=Runtime.CultistAssistEnabled=false;Runtime.PillarAssistEnabled=true;
                NPC.ShieldStrengthTowerSolar=NPC.ShieldStrengthTowerVortex=NPC.ShieldStrengthTowerNebula=NPC.ShieldStrengthTowerStardust=50;
                int n=0;
                foreach(int kind in new[]{517,422,507,493})
                {
                    var pillar=new NPC();pillar.SetDefaults(kind);pillar.active=true;pillar.whoAmI=1;pillar.Center=new Vector2(1300,1200);pillar.dontTakeDamage=true;Main.npc[1]=pillar;
                    tickField.SetValue(null,oldTick+100+(n++));Main.gamePaused=false;
                    p.controlLeft=true;p.controlRight=p.controlUseItem=p.controlUseTile=false;p.itemAnimation=p.itemTime=0;
                    Runtime.BeforeMoonLordMovement(p);
                    check(Runtime.ChoosePillarTarget(p,pillar)==null,"pillar "+kind+" skips enemies below the solid house");
                    Runtime.BeforeItemCheck(p);
                    check(!p.controlUseItem,"native item-check gate does not swing Terra Blade through the house at pillar "+kind);
                    Runtime.AfterItemCheck(p);
                }
                var nebula=Main.npc[1];
                var visible=new NPC();visible.SetDefaults(423);visible.active=true;visible.whoAmI=21;visible.Center=new Vector2(1240,1200);Main.npc[21]=visible;
                check(Runtime.ChoosePillarTarget(p,nebula)==visible,"a visible enemy replaces an unreachable enemy below the house");
                p.controlUseItem=false;p.itemAnimation=p.itemTime=0;
                Runtime.BeforeItemCheck(p);check(p.controlUseItem,"native pillar item-check starts attacking the replacement visible enemy");Runtime.AfterItemCheck(p);
                visible.active=false;
                Runtime.PillarAssistEnabled=false;Runtime.CultistAssistEnabled=true;Main.npc[1].active=enemy.active=false;Main.npc[30]=boss;
                tickField.SetValue(null,oldTick+150);Main.gamePaused=false;Runtime.BeforeMoonLordMovement(p);
                Runtime.BeforeItemCheck(p);check(!p.controlUseItem,"native Cultist item-check gate does not swing through the house");Runtime.AfterItemCheck(p);
                Runtime.CultistAssistEnabled=false;Runtime.PillarAssistEnabled=true;Main.npc[30].active=false;Main.npc[1].active=enemy.active=true;
                p.inventory[0].SetDefaults(ItemID.SolarEruption);
                check(PillarRules.TryAim(p,enemy,out aim),"Solar Eruption preserves native through-house targeting within reach");
                p.inventory[0].SetDefaults(ItemID.TerraBlade);
                for(int x=52;x<=74;x++)for(int y=82;y<=92;y++)Main.tile[x,y].active(false);
                check(PillarRules.TryAim(p,enemy,out aim),"background house walls alone do not block Terra Blade shots");
                for(int x=52;x<=74;x++){Main.tile[x,82].active(true);Main.tile[x,82].type=TileID.Platforms;Main.tile[x,82].frameY=18;}
                check(PillarRules.TryAim(p,enemy,out aim),"wooden platforms preserve native Terra Blade projectile passage");
                for(int x=52;x<=74;x++){Main.tile[x,82].type=TileID.WoodBlock;Main.tile[x,92].active(true);}
                var core=new NPC { active=true,type=NPCID.MoonLordCore,whoAmI=30,life=30000,lifeMax=30000,width=100,height=100,dontTakeDamage=true,Center=enemy.Center };
                var head=new NPC { active=true,type=NPCID.MoonLordHead,whoAmI=31,life=10000,lifeMax=10000,width=60,height=60,Center=enemy.Center };
                head.ai[3]=30;Main.npc[30]=core;Main.npc[31]=head;Main.npc[1].active=enemy.active=false;
                Runtime.PillarAssistEnabled=false;Runtime.MoonLordAssistEnabled=true;
                p.inventory[0].SetDefaults(ItemID.Megashark);p.controlUseItem=false;p.itemAnimation=p.itemTime=0;
                tickField.SetValue(null,oldTick+200);Main.gamePaused=false;Runtime.BeforeMoonLordMovement(p);
                check(!Runtime.TryMoonLordAim(p,out aim),"Moon Lord ranged aim rejects the solid house too");
                Runtime.BeforeItemCheck(p);check(!p.controlUseItem,"native Moon Lord item-check gate does not fire through the house");Runtime.AfterItemCheck(p);
                p.inventory[0].SetDefaults(ItemID.SolarEruption);
                check(Runtime.TryMoonLordAim(p,out aim),"Moon Lord Solar Eruption retains native through-house targeting");
                // A walkable strip beneath an overhang has a genuine firing opening
                // at its side. Prefer that stand without taking off or entering a pit.
                core.active=head.active=false;Main.npc[1].active=true;enemy.active=true;
                for(int x=0;x<240;x++)for(int y=0;y<240;y++)Main.tile[x,y].active(false);
                for(int x=0;x<240;x++)for(int y=100;y<240;y++){Main.tile[x,y].active(true);Main.tile[x,y].type=TileID.WoodBlock;}
                for(int x=69;x<=73;x++)for(int y=90;y<=95;y++){Main.tile[x,y].active(true);Main.tile[x,y].type=TileID.WoodBlock;}
                p.inventory[0].SetDefaults(ItemID.TerraBlade);p.Bottom=new Vector2(1000,1600);p.velocity=Vector2.Zero;enemy.Center=new Vector2(1240,1490);
                var lane=new CultistTerrain(p);Vector2 stand;
                check(!PillarRules.TryAim(p,enemy,out aim),"overhang enemy is blocked at the current standing position");
                bool found=CombatGeometry.TryGroundFiringPosition(p,Main.npc[1],lane,out stand);
                check(found && stand.X>p.Center.X && Math.Abs(stand.Y-p.Center.Y)<1f &&
                    CultistTerraBlade.CanHitEnemyFrom(p,enemy,stand+p.MountedCenter-p.Center),"blocked enemy selects a supported clear firing stand along the ground");
                for(int x=65;x<=66;x++)for(int y=100;y<=105;y++)Main.tile[x,y].active(false);
                check(!CombatGeometry.TryGroundFiringPosition(p,Main.npc[1],lane,out stand),"firing-position search rejects a shortcut across an unsupported pit");
            }
            finally
            {
                NPC.ShieldStrengthTowerSolar=sun;NPC.ShieldStrengthTowerVortex=vortex;
                NPC.ShieldStrengthTowerNebula=nebulaShield;NPC.ShieldStrengthTowerStardust=stardust;
                Main.tile=tiles;Main.player[Main.myPlayer]=playerBefore;Main.npc=npcs;Main.projectile=shots;
                Main.tileSolid[TileID.WoodBlock]=solid;Main.tileSolid[TileID.Platforms]=platform;Main.tileSolidTop[TileID.Platforms]=top;
                Runtime.MoonLordAssistEnabled=oldMoon;Runtime.CultistAssistEnabled=oldCultist;Runtime.PillarAssistEnabled=oldPillar;Main.gamePaused=paused;tickField.SetValue(null,oldTick);
            }
        }
    }
}
