using Novolis.Visual.Assets;
using Novolis.Visual.Definitions;

namespace Novolis.Visual.Presets;

internal static class PresetAssetRecipeBuilder
{
    public static AssetRecipe Build(
        string id,
        string name,
        IReadOnlyList<VisualPresetCatalog.AssetPart> parts,
        IReadOnlyList<AssetMaterialSlot> slots,
        IReadOnlyList<AssetParameterDefinition> parameters,
        IEnumerable<string>? tags,
        IReadOnlyList<VisualPresetCatalog.AssetFeature>? features)
    {
        var registry = VisualNodeRegistry.CreateDefault();
        var nodes = new List<VisualNode>();
        var outputs = new List<VisualOutput>();
        var components = new List<AssetComponent>();
        var nextNode = 1;
        foreach (var part in parts)
        {
            AddPart(
                registry,
                part,
                nodes,
                outputs,
                components,
                ref nextNode);
        }

        AddFeatures(features, components);
        var graph = CreateGraph(id, nodes, parameters, outputs);
        return new AssetRecipe(id, name, graph, components, slots, parameters, tags);
    }

    private static void AddPart(
        VisualNodeRegistry registry,
        VisualPresetCatalog.AssetPart part,
        List<VisualNode> nodes,
        List<VisualOutput> outputs,
        List<AssetComponent> components,
        ref int nextNode)
    {
        var nodeId = NodeId.Parse($"300000000000000000000000{nextNode++:D8}");
        var descriptor = GetDescriptor(registry, VisualBuiltInNodeTypes.ConstantGeometry);
        var output = descriptor.Ports.Single(port => port.Direction == PortDirection.Output);
        nodes.Add(
            VisualNode.Create(
                nodeId,
                VisualBuiltInNodeTypes.ConstantGeometry,
                descriptor.Version,
                [
                    new KeyValuePair<string, VisualValue>(
                        "value",
                        new GeometryValue(
                            part.GeometryId,
                            GeometryKind.Mesh,
                            CoordinateSpace.Object,
                            VisualUnit.Meters)),
                ]));
        var source = new VisualPortReference(nodeId, output.Id);
        outputs.Add(new VisualOutput(part.Id, part.Name, source, output.Contract));
        components.Add(
            new AssetComponent(
                part.Id,
                part.Name,
                AssetComponentKind.Geometry,
                source,
                geometry: part.Geometry));
        components.Add(
            new AssetComponent(
                part.Id + ".material",
                part.Name + " material",
                AssetComponentKind.MaterialBinding,
                source,
                part.MaterialSlotId));
    }

    private static void AddFeatures(
        IReadOnlyList<VisualPresetCatalog.AssetFeature>? features,
        List<AssetComponent> components)
    {
        foreach (var feature in features ?? [])
        {
            var source = components
                .FirstOrDefault(component => component.Id == feature.PartId)
                ?.Source
                ?? throw new InvalidOperationException(
                    $"Asset feature '{feature.Id}' references unknown part '{feature.PartId}'.");
            components.Add(
                new AssetComponent(
                    feature.Id,
                    feature.Name,
                    feature.Kind,
                    source));
        }
    }

    private static VisualRecipe CreateGraph(
        string id,
        List<VisualNode> nodes,
        IReadOnlyList<AssetParameterDefinition> parameters,
        List<VisualOutput> outputs) =>
        new(
            id + ".graph",
            nodes,
            parameters: parameters.Select(
                parameter => new VisualParameter(
                    parameter.Id,
                    parameter.Name,
                    parameter.Contract,
                    parameter.DefaultValue)),
            outputs: outputs);

    private static VisualNodeDescriptor GetDescriptor(
        VisualNodeRegistry registry,
        string typeId) =>
        registry.TryGetDescriptor(typeId, out var descriptor) &&
        descriptor is not null
            ? descriptor
            : throw new InvalidOperationException($"Node '{typeId}' is not registered.");
}