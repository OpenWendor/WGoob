// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;

namespace Content.Server._TP.Whales;

[RegisterComponent]
public sealed partial class WhaleMigrationComponent : Component
{
    [DataField] public int MinimumPlayers = 5;
    [DataField] public float Duration = 120f;
    public float? Delay;
    public float Elapsed;
    public float Accumulator;
    public bool Finished;
    public readonly Dictionary<EntityUid, Vector2> Whales = new();
    public readonly Dictionary<EntityUid, float> Caught = new();
}

[RegisterComponent]
public sealed partial class DeathWhaleSpawnLocationComponent : Component;
