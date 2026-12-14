using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.Localization;

namespace TerrariaAssist
{
    public static class WorldTeleportTests
    {
        public static string[] Run()
        {
            var results=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("FAIL "+name);results.Add("PASS "+name);};
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
            var oldPlayer=Main.LocalPlayer;var oldTiles=Main.tile;var oldMatrix=Main.GameViewMatrix;var oldScreen=Main.screenPosition;var oldSections=Main.sectionManager;var oldNpcs=Main.npc;
            int oldX=Main.maxTilesX,oldY=Main.maxTilesY,oldMode=Main.netMode,oldStyle=Main.mapStyle;bool oldWorld=Runtime.WorldTeleportEnabled,oldMap=Runtime.MapTeleportEnabled,oldInventory=Main.playerInventory;
            bool oldSolid=Main.tileSolid[TileID.Stone],oldWriting=PlayerInput.WritingText,oldServer=Main.dedServ,oldNpcHover=Main.HoveringOverAnNPC,oldSmartHover=Main.SmartInteractShowingGenuine,oldOtherHover=Main.HasInteractableObjectThatIsNotATile;float oldMapScale=Main.MapScale;string oldConfig=Runtime.ConfigOverride;
            int oldSmartNpc=Main.SmartInteractNPC,oldSmartProj=Main.SmartInteractProj,oldSmartX=Main.SmartInteractX,oldSmartY=Main.SmartInteractY;
            bool oldInventoryPressed;
            bool hadInventoryTrigger=PlayerInput.Triggers.JustPressed.KeyStatus.TryGetValue("Inventory",out oldInventoryPressed);
            var width=typeof(PlayerInput).GetField("_originalScreenWidth",flags);var height=typeof(PlayerInput).GetField("_originalScreenHeight",flags);object oldWidth=width.GetValue(null),oldHeight=height.GetValue(null);
            var ui=typeof(Main).GetField("_uiScaleMatrix",flags);object oldUi=ui.GetValue(null);var panel=typeof(Runtime).GetField("panelOpen",flags);object oldPanel=panel.GetValue(null);
            bool oldExtendedReach = Runtime.ExtendedRightClickReachEnabled;
            var p=new Player(){whoAmI=Main.myPlayer,active=true,position=new Vector2(240,240)};Main.player[Main.myPlayer]=p;
            try
            {
                Main.dedServ=true; // CaptureManager skips graphics-device construction in this headless fixture.
                Main.gameMenu=false;Main.mapFullscreen=false;Main.netMode=0;Main.mapStyle=0;Main.playerInventory=false;Main.ingameOptionsWindow=false;Main.inFancyUI=Main.blockInput=false;PlayerInput.WritingText=false;
                Main.drawingPlayerChat=Main.editSign=Main.editChest=false;panel.SetValue(null,false);p.chest=-1;typeof(Player).GetProperty("talkNPC").SetValue(p,-1,null);
                Main.HoveringOverAnNPC=Main.SmartInteractShowingGenuine=Main.HasInteractableObjectThatIsNotATile=false;
                Main.SmartInteractNPC=Main.SmartInteractProj=Main.SmartInteractX=Main.SmartInteractY=-1;
                PlayerInput.Triggers.JustPressed.Inventory=false;
                Main.npc=new NPC[Main.maxNPCs+1];for(int i=0;i<Main.npc.Length;i++)Main.npc[i]=new NPC();
                Main.GameViewMatrix=new SpriteViewMatrix(null);Main.GameViewMatrix.SetViewportOverride(new Viewport(0,0,800,600));Main.screenPosition=new Vector2(160,320);
                width.SetValue(null,800);height.SetValue(null,600);ui.SetValue(null,Matrix.Identity);Main.MapScale=1;
                Main.maxTilesX=Main.maxTilesY=96;Main.tile=new Tile[96,96];for(int x=0;x<96;x++)for(int y=0;y<96;y++)Main.tile[x,y]=new Tile();Main.tileSolid[TileID.Stone]=true;
                Runtime.WorldTeleportEnabled=true;Runtime.MapTeleportEnabled=false;Runtime.CancelAreaWallTool();Runtime.CancelMapTeleportRequest();
                Runtime.ExtendedRightClickReachEnabled=false;
                p.inventory[0].SetDefaults(ItemID.TerraBlade);Vector2 foot=new Vector2(35*16,36*16),cursor;string reason;
                foreach(float zoom in new[]{0.5f,1f,2f})foreach(SpriteEffects effect in new[]{SpriteEffects.None,SpriteEffects.FlipVertically})
                {
                    Main.GameViewMatrix.Zoom=new Vector2(zoom);Main.GameViewMatrix.Effects=effect;
                    cursor=Vector2.Transform(foot-Main.screenPosition,Main.GameViewMatrix.TransformationMatrix);
                    check(Vector2.DistanceSquared(Runtime.WorldTeleportFoot(cursor),foot)<0.001f,"world cursor matches rendered position at zoom "+zoom+" with effect "+effect);
                }
                Main.GameViewMatrix.Zoom=Vector2.One;Main.GameViewMatrix.Effects=SpriteEffects.None;cursor=foot-Main.screenPosition;
                p.velocity=new Vector2(6,20);p.fallStart=p.fallStart2=1;
                bool teleported=Runtime.TryWorldTeleport(cursor,out reason);
                check(teleported && Vector2.DistanceSquared(p.position,foot-new Vector2(p.width/2,p.height))<0.001f && p.velocity==Vector2.Zero && p.fallStart==(int)(p.position.Y/16),"actual world teleport uses foot anchoring, native teleport and safe fall reset with map teleport switched off (ok="+teleported+", reason="+reason+", position="+p.position+")");
                Vector2 nearPosition=p.position,farCursor=cursor+new Vector2(16*12,16*6),farFoot=farCursor+Main.screenPosition;
                foreach(int type in new[]{ItemID.None,ItemID.CopperPickaxe,ItemID.CopperAxe,ItemID.WoodenHammer,ItemID.WoodFishingPole,ItemID.StoneBlock,ItemID.MusketBall,ItemID.LesserHealingPotion})
                {
                    Runtime.UpdateWorldTeleportInput(cursor,false);
                    p.mouseInterface=p.lastMouseInterface=false;p.position=nearPosition;p.inventory[0].SetDefaults(type);
                    bool claimed=Runtime.UpdateWorldTeleportInput(farCursor,true);
                    check(claimed && Vector2.DistanceSquared(p.Bottom,farFoot)<0.001f,"right-click teleports with item type "+type+
                        " (claimed="+claimed+", bottom="+p.Bottom+", expected="+farFoot+", notice="+typeof(Runtime).GetField("worldTeleportNotice",flags).GetValue(null)+")");
                }
                p.position=nearPosition;p.inventory[0].SetDefaults(ItemID.TerraBlade);
                Vector2 before=p.position;p.gravDir=-1;teleported=Runtime.TryWorldTeleport(cursor,out reason);check(teleported && Math.Abs(p.position.Y-foot.Y)<0.01f,"world teleport also anchors the correct side under reversed gravity");p.gravDir=1;p.position=before;
                Runtime.UpdateWorldTeleportInput(cursor,false);p.mouseInterface=p.lastMouseInterface=false;Main.mouseRight=true;p.altFunctionUse=2;p.controlUseTile=true;
                PlayerInput.Triggers.Current.MouseRight=true;PlayerInput.Triggers.JustPressed.MouseRight=true;
                check(Runtime.UpdateWorldTeleportInput(cursor,true) && !Main.mouseRight && !p.controlUseTile && p.altFunctionUse==0 && !PlayerInput.Triggers.JustPressed.MouseRight,"a world right-click teleports and claims native interaction/alternate-fire triggers");
                before=p.position;Runtime.UpdateWorldTeleportInput(cursor+new Vector2(100,0),true);check(p.position==before,"holding right-click never teleports repeatedly or leaks weapon alternate use");Runtime.UpdateWorldTeleportInput(cursor,false);
                Main.tile[34,33].type=TileID.Stone;Main.tile[34,33].active(true);p.mouseInterface=p.lastMouseInterface=false;
                check(Runtime.UpdateWorldTeleportInput(cursor,true) && p.position==before && ((string)typeof(Runtime).GetField("worldTeleportNotice",flags).GetValue(null)).Contains("实心"),"solid world target is rejected with a visible failure notice and no position change");
                p.ItemCheck_ManageRightClickFeatures();check(p.altFunctionUse==0 && !p.controlUseTile,"native weapon alternate-click handling remains suppressed even when teleport is rejected");
                Runtime.UpdateWorldTeleportInput(cursor,false);Main.tile[34,33].active(false);
                Action<Action,Action,string> blocked=(setup,restore,name)=>
                {
                    Runtime.UpdateWorldTeleportInput(cursor,false);p.mouseInterface=p.lastMouseInterface=false;setup();Main.mouseRight=Main.mouseRightRelease=true;p.controlUseTile=true;
                    PlayerInput.Triggers.Current.MouseRight=PlayerInput.Triggers.JustPressed.MouseRight=true;Vector2 at=p.position;
                    check(!Runtime.UpdateWorldTeleportInput(cursor,true) && p.position==at && Main.mouseRight && Main.mouseRightRelease && p.controlUseTile && PlayerInput.Triggers.Current.MouseRight && PlayerInput.Triggers.JustPressed.MouseRight,name);restore();
                };
                var guide=new NPC(){active=true,life=100,type=NPCID.Guide,townNPC=true,width=20,height=40,position=new Vector2(570,580),frame=new Rectangle(0,0,64,88)};
                blocked(()=>Main.npc[0]=guide,()=>Main.npc[0]=new NPC(),"fresh NPC sprite hit yields to dialogue even before vanilla hover state updates");
                guide.position=new Vector2(600,550);guide.frame=Rectangle.Empty;
                blocked(()=>{Main.npc[0]=guide;Main.SmartInteractShowingGenuine=true;Main.SmartInteractNPC=0;},
                    ()=>{Main.npc[0]=new NPC();Main.SmartInteractShowingGenuine=false;Main.SmartInteractNPC=-1;},
                    "reachable Smart Interact NPC keeps native right-click priority");
                guide.position=new Vector2(570,580);guide.frame=new Rectangle(0,0,64,88);
                guide.townNPC=false;guide.type=NPCID.BoundGoblin;
                blocked(()=>Main.npc[0]=guide,()=>Main.npc[0]=new NPC(),"fresh bound NPC sprite hit yields to rescue dialogue");
                foreach(ushort type in new[]{TileID.Containers,TileID.Containers2,TileID.Dressers,TileID.ClosedDoor,TileID.OpenDoor,TileID.Signs,TileID.Switches,TileID.TeleportationPylon,TileID.Torches,TileID.MinecartTrack})
                {
                    blocked(()=>{Main.tile[35,36].type=type;Main.tile[35,36].active(true);},()=>Main.tile[35,36].active(false),"fresh interactable tile "+type+" keeps native right-click before hover state updates");
                }
                var savedProjectile=Main.projectile[0];var piggy=new Projectile(){active=true,type=525,width=30,height=30,position=new Vector2(550,560)};
                try{blocked(()=>{Main.projectile[0]=piggy;p.GetListOfProjectilesToInteractWithHack().Add(0);},()=>p.GetListOfProjectilesToInteractWithHack().Clear(),"nearby interactable piggy-bank projectile keeps native right-click priority");}
                finally{Main.projectile[0]=savedProjectile;p.GetListOfProjectilesToInteractWithHack().Clear();}
                Runtime.UpdateWorldTeleportInput(cursor,false);p.mouseInterface=p.lastMouseInterface=false;
                Main.HoveringOverAnNPC=Main.SmartInteractShowingGenuine=Main.HasInteractableObjectThatIsNotATile=true;
                Main.npc[0]=guide;Main.SmartInteractNPC=0;
                Main.tile[47,42].type=TileID.Containers;Main.tile[47,42].active(true);
                check(!Runtime.WorldTeleportHasInteractionTarget(farCursor) && Runtime.UpdateWorldTeleportInput(farCursor,true) && Vector2.DistanceSquared(p.Bottom,farFoot)<0.001f,
                    "distant chest and prior hover or smart target do not block right-click teleport");
                Main.tile[47,42].active(false);Main.npc[0]=new NPC();Main.SmartInteractNPC=-1;
                Main.HoveringOverAnNPC=Main.SmartInteractShowingGenuine=Main.HasInteractableObjectThatIsNotATile=false;p.position=nearPosition;

                blocked(()=>p.inventory[0].SetDefaults(ItemID.PortalGun),()=>{},"Portal Gun retains its alternate fire within interaction reach");
                p.releaseUseItem=true;p.controlUseItem=false;p.ItemCheck_ManageRightClickFeatures();
                check(p.altFunctionUse==1 && p.controlUseItem,"nearby right-click reaches the native alternate-fire handler");
                p.altFunctionUse=0;p.controlUseItem=false;
                blocked(()=>p.inventory[0].SetDefaults(ItemID.Shellphone),()=>{},"Shellphone retains mode switching within interaction reach");
                foreach(int type in new[]{ItemID.PortalGun,ItemID.Shellphone,ItemID.ImpStaff})
                {
                    Runtime.UpdateWorldTeleportInput(cursor,false);p.mouseInterface=p.lastMouseInterface=false;
                    p.position=nearPosition;p.inventory[0].SetDefaults(type);
                    check(Runtime.UpdateWorldTeleportInput(farCursor,true) && Vector2.DistanceSquared(p.Bottom,farFoot)<0.001f && !p.controlUseTile,
                        "built-in right-click item still teleports beyond interaction reach: "+type);
                }
                p.position=nearPosition;p.inventory[0].SetDefaults(ItemID.TerraBlade);
                Runtime.UpdateWorldTeleportInput(cursor,false);p.mouseInterface=p.lastMouseInterface=false;
                check(Runtime.UpdateWorldTeleportInput(cursor,true),"empty-world right-click still teleports after interaction-priority checks");
                Main.playerInventory=true;Main.mouseRight=Main.mouseRightRelease=true;p.controlUseTile=true;
                check(!Runtime.UpdateWorldTeleportInput(cursor,true) && Main.mouseRight && Main.mouseRightRelease && p.controlUseTile,
                    "opening inventory during a held teleport releases control to native input");
                Main.playerInventory=false;Runtime.UpdateWorldTeleportInput(cursor,false);
                blocked(()=>Main.playerInventory=true,()=>Main.playerInventory=false,"inventory right-clicks never become world teleports");
                blocked(()=>PlayerInput.Triggers.JustPressed.Inventory=true,()=>PlayerInput.Triggers.JustPressed.Inventory=false,"opening inventory and right-clicking on the same frame preserves native input");
                blocked(()=>Main.drawingPlayerChat=true,()=>Main.drawingPlayerChat=false,"chat blocks weapon teleport without consuming its input");
                blocked(()=>Main.ingameOptionsWindow=true,()=>Main.ingameOptionsWindow=false,"settings block weapon teleport");
                blocked(()=>p.mouseInterface=true,()=>p.mouseInterface=false,"hovered UI blocks world teleport");
                blocked(()=>Main.mapFullscreen=true,()=>Main.mapFullscreen=false,"fullscreen map keeps its own teleport input");
                blocked(()=>Runtime.WorldTeleportEnabled=false,()=>Runtime.WorldTeleportEnabled=true,"turning off weapon teleport restores native right-click handling");
                Runtime.UpdateWorldTeleportInput(cursor,false);p.mouseInterface=p.lastMouseInterface=false;Runtime.BeginAreaWallTool(false);
                check(!Runtime.UpdateWorldTeleportInput(cursor,true) && Runtime.AreaWallToolActive,"rectangular wall selection keeps right-click priority over weapon teleport");Runtime.CancelAreaWallTool();
                Main.mapStyle=1;Main.mapEnabled=true;Runtime.RecordMinimapGeometry(Vector2.Zero,Vector2.Zero,new Rectangle(250,100,200,200),1);
                Runtime.UpdateWorldTeleportInput(cursor,false);p.mouseInterface=p.lastMouseInterface=false;
                check(!Runtime.UpdateWorldTeleportInput(new Vector2(300,150),true),"minimap content is excluded from world teleport even with map teleport disabled");
                Runtime.UpdateWorldTeleportInput(cursor,false);p.mouseInterface=p.lastMouseInterface=false;
                check(!Runtime.UpdateWorldTeleportInput(new Vector2(300,320),true),"minimap border and lower controls are excluded from world teleport");Main.mapStyle=0;
                Runtime.UpdateWorldTeleportInput(cursor,false);p.mouseInterface=p.lastMouseInterface=false;p.inventory[0].SetDefaults(ItemID.CopperPickaxe);
                check(Runtime.UpdateWorldTeleportInput(cursor,true),"nearby empty space can be targeted while holding a pickaxe");p.inventory[0].SetDefaults(ItemID.TerraBlade);
                check(Runtime.UpdateWorldTeleportInput(farCursor,true) && p.position==nearPosition,"switching items while holding right-click does not teleport again");Runtime.UpdateWorldTeleportInput(cursor,false);
                bool terminating=Netplay.Connection.PendingTermination;Netplay.Connection.PendingTermination=true;if(NetMessage.buffer[256]==null)NetMessage.buffer[256]=new MessageBuffer();
                try
                {
                    Main.netMode=1;Main.sectionManager=new WorldSections(1,1);p.mouseInterface=p.lastMouseInterface=false;
                    check(!Runtime.TryWorldTeleport(cursor,out reason) && Runtime.MapTeleportPending,"unloaded world destination queues the existing native terrain request");
                    Runtime.UpdateMapTeleportRequest();check(Runtime.MapTeleportPending && !Main.mapFullscreen && Main.mapStyle==0,"world teleport remains queued without requiring either map view");
                    Main.sectionManager.SetSectionLoaded(0,0);Runtime.UpdateMapTeleportRequest();check(!Runtime.MapTeleportPending && Vector2.DistanceSquared(p.position,foot-new Vector2(p.width/2,p.height))<0.001f,"receiving actual terrain completes world teleport through native multiplayer sync");
                    Main.sectionManager=new WorldSections(1,1);Runtime.TryWorldTeleport(cursor,out reason);p.inventory[0].SetDefaults(ItemID.WoodFishingPole);Runtime.UpdateMapTeleportRequest();
                    check(Runtime.MapTeleportPending,"switching to a fishing rod leaves a queued world teleport active");
                    Main.playerInventory=true;Runtime.UpdateMapTeleportRequest();
                    check(!Runtime.MapTeleportPending,"opening inventory cancels a queued world teleport");Main.playerInventory=false;
                }
                finally{Netplay.Connection.PendingTermination=terminating;Main.netMode=0;Runtime.CancelMapTeleportRequest();}
                CheckExtendedRightClickReach(p,check);
                Runtime.ConfigOverride=AssistTests.FixturePath("self-test-world-teleport.ini");
                Runtime.WorldTeleportEnabled=false;Runtime.ExtendedRightClickReachEnabled=false;Runtime.Save();
                Runtime.WorldTeleportEnabled=true;Runtime.ExtendedRightClickReachEnabled=true;Runtime.Load();
                check(!Runtime.WorldTeleportEnabled,"world weapon teleport switch persists independently of map teleport");
                check(!Runtime.ExtendedRightClickReachEnabled,"expanded chest and NPC reach switch persists");
            }
            finally
            {
                Runtime.UpdateWorldTeleportInput(Vector2.Zero,false);Runtime.CancelMapTeleportRequest();Runtime.CancelAreaWallTool();Runtime.ConfigOverride=oldConfig;Runtime.WorldTeleportEnabled=oldWorld;Runtime.MapTeleportEnabled=oldMap;
                Runtime.ExtendedRightClickReachEnabled=oldExtendedReach;
                Main.player[Main.myPlayer]=oldPlayer;Main.tile=oldTiles;Main.GameViewMatrix=oldMatrix;Main.screenPosition=oldScreen;Main.sectionManager=oldSections;Main.maxTilesX=oldX;Main.maxTilesY=oldY;Main.netMode=oldMode;Main.mapStyle=oldStyle;Main.npc=oldNpcs;
                Main.playerInventory=oldInventory;Main.tileSolid[TileID.Stone]=oldSolid;PlayerInput.WritingText=oldWriting;Main.MapScale=oldMapScale;ui.SetValue(null,oldUi);width.SetValue(null,oldWidth);height.SetValue(null,oldHeight);panel.SetValue(null,oldPanel);
                Main.dedServ=oldServer;Main.mapFullscreen=Main.ingameOptionsWindow=Main.drawingPlayerChat=false;
                Main.HoveringOverAnNPC=oldNpcHover;Main.SmartInteractShowingGenuine=oldSmartHover;Main.HasInteractableObjectThatIsNotATile=oldOtherHover;
                Main.SmartInteractNPC=oldSmartNpc;Main.SmartInteractProj=oldSmartProj;Main.SmartInteractX=oldSmartX;Main.SmartInteractY=oldSmartY;
                if(hadInventoryTrigger)PlayerInput.Triggers.JustPressed.Inventory=oldInventoryPressed;
                else PlayerInput.Triggers.JustPressed.KeyStatus.Remove("Inventory");
            }
            return results.ToArray();
        }

        private static void CheckExtendedRightClickReach(Player player, Action<bool, string> check)
        {
            const BindingFlags methodFlags = BindingFlags.NonPublic | BindingFlags.Instance;
            var oldInstance = Main.instance;
            var oldChestNames = Lang.chestType;
            var inputProfile = typeof(PlayerInput).GetField("_currentProfile", BindingFlags.NonPublic | BindingFlags.Static);
            object oldInputProfile = inputProfile.GetValue(null);
            var oldKeys = PlayerInput.Triggers.Current.KeyStatus;
            var bestiary = typeof(Main).GetField("BestiaryUI");
            object oldBestiary = bestiary.GetValue(null);
            int oldRangeX = Player.tileRangeX, oldRangeY = Player.tileRangeY;
            int oldTileTargetX = Player.tileTargetX, oldTileTargetY = Player.tileTargetY;
            bool oldMouseText = Main.mouseText;
            var standing = new Vector2(32 * 16, 38 * 16);
            const int chestX = 45, chestY = 39;
            int chestIndex = -1;
            try
            {
                Runtime.ExtendedRightClickReachEnabled = true;
                Main.screenPosition = new Vector2(160,320);
                Main.instance = (Main)FormatterServices.GetUninitializedObject(typeof(Main));
                typeof(Game).GetField("isActive",methodFlags).SetValue(Main.instance,true);
                Main.instance.currentNPCShowingChatBubble = -1;
                if (ReferenceEquals(Main.InGameUI.CurrentState,oldBestiary))
                    bestiary.SetValue(null,FormatterServices.GetUninitializedObject(bestiary.FieldType));
                Player.tileRangeX = Player.DefaultTileRangeX;
                Player.tileRangeY = Player.DefaultTileRangeY;
                player.inventory[0].SetDefaults(ItemID.None);
                player.position = standing;
                player.mouseInterface = player.lastMouseInterface = false;
                player.chest = -1;
                Main.playerInventory = false;
                Main.mouseText = true;
                Lang.chestType = new[] { Language.GetText("GameUI.Chest") };
                if (oldInputProfile == null)
                {
                    var profile = new PlayerInputProfile("Self-test");
                    profile.Initialize(PresetProfiles.Redigit);
                    inputProfile.SetValue(null,profile);
                }
                PlayerInput.Triggers.Current.KeyStatus = new Dictionary<string,bool>();
                PlayerInput.Triggers.Current.SetupKeys();
                for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 2; dy++)
                {
                    Tile tile = Main.tile[chestX+dx,chestY+dy];
                    tile.type = TileID.Containers;
                    tile.frameX = (short)(dx * 18);
                    tile.frameY = (short)(dy * 18);
                    tile.active(true);
                }
                chestIndex = Chest.CreateChest(chestX,chestY);
                var chestCursor = new Vector2(chestX * 16 + 8, chestY * 16 + 8) - Main.screenPosition;
                Runtime.UpdateWorldTeleportInput(chestCursor,false);
                Main.mouseRight = Main.mouseRightRelease = true;
                player.controlUseTile = player.releaseUseTile = true;
                check(!Runtime.UpdateWorldTeleportInput(chestCursor,true) && Main.mouseRight && player.position == standing,
                    "the chest at the exact 12-tile horizontal edge keeps the native right-click");

                // A normal-range Smart Interact candidate must not hide the directly pointed-at chest.
                Main.SmartInteractShowingGenuine = true;
                Main.SmartInteractNPC = Main.SmartInteractProj = -1;
                Main.SmartInteractX = 35; Main.SmartInteractY = chestY;
                Player.tileTargetX = chestX; Player.tileTargetY = chestY;
                player.LookForTileInteractions();
                check(chestIndex >= 0 && player.chest == chestIndex && Main.playerInventory,
                    "actual native right-click opens the distant chest despite an unrelated Smart Interact candidate");
                Main.SmartInteractShowingGenuine = false;
                var keepChest = typeof(Player).GetMethod("HandleBeingInChestRange",methodFlags);
                keepChest.Invoke(player,null);
                check(player.chest == chestIndex,"native open-chest range check keeps the chest open at 12 tiles");
                player.position -= new Vector2(16,0);
                keepChest.Invoke(player,null);
                check(player.chest == -1,"native open-chest range check closes it after the character moves beyond 12 tiles");

                player.position = standing;
                Main.playerInventory = false;
                player.mouseInterface = player.lastMouseInterface = false;
                Runtime.UpdateWorldTeleportInput(chestCursor,false);
                check(Runtime.UpdateWorldTeleportInput(chestCursor + new Vector2(16,0),true),
                    "a chest tile beyond the 12-tile edge yields to world teleport");
                Runtime.UpdateWorldTeleportInput(chestCursor,false);
                player.position = standing;
                player.mouseInterface = player.lastMouseInterface = false;
                var native = TileReachCheckSettings.Simple;
                Rectangle npcReach = Runtime.GetRightClickWorldRegion(ref native,player,0);
                var guide = new NPC { active=true, townNPC=true, life=100, type=NPCID.Guide, width=14,
                    height=32, position=new Vector2(chestX * 16, 41 * 16) };
                Main.npc[0] = guide;
                var npcCursor = guide.Center - Main.screenPosition;
                check(npcReach.Intersects(guide.Hitbox) && !native.GetWorldRegion(player).Intersects(guide.Hitbox) &&
                    !Runtime.UpdateWorldTeleportInput(npcCursor,true),
                    "an NPC beyond the vanilla reach is eligible for dialogue and takes priority over teleport within 12 tiles");
                RuntimeHelpers.PrepareMethod(typeof(Main).GetMethod("HoverOverNPCs",methodFlags).MethodHandle);
                Main.npc[0] = new NPC();

                Main.tile[35,39].type = Main.tile[44,39].type = TileID.ClosedDoor;
                Main.tile[35,39].active(true); Main.tile[44,39].active(true);
                check(Runtime.WorldTeleportHasInteractionTarget(new Vector2(35 * 16 + 8,39 * 16 + 8) - Main.screenPosition) &&
                    !Runtime.WorldTeleportHasInteractionTarget(new Vector2(44 * 16 + 8,39 * 16 + 8) - Main.screenPosition),
                    "doors keep vanilla interaction priority and do not gain the extended range");
                Runtime.UpdateWorldTeleportInput(chestCursor,false);
                check(Runtime.UpdateWorldTeleportInput(new Vector2(44 * 16 + 8, 40 * 16 + 8) - Main.screenPosition,true),
                    "empty space beside a farther door still teleports");
                player.position = standing;
                var worldLimits = Runtime.GetRightClickWorldRegion(ref native,player,0);
                check(worldLimits.Top == (38-12) * 16 && worldLimits.Bottom == (40+12) * 16 + 15,
                    "extended right-click range includes 12 vertical tiles from the player's occupied tiles");
                Main.netMode = 1;
                check(!player.IsInInteractionRangeToMultiTileHitbox(chestX,chestY) &&
                    Runtime.GetRightClickWorldRegion(ref native,player,0) == native.GetWorldRegion(player),
                    "multiplayer keeps the original chest and NPC interaction reach");
                Main.netMode = 0;
                Runtime.ExtendedRightClickReachEnabled = false;
                check(!player.IsInInteractionRangeToMultiTileHitbox(chestX,chestY),
                    "switching the feature off restores the native open-chest range");
            }
            finally
            {
                Main.netMode = 0;
                if (chestIndex >= 0) Chest.DestroyChestDirect(chestX,chestY,chestIndex);
                Main.instance = oldInstance;
                Lang.chestType = oldChestNames;
                inputProfile.SetValue(null,oldInputProfile);
                PlayerInput.Triggers.Current.KeyStatus = oldKeys;
                bestiary.SetValue(null,oldBestiary);
                Main.mouseText = oldMouseText;
                Player.tileRangeX = oldRangeX; Player.tileRangeY = oldRangeY;
                Player.tileTargetX = oldTileTargetX; Player.tileTargetY = oldTileTargetY;
                Main.playerInventory = false;
                Main.SmartInteractShowingGenuine = false;
                Main.npc[0] = new NPC();
                Runtime.UpdateWorldTeleportInput(Vector2.Zero,false);
            }
        }
    }
}
