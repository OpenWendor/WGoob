// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._TP.Bells.Components;
using Content.Server._TP.Bells.Systems;
using Content.Server._TP.Falling;
using Content.Server._TP.Weather;
using Content.Server.Shuttles.Components;
using Content.Server.Station.Systems;
using Content.Shared._TP.Bells.Components;
using Content.Shared.Shuttles.Components;
using Content.Shared.Station.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteBellTest
{
    [Test]
    public async Task RoundTrip()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var upper = await pair.CreateTestMap();
        var lower = await pair.CreateTestMap();
        var other = await pair.CreateTestMap();
        var server = pair.Server;
        var em = server.EntMan;
        var bells = em.System<BellSystem>();
        EntityUid bell = default;
        EntityUid port = default;
        EntityUid shelter = default;
        EntityUid terminal = default;
        EntityUid staging = default;
        EntityUid onboard = default;
        await server.WaitAssertion(() =>
        {
            var station = em.Spawn(null, MapCoordinates.Nullspace);
            em.AddComponent<StationDataComponent>(station);
            em.System<StationSystem>().AddGridToStation(station, upper.Grid.Owner);
            var maps = em.System<SharedMapSystem>();
            maps.SetTile(upper.Grid, new Vector2i(0, 1), upper.Tile.Tile);
            port = em.Spawn("TP14AirlockExternalDivingBellTrieste", new MapCoordinates(0.5f, 0.5f, upper.MapId));
            shelter = em.Spawn("TP14AirlockExternalDivingBellSweetwater", new MapCoordinates(0.5f, 0.5f, lower.MapId));
            var foreign = em.Spawn("TP14AirlockExternalDivingBellSweetwater", new MapCoordinates(0.5f, 0.5f, other.MapId));
            terminal = em.Spawn("TP14ComputerDivingBell", new MapCoordinates(0.5f, 1.5f, upper.MapId));
            bells.LinkStation(station, lower.MapUid);
            Assert.That(em.Count<BellComponent>(), Is.Zero);
            em.AddComponent<TriesteComponent>(upper.MapUid);
            bells.LinkStation(station, lower.MapUid);
            bells.LinkStation(station, lower.MapUid);
            bell = em.AllComponentsList<BellComponent>().Single().Uid;
            staging = server.Transform(bell).MapUid!.Value;
            onboard = em.AllComponentsList<BellConsoleComponent>()
                .Single(entry => server.Transform(entry.Uid).GridUid == bell).Uid;
            Assert.That(bells.TryTravel(terminal, foreign), Is.False);
            var component = em.GetComponent<BellComponent>(bell);
            component.Locked = true;
            Assert.That(bells.TryTravel(terminal, port), Is.False);
            component.Locked = false;
        });
        await pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.Transform(terminal).Anchored, Is.True);
            Assert.That(server.Transform(port).Anchored, Is.True);
            Assert.That(bells.TryTravel(terminal, port), Is.True);
            Assert.That(bells.TryTravel(terminal, shelter), Is.False);
        });

        foreach (var target in new[] { port, shelter, port })
        {
            await server.WaitAssertion(() =>
            {
                var weather = em.System<TriesteWeatherSystem>();
                if (target == shelter)
                {
                    Assert.That(weather.Change(upper.MapUid, TriesteForecast.FlashStorm), Is.True);
                    Assert.That(bells.TryTravel(onboard, target), Is.False);
                    bells.Update(0.1f);
                    Assert.That(em.HasComponent<FTLComponent>(bell), Is.True);
                }
                else if (!em.HasComponent<FTLComponent>(bell))
                {
                    Assert.That(bells.TryTravel(onboard, target), Is.False);
                    Assert.That(weather.Change(upper.MapUid, TriesteForecast.Rain), Is.True);
                    Assert.That(bells.TryTravel(onboard, target), Is.True);
                }
            });
            for (var i = 0; i < 40 && em.HasComponent<FTLComponent>(bell); i++)
                await pair.RunTicksSync(100);

            await server.WaitAssertion(() =>
            {
                Assert.That(em.HasComponent<FTLComponent>(bell), Is.False);
                Assert.That(em.EntityExists(staging), Is.False);
                Assert.That(server.Transform(onboard).MapUid, Is.EqualTo(server.Transform(target).MapUid));
                var partner = em.GetComponent<DockingComponent>(target).DockedWith;
                Assert.That(partner, Is.Not.Null);
                Assert.That(server.Transform(partner!.Value).GridUid, Is.EqualTo(bell));
                Assert.That(bells.TryTravel(terminal, target), Is.False);
            });
        }

        await pair.CleanReturnAsync();
    }
}
