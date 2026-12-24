// SPDX-FileCopyrightText: Cookie Cakes
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Shared._TP.Bells.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._TP.Bells.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class BellConsoleComponent : Component
{
    [DataField(required: true)]
    public ProtoId<BellTypePrototype> BellType;
}
