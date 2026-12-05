using System.Numerics;
using Novolis.Rendering.Scene;
using Novolis.Visual.Compile;
using Novolis.Visual.Definitions;

namespace Novolis.Visual.Adapters.Rendering;

internal sealed class VisualSceneFeatureCollector
{
    public List<LightDefinition> Lights { get; } = [];

    public List<VolumeValue> Volumes { get; } = [];

    public List<EmitterValue> Emitters { get; } = [];

    public List<DecalValue> Decals { get; } = [];

    public List<EffectValue> Effects { get; } = [];

    public List<VisualRenderingDiagnostic> Diagnostics { get; } = [];

    public void Collect(VisualValue value, string? sourcePath)
    {
        ArgumentNullException.ThrowIfNull(value);
        switch (value)
        {
            case LightValue light:
                CollectLight(light, sourcePath);
                break;
            case VolumeValue volume:
                Volumes.Add(volume);
                break;
            case EmitterValue emitter:
                Emitters.Add(emitter);
                break;
            case DecalValue decal:
                Decals.Add(decal);
                break;
            case EffectValue effect:
                Effects.Add(effect);
                break;
            case FrameEffectValue frameEffect:
                CollectFrameEffect(frameEffect, sourcePath);
                break;
            case SceneValue:
                break;
            default:
                CollectUnsupported(value, sourcePath);
                break;
        }
    }

    public VisualSceneFeaturePlan ToPlan()
    {
        var status = ResolveStatus();
        var fingerprint = CreateFingerprint();
        return new VisualSceneFeaturePlan(
            Lights,
            Volumes,
            Emitters,
            Decals,
            Effects,
            Diagnostics,
            status,
            fingerprint);
    }

    private void CollectLight(LightValue light, string? sourcePath)
    {
        Lights.Add(ToLight(light));
        if (light.LightKind is Novolis.Visual.Definitions.LightKind.Spot or
            Novolis.Visual.Definitions.LightKind.Area)
        {
            Diagnostics.Add(
                new VisualRenderingDiagnostic(
                    VisualCompileDiagnosticSeverity.Warning,
                    "VRA503",
                    $"Light kind '{light.LightKind}' is approximated as a point light by the current scene contract.",
                    sourcePath,
                    "rendering.light.spot-area"));
        }
    }

    private void CollectFrameEffect(FrameEffectValue frameEffect, string? sourcePath) =>
        Diagnostics.Add(
            new VisualRenderingDiagnostic(
                VisualCompileDiagnosticSeverity.Info,
                "VRA501",
                $"Frame effect '{frameEffect.EffectKind}' is lowered by FrameGraph.",
                sourcePath,
                $"frame-effect.{frameEffect.EffectKind}"));

    private void CollectUnsupported(VisualValue value, string? sourcePath) =>
        Diagnostics.Add(
            new VisualRenderingDiagnostic(
                VisualCompileDiagnosticSeverity.Warning,
                "VRA502",
                $"Visual value '{value.Kind}' is not a scene feature.",
                sourcePath,
                "visual.scene-feature"));

    private VisualCapabilityStatus ResolveStatus() =>
        Diagnostics.Any(diagnostic =>
            diagnostic.Severity == VisualCompileDiagnosticSeverity.Error)
            ? VisualCapabilityStatus.Unsupported
            : Diagnostics.Any(diagnostic =>
                diagnostic.Severity == VisualCompileDiagnosticSeverity.Warning)
                ? VisualCapabilityStatus.Approximate
                : VisualCapabilityStatus.Exact;

    private string CreateFingerprint() =>
        RenderingAdapterFingerprint.CreateCacheKey(
            "visual-scene-features",
            string.Join(
                "|",
                Lights.Select(light => light.ToString())
                    .Concat(Volumes.Select(volume => volume.ToString()))
                    .Concat(Emitters.Select(emitter => emitter.ToString()))
                    .Concat(Decals.Select(decal => decal.ToString()))
                    .Concat(Effects.Select(effect => effect.ToString()))));

    private static LightDefinition ToLight(LightValue value) =>
        new(
            value.LightKind == Novolis.Visual.Definitions.LightKind.Directional
                ? global::Novolis.Rendering.Scene.LightKind.Directional
                : global::Novolis.Rendering.Scene.LightKind.Point,
            new Vector3(
                (float)value.Transform.Translation.Components[0],
                (float)value.Transform.Translation.Components[1],
                (float)value.Transform.Translation.Components[2]),
            new Vector3(
                (float)value.Color.Red,
                (float)value.Color.Green,
                (float)value.Color.Blue),
            (float)value.Intensity);
}