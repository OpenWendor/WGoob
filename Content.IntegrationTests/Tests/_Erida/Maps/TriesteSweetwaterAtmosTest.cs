// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._TP.WaterInteractions;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Atmos.Prototypes;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Verbs;
using Content.Shared._TP.WaterInteractions;
using Robust.Shared.Localization;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteSweetwaterAtmosTest
{
    [Test]
    public async Task WaterGasIsRegistered()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var proto = server.ProtoMan;
        await server.WaitAssertion(() =>
        {
            var gas = proto.Index<GasPrototype>("Water");
            Assert.That(gas.GasMolesVisibleMax, Is.InRange(150f, 727.5f));
            Assert.That(Enum.TryParse<Gas>("Water", out var water), Is.True);
            Assert.That((int) water, Is.EqualTo(Atmospherics.TotalNumberOfGases - 1));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AtmosphericModeReadsWaterGas()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        await pair.Server.WaitAssertion(() =>
        {
            var atmos = em.System<AtmosphereSystem>();
            var maps = em.System<SharedMapSystem>();
            var grid = map.Grid;
            var water = em.AddComponent<TriesteWaterComponent>(grid.Owner);
            water.AtmosphericMode = true;

            var atmosComp = em.EnsureComponent<GridAtmosphereComponent>(grid.Owner);
            var overlay = em.GetComponent<GasTileOverlayComponent>(grid.Owner);
            var xform = em.GetComponent<TransformComponent>(grid.Owner);
            atmos.RunProcessingFull((grid.Owner, atmosComp, overlay, grid.Comp, xform), map.MapUid, atmos.AtmosTickRate);

            var tile = Vector2i.Zero;
            maps.SetTile(grid, tile, map.Tile.Tile);
            var mixture = atmos.GetTileMixture((grid.Owner, atmosComp, overlay), null, tile);
            Assert.That(mixture, Is.Not.Null);
            mixture!.Clear();
            mixture.AdjustMoles(Gas.Water, 727.5f);
            mixture.Temperature = 243.15f;
            mixture.MarkImmutable();

            Assert.That(mixture.Pressure, Is.EqualTo(588f).Within(5f));
            Assert.That(mixture.GetMoles(Gas.Water), Is.EqualTo(727.5f).Within(0.01f));

            var system = em.System<WaterInteractionSystem>();
            var here = maps.GridTileToLocal(grid.Owner, grid.Comp, tile);
            var borg = em.SpawnEntity("BorgChassisGeneric", here);
            system.Update(1f);
            Assert.That(em.HasComponent<UnderwaterComponent>(borg), Is.True);
            Assert.That(water.Tiles, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task CanisterFillsAtmosphericWater()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        await pair.Server.WaitAssertion(() =>
        {
            var atmos = em.System<AtmosphereSystem>();
            var maps = em.System<SharedMapSystem>();
            var solutions = em.System<SharedSolutionContainerSystem>();
            var grid = map.Grid;
            var water = em.AddComponent<TriesteWaterComponent>(grid.Owner);
            water.AtmosphericMode = true;

            var atmosComp = em.EnsureComponent<GridAtmosphereComponent>(grid.Owner);
            var overlay = em.GetComponent<GasTileOverlayComponent>(grid.Owner);
            var xform = em.GetComponent<TransformComponent>(grid.Owner);
            atmos.RunProcessingFull((grid.Owner, atmosComp, overlay, grid.Comp, xform), map.MapUid, atmos.AtmosTickRate);

            var tile = Vector2i.Zero;
            maps.SetTile(grid, tile, map.Tile.Tile);
            var air = atmos.GetTileMixture((grid.Owner, atmosComp, overlay), null, tile);
            Assert.That(air, Is.Not.Null);
            air!.Clear();

            var canister = em.SpawnEntity("TP14WaterCanister", maps.GridTileToLocal(grid.Owner, grid.Comp, tile));
            var user = em.SpawnEntity("EngineeringIDCard", maps.GridTileToLocal(grid.Owner, grid.Comp, tile));
            em.System<SharedAccessSystem>().TrySetTags(user, ["Atmospherics"]);

            ActivationVerb? GetRelease(EntityUid target)
            {
                var verbs = new GetVerbsEvent<ActivationVerb>(user, target, null, null, true, true, true, []);
                em.EventBus.RaiseLocalEvent(target, verbs);
                return verbs.Verbs.SingleOrDefault(v => v.Text == Loc.GetString("tp-water-canister-release"));
            }

            var canisterMoles = solutions.GetTotalPrototypeQuantity(canister, "Water").Float() / 1500f * 2769.36f;

            air.MarkImmutable();
            var frozen = air.GetMoles(Gas.Water);
            var left = solutions.GetTotalPrototypeQuantity(canister, "Water").Float();
            GetRelease(canister)!.Act!();
            Assert.That(air.GetMoles(Gas.Water), Is.EqualTo(frozen));
            Assert.That(solutions.GetTotalPrototypeQuantity(canister, "Water").Float(), Is.EqualTo(left));

            var wet = new Vector2i(1, 0);
            maps.SetTile(grid, wet, map.Tile.Tile);
            atmos.RunProcessingFull((grid.Owner, atmosComp, overlay, grid.Comp, xform), map.MapUid, atmos.AtmosTickRate);
            var wetAir = atmos.GetTileMixture((grid.Owner, atmosComp, overlay), null, wet);
            Assert.That(wetAir, Is.Not.Null);
            wetAir!.Clear();
            var canister2 = em.SpawnEntity("TP14WaterCanister", maps.GridTileToLocal(grid.Owner, grid.Comp, wet));
            GetRelease(canister2)!.Act!();
            Assert.That(wetAir.GetMoles(Gas.Water), Is.EqualTo(canisterMoles).Within(0.01f));
            Assert.That(water.Tiles, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }
}
