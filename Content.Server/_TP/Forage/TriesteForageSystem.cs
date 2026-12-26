// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Shared._TP.Forage;
using Content.Shared.Interaction;
using Robust.Shared.Prototypes;

namespace Content.Server._TP.Forage;

// Erida start
[RegisterComponent]
public sealed partial class TriesteForageComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Produce;

    [DataField]
    public TimeSpan RegrowTime = TimeSpan.FromMinutes(5);
}

[RegisterComponent]
public sealed partial class TriesteRegrowingComponent : Component
{
    [DataField]
    public TimeSpan Remaining;
}

public sealed partial class TriesteForageSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TriesteForageComponent, ActivateInWorldEvent>(OnActivate);
    }

    private void OnActivate(Entity<TriesteForageComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex ||
            TryComp<TriesteRegrowingComponent>(ent, out var timer) && timer.Remaining > TimeSpan.Zero)
            return;

        args.Handled = true;
        EnsureComp<TriesteRegrowingComponent>(ent).Remaining = ent.Comp.RegrowTime;
        _appearance.SetData(ent, ForageVisuals.Regrowing, true);
        SpawnNextToOrDrop(ent.Comp.Produce, ent);
    }

    public override void Update(float frameTime)
    {
        var elapsed = TimeSpan.FromSeconds(frameTime);
        var plants = EntityQueryEnumerator<TriesteRegrowingComponent>();
        while (plants.MoveNext(out var uid, out var timer))
        {
            timer.Remaining -= elapsed;
            if (timer.Remaining > TimeSpan.Zero)
                continue;

            RemCompDeferred<TriesteRegrowingComponent>(uid);
            _appearance.SetData(uid, ForageVisuals.Regrowing, false);
        }
    }
}
// Erida end
