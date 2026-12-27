// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Linq;
using Content.Server.Procedural;
using Content.Shared.Procedural;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class SweetwaterWreckTest
{
    [Test]
    public async Task WreckRooms()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        var prototypes = pair.Server.ResolveDependency<IPrototypeManager>();
        await pair.Server.WaitAssertion(() =>
        {
            var dungeon = em.System<DungeonSystem>();
            var maps = em.System<SharedMapSystem>();
            var uid = map.Grid.Owner;
            var grid = em.GetComponent<MapGridComponent>(uid);
            var random = new Random(42);
            em.SpawnAttachedTo("TP14SeaWreckRoomMarker", new EntityCoordinates(uid, 0.5f, 0.5f));
            var tiles = maps.GetAllTiles(uid, grid).Select(tile => tile.GridIndices).ToArray();
            Assert.That(tiles, Has.Length.EqualTo(25), string.Join(", ", tiles));
            CheckTiles(new Vector2i(-2, -2));

            var origin = new Vector2i(3, -2);
            var count = 0;
            foreach (var room in prototypes.EnumeratePrototypes<DungeonRoomPrototype>())
            {
                if (!room.Tags.Contains("TP14SeaWreck"))
                    continue;

                dungeon.SpawnRoom(uid, grid, origin, room, random, null);
                CheckTiles(origin);
                origin += new Vector2i(5, 0);
                count++;
            }

            Assert.That(count, Is.EqualTo(4));
            void CheckTiles(Vector2i start)
            {
                for (var x = 0; x < 5; x++)
                for (var y = 0; y < 5; y++)
                {
                    var pos = start + new Vector2i(x, y);
                    Assert.That(maps.GetTileRef(uid, grid, pos).Tile.IsEmpty, Is.False, pos + " in " + string.Join(", ", tiles));
                }
            }
        });
        await pair.CleanReturnAsync();
    }
}
