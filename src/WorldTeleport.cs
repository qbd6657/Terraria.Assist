using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameInput;
using Terraria.Graphics.Capture;
using Terraria.DataStructures;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool WorldTeleportEnabled=true;
        public static bool ExtendedRightClickReachEnabled = true;
        private const int ExtendedRightClickReach = 12;
        private static bool lastWorldRightDown,worldRightClaimed;
        private static string worldTeleportNotice;
        private static int worldTeleportNoticeUntil;
        private static bool WorldTeleportContext()
        {
            return Playable() && !Main.mapFullscreen && !Main.LocalPlayer.ghost && !Main.LocalPlayer.CCed && !Main.LocalPlayer.noItems
                && !AreaWallToolActive && !Main.playerInventory && !Main.ingameOptionsWindow && !panelOpen && !Main.inFancyUI
                && !TextInput() && !PlayerInput.WritingText && Main.CurrentInputTextTakerOverride==null && !Main.blockInput
                && Main.LocalPlayer.talkNPC<0 && Main.LocalPlayer.chest==-1;
        }
        public static Vector2 WorldTeleportFoot(Vector2 cursor)
        {return Vector2.Transform(cursor,Matrix.Invert(Main.GameViewMatrix.TransformationMatrix))+Main.screenPosition;}

        private static bool UseExtendedRightClickReach(Player player)
        {
            return ExtendedRightClickReachEnabled && Main.netMode == 0 && player.whoAmI == Main.myPlayer;
        }

        private static TileReachCheckSettings RightClickReach(Player player, TileReachCheckSettings settings)
        {
            if (!UseExtendedRightClickReach(player)) return settings;
            int x, y;
            settings.GetRanges(out x, out y);
            settings.OverrideXReach = System.Math.Max(x, ExtendedRightClickReach);
            settings.OverrideYReach = System.Math.Max(y, ExtendedRightClickReach);
            return settings;
        }

        public static bool IsInRightClickTileRange(Player player, int x, int y, TileReachCheckSettings settings, int tileBoost)
        {
            if (UseExtendedRightClickReach(player) && IsStorageTile(x, y))
                settings = RightClickReach(player, settings);
            return player.IsInTileInteractionRange(x, y, settings, tileBoost);
        }

        public static Rectangle GetRightClickWorldRegion(ref TileReachCheckSettings settings, Player player, int tileBoost)
        {
            return RightClickReach(player, settings).GetWorldRegion(player, tileBoost);
        }

        private static bool IsStorageTile(int x, int y)
        {
            if (Main.tile == null || x < 0 || y < 0 || x >= Main.tile.GetLength(0) || y >= Main.tile.GetLength(1))
                return false;
            Tile tile = Main.tile[x,y];
            return tile != null && tile.active() && TileID.Sets.IsAContainer[tile.type];
        }

        public static bool UseSmartTileInteraction(bool genuine, Player player)
        {
            if (!genuine || !UseExtendedRightClickReach(player)) return genuine;
            int x = Player.tileTargetX, y = Player.tileTargetY;
            // The Smart Interact scanner still uses vanilla reach. A directly targeted
            // chest in the expanded band must be handled even if the scanner found something nearby.
            var original = TileReachCheckSettings.Simple;
            return !IsStorageTile(x, y) || player.IsInTileInteractionRange(x, y, original) ||
                !IsInRightClickTileRange(player, x, y, original, 0);
        }

        public static bool TryWorldTeleport(Vector2 cursor,out string reason)
        {
            reason="无法传送：请先开启游戏内右键传送";if(!WorldTeleportEnabled)return false;
            reason="无法传送：当前无法使用右键传送";if(!WorldTeleportContext())return false;
            return TryMapTeleportCore(WorldTeleportFoot(cursor),Vector2.Zero,16,2,out reason);
        }
        private static bool WorldTeleportInputAllowed(Vector2 cursor)
        {
            if(Main.netMode==2 || Main.LocalPlayer.mouseInterface || Main.LocalPlayer.lastMouseInterface)return false;
            if(Main.instance!=null && !Main.instance.IsActive)return false;
            if(CaptureManager.Instance!=null && CaptureManager.Instance.Active)return false;
            if(cursor.X<0 || cursor.Y<0 || cursor.X>=PlayerInput.RealScreenWidth || cursor.Y>=PlayerInput.RealScreenHeight)return false;
            return !(minimapGeometryValid && unchecked(ticks-minimapDrawTick)<=1 && MapTeleportContext(true) && minimapUiBounds.Contains((int)cursor.X,(int)cursor.Y));
        }
        public static bool WorldTeleportHasInteractionTarget(Vector2 cursor)
        {
            Player player=Main.LocalPlayer;if(player==null)return false;
            Vector2 point=WorldTeleportFoot(cursor);
            if(float.IsNaN(point.X) || float.IsNaN(point.Y) || float.IsInfinity(point.X) || float.IsInfinity(point.Y))return false;
            Rectangle pointer=new Rectangle((int)point.X-1,(int)point.Y-1,3,3);
            var rightClickReach=RightClickReach(player,TileReachCheckSettings.Simple);
            Rectangle reach=rightClickReach.GetWorldRegion(player);
            int cursorTileX=(int)System.Math.Floor(point.X/16),cursorTileY=(int)System.Math.Floor(point.Y/16);
            bool cursorInReach=player.IsInTileInteractionRange(cursorTileX,cursorTileY,TileReachCheckSettings.Simple);
            // A previous hover alone must not block teleporting to a distant cursor.
            bool smart=cursorInReach && Main.SmartInteractShowingGenuine;
            // NPC hover state is normally set during drawing, after this input hook.
            // Check current sprite geometry too, so a fast move-and-click still belongs to the NPC.
            if(Main.npc!=null)for(int i=0;i<System.Math.Min(Main.maxNPCs,Main.npc.Length);i++)
            {
                NPC npc=Main.npc[i];if(npc==null || !npc.active || npc.life<=0)continue;
                bool bound=npc.type>=0 && npc.type<NPCID.Sets.BoundTownNPCs.Length && NPCID.Sets.BoundTownNPCs[npc.type];
                if(!npc.townNPC && !bound && npc.type!=NPCID.SkeletonMerchant)continue;
                if(!reach.Intersects(npc.Hitbox))continue;
                if(UseExtendedRightClickReach(player) && (player.stinky || player.ownedProjectileCounts[651]>0 ||
                    npc.CurrentlyShimmerTransparent())) continue;
                Rectangle hitbox=npc.frame.Width>0 && npc.frame.Height>0
                    ?new Rectangle((int)(npc.Bottom.X+npc.netOffset.X)-npc.frame.Width/2,(int)(npc.Bottom.Y+npc.netOffset.Y)-npc.frame.Height,npc.frame.Width,npc.frame.Height)
                    :npc.Hitbox;
                if(pointer.Intersects(hitbox) || smart && Main.SmartInteractNPC==i)return true;
            }
            if (UseExtendedRightClickReach(player) && IsStorageTile(cursorTileX,cursorTileY) &&
                player.IsInTileInteractionRange(cursorTileX,cursorTileY,rightClickReach)) return true;
            if(Main.tile!=null)
            {
                if(smart && Main.SmartInteractNPC<0 && Main.SmartInteractProj<0
                    && HasWorldTileInteraction(player,Main.SmartInteractX,Main.SmartInteractY))return true;
                int lx=(int)System.Math.Floor((point.X-1)/16),hx=(int)System.Math.Floor((point.X+1)/16);
                int ly=(int)System.Math.Floor((point.Y-1)/16),hy=(int)System.Math.Floor((point.Y+1)/16);
                for(int x=lx;x<=hx;x++)
                    for(int y=ly;y<=hy;y++)
                        if(HasWorldTileInteraction(player,x,y))return true;
            }
            // Reuse the engine's short nearby-interactable list rather than scanning all projectiles.
            var projectiles=player.GetListOfProjectilesToInteractWithHack();
            if(Main.projectile!=null)foreach(int index in projectiles)
            {
                if(index<0 || index>=Main.projectile.Length)continue;Projectile projectile=Main.projectile[index];
                if(projectile!=null && projectile.active && (pointer.Intersects(projectile.Hitbox) || smart && Main.SmartInteractProj==index)
                    && player.IsProjectileInteractableAndInInteractionRange(projectile,player.Center))return true;
            }
            return cursorInReach && HeldItemUsesWorldRightClick(player);
        }
        private static bool HasWorldTileInteraction(Player player,int x,int y)
        {
            if(x<0 || y<0 || x>=Main.tile.GetLength(0) || y>=Main.tile.GetLength(1)
                || !player.IsInTileInteractionRange(x,y,TileReachCheckSettings.Simple))return false;
            Tile tile=Main.tile[x,y];if(tile==null || !tile.active())return false;
            int type=tile.type;
            return type<TileID.Sets.HasOutlines.Length && (TileID.Sets.HasOutlines[type] || TileID.Sets.InteractableByNPCs[type]
                || TileID.Sets.IsAContainer[type] || TileID.Sets.Torches[type] || TileID.Sets.Campfires[type] || Main.tileSign[type]
                || !TileID.Sets.DoesNotOpenCraftingMenuOnInteract[type] && (Recipe.TileUsedInRecipes[type] || TileID.Sets.CountsAsWaterForCrafting[type])
                || type==TileID.ElderCrystalStand || type==TileID.GemLocks || type==TileID.WeaponsRack
                || type==TileID.MinecartTrack && player.gravDir==1f);
        }
        private static bool HeldItemUsesWorldRightClick(Player player)
        {
            float panFactor;bool needsRight;
            player.GetPanControlValues(out panFactor,out needsRight);
            if(needsRight && panFactor>0f)return true;
            Item item=player.HeldItem;
            if(item==null || item.IsAir || player.selectedItem==58)return false;

            // Mirror Terraria's ItemCheck_ManageRightClickFeatures without running its side effects.
            switch(item.type)
            {
                case ItemID.RubblemakerSmall:
                case ItemID.RubblemakerMedium:
                case ItemID.RubblemakerLarge:
                case ItemID.EncumberingStone:
                case ItemID.UncumberingStone:
                case ItemID.ClosedVoidBag:
                case ItemID.VoidLens:
                case ItemID.OldStyleParkourBook:
                case ItemID.OldStyleParkourBookInactive:
                case ItemID.DontHurtComboBook:
                case ItemID.DontHurtComboBookInactive:
                case ItemID.DontHurtCrittersBook:
                case ItemID.DontHurtCrittersBookInactive:
                case ItemID.DontHurtNatureBook:
                case ItemID.DontHurtNatureBookInactive:
                case ItemID.Shellphone:
                case ItemID.ShellphoneSpawn:
                case ItemID.ShellphoneOcean:
                case ItemID.ShellphoneHell:
                case ItemID.ShellphoneDummy:
                case ItemID.AmmoCycler4:
                case ItemID.AmmoCyclerFullInv:
                case ItemID.AmmoCyclerRandom:
                case ItemID.AmmoCyclerNoCycle:
                case ItemID.Flairon:
                case ItemID.FlaironFlail:
                    return player.itemTime==0 && player.itemAnimation==0;
                case ItemID.PortalGun:
                case ItemID.MonkStaffT3:
                case ItemID.DrumStick:
                case ItemID.PalworldDigtoise:
                case ItemID.PalworldTrustyDigtoise:
                    return true;
                case ItemID.BookStaff:
                    return player.itemAnimation==0;
                case ItemID.DD2SquireDemonSword:
                case ItemID.BouncingShield:
                    return player.hasRaisableShield && !player.mount.Active;
            }
            if(item.shoot>0 && (ProjectileID.Sets.TurretFeature[item.shoot] || ProjectileID.Sets.MinionTargetingFeature[item.shoot]
                || ItemID.Sets.IsAKite[item.type] && (item.holdStyle==1 || ItemID.Sets.PlaceTileOnAltUse[item.type])))return true;
            if(item.makeNPC>0 && player.itemAnimation==0 && ItemID.Sets.PlaceTileOnAltUse[item.type])return true;
            return false;
        }
        private static void ConsumeWorldTeleportRight()
        {
            Main.mouseRight=false;Main.mouseRightRelease=false;
            if(PlayerInput.Triggers.Current!=null)PlayerInput.Triggers.Current.MouseRight=false;
            if(PlayerInput.Triggers.JustPressed!=null)PlayerInput.Triggers.JustPressed.MouseRight=false;
            if(Main.LocalPlayer!=null){Main.LocalPlayer.controlUseTile=false;Main.LocalPlayer.altFunctionUse=0;Main.LocalPlayer.mouseInterface=true;}
        }
        public static bool UpdateWorldTeleportInput(Vector2 cursor,bool down)
        {
            bool edge=down && !lastWorldRightDown;lastWorldRightDown=down;
            if(!down || !WorldTeleportEnabled || !WorldTeleportContext() || PlayerInput.Triggers.JustPressed.Inventory)
            {worldRightClaimed=false;return false;}
            if(worldRightClaimed){ConsumeWorldTeleportRight();return true;}
            if(!edge || !WorldTeleportInputAllowed(cursor))return false;
            if(WorldTeleportHasInteractionTarget(cursor))return false;
            worldRightClaimed=true;ConsumeWorldTeleportRight();TakeMapTeleportClick();
            string reason;if(!TryWorldTeleport(cursor,out reason) && reason!=null)WorldTeleportNotice(reason,mapTeleportPending?10000:2600);
            return true;
        }
        private static void GuardWorldTeleportItemInput(Player player)
        {
            if(!worldRightClaimed || player.whoAmI!=Main.myPlayer || !WorldTeleportEnabled || !WorldTeleportContext())return;
            player.controlUseTile=false;player.altFunctionUse=0;
            if(PlayerInput.Triggers.Current==null || !PlayerInput.Triggers.Current.MouseLeft)player.controlUseItem=false;
        }
        private static void WorldTeleportNotice(string text,int milliseconds)
        {worldTeleportNotice=text;worldTeleportNoticeUntil=unchecked(System.Environment.TickCount+milliseconds);}
        public static void DrawWorldTeleportNotice()
        {
            if(worldTeleportNotice==null || unchecked(worldTeleportNoticeUntil-System.Environment.TickCount)<=0 || Main.gameMenu || Main.mapFullscreen || Main.ingameOptionsWindow || panelOpen || Main.playerInventory || AreaWallToolActive)return;
            float ui=Main.UIScale;int width=System.Math.Min(560,(int)(PlayerInput.RealScreenWidth/ui)-32);
            Rectangle box=new Rectangle(((int)(PlayerInput.RealScreenWidth/ui)-width)/2,(int)(PlayerInput.RealScreenHeight/ui)-108,width,48);
            SpriteBatch sb=Main.spriteBatch;CleanUi.BeginFrame();sb.End();
            sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,null,Main.UIScaleMatrix);
            try{CleanUi.Card(sb,box,new Color(255,244,238,245));CleanUi.Text(sb,worldTeleportNotice,new Rectangle(box.X+12,box.Y+8,box.Width-24,32),18,new Color(158,52,43),true);}
            finally{sb.End();sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,Main.SamplerStateForCursor,DepthStencilState.None,RasterizerState.CullCounterClockwise,null,Main.UIScaleMatrix);}
        }
    }
}
