using System.Collections.Immutable;
using System.Numerics;
using Novolis.Modeling;
using Novolis.Rendering.Materials;
using Novolis.Rendering.Scene;
using Novolis.Visual.Assets;
using Novolis.Visual.Compile;
using Novolis.Visual.Definitions;

namespace Novolis.Visual.Adapters.Rendering;

internal sealed class VisualAssetSceneBuilder
{
    private readonly AssetRecipe asset;
    private readonly AssetInstance? instance;
    private readonly IReadOnlyDictionary<string, IMaterial> materials;
    private readonly IMaterial fallbackMaterial;
    private readonly RenderingAdapterOptions? options;
    private readonly SceneDocument document;
    private readonly Dictionary<Guid, IMaterial> nodeMaterials = new();
    private readonly Dictionary<Guid, string> nodePaths = new();
    private readonly List<VisualRenderingDiagnostic> diagnostics = [];
    private int geometryCount;

    private VisualAssetSceneBuilder(
        AssetRecipe asset,
        AssetInstance? instance,
        IReadOnlyDictionary<string, IMaterial> materials,
        IMaterial fallbackMaterial,
        RenderingAdapterOptions? options)
    {
        this.asset = asset;
        this.instance = instance;
        this.materials = materials;
        this.fallbackMaterial = fallbackMaterial;
        this.options = options;
        document = new SceneDocument
        {
            Name = asset.DisplayName,
            Generator = "Novolis.Visual.Adapters.Rendering",
        };
    }

    public static VisualAssetScenePreview Build(
        AssetRecipe asset,
        AssetInstance? instance,
        IReadOnlyDictionary<string, IMaterial> materials,
        IMaterial fallbackMaterial,
        IReadOnlyList<LightDefinition>? lights,
        RenderingAdapterOptions? options)
    {
        var builder = new VisualAssetSceneBuilder(
            asset,
            instance,
            materials,
            fallbackMaterial,
            options);
        builder.AddGeometryComponents();
        builder.EnsureFallbackGeometry();
        return builder.Finish(lights);
    }

    private void AddGeometryComponents()
    {
        var materialSlots = VisualAssetSceneAdapter.BuildMaterialSlotMap(asset);
        foreach (var component in asset.Components.Where(component =>
                     component.Kind == AssetComponentKind.Geometry))
        {
            AddGeometryComponent(component, materialSlots);
        }
    }

    private void AddGeometryComponent(
        AssetComponent component,
        IReadOnlyDictionary<string, string> materialSlots)
    {
        var geometry = component.Geometry ??
                       VisualAssetSceneAdapter.TryReadGeometry(asset, component) ??
                       VisualAssetSceneAdapter.CreateFallbackGeometry(asset, component);
        if (component.Geometry is null)
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Warning(
                    "VRA501",
                    $"Component '{component.Id}' has no portable geometry definition; a box fallback was used.",
                    $"assets/{asset.AssetId}/components/{component.Id}",
                    "visual.asset.geometry.v1"));
        }

        var material = ResolveComponentMaterial(component, materialSlots);
        var specs = VisualAssetSceneAdapter.ExpandGeometry(
            asset,
            instance,
            component,
            geometry,
            diagnostics);
        foreach (var spec in specs)
        {
            AddGeometrySpec(component, spec, geometry, material);
        }
    }

    private IMaterial ResolveComponentMaterial(
        AssetComponent component,
        IReadOnlyDictionary<string, string> materialSlots)
    {
        var slotId = component.MaterialSlotId ??
                     (materialSlots.TryGetValue(
                          VisualAssetSceneAdapter.SourceKey(component.Source),
                          out var componentSlot)
                         ? componentSlot
                         : null);
        return slotId is not null &&
               asset.FindSlot(slotId) is { } slot &&
               materials.TryGetValue(slot.MaterialId, out var slotMaterial)
            ? slotMaterial
            : fallbackMaterial;
    }

    private void AddGeometrySpec(
        AssetComponent component,
        AssetGeometrySpec spec,
        AssetGeometryDefinition geometry,
        IMaterial material)
    {
        var node = new MeshNode
        {
            Id = VisualAssetSceneAdapter.StableGuid(
                $"{asset.AssetId}|{component.Id}|{spec.Suffix}"),
            Name = spec.Name,
            Primitive = spec.Primitive,
            Size =
            [
                (float)global::System.Math.Max(0.01, spec.Size.X),
                (float)global::System.Math.Max(0.01, spec.Size.Y),
                (float)global::System.Math.Max(0.01, spec.Size.Z),
            ],
            Segments = geometry.Segments,
            Transform = new SceneTransform
            {
                Position = [spec.Position.X, spec.Position.Y, spec.Position.Z],
                RotationDeg = [spec.Rotation.X, spec.Rotation.Y, spec.Rotation.Z],
            },
        };
        document.Nodes.Add(node);
        nodeMaterials[node.Id] = material;
        nodePaths[node.Id] =
            $"assets/{asset.AssetId}/components/{component.Id}/{spec.Suffix}";
        geometryCount++;
    }

    private void EnsureFallbackGeometry()
    {
        if (geometryCount > 0)
        {
            return;
        }

        var node = new MeshNode
        {
            Id = VisualAssetSceneAdapter.StableGuid($"{asset.AssetId}|fallback"),
            Name = "Asset geometry",
            Primitive = MeshPrimitiveKind.Box,
            Size = [1, 1, 1],
        };
        document.Nodes.Add(node);
        nodeMaterials[node.Id] = fallbackMaterial;
        nodePaths[node.Id] = $"assets/{asset.AssetId}/fallback";
        diagnostics.Add(
            RenderingAdapterDiagnostics.Warning(
                "VRA502",
                "The asset has no geometry components; a neutral box was used.",
                $"assets/{asset.AssetId}",
                "visual.asset.geometry.v1"));
    }

    private VisualAssetScenePreview Finish(IReadOnlyList<LightDefinition>? lights)
    {
        var evaluator = new SceneEvaluator();
        evaluator.Bind(document);
        var evaluatedMeshes = evaluator.Cache.EvaluatedMeshes;
        var inputs = evaluatedMeshes.Select(
            mesh =>
                new RenderingMeshInput(
                    mesh,
                    nodeMaterials.TryGetValue(mesh.SourceId, out var material)
                        ? material
                        : fallbackMaterial,
                    nodePaths.TryGetValue(mesh.SourceId, out var path)
                        ? path
                        : $"assets/{asset.AssetId}/geometry"));
        var conversion = VisualRenderingAdapter.ConvertScene(
            inputs,
            lights ?? VisualAssetSceneAdapter.DefaultLights(),
            options);
        diagnostics.AddRange(conversion.Diagnostics);

        var (minimum, maximum) = VisualAssetSceneAdapter.Bounds(evaluatedMeshes);
        return new VisualAssetScenePreview(
            conversion,
            minimum,
            maximum,
            diagnostics.ToImmutableArray(),
            VisualAssetSceneAdapter.AggregateStatus(
                conversion.Status,
                diagnostics));
    }
}