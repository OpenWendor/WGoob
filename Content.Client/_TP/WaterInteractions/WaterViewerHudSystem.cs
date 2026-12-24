// SPDX-FileCopyrightText: Cookie Cakes, Pixeltheaertist
// SPDX-License-Identifier: MIT
// Ported from https://github.com/Pixeltheaertist/Trieste-Port-14

using Content.Shared._TP.WaterInteractions;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Client._TP.WaterInteractions;

// Erida start
public sealed partial class WaterViewerHudSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    private EntityUid? _sound;
    private WaterViewerOverlay? _overlay;
    private static readonly ProtoId<ShaderPrototype> Shader = "Cataracts";

    public override void FrameUpdate(float frameTime)
    {
        TryComp<UnderwaterComponent>(_player.LocalEntity, out var state);
        if (state?.Blur == true && _overlay == null)
        {
            _overlay = new WaterViewerOverlay(ProtoMan.Index(Shader).InstanceUnique(), EntityManager, _player);
            _overlays.AddOverlay(_overlay);
        }
        else if (state?.Blur != true && _overlay != null)
        {
            _overlays.RemoveOverlay(_overlay);
            _overlay = null;
        }

        if (state?.Rumble == true && _sound == null)
            _sound = _audio.PlayGlobal(new SoundPathSpecifier("/Audio/_TP/Ambience/Ocean/rumbling.ogg"),
                Filter.Local(), false, AudioParams.Default.WithVolume(-3f).WithLoop(true))?.Entity;
        else if (state?.Rumble != true && _sound != null)
            _sound = _audio.Stop(_sound);
    }

    public override void Shutdown()
    {
        if (_overlay != null)
            _overlays.RemoveOverlay(_overlay);
        _audio.Stop(_sound);
        base.Shutdown();
    }
}

public sealed class WaterViewerOverlay(ShaderInstance shader, IEntityManager entities, IPlayerManager player) : Overlay
{
    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return entities.TryGetComponent<EyeComponent>(player.LocalEntity, out var eye) &&
               args.Viewport.Eye == eye.Eye;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null || !entities.TryGetComponent<EyeComponent>(player.LocalEntity, out var eye))
            return;

        shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        shader.SetParameter("LIGHT_TEXTURE", args.Viewport.LightRenderTarget.Texture);
        shader.SetParameter("Zoom", eye.Zoom.X);
        shader.SetParameter("DistortionScalar", 0.0225f);
        shader.SetParameter("CloudinessScalar", 0.0225f);
        args.WorldHandle.UseShader(shader);
        args.WorldHandle.DrawRect(args.WorldBounds, Color.White);
        args.WorldHandle.UseShader(null);
    }
}
// Erida end
