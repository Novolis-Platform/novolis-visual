using System.Numerics;
using Novolis.Rendering.Scene;
using Novolis.Visual.Compile;
using Novolis.Visual.Definitions;

namespace Novolis.Visual.Adapters.Rendering;

/// <summary>
/// Lowers evaluated scene, light, volume, emitter, decal, and effect values
/// into existing rendering-owned definitions and explicit feature buckets.
/// </summary>
public static class VisualSceneFeatureAdapter
{
    public static VisualSceneFeaturePlan Lower(
        IEnumerable<VisualValue> values,
        string? sourcePath = null)
    {
        ArgumentNullException.ThrowIfNull(values);
        var collector = new VisualSceneFeatureCollector();
        foreach (var value in values)
        {
            collector.Collect(value, sourcePath);
        }

        return collector.ToPlan();
    }
}
