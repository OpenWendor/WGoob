// SPDX-FileCopyrightText: Cookie Cakes
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using System.Linq;
using System.Numerics;
using Content.Server._TP.Bells.Systems;
using Content.Server._TP.Falling;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Events;
using Content.Server.Station.Components;
using Content.Shared._TP.Maps.Components;
using Content.Shared.Maps;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map.Components;

namespace Content.Server._TP.Maps.Systems;

public sealed partial class MultiMapManagerSystem : EntitySystem
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private BellSystem _bells = default!; // Erida edit
    [Dependency] private FallSystem _fall = default!; // Erida edit
    [Dependency] private GameTicker _ticker = default!; // Erida edit

    // Erida start
    [SubscribeLocalEvent]
    private void OnRoundStarting(RoundStartingEvent ev)
    {
        var query = AllEntityQuery<MultiMapManagerComponent>();
        List<Entity<MultiMapManagerComponent>> managers = [];
        while (query.MoveNext(out var uid, out var manager))
            managers.Add((uid, manager));

        foreach (var manager in managers)
            LoadMaps(manager);
    }

    private void LoadMaps(Entity<MultiMapManagerComponent> manager)
    {
        List<(Entity<MapComponent> Map, List<EntityUid> Grids, string Name, GameMapPrototype Proto)> loaded = [];
        foreach (var (name, id) in manager.Comp.Maps)
        {
            if (!ProtoMan.TryIndex(id, out var proto))
            {
                Log.Error($"Unknown game map {id} for {name}");
                continue;
            }

            var load = _ticker.RaisePreLoad(proto, offset: Vector2.Zero, rot: Angle.Zero);
            if (!_mapLoader.TryLoadMap(proto.MapPath, out var map, out var grids,
                    load.Options, load.Offset, load.Rotation))
            {
                Log.Error($"Failed to load {id} from {proto.MapPath}");
                continue;
            }

            _metaData.SetEntityName(map.Value.Owner, name);
            loaded.Add((map.Value, grids.Select(grid => grid.Owner).ToList(), name, proto));
        }

        // Load all maps before MapInit
        foreach (var (map, grids, name, proto) in loaded)
        {
            if (grids.Any(grid => HasComp<BecomesStationComponent>(grid)))
                RaiseLocalEvent(new PostGameMapLoad(proto, map.Comp.MapId, grids, name));

            _fall.LinkDestination(manager.Owner, map.Owner);
            _map.InitializeMap(map.Owner);
            _map.SetPaused(map.Owner, false);
            _bells.LinkStation(manager.Owner, map.Owner);
        }
    }
    // Erida end
}
