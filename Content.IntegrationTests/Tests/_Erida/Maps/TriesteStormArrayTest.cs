// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._TP.Falling;
using Content.Server.Atmos.Piping.Components;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Server.Power.Components;
using Content.Shared._TP.Power.Generation;
using Content.Shared.Atmos;
using Content.Shared.DoAfter;
using Content.Shared.Electrocution;
using Content.Shared.Explosion.Components;
using Content.Shared.Temperature.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteStormArrayTest
{
    [Test]
    public async Task PowerAndCoolingStayOnTrieste()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var other = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        EntityUid generator = default;
        await pair.Server.WaitAssertion(() =>
        {
            em.AddComponent<TriesteComponent>(map.MapUid);
            var maps = em.System<SharedMapSystem>();
            foreach (var x in new[] { -1, 1 })
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);

            var user = em.Spawn("MobHuman", map.MapCoords);
            var foreign = em.Spawn("TP14StormArray", other.MapCoords);
            generator = em.Spawn("TP14StormArray", map.MapCoords);
            foreach (var uid in new[] { foreign, generator })
            {
                Assert.That(em.GetComponent<PowerSupplierComponent>(uid).Enabled, Is.False);
                Start(em, uid, user);
                var tick = new AtmosDeviceUpdateEvent(1f, null, null);
                em.EventBus.RaiseLocalEvent(uid, ref tick);
            }

            Assert.That(em.GetComponent<StormArrayComponent>(foreign).InletEnt, Is.Null);
            Assert.That(em.GetComponent<PowerSupplierComponent>(foreign).Enabled, Is.False);
            var supplier = em.GetComponent<PowerSupplierComponent>(generator);
            Assert.That(supplier.Enabled, Is.True);
            Assert.That(supplier.MaxSupply, Is.EqualTo(175000));
            Assert.That(em.GetComponent<ElectrifiedComponent>(generator).Enabled, Is.True);
            Assert.That(em.GetComponent<TemperatureComponent>(generator).CurrentTemperature, Is.GreaterThan(243.15f));
        });

        await pair.RunTicksSync(5);
        await pair.Server.WaitAssertion(() =>
        {
            var comp = em.GetComponent<StormArrayComponent>(generator);
            var nodes = em.System<NodeContainerSystem>();
            Assert.That(nodes.TryGetNode<PipeNode>(comp.InletEnt!.Value, "pipe", out var inlet), Is.True);
            Assert.That(nodes.TryGetNode<PipeNode>(comp.OutletEnt!.Value, "pipe", out var outlet), Is.True);
            inlet!.Air.Temperature = 150f;
            inlet.Air.SetMoles(Gas.Nitrogen, 500f);
            var temp = em.GetComponent<TemperatureComponent>(generator);
            var before = temp.CurrentTemperature;
            var tick = new AtmosDeviceUpdateEvent(1f, null, null);
            em.EventBus.RaiseLocalEvent(generator, ref tick);
            Assert.That(temp.CurrentTemperature, Is.LessThan(before));
            Assert.That(comp.LastCoolingRate, Is.Positive);
            Assert.That(outlet!.Air.Temperature, Is.GreaterThan(150f));
            Assert.That(inlet.Air.TotalMoles + outlet.Air.TotalMoles, Is.EqualTo(500f).Within(0.001f));

            outlet.Air.SetMoles(Gas.Nitrogen, 1000f);
            Assert.That(outlet.Air.Pressure, Is.GreaterThan(inlet.Air.Pressure));
            before = temp.CurrentTemperature;
            em.EventBus.RaiseLocalEvent(generator, ref tick);
            Assert.That(comp.LastCoolingRate, Is.Zero);
            Assert.That(temp.CurrentTemperature, Is.GreaterThan(before));

            var transform = em.System<SharedTransformSystem>();
            transform.SetMapCoordinates(map.Grid.Owner, new MapCoordinates(20, 20, other.MapId));
            Assert.That(em.GetComponent<TransformComponent>(generator).MapUid, Is.EqualTo(other.MapUid));
            Assert.That(comp.IsActive, Is.False);
            Assert.That(comp.InletEnt, Is.Null);
            Assert.That(comp.OutletEnt, Is.Null);
            Assert.That(em.GetComponent<PowerSupplierComponent>(generator).Enabled, Is.False);
            Assert.That(em.GetComponent<ElectrifiedComponent>(generator).Enabled, Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task MissingFloorStopsCoolingButNotOverheating()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        await pair.Server.WaitAssertion(() =>
        {
            var em = pair.Server.EntMan;
            em.AddComponent<TriesteComponent>(map.MapUid);
            var uid = em.Spawn("TP14StormArray", map.MapCoords);
            Start(em, uid, em.Spawn("MobHuman", map.MapCoords));
            var array = em.GetComponent<StormArrayComponent>(uid);
            var temp = em.GetComponent<TemperatureComponent>(uid);
            var explosive = em.GetComponent<ExplosiveComponent>(uid);
            Assert.That(em.HasComponent<TemperatureDamageComponent>(uid), Is.False);
            var tick = new AtmosDeviceUpdateEvent(1f, null, null);
            foreach (var threshold in new[] { 411, 822, 1233, 1644 })
            {
                temp.CurrentTemperature = threshold - 1f;
                Assert.That(explosive.Exploded, Is.False);
                em.EventBus.RaiseLocalEvent(uid, ref tick);
                Assert.That(array.InletEnt, Is.Null);
                Assert.That(array.OutletEnt, Is.Null);
                Assert.That(array.FirstAnnouncement, Is.True);
                Assert.That(array.SecondAnnouncement, Is.EqualTo(threshold >= 822));
                Assert.That(array.ThirdAnnouncement, Is.EqualTo(threshold >= 1233));
                Assert.That(explosive.Exploded, Is.EqualTo(threshold == 1644));
            }
        });
        await pair.CleanReturnAsync();
    }

    private static void Start(IEntityManager em, EntityUid uid, EntityUid user)
    {
        var start = new StormArrayDoAfterEvent();
        var args = new DoAfterArgs(em, user, 10f, start, uid, uid);
        start.DoAfter = new Content.Shared.DoAfter.DoAfter(0, args, TimeSpan.Zero);
        em.EventBus.RaiseLocalEvent(uid, start);
    }
}
