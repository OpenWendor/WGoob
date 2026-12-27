// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._TP.WaterInteractions;
using Content.Server.Atmos.Components;
using Content.Shared.Containers.ItemSlots;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class SweetwaterSuppliesTest
{
    [Test]
    public async Task HarpoonSafeAndAmmo()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        await pair.Server.WaitAssertion(() =>
        {
            var pos = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var containers = em.System<SharedContainerSystem>();
            var safe = em.SpawnEntity("TP14GunSafeHarpoon", pos);
            var items = containers.GetContainer(safe, "entity_storage").ContainedEntities;
            string? Id(EntityUid uid) => em.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID;

            Assert.That(items.Count(uid => Id(uid) == "TP14HarpoonGun"), Is.EqualTo(4));
            Assert.That(items.Count(uid => Id(uid) == "TP14Harpoon"), Is.EqualTo(12));

            var gun = em.SpawnEntity("TP14HarpoonGun", pos);
            var harpoon = em.SpawnEntity("TP14Harpoon", pos);
            var slots = em.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(gun, "projectiles", em.SpawnEntity("ArrowRegular", pos), null), Is.False);
            Assert.That(slots.TryInsert(gun, "projectiles", harpoon, null), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EmergencyWaterAndSupplies()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        await pair.Server.WaitAssertion(() =>
        {
            var pos = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var containers = em.System<SharedContainerSystem>();
            var closet = em.SpawnEntity("TP14ClosetWallEmergencyH2OFilledRandom", pos);
            var items = containers.GetContainer(closet, "entity_storage").ContainedEntities
                .Select(uid => em.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID)
                .ToArray();
            Assert.That(items, Does.Contain("ClothingMaskBreath"));
            Assert.That(items, Does.Contain("ClothingOuterVestTank"));
            Assert.That(items.Count(id => id is "TP14WaterTankFilled" or "TP14WaterTankEmergencyFilled"), Is.EqualTo(1));

            var coffee = em.SpawnEntity("TP14BoxInstantCoffee", pos);
            var candles = em.SpawnEntity("TP14BoxCandleInfinite", pos);
            Assert.That(containers.GetContainer(coffee, "storagebase").ContainedEntities, Has.Count.EqualTo(6));
            Assert.That(containers.GetContainer(candles, "storagebase").ContainedEntities, Has.Count.EqualTo(12));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SeaCreaturesSpawn()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        await pair.Server.WaitAssertion(() =>
        {
            var pos = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            string[] creatures =
            [
                "TP14MobDrifter", "TP14MobFish", "TP14MobFish2", "TP14MobFish3",
                "TP14MobFishMimic", "TP14MobSeaBunny", "TP14MobLeafSheep",
            ];
            foreach (var prototype in creatures)
            {
                var mob = em.SpawnEntity(prototype, pos);
                Assert.That(em.HasComponent<PressureImmunityComponent>(mob), Is.True, prototype);
                Assert.That(em.HasComponent<AbyssalProtectedComponent>(mob), Is.True, prototype);
            }
        });
        await pair.CleanReturnAsync();
    }
}
