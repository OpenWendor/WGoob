// SPDX-FileCopyrightText: Cookie Cakes
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Shared._TP.Bells.Prototypes;
using Content.Shared.Shuttles.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._TP.Bells.Components;

// Erida start
[RegisterComponent]
public sealed partial class BellComponent : Component
{
    public ProtoId<BellTypePrototype> BellType;
    public EntityUid Upper;
    public EntityUid Lower;
    public EntityUid? StagingMap;
    public bool Locked;
    public bool StormLocked;
    public float RecallDelay;
    public FTLState? LastState;
}
// Erida end
