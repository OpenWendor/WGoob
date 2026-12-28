// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Containers.ItemSlots;
using Content.Shared.Nuke;
using Robust.Shared.Containers;

namespace Content.Server._TP.Artifact;

public sealed class ResonanceInterlockSystem : EntitySystem
{
    [Dependency] private readonly ItemSlotsSystem _slots = default!;

    private const string Resonance = "Resonance";

    public override void Initialize()
    {
        SubscribeLocalEvent<ResonanceInterlockComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<ResonanceInterlockComponent, EntRemovedFromContainerMessage>(OnRemoved);
    }

    private void OnInserted(EntityUid uid, ResonanceInterlockComponent component, EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == Resonance)
            _slots.SetLock(uid, SharedNukeComponent.NukeDiskSlotId, false);
        else if (args.Container.ID == SharedNukeComponent.NukeDiskSlotId)
            _slots.SetLock(uid, Resonance, true);
    }

    private void OnRemoved(EntityUid uid, ResonanceInterlockComponent component, EntRemovedFromContainerMessage args)
    {
        if (TerminatingOrDeleted(uid))
            return;

        if (args.Container.ID == Resonance)
            _slots.SetLock(uid, SharedNukeComponent.NukeDiskSlotId, true);
        else if (args.Container.ID == SharedNukeComponent.NukeDiskSlotId)
            _slots.SetLock(uid, Resonance, false);
    }
}
