// SPDX-FileCopyrightText: Cookie Cakes, Pixeltheaertist
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Robust.Shared.GameStates;

namespace Content.Shared._TP.WaterInteractions;

// Erida start
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class UnderwaterComponent : Component
{
    public int Seconds;
    [AutoNetworkedField] public bool Blur;
    [AutoNetworkedField] public bool Rumble;
}
// Erida end
