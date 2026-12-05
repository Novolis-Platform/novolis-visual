using Novolis.Visual.Definitions;
using Novolis.Visual.Materials;

namespace Novolis.Visual.Presets;

internal sealed class PresetMaterialGraphBuilder
{
    private readonly VisualNodeRegistry registry;
    private readonly List<VisualNode> nodes = [];
    private readonly List<VisualConnection> connections = [];
    private readonly Dictionary<string, NodePort> constants =
        new(StringComparer.Ordinal);
    private readonly List<MaterialParameterDefinition> parameters = [];
    private int nextNode = 1;
    private int nextConnection = 1;
    private NodeId outputId;
    private VisualNodeDescriptor outputDescriptor = null!;

    private PresetMaterialGraphBuilder(VisualNodeRegistry registry) =>
        this.registry = registry;

    public static MaterialGraph Build(
        string id,
        string name,
        ColorValue baseColor,
        double roughness,
        double metallic,
        ColorValue emissionColor,
        double emissionStrength,
        double transmission,
        double ior,
        double absorption,
        double clearcoat,
        IEnumerable<VisualPresetCatalog.Exposed>? exposed,
        IEnumerable<string>? tags)
    {
        var builder = new PresetMaterialGraphBuilder(VisualNodeRegistry.CreateDefault());
        builder.AddMaterialOutputNode();
        builder.ConnectStandardChannels(
            baseColor,
            roughness,
            metallic,
            emissionColor,
            emissionStrength,
            transmission,
            ior,
            absorption,
            clearcoat);
        builder.AddExposedParameters(exposed);
        return builder.ToMaterialGraph(id, name, tags);
    }

    private void AddMaterialOutputNode()
    {
        outputId = NodeId.Parse($"100000000000000000000000{999:D8}");
        outputDescriptor = GetDescriptor(registry, VisualBuiltInNodeTypes.MaterialOutput);
        nodes.Add(
            VisualNode.Create(
                outputId,
                VisualBuiltInNodeTypes.MaterialOutput,
                outputDescriptor.Version));
    }

    private void ConnectStandardChannels(
        ColorValue baseColor,
        double roughness,
        double metallic,
        ColorValue emissionColor,
        double emissionStrength,
        double transmission,
        double ior,
        double absorption,
        double clearcoat)
    {
        Connect(AddColor("baseColor", baseColor), "baseColor");
        Connect(AddScalar("metallic", metallic), "metallic");
        Connect(AddScalar("roughness", roughness), "roughness");
        Connect(AddColor("emissionColor", emissionColor), "emissionColor");
        Connect(AddScalar("emissionStrength", emissionStrength), "emissionStrength");
        Connect(AddScalar("transmission", transmission), "transmission");
        Connect(AddScalar("ior", ior), "ior");
        Connect(AddScalar("absorption", absorption), "absorption");
        Connect(AddScalar("clearcoat", clearcoat), "clearcoat");
    }

    private void AddExposedParameters(IEnumerable<VisualPresetCatalog.Exposed>? exposed)
    {
        foreach (var item in exposed ?? [])
        {
            AddExposedParameter(item);
        }
    }

    private void AddExposedParameter(VisualPresetCatalog.Exposed item)
    {
        if (!constants.TryGetValue(item.TargetKey, out var target))
        {
            throw new InvalidOperationException(
                $"Material target '{item.TargetKey}' is not present.");
        }

        parameters.Add(
            new MaterialParameterDefinition(
                item.Id,
                item.Name,
                target.Contract,
                item.Value,
                new VisualParameterEditorMetadata(
                    item.Control,
                    item.Name,
                    item.Group,
                    minimum: item.Minimum,
                    maximum: item.Maximum,
                    step: item.Step),
                target: new MaterialParameterTarget(target.NodeId, "value")));
    }

    private MaterialGraph ToMaterialGraph(
        string id,
        string name,
        IEnumerable<string>? tags)
    {
        var materialContract = outputDescriptor.Ports
            .Single(port => port.Id == new PortId("material"))
            .Contract;
        var output = new VisualOutput(
            "material",
            "Material",
            new VisualPortReference(outputId, new PortId("material")),
            materialContract);
        var recipe = new VisualRecipe(
            id + ".graph",
            nodes,
            connections,
            outputs: [output]);
        return new MaterialGraph(
            id,
            name,
            recipe,
            [
                new MaterialChannelBinding(
                    MaterialChannel.Material,
                    output.Source,
                    materialContract),
            ],
            parameters,
            [new MaterialLayer("surface", "Surface", 0)],
            tags);
    }

    private NodePort AddColor(string key, ColorValue value) =>
        AddConstant(key, VisualBuiltInNodeTypes.ConstantColor, value);

    private NodePort AddScalar(string key, double value) =>
        AddConstant(
            key,
            VisualBuiltInNodeTypes.ConstantScalar,
            new ScalarValue(value));

    private NodePort AddConstant(string key, string typeId, VisualValue value)
    {
        var nodeId = NodeId.Parse($"100000000000000000000000{nextNode++:D8}");
        var descriptor = GetDescriptor(registry, typeId);
        var output = descriptor.Ports.Single(port => port.Direction == PortDirection.Output);
        nodes.Add(
            VisualNode.Create(
                nodeId,
                typeId,
                descriptor.Version,
                [new KeyValuePair<string, VisualValue>("value", value)]));
        var port = new NodePort(
            new VisualPortReference(nodeId, output.Id),
            output.Contract,
            nodeId);
        constants.Add(key, port);
        return port;
    }

    private void Connect(NodePort source, string targetPort)
    {
        var target = outputDescriptor.Ports.Single(
            port => port.Id == new PortId(targetPort));
        connections.Add(
            new VisualConnection(
                ConnectionId.Parse($"200000000000000000000000{nextConnection++:D8}"),
                source.Reference,
                new VisualPortReference(outputId, target.Id),
                source.Contract,
                target.Contract));
    }

    private static VisualNodeDescriptor GetDescriptor(
        VisualNodeRegistry registry,
        string typeId) =>
        registry.TryGetDescriptor(typeId, out var descriptor) &&
        descriptor is not null
            ? descriptor
            : throw new InvalidOperationException($"Node '{typeId}' is not registered.");

    private sealed record NodePort(
        VisualPortReference Reference,
        VisualTypeContract Contract,
        NodeId NodeId);
}