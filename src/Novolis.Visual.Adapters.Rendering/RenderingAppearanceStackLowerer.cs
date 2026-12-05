using Novolis.Rendering.Appearance;
using Novolis.Rendering.Materials;
using Novolis.Visual.Compile;
using Novolis.Visual.Definitions;

namespace Novolis.Visual.Adapters.Rendering;

internal static class RenderingAppearanceStackLowerer
{
    public static RenderingMaterialResult Lower(
        AppearanceStack stack,
        RenderingAdapterOptions? options = null,
        string? sourcePath = null)
    {
        ArgumentNullException.ThrowIfNull(stack);
        var effectiveOptions = options ?? RenderingAdapterOptions.Default;
        var fingerprint = RenderingAdapterFingerprint.ForAppearance(stack);
        var capabilities = new RenderingAdapterCapabilityBuilder();
        var diagnostics = new List<VisualRenderingDiagnostic>();

        if (TryRejectNonSurfaceDomain(
                stack,
                sourcePath,
                diagnostics,
                capabilities,
                fingerprint,
                out var domainFailure))
        {
            return domainFailure;
        }

        var classification = ClassifyLayers(stack, sourcePath, diagnostics, capabilities);
        if (classification.Invalid)
        {
            return RenderingMaterialAdapter.CreateResult(
                null,
                null,
                VisualCapabilityStatus.Unsupported,
                diagnostics,
                capabilities,
                fingerprint,
                sourcePath);
        }

        if (classification.Procedural.Count > 0)
        {
            return ReportProceduralLayers(
                stack,
                effectiveOptions,
                sourcePath,
                diagnostics,
                capabilities,
                fingerprint,
                classification.Procedural);
        }

        return LowerConstantAppearance(
            stack,
            effectiveOptions,
            sourcePath,
            diagnostics,
            capabilities,
            fingerprint);
    }

    private static bool TryRejectNonSurfaceDomain(
        AppearanceStack stack,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        string fingerprint,
        out RenderingMaterialResult failure)
    {
        failure = null!;
        if (stack.Domain == AppearanceDomain.Surface)
        {
            return false;
        }

        const string capability = RenderingAdapterContract.ConstantAppearanceCapability;
        const string message = "Only surface appearance stacks can lower to an IMaterial.";
        capabilities.Add(capability, VisualCapabilityStatus.Unsupported, message);
        diagnostics.Add(
            RenderingAdapterDiagnostics.Error(
                "VRA220",
                message,
                sourcePath,
                capability));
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

    private sealed class LayerClassification
    {
        public bool Invalid { get; set; }

        public List<(int Index, AppearanceOp Operation)> Procedural { get; } = [];
    }

    private static LayerClassification ClassifyLayers(
        AppearanceStack stack,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities)
    {
        var classification = new LayerClassification();
        for (var index = 0; index < stack.Layers.Count; index++)
        {
            ClassifyLayer(
                stack.Layers[index],
                index,
                sourcePath,
                diagnostics,
                capabilities,
                classification);
        }

        return classification;
    }

    private static void ClassifyLayer(
        AppearanceLayer layer,
        int index,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        LayerClassification classification)
    {
        if (!RenderingMaterialAdapter.IsFinite(layer))
        {
            classification.Invalid = true;
            diagnostics.Add(
                RenderingAdapterDiagnostics.Error(
                    "VRA221",
                    $"Appearance layer {index} contains a non-finite parameter.",
                    RenderingMaterialAdapter.LayerPath(sourcePath, index),
                    RenderingMaterialAdapter.CapabilityFor(layer.Op)));
            return;
        }

        if (RenderingMaterialAdapter.IsConstantSurfaceOperation(layer))
        {
            return;
        }

        if (RenderingMaterialAdapter.IsBakeableSurfaceOperation(layer.Op))
        {
            classification.Procedural.Add((index, layer.Op));
            return;
        }

        classification.Invalid = true;
        diagnostics.Add(
            RenderingAdapterDiagnostics.Error(
                "VRA222",
                $"Appearance operation '{layer.Op}' has no fixed material lowering.",
                RenderingMaterialAdapter.LayerPath(sourcePath, index),
                RenderingMaterialAdapter.CapabilityFor(layer.Op)));
        capabilities.Add(
            RenderingMaterialAdapter.CapabilityFor(layer.Op),
            VisualCapabilityStatus.Unsupported,
            "The operation needs a field, texture, or another target contract.");
    }

    private static RenderingMaterialResult ReportProceduralLayers(
        AppearanceStack stack,
        RenderingAdapterOptions effectiveOptions,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        string fingerprint,
        List<(int Index, AppearanceOp Operation)> procedural)
    {
        var status = effectiveOptions.AllowBakedFallback
            ? VisualCapabilityStatus.BakedFallback
            : VisualCapabilityStatus.Unsupported;
        foreach (var (index, operation) in procedural)
        {
            ReportProceduralLayer(
                effectiveOptions,
                sourcePath,
                diagnostics,
                capabilities,
                status,
                index,
                operation);
        }

        return RenderingMaterialAdapter.CreateResult(
            null,
            RenderingMaterialAdapter.TryEvaluateSurface(stack),
            status,
            diagnostics,
            capabilities,
            fingerprint,
            sourcePath);
    }

    private static void ReportProceduralLayer(
        RenderingAdapterOptions effectiveOptions,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        VisualCapabilityStatus status,
        int index,
        AppearanceOp operation)
    {
        var capability = RenderingMaterialAdapter.CapabilityFor(operation);
        capabilities.Add(
            capability,
            status,
            effectiveOptions.AllowBakedFallback
                ? "The operation requires an explicit appearance bake."
                : "The fixed material target cannot represent this operation.");
        diagnostics.Add(
            effectiveOptions.AllowBakedFallback
                ? RenderingAdapterDiagnostics.Warning(
                    "VRA223",
                    $"Appearance operation '{operation}' requires a bake; no texture is produced by this adapter.",
                    RenderingMaterialAdapter.LayerPath(sourcePath, index),
                    capability)
                : RenderingAdapterDiagnostics.Error(
                    "VRA224",
                    $"Appearance operation '{operation}' is unsupported by fixed materials.",
                    RenderingMaterialAdapter.LayerPath(sourcePath, index),
                    capability));
    }

    private static RenderingMaterialResult LowerConstantAppearance(
        AppearanceStack stack,
        RenderingAdapterOptions effectiveOptions,
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        string fingerprint)
    {
        var sample = RenderingMaterialAdapter.TryEvaluateSurface(stack);
        if (sample is null)
        {
            return RejectUnevaluatedAppearance(
                sourcePath,
                diagnostics,
                capabilities,
                fingerprint);
        }

        if (sample.Value.Alpha < 1f)
        {
            return RejectTransparentAppearance(
                sourcePath,
                diagnostics,
                capabilities,
                fingerprint,
                sample);
        }

        var target = effectiveOptions.TargetCapabilities.GetSupport(
            RenderingAdapterContract.ConstantAppearanceCapability);
        var targetStatus = RenderingMaterialAdapter.ResolveTargetStatus(
            target,
            RenderingAdapterContract.ConstantAppearanceCapability,
            sourcePath,
            diagnostics);
        capabilities.Add(
            RenderingAdapterContract.ConstantAppearanceCapability,
            targetStatus,
            target.Message);

        if (targetStatus == VisualCapabilityStatus.Unsupported)
        {
            return RenderingMaterialAdapter.CreateResult(
                null,
                sample,
                targetStatus,
                diagnostics,
                capabilities,
                fingerprint,
                sourcePath);
        }

        var material = RenderingMaterialAdapter.ToStandardMaterial(sample.Value);
        if (targetStatus != VisualCapabilityStatus.Exact)
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Warning(
                    "VRA227",
                    $"The target lowers the constant appearance as {targetStatus}.",
                    sourcePath,
                    RenderingAdapterContract.ConstantAppearanceCapability));
        }

        return RenderingMaterialAdapter.CreateResult(
            material,
            sample,
            targetStatus,
            diagnostics,
            capabilities,
            fingerprint,
            sourcePath);
    }

    private static RenderingMaterialResult RejectUnevaluatedAppearance(
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        string fingerprint)
    {
        const string message = "The appearance stack could not be evaluated.";
        capabilities.Add(
            RenderingAdapterContract.ConstantAppearanceCapability,
            VisualCapabilityStatus.Unsupported,
            message);
        diagnostics.Add(
            RenderingAdapterDiagnostics.Error(
                "VRA225",
                message,
                sourcePath,
                RenderingAdapterContract.ConstantAppearanceCapability));
        return RenderingMaterialAdapter.CreateResult(
            null,
            null,
            VisualCapabilityStatus.Unsupported,
            diagnostics,
            capabilities,
            fingerprint,
            sourcePath);
    }

    private static RenderingMaterialResult RejectTransparentAppearance(
        string? sourcePath,
        List<VisualRenderingDiagnostic> diagnostics,
        RenderingAdapterCapabilityBuilder capabilities,
        string fingerprint,
        SurfaceSample? sample)
    {
        const string message =
            "The appearance stack produces transparency, which fixed IMaterial contracts do not carry.";
        capabilities.Add(
            RenderingAdapterContract.ConstantAppearanceCapability,
            VisualCapabilityStatus.Unsupported,
            message);
        diagnostics.Add(
            RenderingAdapterDiagnostics.Error(
                "VRA226",
                message,
                sourcePath,
                RenderingAdapterContract.ConstantAppearanceCapability));
        return RenderingMaterialAdapter.CreateResult(
            null,
            sample,
            VisualCapabilityStatus.Unsupported,
            diagnostics,
            capabilities,
            fingerprint,
            sourcePath);
    }
}