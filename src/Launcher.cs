using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class Launcher
{
    internal static string GameDirectory;
    internal static Assembly Game;
    internal static string LogPath;
    private static readonly Dictionary<string, Assembly> Dependencies = new Dictionary<string, Assembly>();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetDllDirectory(string path);

    [STAThread]
    private static int Main(string[] args)
    {
        bool selfTest = args.Contains("--self-test");
        try
        {
            string baseDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            GameDirectory = baseDir;
            int pathIndex = Array.IndexOf(args, "--game-directory");
            if (pathIndex >= 0 && pathIndex + 1 < args.Length)
                GameDirectory = Path.GetFullPath(args[pathIndex + 1]);
            int profileIndex = Array.IndexOf(args, "--profile-dir");
            string profile = null;
            if (profileIndex >= 0)
            {
                if (profileIndex + 1 >= args.Length || args[profileIndex + 1].StartsWith("-"))
                    throw new ArgumentException("--profile-dir requires a directory.");
                if (args.Contains("-savedirectory", StringComparer.OrdinalIgnoreCase))
                    throw new ArgumentException("Use --profile-dir by itself to isolate both game and launcher data.");
                profile = Path.GetFullPath(args[profileIndex + 1]);
            }
            string logDir = profile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TerrariaBlockRecovery");
            Directory.CreateDirectory(logDir);
            LogPath = Path.Combine(logDir, selfTest ? "self-test.log" : "launcher.log");
            string boot = DateTime.Now.ToString("s") + (" Terraria assistance launcher " + TerrariaAssist.AssistVersion.Current + "\r\n");
            if (selfTest) File.WriteAllText(LogPath,boot,Encoding.UTF8);
            else File.AppendAllText(LogPath,boot,Encoding.UTF8);
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            Directory.SetCurrentDirectory(GameDirectory);
            if (!SetDllDirectory(GameDirectory)) throw new System.ComponentModel.Win32Exception();
            string exe = Path.Combine(GameDirectory, "Terraria.exe");
            if (!File.Exists(exe)) throw new FileNotFoundException("请将启动器放在 Terraria.exe 旁边。", exe);
            string version = FileVersionInfo.GetVersionInfo(exe).FileVersion;
            if (version != "1.4.6.1")
                throw new NotSupportedException("此补丁仅支持 Terraria 1.4.6.1。检测到 " + version + "，已停止加载，请用 Steam 启动原版。");
            if (!selfTest)
            {
                string running = FindRunningTerraria();
                if (running != null)
                    throw new InvalidOperationException(running + "。请先保存退出，再重新打开定制版。");
            }
            Log("Reading original executable, version " + version);
            byte[] original = File.ReadAllBytes(exe);
            byte[] patched = MemoryPatch.Build(original, GameDirectory, profile != null);
            Game = Assembly.Load(patched);
            original = null;
            patched = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Log("Loaded patched assembly in memory. Original executable not written.");
            if (selfTest)
            {
#if ASSIST_TESTS
                RecoveryTests.Run(Game);
                Assembly assistAssembly = Assembly.Load("TerrariaAssist");
                SetAssistProfile(assistAssembly, Path.Combine(logDir, "self-test-default.ini"));
                string[] checks = (string[])assistAssembly.GetType("TerrariaAssist.AssistTests").GetMethod("Run").Invoke(null, new object[] { logDir });
                foreach (string check in checks) Log(check);
                Log("ALL TESTS PASSED");
                return 0;
#else
                throw new NotSupportedException("正式版不包含测试代码；请使用 build.ps1 -Tests 构建测试版本。");
#endif
            }
            List<string> gameArgs = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--game-directory" || args[i] == "--profile-dir") { i++; continue; }
                gameArgs.Add(args[i]);
            }
            Log("Invoking original Terraria entry point.");
            // Auxiliary method references can make the CLR initialize Main earlier.
            // Establish the same storage path before that type initializer runs.
            string storagePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "Terraria");
            int storageIndex = gameArgs.IndexOf("-savedirectory");
            if (storageIndex >= 0 && storageIndex + 1 < gameArgs.Count) storagePath = gameArgs[storageIndex + 1];
            if (profile != null)
            {
                storagePath = Path.Combine(profile, "saves");
                Directory.CreateDirectory(storagePath);
                gameArgs.Add("-savedirectory");
                gameArgs.Add(storagePath);
                Log("Isolated game saves: " + storagePath);
            }
            Game.GetType("Terraria.Program").GetField("SavePath").SetValue(null, storagePath);
            if (profile != null)
            {
                string settings = Path.Combine(profile, "assist-settings.ini");
                SetAssistProfile(Assembly.Load("TerrariaAssist"), settings);
                Log("Isolated assist settings: " + settings);
            }
            Game.EntryPoint.Invoke(null, new object[] { gameArgs.ToArray() });
            Log("Game exited.");
            return 0;
        }
        catch (Exception error)
        {
            while (error is TargetInvocationException && error.InnerException != null) error = error.InnerException;
            if (LogPath != null) Log(error.ToString());
            if (!selfTest) MessageBox.Show(error.Message + "\r\n\r\n启动日志：" + LogPath,
                "泰拉瑞亚定制版未能启动", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    internal static void Log(string message)
    {
        File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss") + " " + message + "\r\n", Encoding.UTF8);
    }

    private static void SetAssistProfile(Assembly assist, string settings)
    {
        assist.GetType("TerrariaAssist.Runtime").GetField("ProfileConfigFile", BindingFlags.NonPublic | BindingFlags.Static)
            .SetValue(null, settings);
    }

    internal static bool IsTerrariaClientProcess(string name)
    {
        return name.Equals("Terraria",StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Terraria.BlockRecovery",StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Terraria.Assist",StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("Terraria.Assist.",StringComparison.OrdinalIgnoreCase);
    }

    private static string FindRunningTerraria()
    {
        int currentId;
        using (var current = Process.GetCurrentProcess()) currentId = current.Id;
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id == currentId) continue;
                try
                {
                    string name = process.ProcessName;
                    if (!IsTerrariaClientProcess(name) || process.HasExited) continue;
                    string edition = name.Equals("Terraria",StringComparison.OrdinalIgnoreCase) ? "原版泰拉瑞亚" :
                        name.Equals("Terraria.Assist.Sandbox",StringComparison.OrdinalIgnoreCase) ? "泰拉瑞亚实测副本" : "定制版泰拉瑞亚";
                    return edition + "正在运行（" + name + ".exe，PID " + process.Id + "）";
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }
        return null;
    }

    private static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        string name = new AssemblyName(args.Name).Name;
        if (name == "Terraria" || name == "Terraria.Assisted") return Game;
        lock (Dependencies)
        {
            Assembly result;
            if (Dependencies.TryGetValue(name, out result)) return result;
            Assembly owner = name == "Mono.Cecil" || name == "TerrariaAssist" ? Assembly.GetExecutingAssembly() : Game;
            if (owner != null)
            {
                string resource = owner.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(name + ".dll", StringComparison.OrdinalIgnoreCase));
                if (resource != null)
                {
                    using (Stream input = owner.GetManifestResourceStream(resource))
                    using (MemoryStream bytes = new MemoryStream())
                    {
                        input.CopyTo(bytes);
                        result = Assembly.Load(bytes.ToArray());
                    }
                    Dependencies[name] = result;
                    return result;
                }
            }
            string file = Path.Combine(GameDirectory, name + ".dll");
            if (File.Exists(file)) return Assembly.LoadFrom(file);
            return null;
        }
    }
}

internal static class MemoryPatch
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static byte[] Build(byte[] original, string gameDirectory, bool isolatedProfile)
    {
        DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(gameDirectory);
        using (ModuleDefinition module = ModuleDefinition.ReadModule(new MemoryStream(original), new ReaderParameters { AssemblyResolver = resolver }))
        using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("RecoveryTemplates.dll"))
        using (ModuleDefinition templates = ModuleDefinition.ReadModule(source))
        using (Stream assistSource = Assembly.GetExecutingAssembly().GetManifestResourceStream("TerrariaAssist.dll"))
        using (ModuleDefinition assists = ModuleDefinition.ReadModule(assistSource))
        {
            TypeDefinition runtime = assists.GetType("TerrariaAssist.Runtime");
            Func<string, MethodReference> hook = name => module.ImportReference(runtime.Methods.Single(m => m.Name == name));
            TypeDefinition hit = module.GetType("Terraria.HitTile");
            TypeDefinition hitObject = hit.NestedTypes.Single(t => t.Name == "HitTileObject");
            TypeDefinition player = module.GetType("Terraria.Player");
            MethodDefinition addDamage = hitObject.Methods.Single(m => m.Name == "AddDamage");
            FieldDefinition lifetime = hitObject.Fields.Single(f => f.Name == "timeToLive");
            Instruction setLifetime = addDamage.Body.Instructions.Single(i => i.OpCode == OpCodes.Stfld && ((FieldReference)i.Operand).FullName == lifetime.FullName);
            if (setLifetime.Previous.OpCode != OpCodes.Ldc_I4_S || Convert.ToInt32(setLifetime.Previous.Operand) != 60)
                throw new InvalidOperationException("原版挖掘计时逻辑与预期不符，未加载补丁。");
            setLifetime.Previous.OpCode = OpCodes.Call;
            setLifetime.Previous.Operand = hook("RecoveryLifetime");

            MethodDefinition prune = hit.Methods.Single(m => m.Name == "Prune" && m.IsStatic);
            MethodDefinition vanillaPrune = new MethodDefinition("BlockRecovery_VanillaPrune", Mono.Cecil.MethodAttributes.Private | Mono.Cecil.MethodAttributes.Static, module.TypeSystem.Boolean);
            vanillaPrune.Parameters.Add(new ParameterDefinition("hit", Mono.Cecil.ParameterAttributes.None, new ByReferenceType(hitObject)));
            hit.Methods.Add(vanillaPrune);
            CopyBody(module, prune, vanillaPrune);
            TypeDefinition template = templates.GetType("RecoveryTemplates");
            CopyBody(module, template.Methods.Single(m => m.Name == "Validate"), prune);
            Instruction validationStart = prune.Body.Instructions[0];
            Prepend(prune, Instruction.Create(OpCodes.Call, hook("IsRecoveryEnabled")), Instruction.Create(OpCodes.Brtrue, validationStart),
                Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Call, vanillaPrune), Instruction.Create(OpCodes.Ret));
            MethodDefinition tick = new MethodDefinition("BlockRecovery_Tick", Mono.Cecil.MethodAttributes.Public | Mono.Cecil.MethodAttributes.Static, module.TypeSystem.Void);
            tick.Parameters.Add(new ParameterDefinition("hit", Mono.Cecil.ParameterAttributes.None, hit));
            hit.Methods.Add(tick);
            FieldDefinition dirty=new FieldDefinition("BlockRecovery_HasDamage",Mono.Cecil.FieldAttributes.Private,module.TypeSystem.Boolean);
            hit.Fields.Add(dirty);
            MethodDefinition worker=new MethodDefinition("BlockRecovery_Work",Mono.Cecil.MethodAttributes.Private|Mono.Cecil.MethodAttributes.Static,module.TypeSystem.Boolean);
            worker.Parameters.Add(new ParameterDefinition("hit",Mono.Cecil.ParameterAttributes.None,hit));
            worker.Parameters.Add(new ParameterDefinition("order",Mono.Cecil.ParameterAttributes.None,new ArrayType(module.TypeSystem.Int32)));
            hit.Methods.Add(worker);CopyBody(module,template.Methods.Single(m=>m.Name=="Tick"),worker);
            tick.Body=new Mono.Cecil.Cil.MethodBody(tick){MaxStackSize=4};
            var tickIl=tick.Body.GetILProcessor();var tickReturn=Instruction.Create(OpCodes.Ret);
            tickIl.Append(Instruction.Create(OpCodes.Call,hook("IsRecoveryEnabled")));tickIl.Append(Instruction.Create(OpCodes.Brfalse,tickReturn));
            tickIl.Append(Instruction.Create(OpCodes.Ldarg_0));tickIl.Append(Instruction.Create(OpCodes.Brfalse,tickReturn));
            tickIl.Append(Instruction.Create(OpCodes.Ldarg_0));tickIl.Append(Instruction.Create(OpCodes.Ldfld,dirty));tickIl.Append(Instruction.Create(OpCodes.Brfalse,tickReturn));
            tickIl.Append(Instruction.Create(OpCodes.Ldarg_0));tickIl.Append(Instruction.Create(OpCodes.Ldarg_0));
            tickIl.Append(Instruction.Create(OpCodes.Ldarg_0));tickIl.Append(Instruction.Create(OpCodes.Ldfld,hit.Fields.Single(f=>f.Name=="order")));
            tickIl.Append(Instruction.Create(OpCodes.Call,worker));tickIl.Append(Instruction.Create(OpCodes.Stfld,dirty));tickIl.Append(tickReturn);
            MethodDefinition trackDamage=hit.Methods.Single(m=>m.Name=="AddDamage");
            Instruction sortCall=trackDamage.Body.Instructions.Single(i=>i.OpCode==OpCodes.Call && i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="SortSlots");
            var trackIl=trackDamage.Body.GetILProcessor();
            var loadHit=Instruction.Create(OpCodes.Ldarg_0);var setDirty=Instruction.Create(OpCodes.Ldc_I4_1);
            trackIl.InsertAfter(sortCall,loadHit);trackIl.InsertAfter(loadHit,setDirty);trackIl.InsertAfter(setDirty,Instruction.Create(OpCodes.Stfld,dirty));

            MethodDefinition update = player.Methods.Single(m => m.Name == "Update" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.Int32");
            FieldDefinition hitField = player.Fields.Single(f => f.Name == "hitTile");
            ILProcessor il = update.Body.GetILProcessor();
            Instruction start = update.Body.Instructions[0];
            il.InsertBefore(start, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(start, il.Create(OpCodes.Ldfld, hitField));
            il.InsertBefore(start, il.Create(OpCodes.Call, tick));
            TypeDefinition main = module.GetType("Terraria.Main");
            var anglerQuest = main.Methods.Single(m => m.Name == "NPCChatText_DoAnglerQuest");
            Prepend(anglerQuest, Instruction.Create(OpCodes.Call, hook("PrepareAnglerQuest")));
            var anglerService = anglerQuest.Body.Instructions.Single(i => i.OpCode == OpCodes.Call &&
                i.Operand is MethodReference && ((MethodReference)i.Operand).Name == "HandleAnglerService");
            anglerQuest.Body.GetILProcessor().InsertAfter(anglerService, Instruction.Create(OpCodes.Call, hook("AfterAnglerQuestTurnIn")));
            WidenBranches(anglerQuest);
            var collectFromChests = module.GetType("Terraria.Recipe").Methods.Single(m => m.Name == "CollectItemsFromChests");
            var stackToChests = module.GetType("Terraria.GameContent.QuickStacking").Methods.Single(m =>
                m.Name == "QuickStackToNearbyChests" && m.Parameters.Count == 3);
            foreach (var method in new[] { collectFromChests, stackToChests })
            {
                var range = method.Body.Instructions.Single(i => i.OpCode == OpCodes.Call &&
                    i.Operand is MethodReference && ((MethodReference)i.Operand).DeclaringType.FullName == "Terraria.GameContent.NearbyChests" &&
                    ((MethodReference)i.Operand).Name == "GetChestsInRangeOf").Previous;
                if (range.OpCode != OpCodes.Ldc_R4 || (float)range.Operand != 0f)
                    throw new InvalidOperationException("Unexpected nearby chest range in " + method.FullName);
                range.OpCode = OpCodes.Call;
                range.Operand = hook("NearbyChestRange");
                WidenBranches(method);
            }
            var tileInteractions = player.Methods.Single(m => m.Name == "LookForTileInteractions");
            var openStorageRange = player.Methods.Single(m => m.Name == "IsInInteractionRangeToMultiTileHitbox");
            foreach (var method in new[] { tileInteractions, openStorageRange })
            {
                var tileRangeCall = method.Body.Instructions.Single(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "IsInTileInteractionRange");
                tileRangeCall.OpCode = OpCodes.Call;
                tileRangeCall.Operand = hook("IsInRightClickTileRange");
            }
            var smartFlag = tileInteractions.Body.Instructions.Single(i => i.OpCode == OpCodes.Ldsfld &&
                ((FieldReference)i.Operand).Name == "SmartInteractShowingGenuine");
            var tileIl = tileInteractions.Body.GetILProcessor();
            var interactingPlayer = Instruction.Create(OpCodes.Ldarg_0);
            tileIl.InsertAfter(smartFlag, interactingPlayer);
            tileIl.InsertAfter(interactingPlayer, Instruction.Create(OpCodes.Call, hook("UseSmartTileInteraction")));
            WidenBranches(tileInteractions);
            var npcHover = main.Methods.Single(m => m.Name == "HoverOverNPCs");
            var hoverRange = npcHover.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "GetWorldRegion");
            hoverRange.Operand = hook("GetRightClickWorldRegion");
            var playerUpdateForNpcRange = player.Methods.Single(m => m.Name == "Update" && m.Parameters.Count == 1);
            var worldRangeCalls = playerUpdateForNpcRange.Body.Instructions.Where(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "GetWorldRegion").ToArray();
            if (worldRangeCalls.Length != 2) throw new InvalidOperationException("Unexpected player conversation range layout.");
            // The first range check keeps NPC dialogue open; the second belongs to signs.
            worldRangeCalls[0].Operand = hook("GetRightClickWorldRegion");
            var horizontalMovement = playerUpdateForNpcRange.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "HorizontalMovement");
            var movementIl = playerUpdateForNpcRange.Body.GetILProcessor();
            movementIl.InsertBefore(horizontalMovement, Instruction.Create(OpCodes.Dup));
            movementIl.InsertBefore(horizontalMovement, Instruction.Create(OpCodes.Call, hook("BeforeMoonLordMovement")));
            WidenBranches(playerUpdateForNpcRange);
            var hurt = player.Methods.Single(m => m.Name == "Hurt" && m.Parameters.Count == 8);
            var addHurtDamage = hurt.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "AddDamage");
            var hurtIl = hurt.Body.GetILProcessor();
            hurtIl.InsertBefore(addHurtDamage,Instruction.Create(OpCodes.Dup));
            hurtIl.InsertBefore(addHurtDamage,Instruction.Create(OpCodes.Ldarg_0));
            hurtIl.InsertBefore(addHurtDamage,Instruction.Create(OpCodes.Ldarg_1));
            hurtIl.InsertBefore(addHurtDamage,Instruction.Create(OpCodes.Call,hook("RecordMoonLordDamage")));
            WidenBranches(hurt);
            TypeDefinition program = module.GetType("Terraria.Program");
            Prepend(program.Methods.Single(m => m.Name == "RunGame"), Instruction.Create(OpCodes.Call, hook("Initialize")));
            AtReturns(main.Methods.Single(m => m.Name == "DoUpdate_HandleInput"), () => new[] { Instruction.Create(OpCodes.Call, hook("AfterInput")) });
            MethodDefinition itemCheck = player.Methods.Single(m => m.Name == "ItemCheck");
            AtReturns(itemCheck, () => new[] { Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Call, hook("AfterItemCheck")) });
            Prepend(itemCheck, Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Call, hook("BeforeItemCheck")));
            var npcChase = module.GetType("Terraria.NPC").Methods.Single(m => m.Name == "CanBeChasedBy");
            var chaseStart = npcChase.Body.Instructions[0];
            Prepend(npcChase, Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldarg_1),
                Instruction.Create(OpCodes.Call, hook("BlockLostGirlSummonChase")), Instruction.Create(OpCodes.Brfalse, chaseStart),
                Instruction.Create(OpCodes.Ldc_I4_0), Instruction.Create(OpCodes.Ret));
            var npcHit = player.Methods.Single(m => m.Name == "CanNPCBeHitByPlayerOrPlayerProjectile");
            var hitStart = npcHit.Body.Instructions[0];
            Prepend(npcHit, Instruction.Create(OpCodes.Ldarg_1), Instruction.Create(OpCodes.Ldarg_2),
                Instruction.Create(OpCodes.Call, hook("BlockLostGirlSummonHit")), Instruction.Create(OpCodes.Brfalse, hitStart),
                Instruction.Create(OpCodes.Ldc_I4_0), Instruction.Create(OpCodes.Ret));
            foreach (string methodName in new[] { "MinionNPCTargetAim", "UpdateMinionTarget" })
            {
                var markTarget = player.Methods.Single(m => m.Name == methodName);
                var markCall = markTarget.Body.Instructions.Single(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "CanBeChasedBy");
                markCall.OpCode = OpCodes.Call;
                markCall.Operand = hook("CanMarkSummonTarget");
            }
            var eelBlast = module.GetType("Terraria.GameContent.Items.WhipTagEffect_ElectricEel")
                .Methods.Single(m => m.Name == "CreateLightningBlast");
            var eelTarget = eelBlast.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "CanBeChasedBy");
            if (eelTarget.Previous.OpCode != OpCodes.Ldc_I4_0 || eelTarget.Previous.Previous.OpCode != OpCodes.Ldnull)
                throw new InvalidOperationException("Unexpected Electric Eel chain targeting layout.");
            eelTarget.Previous.Previous.OpCode = OpCodes.Ldarg_0;
            eelTarget.OpCode = OpCodes.Call;
            eelTarget.Operand = hook("CanMarkSummonTarget");
            var quickHeal=player.Methods.Single(m=>m.Name=="QuickHeal");
            Prepend(quickHeal,Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Call,hook("ClearHealingPotionCooldown")));WidenBranches(quickHeal);
            var potionCanUse=player.Methods.Single(m=>m.Name=="ItemCheck_CheckCanUse_Inner");
            Prepend(potionCanUse,Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Call,hook("HealingPotionUseCheck")));WidenBranches(potionCanUse);
            var potionDelay=player.Methods.Single(m=>m.Name=="ApplyPotionDelay");
            AtReturns(potionDelay,()=>new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Call,hook("HealingPotionUseCheck"))});WidenBranches(potionDelay);
            foreach(var timing in player.Methods.Where(m=>m.Name=="ApplyItemTime" || m.Name=="ApplyItemAnimation"))
            {AtReturns(timing,()=>new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Call,hook("FastFishingItemTiming"))});WidenBranches(timing);}
            var projectileUpdate=module.GetType("Terraria.Projectile").Methods.Single(m=>m.Name=="Update");
            var extraUpdates=projectileUpdate.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldfld && i.Operand is FieldReference && ((FieldReference)i.Operand).Name=="extraUpdates" && i.Next.OpCode==OpCodes.Stfld && ((FieldReference)i.Next.Operand).Name=="numUpdates");
            var flightLoad=Instruction.Create(OpCodes.Ldarg_0);projectileUpdate.Body.GetILProcessor().InsertAfter(extraUpdates,flightLoad);
            projectileUpdate.Body.GetILProcessor().InsertAfter(flightLoad,Instruction.Create(OpCodes.Call,hook("FastFishingFlightUpdates")));WidenBranches(projectileUpdate);
            var bobberAI=module.GetType("Terraria.Projectile").Methods.Single(m=>m.Name=="AI_061_FishingBobber");
            var stableGate=bobberAI.Body.Instructions.Single(i=>(i.OpCode==OpCodes.Brfalse || i.OpCode==OpCodes.Brfalse_S) && i.Operand==bobberAI.Body.Instructions.Last() && i.Previous.Operand is VariableDefinition && ((VariableDefinition)i.Previous.Operand).VariableType.MetadataType==MetadataType.Boolean);
            var stableTarget=(Instruction)stableGate.Operand;stableGate.OpCode=OpCodes.Ldarg_0;stableGate.Operand=null;
            var stableCall=Instruction.Create(OpCodes.Call,hook("FastFishingCanCheck"));bobberAI.Body.GetILProcessor().InsertAfter(stableGate,stableCall);
            bobberAI.Body.GetILProcessor().InsertAfter(stableCall,Instruction.Create(OpCodes.Brfalse,stableTarget));
            var waitThreshold=bobberAI.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldc_R4 && Convert.ToSingle(i.Operand)==660f);
            waitThreshold.OpCode=OpCodes.Ldarg_0;waitThreshold.Operand=null;
            bobberAI.Body.GetILProcessor().InsertAfter(waitThreshold,Instruction.Create(OpCodes.Call,hook("FastFishingWaitThreshold")));
            var fishingCheck=bobberAI.Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="FishingCheck");
            fishingCheck.OpCode=OpCodes.Call;fishingCheck.Operand=hook("FastFishingCheck");
            var nativeFishingCheck=module.GetType("Terraria.Projectile").Methods.Single(m=>m.Name=="FishingCheck");
            var buildFishingContext=nativeFishingCheck.Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="TryBuildFishingContext");
            nativeFishingCheck.Body.GetILProcessor().InsertAfter(buildFishingContext,Instruction.Create(OpCodes.Call,hook("ObserveFishingContext")));WidenBranches(nativeFishingCheck);
            AtReturns(bobberAI,()=>new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Call,hook("FinishFastFishingReturn"))});WidenBranches(bobberAI);
            MethodDefinition dropCoins=player.Methods.Single(m=>m.Name=="DropCoins");
            Instruction coinsStart=dropCoins.Body.Instructions[0];
            Prepend(dropCoins,Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Call,hook("ProtectDeath")),
                Instruction.Create(OpCodes.Brfalse,coinsStart),Instruction.Create(OpCodes.Ldc_I8,0L),Instruction.Create(OpCodes.Ret));
            var deathGuards=new[]{"DropItems","HardcoreDeathPenalty","KillMeForGood","DropTombstone"}.Select(n=>player.Methods.Single(m=>m.Name==n)).ToArray();
            foreach(var method in deathGuards)
            {
                Instruction originalStart=method.Body.Instructions[0];
                Prepend(method,Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Call,hook("ProtectDeath")),
                    Instruction.Create(OpCodes.Brfalse,originalStart),Instruction.Create(OpCodes.Ret));
                WidenBranches(method);
            }
            MethodDefinition updateDead=player.Methods.Single(m=>m.Name=="UpdateDead");
            Instruction difficultyRead=updateDead.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldfld && i.Operand is FieldReference && ((FieldReference)i.Operand).Name=="difficulty");
            difficultyRead.OpCode=OpCodes.Call;difficultyRead.Operand=hook("DeathDifficulty");
            MethodDefinition kill=player.Methods.Single(m=>m.Name=="KillMe");
            AtReturns(kill,()=>new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Call,hook("AfterDeath"))});
            MethodDefinition grabRange=player.Methods.Single(m=>m.Name=="GetItemGrabRange" && m.Parameters[0].ParameterType.FullName=="Terraria.WorldItem");
            AtReturns(grabRange,()=>new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Call,hook("ScreenGrabRange"))});
            MethodDefinition grabItems=player.Methods.Single(m=>m.Name=="GrabItems");
            Prepend(grabItems,Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Call,hook("BeginLootScan")));
            WithFinally(grabItems,hook("EndLootScan"));WidenBranches(grabItems);
            var pullMethods=player.Methods.Where(m=>m.Name=="PullItem_Common" || m.Name=="PullItem_Pickup").ToArray();
            foreach(var pull in pullMethods)
            {AtReturns(pull,()=>new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Call,hook("BoostScreenPull"))});WidenBranches(pull);}
            MethodDefinition newItem=module.GetType("Terraria.Item").Methods.Single(m=>m.Name=="NewItem" && m.Parameters.Count==9 && m.Parameters[1].ParameterType.FullName=="Microsoft.Xna.Framework.Vector2");
            AtReturns(newItem,()=>new[]{Instruction.Create(OpCodes.Call,hook("GatherVeinDrop"))});WidenBranches(newItem);
            MethodDefinition treeDrops=module.GetType("Terraria.WorldGen").Methods.Single(m=>m.Name=="KillTile_GetItemDrops");
            AtReturns(treeDrops,()=>new[]{Instruction.Create(OpCodes.Ldarg_2),Instruction.Create(OpCodes.Ldarg_3),Instruction.Create(OpCodes.Ldind_I4),Instruction.Create(OpCodes.Ldarg,treeDrops.Parameters[4]),Instruction.Create(OpCodes.Call,hook("MultiplyTreeWood")),
                Instruction.Create(OpCodes.Ldarg_2),Instruction.Create(OpCodes.Ldarg,treeDrops.Parameters[5]),Instruction.Create(OpCodes.Ldind_I4),Instruction.Create(OpCodes.Ldarg,treeDrops.Parameters[6]),Instruction.Create(OpCodes.Call,hook("MultiplyTreeWood"))});
            WidenBranches(treeDrops);
            MethodDefinition setupShop=module.GetType("Terraria.Chest").Methods.Single(m=>m.Name=="SetupShop");
            AtReturns(setupShop,()=>new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Call,hook("AddMerchantWoods"))});WidenBranches(setupShop);
            TypeDefinition itemSlotType=module.GetType("Terraria.UI.ItemSlot");
            MethodDefinition shopSlot=itemSlotType.Methods.Single(m=>m.Name=="HandleShopSlot");
            Instruction shopStart=shopSlot.Body.Instructions[0];
            Prepend(shopSlot,Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Ldarg_2),Instruction.Create(OpCodes.Ldarg_3),Instruction.Create(OpCodes.Call,hook("TryBuyWoodBundle")),Instruction.Create(OpCodes.Brfalse,shopStart),Instruction.Create(OpCodes.Ret));WidenBranches(shopSlot);
            MethodDefinition displayStack=itemSlotType.Methods.Single(m=>m.Name=="EstimateDisplayStack");
            AtReturns(displayStack,()=>new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Call,hook("WoodBundleDisplayCount"))});WidenBranches(displayStack);
            MethodDefinition gamepadSlot=itemSlotType.Methods.Single(m=>m.Name=="GetGamepadPointForSlot");
            AtReturns(gamepadSlot,()=>new[]{Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Ldarg_2),Instruction.Create(OpCodes.Call,hook("WoodShopGamepadPoint"))});WidenBranches(gamepadSlot);
            MethodDefinition shopPrice=player.Methods.Single(m=>m.Name=="GetItemExpectedPrice");
            AtReturns(shopPrice,()=>new[]{Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Ldarg_2),Instruction.Create(OpCodes.Ldarg_3),Instruction.Create(OpCodes.Call,hook("PriceWoodBundle"))});WidenBranches(shopPrice);
            MethodDefinition pick = player.Methods.Single(m => m.Name == "PickTile");
            VariableDefinition originalOre = new VariableDefinition(module.TypeSystem.Int32);
            pick.Body.Variables.Add(originalOre); pick.Body.InitLocals = true;
            AtReturns(pick, () => new[] { Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldarg_1), Instruction.Create(OpCodes.Ldarg_2),
                Instruction.Create(OpCodes.Ldarg_3), Instruction.Create(OpCodes.Ldloc, originalOre), Instruction.Create(OpCodes.Call, hook("AfterPick")) });
            Prepend(pick, Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldarg_1), Instruction.Create(OpCodes.Ldarg_2),
                Instruction.Create(OpCodes.Ldarg_3), Instruction.Create(OpCodes.Call, hook("BeforePick")), Instruction.Create(OpCodes.Stloc, originalOre));
            WithFinally(pick,hook("CancelVeinDropCapture"));
            MethodDefinition determineDamage=player.Methods.Single(m=>m.Name=="PickTile_DetermineDamage");
            AtReturns(determineDamage,()=>new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldarg,determineDamage.Parameters[6]),Instruction.Create(OpCodes.Ldind_I4),Instruction.Create(OpCodes.Call,hook("RecordVeinDamage"))});WidenBranches(determineDamage);
            MethodDefinition options = module.GetType("Terraria.IngameOptions").Methods.Single(m => m.Name == "Draw");
            AddNativeIngameRow(options,hook("NativeIngameRow"));
            Instruction optionsStart = options.Body.Instructions[0];
            Prepend(options, Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldarg_1), Instruction.Create(OpCodes.Call, hook("DrawOptionsPrefix")),
                Instruction.Create(OpCodes.Brfalse, optionsStart), Instruction.Create(OpCodes.Ret));
            MethodDefinition menu = main.Methods.Single(m => m.Name == "DrawMenu");
            AddNativeSettingsRow(menu, hook("NativeSettingsRow"));
            Instruction menuStart = menu.Body.Instructions[0];
            Prepend(menu, Instruction.Create(OpCodes.Call, hook("DrawMenuPrefix")), Instruction.Create(OpCodes.Brfalse, menuStart), Instruction.Create(OpCodes.Ret));
            AtReturns(main.Methods.Single(m => m.Name == "DrawInventory"), () => new[] { Instruction.Create(OpCodes.Call, hook("DrawReforgeControls")) });
            var inventoryCode=main.Methods.Single(m=>m.Name=="DrawInventory").Body.Instructions;
            Instruction merchantHandle=inventoryCode.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).DeclaringType.FullName=="Terraria.UI.ItemSlot"
                && ((MethodReference)i.Operand).Name=="Handle" && inventoryCode.Skip(Math.Max(0,inventoryCode.IndexOf(i)-5)).Take(5).Any(p=>p.OpCode==OpCodes.Ldc_I4_S && Convert.ToInt32(p.Operand)==15));
            int merchantOffset=inventoryCode.IndexOf(merchantHandle);
            Instruction shopRows=inventoryCode.Skip(merchantOffset).Take(40).Single(i=>i.OpCode==OpCodes.Ldc_I4_4);
            shopRows.OpCode=OpCodes.Call;shopRows.Operand=hook("MerchantShopRows");
            Instruction shopHeight=inventoryCode.Take(merchantOffset).Reverse().First(i=>i.OpCode==OpCodes.Ldc_R4 && Convert.ToSingle(i.Operand)==224f);
            shopHeight.OpCode=OpCodes.Call;shopHeight.Operand=hook("MerchantShopHeight");
            MethodDefinition drawMap=main.Methods.Single(m=>m.Name=="DrawMap");
            var drawNpcMapIcons=main.Methods.Single(m=>m.Name=="DrawNPCMapIcons");
            var npcIconCode=drawNpcMapIcons.Body.Instructions;
            var checkNpcActive=npcIconCode.First(i=>i.OpCode==OpCodes.Ldfld && ((FieldReference)i.Operand).Name=="active");
            var advanceNpc=npcIconCode.Single(i=>i.OpCode==OpCodes.Ldloc_0 && i.Next.OpCode==OpCodes.Ldc_I4_1 &&
                i.Next.Next.OpCode==OpCodes.Add && i.Next.Next.Next.OpCode==OpCodes.Stloc_0);
            if(checkNpcActive.Previous.OpCode!=OpCodes.Ldelem_Ref)
                throw new InvalidOperationException("Unexpected fullscreen NPC map loop layout.");
            var npcIconIl=drawNpcMapIcons.Body.GetILProcessor();
            // Keep the loaded NPC for the original active check, or skip its portrait and tooltip together.
            npcIconIl.InsertBefore(checkNpcActive,Instruction.Create(OpCodes.Dup));
            npcIconIl.InsertBefore(checkNpcActive,Instruction.Create(OpCodes.Call,hook("HideFullscreenNpcHead")));
            npcIconIl.InsertBefore(checkNpcActive,Instruction.Create(OpCodes.Brfalse,checkNpcActive));
            npcIconIl.InsertBefore(checkNpcActive,Instruction.Create(OpCodes.Pop));
            npcIconIl.InsertBefore(checkNpcActive,Instruction.Create(OpCodes.Br,advanceNpc));
            WidenBranches(drawNpcMapIcons);
            var mapIconCalls=drawMap.Body.Instructions.Where(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).DeclaringType.FullName=="Terraria.Map.MapIconOverlay" && ((MethodReference)i.Operand).Name=="Draw").ToArray();
            if(mapIconCalls.Length!=3)throw new InvalidOperationException("Unexpected minimap icon count: "+mapIconCalls.Length);
            var mapTextInstruction=mapIconCalls[0].Previous;
            var mapText=mapTextInstruction.Operand as VariableDefinition;
            if(mapText==null)throw new InvalidOperationException("Unexpected minimap text instruction: "+mapTextInstruction);
            foreach(var call in mapIconCalls){call.OpCode=OpCodes.Call;call.Operand=hook("DrawMapIconsWithTeleport");}
            Instruction restoreMouse=drawMap.Body.Instructions.Last(i=>i.OpCode==OpCodes.Stsfld && i.Operand is FieldReference && ((FieldReference)i.Operand).Name=="mouseX").Previous;
            if(!(restoreMouse.Operand is VariableDefinition))throw new InvalidOperationException("Unexpected minimap mouse restore layout");
            var originalMouseLoad=Instruction.Create(restoreMouse.OpCode,(VariableDefinition)restoreMouse.Operand);
            restoreMouse.OpCode=OpCodes.Ldloca;restoreMouse.Operand=mapText;
            var mapIl=drawMap.Body.GetILProcessor();var finishMini=Instruction.Create(OpCodes.Call,hook("CompleteMinimapTeleport"));
            mapIl.InsertAfter(restoreMouse,finishMini);mapIl.InsertAfter(finishMini,originalMouseLoad);WidenBranches(drawMap);
            foreach(string name in new[]{"DrawTiles","DrawBlack"})
            {
                var method=main.Methods.Single(m=>m.Name==name);var originalStart=method.Body.Instructions[0];
                var argument=method.Parameters.Single(p=>p.Name=="intoRenderTargets");
                Prepend(method,Instruction.Create(OpCodes.Ldarg,argument),Instruction.Create(OpCodes.Call,hook("SkipWallViewTiles")),Instruction.Create(OpCodes.Brfalse,originalStart),Instruction.Create(OpCodes.Ret));WidenBranches(method);
            }
            foreach(var method in new[]{main.Methods.Single(m=>m.Name=="DrawTileEntities"),hit.Methods.Single(m=>m.Name=="DrawFreshAnimations")})
            {var originalStart=method.Body.Instructions[0];Prepend(method,Instruction.Create(OpCodes.Call,hook("WallViewActive")),Instruction.Create(OpCodes.Brfalse,originalStart),Instruction.Create(OpCodes.Ret));WidenBranches(method);}
            foreach(string name in new[]{"DoDraw_Tiles_Solid","DoDraw_Tiles_NonSolid"})
            {
                var method=main.Methods.Single(m=>m.Name==name);
                var draw=method.Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).DeclaringType.FullName=="Microsoft.Xna.Framework.Graphics.SpriteBatch" && ((MethodReference)i.Operand).Name=="Draw");
                draw.OpCode=OpCodes.Call;draw.Operand=hook("DrawVisibleTileLayer");
            }
            var wallScene=main.Methods.Single(m=>m.Name=="DoDraw_WallsAndBlacks");
            var direct=wallScene.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldsfld && ((FieldReference)i.Operand).Name=="drawToScreen");
            wallScene.Body.GetILProcessor().InsertAfter(direct,Instruction.Create(OpCodes.Call,hook("ForceDirectWallView")));WidenBranches(wallScene);
            var drawWalls=main.Methods.Single(m=>m.Name=="DrawWalls");
            Prepend(drawWalls,Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Call,hook("BeginWallViewDraw")));
            WithFinally(drawWalls,hook("EndWallViewDraw"));WidenBranches(drawWalls);
            var wallDrawing=module.GetType("Terraria.GameContent.Drawing.WallDrawing");var fullWall=wallDrawing.Methods.Single(m=>m.Name=="FullTile");
            var fullStart=fullWall.Body.Instructions[0];Prepend(fullWall,Instruction.Create(OpCodes.Call,hook("RevealWallView")),Instruction.Create(OpCodes.Brfalse,fullStart),Instruction.Create(OpCodes.Ldc_I4_0),Instruction.Create(OpCodes.Ret));WidenBranches(fullWall);
            var wallBounds=wallDrawing.Methods.Single(m=>m.Name=="DrawWalls").Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).DeclaringType.FullName=="Terraria.GameContent.Drawing.TileDrawing" && ((MethodReference)i.Operand).Name=="GetScreenDrawArea");
            wallBounds.OpCode=OpCodes.Call;wallBounds.Operand=hook("WallViewScreenDrawArea");
            foreach(var instruction in wallDrawing.Methods.Single(m=>m.Name=="DrawWalls").Body.Instructions)
            {
                var called=instruction.Operand as MethodReference;if(called==null || called.DeclaringType.FullName!="Terraria.Lighting")continue;
                if(called.Name=="GetColor"){instruction.OpCode=OpCodes.Call;instruction.Operand=hook("WallViewColor");}
                if(called.Name=="GetCornerColors"){instruction.OpCode=OpCodes.Call;instruction.Operand=hook("WallViewCornerColors");}
            }
            foreach(string name in new[]{"KillWall_PlaySounds","KillWall_MakeWallDust"})
            {var method=module.GetType("Terraria.WorldGen").Methods.Single(m=>m.Name==name);var originalStart=method.Body.Instructions[0];Prepend(method,Instruction.Create(OpCodes.Call,hook("IsAreaWallEdit")),Instruction.Create(OpCodes.Brfalse,originalStart),Instruction.Create(OpCodes.Ret));WidenBranches(method);}
            var drawCursorLayer=main.Methods.Single(m=>m.Name=="DrawInterface_36_Cursor");
            Prepend(drawCursorLayer,Instruction.Create(OpCodes.Call,hook("DrawAreaWallOverlay")),Instruction.Create(OpCodes.Call,hook("DrawWorldTeleportNotice")));
            var startCursorBatch=drawCursorLayer.Body.Instructions.Single(i=>i.Operand is MethodReference &&
                ((MethodReference)i.Operand).DeclaringType.Name=="SpriteBatch" && ((MethodReference)i.Operand).Name=="Begin");
            var vanillaCursor=startCursorBatch.Next;
            var cursorIl=drawCursorLayer.Body.GetILProcessor();
            cursorIl.InsertBefore(vanillaCursor,Instruction.Create(OpCodes.Call,hook("DrawMoonLordAimCursor")));
            cursorIl.InsertBefore(vanillaCursor,Instruction.Create(OpCodes.Brfalse,vanillaCursor));
            cursorIl.InsertBefore(vanillaCursor,Instruction.Create(OpCodes.Ret));
            WidenBranches(drawCursorLayer);
            var drawDebugLayer=main.Methods.Single(m=>m.Name=="DrawInterface_37_DebugStuff");
            Prepend(drawDebugLayer,Instruction.Create(OpCodes.Call,hook("DrawNymphHud")));
            foreach (MethodDefinition method in new[] { addDamage, trackDamage, prune, tick, worker, update, updateDead, kill, dropCoins, grabRange, pick, itemCheck, options, menu,
                main.Methods.Single(m => m.Name == "DrawInventory"), main.Methods.Single(m => m.Name == "DoUpdate_HandleInput"), program.Methods.Single(m => m.Name == "RunGame") })
                WidenBranches(method);
            if (isolatedProfile) DisableProfileSync(module);
            Launcher.Log("Patches: active-only block recovery, auto/fast fishing with native catch rules, budgeted weapon/accessory reforging, bounded same-type ore/terrain mining with exception-safe drop capture, tenfold tree wood, fixed merchant wood bundles and three bait grades, souls of light and guide voodoo dolls, cached viewport item/coin pickup, death protection with hardcore respawn, fullscreen/minimap/world right-click teleport with client section loading, wall inspection view and confirmed rectangular wall editing, rescue NPC map markers and native map reveal, settings UI with in-game cursor.");
            using (MemoryStream output = new MemoryStream())
            {
                module.Write(output);
                byte[] result=output.ToArray();
#if ASSIST_TESTS
                PatchAudit.Verify(original,result,isolatedProfile);
#endif
                return result;
            }
        }
    }

    private static void DisableProfileSync(ModuleDefinition module)
    {
        // Keep Steam startup and ownership checks. Leave optional services that
        // read or write account data out of the local test profile.
        var loadSteam = module.GetType("Terraria.Social.SocialAPI").Methods.Single(m => m.Name == "LoadSteam");
        foreach (string service in new[] { "Cloud", "Achievements", "Workshop" })
        {
            var store = loadSteam.Body.Instructions.Single(i => i.OpCode == OpCodes.Stsfld &&
                ((FieldReference)i.Operand).Name == service);
            var load = store.Previous.Operand as GenericInstanceMethod;
            if (store.Previous.OpCode != OpCodes.Call || load == null || load.Name != "LoadModule" ||
                load.Parameters.Count != 0 || load.GenericArguments.Single().Name != service + "SocialModule")
                throw new InvalidOperationException("Unexpected Steam test profile initializer: " + service);
            store.Previous.OpCode = OpCodes.Ldnull;
            store.Previous.Operand = null;
        }
        Launcher.Log("Isolated profile: Steam Cloud, Steam achievements and Workshop are disabled.");
    }

    private static void AddNativeSettingsRow(MethodDefinition menu, MethodReference hook)
    {
        var instructions=menu.Body.Instructions;
        Instruction marker=instructions.Single(i=>i.OpCode==OpCodes.Ldsfld && ((FieldReference)i.Operand).Name=="menuMode"
            && i.Next.OpCode==OpCodes.Ldc_I4_S && Convert.ToInt32(i.Next.Operand)==11);
        Instruction blockStart=marker.Next.Next.Next;
        Instruction blockEnd=(Instruction)marker.Next.Next.Operand;
        var block=instructions.Skip(instructions.IndexOf(blockStart)).Take(instructions.IndexOf(blockEnd)-instructions.IndexOf(blockStart)).ToArray();
        Instruction count=block.First(i=>i.OpCode==OpCodes.Ldc_I4_8);
        count.OpCode=OpCodes.Ldc_I4;count.Operand=9;
        Instruction returnLabel=block.Single(i=>i.OpCode==OpCodes.Ldsfld && i.Operand is FieldReference && ((FieldReference)i.Operand).FullName.Contains("Terraria.Lang::menu") && i.Next.OpCode==OpCodes.Ldc_I4_5);
        Instruction arrayLoad=returnLabel.Previous.Previous;
        VariableDefinition labels=(VariableDefinition)arrayLoad.Operand;
        VariableDefinition row=(VariableDefinition)returnLabel.Previous.Operand;
        // Preserve branch targets that enter the existing Return row.
        Instruction first=Instruction.Create(arrayLoad.OpCode,labels);
        var il=menu.Body.GetILProcessor();il.InsertAfter(arrayLoad,first);
        arrayLoad.OpCode=OpCodes.Ldarg_0;arrayLoad.Operand=null;
        il.InsertBefore(first,Instruction.Create(OpCodes.Ldfld,menu.DeclaringType.Fields.Single(f=>f.Name=="selectedMenu")));
        il.InsertBefore(first,Instruction.Create(OpCodes.Ldloc,labels));
        il.InsertBefore(first,Instruction.Create(OpCodes.Ldloca,row));
        il.InsertBefore(first,Instruction.Create(OpCodes.Call,hook));
    }
    private static void AddNativeIngameRow(MethodDefinition method, MethodReference hook)
    {
        var code=method.Body.Instructions;
        var count=code.Single(i=>i.OpCode==OpCodes.Ldc_I4_5 && i.Next.OpCode==OpCodes.Ldloc_S && i.Next.Next.OpCode==OpCodes.Add && i.Next.Next.Next.OpCode==OpCodes.Ldc_I4_2);
        count.OpCode=OpCodes.Ldc_I4_6;
        var label=code.Single(i=>i.OpCode==OpCodes.Ldc_I4 && (int)i.Operand==131);
        var original=label.Previous.Previous;
        var row=(VariableDefinition)label.Next.Next.Next.Operand;
        var anchor=(VariableDefinition)label.Next.Next.Next.Next.Operand;
        var offset=(VariableDefinition)label.Next.Next.Next.Next.Next.Operand;
        var first=Instruction.Create(OpCodes.Ldarg_1);var il=method.Body.GetILProcessor();il.InsertAfter(original,first);
        original.OpCode=OpCodes.Ldarg_1;original.Operand=null;
        il.InsertBefore(first,Instruction.Create(OpCodes.Ldloca,row));
        il.InsertBefore(first,Instruction.Create(OpCodes.Ldloc,anchor));
        il.InsertBefore(first,Instruction.Create(OpCodes.Ldloc,offset));
        il.InsertBefore(first,Instruction.Create(OpCodes.Call,hook));
    }

    private static void Prepend(MethodDefinition method, params Instruction[] instructions)
    {
        ILProcessor il = method.Body.GetILProcessor(); Instruction first = method.Body.Instructions[0];
        foreach (Instruction instruction in instructions) il.InsertBefore(first, instruction);
    }
    private static void WithFinally(MethodDefinition method,MethodReference cleanup)
    {
        if(method.ReturnType.FullName!="System.Void")
            throw new InvalidOperationException("Unexpected exception layout in "+method.FullName);
        var code=method.Body.Instructions;var start=code[0];
        var finallyStart=Instruction.Create(OpCodes.Call,cleanup);var done=Instruction.Create(OpCodes.Ret);
        foreach(var handler in method.Body.ExceptionHandlers){if(handler.TryEnd==null)handler.TryEnd=finallyStart;if(handler.HandlerEnd==null)handler.HandlerEnd=finallyStart;}
        foreach(var ret in code.Where(i=>i.OpCode==OpCodes.Ret).ToArray()){ret.OpCode=OpCodes.Leave;ret.Operand=done;}
        code.Add(finallyStart);code.Add(Instruction.Create(OpCodes.Endfinally));code.Add(done);
        method.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Finally){TryStart=start,TryEnd=finallyStart,HandlerStart=finallyStart,HandlerEnd=done});
    }
    private static void AtReturns(MethodDefinition method, Func<Instruction[]> makeInstructions)
    {
        ILProcessor il = method.Body.GetILProcessor();
        foreach (Instruction ret in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToArray())
        {
            ret.OpCode = OpCodes.Nop; ret.Operand = null; Instruction current = ret;
            foreach (Instruction instruction in makeInstructions()) { il.InsertAfter(current, instruction); current = instruction; }
            il.InsertAfter(current, Instruction.Create(OpCodes.Ret));
        }
    }
    private static void WidenBranches(MethodDefinition method)
    {
        Dictionary<OpCode, OpCode> mapping = new Dictionary<OpCode, OpCode> {
            {OpCodes.Br_S,OpCodes.Br},{OpCodes.Brtrue_S,OpCodes.Brtrue},{OpCodes.Brfalse_S,OpCodes.Brfalse},
            {OpCodes.Beq_S,OpCodes.Beq},{OpCodes.Bne_Un_S,OpCodes.Bne_Un},{OpCodes.Bge_S,OpCodes.Bge},{OpCodes.Bge_Un_S,OpCodes.Bge_Un},
            {OpCodes.Bgt_S,OpCodes.Bgt},{OpCodes.Bgt_Un_S,OpCodes.Bgt_Un},{OpCodes.Ble_S,OpCodes.Ble},{OpCodes.Ble_Un_S,OpCodes.Ble_Un},
            {OpCodes.Blt_S,OpCodes.Blt},{OpCodes.Blt_Un_S,OpCodes.Blt_Un},{OpCodes.Leave_S,OpCodes.Leave} };
        foreach (Instruction instruction in method.Body.Instructions) { OpCode wide; if(mapping.TryGetValue(instruction.OpCode,out wide)) instruction.OpCode=wide; }
    }

    private static IEnumerable<TypeDefinition> Types(ModuleDefinition module)
    {
        foreach (TypeDefinition type in module.Types)
        {
            yield return type;
            foreach (TypeDefinition nested in Nested(type)) yield return nested;
        }
    }
    private static IEnumerable<TypeDefinition> Nested(TypeDefinition type)
    {
        foreach (TypeDefinition nested in type.NestedTypes)
        {
            yield return nested;
            foreach (TypeDefinition child in Nested(nested)) yield return child;
        }
    }
    private static void CopyBody(ModuleDefinition module, MethodDefinition source, MethodDefinition target)
    {
        Dictionary<string, TypeDefinition> types = Types(module).ToDictionary(t => t.FullName);
        target.Body = new Mono.Cecil.Cil.MethodBody(target) { InitLocals = source.Body.InitLocals, MaxStackSize = source.Body.MaxStackSize };
        foreach (VariableDefinition variable in source.Body.Variables)
            target.Body.Variables.Add(new VariableDefinition(ImportType(module, types, variable.VariableType)));
        Dictionary<Instruction, Instruction> instructions = new Dictionary<Instruction, Instruction>();
        foreach (Instruction original in source.Body.Instructions)
        {
            Instruction clone = Instruction.Create(OpCodes.Nop);
            clone.OpCode = original.OpCode;
            clone.Operand = original.Operand;
            instructions.Add(original, clone);
            target.Body.Instructions.Add(clone);
        }
        foreach (Instruction original in source.Body.Instructions)
        {
            Instruction clone = instructions[original];
            object operand = original.Operand;
            if (operand is Instruction) clone.Operand = instructions[(Instruction)operand];
            else if (operand is Instruction[]) clone.Operand = ((Instruction[])operand).Select(i => instructions[i]).ToArray();
            else if (operand is VariableDefinition) clone.Operand = target.Body.Variables[((VariableDefinition)operand).Index];
            else if (operand is ParameterDefinition) clone.Operand = target.Parameters[((ParameterDefinition)operand).Index];
            else if (operand is FieldReference)
            {
                FieldReference field = (FieldReference)operand;
                TypeDefinition type;
                clone.Operand = types.TryGetValue(field.DeclaringType.FullName, out type)
                    ? type.Fields.Single(f => f.FullName == field.FullName) : module.ImportReference(field);
            }
            else if (operand is MethodReference)
            {
                MethodReference method = (MethodReference)operand;
                TypeDefinition type;
                clone.Operand = types.TryGetValue(method.DeclaringType.FullName, out type)
                    ? type.Methods.Single(m => m.FullName == method.FullName) : module.ImportReference(method);
            }
            else if (operand is TypeReference) clone.Operand = ImportType(module, types, (TypeReference)operand);
        }
        if (source.Body.ExceptionHandlers.Count != 0) throw new NotSupportedException("Template contains unexpected exception handlers.");
    }
    private static TypeReference ImportType(ModuleDefinition module, Dictionary<string, TypeDefinition> types, TypeReference type)
    {
        TypeDefinition local;
        if (types.TryGetValue(type.FullName, out local)) return local;
        if (type is ByReferenceType) return new ByReferenceType(ImportType(module, types, ((ByReferenceType)type).ElementType));
        if (type is ArrayType) return new ArrayType(ImportType(module, types, ((ArrayType)type).ElementType), ((ArrayType)type).Rank);
        return module.ImportReference(type);
    }
}
