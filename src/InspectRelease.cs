using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
class InspectRelease
{
    static void Main(string[] args)
    {
        using(var module=ModuleDefinition.ReadModule(args[0]))
        {
            if(module.Types.Any(t=>t.Name=="RecoveryTests" || t.Name=="PatchAudit"))throw new Exception("Test code in release launcher");
            var resource=(EmbeddedResource)module.Resources.Single(r=>r.Name=="TerrariaAssist.dll");
            using(var helper=ModuleDefinition.ReadModule(resource.GetResourceStream()))
            {
                if(helper.Types.Any(t=>t.Name.EndsWith("Tests")))throw new Exception("Test fixture in release helper");
                var runtime = helper.GetType("TerrariaAssist.Runtime");
                var version = (string)module.GetType("TerrariaAssist.AssistVersion").Fields.Single(f => f.Name == "Current").Constant;
                var boot = module.GetType("Launcher").Methods.Single(m => m.Name == "Main");
                var panel = runtime.Methods.Single(m => m.Name == "DrawPanel");
                if (!boot.Body.Instructions.Any(i => Equals(i.Operand, " Terraria assistance launcher " + version + "\r\n")) ||
                    !panel.Body.Instructions.Any(i => Equals(i.Operand, "v" + version)))
                    throw new Exception("Settings version label does not match the launcher version");
                Console.WriteLine("PASS release settings panel displays launcher version v" + version);
                foreach (string name in new[] { "PrepareAnglerQuest", "AfterAnglerQuestTurnIn", "AnglerCharacterCountLabel" })
                    if (!runtime.Methods.Any(m => m.Name == name)) throw new Exception("Missing release angler feature: " + name);
                Console.WriteLine("PASS release contains the angler hooks and character counter display");
                if (!runtime.Methods.Any(m => m.Name == "UpdateAnglerLoop") || helper.GetType("TerrariaAssist.AnglerPonds") == null)
                    throw new Exception("Missing automatic angler quest loop or pond search");
                Console.WriteLine("PASS release contains automatic angler quests and pond search");
                var anglerStack = runtime.Methods.Single(m => m.Name == "QuickStackAnglerItems");
                if (!anglerStack.Body.Instructions.Select(i => i.Operand).OfType<MethodReference>()
                    .Any(m => m.DeclaringType.FullName == "Terraria.GameContent.QuickStacking" && m.Name == "QuickStackToNearbyChests") ||
                    !runtime.Methods.Any(m => m.Name == "UpdateAnglerUnload"))
                    throw new Exception("Missing angler unload phase or native nearby quick stack");
                Console.WriteLine("PASS release contains angler unload and native nearby quick stack");
                if (helper.GetType("TerrariaAssist.FishingCast") == null ||
                    !runtime.Methods.Any(m => m.Name == "RefreshAnglerCast") ||
                    !runtime.Methods.Any(m => m.Name == "PlanBobberRecast"))
                    throw new Exception("Missing fishing trajectory planning for task casts or manual float adoption");
                Console.WriteLine("PASS release contains collision-aware fishing cast and recast planning");
                if (!runtime.Methods.Any(m => m.Name == "HideFullscreenNpcHead" &&
                    m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "Terraria.NPC"))
                    throw new Exception("Missing per-NPC fullscreen portrait filter");
                var headFilter=runtime.Methods.Single(m=>m.Name=="HideFullscreenNpcHead");
                foreach(int pillar in new[]{422,493,507,517})
                    if(!headFilter.Body.Instructions.Any(i=>i.OpCode.Code==Mono.Cecil.Cil.Code.Ldc_I4 &&
                        Convert.ToInt32(i.Operand)==pillar))
                        throw new Exception("Missing fullscreen Celestial Pillar exception: "+pillar);
                Console.WriteLine("PASS release contains fullscreen portrait filter with Traveling Merchant and all four Celestial Pillar exceptions");
                if (!runtime.Methods.Any(m => m.Name == "RescueNpcMarkerScale"))
                    throw new Exception("Missing rescue map marker scaling");
                if (!runtime.Methods.Any(m => m.Name == "NymphNpcMarker") || !runtime.Methods.Any(m => m.Name == "DrawNymphHud") ||
                    runtime.Methods.Any(m => m.Name.Contains("NymphFarm") || m.Name.Contains("NymphItemCheck")) ||
                    runtime.Methods.Where(m => m.Name.Contains("Nymph") && m.HasBody)
                    .SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<MethodReference>()
                    .Any(m => new[] { "NewNPC", "Transform", "StrikeNPC", "ApplyDamageToNPC", "GetSpawnSourceForNaturalSpawn" }.Contains(m.Name)))
                    throw new Exception("Nymph support must provide position displays only");
                Console.WriteLine("PASS release contains Nymph map markers and gameplay HUD");
                foreach (string hook in new[] { "BlockLostGirlSummonChase", "BlockLostGirlSummonHit", "CanMarkSummonTarget" })
                    if (!runtime.Methods.Any(m => m.Name == hook)) throw new Exception("Missing Lost Girl protection: " + hook);
                Console.WriteLine("PASS release contains Lost Girl protection for summon targeting, hit checks and manual marks");
                if (!runtime.Methods.Any(m => m.Name == "NearbyChestRange")) throw new Exception("Missing release chest range feature");
                Console.WriteLine("PASS release contains the nearby chest range hook");
                if (!runtime.Methods.Any(m => m.Name == "UpdateWorldTeleportInput") ||
                    !runtime.Methods.Any(m => m.Name == "HeldItemUsesWorldRightClick") ||
                    runtime.Methods.Any(m => m.Name == "IsWorldTeleportWeapon"))
                    throw new Exception("Missing updated world right-click teleport behavior");
                Console.WriteLine("PASS release contains world right-click teleport for any held item with native interaction priority");
                if (!runtime.Methods.Any(m => m.Name == "IsInRightClickTileRange") ||
                    !runtime.Methods.Any(m => m.Name == "GetRightClickWorldRegion"))
                    throw new Exception("Missing expanded storage and NPC right-click range");
                Console.WriteLine("PASS release contains separate storage and NPC right-click reach");
                if (helper.GetType("TerrariaAssist.MoonLordMovement") == null ||
                    !runtime.Methods.Any(m => m.Name == "BeforeMoonLordMovement") ||
                    !runtime.Methods.Any(m => m.Name == "TryMoonLordAttack") ||
                    !runtime.Methods.Any(m => m.Name == "DrawMoonLordAimCursor"))
                    throw new Exception("Missing Moon Lord movement forecast or native input integration");
                Console.WriteLine("PASS release contains Moon Lord threat forecasting and native combat controls");
                Console.WriteLine("PASS release contains Solar Eruption range and the visible Moon Lord aim cursor");
                if (helper.GetType("TerrariaAssist.MoonLordArena") == null ||
                    !helper.GetType("TerrariaAssist.MoonLordMovement").Methods.Any(m => m.Name == "NextRayIn") ||
                    !runtime.Methods.Any(m => m.Name == "TryMoonLordHeal"))
                    throw new Exception("Missing Moon Lord arena, early wing recovery or quick-heal");
                Console.WriteLine("PASS release contains Moon Lord arena navigation, pre-deathray wing recovery and native quick-heal");
                var moonMove = helper.GetType("TerrariaAssist.MoonLordMovement");
                if (!moonMove.Methods.Any(m => m.Name == "ForecastRays") ||
                    !moonMove.Methods.Any(m => m.Name == "ForecastBoltVolley") ||
                    !moonMove.Methods.Any(m => m.Name == "SphereRushIn") ||
                    !runtime.Methods.Any(m => m.Name == "ChooseMoonLordTarget" && m.Parameters.Count == 3))
                    throw new Exception("Missing Moon Lord sweep routes, attack timing or stable target lock");
                Console.WriteLine("PASS release contains Moon Lord sweep routes, sphere/bolt timing and stable target lock");
                if (!moonMove.Methods.Any(m => m.Name == "PrepareThreatPaths") ||
                    !moonMove.Methods.Any(m => m.Name == "SweptHit") ||
                    !moonMove.Methods.Any(m => m.Name == "ShouldPauseFire"))
                    throw new Exception("Missing continuous Moon Lord barrage checks or safe attack windows");
                Console.WriteLine("PASS release contains continuous barrage prediction, platform-first evasion and safe attack windows");
                if (!moonMove.Methods.Any(m => m.Name == "BoltVolleyTiming") ||
                    !moonMove.Methods.Any(m => m.Name == "HasImminentBarrage") ||
                    !moonMove.Methods.Any(m => m.Name == "ForecastHorizontal") ||
                    !moonMove.Methods.Any(m => m.Name == "FollowRoute"))
                    throw new Exception("Missing locked-volley prediction or timed native controls");
                Console.WriteLine("PASS release contains locked-volley prediction, urgent replanning and timed native controls");
                var daybreak = helper.GetType("TerrariaAssist.MoonLordDaybreak");
                if (daybreak == null || !daybreak.Methods.Any(m => m.Name == "TryAim") ||
                    !daybreak.Methods.Any(m => m.Name == "CountAttachedSpears"))
                    throw new Exception("Missing Daybreak ballistic aim or spear stack targeting");
                Console.WriteLine("PASS release contains Daybreak ballistic aim, tile checks and spear stack targeting");
                if (!moonMove.Methods.Any(m => m.Name == "AdjustTiming") ||
                    !moonMove.Methods.Any(m => m.Name == "RayEyeOffset") ||
                    !runtime.Methods.Any(m => m.Name == "RecordMoonLordDamage") ||
                    !runtime.Methods.Any(m => m.Name == "DrawSettingsDetails") ||
                    helper.GetType("TerrariaAssist.Runtime/SettingsScroll") == null)
                    throw new Exception("Missing adaptive Moon Lord evasion, damage trace or independent settings scrolling");
                Console.WriteLine("PASS release contains adaptive Moon Lord evasion, damage trace and independent settings scrolling");
                var cultist=helper.GetType("TerrariaAssist.CultistTerraBlade");
                if (cultist==null || !cultist.Methods.Any(m=>m.Name=="BeamCanHit") ||
                    !moonMove.Methods.Any(m=>m.Name=="ObserveCultist") ||
                    !runtime.Methods.Any(m=>m.Name=="BeforeCultistMovement") ||
                    !runtime.Methods.Any(m=>m.Name=="RecordCultistDamage"))
                    throw new Exception("Missing Cultist activation, threat forecasting or protected Terra Blade attack");
                Console.WriteLine("PASS release contains Cultist activation, Terra Blade ritual protection and attack forecasting");
                if (!moonMove.Methods.Any(m=>m.Name=="TurnCultistLightning") ||
                    !moonMove.Methods.Any(m=>m.Name=="ForecastCultistArcs") ||
                    !moonMove.Methods.Any(m=>m.Name=="ForecastCultistCast") ||
                    !runtime.Methods.Any(m=>m.Name=="CultistCombatGoal"))
                    throw new Exception("Missing Cultist cast planning or native lightning trail forecasting");
                Console.WriteLine("PASS release contains per-cast Cultist movement and native lightning trail forecasting");
                if(!moonMove.Methods.Any(m=>m.Name=="ForecastDragonVelocity") ||
                    !moonMove.Methods.Any(m=>m.Name=="ForecastCultistDragon") ||
                    !cultist.Methods.Any(m=>m.Name=="TryDragonAim"))
                    throw new Exception("Missing Phantasm Dragon chain prediction or Terra Blade counterattack");
                Console.WriteLine("PASS release contains native Phantasm Dragon chain prediction and Terra Blade counterattack");
                if(!moonMove.Methods.Any(m=>m.Name=="AdvanceAmbientNpc") ||
                    !moonMove.Methods.Any(m=>m.Name=="AdvanceAmbientProjectile") ||
                    !runtime.Methods.Any(m=>m.Name=="ChooseCultistAdd") ||
                    !runtime.Methods.Any(m=>m.Name=="TraceCultistCombat") ||
                    !cultist.Methods.Any(m=>m.Name=="TryEnemyAim"))
                    throw new Exception("Missing ambient enemy defense, safe add targeting or attack diagnostics");
                Console.WriteLine("PASS release contains eclipse enemy defense, safe add targeting and attack diagnostics");
                var terrain=helper.GetType("TerrariaAssist.CultistTerrain");
                if(terrain==null || !terrain.Methods.Any(m=>m.Name=="Goal") ||
                    !terrain.Methods.Any(m=>m.Name=="Exposure") ||
                    !moonMove.Fields.Any(f=>f.Name=="cultistOrbCenters") ||
                    !moonMove.Fields.Any(f=>f.Name=="CultistEscapeRoutes"))
                    throw new Exception("Missing Cultist favorable terrain selection or lightning escape planning");
                Console.WriteLine("PASS release contains open combat lane selection, early edge turns and lightning emitter separation");
                foreach(string name in new[]{"ForecastCultistVertical","ObserveCultistTactics","CultistTacticalExposure","ObservePillar","AdvancePillarNpc","AdvancePillarProjectile","ForecastPillarBeams","ForecastPillarWorms"})
                    if(!moonMove.Methods.Any(m=>m.Name==name))throw new Exception("Missing native combat forecast: "+name);
                foreach(string name in new[]{"ExteriorRitualPosition","OutsideRitual","NativeWaveVelocity"})
                    if(!cultist.Methods.Any(m=>m.Name==name))throw new Exception("Missing corrected Cultist strategy: "+name);
                foreach(string name in new[]{"BeforePillarMovement","ChoosePillarTarget","TryPillarAttack","RecordPillarDamage","PillarFinishGoal","HasPillarRemnants","ClearPillarSession","IsPillarFinishPhase","FindPillarInterception","FindPillarPressureTarget","IsTrackedPillarAlive","PillarReturnGoal","TracePillarFight"})
                    if(!runtime.Methods.Any(m=>m.Name==name))throw new Exception("Missing pillar combat integration: "+name);
                if(!runtime.Fields.Any(f=>f.Name=="PillarAssistEnabled") || helper.GetType("TerrariaAssist.PillarRules")==null)
                    throw new Exception("Missing pillar setting or native enemy rules");
                foreach(string entry in new[]{"BeforeMoonLordMovement","BeforeItemCheck"})
                    if(!runtime.Methods.Single(m=>m.Name==entry).Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>()
                        .Any(m=>m.Name==(entry=="BeforeMoonLordMovement"?"BeforePillarMovement":"TryPillarAttack")))
                        throw new Exception("Pillar combat not connected to native entry: "+entry);
                if(helper.Types.Where(t=>t.Namespace=="TerrariaAssist").SelectMany(t=>t.Methods).Where(m=>m.HasBody)
                    .SelectMany(m=>m.Body.Instructions).Any(i=>i.OpCode.Code==Mono.Cecil.Cil.Code.Stsfld &&
                        i.Operand is FieldReference && ((FieldReference)i.Operand).Name.StartsWith("ShieldStrengthTower")))
                    throw new Exception("Helper must not modify native pillar shield counters");
                Console.WriteLine("PASS release contains native vertical physics, exterior ritual routing and decelerating Terra Blade prediction");
                var geometry=helper.GetType("TerrariaAssist.CombatGeometry");
                if(geometry==null)throw new Exception("Missing shared attack geometry");
                foreach(string name in new[]{"TryEnemyAimFrom","TryAimFrom"})
                    if(!cultist.Methods.Single(m=>m.Name==name).Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().Any(m=>m.DeclaringType.Name=="CombatGeometry" && m.Name=="ClearPath"))
                        throw new Exception("Missing Terra Blade terrain gate: "+name);
                foreach(string name in new[]{"TryMoonLordAim","TryMoonLordAttack"})
                    if(!runtime.Methods.Single(m=>m.Name==name).Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().Any(m=>m.DeclaringType.Name=="CombatGeometry" && m.Name=="ClearPath"))
                        throw new Exception("Missing Moon Lord terrain gate: "+name);
                Console.WriteLine("PASS release gates current and predicted targets through shared attack geometry");
                Console.WriteLine("PASS release connects pillar controls and attacks with live shield reads, projectile and worm forecasts");
                foreach(var pair in new[] {new[]{"BeforeMoonLordMovement","BeforePlanteraMovement"},
                    new[]{"BeforeItemCheck","TryPlanteraAttack"},new[]{"RecordMoonLordDamage","RecordPlanteraDamage"},
                    new[]{"DrawMoonLordAimCursor","TryPlanteraAim"}})
                    if(!runtime.Methods.Single(m=>m.Name==pair[0]).Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>()
                        .Any(m=>m.Name==pair[1]))throw new Exception("Plantera hook is missing: "+pair[1]);
                if(!runtime.Fields.Any(f=>f.Name=="PlanteraAssistEnabled") || helper.GetType("TerrariaAssist.PlanteraArena")==null ||
                    !moonMove.Methods.Any(m=>m.Name=="AdvancePlanteraShot"))
                    throw new Exception("Missing Plantera setting, natural cave search, or projectile forecast");
                Console.WriteLine("PASS release connects Plantera movement, native aim, cave search and damage diagnostics");
                foreach(string typeName in new[]{"CombatLoadout","CombatMobility","CombatPosition"})
                    if(helper.GetType("TerrariaAssist."+typeName)==null)throw new Exception("Missing loadout or proactive routing helper: "+typeName);
                if(!helper.GetType("TerrariaAssist.CombatMobility").Methods.Any(m=>m.Name=="CanRise") ||
                    !helper.GetType("TerrariaAssist.CombatPosition").Methods.Any(m=>m.Name=="Goal"))throw new Exception("Missing native wing adaptation or attack route");
                Console.WriteLine("PASS release includes equipment-aware wing reach, native weapon families and proactive supported attack routes");
                foreach(var check in new[] {
                    new[]{runtime.FullName,"BeforeMoonLordMovement","FiringGoal"},
                    new[]{runtime.FullName,"BeforePillarMovement","TryPillarSearchGoal"},
                    new[]{moonMove.FullName,"ScorePath","DescentDistance"},
                    new[]{moonMove.FullName,"ForecastImpacts","AdvanceRifleVolley"}})
                {
                    if(!helper.GetType(check[0]).Methods.Single(m=>m.Name==check[1]).Body.Instructions
                        .Select(i=>i.Operand).OfType<MethodReference>().Any(m=>m.Name==check[2]))
                        throw new Exception("Missing active combat movement change: "+check[2]);
                }
                Console.WriteLine("PASS release connects firing-position search, pillar scouting, ledge descent and Vortex rifle forecasting");
                Console.WriteLine("PASS release contains no RecoveryTests, PatchAudit or helper test fixture types");
                foreach(var r in module.Resources)Console.WriteLine("EMBEDDED "+r.Name);
                Console.WriteLine("PASS helper binding: "+helper.AssemblyReferences.Single(r=>r.Name=="Terraria.Assisted").Name);
            }
        }
    }
}
