// SPDX-FileCopyrightText: Cookie Cakes (DaCookieCakes)
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

// Erida start
using System.Diagnostics.CodeAnalysis;
using Content.Server.Atmos.EntitySystems;
using Content.Server._TP.Falling;
using Content.Server.Atmos.Piping.Components;
using Content.Server.Explosion.EntitySystems;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Server.Power.Components;
using Content.Server.Radio.EntitySystems;
using Content.Shared._TP.Power.Generation;
using Content.Shared.Atmos;
using Content.Shared.Audio;
using Content.Shared.DoAfter;
using Content.Shared.Electrocution;
using Content.Shared.Examine;
using Content.Shared.Popups;
using Content.Shared.Temperature.Components;
using Content.Shared.Temperature.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._TP.Power.Generation;

public sealed partial class StormArraySystem : EntitySystem
{
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private SharedAmbientSoundSystem _audio = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private NodeContainerSystem _nodeContainer = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private SharedTemperatureSystem _temperature = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StormArrayComponent, AtmosDeviceUpdateEvent>(OnAtmosUpdate);
        SubscribeLocalEvent<StormArrayComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<StormArrayComponent, GetVerbsEvent<ActivationVerb>>(OnVerbActivation);
        SubscribeLocalEvent<StormArrayComponent, StormArrayDoAfterEvent>(OnStormArrayEnabled);
        SubscribeLocalEvent<StormArrayComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<StormArrayComponent, MapUidChangedEvent>(OnMapChanged);
        SubscribeLocalEvent<StormArrayComponent, AnchorStateChangedEvent>(OnAnchorChanged);
        SubscribeLocalEvent<StormArrayComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnMapInit(Entity<StormArrayComponent> ent, ref MapInitEvent args)
    {
        _meta.AddFlag(ent, MetaDataFlags.ExtraTransformEvents);
        SetActive(ent, ent.Comp.IsActive && OnTrieste(ent));
    }

    private void OnMapChanged(Entity<StormArrayComponent> ent, ref MapUidChangedEvent args)
    {
        if (!HasComp<TriesteComponent>(args.NewMap))
            Stop(ent);
    }

    private void OnAnchorChanged(Entity<StormArrayComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored)
            Stop(ent);
    }

    private void OnShutdown(Entity<StormArrayComponent> ent, ref ComponentShutdown args)
    {
        _meta.RemoveFlag(ent, MetaDataFlags.ExtraTransformEvents);
        if (!TerminatingOrDeleted(ent))
            Stop(ent);
        else
            RemovePipes(ent.Comp);
    }

    private void Stop(Entity<StormArrayComponent> ent)
    {
        if (ent.Comp.IsActive)
            SetActive(ent, false);

        ent.Comp.LastCoolingRate = 0;
        ent.Comp.StatusMessage = null;
        RemovePipes(ent.Comp);
    }

    private void RemovePipes(StormArrayComponent comp)
    {
        QueueDel(comp.InletEnt);
        QueueDel(comp.OutletEnt);
        comp.InletEnt = null;
        comp.OutletEnt = null;
    }

    private void OnVerbActivation(Entity<StormArrayComponent> ent, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        if (ent.Comp.IsActive || !OnTrieste(ent))
            return;

        var user = args.User;
        var verb = new ActivationVerb
        {
            Act = () => HandleEnabling(ent, user),
            Text = Loc.GetString("storm-array-verb-enable"),
            Message = Loc.GetString("storm-array-verb-enabling"),
        };

        args.Verbs.Add(verb);
    }

    private void HandleEnabling(Entity<StormArrayComponent> ent, EntityUid user)
    {
        _popup.PopupEntity(Loc.GetString("storm-array-message-enabling"), ent.Owner, user, PopupType.LargeCaution);

        var doAfter = new DoAfterArgs(EntityManager,
            user,
            TimeSpan.FromSeconds(10),
            new StormArrayDoAfterEvent(),
            ent.Owner,
            ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnStormArrayEnabled(Entity<StormArrayComponent> ent, ref StormArrayDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || ent.Comp.IsActive || !OnTrieste(ent))
            return;

        args.Handled = true;
        SetActive(ent, true);

        _popup.PopupEntity(Loc.GetString("storm-array-message-enabled"), args.User, args.User, PopupType.LargeCaution);
        _radio.SendRadioMessage(ent.Owner, Loc.GetString("storm-array-alert-enabled"), "Engineering", ent.Owner);
    }

    private void SetActive(Entity<StormArrayComponent> ent, bool active)
    {
        ent.Comp.IsActive = active;
        _appearance.SetData(ent.Owner, StormArrayVisuals.Active, active);
        _audio.SetAmbience(ent, active);
        if (TryComp<PowerSupplierComponent>(ent, out var supplier))
            supplier.Enabled = active;

        if (TryComp<ElectrifiedComponent>(ent, out var electrified) && electrified.Enabled != active)
        {
            electrified.Enabled = active;
            Dirty(ent.Owner, electrified);
        }
    }

    private void OnExamined(Entity<StormArrayComponent> ent, ref ExaminedEvent args)
    {
        if (!TryComp<TemperatureComponent>(ent, out var temp))
            return;

        var comp = ent.Comp;

        if (!comp.IsActive)
        {
            args.PushMarkup(Loc.GetString("storm-array-examine-disabled"));
            return;
        }

        var tempK = temp.CurrentTemperature;
        var tempC = tempK - 273.15f;
        args.PushMarkup(Loc.GetString("storm-array-examine-temperature",
            ("tempK", tempK.ToString("F1")),
            ("tempC", tempC.ToString("F1"))));

        if (!string.IsNullOrEmpty(comp.StatusMessage))
        {
            args.PushMarkup(Loc.GetString("storm-array-examine-status",
                ("status", comp.StatusMessage)));
        }

        if (comp.LastCoolingRate > 0)
        {
            args.PushMarkup(Loc.GetString("storm-array-examine-cooling",
                ("rate", (comp.LastCoolingRate / 1000).ToString("F1"))));
        }
    }

    private bool OnTrieste(EntityUid uid)
    {
        var xform = Transform(uid);
        return xform.Anchored && HasComp<TriesteComponent>(xform.MapUid);
    }

    private void OnAtmosUpdate(Entity<StormArrayComponent> ent, ref AtmosDeviceUpdateEvent args)
    {
        if (args.dt <= 0 || !OnTrieste(ent) || !TryComp<TemperatureComponent>(ent, out var temp))
            return;

        var comp = ent.Comp;
        var connected = GetPipes(ent, comp, out var inlet, out var outlet);
        if (!comp.IsActive)
            return;

        var air = _atmosphere.GetTileMixture((ent.Owner, Transform(ent)), true);
        if (air is { Temperature: < 500 })
            _atmosphere.AddHeat(air, MathF.Min(5f * args.dt, (500f - air.Temperature) * _atmosphere.GetHeatCapacity(air, true)));

        var capacity = _temperature.GetHeatCapacity(ent, temp);
        _temperature.ChangeHeat(ent, 1.65f * capacity * args.dt, true, temp);
        comp.LastCoolingRate = 0;
        comp.StatusMessage = connected
            ? Cool(ent, temp, capacity, inlet!.Air, outlet!.Air, args.dt)
            : Loc.GetString("storm-array-status-no-coolant");

        var kelvin = temp.CurrentTemperature;
        Warn(ent, kelvin, 411, 202, "storm-array-alert-1", ref comp.FirstAnnouncement);
        Warn(ent, kelvin, 822, 411, "storm-array-alert-2", ref comp.SecondAnnouncement);
        Warn(ent, kelvin, 1233, 822, "storm-array-alert-3", ref comp.ThirdAnnouncement);
        if (kelvin >= 1644)
            _explosion.TriggerExplosive(ent);
    }

    private void Warn(EntityUid uid, float temperature, float threshold, float reset, string message, ref bool sent)
    {
        if (temperature < reset)
            sent = false;
        if (sent || temperature < threshold)
            return;

        sent = true;
        _radio.SendRadioMessage(uid, Loc.GetString(message), "Engineering", uid);
    }

    private string Cool(Entity<StormArrayComponent> ent, TemperatureComponent temp, float capacity,
        GasMixture inlet, GasMixture outlet, float dt)
    {
        if (inlet.TotalMoles <= 0)
            return Loc.GetString("storm-array-status-no-coolant");

        var denominator = inlet.Temperature * outlet.Volume + outlet.Temperature * inlet.Volume;
        if (denominator <= 0 || inlet.Pressure <= outlet.Pressure)
            return Loc.GetString("storm-array-status-no-flow");

        var amount = inlet.TotalMoles - (inlet.TotalMoles + outlet.TotalMoles) * outlet.Temperature * inlet.Volume / denominator;
        if (amount <= 0)
            return Loc.GetString("storm-array-status-no-flow");

        var gas = inlet.Remove(amount);
        var gasCapacity = _atmosphere.GetHeatCapacity(gas, true);
        var delta = temp.CurrentTemperature - gas.Temperature;
        if (delta <= 0 || gasCapacity <= 0)
        {
            var status = Loc.GetString("storm-array-status-warmer-coolant",
                ("temp1", gas.Temperature.ToString("F1")),
                ("temp2", temp.CurrentTemperature.ToString("F1")));
            _atmosphere.Merge(outlet, gas);
            return status;
        }

        var equilibrium = delta * capacity * gasCapacity / (capacity + gasCapacity);
        var heat = MathF.Min(equilibrium, 50000f * dt) * ent.Comp.CoolingEfficiency;
        _temperature.ChangeHeat(ent, -heat, true, temp);
        _atmosphere.AddHeat(gas, heat);
        ent.Comp.LastCoolingRate = heat / dt;
        var flow = gas.TotalMoles / dt;
        _atmosphere.Merge(outlet, gas);
        return Loc.GetString("storm-array-status-cooling", ("flow", flow.ToString("F2")));
    }

    private bool GetPipes(EntityUid uid, StormArrayComponent comp, [NotNullWhen(true)] out PipeNode? inlet, [NotNullWhen(true)] out PipeNode? outlet)
    {
        inlet = null;
        outlet = null;

        if (Transform(uid).GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp))
            return false;

        var input = new EntityCoordinates(uid, comp.InletPos);
        var output = new EntityCoordinates(uid, comp.OutletPos);
        if (_maps.GetTileRef((grid, gridComp), input).Tile.IsEmpty ||
            _maps.GetTileRef((grid, gridComp), output).Tile.IsEmpty)
        {
            RemovePipes(comp);
            return false;
        }

        if (Deleted(comp.InletEnt))
            comp.InletEnt = SpawnAttachedTo(comp.PipePrototype, input, rotation: Angle.FromDegrees(comp.InletRot));
        if (Deleted(comp.OutletEnt))
            comp.OutletEnt = SpawnAttachedTo(comp.PipePrototype, output, rotation: Angle.FromDegrees(comp.OutletRot));

        if (!Transform(comp.InletEnt.Value).Anchored || !Transform(comp.OutletEnt.Value).Anchored)
        {
            RemovePipes(comp);
            return false;
        }

        if (!_nodeContainer.TryGetNode(comp.InletEnt.Value, comp.PipeName, out inlet))
            return false;
        if (!_nodeContainer.TryGetNode(comp.OutletEnt.Value, comp.PipeName, out outlet))
            return false;

        return true;
    }
}
// Erida end
