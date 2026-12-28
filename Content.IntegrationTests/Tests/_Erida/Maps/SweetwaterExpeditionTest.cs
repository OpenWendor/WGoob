// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._TP.Mechs;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Mech.Systems;
using System.Linq;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Hands.Components;
using Content.Shared.Mech.Components;
using Content.Shared.Nuke;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Erida.Maps;

[TestFixture]
public sealed class SweetwaterExpeditionTest
{
    [Test]
    public async Task ArtifactInterlock()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        await pair.Server.WaitAssertion(() =>
        {
            var pos = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var core = em.SpawnAttachedTo("TP14TheArtifact", pos);
            var disk = em.SpawnAttachedTo("NukeDisk", pos);
            var key = em.SpawnAttachedTo("TP14ResonanceDelaminator", pos);
            var slots = em.System<ItemSlotsSystem>();
            const string auth = SharedNukeComponent.NukeDiskSlotId;

            Assert.That(slots.TryInsert(core, auth, disk, null), Is.False);
            Assert.That(slots.TryInsert(core, "Resonance", disk, null), Is.False);
            Assert.That(slots.TryInsert(core, "Resonance", key, null));
            Assert.That(slots.TryInsert(core, auth, disk, null));
            Assert.That(slots.TryEject(core, "Resonance", null, out _), Is.False);
            Assert.That(slots.TryEject(core, auth, null, out _));
            Assert.That(slots.TryEject(core, "Resonance", null, out _));
            Assert.That(slots.TryInsert(core, auth, disk, null), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task StepfatherPilot()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var map = await pair.CreateTestMap();
        var em = pair.Server.EntMan;
        await pair.Server.WaitAssertion(() =>
        {
            var pos = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var mech = em.SpawnAttachedTo("TP14MechStepfather", pos);
            var pilot = em.SpawnAttachedTo("MobHuman", pos);
            var chassis = em.GetComponent<MechComponent>(mech);
            Assert.That(chassis.EquipmentContainer.ContainedEntities.Count, Is.EqualTo(2));
            Assert.That(em.HasComponent<GhostRoleComponent>(mech));
            Assert.That(em.GetComponent<HandsComponent>(mech).Count, Is.EqualTo(2));
            Assert.That(em.GetComponent<SiliconLawProviderComponent>(mech).Laws.Id, Is.EqualTo("TP14StepfatherLaws"));
            var whitelist = em.System<EntityWhitelistSystem>();
            Assert.That(whitelist.IsWhitelistPass(chassis.PilotWhitelist, pilot), Is.False);
            var verbs = new GetVerbsEvent<ActivationVerb>(mech, pilot, null, null, true, true, true, []);
            em.EventBus.RaiseLocalEvent(pilot, verbs);
            verbs.Verbs.Single(v => v.Text == Loc.GetString("tp-stepfather-assign")).Act!();
            Assert.That(whitelist.IsWhitelistPass(chassis.PilotWhitelist, pilot));
            Assert.That(em.System<MechSystem>().TryInsert(mech, pilot));
            Assert.That(chassis.PilotSlot.ContainedEntity, Is.EqualTo(pilot));
            var energy = chassis.Energy;
            em.System<StepfatherSystem>().Update(1f);
            Assert.That(chassis.Energy.Float(), Is.EqualTo(energy.Float() - 0.6f).Within(0.01f));
            var ripley = em.SpawnAttachedTo("MechRipley", pos);
            Assert.That(em.HasComponent<GhostRoleComponent>(ripley), Is.False);
        });
        await pair.CleanReturnAsync();
    }
}
