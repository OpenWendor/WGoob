// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Numerics;
using Content.Server._TP.WaterInteractions;
using Content.Server._TP.Whales;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class WhaleMigrationTest
{
    [Test]
    public async Task EscapeAndEndMigration()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        await pair.Server.WaitAssertion(() =>
        {
            var grid = map.Grid;
            var maps = em.System<SharedMapSystem>();
            var atmos = em.System<AtmosphereSystem>();
            var system = em.System<WhaleMigrationSystem>();
            var atmosphere = em.EnsureComponent<GridAtmosphereComponent>(grid.Owner);
            var overlay = em.GetComponent<GasTileOverlayComponent>(grid.Owner);
            var xform = em.GetComponent<TransformComponent>(grid.Owner);
            atmos.RunProcessingFull((grid.Owner, atmosphere, overlay, grid.Comp, xform), map.MapUid, atmos.AtmosTickRate);

            var tile = Vector2i.Zero;
            maps.SetTile(grid, tile, map.Tile.Tile);
            var air = atmos.GetTileMixture((grid.Owner, atmosphere, overlay), null, tile)!;
            air.Clear();
            air.AdjustMoles(Gas.Water, 727.5f);
            var here = maps.GridTileToLocal(grid.Owner, grid.Comp, tile);
            em.SpawnAttachedTo("TP14DeathWhaleSpawnLocation", here);
            var water = em.AddComponent<TriesteWaterComponent>(grid.Owner);
            var migration = em.AddComponent<WhaleMigrationComponent>(grid.Owner);
            migration.Delay = 0f;
            migration.MinimumPlayers = 0;
            system.Update(1f);
            Assert.That(migration.Whales, Is.Empty);

            water.AtmosphericMode = true;
            migration.MinimumPlayers = 5;
            system.Update(1f);
            Assert.That(migration.Whales, Is.Empty);
            migration.MinimumPlayers = 0;
            system.Update(1f);
            var whale = migration.Whales.Keys.Single();
            migration.Whales[whale] = Vector2.Zero;
            var diver = em.SpawnAttachedTo("MobHuman", here);
            var damage = em.GetComponent<DamageableComponent>(diver);
            var initial = damage.TotalDamage;
            system.Update(0.25f);
            Assert.That(migration.Caught.ContainsKey(diver), Is.True);
            system.Update(3f);
            Assert.That(damage.TotalDamage, Is.EqualTo(initial));

            var transform = em.System<SharedTransformSystem>();
            transform.SetLocalPosition(diver, here.Position + new Vector2(7f, 0f));
            system.Update(0.25f);
            Assert.That(migration.Caught, Is.Empty);
            transform.SetLocalPosition(diver, here.Position);
            system.Update(0.25f);
            Assert.That(migration.Caught.ContainsKey(diver), Is.True);
            air.Clear();
            system.Update(0.25f);
            Assert.That(migration.Caught, Is.Empty);
            air.AdjustMoles(Gas.Water, 727.5f);
            system.Update(0.25f);
            system.Update(2f);
            Assert.That(damage.TotalDamage, Is.EqualTo(initial));
            system.Update(2.1f);
            Assert.That(damage.TotalDamage > initial, Is.True);
            var afterBite = damage.TotalDamage;
            system.Update(5f);
            Assert.That(damage.TotalDamage, Is.EqualTo(afterBite));

            system.Update(migration.Duration);
            system.Update(1f);
            Assert.That(migration.Whales, Is.Empty);
            Assert.That(migration.Caught, Is.Empty);
            Assert.That(migration.Finished, Is.True);
        });
        await pair.CleanReturnAsync();
    }
}
