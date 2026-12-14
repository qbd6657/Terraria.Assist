using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class MoonLordTests
    {
        private static void CheckCultistNativeMotion(Action<bool,string> check)
        {
            var old=Main.LocalPlayer;
            bool paused=Main.gamePaused;
            var forecast=typeof(MoonLordMovement).GetMethod("ForecastCultistVertical",BindingFlags.NonPublic|BindingFlags.Instance);
            try
            {
                Main.gamePaused=true;
                var wave=new Projectile();wave.SetDefaults(985);wave.active=true;wave.owner=Main.myPlayer;
                wave.ai[0]=1f;wave.ai[1]=18f;wave.ai[2]=1f;wave.damage=100;
                wave.Center=new Vector2(1000,1700);wave.velocity=new Vector2(80f,0f);
                Vector2 forecastVelocity=wave.velocity;
                float waveError=0f;
                for(int tick=1;tick<=34;tick++)
                {
                    forecastVelocity=CultistTerraBlade.NativeWaveVelocity(forecastVelocity);
                    wave.AI();waveError=Math.Max(waveError,Vector2.Distance(wave.velocity,forecastVelocity));
                    wave.position+=wave.velocity;
                    check(wave.damage>0,"native Terra Blade wave remains damaging on frame "+tick);
                }
                wave.AI();
                check(waveError<0.001f && wave.damage==0,"Terra Blade deceleration matches native AI for all 34 damaging frames and stops damage on frame 35 (max speed error "+waveError+")");
                foreach(int item in new[]{ItemID.SteampunkWings,ItemID.WingsSolar})
                {
                    var player=new Player { active=true,whoAmI=Main.myPlayer,gravity=0.4f,maxFallSpeed=10f,
                        releaseJump=true,maxRunSpeed=6f,accRunSpeed=6f,runAcceleration=0.08f,runSlowdown=0.2f };
                    var wings=new Item();wings.SetDefaults(item);player.wingsLogic=wings.wingSlot;
                    player.wingTime=player.wingTimeMax=player.GetWingStats(player.wingsLogic).FlyTime;
                    player.Bottom=new Vector2(980,ArenaHeight(65));Main.player[Main.myPlayer]=player;
                    var planner=new MoonLordMovement();
                    player.wingTime=20f;
                    object[] takeoff={player,true,true,true,0,20f,Vector2.Zero};
                    forecast.Invoke(planner,takeoff);
                    StepNativeCultistPilot(player,new MoonLordMovement.Move { Jump=true });
                    check((float)takeoff[5]==player.wingTime && player.wingTime==20f,
                        "jumping immediately after landing does not invent a wing refill (wing "+item+")");
                    player.Bottom=new Vector2(980,ArenaHeight(65));player.velocity=Vector2.Zero;
                    player.jump=0;player.releaseJump=true;player.wingTime=player.wingTimeMax;
                    Vector2 predicted=player.position,velocity=player.velocity;
                    int jump=player.jump;float flight=player.wingTime;bool released=true;
                    float error=0f;
                    for(int tick=0;tick<90;tick++)
                    {
                        bool grounded=MoonLordMovement.IsGrounded(player);
                        bool fly=(tick<28 || tick>=36 && tick<65) && (!grounded || released);
                        object[] args={player,fly,grounded,released,jump,flight,velocity};
                        forecast.Invoke(planner,args);jump=(int)args[4];flight=(float)args[5];velocity=(Vector2)args[6];
                        Vector2 allowed=Collision.TileCollision(predicted,velocity,player.width,player.height);
                        if(velocity.Y<0f && allowed.Y!=velocity.Y)jump=0;
                        predicted+=allowed;velocity=allowed;released=!fly;
                        StepNativeCultistPilot(player,new MoonLordMovement.Move { Jump=fly });
                        error=Math.Max(error,Vector2.Distance(predicted,player.position));
                        if(Math.Abs(flight-player.wingTime)>0.01f || jump!=player.jump)
                            throw new Exception("native flight/jump state mismatch at "+tick+": "+jump+"/"+player.jump+" flight "+flight+"/"+player.wingTime);
                    }
                    check(error<0.02f,"Cultist jump, gravity and wing handoff match native movement for 90 frames (wing "+item+", max position error "+error+")");
                }
            }
            finally { Main.player[Main.myPlayer]=old;Main.gamePaused=paused; }
        }
    }
}
