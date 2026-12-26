// SPDX-FileCopyrightText: Cookie Cakes (DaCookieCakes)
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

// Erida start
using System.Numerics;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._TP.Power.Generation;

[RegisterComponent]
public sealed partial class StormArrayComponent : Component
{
    [DataField]
    public bool FirstAnnouncement;

    [DataField]
    public bool SecondAnnouncement;

    [DataField]
    public bool ThirdAnnouncement;

    public string? StatusMessage;

    [DataField]
    public float CoolingEfficiency = 0.8F;

    [DataField]
    public bool IsActive;

    [ViewVariables]
    public float LastCoolingRate;

    [DataField]
    public string PipeName { get; set; } = "pipe";

    [ViewVariables]
    public EntityUid? InletEnt;

    [DataField]
    public Vector2 InletPos = new(-1, 0);

    [DataField]
    public float InletRot;

    [ViewVariables]
    public EntityUid? OutletEnt;

    [DataField]
    public Vector2 OutletPos = new(1, 0);

    [DataField]
    public float OutletRot;

    [DataField]
    public EntProtoId PipePrototype = "TP14StormArrayGasPipes";
}

[Serializable, NetSerializable]
public enum StormArrayVisuals : byte
{
    Active,
}

[Serializable, NetSerializable]
public sealed partial class StormArrayDoAfterEvent : SimpleDoAfterEvent;
// Erida end
