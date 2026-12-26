// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._TP.Forage;
using Content.Shared._TP.Forage;
using Content.Shared.Interaction;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteForageTest
{
    [Test]
    public async Task HarvestAndRegrow()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        await pair.Server.WaitAssertion(() =>
        {
            var em = pair.Server.EntMan;
            var forage = em.System<TriesteForageSystem>();
            var appearance = em.System<SharedAppearanceSystem>();
            var user = em.Spawn("MobHuman", map.MapCoords);
            var mane = em.Spawn("SerpentsMane", map.MapCoords);
            var weed = em.Spawn("TrenchlightWeed", map.MapCoords);

            int Count(string id) => em.EntityQuery<MetaDataComponent>().Count(m => m.EntityPrototype?.ID == id);

            void Harvest(EntityUid plant, bool complex = true)
            {
                em.EventBus.RaiseLocalEvent(plant, new ActivateInWorldEvent(user, plant, complex));
            }

            Assert.That(em.HasComponent<TriesteRegrowingComponent>(mane), Is.False);
            Harvest(mane, false);
            Assert.That(Count("SerpentsManeBulb"), Is.Zero);
            Harvest(mane);
            Assert.That(em.HasComponent<TriesteRegrowingComponent>(mane), Is.True);
            forage.Update(299f);
            Harvest(mane);
            Harvest(weed);
            Assert.That(Count("SerpentsManeBulb"), Is.EqualTo(1));
            Assert.That(Count("TrenchlightLeaf"), Is.EqualTo(1));
            forage.Update(1f);
            Assert.That(appearance.TryGetData<bool>(mane, ForageVisuals.Regrowing, out var growing), Is.True);
            Assert.That(growing, Is.False);
            Harvest(mane);
            Harvest(weed);
            Assert.That(em.GetComponent<TriesteRegrowingComponent>(mane).Remaining, Is.EqualTo(TimeSpan.FromMinutes(5)));
            Assert.That(Count("SerpentsManeBulb"), Is.EqualTo(2));
            Assert.That(Count("TrenchlightLeaf"), Is.EqualTo(1));
        });
        await pair.CleanReturnAsync();
    }
}
