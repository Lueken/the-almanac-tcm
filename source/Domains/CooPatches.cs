using System;
using System.Collections.Generic;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace AlmanacTcm.Domains;

/// <summary>
/// COO hooks (rank-bonus-design §COO, ruled 2026-07-09; technique-maps §COO; seams verified
/// against the LIVE 1.22.3 binaries 2026-07-21).
///
/// The core problem this file solves: cooking COMPLETES UNATTENDED. DoSmelt (meal pot and
/// direct-heat), IncrementallyBake (oven) and grindInput (quern) all fire with no player in
/// scope — verified. So attribution is the xSkills-Ownable shape the technique maps ruled:
/// stamp the cook at their last player-attributed touch, credit at the completion event.
///
///   • lastCook stamp — the firepit GUI open (BlockEntityOpenableContainer.OnReceivedClientPacket,
///     guarded to firepits: the packet fires when a player opens the pit to load it) and the oven
///     load interact (BlockEntityOven.OnInteract, byPlayer in scope). Keyed by BE pos, in-memory
///     (a restart mid-cook only costs that one credit).
///   • meal-pot — BlockCookingContainer.DoSmelt postfix; success-gated by an output transform
///     (a null recipe returns early leaving slots unchanged, so burned/invalid pots bank nothing).
///   • direct-heat — the base CollectibleObject.DoSmelt (fires only for collectibles that do NOT
///     override it, so crucibles/pots route to their own patches); gated on SmeltingType
///     Cook/Bake so ores and ceramics never bank COO. ACA's ItemExpandedRawFood overrides DoSmelt
///     (the Harmony override rule) and gets its own conditional hook.
///   • oven baking — IncrementallyBake prefix/postfix pair detects the slot's stack transform
///     (per-tick calls bank nothing until the bake actually converts); credits the stamped loader.
///   • quern milling — grindInput postfix reads the BE's own playersGrinding dict (the game
///     tracks the cranking players); RULED COO 50 / FAR 50, one listener grants both halves.
///     The automated (mechanized) quern credits nobody — automation stays vanilla, the PAN
///     machine precedent.
///   • juicing / prep-table — player-attributed direct postfixes (unchanged from 1a).
///
/// Still unwired (seafarer/ACA decompiles pending, the verify-before-hook rule): griddling,
/// bowl mixing, rack drying, salt evaporation.
/// </summary>
public static class CooPatches
{
    private static AlmanacTcmModSystem? Core => AlmanacTcmModSystem.ServerInstance;
    private static ICoreServerAPI? sapi;

    /// <summary>BE pos -> the last player to open/load that cooking apparatus (the cook).
    /// In-memory: the durable record is the banked practice itself.</summary>
    private static readonly Dictionary<string, string> lastCook = new();

    /// <summary>Press pos -> litres of juice that press has already been paid for (LGD-109).
    /// In-memory on purpose: the durable record is the banked practice itself, and the mash
    /// carries its own running total, so the only thing lost on restart is the high-water mark.
    /// Entries are dropped when the press empties, which bounds this to presses holding mash.</summary>
    private static readonly Dictionary<string, double> pressPaidLitres = new();

    private static string PosKey(BlockPos pos) => $"{pos.X}/{pos.Y}/{pos.Z}";

    public static void RegisterServer(ICoreServerAPI api)
    {
        sapi = api;
    }

    public static void PatchConditional(ICoreAPI api, Harmony harmony)
    {
        // --- the cook stamp ---------------------------------------------------------------
        // The physical right-click on the firepit block (BlockFirepit.OnBlockInteractStart,
        // declared :69496) — opening the pit to load it IS the cook's touch. (The 0.3.136 attempt
        // used the openable-container packet handler, which turned out to be declared only on
        // BlockEntity itself, so that hook warn-skipped at boot and nothing ever stamped.)
        Hook(api, harmony, "Vintagestory.GameContent.BlockFirepit", "OnBlockInteractStart", nameof(FirepitInteractPostfix), "COO firepit cook-stamp");
        // Oven baking — credit at PICKUP of the finished good (RULED 2026-07-21, replacing the
        // in-oven transform crediting which paid per stage and only tagged the first loaf). The
        // picker is in scope, so no cook-stamp is needed: the interact pair diffs the oven's
        // slots and credits each finished bake taken (dough/partbaked back out = nothing,
        // charred = the logged refusal).
        HookPairDeclared(api, harmony, "Vintagestory.GameContent.BlockEntityOven", "OnInteract",
            nameof(OvenTakePrefix), nameof(OvenTakePostfix), "COO oven baking (credit at pickup)", Priority.First);

        // --- the completion sinks ---------------------------------------------------------
        HookPair(api, harmony, "Vintagestory.GameContent.BlockCookingContainer", "DoSmelt",
            nameof(SmeltPrefix), nameof(MealPotPostfix), "COO meal-pot");
        HookPair(api, harmony, "Vintagestory.API.Common.CollectibleObject", "DoSmelt",
            nameof(SmeltPrefix), nameof(DirectHeatPostfix), "COO direct-heat");
        if (api.ModLoader.IsModEnabled("aculinaryartillery"))
            HookPair(api, harmony, "ACulinaryArtillery.ItemExpandedRawFood", "DoSmelt",
                nameof(SmeltPrefix), nameof(DirectHeatPostfix), "COO direct-heat (ACA)");
        // Prefix as well as postfix since 0.4.38: the grind CONSUMES the input, so the grower's
        // mark has to be captured before it is gone and re-applied to the flour after.
        // Priority.First on the PREFIX, and it is load-bearing whenever ACA is installed.
        //
        // ACA registers its own bool-returning prefix on this same method
        // (BlockEntityQuernPatch.grindInputWIthInheritedAttributes, verified against 2.0.0-dev.21).
        // When the ground output is an IExpandedFood it runs EF's own attribute inheritance, then
        // repeats vanilla's merge-or-spawn dance itself, then returns false to skip the original.
        // Our prefix has to lift the mark off the output slot BEFORE that runs, or ACA's merge
        // compares marked flour against plain and takes the spawn branch, ejecting it unmarked.
        // That is precisely the bug fixed on 2026-08-13, and load order alone would bring it back.
        // Neither patch declared a priority, so the order was whatever Harmony happened to pick.
        HookPairDeclared(api, harmony, "Vintagestory.GameContent.BlockEntityQuern", "grindInput",
            nameof(QuernPrefix), nameof(QuernPostfix), "COO+FAR quern milling", Priority.First);

        // --- player-attributed verbs (1a, unchanged) ---------------------------------------
        Hook(api, harmony, "Vintagestory.GameContent.BlockEntityFruitPress", "OnBlockInteractStop", nameof(JuicePostfix), "COO juicing");
        // Pie assembly: credited at the CRUST, which is the one interact that finishes a pie.
        // The base and the four fillings each grant nothing on purpose (see PieCrustPostfix).
        HookPairDeclared(api, harmony, "Vintagestory.GameContent.BlockEntityPie", "OnInteract",
            nameof(PieCrustPrefix), nameof(PieCrustPostfix), "COO pie assembly", Priority.First);

        // --- the seafarer stations (all seams verified against seafarer 0.5.15, 2026-07-21) ---
        if (api.ModLoader.IsModEnabled("seafarer"))
        {
            Hook(api, harmony, "Seafarer.BlockEntityPrepTable", "OnInteract", nameof(PrepPostfix), "COO prep-table");
            // Griddle: player-attributed load (TryPutFood :868) stamps the cook; the hearth tick
            // completes unattended (CompleteCooking :1015) and credits the stamp.
            HookDeclared(api, harmony, "Seafarer.BlockEntityGriddleHearth", "TryPutFood", nameof(GriddleLoadPostfix), "COO griddle cook-stamp");
            HookDeclared(api, harmony, "Seafarer.BlockEntityGriddleHearth", "CompleteCooking", nameof(GriddleCompletePostfix), "COO griddling");
            // Rack drying: credit at take-out of a TRANSITIONED stack (placement grants nothing,
            // the anti-farm ruling; a fresh item taken straight back is still pending its dry).
            HookPairDeclared(api, harmony, "Seafarer.BlockEntityDryingFrame", "TryTake",
                nameof(DryTakePrefix), nameof(DryTakePostfix), "COO rack drying (frame)");
            // Salt evaporation: TryHarvest (:2244) is CanHarvest-gated, player in scope.
            HookDeclared(api, harmony, "Seafarer.BlockEntitySaltPan", "TryHarvest", nameof(SaltHarvestPostfix), "COO salt evaporation");
        }

        // --- the ACA stations (verified against ACA 2.0.0-dev.21, 2026-07-21) ---------------
        if (api.ModLoader.IsModEnabled("aculinaryartillery"))
        {
            // Mixing bowl: the quern shape exactly — the BE tracks its cranking players
            // (playersMixing :778) and an automated flag; mixInput (:1034) fires on completion.
            HookPairDeclared(api, harmony, "ACulinaryArtillery.BlockEntityMixingBowl", "mixInput",
                nameof(MixingPrefix), nameof(MixingPostfix), "COO bowl mixing");
            // The bowl's cook OF RECORD, because playersMixing alone is a race: SetPlayerMixing
            // removes a cranker the instant the hold ends and entries expire after ONE second
            // (dev.21 :425, :445), so whether anyone is still in the dict at the completion tick
            // is timing. Every other station already solves this the same way: any right-click on
            // the apparatus records the cook. The crank dict stays the PREFERRED source (it knows
            // who actually turned the handle); this is the fallback that cannot miss.
            HookDeclared(api, harmony, "ACulinaryArtillery.BlockEntityMixingBowl", "OnPlayerRightClick",
                nameof(ApparatusInteractPostfix), "COO bowl cook-stamp");
            // Meat hooks: the second rack-drying BE (one verb, two racks — the casting-merge
            // precedent). Same TryTake signature as the seafarer frame, one shared pair.
            HookPairDeclared(api, harmony, "ACulinaryArtillery.BlockEntityMeatHooks", "TryTake",
                nameof(DryTakePrefix), nameof(DryTakePostfix), "COO rack drying (meat hooks)");
            // Saucepan simmering: the pan rides the firepit input slot, ingredients ride the
            // firepit's cooking slots, and BlockSaucepan.DoSmelt builds the result as a clone of
            // the recipe's SmeltedStack (verified dev.21), so provenance dies there without this.
            HookPairDeclared(api, harmony, "ACulinaryArtillery.BlockSaucepan", "DoSmelt",
                nameof(SimmerPrefix), nameof(SimmerPostfix), "COO saucepan simmering (provenance)");
            // The EXPANDED OVEN needs nothing, verified against dev.21 and worth recording so
            // nobody re-audits it: BlockEntityExpandedOven overrides only OnBurnTick and
            // IncrementallyBake, and both scale dt then CALL BASE, so the char clock (patched on
            // the vanilla base method) still runs inside the base call, and the take-stamp rides
            // OnInteract, which it does not override at all.
        }

        // --- the stone bake oven (all seams verified against stonebakeoven 1.3.8, 2026-08-13) ---
        // A four-block estate that is NOT the clay oven: the baking top reimplements its own bake
        // loop on BlockEntityDisplay, so none of the clay-oven hooks reach it, and it has baked
        // anonymously (no stamp, no char clock, no practice) since the mod entered the pack. The
        // signatures line up with the clay oven's by parameter name, so the SAME prefix/postfix
        // pair serves both ovens (the casting-merge precedent), and the char clock hooks its
        // IncrementallyBake from CooBonusPatches the same way.
        if (api.ModLoader.IsModEnabled("stonebakeoven"))
        {
            HookPairDeclared(api, harmony, "StoneBakeOven.BlockEntityOvenBakingTop", "OnInteract",
                nameof(OvenTakePrefix), nameof(OvenTakePostfix), "COO stone-oven baking (stamp + credit at pickup)", Priority.First);
            // The cooking top is a stove whose InventoryCookingTop : InventorySmelting, so the
            // meal-pot and saucepan seams already resolve its POSITION; what nobody ever wrote was
            // a cook OF RECORD for that position (the firebox stamp lands on the controller's pos,
            // one block over). One adapter closes the whole gap for pots AND saucepans at once.
            HookDeclared(api, harmony, "StoneBakeOven.BlockEntityOvenCookingTop", "OnPlayerRightClick",
                nameof(ApparatusInteractPostfix), "COO stone cooking-top cook-stamp");
        }
    }

    private static void Hook(ICoreAPI api, Harmony harmony, string typeName, string method, string postfix, string label)
    {
        var t = AccessTools.TypeByName(typeName);
        var m = t == null ? null : AccessTools.Method(t, method);
        if (m == null) { TcmLog.Warn(api, $"{label} seam not found ({typeName}.{method}); that verb is inactive this build"); return; }
        harmony.Patch(m, postfix: new HarmonyMethod(AccessTools.Method(typeof(CooPatches), postfix)));
        TcmLog.Info(api, $"{label} hooked ({typeName}.{method})");
    }

    private static void HookPair(ICoreAPI api, Harmony harmony, string typeName, string method, string prefix, string postfix, string label)
    {
        var t = AccessTools.TypeByName(typeName);
        var m = t == null ? null : AccessTools.Method(t, method);
        if (m == null) { TcmLog.Warn(api, $"{label} seam not found ({typeName}.{method}); that verb is inactive this build"); return; }
        harmony.Patch(m,
            prefix: new HarmonyMethod(AccessTools.Method(typeof(CooPatches), prefix)),
            postfix: new HarmonyMethod(AccessTools.Method(typeof(CooPatches), postfix)));
        TcmLog.Info(api, $"{label} hooked ({typeName}.{method})");
    }

    /// <summary>DECLARED-strict single postfix (the trough lesson: never let AccessTools walk
    /// silently up the hierarchy on an override-sensitive seam).</summary>
    private static void HookDeclared(ICoreAPI api, Harmony harmony, string typeName, string method, string postfix, string label)
    {
        var t = AccessTools.TypeByName(typeName);
        var m = t == null ? null : AccessTools.DeclaredMethod(t, method);
        if (m == null) { TcmLog.Warn(api, $"{label} seam not found ({typeName} does not DECLARE {method}); that verb is inactive this build"); return; }
        harmony.Patch(m, postfix: new HarmonyMethod(AccessTools.Method(typeof(CooPatches), postfix)));
        TcmLog.Info(api, $"{label} hooked ({typeName}.{method}, declared)");
    }

    /// <param name="prefixPriority">Harmony priority for the PREFIX only. Defaults to Normal.
    /// Raise it when another mod prefixes the same method and our prefix has to win the race, which
    /// is the quern's situation: see the ACA note at the grind hook.</param>
    private static void HookPairDeclared(ICoreAPI api, Harmony harmony, string typeName, string method, string prefix, string postfix, string label,
        int prefixPriority = Priority.Normal)
    {
        var t = AccessTools.TypeByName(typeName);
        var m = t == null ? null : AccessTools.DeclaredMethod(t, method);
        if (m == null) { TcmLog.Warn(api, $"{label} seam not found ({typeName} does not DECLARE {method}); that verb is inactive this build"); return; }
        harmony.Patch(m,
            prefix: new HarmonyMethod(AccessTools.Method(typeof(CooPatches), prefix)) { priority = prefixPriority },
            postfix: new HarmonyMethod(AccessTools.Method(typeof(CooPatches), postfix)));
        TcmLog.Info(api, $"{label} hooked ({typeName}.{method}, declared{(prefixPriority == Priority.Normal ? "" : $", prefix priority {prefixPriority}")})");
    }

    // ------------------------------------------------------------ the cook stamp

    /// <summary>Right-clicking a firepit (opening it to load, adding fuel) marks the player as
    /// the pit's cook. Keyed by the firepit BE's position — the same pos InventorySmelting
    /// carries into DoSmelt, so the completion lookup matches.
    ///
    /// A COOK IN PROGRESS KEEPS ITS COOK (0.5.16, LGD-99). The stamp transferred on EVERY
    /// interact, and "peeking" a pot is an interact, so anyone opening a burning firepit while
    /// a meal cooked became the cook of record and collected the credit at completion — the
    /// reported stolen-XP overnight pots. The pit itself knows when work is mid-flight: it is
    /// burning and its input is still cookable (a raw meal pot or a direct-heat item — the same
    /// classification SmeltPrefix uses). In that state the stamp is locked to its holder; the
    /// cook's own clicks still re-stamp harmlessly, and everything else about the stamp is
    /// unchanged on a cold or empty pit, so handing a dead firepit to the next cook (swap the
    /// pots, light it, claim it) works exactly as before. A peeker is told nothing: the quiet
    /// refusal is the fix, the log line is the trace.</summary>
    public static void FirepitInteractPostfix(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (byPlayer == null || blockSel == null || world?.Side != EnumAppSide.Server) return;
        if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is not BlockEntityFirepit be) return;
        string key = PosKey(be.Pos);
        bool changed = !lastCook.TryGetValue(key, out string? prev) || prev != byPlayer.PlayerUID;

        if (changed && prev != null && be.IsBurning && MidCook(be.inputStack))
        {
            TcmLog.Cat(world.Api, "coo",
                $"firepit at {be.Pos}: {byPlayer.PlayerName} interacted mid-cook; stamp stays with the cook of record");
            return;
        }

        lastCook[key] = byPlayer.PlayerUID;
        if (changed) // one line per cook change, not one per click
            TcmLog.Cat(world.Api, "coo", $"firepit cook stamp: {be.Pos} -> {byPlayer.PlayerName}");
    }

    /// <summary>Is this input stack work still on its way to done — a raw meal pot, or a
    /// direct-heat cookable? The same two shapes DoSmelt completes and the credits pay.</summary>
    private static bool MidCook(ItemStack? input)
    {
        if (input == null) return false;
        if (input.Collectible is BlockCookingContainer) return true; // raw meal pot
        var props = input.Collectible?.CombustibleProps;
        return props != null && (props.SmeltingType == EnumSmeltType.Cook || props.SmeltingType == EnumSmeltType.Bake);
    }

    // ------------------------------------------------------------ oven baking (credit at pickup)

    /// <summary>Snapshot the oven's slots before the interact so the postfix can see what left.
    /// Each slot keeps its code path (which is only ever used to tell "something left this slot"
    /// from "nothing changed") and its BAKE STAGE, classified here while the stack is still in
    /// hand. Classifying in the prefix is what lets both the stamp below and the credit in the
    /// postfix stop guessing the stage from substrings in the code path — see StageOf.</summary>
    public static void OvenTakePrefix(BlockEntity __instance, IPlayer byPlayer, out OvenSlotSnapshot[] __state)
    {
        if (__instance?.Api?.Side != EnumAppSide.Server || byPlayer == null)
        {
            __state = Array.Empty<OvenSlotSnapshot>();
            return;
        }
        var inv = (__instance as BlockEntityContainer)?.Inventory;
        __state = new OvenSlotSnapshot[inv?.Count ?? 0];
        IWorldAccessor? snapWorld = __instance?.Api?.World;
        for (int i = 0; i < __state.Length; i++)
        {
            ItemStack? stack = inv![i]?.Itemstack;
            __state[i] = new OvenSlotSnapshot(
                stack?.Collectible?.Code?.Path,
                snapWorld == null ? OvenStage.NotBakeware : StageOf(snapWorld, stack),
                IsLargeBake(stack?.Collectible),
                // Read BEFORE the stamping pass below, which is the whole point: this has to say
                // what the stack carried on the way IN, not what this interact signed onto it.
                stack?.Attributes?.HasAttribute(CooBonusPatches.CookTierAttr) == true, stack);
        }

        // Stamp the finished loaves HERE, before the interaction can carry one off. The postfix
        // fires after the take, by which point the bread is in the player's hands and finding it
        // again means scanning inventories. In the prefix it is still sitting in a known slot.
        //
        // This also closes COO's documented v1 gap ("oven goods carry no stamp yet"): bread has
        // real nutritionProps, so it is FOOD, so the baker signs it, and since the
        // 2026-08-18 ruling the grower's mark stays on the loaf beside the baker's.
        //
        // The baker, not the taker. XP is credited at pickup by an earlier ruling, but the MARK
        // is provenance: it belongs to whoever loaded and fired the oven, which is exactly what
        // the lastCook map records and what the fuel economy and char clock already read.
        if (__instance?.Api?.Side != EnumAppSide.Server || inv == null || byPlayer == null) return;

        // THE OVEN HAD NO COOK STAMP AT ALL until 0.4.38, and nothing said so. lastCook was
        // written only by the firepit interact and the seafarer griddle load, on the reasoning
        // (line 65-71) that oven XP credits the picker, who is already in scope. True for XP, but
        // it left CookAt returning null for every oven, which silently disabled TWO things:
        // this stamp, and COO's char clock, which patches BlockEntityOven.IncrementallyBake and
        // looks the cook up exactly the same way. The Axis 3 browning lever has never fired.
        //
        // Read BEFORE writing, deliberately. The stamp on a finished loaf belongs to whoever
        // loaded and fired the oven, which is the PREVIOUS interact, not this one. So a loaf baked
        // by A and collected by B still reads as A's work, while B becomes the cook of record for
        // whatever is loaded next. XP keeps crediting the taker under the 2026-07-21 ruling; a
        // mark is provenance, which is a different question.
        IPlayer? baker = CookAt(__instance.Api.World, __instance.Pos) ?? byPlayer;

        int cx = (int)CooDomain.Knob(CooDomain.CxBaking, 1);
        for (int i = 0; i < __state.Length && i < inv.Count; i++)
        {
            if (__state[i].Path == null) continue;
            // Only FINISHED work gets signed. This was four substring tests (dough / partbaked /
            // -raw / charred) until 0.5.8. They read the vanilla naming and nothing else, so
            // ExpandedFoods' plaindoughball-dough — a raw doughball whose path starts with the
            // product name, not with "dough" — passed every one of them and got signed as a
            // cook's finished loaf. The stage classifier replaces all four.
            if (__state[i].Stage != OvenStage.Finished) continue;

            ItemStack? loaf = inv[i]?.Itemstack;
            if (loaf == null) continue;
            // FOOD ONLY, and it must be the guard rather than the code-path filter above. The
            // oven's inventory includes its FUEL slot, so without this the firewood got stamped
            // too, and since attributes are part of stack identity, attributed firewood stopped
            // merging with plain firewood: you could load one log at a time instead of six.
            // Regression found in play 2026-08-13, same day it shipped.
            //
            // PIES pass a different way (added 2026-08-13). A pie's nutrition is computed from its
            // CONTENTS via a GetNutritionProperties override, so the NutritionProps FIELD that
            // IsDirectlyEdible reads is null and pies were silently never signed. A baked pie is a
            // finished dish a player eats, so the baker owns it, same as bread. The satiety ruling
            // ("pies would be pushed too far") holds: BlockPie.GetNutritionHealthMul builds its own
            // array and never calls the BlockMeal base our satiety patch rides, and the patch now
            // guards against pies explicitly anyway.
            bool signable = Engine.FoodProvenance.IsDirectlyEdible(loaf.Collectible)
                || loaf.Block is BlockPie;
            if (!signable) continue;
            if (loaf.Attributes.HasAttribute(CooBonusPatches.CookTierAttr)) continue; // already signed
            CooBonusPatches.StampCooked(loaf, baker, cx);
            inv[i].MarkDirty();
        }
    }

    /// <summary>RULED 2026-07-21: baking XP fires on PICKUP of the finished good, one credit per
    /// loaf taken. Dough or a par-baked loaf taken back out is unfinished work (nothing); a
    /// charred pickup is the ruin (logged, nothing). Batches are batch-friendly by construction:
    /// each slot's take is its own context.
    ///
    /// The stage now comes from the prefix's classifier instead of substring tests on the code
    /// path, which fixes three ways this seam paid for work nobody did (all found 2026-09-10):
    ///
    ///  1. FUEL. The oven's inventory includes its fuel slot, and vanilla's TryTake walks that
    ///     slot FIRST (BEClayOven.cs:318 counts down from bakeableCapacity), so firewood can be
    ///     put into an unlit oven and taken straight back out. "firewood" starts with neither
    ///     "dough" nor anything else the old filters looked for, so every put-and-take cycle
    ///     banked a full baking credit, throttled only by the 2s dedup bucket. This is the same
    ///     hole the STAMP path found and closed on 2026-08-13 with its food guard; the credit
    ///     path beside it was never given the same treatment.
    ///  2. RAW PIES. A pie's states are raw / partbaked / perfect / charred, and "pie-raw" is
    ///     caught by none of the old tests, so an unbaked pie taken back out paid in full.
    ///  3. MODDED DOUGH. ExpandedFoods' plaindoughball-dough does not start with "dough".
    ///
    /// Fuel is now NotBakeware and is refused on that ground rather than on being inedible, which
    /// is the honest reason: the oven never bakes it.</summary>
    public static void OvenTakePostfix(BlockEntity __instance, IPlayer byPlayer, OvenSlotSnapshot[]? __state)
    {
        // NO SNAPSHOT, NO DIFF (0.6.1). Harmony skips a prefix that takes a reference-type
        // argument (byPlayer here) once an earlier prefix on the same method has returned false,
        // but it always runs the postfix, so __state arrives null. The live pack carries two
        // other patches on BlockEntityOven.OnInteract (the trace read OnInteract_Patch3), loading
        // firewood took that path, and this method threw on __state.Length inside the server's
        // interact handler, which disconnected the player. Reported against 0.5.17 with ACA
        // 2.0.0-dev.28 and EF 2.0.0-dev.16. Without a before-state we cannot verify a pickup.
        if (__state == null || byPlayer == null || __instance?.Api?.Side != EnumAppSide.Server) return;
        var inv = (__instance as BlockEntityContainer)?.Inventory;
        if (inv == null) return;

        for (int i = 0; i < __state.Length && i < inv.Count; i++)
        {
            string? before = __state[i].Path;
            var remaining = inv[i]?.Itemstack;
            if (remaining != null && (before == null || remaining.StackSize > __state[i].Count))
                lastCook[PosKey(__instance.Pos)] = byPlayer.PlayerUID;
            if (before == null) continue;
            // Pickup copies the signature into the player's stack. Undo our provisional
            // signature on loaves still in the oven so each can earn its own first pickup.
            if (remaining != null && ReferenceEquals(remaining, __state[i].Stack)
                && !__state[i].AlreadySigned && __state[i].Stage == OvenStage.Finished
                && remaining.Attributes.HasAttribute(CooBonusPatches.CookTierAttr))
            {
                remaining.Attributes.RemoveAttribute(CooBonusPatches.CookTierAttr);
                remaining.Attributes.RemoveAttribute(CooBonusPatches.CookByAttr);
                remaining.Attributes.RemoveAttribute(CooBonusPatches.CookByNameAttr);
                remaining.Attributes.RemoveAttribute(CooBonusPatches.CookCxAttr);
                inv[i].MarkDirty();
            }
            if (remaining?.Collectible?.Code?.Path == before && remaining.StackSize >= __state[i].Count) continue;

            switch (__state[i].Stage)
            {
                case OvenStage.Finished:
                    // PAY FOR THE BAKE ONCE (LGD-107: a cooked pie put back in the oven and taken
                    // straight out again granted Cooking a second time, a repeatable farm — and
                    // at DOUBLE rate, since a pie is a Large bake and takes the ×2 below).
                    //
                    // The stage classifier answers "where on its own baking chain does this stack
                    // sit", which is the right question for telling dough from bread from char. It
                    // cannot answer "did this oven just do that work", and a finished good is
                    // finished whether it was baked here a moment ago or carried in from a chest.
                    // So every re-insertion read as a fresh finished pickup. Same shape as the
                    // fuel hole closed in 0.5.8: the filter described the item, not the labour.
                    //
                    // The cook's signature is the record that the work was already paid for. The
                    // prefix signs a finished good as it leaves and skips anything already signed,
                    // so "it arrived signed" means some earlier pickup banked it. Persisted on the
                    // stack, so it survives the chest, the trip and the restart.
                    //
                    // Narrow and deliberate: this only ever WITHHOLDS credit from a stack that was
                    // already signed, so no legitimate first bake loses anything. A finished bake
                    // the prefix cannot sign (neither directly edible nor a BlockPie — no vanilla
                    // or pack item is known to qualify, since bakingProperties in practice means
                    // food) keeps today's behaviour and stays theoretically re-farmable. Left that
                    // way on purpose rather than refusing credit to anything unsigned, which would
                    // silently stop paying for a modded baked good instead of double-paying.
                    if (__state[i].AlreadySigned)
                    {
                        TcmLog.Cat(__instance.Api, "coo",
                            $"re-bake pickup at {__instance.Pos} slot {i}: {before} already signed, no practice");
                        break;
                    }
                    // CREDIT THE OVEN LOAD, NOT THE CLICK (2026-09-10). Baking pays once per
                    // finished good taken, which is right for loaves and quietly wrong for a
                    // pie: a pie is a LargeItem, so it takes the whole oven (BEClayOven.cs:98
                    // switches to SingleCenter), and one pie was banking a quarter of what four
                    // loaves banked out of the same oven, the same fuel and the same wait, while
                    // costing four dough and eight filling units to build. Doubled rather than
                    // quadrupled: a pie is one dish and four loaves are four, so parity is not
                    // the target, and the lean on this domain is downward.
                    Core?.Ledger?.Log(byPlayer, CooDomain.Code, CooDomain.TechBaking,
                        HashCode.Combine("bake", __instance.Pos.X, __instance.Pos.Z, i,
                            __instance.Api.World.ElapsedMilliseconds / 2000),
                        __state[i].Large ? 2.0 : 1.0);
                    break;
                case OvenStage.Ruined:
                    TcmLog.Cat(__instance.Api, "coo",
                        $"charred pickup at {__instance.Pos} slot {i}: {before} - ruined, no practice");
                    break;
                default: // unfinished work back out, or fuel: neither is a bake
                    break;
            }
        }
    }

    // ------------------------------------------------------- the bake-stage classifier

    /// <summary>What one oven slot held when the interact began.</summary>
    public readonly struct OvenSlotSnapshot
    {
        public readonly string? Path;
        public readonly OvenStage Stage;
        /// <summary>This stack monopolised the whole oven while it baked (a pie).</summary>
        public readonly bool Large;
        /// <summary>It already carried a cook's signature when this interact began, so an
        /// earlier pickup has already been paid for it (LGD-107).</summary>
        public readonly bool AlreadySigned;

        public readonly ItemStack? Stack;
        public readonly int Count;

        public OvenSlotSnapshot(string? path, OvenStage stage, bool large, bool alreadySigned = false, ItemStack? stack = null)
        {
            Path = path;
            Stage = stage;
            Large = large;
            AlreadySigned = alreadySigned;
            Stack = stack;
            Count = stack?.StackSize ?? 0;
        }
    }

    /// <summary>Where a stack sits on its own baking chain.</summary>
    public enum OvenStage
    {
        /// <summary>The oven never bakes this. Fuel lives here.</summary>
        NotBakeware,
        /// <summary>Raw or part-baked: a stage the cook wants still comes after this one.</summary>
        Unfinished,
        /// <summary>The good the cook was after.</summary>
        Finished,
        /// <summary>Burnt past the good. The ruin.</summary>
        Ruined,
    }

    /// <summary>The two chain links off a collectible's bakingProperties, or null when it has
    /// none. Read straight off the attribute rather than through BakingProperties.ReadFrom,
    /// which fills a missing temp by calling GetCombustibleProperties(null, ...) and so hands a
    /// null world to any mod that overrides it. Only the links matter here.</summary>
    private static (string? Result, string? Initial)? BakeLinks(CollectibleObject? obj)
    {
        var attr = obj?.Attributes?["bakingProperties"];
        if (attr == null || !attr.Exists) return null;
        return (attr["resultCode"].AsString(), attr["initialCode"].AsString());
    }

    /// <summary>Does this stack take the whole oven while it bakes? Both spellings are checked
    /// because vanilla's own pie.json writes "LargeItem" while the API field the JSON binds to is
    /// matched case-insensitively by Newtonsoft; a raw attribute read is not.</summary>
    private static bool IsLargeBake(CollectibleObject? obj)
    {
        var attr = obj?.Attributes?["bakingProperties"];
        if (attr == null || !attr.Exists) return false;
        return attr["LargeItem"].AsBool(false) || attr["largeItem"].AsBool(false);
    }

    /// <summary>Resolve a chain code to its collectible. Tried as an item first and then as a
    /// block, because chains cross the two: EF bakes the mushroom BLOCK into a cookedmushroom
    /// ITEM, while a pie stays a block the whole way.</summary>
    private static CollectibleObject? ChainTarget(IWorldAccessor world, string? code)
    {
        if (code == null) return null;
        var loc = new AssetLocation(code);
        return (CollectibleObject?)world.GetItem(loc) ?? world.GetBlock(loc);
    }

    /// <summary>Classify a stack by walking one link of its own baking chain, so the answer holds
    /// for any mod's chain instead of only for vanilla's naming.
    ///
    /// Two chain shapes exist in the wild, and a rule that reads only one of them gets the other
    /// backwards (census taken 2026-09-10 across survival + ACA + ExpandedFoods, 90-odd stages):
    ///
    ///  - FOUR STAGES, ending in a ruin: raw, part-baked, the good, charred. Vanilla bread and
    ///    pie, EF's plaindoughball, cookedmushroom, pemmican. The ruin is the terminal stage
    ///    (no resultCode).
    ///  - TWO STAGES, ending in the good: it simply cannot burn. EF's roasted peanut, dried
    ///    seaweed, gozinaki, soyprep. Here the TERMINAL stage is what the cook wanted.
    ///
    /// So "terminal" alone does not mean ruined, and the level bands do not settle it either:
    /// pemmican runs 0 / 0.5 / 1.0 / 1.5 and EF's acorn dishes char at 0.85, so any fixed
    /// "done is 0.5" test both misses pemmican's good and pays for its part-bake. What separates
    /// them is whether the stage BEFORE the terminal one was itself baked into being, which the
    /// chain records as initialCode. A stage that was reached by baking and is followed only by
    /// the ruin is the good; a terminal stage whose predecessor was itself baked is the ruin.</summary>
    private static OvenStage StageOf(IWorldAccessor world, ItemStack? stack)
    {
        var links = BakeLinks(stack?.Collectible);
        if (links == null) return OvenStage.NotBakeware;
        var (result, initial) = links.Value;

        if (result == null)
        {
            // Terminal. Ruined only if the stage before it was itself a baked stage.
            var previous = BakeLinks(ChainTarget(world, initial));
            return previous?.Initial != null ? OvenStage.Ruined : OvenStage.Finished;
        }

        // Something comes after this. It is the good only when what comes after is the ruin AND
        // this stage was itself reached by baking - otherwise it is the raw start of a two-stage
        // chain, which is also followed by a terminal stage but has never seen an oven.
        var next = BakeLinks(ChainTarget(world, result));
        bool nextIsTerminal = next != null && next.Value.Result == null;
        return nextIsTerminal && initial != null ? OvenStage.Finished : OvenStage.Unfinished;
    }

    /// <summary>Mark flour the quern ejected because its output slot could not take it. The
    /// expected output collectible comes from the input's own grinding properties, so this only
    /// ever looks at the exact item this grind produced.</summary>
    private static void MarkSpilledGrind(BlockEntity be, ItemStack? source)
    {
        if (be?.Api == null || source?.Collectible == null) return;
        var ground = source.Collectible.GrindingProps?.GroundStack?.ResolvedItemstack?.Collectible;
        if (ground == null) return;

        ICoreAPI api = be.Api;
        int collId = ground.Id;
        var centre = be.Pos.ToVec3d().Add(0.5, 0.5, 0.5);

        api.Event.RegisterCallback(_ =>
        {
            int marked = 0;
            foreach (var e in api.World.GetEntitiesAround(centre, 2f, 2f,
                         ent => ent is EntityItem ei
                                && ei.Itemstack?.Collectible?.Id == collId))
            {
                var stack = (e as EntityItem)?.Itemstack;
                if (stack == null) continue;
                // Carry is idempotent: it skips a stack that already holds the mark, so a second
                // grind cannot re-stamp the same ejected pile.
                Engine.FoodProvenance.Carry(new[] { source }, stack, api);
                marked++;
            }
            if (marked > 0)
                TcmLog.Cat(api, "far", $"quern spill at {be.Pos}: {marked} ejected stack(s) carried the grower's mark");
        }, 100);
    }

    private static IPlayer? CookAt(IWorldAccessor world, BlockPos? pos)
    {
        if (pos == null || !lastCook.TryGetValue(PosKey(pos), out string? uid) || uid == null) return null;
        return world.PlayerByUid(uid);
    }

    /// <summary>The Phase 2 levers (CooBonusPatches: fuel economy, char clock) read the same
    /// lastCook stamp this file writes — one attribution, shared.</summary>
    public static IPlayer? CookAtPublic(IWorldAccessor world, BlockPos? pos) => CookAt(world, pos);

    // ------------------------------------------------------------ smelt completion (pot + direct)

    public readonly record struct SmeltState(BlockPos? Pos, int InId, int InSize, int OutId, int OutSize, bool Cookable,
        int Cs0Id = -1, int Cs0Size = 0);

    /// <summary>Shared DoSmelt prefix. The provider the firepit passes is its INVENTORY, not the
    /// BE (smeltItems :58732 hands over InventorySmelting — the 0.3.136 null-pos bug), so the pos
    /// comes from InventorySmelting.pos (:106652), with the BE cast kept for providers that do
    /// pass a block entity. Both slots are captured: the normal meal lands in the OUTPUT slot
    /// (:142621) but the CooksInto path returns it in the INPUT slot (:142612).
    ///
    /// COOKING SLOT 0 IS CAPTURED TOO (0.5.16, LGD-168). The cooksInto path parks its PRODUCT
    /// there, and the vessel conversion in the input slot is the only other trace it leaves. A
    /// pot whose dirtied form is ITSELF — Conjunction's rust-touched pot, the bloom's dedicated
    /// vessel, or any vanilla pot that is already dirty — converts to the same collectible, so
    /// the input slot reads unchanged and the old two-slot gate called the cook a no-op. First
    /// bloom fix in a clean pot paid (the pot visibly converted, which is why the 2026-08-17
    /// playtest banked); every one after it, in the pot the bloom had claimed, paid nothing.</summary>
    public static void SmeltPrefix(ISlotProvider cookingSlotsProvider, ItemSlot inputSlot, ItemSlot outputSlot, out SmeltState __state)
    {
        var props = inputSlot?.Itemstack?.Collectible?.CombustibleProps;
        bool cookable = props != null && (props.SmeltingType == EnumSmeltType.Cook || props.SmeltingType == EnumSmeltType.Bake);
        BlockPos? pos = (cookingSlotsProvider as BlockEntity)?.Pos ?? (cookingSlotsProvider as InventorySmelting)?.pos;
        ItemStack? cs0 = cookingSlotsProvider?.Slots is { Length: > 0 } cs ? cs[0]?.Itemstack : null;
        __state = new SmeltState(pos,
            inputSlot?.Itemstack?.Collectible?.Id ?? -1, inputSlot?.Itemstack?.StackSize ?? 0,
            outputSlot?.Itemstack?.Collectible?.Id ?? -1, outputSlot?.Itemstack?.StackSize ?? 0, cookable,
            cs0?.Collectible?.Id ?? -1, cs0?.StackSize ?? 0);
    }

    /// <summary>Meal pot: the recipe path returns early on a null/burned/invalid match leaving the
    /// slots untouched, so a slot transform IS the success gate (ruled: burned banks nothing).</summary>
    public static void MealPotPostfix(IWorldAccessor world, ISlotProvider cookingSlotsProvider, ItemSlot inputSlot, ItemSlot outputSlot, SmeltState __state)
    {
        if (world?.Side != EnumAppSide.Server) return;
        // Success = any slot the two paths write to transformed: input/output (normal meals,
        // first-time vessel conversions) OR cooking slot 0 (the cooksInto product — the only
        // trace left when the vessel's dirtied form is itself; see the prefix note, LGD-168).
        ItemStack? cs0After = cookingSlotsProvider?.Slots is { Length: > 0 } csa ? csa[0]?.Itemstack : null;
        bool cs0Changed = (cs0After?.Collectible?.Id ?? -1) != __state.Cs0Id
            || (cs0After?.StackSize ?? 0) != __state.Cs0Size;
        if (!Changed(inputSlot, outputSlot, __state) && !cs0Changed) return;
        IPlayer? cook = CookAt(world, __state.Pos);
        if (cook == null)
        {
            TcmLog.Cat(world.Api, "coo", $"meal-pot completed at {__state.Pos?.ToString() ?? "unknown pos"} but no cook stamped; uncredited");
            return;
        }
        // Alchemical matter abstains from COO entirely (RULED 2026-08-17: all processing of
        // Conjunction items is ALC). Detection is the soft-integration attribute
        // tcmCraftDomain=ALC on the item type; on the cooksInto path the product sits in
        // cooking slot 0 post-smelt. No cook stamp, no serving proc: this is the work of
        // the alchemist, not the kitchen.
        var alcProduct = cookingSlotsProvider?.Slots is { Length: > 0 } cs ? cs[0]?.Itemstack : null;
        if (IsAlcMatter(alcProduct))
        {
            // Credit scales with servings produced (the product stack IS the serving count
            // on the cooksInto path), and the bucket is per-completion like the quern's:
            // the 30s mealpot bucket under-read batch work (6 fixed riftbloom banked one
            // flat credit — found in game 2026-08-17; same lesson as the 0.3.136 quern).
            int servings = Math.Max(1, alcProduct!.StackSize);
            TcmLog.Cat(world.Api, "coo", $"alchemical matter at the pot ({alcProduct.Collectible?.Code?.Path} x{servings}) -> ALC reagentwork x{servings}, COO abstains");
            Core?.Ledger?.Log(cook, AlcDomain.Code, AlcDomain.TechReagentWork,
                HashCode.Combine("reagentpot", __state.Pos!.X, __state.Pos.Z, world.ElapsedMilliseconds / 4000),
                servings);
            return;
        }

        TcmLog.Cat(world.Api, "coo", $"meal-pot completed at {__state.Pos} -> {cook.PlayerName}");
        Core?.Ledger?.Log(cook, CooDomain.Code, CooDomain.TechMealPot,
            HashCode.Combine("mealpot", __state.Pos!.X, __state.Pos.Z, world.ElapsedMilliseconds / 30000));

        // Phase 2: the cook stamp (one stamp, three jobs) + the Axis 4 extra-serving proc.
        // The meal is the stack in whichever slot CHANGED: vanilla finishes a meal into the
        // OUTPUT slot (:142621) on the normal path but into the INPUT slot (:142612) on the
        // CooksInto path — and a blind output-first pick stamps whatever junk happened to sit
        // in output while the real pot goes unstamped (the 0.3.149 playtest miss).
        ItemStack? meal = null;
        if ((outputSlot?.Itemstack?.Collectible?.Id ?? -1) != __state.OutId
            || (outputSlot?.Itemstack?.StackSize ?? 0) != __state.OutSize) meal = outputSlot?.Itemstack;
        if (meal == null && ((inputSlot?.Itemstack?.Collectible?.Id ?? -1) != __state.InId
            || (inputSlot?.Itemstack?.StackSize ?? 0) != __state.InSize)) meal = inputSlot?.Itemstack;

        // CooksInto corrections (the rust-touched-pot find, 2026-08-17): on that path
        // vanilla parks the VESSEL in the input slot and the product in cooking slot 0
        // (BlockCookingContainer.DoSmelt :187-194), so the changed-slot pick above lands
        // on the pot and hands cookware a cook's mark (this also stamped vanilla dirty
        // pots after candle/potash making). Never stamp a vessel; redirect to the product.
        if (meal?.Collectible is BlockCookingContainer)
        {
            meal = cookingSlotsProvider?.Slots is { Length: > 0 } slots ? slots[0]?.Itemstack : null;
            if (meal != null)
                TcmLog.Cat(world.Api, "coo", $"cooksInto path: redirected stamp from vessel to product {meal.Collectible?.Code?.Path}");
        }

        CooBonusPatches.StampCooked(meal, cook, (int)CooDomain.Knob(CooDomain.CxMealpot, 1));
        // Anchor the stamp to the firepit's position too: the pack converts fresh-cooked pots
        // into differently-coded stacks (attrs discarded), so the serve heals from this store.
        CooBonusPatches.StoreStampAt(__state.Pos, cook, (int)CooDomain.Knob(CooDomain.CxMealpot, 1));
        if (meal != null)
            TcmLog.Cat(world.Api, "coo", $"cook stamp -> {meal.Collectible?.Code?.Path} (tier {CooDomain.LevelOf(cook)}) + position store");
        double procT = CooDomain.BonusT(CooDomain.LevelOf(cook));
        if (meal != null && procT > 0
            && world.Rand.NextDouble() < procT * CooDomain.Knob(CooDomain.ServingProcGm, 0.25))
        {
            float servings = (float)meal.Attributes.GetDecimal("quantityServings", 0.0);
            if (servings >= 1)
            {
                meal.Attributes.SetFloat("quantityServings", servings + 1f);
                TcmLog.Cat(world.Api, "coo", $"exceptional batch at {__state.Pos}: {servings} -> {servings + 1} servings for {cook.PlayerName}");
                (cook as IServerPlayer)?.SendMessage(Vintagestory.API.Config.GlobalConstants.GeneralChatGroup,
                    Vintagestory.API.Config.Lang.Get("almanactcm:pot-stretched"), EnumChatType.Notification);
            }
        }
    }

    /// <summary>Direct-heat: only the kitchen class (Cook/Bake input) banks — an ore nugget or a
    /// fired ceramic riding some future collectible's base DoSmelt must never credit COO. The
    /// charred gate applies here too (ruled 2026-07-21): "charred" is NOT vanilla for meats —
    /// ExpandedFoods redirects open-flame meat to its own redmeat-charred, the deliberately
    /// inferior lazy product. Charring food over a bare flame is not cooking practice; the
    /// domain pays at the pot, the oven, and the griddle.</summary>
    public static void DirectHeatPostfix(IWorldAccessor world, ItemSlot inputSlot, ItemSlot outputSlot, SmeltState __state)
    {
        if (world?.Side != EnumAppSide.Server || !__state.Cookable || !Changed(inputSlot, outputSlot, __state)) return;

        string? outCode = outputSlot?.Itemstack?.Collectible?.Code?.Path ?? inputSlot?.Itemstack?.Collectible?.Code?.Path;
        if (outCode?.Contains("charred") == true)
        {
            TcmLog.Cat(world.Api, "coo", $"direct-heat at {__state.Pos?.ToString() ?? "?"} produced {outCode} — charred, no practice");
            return;
        }

        IPlayer? cook = CookAt(world, __state.Pos);
        if (cook == null)
        {
            TcmLog.Cat(world.Api, "coo", $"direct-heat completed at {__state.Pos?.ToString() ?? "unknown pos"} but no cook stamped; uncredited");
            return;
        }
        // The spammiest verb in the domain: one wide bucket so a stack of cooked roots is ONE context.
        Core?.Ledger?.Log(cook, CooDomain.Code, CooDomain.TechDirectHeat,
            HashCode.Combine("direct", __state.Pos!.X, __state.Pos.Z, world.ElapsedMilliseconds / 60000));
    }

    private static bool Changed(ItemSlot? inputSlot, ItemSlot? outputSlot, SmeltState s) =>
        (inputSlot?.Itemstack?.Collectible?.Id ?? -1) != s.InId || (inputSlot?.Itemstack?.StackSize ?? 0) != s.InSize
        || (outputSlot?.Itemstack?.Collectible?.Id ?? -1) != s.OutId || (outputSlot?.Itemstack?.StackSize ?? 0) != s.OutSize;

    // ------------------------------------------------------------ quern (the ruled 50/50 split)

    /// <summary>One grind completion: credit every player currently cranking (the BE's own
    /// playersGrinding dict) HALF a share in COO milling and HALF in FAR milling (RULED
    /// 2026-07-08 COO Q3). The automated quern credits nobody.</summary>
    /// <summary>Snapshot the grain before the grind eats it, AND lift any mark off the output slot
    /// so vanilla's merge sees plain flour against plain flour.
    ///
    /// The order matters and is the whole point. Vanilla creates the flour and merges it into the
    /// output slot inside grindInput, so marking the slot from a postfix alone guarantees the NEXT
    /// merge fails on mismatched attributes and ejects that flour unmarked. That broke the ordinary
    /// way a quern is used (a stack in, collected later) even when every grain came from one
    /// farmer. Found in play 2026-08-13.
    ///
    /// Flour is an INGREDIENT (no nutritionProps of its own, verified 1.22.5), so milling carries
    /// the grower's mark rather than handing it to the cook: the farmer keeps it to the oven door.
    /// See docs/design/food-provenance-chain.md.</summary>
    public static void QuernPrefix(BlockEntity __instance, out (ItemStack? input, Engine.FoodProvenance.PendingMerge merge) __state)
    {
        __state = (null, default);
        if (__instance?.Api?.Side != EnumAppSide.Server) return;
        var inv = (__instance as BlockEntityContainer)?.Inventory;
        if (inv == null) return;

        // Quern inventory is [0] input, [1] output. Clone: the real stack is consumed below us.
        ItemStack? input = inv.Count > 0 ? inv[0]?.Itemstack?.Clone() : null;
        var merge = Engine.FoodProvenance.TakeForMerge(inv.Count > 1 ? inv[1]?.Itemstack : null);
        __state = (input, merge);
    }

    public static void QuernPostfix(BlockEntity __instance, (ItemStack? input, Engine.FoodProvenance.PendingMerge merge) __state)
    {
        if (__instance?.Api?.Side != EnumAppSide.Server) return;

        {
            var inv = (__instance as BlockEntityContainer)?.Inventory;
            ItemStack? ground = inv != null && inv.Count > 1 ? inv[1]?.Itemstack : null;
            Engine.FoodProvenance.RestoreAfterMerge(__state.merge, __state.input, ground, __instance.Api);

            // THE SPILL PATH. With the output slot deliberately blocked (a scrap block in the
            // slot so everything ejects into hoppers, which is how an automated mill is actually
            // built) vanilla never puts the flour in the slot at all, so the restore above cannot
            // reach it. Scan the ejected items instead. Same shape as MET's completion stamp,
            // and the same accepted tradeoff: a tight radius and a short window, so unmarked
            // flour a player happened to drop beside the quern in that instant could be caught.
            MarkSpilledGrind(__instance, __state.input);
        }

        // PAY FOR THE GRIND, NOT THE CYCLE (0.5.16, LGD-90). Vanilla's grindInput has a no-op
        // path: when the output slot refuses the merge (a potency-mismatched riftbloom pile, or
        // simply a full flour stack) it tries to eject out a side face, and when THAT face is
        // blocked it returns BEFORE InputSlot.TakeOut(1) — nothing consumed, nothing produced
        // (BEQuern.cs grindInput, the `Replaceable < 6000` return). This postfix paid anyway,
        // so a walled-in quern with a mismatched output stack banked ALC reagentwork every
        // cycle off the same unconsumed bloom, forever. The input is asked instead: no shrink,
        // no grind, no credit. The real eject path consumes and still pays.
        {
            var invNow = (__instance as BlockEntityContainer)?.Inventory;
            ItemStack? inputNow = invNow != null && invNow.Count > 0 ? invNow[0]?.Itemstack : null;
            bool consumed = __state.input != null
                && (inputNow == null
                    || inputNow.Collectible != __state.input.Collectible
                    || inputNow.StackSize < __state.input.StackSize);
            if (!consumed) return;
        }

        if (Traverse.Create(__instance).Field("automated").GetValue<bool>()) return;
        if (Traverse.Create(__instance).Field("playersGrinding").GetValue() is not Dictionary<string, long> grinding
            || grinding.Count == 0) return;

        // Per-grind bucket (a hand grind takes several seconds): each completed grind is its own
        // context and the K cap does the daily throttling. The 0.3.136 30s bucket collapsed a
        // 5-grain session into one credit, which under-read a per-action verb.
        int ctx = HashCode.Combine("quern", __instance.Pos.X, __instance.Pos.Z, __instance.Api.World.ElapsedMilliseconds / 4000);

        // Alchemical matter at the quern is ALC reagentwork, never COO/FAR milling
        // (RULED 2026-08-17). The consumed input was captured by the prefix; the item-type
        // attribute survives on any stack of it.
        bool alcGrind = IsAlcMatter(__state.input);

        // Lime is the mason's grind (RULED 2026-10-08, LGD-140: limestone -> 100% MAS, zero
        // COO/FAR — "grinding limestone grants both Farming and Cooking XP" was the food split
        // applying to stone). Routed by the OUTPUT, not the input name: vanilla grinds
        // limestone, chalk and marble all to `lime`, the same mason's work in three coats, and
        // an output test catches all three without enumerating them. Halite -> salt stays on
        // the food split: salt is the kitchen's matter. Pays the dress verb, MAS's recurring
        // stonecraft row [TUNE].
        bool limeGrind = !alcGrind && __state.input?.Collectible?.GrindingProps?
            .GroundStack?.ResolvedItemstack?.Collectible?.Code?.Path == "lime";

        foreach (string uid in grinding.Keys)
        {
            IPlayer? player = __instance.Api.World.PlayerByUid(uid);
            if (player == null) continue;
            if (alcGrind)
            {
                Core?.Ledger?.Log(player, AlcDomain.Code, AlcDomain.TechReagentWork, ctx);
                continue;
            }
            if (limeGrind)
            {
                Core?.Ledger?.Log(player, MasDomain.Code, MasDomain.TechDress, ctx);
                continue;
            }
            Core?.Ledger?.Log(player, CooDomain.Code, CooDomain.TechMilling, ctx, 0.5);
            Core?.Ledger?.Log(player, FarDomain.Code, FarDomain.TechMilling, ctx, 0.5);
        }
        if (alcGrind && grinding.Count > 0)
            TcmLog.Cat(__instance.Api, "coo", $"alchemical matter at the quern ({__state.input?.Collectible?.Code?.Path}) -> ALC reagentwork, COO/FAR abstain");
        if (limeGrind && grinding.Count > 0)
            TcmLog.Cat(__instance.Api, "coo", $"lime ground at the quern ({__state.input?.Collectible?.Code?.Path}) -> MAS dress, COO/FAR abstain");
    }

    /// <summary>The soft-integration signal (RULED 2026-08-17): item types may declare
    /// attributes.tcmCraftDomain = "ALC" (Conjunction's reagents do) and their processing
    /// then feeds ALC and abstains from COO/FAR. Collectible attributes, so it holds for
    /// every stack of the item and costs nothing when TCM is absent. Internal since 0.5.16:
    /// the barrel seal routes ALC matter too (LGD-91).</summary>
    internal static bool IsAlcMatter(ItemStack? stack)
        => stack?.Collectible?.Attributes?["tcmCraftDomain"]?.AsString() == "ALC";


    // ------------------------------------------------------------ pie assembly

    /// <summary>Did this pie already have its top crust before the interact?</summary>
    public static void PieCrustPrefix(BlockEntityPie __instance, out bool __state)
    {
        // Default TRUE, which is the no-credit answer: a pie we cannot read is not a pie we pay for.
        __state = __instance?.Api?.Side != EnumAppSide.Server || __instance.HasCrust;
    }

    /// <summary>RULED 2026-09-10: pie assembly grants ONCE, when the top crust closes the pie.
    ///
    /// A pie is built by six separate interacts (the dough base, four fillings, the crust) and
    /// until now every one of them banked nothing, so the most ingredient-hungry dish in the game
    /// paid only for its bake. Crediting per interact would have been the obvious fix and the
    /// wrong one: fillings go in one slot at a time and a half-built pie can sit there being
    /// clicked at. The crust is the single event that cannot repeat. Once it is on, HasCrust
    /// stays true forever (CycleTopCrustType only restyles it), so a player cycling the crust
    /// pattern is paid exactly once, and there is no way back down the state machine.
    ///
    /// The pie still has to be baked afterwards or it rots, so this is not a shortcut around the
    /// oven; it is the part of the work the oven never saw.</summary>
    public static void PieCrustPostfix(BlockEntityPie __instance, IPlayer byPlayer, bool __result, bool __state)
    {
        if (!__result || __state || byPlayer == null) return;
        if (__instance?.Api?.Side != EnumAppSide.Server || !__instance.HasCrust) return;

        Core?.Ledger?.Log(byPlayer, CooDomain.Code, CooDomain.TechPastry,
            HashCode.Combine("pastry", __instance.Pos.X, __instance.Pos.Y, __instance.Pos.Z,
                __instance.Api.World.ElapsedMilliseconds / 2000));
    }

    // ------------------------------------------------------------ juicing

    /// <summary>The press: ONE patch, routed by what is in the mash (RULED 2026-07-28/30,
    /// bee-domain-design.md; the mash decides the domain, not the machine).
    ///
    ///  - Honeycomb: the keeper rendering their own harvest. BEE #4 when the BEE domain is
    ///    live, else the FAR beekeeping fallback (which covers both vanilla acts).
    ///  - Anything else juiceable: undetermined at the press (drunk, cooked, or fermented),
    ///    so COO 50 / BRE 50, a true halving, the pickling shape. This supersedes the
    ///    2026-07-08 "juicing stays COO 100" ruling.</summary>
    public static void JuicePostfix(BlockEntity __instance, IPlayer byPlayer)
    {
        if (byPlayer == null || __instance?.Api?.Side != EnumAppSide.Server) return;

        // CREDIT THE JUICE, NOT THE CLICK (LGD-109: an empty bucket set under the press paid, and
        // so did screwing the press down with nothing in it; both repeatable).
        //
        // This is a postfix on OnBlockInteractStop, and vanilla's own first act there is
        // `if (!CompressAnimActive) return` (BEFruitpress.cs:599) — but a Harmony postfix runs
        // after the original whether or not the original early-returned, so every right-click
        // release on the press reached the grant. With no mash the code path read `mash == ""`,
        // which matches no honeycomb test and fell straight through to the COO/BRE pair.
        //
        // The press keeps its own running total of juice drawn off this mash, as a plain stack
        // attribute that vanilla's tick listener advances by `actuallyTransfered` (:309). That is
        // the one number that only moves when work happened, so it is the one to pay against: we
        // remember what we have already paid for and credit the difference. A release that drew
        // no juice — an empty press, a bucket swap, a bare click — leaves it unchanged and pays
        // nothing, and the "which interaction was it" question stops mattering.
        //
        // A fresh mash restarts its total at zero, so a DECREASE means the press was reloaded and
        // the mark resets with it. Known edge, left documented rather than solved: a part-pressed
        // mash sitting in a press across a server restart loses its mark, so the first release on
        // it can pay once for juice drawn before the restart. One credit, behind a 20s bucket,
        // against the current every-click.
        var press = __instance as Vintagestory.GameContent.BlockEntityFruitPress;
        ItemStack? mashStack = press?.MashSlot?.Itemstack;
        string pressKey = PosKey(__instance.Pos);
        if (mashStack == null)
        {
            pressPaidLitres.Remove(pressKey); // nothing in the press: no mash, no juice, no credit
            return;
        }

        double litres = mashStack.Attributes?.GetDouble("juiceableLitresTransfered") ?? 0;
        double paid = pressPaidLitres.TryGetValue(pressKey, out double p) ? p : 0;
        if (litres < paid) paid = 0; // reloaded with a fresh mash
        if (litres <= paid + 0.01)
        {
            pressPaidLitres[pressKey] = litres;
            return; // the screw turned, but no juice came out of it
        }
        pressPaidLitres[pressKey] = litres;

        int cx = HashCode.Combine("juice", __instance.Pos.X, __instance.Pos.Z, __instance.Api.World.ElapsedMilliseconds / 20000);

        string mash = mashStack.Collectible?.Code?.Path ?? "";
        if (mash.Contains("honeycomb"))
        {
            if (BeePatches.Active)
                Core?.Ledger?.Log(byPlayer, BeeDomain.Code, BeeDomain.TechRendering, cx);
            else
                Core?.Ledger?.Log(byPlayer, FarDomain.Code, FarDomain.TechBeekeeping, cx);
            return;
        }

        Core?.Ledger?.Log(byPlayer, CooDomain.Code, CooDomain.TechJuicing, cx, 0.5);
        Core?.Ledger?.Log(byPlayer, BreDomain.Code, BreDomain.TechFermenting, cx, 0.5);
    }

    // ------------------------------------------------------------ prep-table (seafarer)

    public static void PrepPostfix(BlockEntity __instance, IPlayer byPlayer, bool __result)
    {
        if (!__result || byPlayer == null || __instance?.Api?.Side != EnumAppSide.Server) return;
        Core?.Ledger?.Log(byPlayer, CooDomain.Code, CooDomain.TechPrep,
            HashCode.Combine("prep", __instance.Pos.X, __instance.Pos.Z, __instance.Api.World.ElapsedMilliseconds / 10000));
    }

    // ------------------------------------------------------------ griddle (seafarer)

    /// <summary>Laying food on the griddle stamps the cook; the hearth tick finishes unattended.</summary>
    public static void GriddleLoadPostfix(BlockEntity __instance, IPlayer byPlayer, bool __result)
    {
        if (!__result || byPlayer == null || __instance?.Api?.Side != EnumAppSide.Server) return;
        lastCook[PosKey(__instance.Pos)] = byPlayer.PlayerUID;
    }

    /// <summary>Per-SLOT context (playtest 2026-07-21: a four-slot griddle finishes its slots
    /// near-simultaneously, and a shared pos bucket collapsed the batch to one credit — batches
    /// must fit through; the K cap is the real governor).
    ///
    /// Also the provenance hop, added 2026-08-13. Seafarer's CompleteCooking builds its output as
    /// `new ItemStack(val, recipe.Output.Quantity)` and hand-copies ONLY the "contents" tree
    /// (decompiled from 0.5.15), so every other attribute is dropped and a griddled Grandmaster's
    /// fish landed anonymous. The method hands us the inputStack directly, which makes this the
    /// cleanest seam of the set: no snapshot, no merge dance, the source is a parameter.</summary>
    public static void GriddleCompletePostfix(BlockEntity __instance, int slotIndex, ItemStack inputStack)
    {
        if (__instance?.Api?.Side != EnumAppSide.Server) return;
        IPlayer? cook = CookAt(__instance.Api.World, __instance.Pos);

        var inv = (__instance as BlockEntityContainer)?.Inventory;
        ItemStack? cooked = inv != null && slotIndex >= 0 && slotIndex < inv.Count ? inv[slotIndex]?.Itemstack : null;
        if (cooked != null && !cooked.Attributes.HasAttribute(CooBonusPatches.CookTierAttr))
        {
            // Griddled output is eaten as it comes off, so it belongs to the cook. An unattended
            // finish with no recorded cook still carries the grower forward rather than losing it.
            if (cook != null && Engine.FoodProvenance.IsDirectlyEdible(cooked.Collectible))
                CooBonusPatches.StampCooked(cooked, cook, (int)CooDomain.Knob(CooDomain.CxGriddling, 2));
            else
                Engine.FoodProvenance.Carry(new[] { inputStack }, cooked, __instance.Api);
            inv?[slotIndex]?.MarkDirty();
        }

        if (cook == null) return;
        Core?.Ledger?.Log(cook, CooDomain.Code, CooDomain.TechGriddling,
            HashCode.Combine("griddle", __instance.Pos.X, __instance.Pos.Z, slotIndex, __instance.Api.World.ElapsedMilliseconds / 10000));
    }

    // ------------------------------------------------------------ stone cooking top

    /// <summary>Any right-click on a cooking apparatus makes that player the cook of record for
    /// ITS position (the firepit pattern). Shared by the stone oven's cooking top (whose meal-pot
    /// and saucepan seams already resolve the position but found nobody there) and the ACA mixing
    /// bowl (whose crank dict is a one-second race; see the bowl hook).</summary>
    public static void ApparatusInteractPostfix(BlockEntity __instance, IPlayer byPlayer)
    {
        if (byPlayer == null || __instance?.Api?.Side != EnumAppSide.Server) return;
        string key = PosKey(__instance.Pos);
        bool changed = !lastCook.TryGetValue(key, out string? prev) || prev != byPlayer.PlayerUID;
        lastCook[key] = byPlayer.PlayerUID;
        if (changed)
            TcmLog.Cat(__instance.Api, "coo", $"apparatus cook stamp: {__instance.Pos} -> {byPlayer.PlayerName}");
    }

    // ------------------------------------------------------------ saucepan simmering (ACA)

    /// <summary>Snapshot the firepit's cooking slots before DoSmelt consumes them (it nulls every
    /// slot on success). Clones, for the same reason the quern clones.</summary>
    public static void SimmerPrefix(IWorldAccessor world, ISlotProvider cookingSlotsProvider, out ItemStack?[] __state)
    {
        __state = System.Array.Empty<ItemStack?>();
        if (world?.Side != EnumAppSide.Server || cookingSlotsProvider?.Slots == null) return;
        var slots = cookingSlotsProvider.Slots;
        var snapshot = new ItemStack?[slots.Length];
        for (int i = 0; i < slots.Length; i++) snapshot[i] = slots[i]?.Itemstack?.Clone();
        __state = snapshot;
    }

    /// <summary>The simmer result landed in the firepit's output slot: sign it or carry onto it.
    ///
    /// Three outcomes, decided by what the output IS rather than by recipe list:
    ///   • a LIQUID (syrup, clarified butter): vanilla pours it into the pan and moves the PAN to
    ///     the output slot, so the slot holds a container, not food. The liquid ruling excludes
    ///     portions anyway (pooling beats provenance), so this skips.
    ///   • directly edible food (breaded nuggets, cooked pasta): the cook's work, stamped, and the
    ///     stamp lands beside any grower's mark (both names stay, RULED 2026-08-18).
    ///   • an ingredient (something still bound for another dish): the growers' marks carry.
    /// The cook is the firepit's cook of record (lastCook via the pit's own GUI-open stamp), read
    /// off the ISlotProvider the same way the meal-pot path reads it.</summary>
    public static void SimmerPostfix(IWorldAccessor world, ISlotProvider cookingSlotsProvider, ItemSlot outputSlot, ItemStack?[]? __state)
    {
        // Null when another mod's prefix skipped DoSmelt, and with it SimmerPrefix (see OvenTakePostfix).
        if (world?.Side != EnumAppSide.Server || __state == null || __state.Length == 0) return;
        ItemStack? made = outputSlot?.Itemstack;
        if (made?.Collectible == null) return;
        // ACA consumes the ingredients on success. A stale output beside untouched
        // ingredients is insufficient evidence that a new batch finished.
        var slots = cookingSlotsProvider?.Slots;
        if (slots == null || slots.Length != __state.Length) return;
        bool consumed = false;
        for (int i = 0; i < slots.Length; i++)
            if (__state[i] != null && (slots[i]?.StackSize ?? 0) < __state[i]!.StackSize) consumed = true;
        if (!consumed) return;

        BlockPos? pos = (cookingSlotsProvider as BlockEntity)?.Pos ?? (cookingSlotsProvider as InventorySmelting)?.pos;
        IPlayer? cook = CookAt(world, pos);

        // PRACTICE (2026-09-10). Granted here, ABOVE the provenance branches below, because those
        // return early on outcomes that are still real cooking: a simmer that pours a liquid into
        // the pan skips the stamp (pooling beats provenance) but the cook still stood over it, and
        // a result merging onto an already-signed stack skips the stamp too while being a second
        // completed simmer. Neither is a reason to refuse the practice. No double-credit with
        // direct-heat: BlockSaucepan.DoSmelt is an OVERRIDE, so the base CollectibleObject.DoSmelt
        // patch never fires for it (the Harmony override rule, same as the ACA raw-food seam).
        if (cook != null && pos != null)
        {
            Core?.Ledger?.Log(cook, CooDomain.Code, CooDomain.TechSimmering,
                HashCode.Combine("simmer", pos.X, pos.Z, made.Collectible.Id,
                    world.ElapsedMilliseconds / 20000));
        }

        if (made.Collectible is Vintagestory.GameContent.BlockLiquidContainerBase) return; // the pan came through: liquid branch
        if (Engine.FoodProvenance.IsLiquidPortion(made)) return;
        if (made.Attributes.HasAttribute(CooBonusPatches.CookTierAttr)) return; // already signed

        // IsCooksDish: the shared finished-dish predicate (see FoodProvenance for the family
        // of null-nutrition meal carriers it exists to cover).
        if (cook != null && Engine.FoodProvenance.IsCooksDish(made.Collectible))
            CooBonusPatches.StampCooked(made, cook, (int)CooDomain.Knob(CooDomain.CxSimmering, 2));
        else
            Engine.FoodProvenance.Carry(__state, made, world.Api);
        outputSlot!.MarkDirty();
    }

    // ------------------------------------------------------------ rack drying (seafarer frame + ACA meat hooks)

    /// <summary>Capture the stack in the clicked rack slot BEFORE the take.</summary>
    public static void DryTakePrefix(BlockEntity __instance, BlockSelection blockSel, out ItemStack? __state)
    {
        __state = null;
        int idx = blockSel?.SelectionBoxIndex ?? -1;
        var inv = (__instance as BlockEntityContainer)?.Inventory;
        if (inv != null && idx >= 0 && idx < inv.Count) __state = inv[idx]?.Itemstack;
    }

    /// <summary>Credit only a TRANSITIONED retrieval: a stack still carrying a pending dry/cure
    /// transition is the fresh item taken straight back, which is not preservation practice.
    /// One shared pair for both racks (the casting-merge precedent: one verb, two BEs).</summary>
    public static void DryTakePostfix(BlockEntity __instance, IPlayer byPlayer, bool __result, ItemStack? __state)
    {
        if (!__result || byPlayer == null || __state == null || __instance?.Api?.Side != EnumAppSide.Server) return;
        var props = __state.Collectible?.GetTransitionableProperties(__instance.Api.World, __state, null);
        if (props != null)
            foreach (var p in props)
                if (p?.Type == EnumTransitionType.Dry || p?.Type == EnumTransitionType.Cure) return; // still fresh
        Core?.Ledger?.Log(byPlayer, CooDomain.Code, CooDomain.TechDrying,
            HashCode.Combine("dry", __instance.Pos.X, __instance.Pos.Z, __instance.Api.World.ElapsedMilliseconds / 30000));
    }

    // ------------------------------------------------------------ salt evaporation (seafarer)

    public static void SaltHarvestPostfix(BlockEntity __instance, IPlayer byPlayer, bool __result)
    {
        if (!__result || byPlayer == null || __instance?.Api?.Side != EnumAppSide.Server) return;
        Core?.Ledger?.Log(byPlayer, CooDomain.Code, CooDomain.TechSalting,
            HashCode.Combine("salt", __instance.Pos.X, __instance.Pos.Z, __instance.Api.World.ElapsedMilliseconds / 30000));
    }

    // ------------------------------------------------------------ bowl mixing (ACA)

    /// <summary>Snapshot the ingredients before mixInput consumes them, and lift any mark off the
    /// output slot so vanilla's merge compares plain against plain.
    ///
    /// The quern's bug, waiting to happen a second time. ACA's mixInput (decompiled from
    /// 2.0.0-dev.21) builds the output and then does
    /// `OutputSlot.Itemstack.StackSize += val.StackSize` after a GetMergableQuantity check, all
    /// inside the method body. Mark the slot from a postfix alone and the NEXT mix fails that
    /// check on mismatched attributes and takes the third branch, which SpawnItemEntity's the
    /// result onto the floor. Same shape, same fix: take the mark off before, put it back after.
    ///
    /// ACA's inventory is [0] the container, [1] the output, and the ingredients are a separate
    /// IngredSlots view, so the snapshot reads the whole inventory and lets Carry pick the
    /// highest-ranked per domain rather than guessing at slot indices.</summary>
    public static void MixingPrefix(BlockEntity __instance, out (ItemStack?[] inputs, Engine.FoodProvenance.PendingMerge merge) __state)
    {
        __state = (System.Array.Empty<ItemStack?>(), default);
        if (__instance?.Api?.Side != EnumAppSide.Server) return;
        var inv = (__instance as BlockEntityContainer)?.Inventory;
        if (inv == null) return;

        var snapshot = new List<ItemStack?>(inv.Count);
        for (int i = 0; i < inv.Count; i++)
        {
            if (i == MixingOutputSlot) continue;      // the destination is not an ingredient
            snapshot.Add(inv[i]?.Itemstack?.Clone()); // clone: mixInput consumes the originals
        }
        var merge = Engine.FoodProvenance.TakeForMerge(inv.Count > MixingOutputSlot ? inv[MixingOutputSlot]?.Itemstack : null);
        __state = (snapshot.ToArray(), merge);
    }

    /// <summary>ACA's mixing bowl inventory: [0] container, [1] output, ingredients beyond.</summary>
    private const int MixingOutputSlot = 1;

    /// <summary>One mix completion: carry the provenance onto what came out, then credit every
    /// cranking player (the BE's own playersMixing dict, the quern shape). The mechanized bowl
    /// credits nobody (automation stays vanilla; the ENG co-grant waits for the ENG domain).
    ///
    /// The bowl is the case that killed the heat test. Jeffrey: "what about the mixing bowl, this
    /// needs to be included as well since there is zero heat applied and can make salads." So the
    /// split here is the ruled property test, not a temperature: a salad is directly edible and
    /// belongs to the COOK, while dough is an ingredient and keeps carrying the grower's mark to
    /// whoever bakes it.</summary>
    public static void MixingPostfix(BlockEntity __instance, (ItemStack?[] inputs, Engine.FoodProvenance.PendingMerge merge) __state)
    {
        if (__instance?.Api?.Side != EnumAppSide.Server) return;

        var inv = (__instance as BlockEntityContainer)?.Inventory;
        ItemStack? mixed = inv != null && inv.Count > MixingOutputSlot ? inv[MixingOutputSlot]?.Itemstack : null;
        Engine.FoodProvenance.RestoreAfterMerge(__state.merge, null, mixed, __instance.Api);

        bool automated = Traverse.Create(__instance).Field("automated").GetValue<bool>();
        var mixing = Traverse.Create(__instance).Field("playersMixing").GetValue() as Dictionary<string, long>;

        // The cook: whoever is cranking right now, or failing that the cook of record from the
        // bowl's own interact (the crank dict empties within a second of a released hold, so the
        // completion tick can find it bare; found in play 2026-08-14 when a Grandmaster's salad
        // came out unsigned). An automated bowl still has no cranker, but its LOADER is its cook
        // of record, which matches the stone cooking top's rule rather than the quern's; the
        // quern's no-cook automation stance is about mechanized GRINDING paying nobody, and
        // practice below still pays only real crankers.
        IPlayer? cook = null;
        if (!automated && mixing != null)
        {
            foreach (string uid in mixing.Keys)
            {
                IPlayer? p = __instance.Api.World.PlayerByUid(uid);
                if (p != null && (cook == null || CooDomain.LevelOf(p) > CooDomain.LevelOf(cook))) cook = p;
            }
        }
        cook ??= CookAt(__instance.Api.World, __instance.Pos);

        if (mixed != null && !mixed.Attributes.HasAttribute(CooBonusPatches.CookTierAttr))
        {
            // IsCooksDish, not IsDirectlyEdible, and the salad found the gap TWICE: first the
            // BlockMeal case in review, then in play, because ACA's mixing recipes output the meal
            // as a POT (claypot-*-cooked, a BlockCookedContainer), which is a third lineage the
            // BlockMeal test also missed. The predicate now owns the whole family; see its doc.
            bool dish = Engine.FoodProvenance.IsCooksDish(mixed.Collectible);
            if (cook != null && dish)
                CooBonusPatches.StampCooked(mixed, cook, (int)CooDomain.Knob(CooDomain.CxMixing, 3));
            else
                Engine.FoodProvenance.Carry(__state.inputs, mixed, __instance.Api);
            inv?[MixingOutputSlot]?.MarkDirty();
            // Say what happened, every mix. Two silent failure modes have already cost a play test
            // each (the pot lineage and the crank race); a third should name itself in the log.
            TcmLog.Cat(__instance.Api, "coo", $"mix at {__instance.Pos}: {mixed.Collectible?.Code?.Path}, "
                + $"dish={dish}, cook={(cook?.PlayerName ?? "NONE")} (crankers={mixing?.Count ?? -1}, automated={automated}) -> "
                + (cook != null && dish ? "stamped" : "carried"));
        }

        if (automated || mixing == null || mixing.Count == 0) return;
        int ctx = HashCode.Combine("mix", __instance.Pos.X, __instance.Pos.Z, __instance.Api.World.ElapsedMilliseconds / 4000);
        foreach (string uid in mixing.Keys)
        {
            IPlayer? player = __instance.Api.World.PlayerByUid(uid);
            if (player != null) Core?.Ledger?.Log(player, CooDomain.Code, CooDomain.TechMixing, ctx);
        }
    }
}
