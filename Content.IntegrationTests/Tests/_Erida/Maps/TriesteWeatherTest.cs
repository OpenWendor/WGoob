// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._TP.Falling;
using Content.Server._TP.Weather;
using Content.Shared._TP.Weather;
using Content.Shared.Damage.Components;
using Content.Shared.Light.Components;
using Content.Shared.Weather;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteWeatherTest
{
    [Test]
    public async Task WeatherStaysOnTrieste()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var port = await pair.CreateTestMap();
        var other = await pair.CreateTestMap();
        await pair.Server.WaitAssertion(() =>
        {
            var em = pair.Server.EntMan;
            var weather = em.System<TriesteWeatherSystem>();
            var uid = port.MapUid;
            em.AddComponent<TriesteComponent>(uid);
            var state = em.GetComponent<TriesteWeatherComponent>(uid);
            Assert.That(em.GetComponent<WeatherComponent>(uid).Weather.ContainsKey("Rain"), Is.True);
            Assert.That(weather.Change(other.MapUid, TriesteForecast.FlashStorm), Is.False);
            Assert.That(weather.Change(uid, TriesteForecast.Clear), Is.True);
            Assert.That(em.HasComponent<MapLightComponent>(uid), Is.True);
            Assert.That(weather.Change(uid, TriesteForecast.Cloud), Is.True);
            Assert.That(em.GetComponent<WeatherComponent>(uid).Weather.ContainsKey("TP14CloudStorm"), Is.True);
            var exposed = em.Spawn("MobHuman", port.MapCoords);
            var safe = em.Spawn("MobHuman", other.MapCoords);
            Assert.That(weather.Change(uid, TriesteForecast.Hail), Is.True);
            weather.Update(15f);
            var health = em.GetComponent<DamageableComponent>(exposed);
            Assert.That(health.TotalDamage.Float(), Is.Zero);
            em.RemoveComponent<ImplicitRoofComponent>(port.Grid.Owner);
            em.RemoveComponent<ImplicitRoofComponent>(other.Grid.Owner);
            weather.Update(2f);
            Assert.That(health.TotalDamage.Float(), Is.Positive);
            var before = health.TotalDamage;
            var cover = em.Spawn("RoofMarker", port.MapCoords);
            em.EnsureComponent<BlockWeatherComponent>(cover);
            weather.Update(2f);
            Assert.That(health.TotalDamage, Is.EqualTo(before));
            Assert.That(em.GetComponent<DamageableComponent>(safe).TotalDamage.Float(), Is.Zero);
            Assert.That(weather.Change(uid, TriesteForecast.FlashStorm), Is.True);
            weather.Update(181f);
            Assert.That(state.Current, Is.EqualTo(TriesteForecast.Rain));
            Assert.That(em.HasComponent<TriesteExposureComponent>(other.MapUid), Is.False);
            Assert.That(em.HasComponent<WeatherComponent>(other.MapUid), Is.False);
        });
        await pair.CleanReturnAsync();
    }
}
