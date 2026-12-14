using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerrariaAssist
{
    internal sealed partial class MoonLordMovement
    {
        private struct PillarWormPart
        {
            public Vector2 Center,Velocity,Half;
            public int Parent,Type;
            public float Age,Spacing,Weight;
        }
        private readonly PillarWormPart[] pillarWorms=new PillarWormPart[128],projectedPillarWorms=new PillarWormPart[128];
        private readonly bool[] pillarWormHit=new bool[128];
        private int pillarWormCount;
        private bool pillarSupportAtStep,solarCrawlerNearby;
        private readonly Dictionary<int,float> solarFloorByTile=new Dictionary<int,float>();
        internal int SolarFloorQueries { get; private set; }
        internal int SolarFloorSearchCount { get { return solarFloorByTile.Count; } }

        private float CachedSolarFloor(Vector2 point)
        {
            int key=(int)(point.X/16f)*Main.maxTilesY+(int)(point.Y/16f);
            SolarFloorQueries++;
            float floor;
            if(!solarFloorByTile.TryGetValue(key,out floor))
            {
                if(!PillarRules.SolarSupportFloor(point,out floor))floor=-1f;
                solarFloorByTile.Add(key,floor);
            }
            return floor;
        }

        private void CollectPillarWorms(Player player)
        {
            pillarWormCount=0;solarCrawlerNearby=false;
            foreach(NPC head in Main.npc)
            {
                if(head==null || !head.active || (head.type!=412 && head.type!=402) ||
                    Vector2.DistanceSquared(head.Center,player.Center)>1800f*1800f)continue;
                if(head.type==412)solarCrawlerNearby=true;
                NPC part=head;int parent=-1;
                for(int link=0;link<40 && pillarWormCount<pillarWorms.Length;link++)
                {
                    int slot=pillarWormCount++;
                    pillarWorms[slot]=new PillarWormPart { Center=part.Center,Velocity=part.velocity,Half=part.Size*0.5f,
                        Parent=parent,Type=head.type,Age=part.ai[2],Spacing=part.width+(head.type==412?6f:0f),Weight=Math.Max(70f,part.damage) };
                    parent=slot;
                    if(part.type==414 || part.type==404)break;
                    int next=(int)part.ai[0];
                    if(next<0 || next>=Main.npc.Length || next==part.whoAmI)break;
                    NPC child=Main.npc[next];
                    if(child==null || !child.active || child.type<=head.type || child.type>head.type+2 || (int)child.ai[1]!=part.whoAmI)break;
                    part=child;
                }
            }
        }

        internal static Vector2 PillarWormVelocity(Vector2 center,Vector2 velocity,Vector2 player,int type,ref float age)
        {
            float floor=0f;
            bool supported=type==412 && PillarRules.SolarSupportFloor(player,out floor);
            return PillarWormVelocityAtFloor(center,velocity,player,type,ref age,supported?floor:-1f);
        }

        private static Vector2 PillarWormVelocityAtFloor(Vector2 center,Vector2 velocity,Vector2 player,int type,ref float age,float floor)
        {
            float speed=9f,acceleration=0.3f;
            Vector2 target=player;
            if(type==402)
            {
                age++;
                if(velocity.LengthSquared()>=1f && age<=570f)velocity*=MathHelper.Lerp(1f,0.5f,MathHelper.Clamp((age-285f)/285f,0f,1f));
                if(age==570f && velocity.LengthSquared()>0f)velocity=Vector2.Normalize(velocity)*6f;
                if(age>=600f)age=0f;
            }
            else
            {
                bool supported=floor>=0f;
                speed=supported?10f:14f;acceleration=supported?0.3f:0.5f;
                if(supported)
                {
                    target.Y=floor-800f;
                    if(Math.Abs(center.X-player.X)<500f)target.X=player.X+(velocity.X>0f?600f:-600f);
                }
                float length=velocity.Length();
                if(length>0f)velocity*=MathHelper.Clamp(length,speed*0.7f,speed*1.3f)/length;
            }
            Vector2 delta=new Vector2((int)(target.X/16f)*16-(int)(center.X/16f)*16,
                (int)(target.Y/16f)*16-(int)(center.Y/16f)*16);
            float distance=delta.Length();Vector2 desired=distance>0f?delta*(speed/distance):Vector2.Zero;
            if(velocity.X*desired.X>0f || velocity.Y*desired.Y>0f)
            {
                velocity.X+=Math.Sign(desired.X-velocity.X)*acceleration;
                velocity.Y+=Math.Sign(desired.Y-velocity.Y)*acceleration;
                if(Math.Abs(desired.Y)<speed*0.2f && velocity.X*desired.X<0f)velocity.Y+=(velocity.Y>0f?1f:-1f)*acceleration*2f;
                if(Math.Abs(desired.X)<speed*0.2f && velocity.Y*desired.Y<0f)velocity.X+=(velocity.X>0f?1f:-1f)*acceleration*2f;
            }
            else if(Math.Abs(delta.X)>Math.Abs(delta.Y))
            {
                velocity.X+=Math.Sign(desired.X-velocity.X)*acceleration*1.1f;
                if(Math.Abs(velocity.X)+Math.Abs(velocity.Y)<speed*0.5f)velocity.Y+=(velocity.Y>0f?1f:-1f)*acceleration;
            }
            else
            {
                velocity.Y+=Math.Sign(desired.Y-velocity.Y)*acceleration*1.1f;
                if(Math.Abs(velocity.X)+Math.Abs(velocity.Y)<speed*0.5f)velocity.X+=(velocity.X>0f?1f:-1f)*acceleration;
            }
            return velocity;
        }

        private void ForecastPillarWorms(Vector2 previous,Vector2 player,Vector2 half,int tick,ref PathCost cost)
        {
            float floor=(solarCrawlerNearby || tick%4==0 && pillarType==517)?CachedSolarFloor(player):-1f;
            if(tick%4==0 && pillarType==517)pillarSupportAtStep=floor>=0f;
            for(int i=0;i<pillarWormCount;i++)
            {
                PillarWormPart part=projectedPillarWorms[i];Vector2 before=part.Center;
                if(part.Parent<0)
                {
                    part.Velocity=PillarWormVelocityAtFloor(part.Center,part.Velocity,player,part.Type,ref part.Age,floor);
                    part.Center+=part.Velocity;
                }
                else
                {
                    Vector2 follow=projectedPillarWorms[part.Parent].Center-part.Center;float length=follow.Length();
                    if(length>0.001f)part.Center+=follow*((length-part.Spacing)/length);
                }
                projectedPillarWorms[i]=part;
                if(part.Parent<0 && part.Type==402 && tick%4==0)
                    cost.Danger+=Math.Max(0f,320f-Vector2.Distance(player,part.Center))*1.2f;
                if(!SweptHit(before-previous,part.Center-player,part.Half+half+new Vector2(16f+tick*0.2f)))continue;
                if(!pillarWormHit[i])
                {
                    cost.Impact+=part.Weight*(1f+(ThreatHorizon-tick)/(float)ThreatHorizon);
                    if(tick<=12)cost.ImminentImpact+=part.Weight;
                }
                pillarWormHit[i]=true;
            }
        }
    }
}
