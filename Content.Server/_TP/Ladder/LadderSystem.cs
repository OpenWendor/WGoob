// SPDX-FileCopyrightText: Cookie Cakes (DaCookieCakes)
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Server.DoAfter;
using Content.Shared._TP.Ladder;
using Content.Shared.Climbing.Events;
using Content.Shared.DoAfter;
using Content.Shared.Hands.Components;
using Content.Shared.Verbs;

namespace Content.Server._TP.Ladder;

public sealed partial class LadderSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private DoAfterSystem _doAfter = default!;

    // Erida start
    [SubscribeLocalEvent]
    private void OnClimbed(Entity<LadderComponent> ent, ref ClimbedOnEvent args)
    {
        if (HasComp<HandsComponent>(args.Climber))
            Travel(ent, args.Climber);
    }

    [SubscribeLocalEvent]
    private void OnVerb(Entity<LadderComponent> ent, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;
        args.Verbs.Add(new ActivationVerb
        {
            Text = Loc.GetString("tp-ladder-climb"),
            Act = () => StartClimb(ent.Owner, user),
        });
    }

    private void StartClimb(EntityUid ladder, EntityUid user)
    {
        if (TerminatingOrDeleted(ladder) || TerminatingOrDeleted(user))
            return;

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(1.5),
            new LadderDoAfterEvent(), ladder, ladder)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
        });
    }

    [SubscribeLocalEvent]
    private void OnClimbFinished(Entity<LadderComponent> ent, ref LadderDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        Travel(ent, args.User);
    }

    private void Travel(Entity<LadderComponent> ent, EntityUid user)
    {
        var query = EntityQueryEnumerator<LadderComponent>();
        while (query.MoveNext(out var uid, out var other))
        {
            if (uid == ent.Owner || other.ThisSide != ent.Comp.TargetSide ||
                other.TargetSide != ent.Comp.ThisSide || TerminatingOrDeleted(uid))
                continue;

            _transform.SetCoordinates(user, Transform(uid).Coordinates);
            return;
        }
    }
    // Erida end
}
