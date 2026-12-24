// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.GameTicking;
using Content.Server.Station.Components;
using Content.Shared.CCVar;
using Content.Shared.Station.Components;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteMultiMapTest
{
    [TestPrototypes]
    private const string TestMap = """
        - type: gameMap
          id: TriesteMultiMapTest
          mapName: TriesteMultiMapTest
          mapPath: /Maps/Test/empty.yml
          minPlayers: 0
          stations:
            Empty:
              stationProto: StandardNanotrasenStation
              components:
              - type: MultiMapManager
                maps:
                  Sweetwater: Empty
                  Waste Water: Empty
              - type: StationJobs
                availableJobs:
                  Passenger: [ -1, -1 ]
        """;

    [Test]
    public async Task LoadTwoAdditionalStations()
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
        server.CfgMan.SetCVar(CCVars.GameMap, "TriesteMultiMapTest");
        ticker.ToggleReadyAll(true);
        await server.WaitPost(() => ticker.StartRound());
        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var maps = server.System<MapSystem>();
            var stations = em.AllComponentsList<StationDataComponent>();
            Assert.That(stations.Count, Is.EqualTo(3));
            foreach (var name in new[] { "Sweetwater", "Waste Water" })
            {
                var map = em.AllComponentsList<MapComponent>()
                    .Single(entry => em.GetComponent<MetaDataComponent>(entry.Uid).EntityName == name);
                Assert.That(maps.IsInitialized(map.Uid), Is.True);
                Assert.That(maps.IsPaused(map.Uid), Is.False);
                var station = stations.Single(entry => entry.Component.Grids.Any(grid =>
                    server.Transform(grid).MapUid == map.Uid));
                Assert.That(em.HasComponent<StationJobsComponent>(station.Uid), Is.True);
            }
        });
        await pair.CleanReturnAsync();
    }
}
