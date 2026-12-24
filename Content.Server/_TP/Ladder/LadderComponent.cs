// SPDX-FileCopyrightText: Cookie Cakes (DaCookieCakes)
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

namespace Content.Server._TP.Ladder;

[RegisterComponent]
public sealed partial class LadderComponent : Component
{
    // Erida start
    [DataField(required: true)]
    public string ThisSide = default!;

    [DataField(required: true)]
    public string TargetSide = default!;
    // Erida end
}
