using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    // A combat lane is a continuous floor with room for the player and an
    // escape above it. Platform tiles hidden inside a building are not lanes.
    internal sealed class CultistTerrain
    {
        private struct Lane { public float Left,Right,Feet,Clearance; }
        private readonly List<Lane> lanes=new List<Lane>();
        private Lane selected;
        internal bool HasLane { get; private set; }
        internal float Left { get { return selected.Left; } }
        internal float Right { get { return selected.Right; } }
        internal float Feet { get { return selected.Feet; } }

        internal CultistTerrain(Player player,CultistTerrain previous=null)
        {
            if(Main.tile==null)return;
            int x=(int)(player.Center.X/16f),y=(int)(player.Bottom.Y/16f);
            int first=Math.Max(10,x-96),last=Math.Min(Main.maxTilesX-11,x+96);
            for(int row=Math.Max(10,y-30);row<=Math.Min(Main.maxTilesY-11,y+24);row++)
            {
                int start=-1,clearance=12;
                for(int column=first;column<=last+1;column++)
                {
                    int room=0;
                    if(column<=last && Floor(column,row))
                        for(int above=1;above<=12 && !Solid(column,row-above);above++)room++;
                    if(room>=4)
                    {
                        if(start<0)start=column;
                        clearance=Math.Min(clearance,room);
                        continue;
                    }
                    if(start>=0 && column-start>=18)
                        lanes.Add(new Lane { Left=start*16f+player.width*0.5f+8f,
                            Right=column*16f-player.width*0.5f-8f,Feet=row*16f,Clearance=clearance*16f });
                    start=-1;clearance=12;
                }
            }
            float best=float.NegativeInfinity;
            foreach(Lane lane in lanes)
            {
                float rise=player.Bottom.Y-lane.Feet;
                if(rise>32f && !CombatMobility.CanRise(player,rise,Math.Max(0f,player.wingTime-CombatMobility.Reserve(player,0.2f)),player.velocity.Y))continue;
                float destinationX=MathHelper.Clamp(player.Center.X,lane.Left+72f,lane.Right-72f);
                Vector2 destination=new Vector2(destinationX,lane.Feet-player.height*0.5f);
                // Do not select a long platform across a dungeon wall or ceiling.
                if(!Collision.CanHitLine(player.position,player.width,player.height,
                    destination-player.Size*0.5f,player.width,player.height))continue;
                float distance=Math.Abs(destinationX-player.Center.X);
                float score=Math.Min(1500f,lane.Right-lane.Left)*0.22f+lane.Clearance*0.7f-
                    distance*0.35f-Math.Abs(rise)*0.32f;
                if(Math.Abs(rise)<48f && lane.Right-lane.Left>=480f)score+=64f;
                if(previous!=null && previous.HasLane && Math.Abs(lane.Feet-previous.Feet)<1f &&
                    Math.Min(lane.Right,previous.Right)-Math.Max(lane.Left,previous.Left)>160f)score+=42f;
                if(score<=best)continue;
                best=score;selected=lane;HasLane=true;
            }
        }

        private static bool Solid(int x,int y)
        {
            Tile tile=Main.tile[x,y];
            return tile!=null && tile.nactive() && Main.tileSolid[tile.type] && !Main.tileSolidTop[tile.type];
        }

        private static bool Floor(int x,int y)
        {
            Tile tile=Main.tile[x,y];
            return tile!=null && tile.nactive() && tile.slope()==0 && !tile.halfBrick() && tile.liquid==0 &&
                (TileID.Sets.Platforms[tile.type] || Main.tileSolid[tile.type] && !Main.tileSolidTop[tile.type]);
        }

        internal Vector2 Goal(Player player,ref int direction,bool strafe)
        {
            if(!HasLane)return player.Center;
            float speed=Math.Max(Math.Abs(player.velocity.X),Math.Max(player.maxRunSpeed,player.accRunSpeed));
            float braking=player.velocity.X*player.velocity.X/(2f*Math.Max(0.08f,player.runSlowdown));
            float margin=Math.Min((Right-Left)*0.3f,Math.Max(80f,braking+speed*18f+36f));
            float left=Left+margin,right=Right-margin;
            // The margin includes braking and a warning interval before the edge,
            // rather than waiting for TileCollision to stop the player's feet.
            if(player.Center.X>=right-48f)direction=-1;
            else if(player.Center.X<=left+48f)direction=1;
            float target=strafe?player.Center.X+direction*330f:player.Center.X;
            return new Vector2(MathHelper.Clamp(target,left,right),Feet-player.height*0.5f);
        }

        internal Vector2 FiringLaneGoal(Player player,NPC boss,ref int direction,bool strafe)
        {
            Vector2 goal=Goal(player,ref direction,strafe);
            if(!strafe || boss.dontTakeDamage || player.HeldItem.type!=ItemID.SolarEruption ||
                Math.Abs(goal.X-player.Center.X)<40f)return goal;
            float brake=player.velocity.X*player.velocity.X/(2f*Math.Max(0.08f,player.runSlowdown));
            float look=MathHelper.Clamp(brake+Math.Max(player.accRunSpeed,player.maxRunSpeed)*16f,64f,240f);
            Vector2 muzzleOffset=player.MountedCenter-player.Center;
            Vector2 ahead=new Vector2(player.Center.X+Math.Sign(goal.X-player.Center.X)*
                Math.Min(look,Math.Abs(goal.X-player.Center.X)),goal.Y)+muzzleOffset;
            if(Vector2.DistanceSquared(ahead,boss.Hitbox.ClosestPointInRect(ahead))<=480f*480f)return goal;
            int reverse=-direction;
            Vector2 other=Goal(player,ref reverse,true);
            if(reverse==direction || Math.Abs(other.X-player.Center.X)<40f)return goal;
            Vector2 across=new Vector2(player.Center.X+reverse*Math.Min(look,Math.Abs(other.X-player.Center.X)),other.Y)+muzzleOffset;
            if(Vector2.DistanceSquared(across,boss.Hitbox.ClosestPointInRect(across))>480f*480f)return goal;
            direction=reverse;
            return other;
        }

        internal float Exposure(Vector2 center,float feet)
        {
            if(!HasLane)return 0f;
            float margin=Math.Min(100f,(Right-Left)*0.2f);
            float edge=Math.Max(0f,Math.Max(Left+margin-center.X,center.X-(Right-margin)));
            // Allow aerial dodges; penalize entering the stairs or falling below
            // the useful floor, without forbidding a life-saving escape.
            return edge*0.4f+Math.Max(0f,feet-Feet-24f)*0.18f;
        }
    }
}
