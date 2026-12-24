// SPDX-FileCopyrightText: Cookie Cakes (DaCookieCakes)
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Server._TP.Bells.Systems;
using Content.Server._TP.Falling;
using Content.Server.Atmos.Components;
using Content.Server.Chat.Systems;
using Content.Server.Ghost;
using Content.Shared._TP.Weather;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Inventory;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Tag;
using Content.Shared.Weather;
using Robust.Server.Player;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._TP.Weather;

// Erida start
public sealed partial class TriesteWeatherSystem : EntitySystem
{
    [Dependency] private SharedWeatherSystem _weather = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private BellSystem _bells = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private SharedPoweredLightSystem _lights = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private TileSystem _tiles = default!;
    [Dependency] private ITileDefinitionManager _definitions = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;

    private static readonly ProtoId<WeatherPrototype> Rain = "Rain";
    private static readonly ProtoId<TagPrototype> Catwalk = "Catwalk";
    private static readonly EntProtoId Thunder = "TP14Thunder";
    private static readonly EntProtoId Flash = "TP14StormFlash";
    private static readonly EntProtoId Strike = "TP14StormStrike";

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<TriesteComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<MapComponent>(ent, out var map))
            return;

        EnsureComp<TriesteExposureComponent>(ent);
        EnsureComp<TriesteWeatherComponent>(ent);
        _weather.SetWeather(map.MapId, ProtoMan.Index(Rain), null);
    }

    public override void Update(float frameTime)
    {
        var maps = EntityQueryEnumerator<TriesteWeatherComponent, MapComponent, TriesteComponent>();
        while (maps.MoveNext(out var uid, out var state, out _, out _))
        {
            state.Remaining -= frameTime;
            state.Elapsed += frameTime;
            if (state.Remaining <= 0)
                Change(uid, state.Current == TriesteForecast.Rain ? Choose(state) : TriesteForecast.Rain);

            if (state.Current == TriesteForecast.Hail)
                Hail(uid, state);

            if (state.Current != TriesteForecast.Clear)
                ThunderTick(uid, state.Current == TriesteForecast.FlashStorm, frameTime);
        }
    }

    private TriesteForecast Choose(TriesteWeatherComponent state)
    {
        var hail = state.HailCount < 2 && _players.PlayerCount >= 5;
        var flash = !state.HadFlashStorm && _players.PlayerCount >= 10;
        var roll = _random.Next(5 + (hail ? 2 : 0) + (flash ? 1 : 0));
        if (roll < 2)
            return TriesteForecast.Clear;
        if (roll < 5)
            return TriesteForecast.Cloud;
        return hail && roll < 7 ? TriesteForecast.Hail : TriesteForecast.FlashStorm;
    }

    public bool Change(EntityUid uid, TriesteForecast next)
    {
        if (!HasComp<TriesteComponent>(uid) || !TryComp<MapComponent>(uid, out var map) ||
            !TryComp<TriesteWeatherComponent>(uid, out var state) || state.Current == next)
            return false;

        if (state.Current == TriesteForecast.Clear)
        {
            if (state.PreviousLight is { } color)
                SetLight(uid, color);
            else
                RemComp<MapLightComponent>(uid);
        }

        if (state.Current == TriesteForecast.FlashStorm)
            _bells.SetStormLock(uid, false);

        var previous = state.Current;
        state.Current = next;
        state.Elapsed = state.NextHail = state.NextStrike = 0;
        state.BrokenTiles = 0;
        var (weather, duration, announcement) = next switch
        {
            TriesteForecast.Clear => (null, 201f, "tp-weather-clear"),
            TriesteForecast.Cloud => ("TP14CloudStorm", 200f, "tp-weather-cloud"),
            TriesteForecast.Hail => ("Hail", 180f, "tp-weather-hail"),
            TriesteForecast.FlashStorm => ("Storm", 181f, "tp-weather-flash"),
            _ => ("Rain", _random.NextFloat(240f, 720f), "tp-weather-rain"),
        };
        if (next == TriesteForecast.Rain)
        {
            announcement = previous switch
            {
                TriesteForecast.Hail => "tp-weather-hail-end",
                TriesteForecast.Cloud => "tp-weather-cloud-end",
                TriesteForecast.FlashStorm => "tp-weather-flash-end",
                _ => announcement,
            };
        }

        state.Remaining = duration;
        _weather.SetWeather(map.MapId, weather == null ? null : ProtoMan.Index<WeatherPrototype>(weather), null);

        if (next == TriesteForecast.Clear)
        {
            state.PreviousLight = CompOrNull<MapLightComponent>(uid)?.AmbientLightColor;
            SetLight(uid, Color.FromHex("#D8B059"));
        }
        if (next == TriesteForecast.Hail)
            state.HailCount++;
        if (next == TriesteForecast.FlashStorm)
        {
            state.HadFlashStorm = true;
            _bells.SetStormLock(uid, true);
            var lights = EntityQueryEnumerator<PoweredLightComponent, TransformComponent>();
            while (lights.MoveNext(out var light, out _, out var xform))
            {
                if (xform.MapUid == uid && HasComp<TriesteComponent>(xform.GridUid))
                    _ghost.DoGhostBooEvent(light);
            }
        }

        var grids = EntityQueryEnumerator<TriesteComponent, MapGridComponent>();
        while (grids.MoveNext(out var grid, out _, out _))
        {
            if (Transform(grid).MapUid != uid)
                continue;
            _chat.DispatchStationAnnouncement(grid, Loc.GetString(announcement));
            break;
        }

        return true;
    }

    private void SetLight(EntityUid uid, Color color)
    {
        var light = EnsureComp<MapLightComponent>(uid);
        light.AmbientLightColor = color;
        Dirty(uid, light);
    }

    private void ThunderTick(EntityUid map, bool storm, float frameTime)
    {
        var markers = EntityQueryEnumerator<LightningMarkerComponent, TransformComponent>();
        while (markers.MoveNext(out _, out var marker, out var xform))
        {
            if (xform.MapUid != map || xform.GridUid is not { } grid || !HasComp<TriesteComponent>(grid) ||
                !TryComp<MapGridComponent>(grid, out var gridComp))
                continue;

            marker.NextStrike -= frameTime;
            if (marker.NextStrike > 0)
                continue;

            marker.NextStrike = storm ? 0.5f : Math.Max(0.5f, marker.ThunderFrequency + _random.NextFloat(-4f, 4f));
            for (var i = 0; i < 8; i++)
            {
                var coords = xform.Coordinates.Offset(_random.NextVector2(storm ? 50f : marker.ThunderRange));
                var tile = _maps.GetTileRef((grid, gridComp), coords);
                if (!_weather.CanWeatherAffect(grid, gridComp, tile))
                    continue;

                var effect = !storm ? Thunder : _random.Prob(0.3f) ? Strike : Flash;
                SpawnAtPosition(effect, coords);
                break;
            }
        }
    }

    private void Hail(EntityUid map, TriesteWeatherComponent state)
    {
        var strength = Math.Min(1f, state.Elapsed / 15f);
        if (state.Elapsed >= state.NextHail)
        {
            state.NextHail = state.Elapsed + 2f;
            var mobs = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
            while (mobs.MoveNext(out var uid, out var mob, out var xform))
            {
                if (xform.MapUid != map || _mobs.IsDead(uid, mob) || _containers.IsEntityOrParentInContainer(uid))
                    continue;
                if (xform.GridUid is { } grid && (!TryComp<MapGridComponent>(grid, out var comp) ||
                    HasComp<ImplicitRoofComponent>(grid) ||
                    !_weather.CanWeatherAffect(grid, comp, _maps.GetTileRef((grid, comp), xform.Coordinates))))
                    continue;

                Hit(uid, 2.5f * strength * _random.NextFloat(0.8f, 1.2f));
                if (_random.Prob(0.05f * strength))
                    Hit(uid, 10f);
            }
        }

        if (state.Elapsed < state.NextStrike)
            return;

        state.NextStrike = state.Elapsed + 1f;
        var grids = EntityQueryEnumerator<TriesteComponent, MapGridComponent>();
        while (grids.MoveNext(out var uid, out _, out var grid))
        {
            if (Transform(uid).MapUid != map || HasComp<ImplicitRoofComponent>(uid))
                continue;

            var bounds = grid.LocalAABB;
            if (bounds.IsEmpty())
                continue;

            for (var n = 0; n < MathF.Round(15 * strength); n++)
            {
                var index = new Vector2i(
                    _random.Next((int) MathF.Floor(bounds.Left), (int) MathF.Ceiling(bounds.Right)),
                    _random.Next((int) MathF.Floor(bounds.Bottom), (int) MathF.Ceiling(bounds.Top)));
                if (!_maps.TryGetTileRef(uid, grid, index, out var tile) || tile.Tile.IsEmpty ||
                    !_weather.CanWeatherAffect(uid, grid, tile))
                    continue;

                var shielded = false;
                foreach (var target in _maps.GetAnchoredEntities(uid, grid, index))
                {
                    if (TryComp<PoweredLightComponent>(target, out var light))
                        _lights.TryDestroyBulb(target, light);
                    if (!_tags.HasTag(target, Catwalk))
                        continue;

                    shielded = true;
                    _damage.TryChangeDamage(target, new DamageSpecifier { DamageDict = { ["Blunt"] = 7.5f } });
                }

                foreach (var target in _lookup.GetLocalEntitiesIntersecting(tile))
                {
                    if (TryComp<MobStateComponent>(target, out var mob) && !_mobs.IsDead(target, mob) &&
                        !_containers.IsEntityOrParentInContainer(target))
                        Hit(target, 10f);
                }

                if (!shielded && state.BrokenTiles < 10 && _definitions[tile.Tile.TypeId].ID == "Lattice" &&
                    _random.Prob(0.04f) && _tiles.DeconstructTile(tile))
                    state.BrokenTiles++;
            }
        }
    }

    private void Hit(EntityUid uid, float amount)
    {
        if (_inventory.TryGetSlotEntity(uid, "head", out var helmet))
        {
            if (HasComp<PressureProtectionComponent>(helmet))
                return;
            amount *= 0.25f;
        }

        _damage.TryChangeDamage(uid, new DamageSpecifier { DamageDict = { ["Blunt"] = amount } });
    }
}
// Erida end
