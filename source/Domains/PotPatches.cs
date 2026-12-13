using System;
using System.Collections.Generic;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace AlmanacTcm.Domains;

/// <summary>
/// POT Phase 1 — the two practice-granting verbs (technique-maps §POT, both [vanilla]).
///
///   • Clayforming (#1): a prefix/postfix pair on BlockEntityClayForm.CheckIfFinished,
///     which grants the verb and stamps the Potter's Mark on the raw ware. The pottery-wheel
///     variant is a conditional reduced-raw postfix on the private
///     SimplePotteryWheel.ClayWheelEntity.CheckIfFinished (warns-and-skips if absent).
///   • Pit firing (#2): a prefix/postfix pair on the unattended BlockEntityPitKiln.OnFired,
///     which converts ware to its SmeltedStack ONLY when IsValidPitKiln still holds, so the
///     grant is success-gated for free (a rained-out or breached firing skips the convert and
///     banks nothing). OnFired carries no player, so the igniter is captured at TryIgnite into
///     a persisted pos->owner map (the graft-owner pattern) and read back at completion. The
///     igniter gets the firing VERB; the mark is not theirs (see below).
///
/// TWO CORRECTIONS, both 2026-08-13.
///
/// 1. Clayforming moved off the event bus. It used to be one listener on `onitemclayformed`,
///    which had the virtue of touching no vanilla code and the fatal flaw of never firing.
///    CheckIfFinished pushes that event only from its final drop-loop path, and it returns
///    before reaching that path for every GroundStorable output (BEClayForm.cs:246-297). Every
///    raw clay blocktype in vanilla is GroundStorable (bowl, crock, crucible, flowerpot,
///    ingotmold, jug, oillamp, planter, pot, storagevessel, toolmold, wateringcan), so the
///    listener granted practice for nothing a potter actually makes. It is still registered,
///    but only to stamp the drop path (which no vanilla recipe reaches) and to carry the grant
///    if the patch seam ever goes missing.
///
/// 2. The Potter's Mark belongs to the FORMER, not the firer (RULED: "the pot mark should fire
///    once the last piece of clay is placed, regardless of who fires the raw vessel or crock").
///    So it is stamped on the raw piece here, and the firing hook carries it across the
///    conversion rather than minting it. Practice still splits the way the verbs do: shaping
///    credits the former, lighting the kiln credits the igniter.
/// </summary>
public static class PotPatches
{
    private static AlmanacTcmModSystem? Core => AlmanacTcmModSystem.ServerInstance;
    private static ICoreServerAPI? sapi;
    private static IWorldAccessor? serverWorld;

    /// <summary>Kiln pos -> the igniter's frozen mark, packed "uid|name|tier" (owner-at-ignite).
    /// OnFired fires unattended up to a full burn later, possibly across a restart, so this
    /// persists. Consumed at OnFired (grant + Potter's Mark stamp), then removed.</summary>
    private static Dictionary<string, string> kilnOwners = new();

    /// <summary>Did the CheckIfFinished seam take? Decides whether the legacy event listener still
    /// has to carry the clayforming grant (it only sees non-ground-storable ware, so this is a
    /// degraded fallback, not a second path).</summary>
    private static bool clayformPatched;

    private static string PosKey(BlockPos pos) => $"{pos.X}/{pos.Y}/{pos.Z}";

    /// <summary>What the prefix hands the postfix: the recipe's output (the completion signal and
    /// the dedup key) and the filled-voxel count that prices the act.</summary>
    public sealed class FormState
    {
        public ItemStack? Output;
        public int Voxels;
    }

    /// <summary>Filled-voxel count per recipe id. The pattern is fixed at load, so this is computed
    /// once per recipe and never invalidated; main-thread only, like kilnOwners.</summary>
    private static readonly Dictionary<int, int> voxelCounts = new();

    /// <summary>Count the voxels a recipe actually asks the potter to place. Reads the resolved
    /// Voxels array rather than re-parsing Pattern, so it sees exactly what the clay form does.
    /// Returns 0 when the recipe cannot be read, which PotDomain.ClayformVoxelMult treats as
    /// "price it at the reference rate" so an unreadable modded recipe degrades to the old flat
    /// grant instead of to nothing.</summary>
    internal static int FilledVoxels(LayeredVoxelRecipe? recipe)
    {
        var v = recipe?.Voxels;
        if (v == null) return 0;

        int id = recipe!.RecipeId;
        if (id != 0 && voxelCounts.TryGetValue(id, out int cached)) return cached;

        int count = 0;
        for (int x = 0; x < v.GetLength(0); x++)
            for (int y = 0; y < v.GetLength(1); y++)
                for (int z = 0; z < v.GetLength(2); z++)
                    if (v[x, y, z]) count++;

        if (id != 0) voxelCounts[id] = count;
        return count;
    }

    public static void RegisterServer(ICoreServerAPI api)
    {
        sapi = api;
        serverWorld = api.World;

        api.Event.SaveGameLoaded += () =>
        {
            try
            {
                byte[]? data = api.WorldManager.SaveGame.GetData("almanacPotKilnOwners");
                if (data != null)
                    kilnOwners = Vintagestory.API.Util.SerializerUtil.Deserialize<Dictionary<string, string>>(data) ?? new();
                TcmLog.Cat(api, TcmLog.Config, $"POT kiln owners loaded: {kilnOwners.Count} lit kiln(s)");
            }
            catch (Exception e) { TcmLog.Error(api, $"POT kiln-owner map unreadable ({e.Message}); starting empty"); }
        };
        api.Event.GameWorldSave += () =>
            api.WorldManager.SaveGame.StoreData("almanacPotKilnOwners",
                Vintagestory.API.Util.SerializerUtil.Serialize(kilnOwners));

        // The legacy event listener, demoted (see the class doc): it only sees ware that reaches
        // CheckIfFinished's drop loop, which no vanilla clay recipe does. It stamps that path and
        // carries the grant only if the CheckIfFinished patch failed to land.
        api.Event.RegisterEventBusListener(OnClayFormed, 0.5, "onitemclayformed");
        TcmLog.Cat(api, TcmLog.Config, clayformPatched
            ? "POT clayforming drop-path listener registered (stamp only; the grant rides CheckIfFinished)"
            : "POT clayforming drop-path listener registered CARRYING THE GRANT (CheckIfFinished seam missing; ground-storable ware banks nothing)");
    }

    public static void PatchConditional(ICoreAPI api, Harmony harmony)
    {
        // Clayforming (#1): grant the verb and stamp the Potter's Mark where the ware is actually
        // produced. See the class doc for why this replaced the event-bus listener.
        var tc = AccessTools.TypeByName("Vintagestory.GameContent.BlockEntityClayForm");
        var mc = tc == null ? null : AccessTools.DeclaredMethod(tc, "CheckIfFinished");
        if (mc != null)
        {
            harmony.Patch(mc,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(PotPatches), nameof(FormPrefix))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(PotPatches), nameof(FormPostfix))));
            clayformPatched = true;
            TcmLog.Info(api, "POT clayforming hooked (BlockEntityClayForm.CheckIfFinished: grant + Potter's Mark)");
        }
        else TcmLog.Warn(api, "POT clayforming seam not found (BlockEntityClayForm.CheckIfFinished); falling back to the onitemclayformed listener, which never fires for ground-storable ware");

        BeehiveFuel.Patch(api, harmony);
        var conversion = AccessTools.DeclaredMethod(typeof(BlockEntityBeeHiveKiln), "ConvertItemToBurned");
        if (conversion != null)
            harmony.Patch(conversion,
                prefix: new HarmonyMethod(typeof(PotPatches), nameof(BeehivePrefix)),
                postfix: new HarmonyMethod(typeof(PotPatches), nameof(BeehivePostfix)));
        else TcmLog.Warn(api, "POT beehive firing conversion unavailable");

        // Pit firing (#2): capture the igniter at TryIgnite, grant at OnFired. Both are DECLARED on
        // BlockEntityPitKiln (the override rule does not bite here, but stay explicit). The OnFired
        // pair also carries the former's mark across vanilla's SmeltedStack clone.
        var tk = AccessTools.TypeByName("Vintagestory.GameContent.BlockEntityPitKiln");
        var mi = tk == null ? null : AccessTools.DeclaredMethod(tk, "TryIgnite");
        var mf = tk == null ? null : AccessTools.DeclaredMethod(tk, "OnFired");
        if (mi != null && mf != null)
        {
            harmony.Patch(mi, postfix: new HarmonyMethod(AccessTools.Method(typeof(PotPatches), nameof(IgnitePostfix))));
            harmony.Patch(mf,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(PotPatches), nameof(FiredPrefix))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(PotPatches), nameof(FiredPostfix))));
            TcmLog.Info(api, "POT pit firing hooked (TryIgnite owner capture + OnFired success-gated grant, mark carried)");
        }
        else TcmLog.Warn(api, "POT pit-firing seam not found (BlockEntityPitKiln TryIgnite/OnFired); firing verb inactive");

        // Pottery-wheel variant (#1 conditional): the wheel does not push onitemclayformed, so
        // grant its completion directly at a reduced raw. Private method -> DeclaredMethod; the
        // whole thing warns-and-skips if simplepotterywheel is absent.
        var tw = AccessTools.TypeByName("SimplePotteryWheel.ClayWheelEntity");
        var mw = tw == null ? null : AccessTools.DeclaredMethod(tw, "CheckIfFinished");
        if (mw != null)
        {
            harmony.Patch(mw,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(PotPatches), nameof(WheelPrefix))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(PotPatches), nameof(WheelPostfix))));
            TcmLog.Info(api, "POT pottery-wheel variant hooked (ClayWheelEntity.CheckIfFinished, reduced raw)");
        }
        else TcmLog.Cat(api, TcmLog.Config, "POT pottery-wheel absent; wheel variant inactive (vanilla clayforming unaffected)");
    }

    // ------------------------------------------------------------ clayforming

    /// <summary>CheckIfFinished returns void and nulls SelectedRecipe on completion, so capture the
    /// recipe's output before the call; a non-null capture that comes back with SelectedRecipe null
    /// is the completion signal (the same shape the pottery-wheel variant already uses). The voxel
    /// count has to be read here too, for the same reason: the recipe is gone by the postfix.</summary>
    public static void FormPrefix(BlockEntity __instance, out FormState? __state)
    {
        __state = null;
        if (__instance?.Api?.Side != EnumAppSide.Server) return;

        var recipe = (__instance as BlockEntityClayForm)?.SelectedRecipe;
        var stack = recipe?.Output?.ResolvedItemstack;
        if (stack == null) return; // unresolvable output: no grant, exactly as before

        __state = new FormState { Output = stack, Voxels = FilledVoxels(recipe) };
    }

    /// <summary>The completed piece: grant the verb to the shaper and stamp their Potter's Mark on
    /// the ware. Every vanilla clay recipe lands in a groundstorage BE at the clayform's own
    /// position, so that is where the stamp goes; the drop path is OnClayFormed's (it holds the
    /// stack before it is handed over) and the single-block SetBlock path leaves no stack at
    /// all.</summary>
    public static void FormPostfix(BlockEntity __instance, IPlayer byPlayer, FormState? __state)
    {
        if (__state == null || byPlayer == null || __instance?.Api?.Side != EnumAppSide.Server) return;
        if (__instance is not BlockEntityClayForm form || form.SelectedRecipe != null) return; // unfinished

        double effort = PotDomain.ClayformVoxelMult(__state.Voxels);
        CreditClayform(byPlayer, __state.Output?.Collectible?.Code?.ToString() ?? "clay", effort);

        if (__instance.Api.World.BlockAccessor.GetBlockEntity<BlockEntityGroundStorage>(__instance.Pos)
            is not BlockEntityGroundStorage store) return;
        bool stamped = false;
        for (int i = 0; i < store.Inventory.Count; i++)
        {
            var slot = store.Inventory[i];
            if (!TryStampFormed(slot?.Itemstack, byPlayer, __instance.Api.World)) continue;
            slot!.MarkDirty();
            stamped = true;
        }
        if (!stamped) return;
        store.MarkDirty(true);
        TcmLog.Cat(__instance.Api, "pot", $"{byPlayer.PlayerName} (POT {PotDomain.LevelOf(byPlayer)}) formed {__state.Output?.Collectible?.Code} ({__state.Voxels} voxels, x{effort:0.00}); Potter's Mark stamped at {__instance.Pos}");
    }

    /// <summary>Stamp one raw piece with its former's mark, if the mark will ever mean anything on
    /// it. The gate is a property test, not a list: the mark's only mechanical effect is the
    /// preservation multiplier, so the question is whether the piece FIRES INTO something that
    /// holds food. PotBonusPatches.HoldsFood owns that test and documents its two lineages; the
    /// tooltip asks the same predicate of the stack ITSELF, which is how raw clay ends up marked
    /// but silent about keeping.
    ///
    /// Across vanilla's fired clay this resolves to exactly the crock and the storage vessel, the
    /// keep-vessel line. Molds, tiles, shingles, bullets, empty bowls and flowerpots fire into
    /// plain Blocks, and stamping those would buy a decorative attribute at the price of their
    /// stacking, since attributes are part of stack identity. Returns whether anything was
    /// written.</summary>
    private static bool TryStampFormed(ItemStack? raw, IPlayer former, IWorldAccessor world)
    {
        if (raw?.Collectible == null) return false;
        var fired = raw.Collectible.GetCombustibleProperties(world, raw, null)?.SmeltedStack?.ResolvedItemstack?.Collectible;
        if (fired == null) return false;
        if (!PotBonusPatches.HoldsFood(fired))
        {
            // Say WHY, once per piece. This gate has now been wrong twice (BlockContainer alone
            // missed the storage vessel; the collectible-behaviour registry never sees "Container"),
            // and a silent false is what made both cost a play-test round trip.
            TcmLog.Cat(world.Api, "pot", $"no mark on {raw.Collectible.Code}: fires into {fired.Code}, which is neither a BlockContainer ({fired.GetType().Name}) nor a Container-behaviour block");
            return false;
        }
        PotBonusPatches.StampFormed(raw, former.PlayerUID, former.PlayerName, PotDomain.LevelOf(former));
        return true;
    }

    /// <summary>The demoted drop-path listener. Vanilla pushes this event from CheckIfFinished's
    /// final loop, which no ground-storable ware ever reaches, so in practice this fires only for
    /// modded clay ware that skips ground storage.</summary>
    private static void OnClayFormed(string eventName, ref EnumHandling handling, IAttribute data)
    {
        if (serverWorld == null || data is not ITreeAttribute tree) return;
        long eid = tree.GetLong("byentityid");
        if (serverWorld.GetEntityById(eid) is not EntityPlayer ep || ep.Player == null) return;
        var stack = tree.GetItemstack("itemstack");

        // Pushed after the stack is built and before it is handed over, so what we mark here is
        // what the player receives.
        TryStampFormed(stack, ep.Player, serverWorld);

        // The grant belongs to FormPostfix, which sees every path. Only stand in for it if the
        // seam is missing entirely.
        if (!clayformPatched)
            CreditClayform(ep.Player, stack?.Collectible?.Code?.ToString() ?? "clay", 1.0);
    }

    /// <summary>One completion is one grant, priced by the work it took (K is still the ceiling).
    /// The contextHash keys on the output + a 1s bucket, which dedups a genuine double-fire.
    ///
    /// The multi-output recipes used to lose by it: vanilla's fourbowls banked ONCE for the same
    /// 164 voxels four single bowls banked four times for, so the efficient play was the tedious
    /// one. Voxel pricing fixes that without a special case, because those patterns are each
    /// exactly 4x their single (bowl 41/fourbowls 164, claypot 161/fourclaypots 644, flowerpot
    /// 156/fourflowerpot 624). Linear scaling is what makes batching exactly neutral; any concave
    /// curve would still pay a premium for splitting.</summary>
    private static void CreditClayform(IPlayer byPlayer, string outputCode, double mult)
    {
        if (serverWorld == null || byPlayer == null) return;
        Core?.Ledger?.Log(byPlayer, PotDomain.Code, PotDomain.TechClayforming,
            HashCode.Combine("clayform", outputCode, serverWorld.ElapsedMilliseconds / 1000), mult);
    }

    // ------------------------------------------------------------ pottery-wheel variant

    /// <summary>The wheel completion is void and early-returns when unfinished, so capture whether
    /// a recipe was selected BEFORE the call; the postfix grants only if it cleared (completed).
    /// The wheel's recipe is reached reflectively and is not guaranteed to be a LayeredVoxelRecipe,
    /// so the cast is a soft one: a wheel that does not expose voxels prices at the reference rate,
    /// which is the flat grant it had before.</summary>
    public static void WheelPrefix(BlockEntity __instance, out FormState? __state)
    {
        __state = null;
        if (__instance == null) return;
        object? recipe = Traverse.Create(__instance).Property("SelectedRecipe").GetValue();
        if (recipe == null) return;
        __state = new FormState { Voxels = FilledVoxels(recipe as LayeredVoxelRecipe) };
    }

    public static void WheelPostfix(BlockEntity __instance, IPlayer byPlayer, FormState? __state)
    {
        if (__state == null || __instance?.Api?.Side != EnumAppSide.Server || byPlayer == null) return;
        // Completed iff the selected recipe was consumed (ResetClayWheel nulls it on completion).
        if (Traverse.Create(__instance).Property("SelectedRecipe").GetValue() != null) return;
        // Lower skill expression, reduced raw, but still priced by the size of the piece.
        CreditClayform(byPlayer, "wheel", PotConst.WheelRawFactor * PotDomain.ClayformVoxelMult(__state.Voxels));
    }

    // ------------------------------------------------------------ pit firing

    /// <summary>Freeze the igniter's identity + rank at ignition (owner-at-ignite ruling). A null
    /// igniter (an auto-relight on load) leaves any existing mark untouched.</summary>
    public static void IgnitePostfix(BlockEntity __instance, IPlayer byPlayer)
    {
        if (__instance?.Api?.Side != EnumAppSide.Server || byPlayer == null) return;
        kilnOwners[PosKey(__instance.Pos)] =
            $"{byPlayer.PlayerUID}|{byPlayer.PlayerName}|{PotDomain.LevelOf(byPlayer)}";
        TcmLog.Cat(__instance.Api, "pot", $"kiln lit at {__instance.Pos} by {byPlayer.PlayerName} (POT {PotDomain.LevelOf(byPlayer)})");
    }

    /// <summary>Vanilla OnFired REPLACES each ware slot with a clone of its SmeltedStack, and a
    /// clone of a resolved recipe stack carries none of our attributes, so the former's mark has
    /// to be lifted off the raw ware before the call and put back after it. Capturing the raw
    /// collectible at the same time gives the postfix an exact conversion test, which replaces a
    /// code-prefix guess that read "crock-tan-raw" as already fired.</summary>
    public static void FiredPrefix(BlockEntity __instance, out (CollectibleObject? Raw, string? Mark)[]? __state)
    {
        __state = null;
        if (__instance?.Api?.Side != EnumAppSide.Server) return;
        if (Traverse.Create(__instance).Field("inventory").GetValue() is not IInventory inv) return;

        int n = Math.Min(4, inv.Count); // vanilla fires slots 0..3
        var captured = new (CollectibleObject?, string?)[n];
        for (int i = 0; i < n; i++)
        {
            var stack = inv[i]?.Itemstack;
            captured[i] = (stack?.Collectible, PotBonusPatches.PackOf(stack));
        }
        __state = captured;
    }

    public static void BeehivePrefix(ItemSlot itemSlot, out ItemStack? __state)
        => __state = itemSlot?.Itemstack;

    public static void BeehivePostfix(BlockEntityBeeHiveKiln __instance, ItemSlot itemSlot, ItemStack? __state)
    {
        var fired = itemSlot?.Itemstack;
        if (__instance.Api?.Side != EnumAppSide.Server || fired == null || __state == null
            || fired.Collectible == __state.Collectible) return;
        if (PotBonusPatches.PackOf(__state) is string mark)
        {
            PotBonusPatches.ApplyPacked(fired, mark);
            itemSlot!.MarkDirty();
        }
        var burner = BeehiveFuel.ForBurn(__instance);
        if (burner == null) return;
        var player = __instance.Api.World.PlayerByUid(burner.Uid);
        int context = HashCode.Combine("beehive-fired", System.Threading.Interlocked.Increment(ref beehiveConversions));
        if (player != null)
            Core?.Ledger?.Log(player, PotDomain.Code, PotDomain.TechFiring, context);
        else
            Core?.Ledger?.LogOffline(burner.Uid, burner.Name, PotDomain.Code, PotDomain.TechFiring, context);
    }

    private static int beehiveConversions;

    /// <summary>Unattended completion. Vanilla only converts ware when IsValidPitKiln held, so if
    /// nothing fired we bank nothing (success gate for free). Two separate things happen here and
    /// they no longer share an owner: the FORMER's mark rides across the conversion, and the
    /// IGNITER is credited the firing verb, once per piece that actually converted.
    ///
    /// PER PIECE, not per session (RULED 2026-09-19, Frostbound beta feedback via yaro). The flat
    /// per-session grant was written to stop a big load farming, and it did, but it made four kilns
    /// of one beat one kiln of four by 1.9x, so the efficient play was to fire ware one piece at a
    /// time. Counting converted slots makes those two paths identical, and nothing is farmed by it:
    /// a kiln holds at most four, and K still owns the daily ceiling.</summary>
    public static void FiredPostfix(BlockEntity __instance, (CollectibleObject? Raw, string? Mark)[]? __state)
    {
        if (__state == null || __instance?.Api?.Side != EnumAppSide.Server) return;

        // A slot converted iff its collectible changed. The mark travels with the ware regardless
        // of who lit the kiln (RULED 2026-08-13), so this runs before the igniter is even looked up.
        var inv = Traverse.Create(__instance).Field("inventory").GetValue() as IInventory;
        int convertedPieces = 0;
        if (inv != null)
        {
            for (int i = 0; i < __state.Length && i < inv.Count; i++)
            {
                var stack = inv[i]?.Itemstack;
                if (stack?.Collectible == null || __state[i].Raw == null) continue;
                if (stack.Collectible == __state[i].Raw) continue; // still raw: this slot did not fire
                // Count the SLOT, not the stack size: vanilla fires one piece per slot, and a
                // stacked slot is still one firing's worth of attention.
                convertedPieces++;
                if (__state[i].Mark is string mark) PotBonusPatches.ApplyPacked(stack, mark);
            }
            if (convertedPieces > 0) __instance.MarkDirty(true);
        }

        string key = PosKey(__instance.Pos);
        kilnOwners.TryGetValue(key, out string? packed);
        kilnOwners.Remove(key);

        if (convertedPieces == 0)
        {
            TcmLog.Cat(__instance.Api, "pot", $"kiln at {__instance.Pos} produced no fired ware (invalid/rained-out); nothing banked");
            return;
        }

        // Grant the firing verb to the igniter if still online (owner-at-ignite). Offline = lost,
        // like an unattended ANI birth whose owner logged off. An unknown igniter (an auto-relight
        // on load) costs the credit and nothing else; the marks are already carried.
        string[] p = packed?.Split('|') ?? Array.Empty<string>();
        IPlayer? owner = p.Length >= 3 ? sapi?.World.PlayerByUid(p[0]) : null;
        if (owner == null)
        {
            // Offline igniter: the credit escrows to their ledger and banks at next login
            // (LGD-96, Brick's ModDB report — a burn is long enough that finishing offline
            // is the NORMAL case on a server, and nobody should set kitchen timers for what
            // they already earned). An unrecorded igniter (auto-relight on load) stays lost.
            if (p.Length >= 3)
            {
                Core?.Ledger?.LogOffline(p[0], p[1], PotDomain.Code, PotDomain.TechFiring,
                    HashCode.Combine("firing", __instance.Pos.X, __instance.Pos.Y, __instance.Pos.Z,
                        (int)((serverWorld?.ElapsedMilliseconds ?? 0) / 600000)),
                    convertedPieces);
                TcmLog.Cat(__instance.Api, "pot", $"kiln fired at {__instance.Pos}: {convertedPieces} piece(s) converted; igniter {p[1]} offline -> firing credit escrowed (marks carried)");
            }
            else
            {
                TcmLog.Cat(__instance.Api, "pot", $"kiln fired at {__instance.Pos}: igniter unrecorded; firing credit lost (marks carried)");
            }
            return;
        }
        Core?.Ledger?.Log(owner, PotDomain.Code, PotDomain.TechFiring,
            HashCode.Combine("firing", __instance.Pos.X, __instance.Pos.Y, __instance.Pos.Z,
                (int)((serverWorld?.ElapsedMilliseconds ?? 0) / 600000)),
            convertedPieces);
        TcmLog.Cat(__instance.Api, "pot", $"kiln fired at {__instance.Pos}: {convertedPieces} piece(s) converted -> firing credit x{convertedPieces} for {owner.PlayerName}; formed marks carried");
    }
}

/// <summary>POT tuning constants that are not per-server config knobs.</summary>
internal static class PotConst
{
    /// <summary>The wheel-thrown clayforming co-grant factor: the wheel removes the voxel-by-voxel
    /// skill expression, so it banks a fraction of the freehand raw (xSkills helve precedent).</summary>
    public const double WheelRawFactor = 0.35;
}
