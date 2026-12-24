// SPDX-FileCopyrightText: Cookie Cakes (DaCookieCakes)
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

namespace Content.Server._TP.Weather;

// Erida start
public enum TriesteForecast : byte
{
    Rain,
    Clear,
    Cloud,
    Hail,
    FlashStorm,
}

[RegisterComponent]
public sealed partial class TriesteWeatherComponent : Component
{
    public TriesteForecast Current;
    public float Remaining = 900f;
    public float Elapsed;
    public float NextHail;
    public float NextStrike;
    public int BrokenTiles;
    public int HailCount;
    public bool HadFlashStorm;
    public Color? PreviousLight;
}

[RegisterComponent]
public sealed partial class LightningMarkerComponent : Component
{
    [DataField] public float NextStrike = 8f;
    [DataField] public float ThunderFrequency = 8f;
    [DataField] public float ThunderRange = 70f;
}
// Erida end
