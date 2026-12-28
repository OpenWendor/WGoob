// SPDX-FileCopyrightText: 2026 Erida contributors
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._TP.WaterInteractions;
using Content.Server.Mech.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Station.Components;
using Content.Shared.Verbs;
using Content.Shared.Alert;
using Content.Shared.Mech.Components;
using Content.Shared.Movement.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._TP.Mechs;

public sealed class StepfatherSystem : EntitySystem
{
    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly MechSystem _mechs = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;

    private static readonly ProtoId<AlertPrototype> Battery = "SiliconBattery";
    private static readonly ProtoId<AlertPrototype> NoBattery = "SiliconBatteryNone";

    public override void Initialize()
    {
        SubscribeLocalEvent<StepfatherComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<HumanoidAppearanceComponent, GetVerbsEvent<ActivationVerb>>(OnPilotVerb);
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawn);
    }

    private void OnPlayerSpawn(PlayerSpawnCompleteEvent args)
    {
        if (args.JobId != "SalvageSpecialist" || !TryComp<StationDataComponent>(args.Station, out var station))
            return;

        foreach (var grid in station.Grids)
        {
            if (!TryComp<TriesteWaterComponent>(grid, out var water) || !water.AtmosphericMode)
                continue;

            EnsureComp<StepfatherPilotComponent>(args.Mob);
            return;
        }
    }

    private void OnPilotVerb(EntityUid uid, HumanoidAppearanceComponent component, GetVerbsEvent<ActivationVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !HasComp<StepfatherComponent>(args.User))
            return;

        var pilot = HasComp<StepfatherPilotComponent>(uid);
        args.Verbs.Add(new ActivationVerb
        {
            Text = Loc.GetString(pilot ? "tp-stepfather-revoke" : "tp-stepfather-assign"),
            Act = () =>
            {
                if (pilot)
                    RemComp<StepfatherPilotComponent>(uid);
                else
                    EnsureComp<StepfatherPilotComponent>(uid);
            },
        });
    }

    private void OnRefreshSpeed(EntityUid uid, StepfatherComponent component, RefreshMovementSpeedModifiersEvent args)
    {
        if (component.LowPower)
            args.ModifySpeed(0.5f);
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<StepfatherComponent, MechComponent>();
        while (query.MoveNext(out var uid, out var ai, out var mech))
        {
            ai.Elapsed += frameTime;
            if (ai.Elapsed < 1f)
                continue;

            ai.Elapsed -= 1f;
            if (mech.BatterySlot.ContainedEntity == null || mech.MaxEnergy <= 0)
            {
                _alerts.ShowAlert(uid, NoBattery);
                continue;
            }

            if (mech.Energy > 0)
                _mechs.TryChangeEnergy(uid, -MathF.Min(ai.IdleDraw, mech.Energy.Float()), mech);

            var charge = Math.Clamp(mech.Energy.Float() / mech.MaxEnergy.Float(), 0f, 1f);
            _alerts.ShowAlert(uid, Battery, (short) MathF.Ceiling(charge * 10f));
            var lowPower = charge <= 0.1f;
            if (ai.LowPower == lowPower)
                continue;

            ai.LowPower = lowPower;
            _movement.RefreshMovementSpeedModifiers(uid);
        }
    }
}
