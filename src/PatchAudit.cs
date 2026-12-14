using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class PatchAudit
{
    private static IEnumerable<TypeDefinition> Flatten(TypeDefinition type)
    { yield return type;foreach(var child in type.NestedTypes)foreach(var nested in Flatten(child))yield return nested; }
    private static string Body(MethodDefinition method)
    {
        if(!method.HasBody)return "<no-body>";
        var code=method.Body.Instructions;
        Func<Instruction,string> position=i=>i==null?"end":code.IndexOf(i).ToString(CultureInfo.InvariantCulture);
        Func<object,string> operand=o=>o is Instruction?position((Instruction)o):
            o is Instruction[]?String.Join(",",((Instruction[])o).Select(position)):
            o is VariableDefinition?"local:"+((VariableDefinition)o).Index:
            o is ParameterDefinition?"arg:"+((ParameterDefinition)o).Index:
            o is MemberReference?((MemberReference)o).FullName:Convert.ToString(o,CultureInfo.InvariantCulture);
        return String.Join("\n",code.Select(i=>i.OpCode.Name+" "+operand(i.Operand)))+"\nEH:"+
            String.Join(";",method.Body.ExceptionHandlers.Select(e=>e.HandlerType+":"+position(e.TryStart)+":"+position(e.TryEnd)+":"+position(e.HandlerStart)+":"+position(e.HandlerEnd)+":"+(e.CatchType==null?"":e.CatchType.FullName)));
    }
    internal static void Verify(byte[] original,byte[] patched,bool isolatedProfile)
    {
        using(var before=ModuleDefinition.ReadModule(new MemoryStream(original)))
        using(var after=ModuleDefinition.ReadModule(new MemoryStream(patched)))
        {
            var types=after.Types.SelectMany(Flatten).ToDictionary(t=>t.FullName);
            int unchanged=0;var differences=new List<string>();
            foreach(var type in before.Types.SelectMany(Flatten))foreach(var method in type.Methods)
            {
                var next=types[type.FullName].Methods.Single(m=>m.FullName==method.FullName);
                if(Body(method)==Body(next)){unchanged++;continue;}
                bool allowed=(type.FullName=="Terraria.HitTile/HitTileObject" && method.Name=="AddDamage") ||
                    (type.FullName=="Terraria.NPC" && method.Name=="CanBeChasedBy") ||
                    (type.FullName=="Terraria.Player" &&
                        new[]{"CanNPCBeHitByPlayerOrPlayerProjectile","MinionNPCTargetAim","UpdateMinionTarget","Hurt"}.Contains(method.Name)) ||
                    (type.FullName=="Terraria.GameContent.Items.WhipTagEffect_ElectricEel" && method.Name=="CreateLightningBlast") ||
                    (type.FullName=="Terraria.Player" && new[]{"QuickHeal","ItemCheck_CheckCanUse_Inner","ApplyPotionDelay"}.Contains(method.Name)) ||
                    (type.FullName=="Terraria.Player" &&
                        (method.Name=="LookForTileInteractions" || method.Name=="IsInInteractionRangeToMultiTileHitbox")) ||
                    (type.FullName=="Terraria.Main" && method.Name=="HoverOverNPCs") ||
                    (type.FullName=="Terraria.Projectile" && (method.Name=="AI_061_FishingBobber" || method.Name=="FishingCheck" || method.Name=="Update")) ||
                    (type.FullName=="Terraria.Player" && (method.Name=="ApplyItemTime" || method.Name=="ApplyItemAnimation")) ||
                    (type.FullName=="Terraria.HitTile" && (method.Name=="AddDamage" || method.Name=="Prune" && method.IsStatic)) ||
                    (type.FullName=="Terraria.Player" && new[]{"Update","ItemCheck","PickTile","DropCoins","DropItems","HardcoreDeathPenalty","KillMeForGood","DropTombstone","UpdateDead","KillMe","GetItemGrabRange","PullItem_Common","PullItem_Pickup"}.Contains(method.Name)) ||
                    (type.FullName=="Terraria.Item" && method.Name=="NewItem") ||
                    (type.FullName=="Terraria.WorldGen" && method.Name=="KillTile_GetItemDrops") ||
                    (type.FullName=="Terraria.WorldGen" && (method.Name=="KillWall_PlaySounds" || method.Name=="KillWall_MakeWallDust")) ||
                    (type.FullName=="Terraria.Main" && new[]{"DrawTiles","DrawBlack","DrawTileEntities","DoDraw_Tiles_Solid","DoDraw_Tiles_NonSolid","DoDraw_WallsAndBlacks","DrawWalls"}.Contains(method.Name)) ||
                    (type.FullName=="Terraria.Main" && (method.Name=="DrawInterface_36_Cursor" || method.Name=="DrawInterface_37_DebugStuff")) ||
                    (type.FullName=="Terraria.Main" && method.Name=="DrawNPCMapIcons") ||
                    (type.FullName=="Terraria.HitTile" && method.Name=="DrawFreshAnimations") ||
                    (type.FullName=="Terraria.GameContent.Drawing.WallDrawing" && (method.Name=="DrawWalls" || method.Name=="FullTile")) ||
                    (type.FullName=="Terraria.Chest" && method.Name=="SetupShop") ||
                    (type.FullName=="Terraria.Recipe" && method.Name=="CollectItemsFromChests") ||
                    (type.FullName=="Terraria.GameContent.QuickStacking" && method.Name=="QuickStackToNearbyChests" && method.Parameters.Count==3) ||
                    (type.FullName=="Terraria.UI.ItemSlot" && (method.Name=="HandleShopSlot" || method.Name=="EstimateDisplayStack" || method.Name=="GetGamepadPointForSlot")) ||
                    (type.FullName=="Terraria.Player" && method.Name=="GetItemExpectedPrice") ||
                    (type.FullName=="Terraria.Player" && (method.Name=="GrabItems" || method.Name=="PickTile_DetermineDamage")) ||
                    (type.FullName=="Terraria.Main" && new[]{"DoUpdate_HandleInput","DrawMenu","DrawInventory","DrawMap","NPCChatText_DoAnglerQuest"}.Contains(method.Name)) ||
                    (type.FullName=="Terraria.Program" && method.Name=="RunGame") ||
                    (type.FullName=="Terraria.IngameOptions" && method.Name=="Draw") ||
                    (isolatedProfile && type.FullName=="Terraria.Social.SocialAPI" && method.Name=="LoadSteam" && VerifyProfileSync(method,next));
                if(!allowed)throw new Exception("Unexpected vanilla method change: "+method.FullName);
                differences.Add(method.FullName);
            }
            var playerUpdate = types["Terraria.Player"].Methods.Single(m => m.Name == "Update" && m.Parameters.Count == 1);
            var horizontal = playerUpdate.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "HorizontalMovement");
            var movementHook = horizontal.Previous.Operand as MethodReference;
            if (horizontal.Previous.Previous.OpCode != OpCodes.Dup || movementHook == null ||
                movementHook.Name != "BeforeMoonLordMovement")
                throw new Exception("Missing Moon Lord input hook immediately before native horizontal movement.");
            Launcher.Log("PASS Moon Lord movement hook runs before native movement physics");
            var hurt = types["Terraria.Player"].Methods.Single(m => m.Name == "Hurt" && m.Parameters.Count == 8);
            var recordDamage = hurt.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "RecordMoonLordDamage");
            if (recordDamage.Previous.Previous.Previous.OpCode != OpCodes.Dup ||
                ((MethodReference)recordDamage.Next.Operand).Name != "AddDamage" ||
                !hurt.Body.Instructions.TakeWhile(i => i != recordDamage).Any(i => i.OpCode == OpCodes.Stfld &&
                    ((FieldReference)i.Operand).Name == "statLife"))
                throw new Exception("Moon Lord trace must preserve native damage and run after life is deducted.");
            Launcher.Log("PASS Moon Lord hit logging observes damage after native life subtraction");
            var cursorLayer = types["Terraria.Main"].Methods.Single(m => m.Name == "DrawInterface_36_Cursor");
            var cursorHook = cursorLayer.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "DrawMoonLordAimCursor");
            if (!(cursorHook.Previous.Operand is MethodReference) ||
                ((MethodReference)cursorHook.Previous.Operand).Name != "Begin" || cursorHook.Next.OpCode != OpCodes.Brfalse)
                throw new Exception("Missing scoped Moon Lord aim cursor in the native cursor batch.");
            Launcher.Log("PASS Moon Lord aim cursor is drawn in the native cursor batch");
            var playerType = types["Terraria.Player"];
            var chase = types["Terraria.NPC"].Methods.Single(m => m.Name == "CanBeChasedBy");
            var hit = playerType.Methods.Single(m => m.Name == "CanNPCBeHitByPlayerOrPlayerProjectile");
            VerifyLostGirlGuard(chase,"BlockLostGirlSummonChase");
            VerifyLostGirlGuard(hit,"BlockLostGirlSummonHit");
            var summonTargetMethods = playerType.Methods.Where(m => m.Name == "MinionNPCTargetAim" || m.Name == "UpdateMinionTarget")
                .Concat(types["Terraria.GameContent.Items.WhipTagEffect_ElectricEel"].Methods.Where(m => m.Name == "CreateLightningBlast"));
            foreach (var method in summonTargetMethods)
            {
                if (!method.Body.Instructions.Any(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "CanMarkSummonTarget"))
                    throw new Exception("Missing Lost Girl check in " + method.Name);
            }
            Launcher.Log("PASS Lost Girl protection runs at native summon targeting and projectile hit gates");
            Launcher.Log("AUDIT "+unchanged+" original method bodies unchanged; "+differences.Count+" intended method bodies changed.");
            foreach(string name in differences)Launcher.Log("AUDIT PATCH "+name);
        }
    }

    private static void VerifyLostGirlGuard(MethodDefinition method, string hook)
    {
        var code = method.Body.Instructions;
        var call = code[2].Operand as MethodReference;
        if (code[2].OpCode != OpCodes.Call || call == null || call.Name != hook ||
            code[3].OpCode != OpCodes.Brfalse || code[3].Operand != code[6] ||
            code[4].OpCode != OpCodes.Ldc_I4_0 || code[5].OpCode != OpCodes.Ret)
            throw new Exception("Missing conditional Lost Girl guard in " + method.Name);
    }

    private static bool VerifyProfileSync(MethodDefinition original,MethodDefinition isolated)
    {
        var expected = new HashSet<string> { "Cloud", "Achievements", "Workshop" };
        var before = original.Body.Instructions;
        var after = isolated.Body.Instructions;
        if(before.Count != after.Count)return false;
        for(int i=0;i<before.Count;i++)
        {
            if(before[i].OpCode==after[i].OpCode)
            {
                var branch=before[i].Operand as Instruction;
                if(branch==null && Equals(Convert.ToString(before[i].Operand),Convert.ToString(after[i].Operand)))continue;
                if(branch!=null && after[i].Operand is Instruction && before.IndexOf(branch)==after.IndexOf((Instruction)after[i].Operand))continue;
            }
            if(i+1>=before.Count || before[i].OpCode!=OpCodes.Call || after[i].OpCode!=OpCodes.Ldnull ||
                before[i+1].OpCode!=OpCodes.Stsfld || !expected.Remove(((FieldReference)before[i+1].Operand).Name))
                return false;
        }
        return expected.Count==0;
    }
}
