using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    internal sealed partial class MoonLordMovement
    {
        private struct DragonPart
        {
            public Vector2 Center,Velocity,HalfSize;
            public float Weight;
            public int Parent,Direction;
        }

        private readonly DragonPart[] cultistDragonParts=new DragonPart[64];
        private readonly DragonPart[] projectedDragonParts=new DragonPart[64];
        private readonly bool[] dragonImpacted=new bool[64];
        internal int CultistDragonCount { get; private set; }

        private void CollectCultistDragon(Player player)
        {
            CultistDragonCount=0;
            foreach(NPC head in Main.npc)
            {
                if(head==null || !head.active || head.type!=NPCID.CultistDragonHead ||
                    Vector2.DistanceSquared(head.Center,player.Center)>2000f*2000f)continue;
                NPC part=head;
                int parent=-1;
                for(int link=0;link<32 && CultistDragonCount<cultistDragonParts.Length;link++)
                {
                    int slot=CultistDragonCount++;
                    cultistDragonParts[slot]=new DragonPart { Center=part.Center,Velocity=part.velocity,
                        HalfSize=part.Size*0.5f,Weight=Math.Max(65f,part.damage*(parent<0?1.25f:0.8f)),
                        Parent=parent,Direction=part.direction };
                    parent=slot;
                    if(part.type==NPCID.CultistDragonTail)break;
                    int next=(int)part.ai[0];
                    if(next<0 || next>=Main.npc.Length || next==part.whoAmI)break;
                    NPC child=Main.npc[next];
                    if(child==null || !child.active || child.type<=NPCID.CultistDragonHead ||
                        child.type>NPCID.CultistDragonTail || (int)child.ai[1]!=part.whoAmI)break;
                    part=child;
                }
            }
            if(CultistDragonCount>0)CultistVolleyActive=true;
        }

        internal static Vector2 ForecastDragonVelocity(Vector2 center,Vector2 velocity,Vector2 target,
            float headHalfHeight,float playerHalfHeight,int direction)
        {
            const float speed=20f,acceleration=0.55f;
            var delta=new Vector2((int)(target.X/16f)*16-(int)(center.X/16f)*16,
                (int)(target.Y/16f)*16-(int)(center.Y/16f)*16);
            float distance=delta.Length();
            Vector2 desired=distance>0.001f ? delta*(speed/distance) : Vector2.Zero;
            bool reversing=(velocity.X>0 && desired.X<0) || (velocity.X<0 && desired.X>0) ||
                (velocity.Y>0 && desired.Y<0) || (velocity.Y<0 && desired.Y>0);
            bool looping=reversing && Math.Abs(velocity.X)+Math.Abs(velocity.Y)>acceleration/2f && distance<300f;
            if(looping && Math.Abs(velocity.X)+Math.Abs(velocity.Y)<speed)velocity*=1.1f;
            if(center.Y-headHalfHeight>target.Y-playerHalfHeight)
            {
                looping=true;
                if(Math.Abs(velocity.X)<speed/2f)
                {
                    if(velocity.X==0)velocity.X-=direction;
                    velocity.X*=1.1f;
                }
                else if(velocity.Y> -speed)velocity.Y-=acceleration;
            }
            if(looping)return velocity;
            bool sameDirection=velocity.X*desired.X>0 || velocity.Y*desired.Y>0;
            if(sameDirection)
            {
                velocity.X+=Math.Sign(desired.X-velocity.X)*acceleration;
                velocity.Y+=Math.Sign(desired.Y-velocity.Y)*acceleration;
                if(Math.Abs(desired.Y)<speed*0.2f && velocity.X*desired.X<0)
                    velocity.Y+=(velocity.Y>0?1:-1)*acceleration*2f;
                if(Math.Abs(desired.X)<speed*0.2f && velocity.Y*desired.Y<0)
                    velocity.X+=(velocity.X>0?1:-1)*acceleration*2f;
            }
            else if(Math.Abs(desired.X)>Math.Abs(desired.Y))
            {
                velocity.X+=Math.Sign(desired.X-velocity.X)*acceleration*1.1f;
                if(Math.Abs(velocity.X)+Math.Abs(velocity.Y)<speed*0.5f)
                    velocity.Y+=(velocity.Y>0?1:-1)*acceleration;
            }
            else
            {
                velocity.Y+=Math.Sign(desired.Y-velocity.Y)*acceleration*1.1f;
                if(Math.Abs(velocity.X)+Math.Abs(velocity.Y)<speed*0.5f)
                    velocity.X+=(velocity.X>0?1:-1)*acceleration;
            }
            return velocity;
        }

        private void ForecastCultistDragon(Vector2 previousPlayer,Vector2 player,Vector2 playerHalf,int tick,ref PathCost cost)
        {
            for(int i=0;i<CultistDragonCount;i++)
            {
                DragonPart part=projectedDragonParts[i];
                Vector2 before=part.Center;
                if(part.Parent<0)
                {
                    part.Velocity=ForecastDragonVelocity(part.Center,part.Velocity,player,part.HalfSize.Y,playerHalf.Y,part.Direction);
                    part.Center+=part.Velocity;
                }
                else
                {
                    Vector2 follow=projectedDragonParts[part.Parent].Center-part.Center;
                    float distance=follow.Length();
                    if(distance>0.01f)part.Center+=follow*((distance-36f)/distance);
                }
                projectedDragonParts[i]=part;
                Vector2 bounds=part.HalfSize+playerHalf+new Vector2(10f+tick*0.12f);
                if(SweptHit(before-previousPlayer,part.Center-player,bounds))
                {
                    if(!dragonImpacted[i])
                    {
                        cost.Impact+=part.Weight*(1.2f-tick*0.009f);
                        if(tick<=12)cost.ImminentImpact+=part.Weight;
                    }
                    dragonImpacted[i]=true;
                }
                else if(SweptHit(before-previousPlayer,part.Center-player,bounds+new Vector2(18f)))
                {
                    cost.Danger+=part.Weight*0.06f;
                    if(tick<24)cost.CloseCalls++;
                }
            }
        }
    }
}
