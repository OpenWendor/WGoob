// SPDX-FileCopyrightText: Cookie Cakes
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Shared.Maps;
using Robust.Shared.Prototypes;

namespace Content.Shared._TP.Maps.Components;

[RegisterComponent]
public sealed partial class MultiMapManagerComponent : Component
{
    [DataField]
    public Dictionary<string, ProtoId<GameMapPrototype>> Maps { get; set; } = []; // Erida edit
}
