using System.Numerics;
using Novolis.Rendering.Appearance;
using Novolis.Rendering.Materials;
using Novolis.Visual.Compile;
using Novolis.Visual.Definitions;

namespace Novolis.Visual.Adapters.Rendering;

/// <summary>
/// Lowers Visual constant surfaces and existing appearance stacks to the
/// renderer's authoring material contracts.
/// </summary>
public static class RenderingMaterialAdapter
{
    /// <summary>
    /// Lowers a constant PBR surface to <see cref="StandardMaterial"/>.
    /// Only linear sRGB and sRGB colors are accepted; unsupported encodings
    /// are never silently treated as linear values.
    /// </summary>
    public static RenderingMaterialResult LowerSurface(
        SurfaceValue surface,
        RenderingAdapterOptions? options = null,
        string? sourcePath = null)
    {
        ArgumentNullException.ThrowIfNull(surface);
        var effectiveOptions = options ?? RenderingAdapterOptions.Default;
        var fingerprint = RenderingAdapterFingerprint.ForSurface(surface);
        var capabilities = new RenderingAdapterCapabilityBuilder();
        var diagnostics = new List<VisualRenderingDiagnostic>();

        var target = effectiveOptions.TargetCapabilities.GetSupport(
            RenderingAdapterContract.StandardSurfaceCapability);
        var targetStatus = ResolveTargetStatus(
            target,
            RenderingAdapterContract.StandardSurfaceCapability,
            sourcePath,
            diagnostics);
        capabilities.Add(
            RenderingAdapterContract.StandardSurfaceCapability,
            targetStatus,
            target.Message);

        if (surface.BaseColor.Alpha != 1d)
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Error(
                    "VRA210",
                    "The rendering material contract has no alpha channel for a constant surface.",
                    sourcePath,
                    RenderingAdapterContract.StandardSurfaceCapability));
            capabilities.Add(
                RenderingAdapterContract.StandardSurfaceCapability,
                VisualCapabilityStatus.Unsupported,
                "Surface alpha requires a transparency-capable target.");
            return CreateResult(
                null,
                null,
                VisualCapabilityStatus.Unsupported,
                diagnostics,
                capabilities,
                fingerprint,
                sourcePath);
        }

        if (!TryConvertColor(surface.BaseColor, out var baseColor, out var colorMessage))
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Error(
                    "VRA211",
                    colorMessage,
                    sourcePath,
                    RenderingAdapterContract.StandardSurfaceCapability));
            capabilities.Add(
                RenderingAdapterContract.StandardSurfaceCapability,
                VisualCapabilityStatus.Unsupported,
                colorMessage);
            return CreateResult(
                null,
                null,
                VisualCapabilityStatus.Unsupported,
                diagnostics,
                capabilities,
                fingerprint,
                sourcePath);
        }

        if (targetStatus == VisualCapabilityStatus.Unsupported)
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Error(
                    "VRA212",
                    target.Message ??
                    "The selected rendering target does not support constant standard surfaces.",
                    sourcePath,
                    RenderingAdapterContract.StandardSurfaceCapability));
            return CreateResult(
                null,
                null,
                targetStatus,
                diagnostics,
                capabilities,
                fingerprint,
                sourcePath);
        }

        var material = new StandardMaterial
        {
            BaseColor = baseColor,
            Roughness = (float)surface.Roughness,
            Metallic = (float)surface.Metallic,
        };

        if (targetStatus != VisualCapabilityStatus.Exact)
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Warning(
                    "VRA213",
                    $"The target lowers the constant surface as {targetStatus}.",
                    sourcePath,
                    RenderingAdapterContract.StandardSurfaceCapability));
        }

        return CreateResult(
            material,
            null,
            targetStatus,
            diagnostics,
            capabilities,
            fingerprint,
            sourcePath);
    }

    /// <summary>
    /// Lowers a channelized material value to the closest existing renderer
    /// material while reporting every channel that cannot be represented.
    /// </summary>
    public static RenderingMaterialResult LowerMaterial(
        MaterialValue material,
        RenderingAdapterOptions? options = null,
        string? sourcePath = null) =>
        RenderingChannelMaterialLowerer.Lower(material, options, sourcePath);

    /// <summary>
    /// Lowers an existing appearance stack when all operations have fixed
    /// material equivalents. Procedural operations report Unsupported or
    /// BakedFallback; they are not sampled into a fixed material.
    /// </summary>
    public static RenderingMaterialResult LowerAppearance(
        AppearanceStack stack,
        RenderingAdapterOptions? options = null,
        string? sourcePath = null) =>
        RenderingAppearanceStackLowerer.Lower(stack, options, sourcePath);


    /// <summary>
    /// Inspects a concrete renderer material before it is attached to a mesh.
    /// </summary>
    public static RenderingMaterialResult Inspect(
        IMaterial material,
        string? sourcePath = null)
    {
        ArgumentNullException.ThrowIfNull(material);
        var fingerprint = RenderingAdapterFingerprint.ForMaterial(material);
        var capabilities = new RenderingAdapterCapabilityBuilder();
        var diagnostics = new List<VisualRenderingDiagnostic>();

        if (material is StandardMaterial or GlassMaterial or SkinMaterial or EmissiveMaterial)
        {
            capabilities.Add(
                "rendering.material.authoring.v1",
                VisualCapabilityStatus.Exact);
            return CreateResult(
                material,
                null,
                VisualCapabilityStatus.Exact,
                diagnostics,
                capabilities,
                fingerprint,
                sourcePath);
        }

        const string message =
            "The rendering compiler does not recognize this IMaterial implementation.";
        capabilities.Add(
            "rendering.material.authoring.v1",
            VisualCapabilityStatus.Unsupported,
            message);
        diagnostics.Add(
            RenderingAdapterDiagnostics.Error(
                "VRA230",
                message,
                sourcePath,
                "rendering.material.authoring.v1"));
        return CreateResult(
            null,
            null,
            VisualCapabilityStatus.Unsupported,
            diagnostics,
            capabilities,
            fingerprint,
            sourcePath);
    }

    internal static RenderingMaterialResult CreateResult(
        IMaterial? material,
        SurfaceSample? sample,
        VisualCapabilityStatus status,
        IEnumerable<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        string fingerprint,
        string? sourcePath) =>
        new(
            material,
            sample,
            status,
            diagnostics,
            capabilities.Build(),
            fingerprint,
            RenderingAdapterFingerprint.CreateCacheKey(
                "material",
                fingerprint,
                status.ToString(),
                sourcePath));

    internal static StandardMaterial ToStandardMaterial(SurfaceSample sample)
    {
        var emission = ToVector(sample.Emission);
        return new StandardMaterial
        {
            BaseColor = ToVector(sample.Albedo),
            Roughness = sample.Roughness,
            Metallic = sample.Metallic,
            EmissionColor = emission,
            EmissionStrength = emission == Vector3.Zero ? 0f : 1f,
        };
    }

    internal static SurfaceSample? TryEvaluateSurface(AppearanceStack stack)
    {
        try
        {
            return AppearanceEvaluator.EvaluateSurface(stack, default);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    internal static bool IsConstantSurfaceOperation(AppearanceLayer layer) =>
        layer.Op switch
        {
            AppearanceOp.Identity => true,
            AppearanceOp.BaseColor => true,
            AppearanceOp.Roughness => true,
            AppearanceOp.Metallic => true,
            AppearanceOp.Multiply => true,
            AppearanceOp.Mix => true,
            AppearanceOp.Emission => layer.Scale <= 0f,
            _ => false,
        };

    internal static bool IsBakeableSurfaceOperation(AppearanceOp operation) =>
        operation is AppearanceOp.Emission
            or AppearanceOp.Noise
            or AppearanceOp.PanelGrid
            or AppearanceOp.EdgeWear
            or AppearanceOp.Fresnel
            or AppearanceOp.Transparency;

    internal static string CapabilityFor(AppearanceOp operation) =>
        $"rendering.appearance.op.{operation.ToString().ToLowerInvariant()}";

    internal static string LayerPath(string? sourcePath, int index) =>
        $"{sourcePath ?? "appearance"}/layers/{index}";

    internal static bool IsFinite(AppearanceLayer layer) =>
        float.IsFinite(layer.Amount) &&
        float.IsFinite(layer.Scale) &&
        float.IsFinite(layer.Aux);

    internal static VisualCapabilityStatus ResolveTargetStatus(
        VisualCapabilitySupport target,
        string capability,
        string? sourcePath,
        ICollection<VisualRenderingDiagnostic> diagnostics)
    {
        if (target.Status == VisualCapabilityStatus.Unsupported)
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Error(
                    "VRA240",
                    target.Message ?? $"Capability '{capability}' is unsupported.",
                    sourcePath,
                    capability));
        }

        return target.Status;
    }

    internal static bool TryConvertColor(
        ColorValue color,
        out Vector3 value,
        out string message)
    {
        if (color.ColorSpace == ColorSpace.LinearSrgb)
        {
            value = new Vector3(
                (float)color.Red,
                (float)color.Green,
                (float)color.Blue);
            message = string.Empty;
            return true;
        }

        if (color.ColorSpace == ColorSpace.Srgb &&
            IsUnitRange(color.Red) &&
            IsUnitRange(color.Green) &&
            IsUnitRange(color.Blue))
        {
            value = new Vector3(
                (float)SrgbToLinear(color.Red),
                (float)SrgbToLinear(color.Green),
                (float)SrgbToLinear(color.Blue));
            message = string.Empty;
            return true;
        }

        value = default;
        message =
            $"Color space '{color.ColorSpace}' has no exact conversion in the rendering adapter.";
        return false;
    }

    private static bool IsUnitRange(double value) => value is >= 0d and <= 1d;

    private static double SrgbToLinear(double value) =>
        value <= 0.04045d
            ? value / 12.92d
            : System.Math.Pow((value + 0.055d) / 1.055d, 2.4d);

    private static Vector3 ToVector(Novolis.Math.Geometry.Rgba32 color) =>
        new(color.R / 255f, color.G / 255f, color.B / 255f);

    internal static Novolis.Math.Geometry.Rgba32 ToRgba(ColorValue color) =>
        new(
            (byte)System.Math.Clamp(
                (int)System.Math.Round(color.Red * 255d),
                0,
                255),
            (byte)System.Math.Clamp(
                (int)System.Math.Round(color.Green * 255d),
                0,
                255),
            (byte)System.Math.Clamp(
                (int)System.Math.Round(color.Blue * 255d),
                0,
                255),
            (byte)System.Math.Clamp(
                (int)System.Math.Round(color.Alpha * 255d),
                0,
                255));
}
