// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Server._TP.Mechs;

[RegisterComponent]
public sealed partial class StepfatherComponent : Component
{
    [DataField] public float IdleDraw = 0.6f;
    public float Elapsed;
    public bool LowPower;
}
