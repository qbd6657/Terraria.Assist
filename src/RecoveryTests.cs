using System;
using System.Reflection;
using System.Runtime.CompilerServices;

internal static class RecoveryTests
{
    private static Type hitType;
    private static Type tileType;
    private static FieldInfo dataField;
    private static MethodInfo hitObject;
    private static MethodInfo addDamage;
    private static MethodInfo tick;
    private static MethodInfo prune;
    private static Array tiles;

    internal static void Run(Assembly game)
    {
        string selfTestName;
        using (var process = System.Diagnostics.Process.GetCurrentProcess()) selfTestName = process.ProcessName;
        Check(selfTestName == "Terraria.AssistSelfTest" && !Launcher.IsTerrariaClientProcess(selfTestName) &&
            Launcher.IsTerrariaClientProcess("Terraria") && Launcher.IsTerrariaClientProcess("Terraria.Assist.2.49") &&
            Launcher.IsTerrariaClientProcess("Terraria.Assist.Sandbox"),
            "headless self-test has a separate process name while real Terraria clients retain the startup guard");
        game.GetType("Terraria.Program").GetField("SavePath").SetValue(null,
            System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Launcher.LogPath), "self-test-profile"));
        // Initialize the capture UI before JIT-compiling methods that reference it.
        // Its normal constructor creates a GPU camera; this fixture has no graphics device.
        var dedicated=game.GetType("Terraria.Main").GetField("dedServ");
        bool wasDedicated=(bool)dedicated.GetValue(null);dedicated.SetValue(null,true);
        try{RuntimeHelpers.RunClassConstructor(game.GetType("Terraria.Graphics.Capture.CaptureManager").TypeHandle);}
        finally{dedicated.SetValue(null,wasDedicated);}
        hitType = game.GetType("Terraria.HitTile", true);
        tileType = game.GetType("Terraria.Tile", true);
        dataField = hitType.GetField("data");
        hitObject = hitType.GetMethod("HitObject");
        addDamage = hitType.GetMethod("AddDamage", new Type[] { typeof(int), typeof(int), typeof(bool) });
        tick = hitType.GetMethod("BlockRecovery_Tick");
        prune = hitType.GetMethod("Prune", Type.EmptyTypes);
        RuntimeHelpers.PrepareMethod(tick.MethodHandle);
        RuntimeHelpers.PrepareMethod(hitType.GetMethod("Prune", BindingFlags.Static | BindingFlags.NonPublic).MethodHandle);
        RuntimeHelpers.PrepareMethod(game.GetType("Terraria.Player").GetMethod("Update", new Type[] { typeof(int) }).MethodHandle);
        Launcher.Log("PASS patched methods JIT compile");

        Type mainType = game.GetType("Terraria.Main", true);
        tiles = Array.CreateInstance(tileType, 8, 8);
        for (int x = 0; x < 8; x++)
        for (int y = 0; y < 8; y++)
        {
            object tile = Activator.CreateInstance(tileType);
            tileType.GetMethod("active", new Type[] { typeof(bool) }).Invoke(tile, new object[] { true });
            tileType.GetField("wall").SetValue(tile, (ushort)1);
            tiles.SetValue(tile, x, y);
        }
        mainType.GetField("tile").SetValue(null, tiles);
        mainType.GetField("rand").SetValue(null, Activator.CreateInstance(game.GetType("Terraria.Utilities.UnifiedRandom")));

        object hit = Activator.CreateInstance(hitType);
        int id = Hit(hit, 1, 1, 1, 60);
        Check(Value(hit, id, "timeToLive") == 240, "each hit resets timer to 240 ticks");
        Advance(hit, 120);
        Check(Value(hit, id, "damage") == 60, "two second grace period preserves damage");
        Advance(hit, 30);
        Check(Value(hit, id, "damage") == 30, "damage and cracks recover gradually while idle");
        Advance(hit, 30);
        Check(Value(hit, id, "type") == 0, "fully recovered block is removed from damage cache");
        FieldInfo dirty=hitType.GetField("BlockRecovery_HasDamage",BindingFlags.NonPublic|BindingFlags.Instance);
        Check(!(bool)dirty.GetValue(hit),"idle recovery cache is marked inactive after completion");

        hit = Activator.CreateInstance(hitType);
        id = Hit(hit, 1, 1, 1, 40);
        for (int i = 0; i < 16; i++)
        {
            Advance(hit, 30);
            Hit(hit, 1, 1, 1, 1);
        }
        Check(Value(hit, id, "damage") == 56, "continuous mining preserves accumulated damage");
        Check(Value(hit, id, "timeToLive") == 240, "continuous mining resets grace period");
        for (int i = 0; i < 200; i++) prune.Invoke(hit, null);
        Check(Value(hit, id, "damage") == 56 && Value(hit, id, "timeToLive") == 240,
            "mining-triggered pruning does not accelerate recovery");

        hit = Activator.CreateInstance(hitType);
        int first = Hit(hit, 1, 1, 1, 60);
        Advance(hit, 90);
        int second = Hit(hit, 2, 2, 1, 80);
        Advance(hit, 60);
        Check(Value(hit, first, "damage") == 30 && Value(hit, second, "damage") == 80,
            "different blocks recover on independent timers");
        Advance(hit, 30);
        Check(Value(hit, first, "type") == 0 && Value(hit, second, "damage") == 80,
            "cleanup retains other damaged blocks");
        Advance(hit, 110);
        Check(Value(hit, second, "type") == 0, "second block also fully recovers");

        hit = Activator.CreateInstance(hitType);
        id = Hit(hit, 3, 3, 2, 70);
        Advance(hit, 155);
        Check(Value(hit, id, "damage") == 35, "wall damage recovers consistently");
        Advance(hit, 35);
        Check(Value(hit, id, "type") == 0, "wall recovery completes");

        hit = Activator.CreateInstance(hitType);
        id = Hit(hit, 4, 4, 1, 50);
        tileType.GetMethod("active", new Type[] { typeof(bool) }).Invoke(tiles.GetValue(4, 4), new object[] { false });
        prune.Invoke(hit, null);
        Check(Value(hit, id, "type") == 0, "destroyed blocks are not resurrected");

        hit = Activator.CreateInstance(hitType);
        id = Hit(hit, 5, 5, 1, 60);
        int damage = (int)addDamage.Invoke(hit, new object[] { id, 40, true });
        Check(damage == 100, "normal mining still reaches block break threshold");
        hit=Activator.CreateInstance(hitType);
        for(int x=1;x<=6;x++)for(int y=1;y<=6;y++)
        {
            tileType.GetMethod("active",new Type[]{typeof(bool)}).Invoke(tiles.GetValue(x,y),new object[]{true});
            Hit(hit,x,y,1,20+x*y);
        }
        Advance(hit,240);
        Check(!(bool)dirty.GetValue(hit),"multiple ordered damage entries all recover and return to idle");
        Advance(Activator.CreateInstance(hitType), 300);
        tick.Invoke(null, new object[] { null });
        Launcher.Log("PASS empty and null caches are safe");
        Launcher.Log("Tests use in-memory tile fixtures only; no player or world save is opened.");
    }

    private static int Hit(object hit, int x, int y, int type, int damage)
    {
        int index = (int)hitObject.Invoke(hit, new object[] { x, y, type });
        addDamage.Invoke(hit, new object[] { index, damage, true });
        return index;
    }
    private static void Advance(object hit, int ticks)
    {
        for (int i = 0; i < ticks; i++) tick.Invoke(null, new object[] { hit });
    }
    private static int Value(object hit, int index, string field)
    {
        object value = ((Array)dataField.GetValue(hit)).GetValue(index);
        return (int)value.GetType().GetField(field).GetValue(value);
    }
    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("FAIL " + description);
        Launcher.Log("PASS " + description);
    }
}
