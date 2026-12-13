using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AlmanacTcm.Domains;

// Venah's 2026-11-23 ruling: keep MET split payouts; limit the later shatter refund.
// VS 1.22.7 / Smithing++ 1.10.3. An ordinary ingot costs 20 bits and supplies 42
// voxels. The companion owns the split accumulator, metal lookup and durability loss.
internal static class SmithingSalvage
{
    private const string Balance = "almanactcm:smithBitsRemaining";
    private const string Bonus = "almanactcm:smithBonusSplit";
    private const string Allowance = "almanactcm:shatterBitsPerPiece";
    private const double BitsPerIngot = 20;
    private static System.Func<ItemStack, ICoreAPI, int>? voxelsIn;

    internal static void Patch(ICoreAPI api, Harmony harmony, MethodInfo recovery)
    {
        var shattered = AccessTools.TypeByName("SmithingPlus.BitsRecovery.ShatteredBits");
        var measure = shattered == null ? null : AccessTools.DeclaredMethod(shattered, "VoxelsIn");
        var refund = shattered == null ? null : AccessTools.DeclaredMethod(shattered, "GetShatteredBitsStack");
        if (measure == null || refund == null)
        {
            TcmLog.Warn(api, "Smithing+ shatter API missing; salvage adjustment inactive");
            return;
        }
        voxelsIn = measure.CreateDelegate<System.Func<ItemStack, ICoreAPI, int>>();
        void Hook(MethodInfo? target, string name, bool transpile)
        {
            if (target == null) { TcmLog.Warn(api, $"Smithing+ salvage hook missing for {name}"); return; }
            var patch = new HarmonyMethod(typeof(SmithingSalvage), name);
            try
            {
                if (transpile) harmony.Patch(target, transpiler: patch);
                else harmony.Patch(target, postfix: patch);
            }
            catch (Exception ex) { TcmLog.Warn(api, $"Smithing+ salvage hook {name} failed: {ex.Message}"); }
        }
        Hook(AccessTools.DeclaredMethod(typeof(BlockEntityAnvil), "TryPut"), nameof(PlacementIL), true);
        Hook(AccessTools.DeclaredMethod(typeof(BlockEntityAnvil), "CheckIfFinished"), nameof(FinishIL), true);
        Hook(recovery, nameof(PayoutIL), true);
        var helve = AccessTools.TypeByName("SmithingPlus.BitsRecovery.HelveHammerRecoveryPatches");
        if (helve != null) Hook(AccessTools.DeclaredMethod(helve, "Postfix"), nameof(PayoutIL), true);
        Hook(AccessTools.DeclaredMethod(typeof(CollectibleObject), nameof(CollectibleObject.OnCreatedByCrafting)), nameof(Assembled), false);
        Hook(refund, nameof(ClampSalvage), false);
    }

    // 2026-12-13 (0.6.6): every hook in this class runs inside an anvil, crafting or recovery
    // call a player is waiting on, and a throw there disconnects them. 0.6.5 shipped one:
    // Toolsmith assembly kicked any player whose head carried a salvage allowance. A failure
    // now skips only the salvage bookkeeping, leaves the game's own result untouched (the
    // shatter refund falls back to the uncapped pre-0.6.5 amount), and warns once per hook.
    private static readonly HashSet<string> reported = new();

    private static void Skip(ICoreAPI? api, string hook, Exception ex)
    {
        lock (reported) if (!reported.Add(hook)) return;
        string message = $"Smithing salvage {hook} skipped: {ex.GetType().Name}: {ex.Message}";
        if (api?.Logger != null) TcmLog.Warn(api, message);
        else Console.Error.WriteLine($"[almanactcm:met] {message}");
    }

    internal static void MarkBonus(ItemStack work) => work.Attributes.SetBool(Bonus, true);

    internal static void ObserveSplit(ItemStack work, BlockEntityAnvil anvil)
    {
        try
        {
            if (!work.Attributes.HasAttribute(Balance))
                work.Attributes.SetDouble(Balance, MetalValue(CountMetal(anvil.Voxels) + 1));
        }
        catch (Exception ex) { Skip(anvil?.Api, nameof(ObserveSplit), ex); }
    }

    private static int CountMetal(byte[,,] voxels)
    {
        int count = 0;
        foreach (byte value in voxels) if (value == (byte)EnumVoxelMaterial.Metal) count++;
        return count;
    }

    private static double MetalValue(int voxels) => voxels * BitsPerIngot / ItemIngot.VoxelCount;
    private static double FullSalvage(int voxels) => voxels / MetConditionalPatches.BitRecoveryPatch.VoxelsPerBit;

    // Observe only a successful insertion. Replacing an unfinished piece restores its
    // saved balance; placing a second ingot adds only that ingot's value.
    // The placement itself always runs exactly once, outside the guard; only the
    // bookkeeping around it can be skipped.
    private static ItemStack? Place(IAnvilWorkable workable, ItemStack input, BlockEntityAnvil anvil)
    {
        if (anvil.Api.Side != EnumAppSide.Server) return workable.TryPlaceOn(input, anvil);
        var previous = anvil.WorkItemStack;
        int before;
        try { before = previous == null ? 0 : CountMetal(anvil.Voxels); }
        catch (Exception ex) { Skip(anvil.Api, nameof(Place), ex); return workable.TryPlaceOn(input, anvil); }
        var placed = workable.TryPlaceOn(input, anvil);
        try { Placed(placed, previous, before, input, anvil); }
        catch (Exception ex) { Skip(anvil.Api, nameof(Place), ex); }
        return placed;
    }

    private static void Placed(ItemStack? placed, ItemStack? previous, int before, ItemStack input, BlockEntityAnvil anvil)
    {
        if (placed == null || previous?.Collectible is ItemWorkItem { isBlisterSteel: true }) return;
        var work = previous ?? placed;
        if (previous == null && placed.Attributes.HasAttribute(Balance)) return;
        double existing = previous?.Attributes.GetDouble(Balance, MetalValue(before)) ?? 0;
        double added = input.Collectible is ItemIngot ? BitsPerIngot
            : MetalValue(Math.Max(0, CountMetal(anvil.Voxels) - before));
        double? carried = SavedAllowance(input);
        work.Attributes.SetDouble(Balance, existing + (carried ?? added));
        if (carried.HasValue) MarkBonus(work);
    }

    // The getter is reached only after the upstream threshold and material checks.
    // Both a successful inventory transfer and its ground-drop fallback pay this stack.
    private static ItemStack? RecordPayout(ItemStack? bits, BlockEntityAnvil anvil)
    {
        try
        {
            var work = anvil.WorkItemStack;
            if (bits == null || work == null) return bits;
            double remaining = work.Attributes.HasAttribute(Balance) ? work.Attributes.GetDouble(Balance)
                : MetalValue(CountMetal(anvil.Voxels) + 1); // older in-progress work, first observed paid split
            work.Attributes.SetDouble(Balance, remaining - bits.StackSize);
        }
        catch (Exception ex) { Skip(anvil?.Api, nameof(RecordPayout), ex); }
        return bits;
    }

    // Attach to the exact recipe output before inventory insertion or a ground drop.
    // Ordinary products retain their existing stacking attributes.
    private static ItemStack Finish(ItemStack result, BlockEntityAnvil anvil)
    {
        try
        {
            var work = anvil.WorkItemStack;
            if (anvil.Api.Side != EnumAppSide.Server || work?.Attributes.GetBool(Bonus) != true
                || !work.Attributes.HasAttribute(Balance) || result.StackSize <= 0) return result;
            double available = Math.Max(0, work.Attributes.GetDouble(Balance));
            if (MetPatches.CarriesMakersMark(result, anvil.Api) || FullSalvage(voxelsIn!(result, anvil.Api)) > available + 0.000001)
                result.Attributes.SetDouble(Allowance, available / result.StackSize);
        }
        catch (Exception ex) { Skip(anvil?.Api, nameof(Finish), ex); }
        return result;
    }

    private static double? SavedAllowance(ItemStack stack)
    {
        // Toolsmith 1.2.18 persists the actual head through bundling, fitting and disassembly.
        if (stack.Attributes.HasAttribute(Allowance)) return stack.Attributes.GetDouble(Allowance);
        var head = stack.Attributes.GetItemstack("tinkeredToolHead");
        return head?.Attributes.HasAttribute(Allowance) == true ? head.Attributes.GetDouble(Allowance) : null;
    }

    // How many of this part the recipe used up. Toolsmith 1.2.17 assembles tools with a
    // placeholder GridRecipe that has no ingredients (toolsmith:inhandtinkertoolcrafting by
    // hand, an unnamed one at the workbench) and consumes every part it passes: head, handle
    // and the optional binding. VS 1.22's GridRecipe.RecipeIngredients getter throws for such a
    // recipe, so read the resolved array directly and treat "none" as one of each input.
    private static int Consumed(IRecipeBase? recipe, ItemStack part)
    {
        if (recipe is not GridRecipe { ResolvedIngredients: { } ingredients }) return 1;
        foreach (var ing in ingredients)
            if (ing != null && ing.SatisfiesAsIngredient(part, false)) return ing.Consume ? ing.Quantity : 0;
        return 0;   // A forged part used as a crafting tool stays in its slot.
    }

    private static void Assembled(ItemSlot[] allInputSlots, ItemSlot outputSlot, IRecipeBase byRecipe, ICoreAPI ___api)
    {
        try { AssembledCore(allInputSlots, outputSlot, byRecipe, ___api); }
        catch (Exception ex) { Skip(___api, nameof(Assembled), ex); }
    }

    private static void AssembledCore(ItemSlot[] allInputSlots, ItemSlot outputSlot, IRecipeBase byRecipe, ICoreAPI ___api)
    {
        var output = outputSlot?.Itemstack;
        if (___api?.Side != EnumAppSide.Server || output == null
            || (output.Collectible.Tool == null && output.Collectible.GetMaxDurability(output) <= 1)
            || output.StackSize <= 0 || allInputSlots == null
            || !Array.Exists(allInputSlots, s => s?.Itemstack is {} part && SavedAllowance(part).HasValue)) return;
        double total = 0;
        bool cappedPartConsumed = false;
        foreach (var input in allInputSlots)
        {
            if (input?.Itemstack is not {} part || part.StackSize <= 0) continue;
            int consumed = Consumed(byRecipe, part);
            if (consumed <= 0) continue;
            double? allowance = SavedAllowance(part);
            cappedPartConsumed |= allowance.HasValue;
            total += consumed * (allowance ?? FullSalvage(voxelsIn!(part, ___api)) / part.StackSize);
        }
        if (cappedPartConsumed) output.Attributes.SetDouble(Allowance, total / output.StackSize);
    }

    private static void ClampSalvage(ItemStack brokenStack, ref ItemStack? __result)
    {
        try { ClampSalvageCore(brokenStack, ref __result); }
        catch (Exception ex) { Skip(null, nameof(ClampSalvage), ex); }
    }

    private static void ClampSalvageCore(ItemStack brokenStack, ref ItemStack? __result)
    {
        if (__result == null) return;
        double limit;
        if (brokenStack.Attributes.GetBool(Bonus) && brokenStack.Attributes.HasAttribute(Balance))
            limit = brokenStack.Attributes.GetDouble(Balance);
        else
        {
            double? allowance = SavedAllowance(brokenStack);
            if (!allowance.HasValue) return;
            limit = allowance.Value * brokenStack.StackSize;
        }
        if (limit + 0.000001 >= __result.StackSize) return;
        int bits = (int)Math.Floor(Math.Max(0, limit) + 0.000001);
        if (bits == 0) __result = null;
        else __result.StackSize = bits;
    }

    private static IEnumerable<CodeInstruction> PlacementIL(IEnumerable<CodeInstruction> body)
        => AdjustCall(body, AccessTools.Method(typeof(IAnvilWorkable), nameof(IAnvilWorkable.TryPlaceOn)), nameof(Place), true);
    private static IEnumerable<CodeInstruction> FinishIL(IEnumerable<CodeInstruction> body)
    {
        var code = new List<CodeInstruction>(body);
        var clone = AccessTools.Method(typeof(ItemStack), nameof(ItemStack.Clone));
        var field = AccessTools.Field(typeof(BlockEntityAnvil), "workItemStack");
        int copy = code.FindIndex(i => i.Calls(clone));
        int clear = code.FindIndex(i => i.StoresField(field));
        if (copy < 0 || copy + 1 >= code.Count || !code[copy + 1].IsStloc() || clear <= copy + 1
            || code.FindIndex(copy + 1, i => i.Calls(clone)) >= 0 || code.FindIndex(clear + 1, i => i.StoresField(field)) >= 0)
        {
            Console.Error.WriteLine("[almanactcm:met] Smithing salvage output handoff unavailable");
            return code;
        }
        // Smithing++ may restore old tool attributes after SetTemperature. Write the
        // new allowance after that restoration, just before vanilla clears the workpiece.
        code.InsertRange(clear, new[] { CodeInstruction.LoadLocal(code[copy + 1].LocalIndex()),
            new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SmithingSalvage), nameof(Finish))),
            new CodeInstruction(OpCodes.Pop) });
        return code;
    }
    private static IEnumerable<CodeInstruction> PayoutIL(IEnumerable<CodeInstruction> body)
        => AdjustCall(body, AccessTools.PropertyGetter(AccessTools.TypeByName("SmithingPlus.Metal.MetalMaterial"), "MetalBitStack"), nameof(RecordPayout), false);

    private static IEnumerable<CodeInstruction> AdjustCall(IEnumerable<CodeInstruction> body, MethodInfo? match, string callback, bool replace)
    {
        var code = new List<CodeInstruction>(body);
        int at = match == null ? -1 : code.FindIndex(i => i.Calls(match));
        if (at < 0 || code.FindIndex(at + 1, i => i.Calls(match)) >= 0)
        {
            Console.Error.WriteLine($"[almanactcm:met] Smithing salvage hook {callback} unavailable");
            return code;
        }
        var method = AccessTools.Method(typeof(SmithingSalvage), callback);
        if (replace) { code[at].opcode = OpCodes.Call; code[at].operand = method; }
        else code.InsertRange(at + 1, new[] { new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Call, method) });
        return code;
    }
}
