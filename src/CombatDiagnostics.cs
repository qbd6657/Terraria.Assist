using System;
using System.Globalization;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        private struct CombatMovementSample
        {
            public int Tick,Wings;
            public Vector2 Center,Velocity;
            public Vector2? Forecast;
            public float Flight,Acceleration,Slowdown,Risk;
            public bool Automatic;
            public MoonLordMovement.Move Move;
        }

        private static CombatMovementSample CaptureCombatMovement(Player player,MoonLordMovement planner,
            MoonLordMovement.Move move,bool automatic,Vector2? forecast)
        {
            return new CombatMovementSample { Tick=ticks,Center=player.Center,Velocity=player.velocity,
                Wings=player.wingsLogic,Flight=player.wingTime,Acceleration=player.runAcceleration,
                Slowdown=player.runSlowdown,Risk=planner.LastProjectedRisk,Move=move,Automatic=automatic,Forecast=forecast };
        }

        private static void AppendCombatMovement(StringBuilder report,CombatMovementSample[] samples,int next,int count)
        {
            for(int i=count;i>0;i--)
            {
                CombatMovementSample sample=samples[(next+samples.Length-i)%samples.Length];
                report.AppendFormat(CultureInfo.InvariantCulture,
                    "  {0} position={1:0.0},{2:0.0} v={3:0.00},{4:0.00} wings={5:0.0} wingType={6} accel={7:0.000} slow={8:0.000} auto={9} move={10},{11},{12} risk={13:0.0}",
                    sample.Tick,sample.Center.X,sample.Center.Y,sample.Velocity.X,sample.Velocity.Y,sample.Flight,
                    sample.Wings,sample.Acceleration,sample.Slowdown,sample.Automatic,sample.Move.Direction,sample.Move.Jump,sample.Move.Drop,sample.Risk);
                if(sample.Forecast.HasValue)
                {
                    Vector2 error=sample.Center-sample.Forecast.Value;
                    report.AppendFormat(CultureInfo.InvariantCulture," error={0:0.00},{1:0.00}",error.X,error.Y);
                }
                report.AppendLine();
            }
        }
    }
}
