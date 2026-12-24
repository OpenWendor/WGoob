// SPDX-FileCopyrightText: Cookie Cakes (DaCookieCakes)
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._TP.Ladder;

[Serializable, NetSerializable]
public sealed partial class LadderDoAfterEvent : SimpleDoAfterEvent;
