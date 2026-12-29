using Novolis.Visual.Definitions;

namespace Novolis.Visual.Materials;

/// <summary>
/// Blends an ordered material layer stack onto a resolved graph snapshot.
/// </summary>
public static class MaterialLayerEvaluator
{
    public static MaterialValue Evaluate(
        MaterialGraph graph,
        MaterialValue resolved)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(resolved);

        var layers = ActiveLayers(graph.Layers);
        if (layers.Count == 0)
        {
            return resolved;
        }

        var current = resolved;
        foreach (var layer in layers)
        {
            if (layer.Finish is null || layer.Weight <= 0)
            {
                continue;
            }

            current = Blend(current, layer);
        }

        return current;
    }

    private static List<MaterialLayer> ActiveLayers(
        IReadOnlyList<MaterialLayer> layers)
    {
        var visible = layers
            .Where(layer => !layer.Muted)
            .OrderBy(layer => layer.Order)
            .ThenBy(layer => layer.Id, StringComparer.Ordinal)
            .ToList();
        if (visible.Any(layer => layer.Solo))
        {
            visible = visible.Where(layer => layer.Solo).ToList();
        }

        return visible;
    }

    private static MaterialValue Blend(MaterialValue current, MaterialLayer layer)
    {
        var finish = layer.Finish!;
        var weight = layer.Weight;
        return layer.Kind switch
        {
            MaterialLayerKind.Stock => finish,
            MaterialLayerKind.Emission => new MaterialValue(
                current.MaterialId,
                current.Model,
                current.BaseColor,
                current.Roughness,
                current.Metallic,
                LerpColor(current.EmissionColor, finish.EmissionColor, weight),
                Lerp(current.EmissionStrength, finish.EmissionStrength, weight),
                current.Transmission,
                current.Ior,
                current.Absorption,
                current.Clearcoat,
                current.Anisotropy,
                current.Alpha,
                current.ThinWall,
                current.Sheen,
                current.GrainMm,
                current.ReliefMm,
                current.CoatThicknessMm,
                current.Surface,
                current.Pattern,
                current.PatternScaleMm,
                current.PatternContrast,
                current.PatternColor,
                current.AlbedoMap,
                current.BumpMap,
                current.NormalMap),
            _ => new MaterialValue(
                current.MaterialId,
                current.Model,
                LerpColor(current.BaseColor, finish.BaseColor, weight),
                Lerp(current.Roughness, finish.Roughness, weight),
                Lerp(current.Metallic, finish.Metallic, weight),
                current.EmissionColor,
                current.EmissionStrength,
                Lerp(current.Transmission, finish.Transmission, weight),
                Lerp(current.Ior, finish.Ior, weight),
                current.Absorption,
                Math.Max(current.Clearcoat, finish.Clearcoat * weight),
                Lerp(current.Anisotropy, finish.Anisotropy, weight),
                Lerp(current.Alpha, finish.Alpha, weight),
                current.ThinWall,
                Math.Max(current.Sheen, finish.Sheen * weight),
                finish.GrainMm > 0 ? finish.GrainMm : current.GrainMm,
                finish.ReliefMm > 0 ? finish.ReliefMm : current.ReliefMm,
                Math.Max(current.CoatThicknessMm, finish.CoatThicknessMm * weight),
                finish.Surface ?? current.Surface,
                finish.Pattern > 0 ? finish.Pattern : current.Pattern,
                finish.PatternScaleMm > 0 ? finish.PatternScaleMm : current.PatternScaleMm,
                finish.PatternContrast > 0 ? finish.PatternContrast : current.PatternContrast,
                finish.Pattern > 0 ? finish.PatternColor : current.PatternColor,
                finish.AlbedoMap ?? current.AlbedoMap,
                finish.BumpMap ?? current.BumpMap,
                finish.NormalMap ?? current.NormalMap),
        };
    }

    private static double Lerp(double from, double to, double weight) =>
        from + ((to - from) * weight);

    private static ColorValue LerpColor(ColorValue from, ColorValue to, double weight) =>
        new(
            Lerp(from.Red, to.Red, weight),
            Lerp(from.Green, to.Green, weight),
            Lerp(from.Blue, to.Blue, weight));
}
