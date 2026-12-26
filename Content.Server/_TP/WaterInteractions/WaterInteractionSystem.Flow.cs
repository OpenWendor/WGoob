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

    private const float FlowInterval = 1f / 34f;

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
        // Snapshot the frontier so new tiles wait until the next cycle
        var tiles = water.FlowTiles;
        var pending = water.NextTiles;
        Span<Vector2i> open = stackalloc Vector2i[4];
        foreach (var tile in tiles)
        {
            if (!_maps.TryGetTileRef(grid.Owner, grid.Comp, tile, out var floor) || floor.Tile.IsEmpty)
            {
                water.Tiles.Remove(tile);
                continue;
            }

            var count = 0;
            for (var i = 0; i < Atmospherics.Directions; i++)
            {
                var direction = (AtmosDirection) (1 << i);
                var next = tile.Offset(direction);
                if (!_maps.TryGetTileRef(grid.Owner, grid.Comp, next, out var neighbor) || neighbor.Tile.IsEmpty ||
                    _atmos.IsTileAirBlocked(grid.Owner, tile, direction, grid.Comp) ||
                    _atmos.IsTileAirBlocked(grid.Owner, next, direction.GetOpposite(), grid.Comp))
                    continue;

                open[count++] = next;
            }

            var fixedTile = water.ImmutableTiles.Contains(tile);
            for (var i = 0; i < count; i++)
            {
                var next = open[i];
                if ((next.X < tile.X || next.Y < tile.Y) && tiles.Contains(next))
                    continue;

                var here = water.MolesAt(tile);
                var there = water.MolesAt(next);
                var delta = (here - there) / (count + 1);
                if (MathF.Abs(delta) < Atmospherics.GasMinMoles)
                    continue;

                if (!fixedTile && here - delta != here)
                {
                    water.Tiles[tile] = here - delta;
                    pending.Add(tile);
                }

                if (!water.ImmutableTiles.Contains(next) && there + delta != there)
                {
                    water.Tiles[next] = there + delta;
                    pending.Add(next);
                }
            }
        }

        tiles.Clear();
        water.FlowTiles = pending;
        water.NextTiles = tiles;
    }
    // Erida end
}
