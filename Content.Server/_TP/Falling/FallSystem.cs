// SPDX-FileCopyrightText: Cookie Cakes, Lizard, mrbeaver2K
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Server.Pinpointer;
using Content.Server.Popups;
using Content.Server.Power.Components;
using Content.Server.Radio.EntitySystems;
using Content.Server._TP.Ladder;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Ghost;
using Content.Shared.Gravity;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Mech.Components;
using Content.Shared.Medical.SuitSensor;
using Content.Shared.Medical.SuitSensors;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using Content.Shared.Revenant.Components;
using Content.Shared.Salvage.Fulton;
using Content.Shared.Shuttles.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Station.Components;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._TP.Falling;

public sealed partial class FallSystem : EntitySystem
{
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private NavMapSystem _navMap = default!;

    // Erida start
    private sealed class FallCheckEvent(EntityUid uid) : EntityEventArgs
    {
        public readonly EntityUid Entity = uid;
    }

    public void LinkDestination(EntityUid station, EntityUid map)
    {
        if (!TryComp<StationDataComponent>(station, out var data))
            return;

        foreach (var grid in data.Grids)
        {
            var source = Transform(grid).MapUid;
            if (source == map || !TryComp<TriesteComponent>(source, out var trieste))
                continue;

            var markers = AllEntityQuery<FallingDestinationComponent>();
            while (markers.MoveNext(out var uid, out _))
            {
                if (Transform(uid).MapUid != map)
                    continue;

                trieste.Destination = uid;
                return;
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnParentChanged(ref EntParentChangedMessage args)
    {
        if (args.Transform.GridUid == null && HasComp<TriesteComponent>(args.Transform.ParentUid))
            QueueLocalEvent(new FallCheckEvent(args.Entity));
    }

    [SubscribeLocalEvent]
    private void OnFultonRemoved(Entity<FultonedComponent> ent, ref ComponentRemove args)
    {
        CheckAirspace(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnThrowEnded(Entity<ThrownItemComponent> ent, ref ComponentRemove args)
    {
        CheckAirspace(ent.Owner);
    }

    private void CheckAirspace(EntityUid uid)
    {
        if (!TerminatingOrDeleted(uid) && Transform(uid).GridUid == null &&
            HasComp<TriesteComponent>(Transform(uid).ParentUid))
            QueueLocalEvent(new FallCheckEvent(uid));
    }

    [SubscribeLocalEvent]
    private void OnFallCheck(FallCheckEvent args)
    {
        var uid = args.Entity;
        if (TerminatingOrDeleted(uid))
            return;

        var xform = Transform(uid);
        if (xform.GridUid != null || xform.MapUid != xform.ParentUid ||
            !TryComp<TriesteComponent>(xform.ParentUid, out var trieste) ||
            trieste.Destination is not { } marker || !HasComp<FallingDestinationComponent>(marker) ||
            TerminatingOrDeleted(marker) || !CanFall(uid))
            return;

        var destination = Transform(marker).MapUid;
        if (destination == null || destination == xform.MapUid ||
            !TryGetLadder(xform.ParentUid, "up", out var upper) ||
            !TryGetLadder(destination.Value, "down", out var lower))
            return;

        var origin = _transform.GetMapCoordinates(uid);
        var from = _transform.GetMapCoordinates(upper);
        var to = _transform.GetMapCoordinates(lower);
        var rotation = _transform.GetWorldRotation(Transform(lower).ParentUid) -
                       _transform.GetWorldRotation(Transform(upper).ParentUid);
        var landing = new MapCoordinates(to.Position + rotation.RotateVec(origin.Position - from.Position), to.MapId);
        _transform.SetMapCoordinates(uid, landing);

        var duration = TimeSpan.FromSeconds(5);
        _stun.TryKnockdown(uid, duration, refresh: true);
        var damage = new DamageSpecifier { DamageDict = { ["Blunt"] = 80f } };
        _damageable.TryChangeDamage(uid, damage, origin: uid);
        _stun.TryUpdateStunDuration(uid, duration);
        _popup.PopupEntity(Loc.GetString("fell-to-seafloor"), uid, PopupType.LargeCaution);
        NotifyMonitors(uid, origin);
    }

    private bool CanFall(EntityUid uid)
    {
        return (HasComp<MobStateComponent>(uid) || HasComp<ItemComponent>(uid) ||
                HasComp<GravityAffectedComponent>(uid) || HasComp<MechComponent>(uid)) &&
               !HasComp<MapGridComponent>(uid) && !HasComp<FultonedComponent>(uid) &&
               !HasComp<GhostComponent>(uid) && !HasComp<NoFTLComponent>(uid) &&
               !HasComp<CanMoveInAirComponent>(uid) && !HasComp<RevenantComponent>(uid) &&
               !HasComp<ThrownItemComponent>(uid) && !HasComp<StationAiHeldComponent>(uid);
    }

    private bool TryGetLadder(EntityUid map, string side, out EntityUid ladderUid)
    {
        var query = EntityQueryEnumerator<LadderComponent>();
        while (query.MoveNext(out var uid, out var ladder))
        {
            if (ladder.ThisSide != side || Transform(uid).MapUid != map || TerminatingOrDeleted(uid))
                continue;

            ladderUid = uid;
            return true;
        }

        ladderUid = default;
        return false;
    }

    private void NotifyMonitors(EntityUid uid, MapCoordinates origin)
    {
        if (!_inventory.TryGetSlotEntity(uid, "jumpsuit", out var suit) ||
            !TryComp<SuitSensorComponent>(suit, out var sensor) || sensor.Mode < SuitSensorMode.SensorVitals)
            return;

        var query = EntityQueryEnumerator<FallMonitorComponent, ApcPowerReceiverComponent, EncryptionKeyHolderComponent>();
        while (query.MoveNext(out var monitor, out _, out var power, out var keys))
        {
            if (!power.Powered || Transform(monitor).MapID != origin.MapId)
                continue;

            var location = _navMap.GetNearestBeaconString(origin, true);
            var message = Loc.GetString("fall-monitor-radio-alert", ("ent", uid), ("location", location));
            foreach (var channel in keys.Channels)
                _radio.SendRadioMessage(monitor, message, channel, monitor);
        }
    }
    // Erida end
}
