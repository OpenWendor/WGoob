// SPDX-FileCopyrightText: Space Wizards Federation
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14/blob/ce53c8f4d9/Content.Server/Atmos/EntitySystems/AtmosphereSystem.LINDA.cs

using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._TP.WaterInteractions;

public sealed partial class WaterInteractionSystem
{
    // Erida start
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private SharedMapSystem _maps = default!;

    private const float FlowInterval = 0.2f;
    private readonly Dictionary<Vector2i, float> _flowDeltas = new();

    [SubscribeLocalEvent]
    private void OnAirtightChanged(ref AirtightChanged args)
    {
        if (TryComp<TriesteWaterComponent>(args.Position.Grid, out var water))
            WakeNeighbors(water, args.Position.Tile);
    }

    [SubscribeLocalEvent]
    private void OnTileChanged(ref TileChangedEvent args)
    {
        if (!TryComp<TriesteWaterComponent>(args.Entity.Owner, out var water))
            return;

        foreach (var change in args.Changes)
            WakeNeighbors(water, change.GridIndices);
    }

    private static void WakeNeighbors(TriesteWaterComponent water, Vector2i tile)
    {
        water.FlowTiles.Add(tile);
        for (var i = 0; i < Atmospherics.Directions; i++)
            water.FlowTiles.Add(tile.Offset((AtmosDirection) (1 << i)));
    }

    private void UpdateFlow(EntityUid uid, TriesteWaterComponent water, float frameTime)
    {
        if (water.AtmosphericMode)
            return;

        if (water.Tiles.Count == 0 || !TryComp<MapGridComponent>(uid, out var grid))
            return;

        if (!water.FlowInitialized)
        {
            water.FlowTiles.UnionWith(water.Tiles.Keys);
            water.FlowInitialized = true;
        }

        if (water.FlowTiles.Count == 0)
            return;

        water.FlowElapsed += frameTime;
        while (water.FlowElapsed >= FlowInterval)
        {
            water.FlowElapsed -= FlowInterval;
            ShareWater((uid, grid), water);
            if (water.FlowTiles.Count == 0)
            {
                water.FlowElapsed %= FlowInterval;
                break;
            }
        }
    }

    private void ShareWater(Entity<MapGridComponent> grid, TriesteWaterComponent water)
    {
        _flowDeltas.Clear();
        var tiles = water.FlowTiles;
        var pending = water.NextTiles;
        foreach (var tile in tiles)
        {
            if (!_maps.TryGetTileRef(grid.Owner, grid.Comp, tile, out var floor) || floor.Tile.IsEmpty)
            {
                water.Tiles.Remove(tile);
                continue;
            }

            var here = water.MolesAt(tile);
            var fixedTile = water.ImmutableTiles.Contains(tile);
            for (var i = 0; i < Atmospherics.Directions; i++)
            {
                var direction = (AtmosDirection) (1 << i);
                var next = tile.Offset(direction);
                if (!_maps.TryGetTileRef(grid.Owner, grid.Comp, next, out var neighbor) || neighbor.Tile.IsEmpty ||
                    _atmos.IsTileAirBlocked(grid.Owner, tile, direction, grid.Comp) ||
                    _atmos.IsTileAirBlocked(grid.Owner, next, direction.GetOpposite(), grid.Comp))
                    continue;

                if ((next.X < tile.X || next.Y < tile.Y) && tiles.Contains(next))
                    continue;

                var delta = (here - water.MolesAt(next)) / (Atmospherics.Directions + 1);
                if (MathF.Abs(delta) < 0.0001f)
                    continue;

                if (!fixedTile)
                    _flowDeltas[tile] = _flowDeltas.GetValueOrDefault(tile) - delta;

                if (!water.ImmutableTiles.Contains(next))
                    _flowDeltas[next] = _flowDeltas.GetValueOrDefault(next) + delta;
            }
        }

        foreach (var (tile, delta) in _flowDeltas)
        {
            var old = water.MolesAt(tile);
            if (old + delta == old)
                continue;

            water.Tiles[tile] = old + delta;
            pending.Add(tile);
        }

        tiles.Clear();
        water.FlowTiles = pending;
        water.NextTiles = tiles;
    }
    // Erida end
}
