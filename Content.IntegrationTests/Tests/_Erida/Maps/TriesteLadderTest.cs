// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Climbing.Events;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteLadderTest
{
    [Test]
    public async Task ClimbBetweenMaps()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var upper = await pair.CreateTestMap();
        var lower = await pair.CreateTestMap();
        await pair.Server.WaitAssertion(() =>
        {
            var em = pair.Server.EntMan;
            var down = em.Spawn("TP14LadderDown", upper.MapCoords);
            var user = em.Spawn("MobHuman", upper.MapCoords);
            var climb = new ClimbedOnEvent(user, user);
            var transform = em.GetComponent<TransformComponent>(user);

            em.EventBus.RaiseLocalEvent(down, ref climb);
            Assert.That(transform.MapID, Is.EqualTo(upper.MapId));

            var up = em.Spawn("TP14LadderUp", lower.MapCoords);
            em.EventBus.RaiseLocalEvent(down, ref climb);
            Assert.That(transform.Coordinates, Is.EqualTo(em.GetComponent<TransformComponent>(up).Coordinates));

            em.EventBus.RaiseLocalEvent(up, ref climb);
            Assert.That(transform.Coordinates, Is.EqualTo(em.GetComponent<TransformComponent>(down).Coordinates));
        });
        await pair.CleanReturnAsync();
    }
}
