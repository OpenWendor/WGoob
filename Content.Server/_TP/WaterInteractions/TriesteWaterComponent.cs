// SPDX-FileCopyrightText: Cookie Cakes, Pixeltheaertist
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Shared.Damage;

namespace Content.Server._TP.WaterInteractions;

// Erida start
[RegisterComponent]
public sealed partial class TriesteWaterComponent : Component
{
    [DataField] public float DefaultMoles;
    [DataField] public Dictionary<Vector2i, float> Tiles = [];
    [DataField] public HashSet<Vector2i> ImmutableTiles = [];
    [DataField] public bool AtmosphericMode;
    public float Elapsed;
    public float FlowElapsed;
    public bool FlowInitialized;
    public HashSet<Vector2i> FlowTiles = [];
    public HashSet<Vector2i> NextTiles = [];

    public void SetMoles(Vector2i tile, float moles)
    {
        Tiles[tile] = moles;
        FlowTiles.Add(tile);
    }

    public float MolesAt(Vector2i tile) => Tiles.TryGetValue(tile, out var amount) ? amount : DefaultMoles;
}

[RegisterComponent]
public sealed partial class AbyssalSuitComponent : Component;

[RegisterComponent]
public sealed partial class AbyssalProtectedComponent : Component;

[RegisterComponent]
public sealed partial class AirtightHelmetComponent : Component;

[RegisterComponent]
public sealed partial class WaterBlockerComponent : Component;

[RegisterComponent]
public sealed partial class InGasComponent : Component
{
    [DataField] public float CrushDepth = 1000f;
    [DataField] public bool DamagedByGas;
    [DataField] public float GasThreshold = 0.1f;
    [DataField] public DamageSpecifier Damage = new();
    [DataField] public float MaxDamage = 200;
}
// Erida end
