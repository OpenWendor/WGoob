// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._TP.Falling;
using Content.Server._TP.Ladder;
using Content.Server._TP.WaterInteractions;
using Content.Server.Atmos.Monitor.Components;
using Content.Server.GameTicking;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Shared.Access.Systems;
using Content.Shared.Atmos;
using Content.Shared.CCVar;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reaction;
using Content.Shared.Decals;
using Content.Shared.Light.Components;
using Content.Shared.Maps;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.EntitySerialization;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Maths;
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

    [Test]
    public async Task LoadTrieste()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            ProtoId<GameMapPrototype> trieste = "TP14GameMapTrieste";
            var proto = server.ResolveDependency<IPrototypeManager>().Index(trieste);
            var options = DeserializationOptions.Default with { InitializeMaps = true };
            var grids = server.System<GameTicker>().LoadGameMap(proto, out var map, options);
            var grid = grids.Single();
            var water = em.GetComponent<TriesteWaterComponent>(grid);
            Assert.That(water.Tiles, Has.Count.EqualTo(29));
            Assert.That(water.MolesAt(new Vector2i(12, 26)), Is.EqualTo(727.496f));
            var canisters = em.AllComponentsList<TriesteWaterCanisterComponent>()
                .Where(e => server.Transform(e.Uid).MapID == map).ToList();
            Assert.That(canisters, Has.Count.EqualTo(9));
            var canister = canisters.First().Uid;
            var tile = server.System<SharedTransformSystem>().GetGridOrMapTilePosition(canister, server.Transform(canister));
            var before = water.MolesAt(tile);
            var coords = em.System<SharedTransformSystem>().GetMapCoordinates(canister);
            var user = em.Spawn("EngineeringIDCard", coords);
            var access = server.System<SharedAccessSystem>();
            ActivationVerb? GetRelease()
            {
                var verbs = new GetVerbsEvent<ActivationVerb>(user, canister, null, null, true, true, true, []);
                em.EventBus.RaiseLocalEvent(canister, verbs);
                return verbs.Verbs.SingleOrDefault(v => v.Text == Loc.GetString("tp-water-canister-release"));
            }

            access.TrySetTags(user, ["Engineering"]);
            var release = GetRelease();
            Assert.That(release, Is.Not.Null);
            access.TrySetTags(user, ["Medical"]);
            Assert.That(GetRelease(), Is.Null);
            release!.Act!();
            Assert.That(water.MolesAt(tile), Is.EqualTo(before));
            access.TrySetTags(user, ["Research"]);
            GetRelease()!.Act!();
            Assert.That(water.MolesAt(tile), Is.EqualTo(before + 2769.36f).Within(0.01f));
            Assert.That(GetRelease(), Is.Null);

            var liquids = server.System<SharedSolutionContainerSystem>();
            var chemistry = server.System<ChemicalReactionSystem>();
            var mixer = em.AllComponentsList<ReactionMixerComponent>().Single(e =>
                em.GetComponent<MetaDataComponent>(e.Uid).EntityPrototype?.ID == "TP14Incubator").Component;
            foreach (var (juice, product) in new[] { ("JuiceApple", "Vinegar"), ("JuiceGrape", "Wine") })
            {
                var vial = em.Spawn("ChemistryEmptyVial", coords);
                Assert.That(liquids.TryGetSolution(vial, "beaker", out var solution), Is.True);
                liquids.TryAddReagent(solution!.Value, juice, 5);
                chemistry.FullyReactSolution(solution.Value);
                Assert.That(liquids.GetTotalPrototypeQuantity(vial, juice).Float(), Is.EqualTo(5));
                chemistry.FullyReactSolution(solution.Value, mixer);
                Assert.That(liquids.GetTotalPrototypeQuantity(vial, product).Float(), Is.EqualTo(5));
            }

            Assert.That(em.HasComponent<RoofComponent>(grid), Is.True);
            Assert.That(em.HasComponent<DecalGridComponent>(grid), Is.True);
            Assert.That(em.AllComponentsList<LadderComponent>().Any(e => server.Transform(e.Uid).MapID == map), Is.True);
        });
        await pair.RunTicksSync(2);
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TriesteLinksToBothLayers()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            DummyTicker = false,
            Connected = true,
            InLobby = true,
            Dirty = true,
        });
        var server = pair.Server;
        var ticker = server.System<GameTicker>();
        server.CfgMan.SetCVar(CCVars.GameMap, "EridaTriest");
        ticker.ToggleReadyAll(true);
        await server.WaitPost(() => ticker.StartRound());
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var monitors = em.AllComponentsList<AtmosMonitorComponent>()
                .Where(e => e.Component.GasThresholdPrototypes != null)
                .ToArray();
            Assert.That(monitors, Is.Not.Empty);
            foreach (var (_, monitor) in monitors)
                Assert.That(monitor.GasThresholds, Does.ContainKey(Gas.Water));

            var layers = em.AllComponentsList<TriesteWaterComponent>();
            var ocean = layers.Single(e => e.Component.AtmosphericMode).Uid;
            var oceanMap = server.Transform(ocean).MapUid!.Value;
            Assert.That(em.GetComponent<MetaDataComponent>(oceanMap).EntityName, Is.EqualTo("Sweetwater"));

            var stations = em.System<StationSystem>();
            var locker = em.AllComponentsList<MetaDataComponent>().Single(e =>
                e.Component.EntityPrototype?.ID == "LockerResearchDirectorFilled" &&
                server.Transform(e.Uid).MapUid == oceanMap);
            var items = em.System<SharedContainerSystem>().GetContainer(locker.Uid, "entity_storage").ContainedEntities;
            Assert.That(items.Count(item => em.GetComponent<MetaDataComponent>(item).EntityPrototype?.ID ==
                "TP14ResonanceDelaminator"), Is.EqualTo(1));
            Assert.That(items.Count, Is.GreaterThan(1));

            var grid = layers.Single(e => !e.Component.AtmosphericMode).Uid;
            var map = server.Transform(grid).MapUid!.Value;
            var destination = em.GetComponent<TriesteComponent>(map).Destination;
            Assert.That(destination, Is.Not.Null);
            var lower = server.Transform(destination!.Value).MapUid!.Value;
            var waterStation = stations.GetOwningStation(destination.Value);
            Assert.That(waterStation, Is.Not.Null);
            Assert.That(em.HasComponent<StationSpawningComponent>(waterStation!.Value), Is.False);
            Assert.That(em.GetComponent<MetaDataComponent>(lower).EntityName, Is.EqualTo("Waste Water"));
        });
        await pair.CleanReturnAsync();
    }
}
