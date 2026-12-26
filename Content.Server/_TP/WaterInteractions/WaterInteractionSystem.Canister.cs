// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Access.Systems;
using Content.Shared.Atmos;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Verbs;

namespace Content.Server._TP.WaterInteractions;

// Erida start
[RegisterComponent]
public sealed partial class TriesteWaterCanisterComponent : Component;

public sealed partial class WaterInteractionSystem
{
    [Dependency] private AccessReaderSystem _canisterAccess = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    private const int CanisterCapacity = 1500;
    private const float FullCanisterMoles = 2769.36f;

    [SubscribeLocalEvent]
    private void OnCanisterVerbs(Entity<TriesteWaterCanisterComponent> ent, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract ||
            !HasComp<TriesteWaterComponent>(Transform(ent).GridUid) ||
            _solutions.GetTotalPrototypeQuantity(ent.Owner, "Water") <= 0)
            return;

        var user = args.User;
        if (!_canisterAccess.IsAllowed(user, ent.Owner))
            return;

        args.Verbs.Add(new ActivationVerb
        {
            Text = Loc.GetString("tp-water-canister-release"),
            Act = () => ReleaseWater(ent, user),
        });
    }

    private void ReleaseWater(Entity<TriesteWaterCanisterComponent> ent, EntityUid user)
    {
        var xform = Transform(ent);
        if (xform.ParentUid != xform.GridUid ||
            !_canisterAccess.IsAllowed(user, ent.Owner) ||
            !TryComp<TriesteWaterComponent>(xform.GridUid, out var water) ||
            !_solutions.TryGetSolution(ent.Owner, "tank", out var tank))
            return;

        var tile = _transform.GetGridOrMapTilePosition(ent, xform);
        if (water.AtmosphericMode)
        {
            if (_atmos.GetTileMixture((ent.Owner, xform), excite: true) is not { Immutable: false } air)
                return;

            var moles = _solutions.RemoveReagent(tank.Value, "Water", CanisterCapacity).Float();
            if (moles > 0)
                air.AdjustMoles(Gas.Water, moles / CanisterCapacity * FullCanisterMoles);
            return;
        }

        if (water.ImmutableTiles.Contains(tile))
            return;

        var amount = _solutions.RemoveReagent(tank.Value, "Water", CanisterCapacity).Float();
        if (amount > 0)
            water.SetMoles(tile, water.MolesAt(tile) + amount / CanisterCapacity * FullCanisterMoles);
    }
}
// Erida end
