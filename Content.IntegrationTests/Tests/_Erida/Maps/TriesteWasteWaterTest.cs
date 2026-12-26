// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._TP.Falling;
using Content.Server._TP.Ladder;
using Content.Server._TP.WaterInteractions;
using Content.Server.GameTicking;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Decals;
using Content.Shared.Light.Components;
using Content.Shared.Maps;
using Robust.Shared.EntitySerialization;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteWasteWaterTest
{
    [Test]
    public async Task OnlyDrainedOceanTilesRefill()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        EntityUid ocean = default;
        await pair.Server.WaitAssertion(() =>
        {
            var liquids = em.System<SharedSolutionContainerSystem>();
            var refill = em.System<TriesteOceanSystem>();
            ocean = em.Spawn("TP14WasteWaterOcean", map.MapCoords);
            var water = em.Spawn("FloorWaterEntity", map.MapCoords);
            Assert.That(em.HasComponent<TriesteOceanRefillComponent>(ocean), Is.False);
            Assert.That(liquids.TryGetSolution(ocean, "pool", out var pool, out var solution), Is.True);
            Assert.That(liquids.TryGetSolution(water, "pool", out var other), Is.True);
            liquids.SplitSolution(other!.Value, 75);
            liquids.SplitSolution(pool!.Value, 60);
            refill.Update(0.5f);
            liquids.SplitSolution(pool.Value, 15);
            Assert.That(solution!.AvailableVolume.Float(), Is.EqualTo(75));
            refill.Update(0.5f);
            Assert.That(solution.AvailableVolume.Float(), Is.EqualTo(25));
            refill.Update(1f);
            Assert.That(liquids.GetTotalPrototypeQuantity(ocean, "SeaWater").Float(), Is.EqualTo(7680));
            Assert.That(em.HasComponent<TriesteOceanRefillComponent>(water), Is.False);
        });
        await pair.RunTicksSync(1);
        await pair.Server.WaitAssertion(() =>
            Assert.That(em.HasComponent<TriesteOceanRefillComponent>(ocean), Is.False));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LoadWasteWater()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            ProtoId<GameMapPrototype> wasteWater = "TP14GameMapWasteWater";
            var proto = server.ResolveDependency<IPrototypeManager>().Index(wasteWater);
            var options = DeserializationOptions.Default with { InitializeMaps = true };
            var grids = server.System<GameTicker>().LoadGameMap(proto, out var map, options);
            var grid = grids.Single();
            var ocean = em.AllComponentsList<MetaDataComponent>().First(e =>
                e.Component.EntityPrototype?.ID == "TP14WasteWaterOcean" && server.Transform(e.Uid).MapID == map);
            var liquids = server.System<SharedSolutionContainerSystem>();
            Assert.That(liquids.GetTotalPrototypeQuantity(ocean.Uid, "SeaWater").Float(), Is.EqualTo(7680));
            Assert.That(liquids.GetTotalPrototypeQuantity(ocean.Uid, "Water").Float(), Is.Zero);
            Assert.That(em.HasComponent<RoofComponent>(grid), Is.True);
            Assert.That(em.HasComponent<DecalGridComponent>(grid), Is.True);
            Assert.That(em.AllComponentsList<LadderComponent>().Any(e => server.Transform(e.Uid).MapID == map), Is.True);
            Assert.That(em.AllComponentsList<FallingDestinationComponent>().Any(e => server.Transform(e.Uid).MapID == map), Is.True);
        });
        await pair.RunTicksSync(2);
        await pair.CleanReturnAsync();
    }
}
