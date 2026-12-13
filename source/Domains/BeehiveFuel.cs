using System.Runtime.CompilerServices;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace AlmanacTcm.Domains;

// VS 1.22.7 heats beehive ware from nine fuel piles. Record the hand that
// actually lit a pile, so an unattended firing can pay the igniter at conversion.
internal static class BeehiveFuel
{
    internal sealed record Igniter(string Uid, string Name, double Time);
    private static readonly ConditionalWeakTable<BlockEntity, Igniter> owners = new();
    private const string Key = "almanactcm:kilnFuel";

    internal static void Patch(ICoreAPI api, Harmony harmony)
    {
        foreach (var block in new[] { typeof(BlockCoalPile), typeof(BlockGroundStorage) })
            Hook(block, "OnTryIgniteBlockOver", nameof(BeforeIgnite), nameof(AfterIgnite));
        foreach (var pile in new[] { typeof(BlockEntityCoalPile), typeof(BlockEntityGroundStorage) })
        {
            Hook(pile, "TryIgnite", nameof(ResetColdFuel), null);
            Hook(pile, "ToTreeAttributes", null, nameof(Write));
            Hook(pile, "FromTreeAttributes", null, nameof(Read));
        }

        void Hook(System.Type type, string method, string? prefix, string? postfix)
        {
            var target = AccessTools.DeclaredMethod(type, method);
            if (target == null) { TcmLog.Warn(api, $"POT fuel hook missing: {type.Name}.{method}"); return; }
            harmony.Patch(target, prefix == null ? null : new HarmonyMethod(typeof(BeehiveFuel), prefix),
                postfix == null ? null : new HarmonyMethod(typeof(BeehiveFuel), postfix));
        }
    }

    private static bool Burning(BlockEntity? pile) => pile is BlockEntityCoalPile { IsBurning: true }
        || pile is BlockEntityGroundStorage { IsBurning: true };

    private static void BeforeIgnite(EntityAgent byEntity, BlockPos pos, out BlockEntity? __state)
    {
        __state = byEntity is EntityPlayer && byEntity.World.Side == EnumAppSide.Server
            ? byEntity.World.BlockAccessor.GetBlockEntity(pos) : null;
        if (Burning(__state)) __state = null;
    }

    private static void ResetColdFuel(BlockEntity __instance)
    {
        if (!Burning(__instance)) owners.Remove(__instance);
    }

    private static void AfterIgnite(EntityAgent byEntity, BlockEntity? __state)
    {
        if (__state == null || !Burning(__state) || byEntity is not EntityPlayer { Player: {} p }) return;
        owners.AddOrUpdate(__state, new Igniter(p.PlayerUID, p.PlayerName, byEntity.World.Calendar.TotalHours));
        __state.MarkDirty();
    }

    private static void Write(BlockEntity __instance, ITreeAttribute tree)
    {
        if (Burning(__instance) && owners.TryGetValue(__instance, out var owner))
        {
            var tag = new TreeAttribute();
            tag.SetString("uid", owner.Uid);
            tag.SetString("name", owner.Name);
            tag.SetDouble("time", owner.Time);
            tree[Key] = tag;
        }
        else tree.RemoveAttribute(Key);
    }

    private static void Read(BlockEntity __instance, ITreeAttribute tree)
    {
        owners.Remove(__instance);
        var tag = tree.GetTreeAttribute(Key);
        if (tag?.GetString("uid") is string uid)
            owners.Add(__instance, new Igniter(uid, tag.GetString("name", uid), tag.GetDouble("time")));
    }

    internal static Igniter? ForBurn(BlockEntityBeeHiveKiln kiln)
    {
        if (kiln.Orientation == null) return null;
        var center = kiln.Pos.AddCopy(kiln.Orientation.Normali * 2).Down(2);
        Igniter? latest = null;
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                var pile = kiln.Api.World.BlockAccessor.GetBlockEntity(center.AddCopy(x, 0, z));
                if (pile != null && Burning(pile) && owners.TryGetValue(pile, out var owner)
                    && (latest == null || owner.Time > latest.Time)) latest = owner;
            }
        return latest;
    }
}
