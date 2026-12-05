using System.Collections.Immutable;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Novolis.Modeling;
using Novolis.Rendering.Materials;
using Novolis.Rendering.Scene;
using Novolis.Visual.Assets;
using Novolis.Visual.Compile;
using Novolis.Visual.Definitions;

namespace Novolis.Visual.Adapters.Rendering;

/// <summary>
/// Converts portable asset component metadata into the existing Modeling scene
/// evaluator and Rendering scene contract. The adapter is intentionally
/// unaware of catalog entries, product templates, or asset identifiers.
/// </summary>
public static class VisualAssetSceneAdapter
{
    /// <summary>
    /// Builds and lowers one asset assembly using its serialized component
    /// geometry and material-slot bindings.
    /// </summary>
    public static VisualAssetScenePreview Convert(
        AssetRecipe asset,
        AssetInstance? instance,
        IReadOnlyDictionary<string, IMaterial> materials,
        IMaterial fallbackMaterial,
        IReadOnlyList<LightDefinition>? lights = null,
        RenderingAdapterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(fallbackMaterial);

        return VisualAssetSceneBuilder.Build(
            asset,
            instance,
            materials,
            fallbackMaterial,
            lights,
            options);
    }

    internal static IReadOnlyDictionary<string, string> BuildMaterialSlotMap(
        AssetRecipe asset) =>
        asset.Components
            .Where(component =>
                component.Kind == AssetComponentKind.MaterialBinding &&
                component.MaterialSlotId is not null)
            .GroupBy(
                component => SourceKey(component.Source),
                StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(component => component.MaterialSlotId!)
                    .First(),
                StringComparer.Ordinal);

    internal static AssetGeometryDefinition? TryReadGeometry(
        AssetRecipe asset,
        AssetComponent component)
    {
        var node = asset.Graph.Nodes.FirstOrDefault(
            candidate => candidate.Id == component.Source.NodeId);
        if (node?.Values.TryGetValue("value", out var value) != true ||
            value is not GeometryValue geometry)
        {
            return null;
        }

        return new AssetGeometryDefinition(
            geometry.AssetId,
            AssetGeometryPrimitive.Box);
    }

    internal static AssetGeometryDefinition CreateFallbackGeometry(
        AssetRecipe asset,
        AssetComponent component) =>
        new(
            $"{asset.AssetId}.{component.Id}.fallback",
            AssetGeometryPrimitive.Box);

    internal static IEnumerable<AssetGeometrySpec> ExpandGeometry(
        AssetRecipe asset,
        AssetInstance? instance,
        AssetComponent component,
        AssetGeometryDefinition geometry,
        ICollection<VisualRenderingDiagnostic> diagnostics)
    {
        var size = ResolveVector(
            geometry.Size,
            geometry.SizeBindings,
            asset,
            instance);
        var position = ResolveVector(
            geometry.Position,
            geometry.PositionBindings,
            asset,
            instance);
        var rotation = ToVector(geometry.RotationDegrees);
        var repeat = geometry.Repeat;
        var count = repeat is null
            ? 1
            : ResolveCount(repeat, asset, instance);

        if (geometry.Primitive == AssetGeometryPrimitive.Text)
        {
            var text = ResolveText(
                geometry.TextParameterId,
                asset,
                instance);
            var spacing = geometry.TextSpacingParameterId is null
                ? 0.1
                : ResolveScalar(
                    geometry.TextSpacingParameterId,
                    asset,
                    instance,
                    0.1);
            return ExpandText(
                component,
                text,
                size,
                position,
                spacing,
                diagnostics);
        }

        return BuildRepeatedGeometrySpecs(
            geometry,
            component,
            size,
            position,
            rotation,
            repeat,
            count);
    }

    private static IEnumerable<AssetGeometrySpec> BuildRepeatedGeometrySpecs(
        AssetGeometryDefinition geometry,
        AssetComponent component,
        Vector3 size,
        Vector3 position,
        Vector3 rotation,
        AssetGeometryRepeat? repeat,
        int count)
    {
        var primitive = ToModelingPrimitive(geometry.Primitive);
        var specs = new List<AssetGeometrySpec>();
        for (var index = 0; index < count; index++)
        {
            var repeated = RepeatTransform(position, rotation, repeat, index, count);
            specs.Add(
                new AssetGeometrySpec(
                    $"{geometry.GeometryId}-{index:D3}",
                    component.Name,
                    primitive,
                    size,
                    repeated.Position,
                    repeated.Rotation));
        }

        return specs;
    }

    private static IEnumerable<AssetGeometrySpec> ExpandText(
        AssetComponent component,
        string text,
        Vector3 size,
        Vector3 position,
        double spacing,
        ICollection<VisualRenderingDiagnostic> diagnostics)
    {
        var cell = global::System.Math.Max(0.01f, size.Y / 7f);
        var depth = global::System.Math.Max(0.01f, size.Z);
        var advance = cell * 6f + (float)spacing;
        var start = -global::System.Math.Max(0, text.Length - 1) *
                    advance *
                    0.5f;
        var specs = new List<AssetGeometrySpec>();
        for (var characterIndex = 0; characterIndex < text.Length; characterIndex++)
        {
            AppendGlyphSpecs(
                specs,
                component,
                text[characterIndex],
                characterIndex,
                cell,
                depth,
                advance,
                start,
                position);
        }

        if (specs.Count == 0)
        {
            diagnostics.Add(
                RenderingAdapterDiagnostics.Warning(
                    "VRA503",
                    $"Text component '{component.Id}' has no visible glyphs.",
                    $"components/{component.Id}",
                    "visual.asset.text.v1"));
        }

        return specs;
    }

    private static void AppendGlyphSpecs(
        List<AssetGeometrySpec> specs,
        AssetComponent component,
        char character,
        int characterIndex,
        float cell,
        float depth,
        float advance,
        float start,
        Vector3 position)
    {
        var glyph = Glyph(character);
        for (var row = 0; row < glyph.Length; row++)
        {
            AppendGlyphRow(
                specs,
                component,
                glyph[row],
                characterIndex,
                row,
                cell,
                depth,
                advance,
                start,
                position);
        }
    }

    private static void AppendGlyphRow(
        List<AssetGeometrySpec> specs,
        AssetComponent component,
        string rowPattern,
        int characterIndex,
        int row,
        float cell,
        float depth,
        float advance,
        float start,
        Vector3 position)
    {
        for (var column = 0; column < rowPattern.Length; column++)
        {
            if (rowPattern[column] != '#')
            {
                continue;
            }

            specs.Add(
                new AssetGeometrySpec(
                    $"text-{characterIndex:D3}-{row:D2}-{column:D2}",
                    component.Name,
                    MeshPrimitiveKind.Box,
                    new Vector3(cell, cell, depth),
                    new Vector3(
                        start +
                        characterIndex * advance +
                        column * cell,
                        position.Y +
                        (3f - row) * cell,
                        position.Z),
                    Vector3.Zero));
        }
    }

    private static string[] Glyph(char value) =>
        char.ToUpperInvariant(value) switch
        {
            'A' => [".###.", "#...#", "#####", "#...#", "#...#"],
            'B' => ["####.", "#...#", "####.", "#...#", "####."],
            'C' => [".####", "#....", "#....", "#....", ".####"],
            'D' => ["####.", "#...#", "#...#", "#...#", "####."],
            'E' => ["#####", "#....", "####.", "#....", "#####"],
            'F' => ["#####", "#....", "####.", "#....", "#...."],
            'G' => [".####", "#....", "#.###", "#...#", ".###."],
            'H' => ["#...#", "#...#", "#####", "#...#", "#...#"],
            'I' => ["#####", "..#..", "..#..", "..#..", "#####"],
            'J' => ["..###", "...#.", "...#.", "#..#.", ".##.."],
            'K' => ["#..#.", "#.#..", "##...", "#.#..", "#..#."],
            'L' => ["#....", "#....", "#....", "#....", "#####"],
            'M' => ["#...#", "##.##", "#.#.#", "#...#", "#...#"],
            'N' => ["#...#", "##..#", "#.#.#", "#..##", "#...#"],
            'O' => [".###.", "#...#", "#...#", "#...#", ".###."],
            'P' => ["####.", "#...#", "####.", "#....", "#...."],
            'Q' => [".###.", "#...#", "#.#.#", "#..##", ".####"],
            'R' => ["####.", "#...#", "####.", "#.#..", "#..#."],
            'S' => [".####", "#....", ".###.", "....#", "####."],
            'T' => ["#####", "..#..", "..#..", "..#..", "..#.."],
            'U' => ["#...#", "#...#", "#...#", "#...#", ".###."],
            'V' => ["#...#", "#...#", "#...#", ".#.#.", "..#.."],
            'W' => ["#...#", "#...#", "#.#.#", "##.##", "#...#"],
            'X' => ["#...#", ".#.#.", "..#..", ".#.#.", "#...#"],
            'Y' => ["#...#", ".#.#.", "..#..", "..#..", "..#.."],
            'Z' => ["#####", "...#.", "..#..", ".#...", "#####"],
            _ => ["#####", "....#", "...#.", "..#..", ".#..."],
        };

    private static (Vector3 Position, Vector3 Rotation) RepeatTransform(
        Vector3 position,
        Vector3 rotation,
        AssetGeometryRepeat? repeat,
        int index,
        int count)
    {
        if (repeat is null || count == 1)
        {
            return (position, rotation);
        }

        if (repeat.Pattern == AssetGeometryRepeatPattern.Linear)
        {
            var offset = (float)((index - (count - 1) * 0.5) * repeat.Spacing);
            return (
                position + AxisVector(repeat.Axis) * offset,
                rotation);
        }

        var angle = (float)(
            index * global::System.Math.PI * 2d / count);
        var radius = position.LengthSquared() > 1e-8f
            ? MathF.Sqrt(position.X * position.X + position.Z * position.Z)
            : (float)global::System.Math.Abs(repeat.Spacing);
        var centerY = position.Y;
        var baseAngle = position.LengthSquared() > 1e-8f
            ? MathF.Atan2(position.Z, position.X)
            : 0f;
        var radial = baseAngle + angle;
        var radialPosition = new Vector3(
            MathF.Cos(radial) * radius,
            centerY,
            MathF.Sin(radial) * radius);
        return (
            radialPosition,
            rotation + new Vector3(0, angle * 180f / MathF.PI, 0));
    }

    private static int ResolveCount(
        AssetGeometryRepeat repeat,
        AssetRecipe asset,
        AssetInstance? instance)
    {
        var value = repeat.CountParameterId is null
            ? repeat.FixedCount
            : (int)global::System.Math.Round(
                ResolveScalar(
                    repeat.CountParameterId,
                    asset,
                    instance,
                    repeat.FixedCount));
        return global::System.Math.Clamp(
            value,
            repeat.MinimumCount,
            repeat.MaximumCount);
    }

    private static Vector3 ResolveVector(
        IReadOnlyList<double> values,
        IEnumerable<AssetGeometryParameterBinding> bindings,
        AssetRecipe asset,
        AssetInstance? instance)
    {
        var result = ToVector(values);
        foreach (var binding in bindings)
        {
            result[binding.Component] =
                (float)(ResolveScalar(
                            binding.ParameterId,
                            asset,
                            instance,
                            result[binding.Component]) *
                        binding.Multiplier +
                        binding.Offset);
        }

        return result;
    }

    private static double ResolveScalar(
        string parameterId,
        AssetRecipe asset,
        AssetInstance? instance,
        double fallback)
    {
        var value = ResolveValue(parameterId, asset, instance);
        return value switch
        {
            ScalarValue scalar => scalar.Value,
            IntegerValue integer => integer.Value,
            _ => fallback,
        };
    }

    private static string ResolveText(
        string? parameterId,
        AssetRecipe asset,
        AssetInstance? instance) =>
        parameterId is null
            ? string.Empty
            : ResolveValue(parameterId, asset, instance) is TextValue text
                ? text.Value
                : string.Empty;

    private static VisualValue? ResolveValue(
        string parameterId,
        AssetRecipe asset,
        AssetInstance? instance)
    {
        var parameter = asset.FindParameter(parameterId);
        if (parameter is null)
        {
            return null;
        }

        if (instance is not null &&
            string.Equals(
                instance.Parent.AssetId,
                asset.AssetId,
                StringComparison.Ordinal) &&
            instance.Overrides.TryGetValue(parameterId, out var overrideValue))
        {
            return overrideValue;
        }

        return parameter.DefaultValue;
    }

    private static MeshPrimitiveKind ToModelingPrimitive(
        AssetGeometryPrimitive primitive) =>
        primitive switch
        {
            AssetGeometryPrimitive.Box => MeshPrimitiveKind.Box,
            AssetGeometryPrimitive.Sphere => MeshPrimitiveKind.Sphere,
            AssetGeometryPrimitive.Plane => MeshPrimitiveKind.Plane,
            AssetGeometryPrimitive.Cylinder => MeshPrimitiveKind.Cylinder,
            AssetGeometryPrimitive.Cone => MeshPrimitiveKind.Cone,
            AssetGeometryPrimitive.Capsule => MeshPrimitiveKind.Capsule,
            AssetGeometryPrimitive.Torus => MeshPrimitiveKind.Torus,
            AssetGeometryPrimitive.Pyramid => MeshPrimitiveKind.Pyramid,
            AssetGeometryPrimitive.Disc => MeshPrimitiveKind.Disc,
            AssetGeometryPrimitive.Tube => MeshPrimitiveKind.Tube,
            _ => MeshPrimitiveKind.Box,
        };

    private static Vector3 AxisVector(AssetGeometryAxis axis) =>
        axis switch
        {
            AssetGeometryAxis.Y => Vector3.UnitY,
            AssetGeometryAxis.Z => Vector3.UnitZ,
            _ => Vector3.UnitX,
        };

    private static Vector3 ToVector(IReadOnlyList<double> values) =>
        new((float)values[0], (float)values[1], (float)values[2]);

    internal static string SourceKey(VisualPortReference source) =>
        $"{source.NodeId}:{source.PortId.Value}";

    internal static Guid StableGuid(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return new Guid(hash.AsSpan(0, 16));
    }

    internal static (Vector3 Minimum, Vector3 Maximum) Bounds(
        IReadOnlyList<EvaluatedMesh> meshes)
    {
        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);
        foreach (var mesh in meshes)
        {
            foreach (var vertex in mesh.Vertices)
            {
                var world = Vector3.Transform(vertex, mesh.World);
                minimum = Vector3.Min(minimum, world);
                maximum = Vector3.Max(maximum, world);
            }
        }

        return float.IsPositiveInfinity(minimum.X)
            ? (Vector3.Zero, Vector3.One)
            : (minimum, maximum);
    }

    internal static IReadOnlyList<LightDefinition> DefaultLights() =>
    [
        new(
            Novolis.Rendering.Scene.LightKind.Directional,
            Vector3.Normalize(new Vector3(-0.45f, -0.7f, -0.35f)),
            new Vector3(1f, 0.94f, 0.86f),
            3.5f),
        new(
            Novolis.Rendering.Scene.LightKind.Point,
            new Vector3(-3f, 5f, 4f),
            new Vector3(0.5f, 0.7f, 1f),
            90f),
        new(
            Novolis.Rendering.Scene.LightKind.Point,
            new Vector3(4f, 2f, -3f),
            new Vector3(1f, 0.35f, 0.12f),
            45f),
    ];

    internal static VisualCapabilityStatus AggregateStatus(
        VisualCapabilityStatus conversionStatus,
        IEnumerable<VisualRenderingDiagnostic> diagnostics)
    {
        if (conversionStatus == VisualCapabilityStatus.Unsupported ||
            diagnostics.Any(diagnostic =>
                diagnostic.Severity == VisualCompileDiagnosticSeverity.Error))
        {
            return VisualCapabilityStatus.Unsupported;
        }

        return conversionStatus;
    }

}
