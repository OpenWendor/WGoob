// SPDX-FileCopyrightText: Cookie Cakes, Pixeltheaertist
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Shared._TP.WaterInteractions;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Fluids.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Silicons.Borgs.Components;

namespace Content.Server._TP.WaterInteractions;

public sealed partial class WaterInteractionSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private FlammableSystem _fire = default!;

    // Erida start
    public override void Update(float frameTime)
    {
        var grids = EntityQueryEnumerator<TriesteWaterComponent>();
        while (grids.MoveNext(out var grid, out var water))
        {
            UpdateFlow(grid, water, frameTime);
            water.Elapsed += frameTime;
            if (water.Elapsed < 1f)
                continue;

            water.Elapsed %= 1f;
            ProcessGrid(grid, water);
        }

        var submerged = EntityQueryEnumerator<UnderwaterComponent, TransformComponent>();
        while (submerged.MoveNext(out var uid, out _, out var xform))
        {
            if (!TryComp<TriesteWaterComponent>(xform.GridUid, out var water) ||
                xform.ParentUid != xform.GridUid || GetMoles(uid, water) <= 2f)
            {
                RemCompDeferred<UnderwaterComponent>(uid);
            }
        }
    }

    private float GetMoles(EntityUid uid, TriesteWaterComponent water)
    {
        var xform = Transform(uid);
        var tile = _transform.GetGridOrMapTilePosition(uid, xform);
        if (water.AtmosphericMode)
            return _atmos.GetTileMixture((uid, xform))?.GetMoles(Gas.Water) ?? 0f;

        return water.MolesAt(tile);
    }

    private void ProcessGrid(EntityUid grid, TriesteWaterComponent water)
    {
        List<EntityUid> targets = [];
        var children = Transform(grid).ChildEnumerator;
        while (children.MoveNext(out var uid))
        {
            if (HasComp<MobStateComponent>(uid) || HasComp<InGasComponent>(uid) ||
                HasComp<OnFireComponent>(uid) || HasComp<PuddleComponent>(uid))
                targets.Add(uid);
        }

        foreach (var uid in targets)
        {
            if (TerminatingOrDeleted(uid) || Transform(uid).ParentUid != grid)
                continue;

            var moles = GetMoles(uid, water);
            if (moles <= 2f)
                continue;

            if (HasComp<PuddleComponent>(uid))
            {
                QueueDel(uid);
                continue;
            }

            if (HasComp<OnFireComponent>(uid))
                _fire.Extinguish(uid);

            var mob = HasComp<MobStateComponent>(uid);
            if (!mob && !HasComp<InGasComponent>(uid))
                continue;

            var borg = HasComp<BorgChassisComponent>(uid);
            TryComp<InGasComponent>(uid, out var gas);
            _inventory.TryGetSlotEntity(uid, "head", out var helmet);
            _inventory.TryGetSlotEntity(uid, "outerClothing", out var suit);
            if (mob)
            {
                var state = EnsureComp<UnderwaterComponent>(uid);
                state.Seconds = Math.Min(state.Seconds + 1, 4);
                var blur = !borg && !HasComp<AirtightHelmetComponent>(helmet) &&
                           !HasComp<PressureProtectionComponent>(helmet) && !HasComp<WaterBlockerComponent>(helmet) &&
                           !Blocked(uid, "eyes") && !Blocked(uid, "mask");
                var rumble = state.Seconds >= 4;
                if (state.Blur != blur || state.Rumble != rumble)
                {
                    state.Blur = blur;
                    state.Rumble = rumble;
                    Dirty(uid, state);
                }
            }

            if (HasComp<AbyssalProtectedComponent>(uid) || HasComp<AbyssalSuitComponent>(suit) ||
                HasComp<AbyssalSuitComponent>(helmet))
                continue;

            if (moles > (gas?.CrushDepth ?? 1000f))
                _damage.TryChangeDamage(uid, new DamageSpecifier { DamageDict = { ["Blunt"] = 35f } }, origin: uid);
            if (gas != null)
            {
                if (!gas.DamagedByGas || moles < gas.GasThreshold || !TryComp<DamageableComponent>(uid, out var health))
                    continue;

                var total = 0f;
                foreach (var type in gas.Damage.DamageDict.Keys)
                {
                    if (health.Damage.DamageDict.TryGetValue(type, out var amount))
                        total += amount.Float();
                }

                if (total < gas.MaxDamage)
                    _damage.TryChangeDamage(uid, gas.Damage, true);
            }
            else if (borg && moles >= 50 && TryComp<BorgSwitchableTypeComponent>(uid, out var chassis) &&
                     chassis.SelectedBorgType?.Id is not ("mining" or "engineering"))
                _damage.TryChangeDamage(uid, new DamageSpecifier { DamageDict = { ["Shock"] = 5f } }, true);
        }
    }

    private bool Blocked(EntityUid uid, string slot)
    {
        return _inventory.TryGetSlotEntity(uid, slot, out var item) && HasComp<WaterBlockerComponent>(item);
    }
    // Erida end
}
