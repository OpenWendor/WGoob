// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._TP.WaterInteractions;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Robust.Shared.Map;
using Content.Shared._TP.WaterInteractions;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Inventory;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteWaterTest
{
    [Test]
    public async Task WaterFlowsThroughOpenAirlocksOnly()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var wet = await pair.CreateTestMap();
        var dry = await pair.CreateTestMap();
        await pair.Server.WaitAssertion(() =>
        {
            var em = pair.Server.EntMan;
            var maps = em.System<SharedMapSystem>();
            var system = em.System<WaterInteractionSystem>();
            var airtight = em.System<AirtightSystem>();
            var water = em.AddComponent<TriesteWaterComponent>(wet.Grid.Owner);
            var middle = new Vector2i(1, 0);
            var end = new Vector2i(2, 0);
            maps.SetTile(wet.Grid, middle, wet.Tile.Tile);
            maps.SetTile(wet.Grid, end, wet.Tile.Tile);
            var door = em.Spawn("Airlock", new MapCoordinates(1.5f, 0.5f, wet.MapId));
            var seal = em.GetComponent<AirtightComponent>(door);
            water.Tiles[Vector2i.Zero] = 900;
            system.Update(0.25f);
            Assert.That(water.MolesAt(end), Is.Zero);
            Assert.That(water.MolesAt(middle), Is.Zero);
            Assert.That(water.MolesAt(Vector2i.Zero), Is.EqualTo(900f));

            airtight.SetAirblocked((door, seal), false);
            system.Update(0.2f);
            Assert.That(water.MolesAt(middle), Is.GreaterThan(0f));
            Assert.That(water.MolesAt(end), Is.Zero);
            Assert.That(water.MolesAt(Vector2i.Zero) + water.MolesAt(middle), Is.EqualTo(900f).Within(0.01f));

            system.Update(15f);
            foreach (var tile in new[] { Vector2i.Zero, middle, end })
                Assert.That(water.MolesAt(tile), Is.EqualTo(300f).Within(0.01f));

            airtight.SetAirblocked((door, seal), true);
            water.ImmutableTiles.Add(Vector2i.Zero);
            water.SetMoles(Vector2i.Zero, 1200f);
            system.Update(0.25f);
            Assert.That(water.MolesAt(end), Is.EqualTo(300f).Within(0.01f));
            airtight.SetAirblocked((door, seal), false);
            system.Update(40f);
            Assert.That(water.MolesAt(Vector2i.Zero), Is.EqualTo(1200f));
            Assert.That(water.MolesAt(end), Is.EqualTo(1200f).Within(0.1f));
            Assert.That(em.HasComponent<TriesteWaterComponent>(dry.Grid.Owner), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task WaterOnlyAffectsMarkedTiles()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var wet = await pair.CreateTestMap();
        var dry = await pair.CreateTestMap();
        var server = pair.Server;
        var em = server.EntMan;
        EntityUid diver = default;
        await server.WaitAssertion(() =>
        {
            var water = em.AddComponent<TriesteWaterComponent>(wet.Grid.Owner);
            var system = em.System<WaterInteractionSystem>();
            var fire = em.System<FlammableSystem>();
            var inventory = em.System<InventorySystem>();
            var human = em.Spawn("MobHuman", wet.MapCoords);
            diver = em.Spawn("MobHuman", wet.MapCoords);
            var other = em.Spawn("MobHuman", dry.MapCoords);
            var helmetUser = em.Spawn("MobHuman", wet.MapCoords);
            var helmet = em.Spawn("ClothingHeadHelmetAbyssal", wet.MapCoords);
            Assert.That(inventory.TryEquip(helmetUser, helmet, "head"), Is.True);
            var suit = em.Spawn("ClothingOuterHardsuitAbyssal", wet.MapCoords);
            Assert.That(inventory.TryEquip(diver, suit, "outerClothing"), Is.True);
            var damage = em.GetComponent<DamageableComponent>(human);
            fire.SetFireStacks(human, 2f, ignite: true);
            fire.SetFireStacks(other, 2f, ignite: true);
            water.Tiles[Vector2i.Zero] = 2;
            system.Update(1f);
            Assert.That(em.HasComponent<UnderwaterComponent>(human), Is.False);
            Assert.That(em.GetComponent<FlammableComponent>(human).OnFire, Is.True);

            water.SetMoles(Vector2i.Zero, 1000);
            for (var i = 0; i < 4; i++)
                system.Update(1f);
            Assert.That(damage.TotalDamage.Float(), Is.Zero);
            Assert.That(em.GetComponent<FlammableComponent>(human).OnFire, Is.False);
            Assert.That(em.GetComponent<UnderwaterComponent>(human).Blur, Is.True);
            Assert.That(em.GetComponent<UnderwaterComponent>(human).Rumble, Is.True);

            water.SetMoles(Vector2i.Zero, 1001);
            system.Update(1f);
            Assert.That(damage.Damage.DamageDict["Blunt"].Float(), Is.EqualTo(35f));
            Assert.That(em.GetComponent<DamageableComponent>(diver).TotalDamage.Float(), Is.Zero);
            Assert.That(em.GetComponent<UnderwaterComponent>(helmetUser).Blur, Is.False);
            Assert.That(em.GetComponent<DamageableComponent>(helmetUser).TotalDamage.Float(), Is.Zero);
            Assert.That(inventory.TryUnequip(helmetUser, "head"), Is.True);
            system.Update(1f);
            Assert.That(em.GetComponent<UnderwaterComponent>(helmetUser).Blur, Is.True);
            Assert.That(em.GetComponent<DamageableComponent>(helmetUser).TotalDamage.Float(), Is.EqualTo(35f));
            Assert.That(em.GetComponent<DamageableComponent>(other).TotalDamage.Float(), Is.Zero);
            Assert.That(em.GetComponent<FlammableComponent>(other).OnFire, Is.True);
            Assert.That(em.HasComponent<UnderwaterComponent>(other), Is.False);
            em.System<SharedTransformSystem>().SetMapCoordinates(diver, dry.MapCoords);
        });

        await pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.HasComponent<UnderwaterComponent>(diver), Is.False);
            Assert.That(em.HasComponent<InGasComponent>(diver), Is.False);
        });
        await pair.CleanReturnAsync();
    }
}
