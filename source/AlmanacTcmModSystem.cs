using AlmanacTcm.Config;
using AlmanacTcm.Leveling;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

[assembly: ModInfo("The Almanac: Trades, Callings & Mastery", "almanactcm",
    Authors = new string[] { "Venah" },
    Description = "Identity-first trade progression for the modded world.",
    Version = "0.6.6")]

namespace AlmanacTcm;

/// <summary>
/// Engine spine for The Almanac: Trades, Callings & Mastery. Owns the day
/// ledger, the 3am consolidation, rank state, and the domain registries.
/// Build order per docs/design/build-track-1.md (T1.0 scaffold → T1.1 vendored
/// substrate → T1.2 ledger engine → T1.3 affinity → T1.4 MET pilot).
/// </summary>
public class AlmanacTcmModSystem : ModSystem
{
    /// <summary>Minimum sibling version enforced at runtime; modinfo declares the
    /// dependency bare ("") so X.Y.Z-dev builds satisfy it (Almanac convention).
    ///
    /// 0.2.0, which carries RegisterCropFamiliarity: the seam the Crops tab reads to show
    /// what THIS reader has grown. The seam landed IN 0.2.0 rather than after it, because
    /// the pair ships together for the season and the version was not re-cut for it.
    ///
    /// Worth knowing when it is next moved: unlike the reveal and quest-step seams, this one
    /// cannot degrade quietly. FarCropFamiliarity implements an interface, so an Illuminated
    /// without it is a TypeLoadException at registration rather than a feature that stays
    /// off. There is no earlier 0.2.0 in the wild to strand, but if that ever changes, the
    /// floor has to move in the same commit as the seam.
    ///
    /// Before that, 0.1.4, which carries the quest-step API (GetQuestStepsFor, the fuel for
    /// TCM's step toasts) and the `doneWhen` rendering that ticks those steps in the book.
    ///
    /// History, since the reasoning still applies: the floor before this was 0.1.2, for the
    /// PACK-LEVEL `revealedBy` the guides use (alloys, smithing), which Illuminated only
    /// honours from 0.0.18. Below that the field is ignored and the chapter degrades open,
    /// so nothing breaks loudly: the earned reveal simply never happens and the chapter sits
    /// visible from the first login, which is the whole thing it exists to prevent. Pinned
    /// to 0.1.2 rather than 0.0.18 so the pair stays in step, and that holds at 0.1.4.</summary>
    private const string MinIlluminatedVersion = "0.3.2";

    /// <summary>Static access for Harmony patches, split by side (set in Start, cleared in
    /// Dispose). Singleplayer loads BOTH a client-side and a server-side ModSystem in one
    /// process, sharing these statics, and the client's Start runs last. A single shared
    /// static therefore ended up pointing at the client instance, where Ledger/Server/Affinity
    /// and the loaded GlobalConfig are null, so every server-side grant silently no-opped
    /// (the 0.4.2 singleplayer zero-XP bug). Resolve by the side the call site runs on.</summary>
    public static AlmanacTcmModSystem? ServerInstance { get; private set; }

    /// <summary>Client-side counterpart of <see cref="ServerInstance"/>: the instance that owns
    /// Client, AlloyLedger, and the synced AlloyLedgerGated flag.</summary>
    public static AlmanacTcmModSystem? ClientInstance { get; private set; }

    /// <summary>Static: one patch pass per process (singleplayer runs Start for both
    /// sides in one process; tooltip patches must exist client-side too).</summary>
    private static HarmonyLib.Harmony? harmony;

    public TcmGlobalConfig GlobalConfig { get; private set; } = new();

    /// <summary>The domain registry. Populated (all 22 domains, conditionals marked
    /// Enabled=false when their mod is absent) before any player joins.</summary>
    public DomainSetTemplate Template { get; } = new();

    public LevelingServer? Server { get; private set; }
    public LevelingClient? Client { get; private set; }
    public Engine.LedgerSystem? Ledger { get; private set; }
    public Engine.AffinitySystem? Affinity { get; private set; }
    public Engine.TcmCommands? Commands { get; private set; }

    public override void Start(ICoreAPI api)
    {
        base.Start(api);
        if (api.Side == EnumAppSide.Server) ServerInstance = this;
        else ClientInstance = this;
        EnforceSiblingVersions(api);
        RegisterDomains(api);

        // FAR crop behaviors (RULED 2026-08-22): registered on BOTH sides so the blocktype
        // attachment patches (assets/almanactcm/patches/far-crop-behaviors.json) parse
        // identically everywhere; the behaviors themselves act server-side only.
        api.RegisterCropBehavior("AlmanacNitrogenFixing", typeof(Farming.CropBehaviorNitrogenFixing));
        api.RegisterCropBehavior("AlmanacSecondaryNutrients", typeof(Farming.CropBehaviorSecondaryNutrients));

        // The worked-ground overlay (FOR Memory + FIS Read) rides the vanilla map system's own
        // per-player data channel; registered both sides like every MapLayer.
        api.ModLoader.GetModSystem<Vintagestory.GameContent.WorldMapManager>()
            ?.RegisterMapLayer<Overlay.AlmanacSpotsLayer>("almanacworkedground", 0.7);

        // HUN Phase 3 — the Hunter's Map: SHELVED 2026-07-18, see source/Overlay/HuntersMapLayer.cs
        // for the state of play. The layer works end to end but two problems remain unsolved: the
        // painted country is cut at a hard border on the leading edge of the view, and four merged
        // species blanket most of the map. Re-enable this line to bring it back.
        // api.ModLoader.GetModSystem<Vintagestory.GameContent.WorldMapManager>()
        //     ?.RegisterMapLayer<Overlay.HuntersMapLayer>("almanachuntersmap", 0.75);

        if (harmony == null)
        {
            harmony = new HarmonyLib.Harmony("almanactcm");

            // PatchAll, but CLASS BY CLASS. This is what Harmony's own PatchAll does internally
            // (GetTypesFromAssembly -> CreateClassProcessor(type).Patch()), except that the stock
            // call is all-or-nothing: the FIRST annotated class that fails to resolve throws, Start
            // aborts here, and the mod is left loaded-but-dead. No ledger, no Saves/AlmanacTcm
            // folder, not one domain doing anything, and the only trace is a single exception in
            // server-main.log. From the player's side that is indistinguishable from the mod not
            // being installed, which is why it gets reported as "TCM isn't working at all" rather
            // than as a crash. It killed 0.5.11-dev4 (one wrong parameter name on
            // BlockEntityBarrel.FromTreeAttributes) and it is the same shape as the field report of
            // 2026-09-15. The conditional patches below have been isolated since the 0.3.85 lesson;
            // the 82 annotated classes never were. Now a bad seam costs its own class and no more.
            int okClasses = 0, badClasses = 0;
            System.Type[] patchTypes;
            try { patchTypes = System.Reflection.Assembly.GetExecutingAssembly().GetTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException e)
            {
                patchTypes = System.Array.FindAll(e.Types, t => t != null)!;
                TcmLog.Error(api, $"some TCM types failed to load ({e.Message}); patching what resolved");
            }
            foreach (var t in patchTypes)
            {
                // Same filter Harmony's own PatchAll applies before building a processor. Without
                // it every non-patch type in the assembly gets one, and any that objected would be
                // logged as a FAILED patch class it never was.
                if (t.GetCustomAttributes(typeof(HarmonyLib.HarmonyAttribute), true).Length == 0) continue;
                try
                {
                    var applied = harmony.CreateClassProcessor(t).Patch();
                    if (applied != null && applied.Count > 0) okClasses++;
                }
                catch (System.Exception e)
                {
                    badClasses++;
                    TcmLog.Error(api, $"annotated patch class '{t.FullName}' failed to apply "
                        + $"({e.Message}); that seam is inactive, the rest of the mod loads");
                }
            }
            if (badClasses > 0)
                TcmLog.Error(api, $"{badClasses} annotated patch class(es) FAILED and were skipped; "
                    + $"{okClasses} applied. The mod is running with gaps, not dead.");
            else TcmLog.Info(api, $"annotated patches applied ({okClasses} class(es))");

            // Each conditional patch is isolated: a single bad mod-seam (an ambiguous match, a
            // renamed type) must WARN and skip its own domain, never abort Start and half-load
            // the mod (0.3.85 lesson: an ambiguous BESnare.OnInteract match crashed the whole
            // mod client+server and ping-timed-out every join).
            void Try(string label, System.Action patch)
            {
                try { patch(); }
                catch (System.Exception e)
                {
                    TcmLog.Error(api, $"conditional patch '{label}' failed ({e.Message}); that domain's seam is inactive, rest of the mod loads");
                }
            }

            Try("MET-conditional", () => Domains.MetConditionalPatches.PatchAllPresent(api, harmony));
            Try("MET-gate", () => Domains.MetGatePatches.PatchConditional(api, harmony));
            Try("MET-signature", () => Domains.MetSignaturePatches.PatchConditional(api, harmony));
            // COMPAT, not mechanic: the Smithing Plus cast-tool scan behind the anvil-look
            // freeze. Migrated from thequire 0.1.25 because the freeze is a client-side path
            // and singleplayer players never load a server patch mod.
            Try("MET-anvil-lag", () => Domains.MetSmithingPlusAnvilLag.PatchConditional(api, harmony));
            // COMPAT + one ruled balance line: bits/native nuggets warm on the forge (asset
            // patch supplies forgable); heated nuggets top up in-progress pieces only.
            Try("MET-forge-heating", () => Domains.MetForgeHeatingPatches.PatchConditional(api, harmony));
            Try("MIN-conditional", () => Domains.MinConditionalPatches.PatchAllPresent(api, harmony));
            Try("WOO-fallingtree", () => Domains.WooFallingTreePatches.PatchConditional(api, harmony));
            Try("WOO-stump", () => Domains.WooStumpPatches.PatchConditional(api, harmony));
            Try("WOO-idg", () => Domains.WooIdgPatches.PatchConditional(api, harmony));
            Try("WOO-iw", () => Domains.WooIwPatches.PatchConditional(api, harmony));
            Try("FOR-aca", () => Domains.ForAcaPatches.PatchConditional(api, harmony));
            Try("FIS-ps", () => Domains.FisPsPatches.PatchConditional(api, harmony));
            Try("FIS-trap", () => Domains.FisTrapPatches.PatchConditional(api, harmony));
            Try("FIS-ecology", () => Domains.FisEcologyPatches.PatchConditional(api, harmony));
            Try("MIN-stonebound", () => Domains.MinStoneboundPatches.PatchConditional(api, harmony));
            Try("FIS-gate", () => Domains.FisGearGate.PatchConditional(api, harmony));
            Try("PAN", () => Domains.PanPatches.PatchConditional(api, harmony));
            Try("PAN-surveyor", () => Domains.PanSurveyor.PatchConditional(api, harmony));
            Try("HUN", () => Domains.HunPatches.PatchConditional(api, harmony));
            Try("RAN-recovery", () => Domains.RanPatches.PatchConditional(api, harmony));
            Try("RAN-firearms", () => Domains.RanFirearmsPatches.PatchConditional(api, harmony));
            Try("MEL-block", () => Domains.MelPatches.PatchConditional(api, harmony));
            Try("MEL-parry", () => Domains.MelParryPatches.PatchConditional(api, harmony));
            Try("FAR", () => Domains.FarPatches.PatchConditional(api, harmony));
            Try("FAR-soilsickness", () => Domains.FarSoilSickness.PatchGrowth(api, harmony));
            Try("FAR-soilsickness-sync", () => Domains.FarSoilSickness.PatchSync(api, harmony));
            Try("FAR-bonus", () => Domains.FarBonusPatches.PatchConditional(api, harmony));
            Try("FAR-fallow-read", () => Domains.FarFallowRead.PatchConditional(api, harmony));
            Try("COO", () => Domains.CooPatches.PatchConditional(api, harmony));
            Try("COO-bonus", () => Domains.CooBonusPatches.PatchConditional(api, harmony));
            Try("COO-ovengate", () => Domains.CooOvenGate.PatchConditional(api, harmony));
            Try("D-partquality", () => Domains.PartQualityLevers.PatchConditional(api, harmony));
            // Annotates vanilla's freshness line with the COMPOSED TCM perish delta, replacing the
            // per-domain clauses that each stated one factor as if it were the whole effect.
            // Registration order is irrelevant: it probes GetTransitionRateMul at runtime, by which
            // point every contributor is applied.
            Try("perish-attribution", () => Engine.PerishAttributionPatch.PatchConditional(api, harmony));
            // The one arbiter for the domain provenance block. Replaced seven separate annotation
            // patches on ItemStack.GetDescription that all declared Priority.Last, so their order
            // came from Assembly.GetTypes() and their blank lines compounded. Registered here
            // rather than by attribute so a missing seam warns and skips (CONVENTIONS.md 6).
            Try("provenance-line", () => Engine.ProvenanceLine.PatchConditional(api, harmony));
            Try("food-provenance", () => Engine.FoodProvenance.PatchConditional(api, harmony));
            // The other half of the identity law (LGD-362, LGD-331, LGD-299, LGD-139, LGD-158).
            // Must follow food-provenance: both append to GlobalConstants.IgnoredStackAttributes
            // and each skips keys already present, so the order is not load-bearing, but keeping
            // the pair adjacent is how the two halves stay findable as one law.
            Try("maker-mark-identity", () => Engine.MakerMarkIdentity.PatchConditional(api, harmony));
            Try("ANI", () => Domains.AniPatches.PatchConditional(api, harmony));
            Try("ANI-bonus", () => Domains.AniBonusPatches.PatchConditional(api, harmony));
            Try("POT", () => Domains.PotPatches.PatchConditional(api, harmony));
            Try("POT-bonus", () => Domains.PotBonusPatches.PatchConditional(api, harmony));
            Try("GLA", () => Domains.GlaPatches.PatchConditional(api, harmony));
            // BEE: the any-of conditional domain (oreki OR fgc). Must run BEFORE FAR reads
            // BeeDomain.Enabled? No: both read mod presence, not each other's patch state,
            // so order is free. The RouteBeekeeping switch is that shared presence test.
            Try("BEE", () => Domains.BeePatches.PatchConditional(api, harmony));
            Try("part-marks", () => Domains.ToolPartMarks.PatchConditional(api, harmony));
            Try("BRE", () => Domains.BrePatches.PatchConditional(api, harmony));
            Try("ALC", () => Domains.AlcPatches.PatchConditional(api, harmony));
            Try("ALC-brand", () => Domains.AlcBrandPatches.PatchConditional(api, harmony));
            Try("TAI", () => Domains.TaiPatches.PatchConditional(api, harmony));
            Try("TAI-mark", () => Domains.TaiMarkPatches.PatchConditional(api, harmony));
            Try("MAS", () => Domains.MasPatches.PatchConditional(api, harmony));
            Try("ENG", () => Domains.EngPatches.PatchConditional(api, harmony));
            // Assembly milestones + the IW rig gate (fifth-pass rulings, 2026-08-22).
            Try("ENG-milestones", () => Domains.EngMilestones.PatchConditional(api, harmony));
            Try("TEM", () => Domains.TemPatches.PatchConditional(api, harmony));
            // Only patches when SpecializedClasses is absent (the public-release stability fallback).
            Try("TEM-stability", () => Domains.TemStabilityFallback.PatchConditional(api, harmony));
            // Per-player storm-warning shift: TS seams when present, vanilla chat path when not.
            Try("TEM-stormshift", () => Domains.TemStormShift.PatchConditional(api, harmony));
            Try("ARC", () => Domains.ArcPatches.PatchConditional(api, harmony));
            Try("HUN-bloodtrail", () => Domains.HunBloodTrailPatches.PatchConditional(api, harmony));
            Try("WOO-collider", () => Domains.WooColliderPatches.PatchAll(api, harmony));
            Try("WOO-colliersmark", () => Domains.WooColliersMark.PatchAll(api, harmony));
            Try("alloy-ledger-furnace", () => Gui.AlloyLedgerBrickFurnacePatch.Register(api, harmony));
            Try("almanac-chat", () => Engine.AlmanacChatChannel.PatchClient(api, harmony));
            Try("ENG-overheat-readout", () => Domains.EngOverheatPatches.PatchConditional(api, harmony));
            // Industrial Story milestone detectors: the six heap/blast-furnace moments that
            // live in block-entity state, which the declarative trigger registry cannot see.
            Try("IS-milestones", () => Domains.IsMilestonePatches.PatchConditional(api, harmony));
            // Gross source torque for the same panel: captured during vanilla's own updateNetwork
            // pass, because per-source torque exists nowhere else and GetTorque mutates the rotor.
            Try("ENG-gross-torque", () => Domains.EngGrossTorque.PatchConditional(api, harmony));
            TcmLog.Info(api, "Harmony patches applied (anvil, quench, mold, smelt, firepit, tooltip, gate, mining, cave-in, felling + conditionals)");
        }
    }

    public override void StartServerSide(ICoreServerAPI sapi)
    {
        if (Domains.MetConditionalPatches.SmithingPlusPresent(sapi))
            sapi.Event.ServerRunPhase(EnumServerRunPhase.RunGame, Domains.MetConditionalPatches.BitRecoveryPatch.ReadConfig);
        // Clear the singleplayer material-gate override before anything can read it. Only a
        // singleplayer world's own savegame may set it (TcmCommands.RestoreGateOverride), so a
        // gate switched off in one world can never carry into the next world or into a server
        // joined without restarting the game.
        Domains.MetMaterialGate.SinglePlayerOverride = null;
        LoadGlobalConfig(sapi);
        Engine.LedgerSystem.DefaultFactories[Domains.MetDomain.Code] = Domains.MetDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.MinDomain.Code] = Domains.MinDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.WooDomain.Code] = Domains.WooDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.ForDomain.Code] = Domains.ForDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.FisDomain.Code] = Domains.FisDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.PanDomain.Code] = Domains.PanDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.HunDomain.Code] = Domains.HunDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.RanDomain.Code] = Domains.RanDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.MelDomain.Code] = Domains.MelDomain.Defaults;
        // The farm-to-table trio (one incumbent design lineage, one shared owner stamp).
        Engine.LedgerSystem.DefaultFactories[Domains.FarDomain.Code] = Domains.FarDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.CooDomain.Code] = Domains.CooDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.AniDomain.Code] = Domains.AniDomain.Defaults;
        // The fire-craft/vessel pair (POT this build; GLA next). POT is vanilla-floored and
        // day-one; its Potter's Mark is the container-side mirror of COO's Cook's Mark.
        Engine.LedgerSystem.DefaultFactories[Domains.PotDomain.Code] = Domains.PotDomain.Defaults;
        // GLA: the first fully-mod domain (dormant without glassmakingfork, RequiredMod in the
        // roster). The factory registers regardless; the domain is excluded from breadth/affinity
        // when disabled, and its verbs only patch when the mod is present.
        Engine.LedgerSystem.DefaultFactories[Domains.GlaDomain.Code] = Domains.GlaDomain.Defaults;
        // The consumables cluster. BRE grants at the seal/ignite (the online skilled act); completion-
        // time effects use the frozen rank. ALC is the vanilla-floored other half: remedy crafting is
        // always-on, the potion (alchemy) + wet-chemistry (industrialstory) layers are conditional, and
        // the Alchemist's Brand rides both product families.
        Engine.LedgerSystem.DefaultFactories[Domains.BreDomain.Code] = Domains.BreDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.AlcDomain.Code] = Domains.AlcDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.TaiDomain.Code] = Domains.TaiDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.MasDomain.Code] = Domains.MasDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.EngDomain.Code] = Domains.EngDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.TemDomain.Code] = Domains.TemDomain.Defaults;
        Engine.LedgerSystem.DefaultFactories[Domains.ArcDomain.Code] = Domains.ArcDomain.Defaults;
        // BEE: the first any-of conditional (oreki OR fgc). The factory registers regardless,
        // like GLA/ARC; the roster entry disables the domain when neither mod is present and
        // beekeeping stays FAR #10 (RULED 2026-07-30).
        Engine.LedgerSystem.DefaultFactories[Domains.BeeDomain.Code] = Domains.BeeDomain.Defaults;
        Server = new LevelingServer(sapi, Template);
        Ledger = new Engine.LedgerSystem(sapi, GlobalConfig, Template, Server);
        Affinity = new Engine.AffinitySystem(sapi, Server, Ledger);
        Commands = new Engine.TcmCommands(sapi, this);
        Domains.FarSoilSickness.RegisterCommands(sapi);
        Domains.FarSoilSickness.RegisterPersistence(sapi);
        Domains.FarCropCensus.RegisterCommands(sapi);

        // The declarative knowledge mint (almanac/triggers/*.json, any domain): block
        // placed/used/broken → per-player knowledge key + optional banner. Registers after
        // the LevelingServer so SetKnowledge is live; the asset category is Illuminated's
        // (hard dep), so the scan path always exists.
        Engine.KnowledgeTriggers.RegisterServer(sapi);

        // MIN's zero-Harmony server hooks (knapping practice, oreDropRate reconcile) need
        // the ledger live, so they register after it — the vanilla mining/cave-in patches
        // were already applied in Start via PatchAll.
        Domains.MinPatches.RegisterServer(sapi);

        // FOR's zero-Harmony server hooks (harvest event listener, the two-stat yield reconcile,
        // the persisted novel-finds + tapline-owner state) register after the ledger is live.
        Domains.ForPatches.RegisterServer(sapi);

        // FIS trap owners persist in a side map (no trap BE stores an owner); needs the server
        // API for its save file.
        Domains.FisTrapPatches.RegisterServer(sapi);

        // The single fish population needs the server calendar for its gradual-recovery tick
        // (the vanilla restore patch no-ops until this runs).
        Domains.FisEcologyPatches.RegisterServer(sapi);

        // PAN's pan-yield stat rides vanilla's own DropModbyStat path; the stat name is
        // injected onto the parsed drop table once the world is running. The Surveyor's depth
        // store + sync channel register alongside it.
        Domains.PanPatches.RegisterServer(sapi);
        Domains.PanSurveyor.RegisterServer(sapi);

        // HUN's kill event + species ledger (Phase 3 map fuel), stat reconcile, and trap-owner
        // side map register once the ledger is live.
        Domains.HunPatches.RegisterServer(sapi);

        // The shared MEL/RAN combat kill listener (death hook + bleed last-attacker store).
        // RAN grants this build; the MEL branch goes live when MelDomain registers.
        Domains.MelRanKillPatches.RegisterServer(sapi);

        // RAN's rank levers: steadyAim + held-launcher reloadSpeed stamp (CO) or the vanilla
        // stat floor, reconciled on a slow tick like HUN's.
        Domains.RanPatches.RegisterServer(sapi);

        // MEL's blocking verb needs the server API for its grant; the kill verb rides the
        // shared listener already registered above.
        Domains.MelPatches.RegisterServer(sapi);
        // The parry-widen grace tracks parry closes per defender.
        Domains.MelParryPatches.RegisterServer(sapi);

        // The farm-to-table trio's server hooks (vanilla-floor verb grants, the shared trough
        // owner stamp FAR writes and ANI reads, the unattended cooking/birth completion sinks).
        // Registered after the ledger is live like every other domain.
        Domains.FarPatches.RegisterServer(sapi);
        Domains.FarBonusPatches.RegisterServer(sapi);
        // The per-crop yield table loads (or first-run generates, which needs the families
        // asset) once assets are certainly ready.
        sapi.Event.SaveGameLoaded += () => Domains.FarYieldTable.LoadServer(sapi);
        Domains.CooPatches.RegisterServer(sapi);
        Domains.CooBonusPatches.RegisterServer(sapi);
        Domains.AniPatches.RegisterServer(sapi);
        Domains.AniRiding.RegisterServer(sapi); // distance-paid riding (LGD-176)

        // POT's zero-Harmony clayforming listener + the persisted kiln-owner and vessel-mark
        // side maps (a pit kiln fires unattended; a placed crock cannot carry its own stamp).
        Domains.PotPatches.RegisterServer(sapi);
        Domains.PotBonusPatches.RegisterServer(sapi);

        // GLA is stateless server-side (window + provenance ride the stack; no side maps), but it
        // still needs the world handle for grant contextHashes.
        Domains.GlaPatches.RegisterServer(sapi);

        // BRE's persisted seal-owner map (a seal matures across days/restarts; the frozen rank
        // drives the unattended spoilage/portion/mark effects).
        Domains.BrePatches.RegisterServer(sapi);

        // ALC's persisted owner side maps (cauldron cooks + reactions complete unattended; the herb
        // rack carries the alchemist for the perish-slow rung). The Brand read is stateless.
        Domains.AlcPatches.RegisterServer(sapi);
        Domains.EngOverheatPatches.RegisterServer(sapi);
        // The gross-torque sync: the capture patches run server-side only (updateNetwork is a
        // server tick), and the panel that reads them renders client-side, so the sums need a wire.
        Domains.EngGrossTorque.RegisterServer(sapi);
        // Milestone state (pending machines, per-builder counts, paid positions) rides the world
        // save; the payment scan and the m-clamp register here too.
        Domains.EngMilestones.RegisterServer(sapi);
        Domains.AlcBrandPatches.RegisterServer(sapi);
        Domains.AlcEmphasis.RegisterServer(sapi);

        // TAI's grant patches are stateless (spin/weave/knit grant at the act); the mark read is
        // stateless too. Only the emphasis channel + the spindle-thrift world lookup need the API.
        Domains.TaiPatches.RegisterServer(sapi);
        Domains.TaiEmphasis.RegisterServer(sapi);

        // Grandmaster by declaration: the only route to the rank, since practice ceilings at
        // Master IV in every affinity band. Server-authoritative because it spends one of the
        // configured lifetime slots and cannot be undone.
        Engine.GmAscension.RegisterServer(sapi);

        // TEM's per-player stat reconcile (gear cost + stability resistance) + the Storm-Sense forecast
        // run on a 2s tick; it resolves SystemTemporalStability for the storm schedule read.
        Domains.TemPatches.RegisterServer(sapi);

        // ARC's mana re-root reconcile (freeze RBM XP; playermaxmana_rm -> ARC-rank floor) + meditation
        // trickle run on a 2s tick, gated on rustboundmagic being present (else the domain is dormant).
        Domains.ArcPatches.RegisterServer(sapi);

        // The Collier's Mark keeps a small persisted pos->collier map (the charcoal pile is a
        // BE-less block, so it has nowhere to carry provenance itself). Needs the server API for
        // its save file, so it registers here rather than in Start.
        Domains.WooColliersMark.RegisterServer(sapi);

        // The shared IM stamina hook (one patch on VigorHook.TryConsume) scales per tool via
        // this map: Pickaxe→MIN, Axe→WOO. Registered here so both domains' knobs are live.
        Domains.MinConditionalPatches.ToolFactor[EnumTool.Pickaxe] = p =>
            Domains.MinDomain.RankLinear(Domains.MinDomain.LevelOf(p),
                Domains.MinDomain.Knob(Domains.MinDomain.StaminaUntrained, 1.3),
                Domains.MinDomain.Knob(Domains.MinDomain.StaminaGm, 0.7));
        Domains.MinConditionalPatches.ToolFactor[EnumTool.Axe] = p =>
            Domains.WooDomain.RankLinear(Domains.WooDomain.LevelOf(p),
                Domains.WooDomain.Knob(Domains.WooDomain.StaminaUntrained, 1.15),
                Domains.WooDomain.Knob(Domains.WooDomain.StaminaGm, 0.85));

        // TEM's tether reach: hands Conjunction a level->radius provider by reflection
        // when that mod is present (soft posture, neither assembly references the other).
        // Self-contained warn-and-skip inside; after `Server` exists because the provider
        // reads levels through it.
        Domains.TemTetherBridge.Wire(sapi);

        // The m audit (LGD-292). Read-only, both halves: it reports and changes nothing.
        // Drift runs HERE, synchronously, so "live m" means what the operator's file holds: the
        // ENG and FIS clamps mutate m in memory from a 5000 ms callback, and a callback cannot
        // run before startup returns. Reachability is deferred past those same clamps inside
        // MConfigAudit, so a clamped domain is judged on its effective m.
        if (Ledger != null)
        {
            Config.MConfigAudit.AuditDrift(sapi, Template, Ledger.DomainConfigs);
            Config.MConfigAudit.RegisterReachabilityPass(sapi, Template, Ledger.DomainConfigs);
        }

        TcmLog.Cat(sapi, TcmLog.Config,
            $"engine config: consolidationHour={GlobalConfig.ConsolidationHour}, " +
            $"gmDomainCap={GlobalConfig.GmDomainCap}, lambdaDeath={GlobalConfig.LambdaDeath}, " +
            $"sigma={GlobalConfig.Sigma}; {Template.Count} domains registered");
    }

    public override void StartClientSide(ICoreClientAPI capi)
    {
        // Client receives synced STATE only (rank, pending %); engine constants
        // stay server-side by design (build-track-1 T1.0 hidden-values rule).
        // Reset client-synced flags to their SAFE default first, so a value carried over
        // from a previous server can't linger into this one before its join packet lands.
        AlloyLedgerGated = true;
        // Same reasoning for the singleplayer gate override: joining a REMOTE server never
        // restores one (only a local world's savegame does), so clearing here guarantees a
        // client that disabled the gate in singleplayer predicts the gate normally on The Quire.
        // In singleplayer the server side re-restores it from the savegame after this runs.
        if (!capi.IsSinglePlayer) Domains.MetMaterialGate.SinglePlayerOverride = null;
        Client = new LevelingClient(capi);

        // The Surveyor's depth bands arrive on their own channel (the PT tooltip reads them).
        Domains.PanSurveyor.RegisterClient(capi);

        // Gross source torque for the ENG machine reading: server-captured, so the panel reads
        // it off this channel rather than off state that does not exist on a client.
        Domains.EngGrossTorque.RegisterClient(capi);

        // ALC emphasis: the Callings book's Potent/Lasting toggle sends on this channel.
        Domains.AlcEmphasis.RegisterClient(capi);
        // TAI emphasis: the Callings book's Warm/Lasting/Cool toggle sends on this channel.
        Domains.TaiEmphasis.RegisterClient(capi);
        // The Great Work declaration: the Callings page asks, the server decides.
        Engine.GmAscension.RegisterClient(capi);

        // Hunter's Map envelope sync — dormant with the shelved layer (see Start).
        // Domains.HunPatches.RegisterClient(capi);

        // RAN steadyAim rides the client under CO (CO registers/reads it client-side, and
        // its Register wipes server-synced values — the 0.3.113 lesson).
        Domains.RanPatches.RegisterClient(capi);

        // The Marksman's Eye lead marker (P4, amended ruling 2026-07-20): client-only,
        // meaningless without CO's aiming system, so gated on it.
        if (capi.ModLoader.IsModEnabled("combatoverhaulfork"))
            new Domains.RanMarksmansEye(capi);

        // The Duelist's Eye (MEL P4): condition read + vital-point overlay, reads CO's client
        // collider/zone data, so gated on CO.
        if (capi.ModLoader.IsModEnabled("combatoverhaulfork"))
            new Domains.MelDuelistsEye(capi);

        // Client cosmetic settings (ConfigLib GUI -> almanactcm-client.json); load before the
        // tracker + vignette so they pick up the tuned values.
        Domains.TcmClientSettings.Register(capi);

        // Practice toasts: the "+0.4 Mining" drift-and-fade over the hotbar. Fed by
        // PracticeGainPacket via LevelingClient; every feel value rides TcmClientSettings.
        Toasts = new Gui.PracticeToastRenderer(capi, Template);
        Client.PracticeGain += Toasts.OnPracticeGain;

        // Discovery banners: rank-ups + named knowledge earns, center-screen with a
        // readable plate (own renderer; vanilla's TriggerIngameDiscovery has no backing).
        Banners = new Gui.DiscoveryBannerRenderer(capi);
        Client.Banner += Banners.Show;

        // The Tracker's Eye HUD (sneak + look read of live game). Client-only, reads networked
        // entity state and the local HUN rank; no server round-trip.
        new Domains.HunTrackerEye(capi);
        // The focus vignette: edges darken as concentration builds, landing full with the read.
        new Domains.HunFocusVignette(capi);

        // The rung copy + live-figure pipeline behind the Callings climb pages (ruled
        // 2026-08-22): prose from almanac/rungs.json, figures from FiguresPacket. The
        // dev command prints a domain's fully resolved copy, so token coverage is
        // verifiable in-game before the climb pages render it (measure, don't theorize).
        Rungs = new Gui.RungLibrary();

        // The Callings page lives in Illuminated's book (hard dependency, so the
        // assembly is always present; the tab API is 0.0.2+, enforced above).
        var illuminated = capi.ModLoader.GetModSystem<AlmanacIlluminated.AlmanacIlluminatedModSystem>();
        illuminated?.RegisterBookTab(new Gui.CallingsTab(Client, Rungs));
        // The Crops tab is Illuminated's own, and stays a plain catalogue without us. This
        // hands it the FAR familiarity behind it, so it can show what THIS reader has grown.
        illuminated?.RegisterCropFamiliarity(new Gui.FarCropFamiliarity(capi));
        capi.ChatCommands.Create("tcmrungs")
            .WithDescription("Print a calling's resolved rung copy (dev check of the figure pipeline). Usage: .tcmrungs WOO")
            .WithArgs(capi.ChatCommands.Parsers.OptionalWord("code"))
            .HandleWith(args =>
            {
                string code = ((args[0] as string) ?? "WOO").ToUpperInvariant();
                var rungs = Rungs.RungsFor(capi, code);
                if (rungs == null) return TextCommandResult.Error($"No rung copy authored for '{code}'.");
                System.Collections.Generic.Dictionary<string, string>? synced = null;
                Client?.Figures.TryGetValue(code, out synced);
                var figures = Domains.DomainFigures.Merged(code, synced);
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"— {code} · {figures.Count} figures ({(synced == null ? "server sync MISSING" : $"{synced.Count} synced")} + client) —");
                foreach (var rung in rungs)
                {
                    sb.AppendLine($"[{rung.rank}]");
                    foreach (var b in rung.bullets ?? new())
                    {
                        sb.AppendLine("  — " + Gui.RungLibrary.Resolve(capi, code, b.text ?? "", figures)
                            + (b.with != null ? $"  (with {b.with})" : ""));
                    }
                    foreach (var g in rung.grants ?? new())
                    {
                        sb.AppendLine($"  [{g.name}] " + Gui.RungLibrary.Resolve(capi, code, g.text ?? "", figures));
                    }
                }
                string outText = sb.ToString();
                capi.Logger.Notification("[almanactcm] .tcmrungs {0}:\n{1}", code, outText);
                return TextCommandResult.Success(outText);
            });

        // Guide reveal provider (Illuminated 0.0.16+): sections gated revealedBy
        // "almanactcm:..." render once the matching Knowledge key is earned. Keys are
        // stored in Knowledge under their FULL "almanactcm:..." form so guide JSON and
        // store match one-to-one. Milestone detectors write the keys server-side.
        var client = Client;
        illuminated?.RegisterRevealProvider("almanactcm",
            key => client.Knowledge.TryGetValue(key, out int v) && v > 0);

        // Quest-step toasts: a knowledge key that closes a `doneWhen` checklist line in a
        // guide gets its line ticked on screen. Wired here rather than beside the banners
        // above because it needs Illuminated's handle. Suppression rule lives in
        // LevelingClient: only keys WITHOUT a banner of their own reach this.
        QuestToasts = new Gui.QuestStepToastRenderer(capi, illuminated);
        Client.QuestKnowledge += QuestToasts.OnKnowledgeEarned;

        // Axis 4 Apprentice unlock: the Alloy Ledger modal. It opens on an empty-handed
        // right-click of a placed crucible (see MetSignaturePatches / the crucible interact
        // hook), gated to Apprentice+ MET on open. Held here so the interact patch can toggle it.
        AlloyLedger = new Gui.GuiDialogAlloyLedger(capi);
    }

    /// <summary>The client Alloy Ledger dialog (Axis 4 Apprentice unlock), opened from the
    /// placed-crucible interact hook. Null on the server.</summary>
    public Gui.GuiDialogAlloyLedger? AlloyLedger { get; private set; }

    /// <summary>Client-only practice toast renderer (null server-side).</summary>
    public Gui.PracticeToastRenderer? Toasts { get; private set; }

    /// <summary>Client-side rung copy + token resolution for the Callings climb pages.</summary>
    public Gui.RungLibrary Rungs { get; private set; } = null!;

    /// <summary>The discovery-banner renderer (rank-ups, named knowledge earns). Null on the server.</summary>
    public Gui.DiscoveryBannerRenderer? Banners { get; private set; }

    /// <summary>The quest-step toast renderer (checklist lines ticked by an earned key).
    /// Null on the server.</summary>
    public Gui.QuestStepToastRenderer? QuestToasts { get; private set; }

    /// <summary>Client mirror of the server's <see cref="Config.TcmGlobalConfig.AlloyLedgerGated"/>,
    /// synced on join. Defaults to the ruled gated state until the server says otherwise.</summary>
    public bool AlloyLedgerGated { get; set; } = true;

    /// <summary>Client mirrors of the Grower's Eye settings (FAR, ruled 2026-08-22), synced on
    /// join in the same ClientConfigPacket: the readout ladder is evaluated client-side from
    /// the synced familiarity counters, so the thresholds must match the server's knobs.</summary>
    public bool GrowerEyeFar { get; set; } = true;
    public int FamAcquainted { get; set; } = 2;
    public int FamVersed { get; set; } = 8;
    public int FamFamilyVersed { get; set; } = 16;
    public double FamSpread { get; set; } = 0.5;
    public int FamKinCeiling { get; set; } = 7;

    /// <summary>Client mirror of the lifetime Great Work cap, synced at join so the Callings page
    /// can name the real price of a declaration. Display only.</summary>
    public int GmDomainCap { get; set; } = 2;

    private void RegisterDomains(ICoreAPI api)
    {
        // The full roster registers on BOTH sides in DomainRoster order so packet
        // ids line up. Only wired domains grant practice (MET so far); the rest
        // exist as rank state — visible on the Callings page, ready for hooks.
        foreach (Domains.DomainRoster.Entry entry in Domains.DomainRoster.All)
        {
            Domain domain = new(entry.Code, entry.DisplayName);
            if (!entry.IsEnabled(api))
            {
                domain.Enabled = false;
            }
            Template.AddDomain(domain);
        }
    }

    private void LoadGlobalConfig(ICoreServerAPI sapi)
    {
        try
        {
            GlobalConfig = sapi.LoadModConfig<TcmGlobalConfig>("almanactcm/global.json") ?? new TcmGlobalConfig();
        }
        catch (System.Exception e)
        {
            TcmLog.Error(sapi, $"global.json unreadable ({e.Message}) — using defaults, NOT overwriting the broken file");
            GlobalConfig = new TcmGlobalConfig();
            TcmLog.Verbose = GlobalConfig.VerboseDebugLogging;
            return;
        }

        // Rebuild the generated _readme/_help block before the write-back. global.json is
        // rewritten on every successful load anyway, so there is nothing to gate on here.
        Config.KnobDocs.Stamp(GlobalConfig);
        sapi.StoreModConfig(GlobalConfig, "almanactcm/global.json");
        TcmLog.Verbose = GlobalConfig.VerboseDebugLogging;
    }

    public override void Dispose()
    {
        harmony?.UnpatchAll("almanactcm");
        harmony = null;
        // Global teardown, same scope as the UnpatchAll above: the anvil-lag index holds
        // GridRecipe references from this world, and a second world loaded in the same
        // singleplayer process can carry an identical recipe count, so the staleness check
        // alone would not catch it.
        Domains.MetSmithingPlusAnvilLag.ClearCaches();
        // Same hazard, same scope: MetPatches' maker's-mark gate caches a set of collectible ids
        // built from THIS world's grid recipes, and a second world reassigns those ids.
        Domains.MetPatches.ClearCaches();
        // And the say-nay repeat counters (FOR gathering, MIN knapping, MET assembly), which
        // carry in-game day numbers that mean nothing in the next world's calendar.
        Engine.RepeatDecay.ClearCaches();
        Toasts?.Dispose();
        Toasts = null;
        // The two parchment surfaces unregister their own Ortho renderers; without this they
        // outlived the mod (pre-existing for Banners, caught while adding QuestToasts).
        Banners?.Dispose();
        Banners = null;
        QuestToasts?.Dispose();
        QuestToasts = null;
        // Singleplayer disposes the two instances independently, so clear only the static
        // that points at this one (a blind null would drop the surviving side's handle).
        if (ReferenceEquals(ServerInstance, this))
        {
            // The tether provider captured this world's server API; left standing it
            // would answer the NEXT world's radius questions from a dead server.
            Domains.BreTurnSystem.ClearServerState();
            Domains.TemTetherBridge.Unwire();
            ServerInstance = null;
        }
        if (ReferenceEquals(ClientInstance, this))
        {
            Domains.BreTurnSystem.ClearClientState();
            ClientInstance = null;
        }
        base.Dispose();
    }

    private void EnforceSiblingVersions(ICoreAPI api)
    {
        Mod? illuminated = api.ModLoader.GetMod("almanacilluminated");
        if (illuminated == null)
        {
            // modinfo dependency already blocks loading without it; this guard only
            // reports a version shortfall, which modinfo's bare "" cannot express.
            return;
        }

        // Almanac dev-dep convention: X.Y.Z-dev SATISFIES an X.Y.Z requirement, so
        // compare the release part only (GameVersion treats -dev as lower).
        string releasePart = illuminated.Info.Version.Split('-')[0];
        if (GameVersion.IsLowerVersionThan(releasePart, MinIlluminatedVersion))
        {
            TcmLog.Error(api,
                $"almanacilluminated {illuminated.Info.Version} is below the required {MinIlluminatedVersion}; " +
                "update The Almanac: Illuminated");
        }
    }
}
