using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerrariaAssist
{
    internal static class CombatGeometry
    {
        // Used at target selection and again immediately before starting a shot.
        // The 8 px swept corridor rejects ceilings/corners that a broad cone or
        // point-only CanHit check can incorrectly accept as an attack opening.
        // Search only supported, body-clear walking routes on the current lane.
        // A blocked monster never justifies walking into a shaft or through a wall.
        internal static bool TryGroundFiringPosition(Player player,NPC pillar,CultistTerrain terrain,out Vector2 goal,bool onlyPillar=false,int family=0)
        {
            goal=player.Center;
            if(!CombatLoadout.Supported(player.HeldItem) || terrain==null || !terrain.HasLane ||
                !MoonLordMovement.IsGrounded(player) || Math.Abs(player.Bottom.Y-terrain.Feet)>8f)return false;
            NPC[] targets=new NPC[3];float[] scores={float.MinValue,float.MinValue,float.MinValue};
            foreach(NPC enemy in Main.npc)
            {
                if(!PillarRules.Targetable(enemy,pillar) || onlyPillar && enemy!=pillar || family!=0 && PillarRules.Family(enemy.type)!=family)continue;
                float distance=Vector2.Distance(player.Center,enemy.Center);
                if(distance>1000f)continue;
                float priority=PillarRules.Priority(enemy)-distance;
                for(int i=0;i<3;i++)if(priority>scores[i])
                {
                    for(int j=2;j>i;j--){scores[j]=scores[j-1];targets[j]=targets[j-1];}
                    scores[i]=priority;targets[i]=enemy;break;
                }
            }
            if(targets[0]==null)return false;
            float best=float.MaxValue;
            for(int offset=32;offset<=480;offset+=32)
            for(int side=-1;side<=1;side+=2)
            {
                Vector2 center=new Vector2(player.Center.X+side*offset,terrain.Feet-player.height*0.5f);
                if(center.X<terrain.Left+32f || center.X>terrain.Right-32f ||
                    Vector2.DistanceSquared(center,pillar.Center)>1600f*1600f)continue;
                bool walkable=true;
                for(int x=0;x<=offset;x+=16)
                {
                    Vector2 foot=new Vector2(player.Center.X+side*x,terrain.Feet);
                    if(Collision.SolidCollision(foot-new Vector2(player.width*0.5f,player.height),player.width,player.height) ||
                        !Supported(foot)) {walkable=false;break;}
                }
                if(!walkable)continue;
                Vector2 origin=center+(player.MountedCenter-player.Center),originAim;
                foreach(NPC enemy in targets)
                {
                    if(enemy==null || Vector2.DistanceSquared(center,enemy.Center)>900f*900f ||
                        !CombatPosition.CanAttack(player,enemy,origin,out originAim))continue;
                    float score=offset+Vector2.Distance(center,enemy.Center)*0.12f;
                    if(score>=best)continue;
                    best=score;goal=center;
                }
            }
            return best<float.MaxValue;
        }

        internal static bool ClearBodyPath(Player player,Vector2 from,Vector2 to)
        {
            Vector2 delta=to-from;int steps=Math.Max(1,(int)Math.Ceiling(delta.Length()/8f));
            for(int i=0;i<=steps;i++)
                if(Collision.SolidCollision(from+delta*((float)i/steps)-player.Size*0.5f,player.width,player.height))return false;
            return true;
        }

        internal static bool Supported(Vector2 foot)
        {
            int row=(int)(foot.Y/16f);
            for(int column=(int)((foot.X-6f)/16f);column<=(int)((foot.X+6f)/16f);column++)
            {
                if(!WorldGen.InWorld(column,row,2))return false;
                Tile tile=Main.tile[column,row];
                if(tile==null || !tile.nactive() || tile.liquid>0 || tile.slope()!=0 || tile.halfBrick() ||
                    !(Terraria.ID.TileID.Sets.Platforms[tile.type] || Main.tileSolid[tile.type] && !Main.tileSolidTop[tile.type]))return false;
            }
            return true;
        }

        internal static bool HasSolidFooting(Player player)
        {
            int row=(int)((player.Bottom.Y+1f)/16f);
            int left=(int)((player.position.X+1f)/16f);
            int right=(int)((player.position.X+player.width-1f)/16f);
            for(int x=left;x<=right;x++)
            {
                if(!WorldGen.InWorld(x,row,2))continue;
                Tile tile=Main.tile[x,row];
                if(tile!=null && tile.nactive() && Main.tileSolid[tile.type] && !Main.tileSolidTop[tile.type])
                    return true;
            }
            return false;
        }

        internal static bool ClearPath(Vector2 origin,Vector2 target)
        {
            Vector2 delta=target-origin;float distance=delta.Length();
            if(!Collision.CanHitLine(origin,2,2,target,2,2))return false;
            int steps=Math.Max(1,(int)Math.Ceiling(distance/4f));
            for(int i=0;i<=steps;i++)
                if(Collision.SolidCollision(origin+delta*((float)i/steps)-new Vector2(4f),8,8))return false;
            return true;
        }
    }
}
