using Novolis.Visual.Definitions;

namespace Novolis.Visual.Materials;

/// <summary>
/// Builds a parametric MaterialOutput graph for one CAD stock or coating look.
/// </summary>
internal static class CadLookGraphBuilder
{
    public static MaterialGraph Build(
        string materialId,
        string displayName,
        MaterialValue finish,
        MaterialLayerKind kind,
        IEnumerable<string>? tags = null)
    {
        var registry = VisualNodeRegistry.CreateDefault();
        var outputDescriptor = RequireDescriptor(
            registry,
            VisualBuiltInNodeTypes.MaterialOutput);
        var outputId = StableNodeId(materialId, "output");
        var nodes = new List<VisualNode>
        {
            VisualNode.Create(
                outputId,
                outputDescriptor.TypeId,
                outputDescriptor.Version),
        };
        var connections = new List<VisualConnection>();
        var channels = new List<MaterialChannelBinding>();
        var parameters = new List<MaterialParameterDefinition>();

        AddColor(
            "base-color",
            "Base color",
            "Color",
            MaterialChannel.BaseColor,
            finish.BaseColor,
            "baseColor");
        AddScalar(
            "metallic",
            "Metallic",
            "Surface",
            MaterialChannel.Metallic,
            finish.Metallic,
            0,
            1,
            "metallic");
        AddScalar(
            "roughness",
            "Roughness",
            "Surface",
            MaterialChannel.Roughness,
            finish.Roughness,
            0,
            1,
            "roughness");
        AddColor(
            "emission-color",
            "Emission color",
            "Emission",
            MaterialChannel.EmissionColor,
            finish.EmissionColor,
            "emissionColor");
        AddScalar(
            "emission-strength",
            "Emission strength",
            "Emission",
            MaterialChannel.EmissionStrength,
            finish.EmissionStrength,
            0,
            100,
            "emissionStrength");
        AddScalar(
            "transmission",
            "Transmission",
            "Optics",
            MaterialChannel.Transmission,
            finish.Transmission,
            0,
            1,
            "transmission");
        AddScalar(
            "ior",
            "IOR",
            "Optics",
            MaterialChannel.Ior,
            finish.Ior,
            1,
            3,
            "ior");
        AddScalar(
            "absorption",
            "Absorption",
            "Optics",
            MaterialChannel.Absorption,
            finish.Absorption,
            0,
            100,
            "absorption");
        AddScalar(
            "clearcoat",
            "Clearcoat",
            "Finish",
            MaterialChannel.Clearcoat,
            finish.Clearcoat,
            0,
            1,
            "clearcoat");
        AddScalar(
            "anisotropy",
            "Anisotropy",
            "Surface",
            MaterialChannel.Anisotropy,
            finish.Anisotropy,
            -1,
            1,
            "anisotropy");
        AddScalar(
            "alpha",
            "Alpha",
            "Surface",
            MaterialChannel.Alpha,
            finish.Alpha,
            0,
            1,
            "alpha");
        AddScalar(
            "sheen",
            "Sheen",
            "Surface",
            MaterialChannel.Sheen,
            finish.Sheen,
            0,
            1,
            "sheen");
        AddScalar(
            "grain-mm",
            "Grain mm",
            "Finish",
            MaterialChannel.GrainMm,
            finish.GrainMm,
            0,
            20,
            "grainMm");
        AddScalar(
            "relief-mm",
            "Relief mm",
            "Finish",
            MaterialChannel.ReliefMm,
            finish.ReliefMm,
            0,
            5,
            "reliefMm");
        AddScalar(
            "coat-thickness-mm",
            "Coat thickness mm",
            "Finish",
            MaterialChannel.CoatThicknessMm,
            finish.CoatThicknessMm,
            0,
            2,
            "coatThicknessMm");
        AddScalar(
            "pattern",
            "Pattern",
            "Maps",
            MaterialChannel.Pattern,
            finish.Pattern,
            0,
            5,
            "pattern");
        AddScalar(
            "pattern-scale-mm",
            "Pattern scale mm",
            "Maps",
            MaterialChannel.PatternScaleMm,
            finish.PatternScaleMm,
            0,
            40,
            "patternScaleMm");
        AddScalar(
            "pattern-contrast",
            "Pattern contrast",
            "Maps",
            MaterialChannel.PatternContrast,
            finish.PatternContrast,
            0,
            1,
            "patternContrast");
        AddColor(
            "pattern-color",
            "Pattern color",
            "Maps",
            MaterialChannel.PatternColor,
            finish.PatternColor,
            "patternColor");
        AddText(
            "albedo-map",
            "Albedo map",
            "Maps",
            MaterialChannel.AlbedoMap,
            finish.AlbedoMap,
            "albedoMap");
        AddText(
            "bump-map",
            "Bump map",
            "Maps",
            MaterialChannel.BumpMap,
            finish.BumpMap,
            "bumpMap");
        AddText(
            "normal-map",
            "Normal map",
            "Maps",
            MaterialChannel.NormalMap,
            finish.NormalMap,
            "normalMap");

        var materialContract = RequirePort(
            outputDescriptor,
            "material",
            PortDirection.Output).Contract;
        var output = new VisualOutput(
            "material",
            "Material",
            new VisualPortReference(outputId, new PortId("material")),
            materialContract);
        var recipe = new VisualRecipe(
            materialId + ".graph",
            nodes,
            connections,
            outputs: [output]);
        return new MaterialGraph(
            materialId,
            displayName,
            recipe,
            channels,
            parameters,
            [
                new MaterialLayer(
                    kind == MaterialLayerKind.Coating ? "coating" : "stock",
                    displayName,
                    0,
                    kind: kind,
                    finish: finish),
            ],
            tags ?? (kind == MaterialLayerKind.Coating ? ["coating"] : ["stock"]));

        void AddColor(
            string id,
            string name,
            string group,
            MaterialChannel channel,
            ColorValue value,
            string targetPort)
        {
            var descriptor = RequireDescriptor(
                registry,
                VisualBuiltInNodeTypes.ConstantColor);
            var nodeId = StableNodeId(materialId, id);
            var source = RequirePort(
                descriptor,
                "value",
                PortDirection.Output);
            nodes.Add(
                VisualNode.Create(
                    nodeId,
                    descriptor.TypeId,
                    descriptor.Version,
                    [new KeyValuePair<string, VisualValue>("value", value)]));
            Connect(nodeId, source, targetPort);
            channels.Add(
                new MaterialChannelBinding(
                    channel,
                    new VisualPortReference(nodeId, source.Id),
                    source.Contract));
            parameters.Add(
                new MaterialParameterDefinition(
                    id,
                    name,
                    source.Contract,
                    value,
                    new VisualParameterEditorMetadata(
                        VisualParameterControlKind.Color,
                        name,
                        group,
                        name),
                    isInstanceEditable: true,
                    target: new MaterialParameterTarget(nodeId, "value")));
        }

        void AddScalar(
            string id,
            string name,
            string group,
            MaterialChannel channel,
            double value,
            double minimum,
            double maximum,
            string targetPort)
        {
            var descriptor = RequireDescriptor(
                registry,
                VisualBuiltInNodeTypes.ConstantScalar);
            var nodeId = StableNodeId(materialId, id);
            var source = RequirePort(
                descriptor,
                "value",
                PortDirection.Output);
            var scalar = new ScalarValue(value);
            nodes.Add(
                VisualNode.Create(
                    nodeId,
                    descriptor.TypeId,
                    descriptor.Version,
                    [new KeyValuePair<string, VisualValue>("value", scalar)]));
            Connect(nodeId, source, targetPort);
            channels.Add(
                new MaterialChannelBinding(
                    channel,
                    new VisualPortReference(nodeId, source.Id),
                    source.Contract));
            parameters.Add(
                new MaterialParameterDefinition(
                    id,
                    name,
                    source.Contract,
                    scalar,
                    new VisualParameterEditorMetadata(
                        VisualParameterControlKind.Slider,
                        name,
                        group,
                        name,
                        minimum: minimum,
                        maximum: maximum,
                        step: 0.01),
                    isInstanceEditable: true,
                    target: new MaterialParameterTarget(nodeId, "value")));
        }

        void AddText(
            string id,
            string name,
            string group,
            MaterialChannel channel,
            string? value,
            string targetPort)
        {
            var descriptor = RequireDescriptor(
                registry,
                VisualBuiltInNodeTypes.ConstantText);
            var nodeId = StableNodeId(materialId, id);
            var source = RequirePort(
                descriptor,
                "value",
                PortDirection.Output);
            var text = new TextValue(value ?? string.Empty);
            nodes.Add(
                VisualNode.Create(
                    nodeId,
                    descriptor.TypeId,
                    descriptor.Version,
                    [new KeyValuePair<string, VisualValue>("value", text)]));
            Connect(nodeId, source, targetPort);
            channels.Add(
                new MaterialChannelBinding(
                    channel,
                    new VisualPortReference(nodeId, source.Id),
                    source.Contract));
            parameters.Add(
                new MaterialParameterDefinition(
                    id,
                    name,
                    source.Contract,
                    text,
                    new VisualParameterEditorMetadata(
                        VisualParameterControlKind.Text,
                        name,
                        group,
                        name),
                    isInstanceEditable: true,
                    target: new MaterialParameterTarget(nodeId, "value")));
        }

        void Connect(
            NodeId sourceNode,
            VisualPortDescriptor source,
            string targetPort)
        {
            var target = RequirePort(
                outputDescriptor,
                targetPort,
                PortDirection.Input);
            connections.Add(
                new VisualConnection(
                    StableConnectionId(materialId, targetPort),
                    new VisualPortReference(sourceNode, source.Id),
                    new VisualPortReference(outputId, target.Id),
                    source.Contract,
                    target.Contract));
        }
    }

    private static VisualNodeDescriptor RequireDescriptor(
        VisualNodeRegistry registry,
        string typeId) =>
        registry.TryGetDescriptor(typeId, out var descriptor) &&
        descriptor is not null
            ? descriptor
            : throw new InvalidOperationException(
                $"Node descriptor '{typeId}' is not registered.");

    private static VisualPortDescriptor RequirePort(
        VisualNodeDescriptor descriptor,
        string portId,
        PortDirection direction) =>
        descriptor.Ports.FirstOrDefault(
            port => port.Id == new PortId(portId) &&
                    port.Direction == direction)
        ?? throw new InvalidOperationException(
            $"Port '{portId}' is not available on '{descriptor.TypeId}'.");

    private static NodeId StableNodeId(string materialId, string name)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(
                "cad.look|" + materialId + "|" + name));
        return new NodeId(new Guid(bytes.AsSpan(0, 16)));
    }

    private static ConnectionId StableConnectionId(
        string materialId,
        string targetPort)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(
                "cad.look.conn|" + materialId + "|" + targetPort));
        return new ConnectionId(new Guid(bytes.AsSpan(0, 16)));
    }
}
