// SPDX-FileCopyrightText: Cookie Cakes
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Shared._TP.Bells.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._TP.Bells.Components;

[RegisterComponent]
public sealed partial class BellPortComponent : Component
{
    [DataField(required: true)]
    public ProtoId<BellTypePrototype> BellType;

    [DataField]
    public string PortName = string.Empty;

    [DataField]
    public bool StormShelter;
}
