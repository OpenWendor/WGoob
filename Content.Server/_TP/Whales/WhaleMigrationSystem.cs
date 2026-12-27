// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Server._TP.WaterInteractions;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Popups;
using Content.Shared.Atmos;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Server.Player;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._TP.Whales;

public sealed partial class WhaleMigrationSystem : EntitySystem
{
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private PopupSystem _popup = default!;

    private const float Interval = 0.2f;
    private const float Radius = 6f;
    private const float BiteRadius = 1.5f;
    private const float Bitten = -1f;
    private const float EscapeTime = 4f;
    private const float Speed = 0.7f;
    private static readonly EntProtoId Whale = "TP14DeathWhale";
    private readonly HashSet<Entity<MobStateComponent>> _nearby = [];
    private readonly Dictionary<EntityUid, Vector2> _targets = [];
    private readonly List<EntityUid> _escaped = [];

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<WhaleMigrationComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnShutdown(Entity<WhaleMigrationComponent> ent, ref ComponentShutdown args)
    {
        End(ent.Comp);
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<WhaleMigrationComponent, TriesteWaterComponent, MapGridComponent>();
        while (query.MoveNext(out var grid, out var migration, out var water, out var mapGrid))
        {
            if (migration.Finished)
                continue;

            if (!water.AtmosphericMode)
            {
                if (migration.Whales.Count > 0)
                    End(migration);
                continue;
            }

            if (migration.Whales.Count == 0)
            {
                migration.Delay ??= _random.Next(600, 1501);
                migration.Delay -= frameTime;
                if (migration.Delay > 0 || _players.PlayerCount < migration.MinimumPlayers)
                    continue;

                Start(grid, migration, mapGrid);
                continue;
            }

            migration.Elapsed += frameTime;
            if (migration.Elapsed >= migration.Duration)
            {
                End(migration);
                continue;
            }

            migration.Accumulator += frameTime;
            if (migration.Accumulator < Interval)
                continue;

            migration.Accumulator %= Interval;
            Tick(grid, migration, mapGrid);
        }
    }

    private bool InOcean(EntityUid grid, MapGridComponent mapGrid, Vector2 position)
    {
        var tile = _maps.LocalToTile(grid, mapGrid, new EntityCoordinates(grid, position));
        return _atmos.GetTileMixture((grid, null, null), null, tile)?.GetMoles(Gas.Water) > 150f;
    }

    private void Start(EntityUid grid, WhaleMigrationComponent migration, MapGridComponent mapGrid)
    {
        var locations = new List<Vector2>();
        var query = EntityQueryEnumerator<DeathWhaleSpawnLocationComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var xform))
        {
            if (xform.ParentUid == grid && InOcean(grid, mapGrid, xform.LocalPosition))
                locations.Add(xform.LocalPosition);
        }

        _random.Shuffle(locations);
        foreach (var position in locations)
        {
            var whale = SpawnAttachedTo(Whale, new EntityCoordinates(grid, position));
            migration.Whales.Add(whale, _random.NextAngle().ToWorldVec());
            if (migration.Whales.Count == 5)
                break;
        }

        if (migration.Whales.Count == 0)
            migration.Finished = true;
    }

    private void End(WhaleMigrationComponent migration)
    {
        migration.Finished = true;
        foreach (var whale in migration.Whales.Keys)
        {
            if (!TerminatingOrDeleted(whale))
                QueueDel(whale);
        }

        migration.Whales.Clear();
        migration.Caught.Clear();
        _nearby.Clear();
        _targets.Clear();
        _escaped.Clear();
    }

    private void Tick(EntityUid grid, WhaleMigrationComponent migration, MapGridComponent mapGrid)
    {
        _targets.Clear();
        foreach (var (whale, direction) in migration.Whales)
        {
            if (TerminatingOrDeleted(whale))
                continue;

            var xform = Transform(whale);
            var next = xform.LocalPosition + direction * (Speed * Interval);
            if (xform.ParentUid != grid)
                continue;

            if (InOcean(grid, mapGrid, next))
                _transform.SetLocalPosition(whale, next, xform);
            else
                migration.Whales[whale] = _random.NextAngle().ToWorldVec();

            var origin = _transform.GetMapCoordinates(whale, xform);
            _nearby.Clear();
            _lookup.GetEntitiesInRange(origin, Radius, _nearby, LookupFlags.Uncontained);
            foreach (var (uid, mob) in _nearby)
            {
                var target = Transform(uid);
                if (target.ParentUid != grid || target.Anchored || _mobs.IsDead(uid, mob) ||
                    HasComp<AbyssalProtectedComponent>(uid))
                    continue;

                var delta = xform.LocalPosition - target.LocalPosition;
                if (delta.LengthSquared() > Radius * Radius ||
                    _targets.TryGetValue(uid, out var closer) && closer.LengthSquared() <= delta.LengthSquared() ||
                    !InOcean(grid, mapGrid, target.LocalPosition) ||
                    !_interaction.InRangeUnobstructed(origin, uid, Radius))
                    continue;

                _targets[uid] = delta;
            }
        }

        _escaped.Clear();
        foreach (var uid in migration.Caught.Keys)
        {
            if (!_targets.ContainsKey(uid))
                _escaped.Add(uid);
        }

        foreach (var uid in _escaped)
            migration.Caught.Remove(uid);

        var rotation = _transform.GetWorldRotation(grid);
        foreach (var (uid, delta) in _targets)
        {
            if (!TryComp<PhysicsComponent>(uid, out var body))
                continue;

            if (!migration.Caught.TryGetValue(uid, out var since))
            {
                migration.Caught.Add(uid, migration.Elapsed);
                _popup.PopupEntity(Loc.GetString("tp-whale-pull"), uid, uid, PopupType.LargeCaution);
                continue;
            }

            if (since == Bitten)
                continue;

            var distance = delta.Length();
            var inward = rotation.RotateVec(distance > 0.01f ? delta / distance : Vector2.UnitX);
            if (migration.Elapsed - since >= EscapeTime && distance <= BiteRadius)
            {
                migration.Caught[uid] = Bitten;
                _physics.ApplyLinearImpulse(uid, -inward * (4f * body.Mass), body: body);
                _damage.TryChangeDamage(uid, new DamageSpecifier { DamageDict = { ["Blunt"] = 30 } });
                continue;
            }

            if (distance > 0.1f)
            {
                var pull = Math.Clamp(1.5f - Vector2.Dot(body.LinearVelocity, inward), 0f, 0.45f);
                _physics.ApplyLinearImpulse(uid, inward * (pull * body.Mass), body: body);
            }
        }
    }
}
