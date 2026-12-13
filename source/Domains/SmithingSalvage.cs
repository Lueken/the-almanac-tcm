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

    internal static void MarkBonus(ItemStack work) => work.Attributes.SetBool(Bonus, true);

    internal static void ObserveSplit(ItemStack work, BlockEntityAnvil anvil)
    {
        if (!work.Attributes.HasAttribute(Balance))
            work.Attributes.SetDouble(Balance, MetalValue(CountMetal(anvil.Voxels) + 1));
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
    private static ItemStack? Place(IAnvilWorkable workable, ItemStack input, BlockEntityAnvil anvil)
    {
        if (anvil.Api.Side != EnumAppSide.Server) return workable.TryPlaceOn(input, anvil);
        var previous = anvil.WorkItemStack;
        int before = previous == null ? 0 : CountMetal(anvil.Voxels);
        var placed = workable.TryPlaceOn(input, anvil);
        if (placed == null || previous?.Collectible is ItemWorkItem { isBlisterSteel: true }) return placed;
        var work = previous ?? placed;
        if (previous == null && placed.Attributes.HasAttribute(Balance)) return placed;
        double existing = previous?.Attributes.GetDouble(Balance, MetalValue(before)) ?? 0;
        double added = input.Collectible is ItemIngot ? BitsPerIngot
            : MetalValue(Math.Max(0, CountMetal(anvil.Voxels) - before));
        double? carried = SavedAllowance(input);
        work.Attributes.SetDouble(Balance, existing + (carried ?? added));
        if (carried.HasValue) MarkBonus(work);
        return placed;
    }

    // The getter is reached only after the upstream threshold and material checks.
    // Both a successful inventory transfer and its ground-drop fallback pay this stack.
    private static ItemStack? RecordPayout(ItemStack? bits, BlockEntityAnvil anvil)
    {
        var work = anvil.WorkItemStack;
        if (bits == null || work == null) return bits;
        double remaining = work.Attributes.HasAttribute(Balance) ? work.Attributes.GetDouble(Balance)
            : MetalValue(CountMetal(anvil.Voxels) + 1); // older in-progress work, first observed paid split
        work.Attributes.SetDouble(Balance, remaining - bits.StackSize);
        return bits;
    }

    // Attach to the exact recipe output before inventory insertion or a ground drop.
    // Ordinary products retain their existing stacking attributes.
    private static ItemStack Finish(ItemStack result, BlockEntityAnvil anvil)
    {
        var work = anvil.WorkItemStack;
        if (anvil.Api.Side != EnumAppSide.Server || work?.Attributes.GetBool(Bonus) != true
            || !work.Attributes.HasAttribute(Balance) || result.StackSize <= 0) return result;
        double available = Math.Max(0, work.Attributes.GetDouble(Balance));
        if (MetPatches.CarriesMakersMark(result, anvil.Api) || FullSalvage(voxelsIn!(result, anvil.Api)) > available + 0.000001)
            result.Attributes.SetDouble(Allowance, available / result.StackSize);
        return result;
    }

    private static double? SavedAllowance(ItemStack stack)
    {
        // Toolsmith 1.2.18 persists the actual head through bundling, fitting and disassembly.
        if (stack.Attributes.HasAttribute(Allowance)) return stack.Attributes.GetDouble(Allowance);
        var head = stack.Attributes.GetItemstack("tinkeredToolHead");
        return head?.Attributes.HasAttribute(Allowance) == true ? head.Attributes.GetDouble(Allowance) : null;
    }

    private static void Assembled(ItemSlot[] allInputSlots, ItemSlot outputSlot, IRecipeBase byRecipe, ICoreAPI ___api)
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
            // A forged part used as a crafting tool stays in its slot.
            int consumed = 1;
            if (byRecipe is GridRecipe grid)
            {
                consumed = 0;
                foreach (var ingredient in grid.RecipeIngredients)
                    if (ingredient is CraftingRecipeIngredient ing && ing.SatisfiesAsIngredient(part, false))
                    { consumed = ing.Consume ? ing.Quantity : 0; break; }
            }
            if (consumed <= 0) continue;
            double? allowance = SavedAllowance(part);
            cappedPartConsumed |= allowance.HasValue;
            total += consumed * (allowance ?? FullSalvage(voxelsIn!(part, ___api)) / part.StackSize);
        }
        if (cappedPartConsumed) output.Attributes.SetDouble(Allowance, total / output.StackSize);
    }

    private static void ClampSalvage(ItemStack brokenStack, ref ItemStack? __result)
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
