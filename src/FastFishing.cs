using System;
using System.Diagnostics;
using Terraria;
using Terraria.GameInput;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static bool FastFishingEnabled=false;
        private static bool fastFishingClockStarted;
        private static int fastFishingNextCheck;
        private static bool observingFastFishingContext,fastFishingContextValid;

        private static bool CanFastFish(Projectile bobber)
        {
            if(!FastFishingEnabled || bobber==null || !bobber.active || !bobber.bobber || bobber.owner!=Main.myPlayer
                || Main.netMode==2 || !Playable() || Main.LocalPlayer.ghost || Main.LocalPlayer.CCed || Main.LocalPlayer.noItems
                || Main.LocalPlayer.HeldItem.fishingPole<=0 || Main.ingameOptionsWindow || panelOpen || Main.inFancyUI
                || TextInput() || PlayerInput.WritingText || Main.blockInput)return false;
            return Main.instance==null || Main.instance.IsActive;
        }
        public static float FastFishingWaitThreshold(Projectile bobber)
        {
            if(!CanFastFish(bobber) || !bobber.wet || bobber.shimmerWet || bobber.ai[0]!=0f || bobber.ai[1]!=0f)return 660f;
            // Share the extra-check budget between local bobbers. Native checks remain possible.
            return !fastFishingClockStarted || unchecked(ticks-fastFishingNextCheck)>=0 ? 0f : 660f;
        }
        public static bool FastFishingCanCheck(bool stable,Projectile bobber)
        {return stable || (CanFastFish(bobber) && bobber.wet && !bobber.shimmerWet && bobber.ai[0]==0f && bobber.ai[1]==0f);}
        public static bool ObserveFishingContext(bool valid)
        {if(observingFastFishingContext)fastFishingContextValid=valid;return valid;}
        public static int FastFishingFlightUpdates(int original,Projectile bobber)
        {
            // Execute the normal trajectory/collision steps faster, without multiplying velocity
            // or teleporting the float through blocks. Never change the projectile's extraUpdates field.
            return CanFastFish(bobber) && !bobber.wet && bobber.ai[0]==0f && bobber.ai[1]==0f ? Math.Max(original,15) : original;
        }
        public static void FastFishingItemTiming(Player player,Item item)
        {
            if(!FastFishingEnabled || player==null || player.whoAmI!=Main.myPlayer || item==null || item.fishingPole<=0)return;
            // ItemCheck decrements animation BEFORE the shooting stage; a value of 1 never casts.
            if(player.itemAnimation>2){player.itemAnimation=2;player.itemAnimationMax=2;}
            if(player.itemTime>1){player.itemTime=1;player.itemTimeMax=1;}
            player.reuseDelay=0;
        }
        public static int FishingWorkDelay(long elapsed)
        {
            // About one millisecond of native pond work per update on average, up to one second backoff.
            // A normal inexpensive check can run again on the next update; no extra attempt loop.
            double milliseconds=Math.Max(0,elapsed)*1000.0/Stopwatch.Frequency;
            return (int)Math.Max(1,Math.Min(60,Math.Ceiling(milliseconds)));
        }
        public static void FastFishingCheck(Projectile bobber)
        {
            if(!CanFastFish(bobber) || (fastFishingClockStarted && unchecked(ticks-fastFishingNextCheck)<0)){bobber.FishingCheck();return;}
            long start=Stopwatch.GetTimestamp();
            bool previousObservation=observingFastFishingContext;
            try
            {
                observingFastFishingContext=true;
                // Replay complete native attempts only until the first bite, without filtering the catch.
                // Invalid pools/bait stop immediately. Bound both work and time instead of an unbounded loop.
                for(int attempt=0;attempt<32;attempt++)
                {
                    if(attempt>0)bobber.localAI[1]=0f; // Native wait-counter reset before each attempt.
                    fastFishingContextValid=false;bobber.FishingCheck();
                    if(bobber.ai[1]!=0f || !fastFishingContextValid || Stopwatch.GetTimestamp()-start>=Math.Max(1,Stopwatch.Frequency/500))break;
                }
            }
            finally
            {
                observingFastFishingContext=previousObservation;
                fastFishingNextCheck=unchecked(ticks+FishingWorkDelay(Stopwatch.GetTimestamp()-start));
                fastFishingClockStarted=true;
            }
        }
        public static void FinishFastFishingReturn(Projectile bobber)
        {
            // Let the original return AI process chum and the catch first. Kill uses the original
            // item/stack delivery, sonar cleanup and network path, without waiting for the return flight.
            if(!CanFastFish(bobber))return;
            if(bobber.wet || bobber.ai[0]!=0f)bobber.numUpdates=-1;
            if(bobber.ai[0]>=1f && bobber.frameCounter>0 && bobber.localAI[0]>=1f)bobber.Kill();
        }
    }
}
