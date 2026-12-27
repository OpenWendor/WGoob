// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared.Ghost.Roles.Components;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.ProximityDetection.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class SweetwaterSettlerTest
{
    [Test]
    public async Task SettlerSpawners()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        await pair.Server.WaitAssertion(() =>
        {
            var pos = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var inventory = em.System<InventorySystem>();
            var containers = em.System<SharedContainerSystem>();
            string[] settlers =
            [
                "Human", "Arachnid", "Diona", "Hydrakin", "Reptilian", "Moth", "SlimePerson", "Vulpkanin", "Vox",
            ];
            foreach (var species in settlers)
            {
                var marker = em.SpawnAttachedTo($"TP14PlanetarySettlerSpawner{species}", pos);
                var role = em.GetComponent<GhostRoleMobSpawnerComponent>(marker);
                Assert.That(role.Prototype?.Id, Is.EqualTo($"TP14Mob{species}Settler"));
                var settler = em.SpawnAttachedTo(role.Prototype?.Id, pos);
                Assert.That(inventory.TryGetSlotEntity(settler, "back", out var bag), Is.True, species);
                var items = containers.GetContainer(bag!.Value, "storagebase").ContainedEntities;
                Assert.That(items.Any(uid => em.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == "TP14EmergencyBeacon"),
                    Is.True, species);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LocatorTracksActiveBeacon()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        await pair.Server.WaitAssertion(() =>
        {
            var pos = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var beacon = em.SpawnAttachedTo("TP14EmergencyBeacon", pos);
            var locator = em.SpawnAttachedTo("TP14EmergencyBeaconLocator", pos);
            var toggle = em.System<ItemToggleSystem>();
            var detector = em.GetComponent<ProximityDetectorComponent>(locator);
            Assert.That(toggle.TrySetActive(locator, true));
            Assert.That(detector.Target, Is.Null);
            Assert.That(toggle.TrySetActive(locator, false));
            Assert.That(toggle.TrySetActive(beacon, true));
            Assert.That(toggle.TrySetActive(locator, true));
            Assert.That(detector.Target, Is.EqualTo(beacon));
        });
        await pair.CleanReturnAsync();
    }
}
