// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._TP.Falling;
using Content.Server.Gravity;
using Content.Server.Station.Systems;
using Content.Shared.Gravity;
using Content.Shared.Damage.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Station.Components;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteFallTest
{
    [Test]
    public async Task OnlyFallFromLinkedTriesteMap()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var upper = await pair.CreateTestMap();
        var lower = await pair.CreateTestMap();
        var other = await pair.CreateTestMap();
        var server = pair.Server;
        var em = server.EntMan;
        EntityUid falling = default;
        EntityUid safe = default;
        EntityUid flying = default;
        EntityUid item = default;
        EntityUid onGrid = default;
        await server.WaitAssertion(() =>
        {
            var station = em.Spawn(null, MapCoordinates.Nullspace);
            em.AddComponent<StationDataComponent>(station);
            em.System<StationSystem>().AddGridToStation(station, upper.Grid.Owner);
            em.AddComponent<TriesteComponent>(upper.MapUid);
            em.AddComponent<TriesteComponent>(upper.Grid.Owner);
            em.Spawn("TP14LadderDown", upper.MapCoords);
            em.Spawn("TP14LadderDown", other.MapCoords);
            var maps = em.System<SharedMapSystem>();
            for (var x = 1; x <= 12; x++)
                maps.SetTile(lower.Grid, new Vector2i(x, 0), lower.Tile.Tile);

            var gravity = em.EnsureComponent<GravityComponent>(lower.Grid.Owner);
            em.System<GravitySystem>().EnableGravity(lower.Grid.Owner, gravity);
            em.Spawn("TP14LadderUp", new MapCoordinates(2, 0, lower.MapId));
            em.Spawn("TP14FallingDestinationMarker", other.MapCoords);
            var marker = em.Spawn("TP14FallingDestinationMarker", lower.MapCoords);
            em.System<FallSystem>().LinkDestination(station, lower.MapUid);
            Assert.That(em.GetComponent<TriesteComponent>(upper.MapUid).Destination, Is.EqualTo(marker));

            var transform = em.System<SharedTransformSystem>();
            falling = em.Spawn("MobHuman", upper.MapCoords);
            safe = em.Spawn("MobHuman", other.MapCoords);
            flying = em.Spawn("MobHuman", upper.MapCoords);
            em.EnsureComponent<CanMoveInAirComponent>(flying);
            onGrid = em.Spawn("Crowbar", upper.MapCoords);
            item = em.Spawn("Crowbar", new MapCoordinates(35, 30, upper.MapId));
            transform.SetMapCoordinates(falling, new MapCoordinates(8.5f, 0.5f, upper.MapId));
            transform.SetMapCoordinates(safe, new MapCoordinates(8.5f, 0.5f, other.MapId));
            transform.SetMapCoordinates(flying, new MapCoordinates(40, 30, upper.MapId));
        });

        await pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.Transform(safe).MapID, Is.EqualTo(other.MapId));
            Assert.That(em.GetComponent<DamageableComponent>(safe).TotalDamage.Float(), Is.Zero);
            Assert.That(em.HasComponent<StunnedComponent>(safe), Is.False);
            Assert.That(server.Transform(flying).MapID, Is.EqualTo(upper.MapId));
            Assert.That(server.Transform(onGrid).MapID, Is.EqualTo(upper.MapId));
            Assert.That(server.Transform(falling).MapID, Is.EqualTo(lower.MapId));
            Assert.That(em.GetComponent<DamageableComponent>(falling).TotalDamage.Float(), Is.Positive);
            Assert.That(server.Transform(falling).GridUid, Is.EqualTo(lower.Grid.Owner));
            Assert.That(em.HasComponent<StunnedComponent>(falling), Is.True);
            Assert.That(em.HasComponent<KnockedDownComponent>(falling), Is.True);
            Assert.That(server.Transform(item).MapID, Is.EqualTo(lower.MapId));
        });
        await pair.CleanReturnAsync();
    }
}
