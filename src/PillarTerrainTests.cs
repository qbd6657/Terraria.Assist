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
        private static Player StartTerrainFight(int kind, Vector2 feet, Vector2 pillarCenter, out NPC pillar)
        {
            Main.ActiveWorldFileData = new Terraria.IO.WorldFileData { GameMode = 0 };
            Main.npc = Enumerable.Range(0,Main.maxNPCs + 1).Select(i => new NPC()).ToArray();
            Main.projectile = Enumerable.Range(0,1000).Select(i => new Projectile { whoAmI = i }).ToArray();
            var player = new Player { active=true, whoAmI=Main.myPlayer, chest=-1, releaseJump=true,
                gravity=0.4f, maxFallSpeed=10f, maxRunSpeed=6f, accRunSpeed=6f,
                runAcceleration=0.12f, runSlowdown=0.2f, statLife=500, statLifeMax2=500 };
            typeof(Player).GetProperty("talkNPC").SetValue(player,-1,null);
            player.inventory[0].SetDefaults(ItemID.TerraBlade);
            var wings = new Item();
            wings.SetDefaults(ItemID.SteampunkWings);
            player.wingsLogic = wings.wingSlot;
            player.wingTime = player.wingTimeMax = player.GetWingStats(player.wingsLogic).FlyTime;
            player.Bottom = feet;
            Main.player[Main.myPlayer] = player;
            pillar = new NPC();
            pillar.SetDefaults(kind);
            pillar.whoAmI = 1;
            pillar.active = pillar.dontTakeDamage = true;
            pillar.Center = pillarCenter;
            Main.npc[1] = pillar;
            NPC.ShieldStrengthTowerVortex = NPC.ShieldStrengthTowerNebula = 50;
            return player;
        }

        private static void TickTerrainFight(Player player, FieldInfo ticks, ref int tick)
        {
            ticks.SetValue(null,++tick);
            Main.gamePaused = false;
            player.controlLeft = player.controlRight = player.controlJump = player.controlDown = player.controlUseItem = false;
            player.itemAnimation = player.itemTime = 0;
            var stats = player.GetWingStats(player.wingsLogic);
            bool grounded = MoonLordMovement.IsGrounded(player);
            player.accRunSpeed = grounded ? 6f : Math.Max(6f,stats.AccRunSpeedOverride);
            player.runAcceleration = 0.12f * (grounded ? 1f : stats.AccRunAccelerationMult);
            Runtime.BeforeMoonLordMovement(player);
        }

        private static void StepTerrainFight(Player player)
        {
            if (!player.wet)
            {
                StepNativeCultistPilot(player,new MoonLordMovement.Move
                    { Direction=player.controlLeft?-1:player.controlRight?1:0,Jump=player.controlJump,Drop=player.controlDown });
                return;
            }
            float oldJumpSpeed = Player.jumpSpeed;
            int oldJumpHeight = Player.jumpHeight;
            try
            {
                Player.jumpSpeed = 6.01f;
                Player.jumpHeight = 30;
                player.HorizontalMovement();
                player.JumpMovement();
                if (player.controlJump && player.wingTime > 0f && player.jump == 0 && player.velocity.Y != 0f)
                    player.WingMovement();
                else player.velocity.Y = Math.Min(5.01f,player.velocity.Y + 0.2f);
                player.WetCollision(false,false,0.5f);
                player.releaseJump = !player.controlJump;
            }
            finally { Player.jumpSpeed = oldJumpSpeed; Player.jumpHeight = oldJumpHeight; }
        }

        private static void CheckPillarTerrainBehavior(Action<bool,string> check, FieldInfo ticks, FieldInfo target, ref int tick)
        {
            Main.tile = new Tile[240,240];
            for (int x=0;x<240;x++)
            for (int y=0;y<240;y++)
            {
                var tile = new Tile();
                Main.tile[x,y] = tile;
                bool pool = x>=60 && x<=78;
                if (y >= (pool ? 109 : 100)) { tile.active(true); tile.type=TileID.WoodBlock; }
                else if (pool && y>=100) tile.liquid=255;
            }

            NPC pillar;
            Player player = StartTerrainFight(NPCID.LunarTowerVortex,new Vector2(72*16f+8f,109*16f),new Vector2(850,1480),out pillar);
            player.wet = true;
            player.controlLeft = true;
            ticks.SetValue(null,++tick);
            Runtime.BeforeMoonLordMovement(player);
            check(player.controlLeft && !player.controlJump,"Vortex water recovery yields to manual controls");
            int exit;
            for (exit=0;exit<240;exit++)
            {
                player.wet = Collision.WetCollision(player.position,player.width,player.height);
                if (!player.wet && !PillarTerrain.InLiquid(player,player.Center) && MoonLordMovement.IsGrounded(player)) break;
                TickTerrainFight(player,ticks,ref tick);
                StepTerrainFight(player);
            }
            check(exit<240 && (player.Center.X<960f || player.Center.X>1264f),
                "Vortex leaves the pool and lands on a dry bank using the native wet movement (frames "+exit+", position "+player.Center+")");

            player = StartTerrainFight(NPCID.LunarTowerVortex,new Vector2(905,1600),new Vector2(800,1480),out pillar);
            var near = new NPC(); near.SetDefaults(NPCID.VortexHornet); near.whoAmI=20; near.active=true;
            near.Center = player.Center - new Vector2(120f,0f); Main.npc[20]=near;
            var far = new NPC(); far.SetDefaults(NPCID.VortexRifleman); far.whoAmI=21; far.active=true;
            far.Center = new Vector2(1100f,1715f); Main.npc[21]=far;
            int wetFrames = 0, nearAttacks = 0;
            for (int i=0;i<95;i++)
            {
                player.wet=Collision.WetCollision(player.position,player.width,player.height);
                TickTerrainFight(player,ticks,ref tick);
                StepTerrainFight(player);
                Runtime.BeforeItemCheck(player);
                if (player.controlUseItem && target.GetValue(null)==near) nearAttacks++;
                Runtime.AfterItemCheck(player);
                if (PillarTerrain.InLiquid(player,player.Center)) wetFrames++;
            }
            check(wetFrames==0 && nearAttacks>0,"Vortex picks a reachable dry-bank enemy over chasing into a pool");

            // The right lip is over 40 tiles from the player. The old
            // straight, L-shaped and 18-tile side probes cannot find it.
            for (int x=0;x<240;x++)
            for (int y=0;y<240;y++)
            {
                Tile tile=Main.tile[x,y];
                tile.liquid=0;
                tile.active(y>=130 || x>=33 && x<=118 && y>=85 && y<=89);
                tile.type=TileID.WoodBlock;
            }
            foreach (bool cleanup in new[]{false,true})
            {
                player=StartTerrainFight(NPCID.LunarTowerNebula,new Vector2(1240,1360),new Vector2(1290,1250),out pillar);
                TickTerrainFight(player,ticks,ref tick);
                if (cleanup) { pillar.active=false; pillar.ai[2]=1f; NPC.ShieldStrengthTowerNebula=0; }
                int count=cleanup?1:3;
                for (int i=0;i<count;i++)
                {
                    var enemy=new NPC(); enemy.SetDefaults(NPCID.NebulaBeast);
                    enemy.whoAmI=20+i; enemy.active=true;
                    enemy.Center=new Vector2(1510+i*84,2080-enemy.height*0.5f);
                    Main.npc[enemy.whoAmI]=enemy;
                }
                int attack=-1;
                bool blade=false;
                var timeline=new System.Collections.Generic.List<string>();
                for (int i=0;i<690;i++)
                {
                    TickTerrainFight(player,ticks,ref tick);
                    StepTerrainFight(player);
                    Runtime.BeforeItemCheck(player);
                    var enemy=target.GetValue(null) as NPC;
                    if (player.controlUseItem && enemy!=null && enemy.active && player.Center.Y>1510)
                    {
                        if (attack<0) attack=i;
                        if (PillarRules.CloseStrike(player,enemy,player.MountedCenter)) blade=true;
                    }
                    if(i%20==0)timeline.Add(i+" "+player.Center+" "+player.velocity+" "+player.controlLeft+","+player.controlRight+","+player.controlJump);
                    Runtime.AfterItemCheck(player);
                    if (attack>=0 && (!cleanup || blade)) break;
                }
                System.IO.File.WriteAllLines(AssistTests.FixturePath("pillar-detour-"+cleanup+".txt"),timeline);
                check(attack>=0 && (!cleanup || blade),(cleanup?"cleanup rounds the long shelf and closes to blade range against the final defender":
                    "shield phase rounds the long shelf and attacks the lower pack")+
                    " (first attack "+attack+", melee "+blade+", position "+player.Center+")");
            }

            // Both lips are beyond the ordinary path search window. A defender directly
            // underneath cannot be approached by greedily reducing the straight-line gap.
            for(int x=0;x<240;x++)
            for(int y=0;y<240;y++)
            {
                Tile tile=Main.tile[x,y];
                tile.active(y>=119 || x>=50 && x<=178 && y>=90 && y<=94);
                tile.type=TileID.WoodBlock;
            }
            player=StartTerrainFight(NPCID.LunarTowerVortex,new Vector2(115*16f,90*16f),
                new Vector2(115*16f,88*16f),out pillar);
            var hidden=new NPC();hidden.SetDefaults(NPCID.VortexRifleman);hidden.whoAmI=20;hidden.active=true;
            hidden.Bottom=new Vector2(player.Center.X,119*16f);Main.npc[20]=hidden;
            Vector2 unused;
            bool initiallyBlocked=!PillarRules.TryAim(player,hidden,out unused);
            int shotFrame=-1,firstMove=-1;
            float maxTravel=0f;
            var shelfTrace=new System.Collections.Generic.List<string>();
            var pilot=(MoonLordMovement)typeof(Runtime).GetField("pillarMovement",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            for(int frame=0;frame<650;frame++)
            {
                TickTerrainFight(player,ticks,ref tick);
                if(firstMove<0 && (player.controlRight || player.controlLeft))firstMove=frame;
                StepTerrainFight(player);
                if(frame%10==0)shelfTrace.Add(frame+" "+player.Center+" "+player.velocity+" goal="+pilot.LastGoal+
                    " next="+pilot.PillarFollowingWaypoint+" active="+pilot.CombatApproachActive+" risk="+pilot.LastProjectedRisk);
                maxTravel=Math.Max(maxTravel,Math.Abs(player.Center.X-hidden.Center.X));
                Runtime.BeforeItemCheck(player);
                if(player.controlUseItem && target.GetValue(null)==hidden && player.Center.Y>95*16f)shotFrame=frame;
                Runtime.AfterItemCheck(player);
                if(shotFrame>=0)break;
            }
            System.IO.File.WriteAllLines(AssistTests.FixturePath("pillar-long-shelf.txt"),shelfTrace);
            check(initiallyBlocked && firstMove<50 && firstMove>=0 && maxTravel>960f && shotFrame>=0,
                "Vortex leaves its perch and rounds the outer lip to fire at an occluded defender (move "+firstMove+
                ", horizontal detour "+maxTravel.ToString("F0")+", attack "+shotFrame+")");
        }
    }
}
