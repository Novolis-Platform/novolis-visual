using Novolis.Visual.Definitions;

namespace Novolis.Visual.Materials;

/// <summary>
/// Rebuilds a layer finish from exposed look parameters so stack, graph, and
/// inspector stay projections of one recipe.
/// </summary>
public static class MaterialLookFinish
{
    public static MaterialGraph SyncLayers(MaterialGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (graph.Parameters.Length == 0 ||
            graph.Layers.All(layer => layer.Finish is null))
        {
            return graph;
        }

        var layers = graph.Layers.Select(layer =>
            layer.Finish is null
                ? layer
                : new MaterialLayer(
                    layer.Id,
                    layer.Name,
                    layer.Order,
                    layer.Weight,
                    layer.Muted,
                    layer.Solo,
                    layer.Kind,
                    FromGraph(graph, layer.Finish)));
        return new MaterialGraph(
            graph.MaterialId,
            graph.DisplayName,
            graph.Recipe,
            graph.Channels,
            graph.Parameters,
            layers,
            graph.Tags,
            graph.ModuleVersion,
            graph.Dependencies);
    }

    public static MaterialValue FromGraph(
        MaterialGraph graph,
        MaterialValue? fallback = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        fallback ??= graph.Layers.Select(layer => layer.Finish)
            .FirstOrDefault(finish => finish is not null)
            ?? new MaterialValue(
                graph.MaterialId,
                VisualMaterialModel.StandardPbr,
                new ColorValue(0.75, 0.75, 0.78));

        var transmission = Scalar(graph, "transmission", fallback.Transmission);
        return new MaterialValue(
            fallback.MaterialId,
            transmission > 0.001
                ? VisualMaterialModel.Glass
                : VisualMaterialModel.StandardPbr,
            Color(graph, "base-color", fallback.BaseColor),
            Scalar(graph, "roughness", fallback.Roughness),
            Scalar(graph, "metallic", fallback.Metallic),
            Color(graph, "emission-color", fallback.EmissionColor),
            Scalar(graph, "emission-strength", fallback.EmissionStrength),
            transmission,
            Scalar(graph, "ior", fallback.Ior),
            Scalar(graph, "absorption", fallback.Absorption),
            Scalar(graph, "clearcoat", fallback.Clearcoat),
            Scalar(graph, "anisotropy", fallback.Anisotropy),
            Scalar(graph, "alpha", fallback.Alpha),
            fallback.ThinWall,
            Scalar(graph, "sheen", fallback.Sheen),
            Scalar(graph, "grain-mm", fallback.GrainMm),
            Scalar(graph, "relief-mm", fallback.ReliefMm),
            Scalar(graph, "coat-thickness-mm", fallback.CoatThicknessMm),
            fallback.Surface,
            Scalar(graph, "pattern", fallback.Pattern),
            Scalar(graph, "pattern-scale-mm", fallback.PatternScaleMm),
            Scalar(graph, "pattern-contrast", fallback.PatternContrast),
            Color(graph, "pattern-color", fallback.PatternColor),
            albedoMap: Text(graph, "albedo-map", fallback.AlbedoMap),
            bumpMap: Text(graph, "bump-map", fallback.BumpMap),
            normalMap: Text(graph, "normal-map", fallback.NormalMap));
    }

    private static double Scalar(
        MaterialGraph graph,
        string parameterId,
        double fallback) =>
        graph.FindParameter(parameterId)?.DefaultValue is ScalarValue scalar
            ? scalar.Value
            : fallback;

    private static ColorValue Color(
        MaterialGraph graph,
        string parameterId,
        ColorValue fallback) =>
        graph.FindParameter(parameterId)?.DefaultValue as ColorValue
        ?? fallback;

    private static string? Text(
        MaterialGraph graph,
        string parameterId,
        string? fallback) =>
        graph.FindParameter(parameterId)?.DefaultValue is TextValue text
            ? text.Value
            : fallback;
}
