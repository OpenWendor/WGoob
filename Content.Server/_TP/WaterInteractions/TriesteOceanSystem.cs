// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Chemistry.EntitySystems;

namespace Content.Server._TP.WaterInteractions;

// Erida start
[RegisterComponent]
public sealed partial class TriesteOceanComponent : Component;

[RegisterComponent]
public sealed partial class TriesteOceanRefillComponent : Component
{
    [DataField]
    public float Elapsed;
}

public sealed partial class TriesteOceanSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _liquids = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TriesteOceanComponent, SolutionContainerChangedEvent>(OnSolutionChanged);
    }

    private void OnSolutionChanged(Entity<TriesteOceanComponent> ent, ref SolutionContainerChangedEvent args)
    {
        if (args.SolutionId != "pool" || TerminatingOrDeleted(ent))
            return;

        if (args.Solution.AvailableVolume > 0)
            EnsureComp<TriesteOceanRefillComponent>(ent);
        else
            RemCompDeferred<TriesteOceanRefillComponent>(ent);
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<TriesteOceanRefillComponent, TriesteOceanComponent>();
        while (query.MoveNext(out var uid, out var timer, out _))
        {
            timer.Elapsed += frameTime;
            if (timer.Elapsed < 1f)
                continue;

            if (!_liquids.TryGetSolution(uid, "pool", out var pool))
            {
                RemCompDeferred<TriesteOceanRefillComponent>(uid);
                continue;
            }

            var seconds = (int) timer.Elapsed;
            timer.Elapsed -= seconds;
            _liquids.TryAddReagent(pool.Value, "SeaWater", 50 * seconds);
        }
    }
}
// Erida end
