using System.Numerics;
using Novolis.Rendering.Appearance;
using Novolis.Rendering.Materials;
using Novolis.Visual.Compile;
using Novolis.Visual.Definitions;

namespace Novolis.Visual.Adapters.Rendering;

internal static class RenderingChannelMaterialLowerer
{
    public static RenderingMaterialResult Lower(
        MaterialValue material,
        RenderingAdapterOptions? options = null,
        string? sourcePath = null)
    {
        ArgumentNullException.ThrowIfNull(material);
        var effectiveOptions = options ?? RenderingAdapterOptions.Default;
        var fingerprint = RenderingAdapterFingerprint.ForMaterialValue(material);
        var capabilities = new RenderingAdapterCapabilityBuilder();
        var diagnostics = new List<VisualRenderingDiagnostic>();
        var targetStatus = InitializeAuthoringTarget(
            effectiveOptions,
            sourcePath,
            diagnostics,
            capabilities);

        if (targetStatus == VisualCapabilityStatus.Unsupported)
        {
            return RenderingMaterialAdapter.CreateResult(
                null,
                null,
                targetStatus,
                diagnostics,
                capabilities,
                fingerprint,
                sourcePath);
        }

        if (!TryConvertMaterialColors(
                material,
                sourcePath,
                diagnostics,
                capabilities,
                fingerprint,
                out var baseColor,
                out var emissionColor,
                out var colorFailure))
        {
            return colorFailure;
        }

        if (TryRejectTransmission(
                material,
                effectiveOptions,
                sourcePath,
                diagnostics,
                capabilities,
                fingerprint,
                out var transmissionFailure))
        {
            return transmissionFailure;
        }

        NoteEmissionCapability(
            material,
            effectiveOptions,
            sourcePath,
            diagnostics,
            capabilities);

        var (lowered, sample) = BuildRendererMaterial(
            material,
            baseColor,
            emissionColor);
        var status = ApplyAdvancedMaterialWarnings(
            material,
            effectiveOptions,
            targetStatus,
            sourcePath,
            diagnostics);

        if (TryRejectTransparentMaterial(
                material,
                effectiveOptions,
                status,
                sample,
                sourcePath,
                diagnostics,
                capabilities,
                fingerprint,
                out var alphaFailure))
        {
            return alphaFailure;
        }

        return RenderingMaterialAdapter.CreateResult(
            lowered,
            sample,
            status,
            diagnostics,
            capabilities,
            fingerprint,
            sourcePath);
    }

    private static VisualCapabilityStatus InitializeAuthoringTarget(
        RenderingAdapterOptions effectiveOptions,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities)
    {
        var target = effectiveOptions.TargetCapabilities.GetSupport(
            RenderingAdapterContract.MaterialAuthoringCapability);
        var targetStatus = RenderingMaterialAdapter.ResolveTargetStatus(
            target,
            RenderingAdapterContract.MaterialAuthoringCapability,
            sourcePath,
            diagnostics);
        capabilities.Add(
            RenderingAdapterContract.MaterialAuthoringCapability,
            targetStatus,
            target.Message);
        return targetStatus;
    }

    private static bool TryConvertMaterialColors(
        MaterialValue material,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        string fingerprint,
        out Vector3 baseColor,
        out Vector3 emissionColor,
        out RenderingMaterialResult failure)
    {
        if (!RenderingMaterialAdapter.TryConvertColor(
                material.BaseColor,
                out baseColor,
                out var baseColorMessage))
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Error(
                    "VRA250",
                    baseColorMessage,
                    sourcePath,
                    RenderingAdapterContract.MaterialAuthoringCapability));
            failure = RenderingMaterialAdapter.CreateResult(
                null,
                null,
                VisualCapabilityStatus.Unsupported,
                diagnostics,
                capabilities,
                fingerprint,
                sourcePath);
            emissionColor = default;
            return false;
        }

        if (!RenderingMaterialAdapter.TryConvertColor(
                material.EmissionColor,
                out emissionColor,
                out var emissionMessage))
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Error(
                    "VRA250",
                    emissionMessage,
                    sourcePath,
                    RenderingAdapterContract.MaterialAuthoringCapability));
            failure = RenderingMaterialAdapter.CreateResult(
                null,
                null,
                VisualCapabilityStatus.Unsupported,
                diagnostics,
                capabilities,
                fingerprint,
                sourcePath);
            return false;
        }

        failure = null!;
        return true;
    }

    private static bool TryRejectTransmission(
        MaterialValue material,
        RenderingAdapterOptions effectiveOptions,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        string fingerprint,
        out RenderingMaterialResult failure)
    {
        failure = null!;
        if (material.Transmission <= 0)
        {
            return false;
        }

        var transmissionSupport = effectiveOptions.TargetCapabilities.GetSupport(
            RenderingAdapterContract.MaterialTransmissionCapability);
        capabilities.Add(
            RenderingAdapterContract.MaterialTransmissionCapability,
            transmissionSupport.Status,
            transmissionSupport.Message);
        if (transmissionSupport.Status != VisualCapabilityStatus.Unsupported)
        {
            return false;
        }

        const string message =
            "The selected target cannot represent material transmission.";
        diagnostics.Add(
            RenderingAdapterDiagnostics.Error(
                "VRA251",
                message,
                sourcePath,
                RenderingAdapterContract.MaterialTransmissionCapability));
        failure = RenderingMaterialAdapter.CreateResult(
            null,
            null,
            VisualCapabilityStatus.Unsupported,
            diagnostics,
            capabilities,
            fingerprint,
            sourcePath);
        return true;
    }

    private static void NoteEmissionCapability(
        MaterialValue material,
        RenderingAdapterOptions effectiveOptions,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities)
    {
        if (material.EmissionStrength <= 0)
        {
            return;
        }

        var emissionSupport = effectiveOptions.TargetCapabilities.GetSupport(
            RenderingAdapterContract.MaterialEmissionCapability);
        capabilities.Add(
            RenderingAdapterContract.MaterialEmissionCapability,
            emissionSupport.Status,
            emissionSupport.Message);
        if (emissionSupport.Status == VisualCapabilityStatus.Unsupported)
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Warning(
                    "VRA252",
                    "The selected target will omit material emission.",
                    sourcePath,
                    RenderingAdapterContract.MaterialEmissionCapability));
        }
    }

    private static (IMaterial Lowered, SurfaceSample? Sample) BuildRendererMaterial(
        MaterialValue material,
        Vector3 baseColor,
        Vector3 emissionColor)
    {
        if (material.Transmission > 0 ||
            material.Model == VisualMaterialModel.Glass)
        {
            return (
                new GlassMaterial
                {
                    Tint = baseColor,
                    Roughness = (float)material.Roughness,
                    Ior = (float)material.Ior,
                    Absorption = (float)material.Absorption,
                },
                null);
        }

        if (material.Model == VisualMaterialModel.Emissive &&
            material.Metallic == 0)
        {
            return (
                new EmissiveMaterial
                {
                    EmissionColor = emissionColor,
                    EmissionStrength = (float)material.EmissionStrength,
                },
                null);
        }

        return (
            new StandardMaterial
            {
                BaseColor = baseColor,
                Roughness = (float)material.Roughness,
                Metallic = (float)material.Metallic,
                EmissionColor = emissionColor,
                EmissionStrength = (float)material.EmissionStrength,
            },
            new SurfaceSample(
                RenderingMaterialAdapter.ToRgba(material.BaseColor),
                (float)material.Roughness,
                (float)material.Metallic,
                RenderingMaterialAdapter.ToRgba(material.EmissionColor),
                (float)material.Alpha));
    }

    private static VisualCapabilityStatus ApplyAdvancedMaterialWarnings(
        MaterialValue material,
        RenderingAdapterOptions effectiveOptions,
        VisualCapabilityStatus status,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics)
    {
        if (material.Clearcoat > 0 ||
            System.Math.Abs(material.Anisotropy) > 0 ||
            material.Sheen > 0)
        {
            status = status == VisualCapabilityStatus.Exact
                ? VisualCapabilityStatus.Approximate
                : status;
            diagnostics.Add(
                RenderingAdapterDiagnostics.Warning(
                    "VRA253",
                    "Clearcoat, sheen, and anisotropy are approximated by the current material contracts.",
                    sourcePath,
                    RenderingAdapterContract.MaterialAuthoringCapability));
        }

        if (material.GrainMm > 0 || material.ReliefMm > 0)
        {
            status = effectiveOptions.AllowBakedFallback
                ? VisualCapabilityStatus.BakedFallback
                : status == VisualCapabilityStatus.Exact
                    ? VisualCapabilityStatus.Approximate
                    : status;
            diagnostics.Add(
                RenderingAdapterDiagnostics.Warning(
                    "VRA256",
                    "Grain and relief require a bake or an approximate shading path; they are not silently replaced.",
                    sourcePath,
                    RenderingAdapterContract.MaterialAuthoringCapability));
        }

        if (material.Alpha < 1)
        {
            status = effectiveOptions.AllowBakedFallback
                ? VisualCapabilityStatus.BakedFallback
                : VisualCapabilityStatus.Unsupported;
            diagnostics.Add(
                status == VisualCapabilityStatus.BakedFallback
                    ? RenderingAdapterDiagnostics.Warning(
                        "VRA254",
                        "Material alpha requires an explicit transparency bake.",
                        sourcePath,
                        RenderingAdapterContract.MaterialAuthoringCapability)
                    : RenderingAdapterDiagnostics.Error(
                        "VRA255",
                        "Material alpha requires a transparency-capable target.",
                        sourcePath,
                        RenderingAdapterContract.MaterialAuthoringCapability));
        }

        return status;
    }

    private static bool TryRejectTransparentMaterial(
        MaterialValue material,
        RenderingAdapterOptions effectiveOptions,
        VisualCapabilityStatus status,
        SurfaceSample? sample,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        string fingerprint,
        out RenderingMaterialResult failure)
    {
        failure = null!;
        if (material.Alpha >= 1 || status != VisualCapabilityStatus.Unsupported)
        {
            return false;
        }

        failure = RenderingMaterialAdapter.CreateResult(
            null,
            sample,
            status,
            diagnostics,
            capabilities,
            fingerprint,
            sourcePath);
        return true;
    }
}