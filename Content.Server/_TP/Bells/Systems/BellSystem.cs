// SPDX-FileCopyrightText: Cookie Cakes
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using System.Linq;
using Content.Server._TP.Bells.Components;
using Content.Server._TP.Falling;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Server.Shuttles.Systems;
using Content.Shared._NF.Shuttles;
using Content.Shared._TP.Bells.Components;
using Content.Shared._TP.Bells.Misc;
using Content.Shared.Shuttles.Components;
using Content.Shared.Station.Components;
using Robust.Server.GameObjects;
using Robust.Shared.EntitySerialization.Systems;

namespace Content.Server._TP.Bells.Systems;

public sealed partial class BellSystem : EntitySystem
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private DockingSystem _docking = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    // Erida start
    public void LinkStation(EntityUid station, EntityUid destination)
    {
        if (!TryComp<StationDataComponent>(station, out var data))
            return;

        foreach (var upper in data.Grids)
        {
            if (!HasComp<TriesteComponent>(Transform(upper).MapUid) || FindBell(upper) != null)
                continue;

            var ports = AllEntityQuery<BellPortComponent>();
            while (ports.MoveNext(out var port, out var comp))
            {
                var xform = Transform(port);
                if (!comp.StormShelter || xform.MapUid != destination || xform.GridUid is not { } lower ||
                    xform.MapUid == Transform(upper).MapUid || FindBell(lower) != null ||
                    !ProtoMan.TryIndex(comp.BellType, out var type) || !HasPort(upper, comp))
                    continue;

                var staging = _map.CreateMap(out var id);
                if (!_loader.TryLoadGrid(id, type.ShuttlePath, out var grid) ||
                    !HasComp<ShuttleComponent>(grid.Value.Owner) || !HasComp<FTLDriveComponent>(grid.Value.Owner))
                {
                    QueueDel(staging);
                    Log.Error($"Failed to load bell {type.ID}");
                    return;
                }

                var bell = EnsureComp<BellComponent>(grid.Value.Owner);
                bell.BellType = comp.BellType;
                bell.Upper = upper;
                bell.Lower = lower;
                bell.StagingMap = staging;
                return;
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnArrival(Entity<BellComponent> ent, ref FTLCompletedEvent args)
    {
        if (ent.Comp.StagingMap is not { } staging || args.MapUid == staging)
            return;

        ent.Comp.StagingMap = null;
        if (!TerminatingOrDeleted(staging))
            QueueDel(staging);
    }

    private bool HasPort(EntityUid grid, BellPortComponent destination)
    {
        var ports = AllEntityQuery<BellPortComponent>();
        while (ports.MoveNext(out var uid, out var port))
        {
            if (!port.StormShelter && port.BellType == destination.BellType && Transform(uid).GridUid == grid)
                return true;
        }

        return false;
    }

    private Entity<BellComponent>? FindBell(EntityUid grid)
    {
        var query = AllEntityQuery<BellComponent>();
        while (query.MoveNext(out var uid, out var bell))
        {
            if (grid == uid || grid == bell.Upper || grid == bell.Lower)
                return (uid, bell);
        }

        return null;
    }

    private bool IsPort(EntityUid door, BellPortComponent port, BellComponent bell)
    {
        var xform = Transform(door);
        return port.BellType == bell.BellType && xform.Anchored &&
               xform.GridUid == (port.StormShelter ? bell.Lower : bell.Upper) &&
               HasComp<DockingComponent>(door) && !TerminatingOrDeleted(door);
    }

    [SubscribeLocalEvent]
    private void OnTravel(Entity<BellConsoleComponent> ent, ref BellConsoleTravelMessage args)
    {
        if (_ui.IsUiOpen(ent.Owner, BellConsoleUiKey.Key, args.Actor))
            TryTravel(ent.Owner, GetEntity(args.Destination));
    }

    public bool TryTravel(EntityUid console, EntityUid door)
    {
        if (!TryComp<BellConsoleComponent>(console, out var terminal) || !Transform(console).Anchored ||
            Transform(console).GridUid is not { } grid || FindBell(grid) is not { } bell ||
            bell.Comp.Locked || bell.Comp.StormLocked || bell.Comp.BellType != terminal.BellType)
            return false;

        return StartTravel(bell, door);
    }

    public void SetStormLock(EntityUid map, bool locked)
    {
        var query = EntityQueryEnumerator<BellComponent>();
        while (query.MoveNext(out var uid, out var bell))
        {
            if (!TryComp(bell.Upper, out TransformComponent? upper) || upper.MapUid != map)
                continue;

            bell.StormLocked = locked;
            bell.RecallDelay = 0f;
            RefreshConsoles(uid);
        }
    }

    private void Recall(Entity<BellComponent> bell)
    {
        var ports = EntityQueryEnumerator<BellPortComponent>();
        while (ports.MoveNext(out var door, out var port))
        {
            if (port.StormShelter && IsPort(door, port, bell.Comp) && StartTravel(bell, door))
                return;
        }
    }

    private bool StartTravel(Entity<BellComponent> bell, EntityUid door)
    {
        if (HasComp<FTLComponent>(bell.Owner) ||
            !TryComp<BellPortComponent>(door, out var port) || !IsPort(door, port, bell.Comp) ||
            !TryComp<ShuttleComponent>(bell.Owner, out var shuttle) ||
            !ProtoMan.TryIndex(port.BellType, out var type))
            return false;

        var target = Transform(door).GridUid!.Value;
        if (Transform(bell.Owner).MapUid == Transform(target).MapUid && IsDocked(bell.Owner, target))
            return false;

        var config = _docking.GetDockingConfig(bell.Owner, target, type.PriorityTag);
        if (config == null || !config.Docks.Any(pair =>
                TryComp<BellPortComponent>(pair.DockBUid, out var dock) && IsPort(pair.DockBUid, dock, bell.Comp)))
            return false;

        _shuttle.FTLToDock(bell.Owner, shuttle, target, type.StartupTime, type.HyperspaceTime, type.PriorityTag);
        return HasComp<FTLComponent>(bell.Owner);
    }

    private bool IsDocked(EntityUid bell, EntityUid grid)
    {
        var query = EntityQueryEnumerator<BellPortComponent, DockingComponent>();
        while (query.MoveNext(out var uid, out _, out var dock))
        {
            if (Transform(uid).GridUid == grid && dock.DockedWith is { } other && Transform(other).GridUid == bell)
                return true;
        }

        return false;
    }

    [SubscribeLocalEvent]
    private void OnOpened(Entity<BellConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateConsole(ent.Owner);
    }

    public override void Update(float frameTime)
    {
        var bells = EntityQueryEnumerator<BellComponent>();
        while (bells.MoveNext(out var uid, out var bell))
        {
            if (bell.StormLocked && !HasComp<FTLComponent>(uid))
            {
                bell.RecallDelay -= frameTime;
                if (bell.RecallDelay <= 0f)
                {
                    bell.RecallDelay = 2f;
                    if (!IsDocked(uid, bell.Lower))
                        Recall((uid, bell));
                }
            }

            var phase = CompOrNull<FTLComponent>(uid)?.State;
            if (phase == bell.LastState)
                continue;

            bell.LastState = phase;
            RefreshConsoles(uid);
        }
    }

    private void RefreshConsoles(EntityUid bell)
    {
        var consoles = EntityQueryEnumerator<BellConsoleComponent>();
        while (consoles.MoveNext(out var console, out _))
        {
            if (_ui.IsUiOpen(console, BellConsoleUiKey.Key) &&
                Transform(console).GridUid is { } grid && FindBell(grid)?.Owner == bell)
                UpdateConsole(console);
        }
    }

    private void UpdateConsole(EntityUid console)
    {
        if (Transform(console).GridUid is not { } grid || FindBell(grid) is not { } bell)
        {
            _ui.SetUiState(console, BellConsoleUiKey.Key,
                new BellConsoleBoundUserInterfaceState([], true, null, null, null, null));
            return;
        }

        var destinations = new List<BellDestinationInfo>();
        var location = string.Empty;
        var ports = EntityQueryEnumerator<BellPortComponent, DockingComponent>();
        HashSet<EntityUid> seen = [];
        while (ports.MoveNext(out var door, out var port, out var dock))
        {
            if (!IsPort(door, port, bell.Comp))
                continue;

            var name = Loc.GetString(port.PortName);
            if (dock.DockedWith is { } other && Transform(other).GridUid == bell.Owner)
                location = name;
            if (seen.Add(Transform(door).GridUid!.Value))
                destinations.Add(new BellDestinationInfo(GetNetEntity(door), name));
        }

        var ftl = CompOrNull<FTLComponent>(bell.Owner);
        _ui.SetUiState(console, BellConsoleUiKey.Key, new BellConsoleBoundUserInterfaceState(destinations,
            bell.Comp.Locked || bell.Comp.StormLocked, ftl?.State, location, ftl?.StateTime.Start, ftl?.StateTime.End));
    }
    // Erida end
}
