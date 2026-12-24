// SPDX-FileCopyrightText: Cookie Cakes
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._TP.Bells.Prototypes;

[Prototype]
public sealed partial class BellTypePrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;

    [DataField] public LocId Name { get; private set; }

    [DataField] public float? StartupTime;
    [DataField] public float? HyperspaceTime;
    [DataField] public string? PriorityTag;

    [DataField(required: true)] public ResPath ShuttlePath;
}
