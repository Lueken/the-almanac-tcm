using System;
using System.Collections.Generic;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

using AlmanacTcm.Leveling;

namespace AlmanacTcm.Domains;

/// <summary>
/// BRE — the two brewing verbs (technique-maps §BRE, both [vanilla]) plus the signature.
///
/// ATTRIBUTION MODEL (resolved 2026-07-22 with Jeffrey): the ruled "grant at completion / bank
/// while offline" cannot work — the Ledger only appends for an ONLINE player, and a seal completes
/// days later when the sealer is almost always offline. So the GRANT lands at the SEAL / IGNITE
/// (the skilled act, player online, recipe already known so the output class is known), deduped by
/// ferment type. This rewards actual play time, not idle offline barrels; the existing dedup ring
/// + daily K ceiling are the only cap needed. The completion-time EFFECTS that do not touch the
/// ledger — the spoilage taper voiding the batch, the portion dock, the Brewer's Mark stamp — still
/// fire at completion using the owner's rank FROZEN at seal (stored in a persisted pos map).
///
/// Output-classified grant (RULED pickling split): alcoholic ferments = BRE 100; non-alcoholic
/// preserves (pickle/brine/cured/vinegar/cheese/yogurt) = COO 50 / BRE 50. Distillation = BRE 100.
///
/// The spoilage taper (THE FRAMEWORK'S ONE RULED EXCEPTION): a rank-scaled chance the ferment voids
/// at completion — full while Untrained, tapering to ZERO at Journeyman I (NOT snap-at-Novice). This
/// single lever is both the Axis 1 penalty and the Axis 3 reliability spine. Plus reduced portions
/// while Untrained, and the Brewer's Mark ("Cured by X") on SOLID preserves only (liquids merge and
/// erase a mark). Deferred thin (ruling flags droppable): seal-time/boiler-fuel economy, input-waste
/// thrift, the exceptional-batch proc (inert without a variant asset).
/// </summary>
public static class BrePatches
{
    private static AlmanacTcmModSystem? Core => AlmanacTcmModSystem.ServerInstance;
    private static ICoreServerAPI? sapi;
    private static IWorldAccessor? serverWorld;

    public const string BreByAttr = "almanactcm:breby";
    public const string BreByNameAttr = "almanactcm:brebyname";
    public const string BreTierAttr = "almanactcm:bretier";

    /// <summary>Vessel pos -> the sealer's frozen mark, packed "uid|name|tier". Set at seal, read at
    /// the unattended completion (spoilage/portion/mark), then removed. Persisted: a seal matures
    /// across days and restarts.</summary>
    private static Dictionary<string, string> sealOwners = new();

    private static string PosKey(BlockPos pos) => $"{pos.X}/{pos.InternalY}/{pos.Z}";

    public static void RegisterServer(ICoreServerAPI api)
    {
        sealOwners = new();
        sapi = api;
        serverWorld = api.World;
        api.Event.SaveGameLoaded += () =>
        {
            try
            {
                byte[]? data = api.WorldManager.SaveGame.GetData("almanacBreSealOwners");
                if (data != null)
                    sealOwners = Vintagestory.API.Util.SerializerUtil.Deserialize<Dictionary<string, string>>(data) ?? new();
                TcmLog.Cat(api, TcmLog.Config, $"BRE seal owners loaded: {sealOwners.Count} sealed vessel(s)");
            }
            catch (Exception e) { TcmLog.Error(api, $"BRE seal-owner map unreadable ({e.Message}); starting empty"); }
        };
        api.Event.GameWorldSave += () =>
            api.WorldManager.SaveGame.StoreData("almanacBreSealOwners",
                Vintagestory.API.Util.SerializerUtil.Serialize(sealOwners));
    }

    public static void PatchConditional(ICoreAPI api, Harmony harmony)
    {
        // Barrel (vanilla): grant at the seal packet, apply effects at completion.
        var tb = AccessTools.TypeByName("Vintagestory.GameContent.BlockEntityBarrel");
        if (tb != null)
        {
            harmony.Patch(AccessTools.DeclaredMethod(tb, "OnReceivedClientPacket"),
                prefix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(SealPrefix))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(BarrelSealPostfix))));
            harmony.Patch(AccessTools.DeclaredMethod(tb, "OnEvery3Second"),
                prefix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(FermentPrefix))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(FermentPostfix))));
            var brk = AccessTools.DeclaredMethod(tb, "OnBlockBroken");
            if (brk != null) harmony.Patch(brk, postfix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(VesselBrokenPostfix))));
            TcmLog.Info(api, "BRE fermentation hooked (barrel seal grant + completion effects + break cleanup)");
        }
        else TcmLog.Warn(api, "BRE barrel seam not found (BlockEntityBarrel); fermentation verb inactive");

        // Distillation (vanilla): grant at the boiler interact (owner online), the still-operation act.
        var to = AccessTools.TypeByName("Vintagestory.GameContent.BlockEntityBoiler");
        var mo = to == null ? null : AccessTools.DeclaredMethod(to, "OnInteract");
        if (mo != null)
        {
            harmony.Patch(mo, postfix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(BoilerPostfix))));
            TcmLog.Info(api, "BRE distillation hooked (boiler OnInteract)");
        }
        else TcmLog.Warn(api, "BRE distillation seam not found (BlockEntityBoiler.OnInteract); distilling verb inactive");

        // Fermentaria clay fermenter (conditional): the pre-metal seal, same verb, its own BE.
        // The namespaced name is load-bearing and was WRONG until 2026-09-15: the type is
        // Fermentaria.BlockEntities.BESimpleFermentingContainer (verified by decompiling
        // FermentariaForked.dll 1.0.4), not Fermentaria.BESimpleFermentingContainer. Harmony's
        // TypeByName falls back to matching Type.Name against the WHOLE string, so a wrong
        // namespace does not near-miss, it returns null - and the old else-branch then logged
        // "fermentaria absent" with the mod plainly installed. Bare name kept as a fork fallback.
        var tf = AccessTools.TypeByName("Fermentaria.BlockEntities.BESimpleFermentingContainer")
              ?? AccessTools.TypeByName("FermentariaForked.BlockEntities.BESimpleFermentingContainer")
              ?? AccessTools.TypeByName("BESimpleFermentingContainer");
        if (tf != null)
        {
            var pkt = AccessTools.DeclaredMethod(tf, "OnReceivedClientPacket");
            var tick = AccessTools.DeclaredMethod(tf, "OnEvery3Second");   // private; the 3s listener
            var fbrk = AccessTools.DeclaredMethod(tf, "OnBlockBroken");
            var fto = AccessTools.DeclaredMethod(tf, "ToTreeAttributes");
            var ffrom = AccessTools.DeclaredMethod(tf, "FromTreeAttributes");
            if (pkt != null) harmony.Patch(pkt, prefix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(SealPrefix))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(FermenterSealPostfix))));
            if (tick != null) harmony.Patch(tick,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(FermenterTickPrefix))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(FermenterTickPostfix))));
            if (fbrk != null) harmony.Patch(fbrk, postfix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(VesselBrokenPostfix))));

            // THE TURN on the clay fermenter (2026-09-15): same state, riding the same tree.
            if (fto != null) harmony.Patch(fto, postfix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(FermenterToTreePostfix))));
            if (ffrom != null) harmony.Patch(ffrom, postfix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(FermenterFromTreePostfix))));
            var fblock = AccessTools.TypeByName("Fermentaria.Blocks.BSimpleClayFermenter");
            var finteract = fblock == null ? null : AccessTools.DeclaredMethod(fblock, "OnBlockInteractStart");
            if (finteract != null)
                harmony.Patch(finteract, prefix: new HarmonyMethod(AccessTools.Method(typeof(BrePatches), nameof(FermenterTendPrefix))));
            else TcmLog.Warn(api, "BRE clay fermenter found but its interact seam was not; the Turn cannot be TENDED on it");

            TcmLog.Info(api, "BRE fermentaria clay-fermenter hooked (seal grant + completion + the Turn"
                + (finteract != null ? " + tend)" : ", NO tend)"));
        }
        else if (api.ModLoader.IsModEnabled("fermentariaforked") || api.ModLoader.IsModEnabled("fermentaria"))
            TcmLog.Warn(api, "BRE fermentaria IS installed but BESimpleFermentingContainer was not found; "
                + "clay-fermenter seal grant and the Turn are both inactive on it (barrel unaffected)");
        else TcmLog.Cat(api, TcmLog.Config, "BRE fermentaria absent; clay-fermenter variant inactive (barrel unaffected)");
        // The Brewer's Mark line is contributed to Engine.ProvenanceLine (see MarkLine below),
        // which owns the whole provenance block's order and spacing.
    }

    // ------------------------------------------------------------ classification + grant

    private static bool IsPreserve(string code) =>
        code.Contains("pickl") || code.Contains("brine") || code.Contains("cured")
        || code.Contains("vinegar") || code.Contains("rennet") || code.Contains("cheese")
        || code.Contains("curd") || code.Contains("yogurt") || code.Contains("saltedmeat")
        || code.Contains("limeegg") || code.Contains("fermentedfish");

    /// <summary>The beverage half of the ferment ALLOWLIST (the 2026-09-14 inversion): outputs
    /// that are genuinely a fermented drink or culture. Built from the enumerated sealed-recipe
    /// set of The Quire (495 distinct outputs), not guessed: vanilla and Biodiversity ciders and
    /// mead all ship as ciderportion-*, Fermentaria's wines as neolithicwine-*, Expanded Foods'
    /// wild yeast as yeastwaterportion. A ferment mod this misses shows up in the unclassified
    /// log line below and gets added here; missing means inert, never punished.</summary>
    private static bool IsFermentBeverage(string code) =>
        code.Contains("ciderportion") || code.Contains("neolithicwine") || code.Contains("yeastwater");

    /// <summary>The leather-making barrel chain (hide -> soaked -> prepared -> leather -> dyed): a
    /// sealed barrel process, but NOT brewing. Folded to HUN 2026-07-22 (the leatherworking-domain
    /// question — the crafts that use leather are grant-less grid crafts, so tanning is the only
    /// earnable leather verb, and it is the end of HUN's carcass chain). May re-home when TAI ships.</summary>
    // "pelt" must not match "spelt": ciderportion-spelt and the Fermentaria spelt wines were
    // classifying as tanning and paying HUN for brewing (found 2026-09-14 by simulating the
    // classifier over every sealed output on The Quire).
    private static bool IsTanning(string code) =>
        code.Contains("leather") || code.Contains("hide")
        || (code.Contains("pelt") && !code.Contains("spelt"));

    /// <summary>Barrel recipes that earn nothing: reagent prep (lime slaking, tannin steeping) that
    /// FEEDS tanning but is not itself the transformation verb. Skipped by every domain.</summary>
    private static bool IsNonEarning(string code) =>
        code.Contains("limewater") || code.Contains("slakedlime") || code.Contains("tannin");

    /// <summary>A dye bath: any ingredient whose code path starts with "dye". Ingredient-keyed
    /// rather than output-keyed so vanilla and wool-mod dye recipes both match unenumerated.
    ///
    /// Extended 2026-09-14 (the MasterKjed report): the wool mod dyes its browns with tannin and
    /// mordants with alum/cassiterite/chromite, none of which are named "dye", so a Tailor's brown
    /// twine was classified as brewing and rolled the ferment dice. A tannin or mordant bath is a
    /// dye bath when the thing in the barrel is textile. Output-guarded so tannin + hide stays
    /// tanning (that branch also runs first). Washing and bleaching stay unmatched on purpose:
    /// they are prep, they earn nothing, and under the allowlist they can no longer rot.</summary>
    private static bool IsDyeing(BarrelRecipe recipe, string outputCode)
    {
        if (recipe.Ingredients == null) return false;
        bool textileOut = outputCode.Contains("twine") || outputCode.Contains("cloth")
            || outputCode.Contains("fiber") || outputCode.Contains("wool");
        foreach (var ing in recipe.Ingredients)
        {
            string? path = ing?.Code?.Path;
            if (path == null) continue;
            if (path.StartsWith("dye")) return true;
            if (textileOut && (path.Contains("tanninportion") || path.Contains("dilutedalum")
                || path.Contains("dilutedcassiterite") || path.Contains("dilutedchromite"))) return true;
        }
        return false;
    }

    /// <summary>Sealed outputs already logged as unclassified, so the log line fires once per
    /// code per session rather than once per barrel.</summary>
    private static readonly HashSet<string> loggedUnclassified = new();

    /// <summary>The seal is the skilled act: grant BRE (output-classified) to the online sealer and
    /// freeze their rank for the completion-time effects. Called from both barrel and fermenter.
    /// Returns the ferment's preserve flag when it IS a ferment (the caller wires the turn
    /// schedule off it), null for everything routed elsewhere or inert.</summary>
    private static bool? StoreAndGrantSeal(ICoreAPI api, BlockPos pos, IPlayer player, BarrelRecipe? recipe)
    {
        // A new seal retires all turn/owner state from the previous contents,
        // including when the new batch is tanning or another non-ferment.
        BreTurnSystem.Drop(pos);
        sealOwners.Remove(PosKey(pos));
        if (player == null || recipe?.Output?.ResolvedItemStack?.Collectible == null) return null;
        string code = recipe.Output.ResolvedItemStack.Collectible.Code?.ToString() ?? "ferment";
        int cx = HashCode.Combine("ferment", pos.GetHashCode(), code, (serverWorld?.ElapsedMilliseconds ?? 0) / 60000);

        // Leather tanning is a barrel seal, but it is HUN's verb (butchery -> tanning), not BRE.
        if (IsTanning(code))
        {
            Core?.Ledger?.Log(player, HunDomain.Code, HunDomain.TechTanning, cx);
            TcmLog.Cat(api, "bre", $"seal at {pos}: leather tanning ({code}) -> HUN tanning for {player.PlayerName}");
            return null; // no BRE grant, no completion effects (tanning has no ruled spoilage/mark)
        }
        // Dyeing is a barrel seal, but it is TAI's verb (RULED 2026-08-08): cloth + dye in,
        // dyed textile out. Detected by a dye/tannin/mordant ingredient, so it covers vanilla
        // and the wool mod without enumerating outputs. Consumes real dye, so it is
        // farm-resistant by cost.
        if (IsDyeing(recipe, code))
        {
            Core?.Ledger?.Log(player, TaiDomain.Code, TaiDomain.TechDye, cx);
            TcmLog.Cat(api, "bre", $"seal at {pos}: dye bath ({code}) -> TAI dye for {player.PlayerName}");
            return null; // no BRE grant, no completion effects
        }
        // Alchemical matter is the alchemist's seal (RULED 2026-10-08, LGD-91: Conjunction
        // crafting is ALC, zero cooking — and under the allowlist below, a steeped descent
        // draught was earning NOTHING, one of the 495 inert outputs the inversion swallowed).
        // Same routing shape as tanning and dye above: the verb belongs to another domain, so
        // BRE abstains — no spoilage taper, no Brewer's Mark on an occult flask.
        if (CooPatches.IsAlcMatter(recipe.Output.ResolvedItemStack))
        {
            Core?.Ledger?.Log(player, AlcDomain.Code, AlcDomain.TechReagentWork, cx);
            TcmLog.Cat(api, "bre", $"seal at {pos}: alchemical matter ({code}) -> ALC reagentwork for {player.PlayerName}");
            return null;
        }
        if (IsNonEarning(code)) // lime/tannin reagent prep: feeds tanning, earns nothing
        {
            TcmLog.Cat(api, "bre", $"seal at {pos}: non-earning barrel prep ({code}); no grant");
            return null;
        }

        // THE ALLOWLIST (2026-09-14 inversion, the Vinni_Pukh / MasterKjed reports). This used
        // to be a denylist: everything not tanning, dye, or reagent prep fell through to "this
        // is brewing" and took the BRE grant, the spoilage taper, and the Mark. Written against
        // vanilla's recipe list, that fall-through swallowed 495 distinct sealed outputs on The
        // Quire: composting, wool washing, offal rinsing, plank aging, hive parts, canopies,
        // corroded copper, Conjunction draughts. Compost could spoil INTO rot. Now a seal must
        // be positively recognised as a ferment to be one; everything else is inert, logged once
        // per code so real ferments this misses can be enumerated. A denylist's misses punish
        // players; an allowlist's misses merely under-pay, visibly.
        bool preserve = IsPreserve(code);
        if (!preserve && !IsFermentBeverage(code))
        {
            if (loggedUnclassified.Add(code))
                TcmLog.Cat(api, "bre", $"seal at {pos}: unclassified sealed recipe ({code}) -> inert; add to the ferment allowlist if it is one");
            return null; // no grant, no sealOwners stamp, so no completion effects can ever touch it
        }

        // Alcoholic = BRE 100; non-alcoholic preserve = COO 50 / BRE 50 (the ruled pickling split).
        Core?.Ledger?.Log(player, BreDomain.Code, BreDomain.TechFermenting, cx, preserve ? 0.5 : 1.0);
        if (preserve)
            Core?.Ledger?.Log(player, CooDomain.Code, CooDomain.TechSalting, cx, 0.5);

        sealOwners[PosKey(pos)] = $"{player.PlayerUID}|{player.PlayerName}|{BreDomain.LevelOf(player)}";
        TcmLog.Cat(api, "bre", $"seal at {pos} by {player.PlayerName} -> {(preserve ? "preserve (COO/BRE split)" : "beverage (BRE)")}: {code}");
        return preserve;
    }

    /// <summary>Completion-time effects, no ledger touch (works offline): the spoilage taper voids
    /// the batch by the sealer's frozen rank, else dock portions (Untrained) and stamp the Brewer's
    /// Mark on solids. Called once, when a sealed vessel crafts.</summary>
    private static void CompletionEffects(ICoreAPI api, BlockPos pos, ItemSlot? outSlot, ItemSlot? solidSlot)
    {
        string key = PosKey(pos);
        if (!sealOwners.TryGetValue(key, out string? packed) || packed == null) return;
        sealOwners.Remove(key);
        var stack = outSlot?.Itemstack;
        if (stack?.Collectible == null) return;

        string[] p = packed.Split('|');
        if (p.Length < 3 || !int.TryParse(p[2], out int tier)) return;

        // THE TURN (2026-09-14, replacing the spoilage taper's blind roll): the batch fails
        // only when a turn's window was burned through while the sealer was online to answer
        // it. Deterministic, announced, and answerable; the roll is retired.
        if (BreTurnSystem.ConsumeSpoiled(pos))
        {
            var rot = api.World.GetItem(new AssetLocation("game:rot"));
            var liquid = BlockLiquidContainerBase.GetContainableProps(stack);
            var quantity = liquid == null ? stack.StackSize : (int)(stack.StackSize / Math.Max(1f, liquid.ItemsPerLitre));
            outSlot!.Itemstack = null;
            if (rot != null)
            {
                var spoiled = new ItemStack(rot, Math.Max(1, quantity / 2));
                if (solidSlot is { Empty: true }) { solidSlot.Itemstack = spoiled; solidSlot.MarkDirty(); }
                else api.World.SpawnItemEntity(spoiled, pos);
            }
            outSlot.MarkDirty();
            TcmLog.Cat(api, "bre", $"seal at {pos} went to rot: a turn went untended past its window");
            return;
        }

        // Reduced portions while Untrained (clears at Novice).
        if (tier <= 0)
        {
            double f = BreDomain.Knob(BreDomain.PortionUntrained, 0.75);
            int docked = Math.Max(1, (int)Math.Floor(stack.StackSize * f));
            if (docked < stack.StackSize) { stack.StackSize = docked; outSlot!.MarkDirty(); }
        }

        // The Brewer's Mark: durable only on SOLID preserves (liquids merge and erase it).
        if (tier >= Rank.Journeyman && BlockLiquidContainerBase.GetContainableProps(stack) == null)
        {
            stack.Attributes.SetString(BreByAttr, p[0]);
            stack.Attributes.SetString(BreByNameAttr, p[1]);
            stack.Attributes.SetInt(BreTierAttr, tier);
            outSlot!.MarkDirty();
            TcmLog.Cat(api, "bre", $"seal at {pos}: Brewer's Mark of {p[1]} on {stack.Collectible.Code?.Path}");
        }

        // The Brewmaster's measure (0.5 ruling, 2026-08-22): a Grandmaster's seal can pay over
        // the rating. Runs after the spoil roll (a GM never spoils; the taper is long spent)
        // and never meets the Untrained dock, so the levers cannot stack. The capability lives
        // in the COUNT so liquids stay attribute-clean; barrel and fermenter both route here.
        if (tier >= Rank.Grandmaster
            && api.World.Rand.NextDouble() < BreDomain.Knob(BreDomain.MeasureChanceGm, 0.25))
        {
            int bonus = Math.Max(1, (int)Math.Round(
                stack.StackSize * BreDomain.Knob(BreDomain.MeasureBonusFraction, 0.10)));
            stack.StackSize += bonus;
            outSlot!.MarkDirty();
            TcmLog.Cat(api, "bre", $"seal at {pos}: the Brewmaster's measure pays +{bonus} over the rating");
        }
    }

    // ------------------------------------------------------------ barrel hooks (direct cast)

    public static void SealPrefix(BlockEntity __instance, int packetid, out bool __state)
    {
        __state = packetid == 1337 && __instance?.Api?.Side == EnumAppSide.Server
            && !BreTurnSystem.VesselSealed(__instance);
    }

    public static void BarrelSealPostfix(BlockEntity __instance, IPlayer player, int packetid, bool __state)
    {
        if (!__state || __instance is not BlockEntityBarrel be || !be.Sealed) return;
        bool? preserve = StoreAndGrantSeal(be.Api, be.Pos, player, be.CurrentRecipe);
        if (preserve != null) BreTurnSystem.OnSealed(be, player, preserve.Value);
    }

    public static bool FermentPrefix(BlockEntity __instance, out string? __state)
    {
        __state = null;
        if (__instance is not BlockEntityBarrel be || be.Api?.Side != EnumAppSide.Server) return true;
        if (be.Sealed && be.CurrentRecipe?.Output?.ResolvedItemStack?.Collectible != null)
            __state = be.CurrentRecipe.Output.ResolvedItemStack.Collectible.Code?.ToString();

        // THE TURN (2026-09-14): fire/burn/expire this cask's turns, and HOLD the craft
        // (skip vanilla's tick) when it stands complete with a turn still untended.
        if (BreTurnSystem.Tick(be)) { __state = null; return false; }
        return true;
    }

    public static void FermentPostfix(BlockEntity __instance, string? __state)
    {
        if (__state == null || __instance is not BlockEntityBarrel be || be.Api?.Side != EnumAppSide.Server) return;
        if (!be.Sealed) FinishBatch(be, be.Inventory, __state);
    }

    /// <summary>A sealed vessel destroyed before completion (broken, or burned in a fire) leaves an
    /// orphaned owner entry — drop it. The sealer keeps the XP already banked at seal (the skilled
    /// act happened); only the physical contents are lost, exactly as vanilla loses a sealed barrel's
    /// contents on break. No exploit either way. A no-op if completion already consumed the entry.</summary>
    public static void VesselBrokenPostfix(BlockEntity __instance)
    {
        if (__instance?.Api == null) return;
        if (__instance.Api.Side == EnumAppSide.Client)
        {
            BreTurnSystem.DropDisplay(__instance.Pos);
            return;
        }
        BreTurnSystem.Drop(__instance.Pos);
        if (sealOwners.Remove(PosKey(__instance.Pos)))
            TcmLog.Cat(__instance.Api, "bre", $"sealed vessel at {__instance.Pos} destroyed pre-completion; owner entry dropped (seal XP kept)");
    }

    // ------------------------------------------------------------ boiler (distillation)

    public static void BoilerPostfix(BlockEntity __instance, IPlayer byPlayer, bool __result)
    {
        if (!__result || __instance?.Api?.Side != EnumAppSide.Server || byPlayer == null) return;
        // Operating the still is the online act; deduped per boiler per minute (per-session verb).
        Core?.Ledger?.Log(byPlayer, BreDomain.Code, BreDomain.TechDistilling,
            HashCode.Combine("distill", __instance.Pos.X, __instance.Pos.Y, __instance.Pos.Z,
                (serverWorld?.ElapsedMilliseconds ?? 0) / 60000));
    }

    // ------------------------------------------------------------ fermentaria hooks (Traverse)

    private static (bool sealed_, BarrelRecipe? recipe, IInventory? inv) ReadFermenter(BlockEntity be)
    {
        var tv = Traverse.Create(be);
        bool s = tv.Field("Sealed").GetValue<bool>();
        var r = tv.Field("CurrentRecipe").GetValue() as BarrelRecipe;
        var inv = (tv.Property("Inventory").GetValue() ?? tv.Field("inventory").GetValue()) as IInventory;
        return (s, r, inv);
    }

    public static void FermenterSealPostfix(BlockEntity __instance, IPlayer player, int packetid, bool __state)
    {
        if (!__state || !BreTurnSystem.VesselSealed(__instance)) return;
        bool? preserve = StoreAndGrantSeal(__instance.Api, __instance.Pos, player, ReadFermenter(__instance).recipe);
        if (preserve != null) BreTurnSystem.OnSealed(__instance, player, preserve.Value);
    }

    public static bool FermenterTickPrefix(BlockEntity __instance, out string? __state)
    {
        __state = null;
        if (__instance?.Api?.Side != EnumAppSide.Server) return true;
        var (s, r, _) = ReadFermenter(__instance);
        if (s && r?.Output?.ResolvedItemStack?.Collectible != null)
            __state = r.Output.ResolvedItemStack.Collectible.Code?.ToString();

        // THE TURN: fire/burn/expire this vessel's turns, and HOLD the craft (skip the mod's own
        // tick) when it stands complete with a turn still untended. Same contract as the barrel.
        if (BreTurnSystem.Tick(__instance)) { __state = null; return false; }
        return true;
    }

    private static void FinishBatch(BlockEntity vessel, IInventory? inventory, string expected)
    {
        if (inventory == null || inventory.Count == 0) return;
        foreach (var slot in inventory)
        {
            if (slot.Itemstack?.Collectible.Code.ToString() != expected) continue;
            CompletionEffects(vessel.Api, vessel.Pos, slot, inventory[0]);
            break;
        }
        BreTurnSystem.Drop(vessel.Pos);
        sealOwners.Remove(PosKey(vessel.Pos));
        vessel.MarkDirty(true);
    }

    public static bool FermenterTendPrefix(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel, ref bool __result)
        => BreTurnSystem.TryTend(world, byPlayer, blockSel, ref __result);

    public static void FermenterToTreePostfix(BlockEntity __instance, ITreeAttribute tree)
        => BreTurnSystem.WriteTree(__instance, tree);

    public static void FermenterFromTreePostfix(BlockEntity __instance, ITreeAttribute tree, IWorldAccessor worldForResolving)
        => BreTurnSystem.ReadTree(__instance, tree, worldForResolving);

    public static void FermenterTickPostfix(BlockEntity __instance, string? __state)
    {
        if (__state == null || __instance?.Api?.Side != EnumAppSide.Server) return;
        var vessel = ReadFermenter(__instance);
        if (!vessel.sealed_) FinishBatch(__instance, vessel.inv, __state);
    }

    // ------------------------------------------------------------ Brewer's Mark tooltip

    /// <summary>The Brewer's Mark line (Journeyman up, solid preserves only): Cured by / Aged by /
    /// a masterwork-preserve line. Placement, order and spacing belong to
    /// <see cref="Engine.ProvenanceLine"/>; this only decides what BRE has to say.</summary>
    public static string? MarkLine(ItemStack stack)
    {
        var attrs = stack?.Attributes;
        string? name = attrs?.GetString(BreByNameAttr);
        if (string.IsNullOrEmpty(name)) return null;
        int tier = attrs!.GetInt(BreTierAttr);
        return
            tier >= Rank.Grandmaster ? Lang.Get("almanactcm:masterpreserve-by", name)
            : tier >= Rank.Master ? Lang.Get("almanactcm:aged-by", name)
            : tier >= Rank.Journeyman ? Lang.Get("almanactcm:cured-by", name)
            : null;
    }
}
