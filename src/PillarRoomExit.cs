using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    // Native door interactions are restricted to an unobstructed cleanup route.
    internal sealed class PillarRoomExit
    {
        private Vector2 exit;
        private int searchedAt;
        private bool active, searched;

        internal void Clear() { active=searched=false; }

        internal bool Goal(Player p,int tick,out Vector2 goal)
        {
            goal=p.Center;
            if(active && (Math.Abs(p.Center.X-exit.X)<14f ||
                Math.Abs(p.Center.Y-exit.Y)>100f))active=false;
            if(!active)
            {
                if(searched && unchecked(tick-searchedAt)<20)return false;
                searched=true;searchedAt=tick;
                if(!FindExit(p,out exit))return false;
                active=true;
            }
            int side=Math.Sign(exit.X-p.Center.X);
            int start=(int)(p.Center.X/16f),row=(int)((p.Bottom.Y-3f)/16f);
            for(int step=0;step<=3;step++)
            {
                int col=start+side*step;
                int top;
                if(!DoorTop(col,row,out top))continue;
                float distance=Math.Abs(col*16f+8f-p.Center.X);
                if(distance>48f)break;
                if(CanSwing(col,top,side))WorldGen.OpenDoor(col,row,side);
                else if(CanSwing(col,top,-side))WorldGen.OpenDoor(col,row,-side);
                break;
            }
            goal=exit;return true;
        }

        private static bool FindExit(Player p,out Vector2 result)
        {
            result=p.Center;
            if(!MoonLordMovement.IsGrounded(p))return false;
            int start=(int)(p.Center.X/16f),feet=(int)((p.Bottom.Y+1f)/16f);
            if(!HasRoof(start,(int)(p.position.Y/16f)))return false;
            float best=Single.PositiveInfinity;
            for(int side=-1;side<=1;side+=2)
            {
                bool passedDoor=false;
                for(int step=1;step<=38;step++)
                {
                    int col=start+side*step;
                    if(!WorldGen.InWorld(col,feet,10))break;
                    int top;
                    Tile tile=Main.tile[col,feet-1];
                    if(tile!=null && tile.nactive() && tile.type==TileID.ClosedDoor)
                    {
                        if(!DoorTop(col,feet-1,out top) ||
                            top*16f>p.position.Y+3f ||
                            !CanSwing(col,top,side) && !CanSwing(col,top,-side))break;
                        passedDoor=true;
                        continue;
                    }
                    if(tile!=null && tile.nactive() && tile.type==TileID.OpenDoor)passedDoor=true;
                    var column=new Vector2(col*16f+5f,p.position.Y);
                    if(Collision.SolidCollision(column,6,p.height))break;
                    if(passedDoor && !HasRoof(col,(int)(p.position.Y/16f)))
                    {
                        if(step<best)
                        {
                            best=step;
                            result=new Vector2(col*16f+8f+side*14f,p.Center.Y);
                        }
                        break;
                    }
                    if(!CombatGeometry.Supported(new Vector2(col*16f+8f,p.Bottom.Y)))break;
                }
            }
            return best<Single.PositiveInfinity;
        }

        private static bool HasRoof(int col,int from)
        {
            for(int row=from-1;row>=from-12;row--)
            {
                if(!WorldGen.InWorld(col,row,10))continue;
                Tile tile=Main.tile[col,row];
                if(tile!=null && tile.nactive() && Main.tileSolid[tile.type] && !Main.tileSolidTop[tile.type])return true;
            }
            return false;
        }

        private static bool DoorTop(int col,int row,out int top)
        {
            top=row;
            if(!WorldGen.InWorld(col,row,10))return false;
            Tile tile=Main.tile[col,row];
            if(tile==null || !tile.nactive() || tile.type!=TileID.ClosedDoor || WorldGen.IsLockedDoor(tile))return false;
            top=row-(tile.frameY%54)/18;
            for(int y=top;y<top+3;y++)
            {
                Tile part=Main.tile[col,y];
                if(part==null || !part.nactive() || part.type!=TileID.ClosedDoor)return false;
            }
            return true;
        }

        private static bool CanSwing(int col,int top,int side)
        {
            for(int row=top;row<top+3;row++)
            {
                Tile tile=Main.tile[col+side,row];
                if(tile!=null && tile.active())return false;
            }
            return true;
        }
    }
}
