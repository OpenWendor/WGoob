// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Chemistry.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class TriesteOilTest
{
    [Test]
    public async Task PumpAndTransferCrudeOil()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        EntityUid pump = default;
        EntityUid drum = default;
        await pair.Server.WaitAssertion(() =>
        {
            pump = em.Spawn("Pumpjack", map.MapCoords);
            drum = em.Spawn("TP14BaseOilDrum", map.MapCoords);
        });

        var rate = pair.Server.ResolveDependency<IGameTiming>().TickRate;
        await pair.RunTicksSync(2 * rate + rate / 2);
        await pair.Server.WaitAssertion(() =>
        {
            var liquids = em.System<SharedSolutionContainerSystem>();
            Assert.That(liquids.TryGetSolution(pump, "solution", out var source, out var oil), Is.True);
            Assert.That(liquids.TryGetSolution(drum, "solution", out var target, out var barrel), Is.True);
            Assert.That(oil!.MaxVolume.Float(), Is.EqualTo(960));
            Assert.That(barrel!.MaxVolume.Float(), Is.EqualTo(960));
            Assert.That(barrel.Volume.Float(), Is.Zero);
            Assert.That(liquids.GetTotalPrototypeQuantity(pump, "CrudeOil").Float(), Is.EqualTo(2));

            var sample = liquids.SplitSolution(source!.Value, 1);
            Assert.That(liquids.TryAddSolution(target!.Value, sample), Is.True);
            Assert.That(oil.Volume.Float(), Is.EqualTo(1));
            Assert.That(liquids.GetTotalPrototypeQuantity(drum, "CrudeOil").Float(), Is.EqualTo(1));
        });
        await pair.CleanReturnAsync();
    }
}
