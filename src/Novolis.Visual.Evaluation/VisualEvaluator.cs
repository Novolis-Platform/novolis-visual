using System.Numerics;
using Novolis.Visual.Compile;
using Novolis.Visual.Definitions;

namespace Novolis.Visual.Evaluation;

/// <summary>
/// Deterministic CPU reference evaluator for the normalized visual IR.
/// </summary>
public static class VisualEvaluator
{
    public static VisualEvaluationResult Evaluate(
        VisualIR ir,
        VisualEvaluationContext? context = null,
        VisualEvaluationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(ir);
        var effectiveContext = context ?? VisualEvaluationContext.Default;
        var effectiveOptions = options ?? VisualEvaluationOptions.Default;
        var diagnostics = ir.Diagnostics.ToList();

        if (!ir.Success && !effectiveOptions.EvaluateWhenCompilationHasErrors)
        {
            return new VisualEvaluationResult(diagnostics: diagnostics);
        }

        var session = new EvaluationSession(
            ir,
            effectiveContext,
            effectiveOptions,
            diagnostics);
        session.EvaluateAllNodes();
        var outputs = session.CollectOutputs();

        return new VisualEvaluationResult(
            outputs,
            effectiveOptions.IncludeTrace ? session.Traces : [],
            diagnostics);
    }

    private sealed class EvaluationSession
    {
        private readonly VisualIR ir;
        private readonly VisualEvaluationContext context;
        private readonly VisualEvaluationOptions options;
        private readonly ICollection<VisualDiagnostic> diagnostics;
        private readonly Dictionary<NodeId, VisualIRNode> nodes;
        private readonly Dictionary<NodeId, VisualValue> values = new();
        private readonly HashSet<NodeId> visiting = new();

        public EvaluationSession(
            VisualIR ir,
            VisualEvaluationContext context,
            VisualEvaluationOptions options,
            ICollection<VisualDiagnostic> diagnostics)
        {
            this.ir = ir;
            this.context = context;
            this.options = options;
            this.diagnostics = diagnostics;
            nodes = ir.Nodes.ToDictionary(node => node.Id);
        }

        public List<VisualEvaluationTrace> Traces { get; } = [];

        public void EvaluateAllNodes()
        {
            foreach (var node in ir.Nodes)
            {
                EvaluateNode(node.Id);
            }
        }

        public List<KeyValuePair<string, VisualValue>> CollectOutputs()
        {
            var outputs = new List<KeyValuePair<string, VisualValue>>();
            foreach (var output in ir.Outputs)
            {
                if (!nodes.ContainsKey(output.SourceNodeId))
                {
                    diagnostics.Add(new(
                        VisualDiagnosticSeverity.Error,
                        "EVAL010",
                        $"Output '{output.Id}' points to a missing IR node."));
                    continue;
                }

                outputs.Add(
                    new(
                        output.Id,
                        EvaluateNode(output.SourceNodeId)));
            }

            return outputs;
        }

        public VisualValue EvaluateNode(NodeId nodeId)
        {
            if (values.TryGetValue(nodeId, out var cached))
            {
                return cached;
            }

            if (!nodes.TryGetValue(nodeId, out var node))
            {
                diagnostics.Add(new(
                    VisualDiagnosticSeverity.Error,
                    "EVAL003",
                    $"IR node '{nodeId}' is missing.",
                    nodeId));
                return new ScalarValue(0);
            }

            if (!visiting.Add(nodeId))
            {
                diagnostics.Add(new(
                    VisualDiagnosticSeverity.Error,
                    "EVAL002",
                    "The IR contains a cycle and cannot be evaluated.",
                    nodeId));
                return new ScalarValue(0);
            }

            var value = EvaluateNodeCore(node);
            visiting.Remove(nodeId);
            values[nodeId] = value;
            return value;
        }

        private VisualValue EvaluateNodeCore(VisualIRNode node)
        {
            var inputs = CollectInputs(node);
            var value = EvaluateOperation(node, inputs, context, diagnostics);
            RecordTrace(node, inputs, value);
            return value;
        }

        private Dictionary<string, VisualValue> CollectInputs(VisualIRNode node)
        {
            var inputs = new Dictionary<string, VisualValue>(StringComparer.Ordinal);
            foreach (var input in node.Inputs)
            {
                inputs[input.TargetPort.Value] = EvaluateNode(input.SourceNodeId);
            }

            return inputs;
        }

        private void RecordTrace(
            VisualIRNode node,
            IReadOnlyDictionary<string, VisualValue> inputs,
            VisualValue value)
        {
            if (!options.IncludeTrace)
            {
                return;
            }

            var sourcePath = ir.SourceMap.TryGetNode(node.Id, out var entry)
                ? entry?.Path
                : null;
            Traces.Add(
                new VisualEvaluationTrace(
                    Traces.Count,
                    node.Id,
                    node.Operation,
                    inputs,
                    value,
                    sourcePath));
        }
    }

    public static VisualValue EvaluateOutput(
        VisualIR ir,
        string outputId,
        VisualEvaluationContext? context = null,
        VisualEvaluationOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputId);
        var result = Evaluate(ir, context, options);
        if (!result.TryGetOutput(outputId, out var value) || value is null)
        {
            throw new InvalidOperationException(
                $"Evaluation did not produce output '{outputId}'.");
        }

        return value;
    }

    private static VisualValue EvaluateOperation(
        VisualIRNode node,
        IReadOnlyDictionary<string, VisualValue> inputs,
        VisualEvaluationContext context,
        ICollection<VisualDiagnostic> diagnostics)
    {
        if (node.ConstantValue is not null)
        {
            return node.ConstantValue;
        }

        if (node.Operation is "constant.scalar"
            or "constant.color"
            or "constant.vector"
            or "constant.text")
        {
            diagnostics.Add(new(
                VisualDiagnosticSeverity.Error,
                "EVAL004",
                $"Constant node '{node.Id}' has no value.",
                node.Id));
            return DefaultValue(node.Contract);
        }

        return node.Operation switch
        {
            "add.scalar" => Add(
                ReadInput(inputs, "left", 0),
                ReadInput(inputs, "right", 1),
                node,
                diagnostics),
            "multiply.scalar" => Multiply(
                ReadInput(inputs, "left", 0),
                ReadInput(inputs, "right", 1),
                node,
                diagnostics),
            "noise.scalar" => Noise(context),
            "material.output" => MaterialOutput(inputs, node, diagnostics),
            _ => Unknown(node, diagnostics),
        };
    }

    private static VisualValue MaterialOutput(
        IReadOnlyDictionary<string, VisualValue> inputs,
        VisualIRNode node,
        ICollection<VisualDiagnostic> diagnostics)
    {
        var baseColor = ReadColor(
            inputs,
            "baseColor",
            new ColorValue(0.75, 0.75, 0.78));
        var emissionColor = ReadColor(
            inputs,
            "emissionColor",
            new ColorValue(0, 0, 0));
        var patternColor = ReadColor(
            inputs,
            "patternColor",
            new ColorValue(0.5, 0.5, 0.5));
        var scalars = ReadMaterialScalars(inputs);
        var model = ResolveMaterialModel(scalars);

        try
        {
            return new MaterialValue(
                "visual.material.output",
                model,
                baseColor,
                scalars.Roughness,
                scalars.Metallic,
                emissionColor,
                scalars.EmissionStrength,
                scalars.Transmission,
                scalars.Ior,
                scalars.Absorption,
                scalars.Clearcoat,
                scalars.Anisotropy,
                scalars.Alpha,
                sheen: scalars.Sheen,
                grainMm: scalars.GrainMm,
                reliefMm: scalars.ReliefMm,
                coatThicknessMm: scalars.CoatThicknessMm,
                pattern: scalars.Pattern,
                patternScaleMm: scalars.PatternScaleMm,
                patternContrast: scalars.PatternContrast,
                patternColor: patternColor,
                albedoMap: ReadText(inputs, "albedoMap"),
                bumpMap: ReadText(inputs, "bumpMap"),
                normalMap: ReadText(inputs, "normalMap"));
        }
        catch (ArgumentOutOfRangeException exception)
        {
            diagnostics.Add(new(
                VisualDiagnosticSeverity.Error,
                "EVAL030",
                $"Material output contains an invalid value: {exception.ParamName}.",
                node.Id));
            return new MaterialValue(
                "visual.material.invalid",
                VisualMaterialModel.StandardPbr,
                new ColorValue(0.5, 0.5, 0.5));
        }
    }

    private readonly record struct MaterialScalars(
        double Roughness,
        double Metallic,
        double EmissionStrength,
        double Transmission,
        double Ior,
        double Absorption,
        double Clearcoat,
        double Anisotropy,
        double Alpha,
        double Sheen,
        double GrainMm,
        double ReliefMm,
        double CoatThicknessMm,
        double Pattern,
        double PatternScaleMm,
        double PatternContrast);

    private static MaterialScalars ReadMaterialScalars(
        IReadOnlyDictionary<string, VisualValue> inputs) =>
        new(
            ReadScalar(inputs, "roughness", 0.5),
            ReadScalar(inputs, "metallic", 0),
            ReadScalar(inputs, "emissionStrength", 0),
            ReadScalar(inputs, "transmission", 0),
            Math.Max(1, ReadScalar(inputs, "ior", 1.5)),
            Math.Max(0, ReadScalar(inputs, "absorption", 0)),
            ReadScalar(inputs, "clearcoat", 0),
            Math.Clamp(ReadScalar(inputs, "anisotropy", 0), -1, 1),
            Math.Clamp(ReadScalar(inputs, "alpha", 1), 0, 1),
            Math.Clamp(ReadScalar(inputs, "sheen", 0), 0, 1),
            Math.Max(0, ReadScalar(inputs, "grainMm", 0)),
            Math.Max(0, ReadScalar(inputs, "reliefMm", 0)),
            Math.Max(0, ReadScalar(inputs, "coatThicknessMm", 0)),
            Math.Clamp(ReadScalar(inputs, "pattern", 0), 0, 5),
            Math.Max(0, ReadScalar(inputs, "patternScaleMm", 0)),
            Math.Clamp(ReadScalar(inputs, "patternContrast", 0), 0, 1));

    private static VisualMaterialModel ResolveMaterialModel(MaterialScalars scalars) =>
        scalars.Transmission > 0.001
            ? VisualMaterialModel.Glass
            : scalars.EmissionStrength > 0.001 && scalars.Metallic < 0.001
                ? VisualMaterialModel.Emissive
                : VisualMaterialModel.StandardPbr;

    private static VisualValue Add(
        VisualValue left,
        VisualValue right,
        VisualIRNode node,
        ICollection<VisualDiagnostic> diagnostics)
    {
        if (left is ScalarValue leftScalar &&
            right is ScalarValue rightScalar &&
            leftScalar.Unit == rightScalar.Unit)
        {
            return new ScalarValue(
                leftScalar.Value + rightScalar.Value,
                leftScalar.Unit);
        }

        if (left is ColorValue leftColor && right is ColorValue rightColor &&
            leftColor.ColorSpace == rightColor.ColorSpace)
        {
            return new ColorValue(
                leftColor.Red + rightColor.Red,
                leftColor.Green + rightColor.Green,
                leftColor.Blue + rightColor.Blue,
                leftColor.Alpha + rightColor.Alpha,
                leftColor.ColorSpace);
        }

        if (left is VectorValue leftVector &&
            right is VectorValue rightVector &&
            leftVector.Dimension == rightVector.Dimension &&
            leftVector.Unit == rightVector.Unit &&
            leftVector.CoordinateSpace == rightVector.CoordinateSpace)
        {
            return new VectorValue(
                leftVector.Components
                    .Zip(rightVector.Components, (a, b) => a + b),
                leftVector.Unit,
                leftVector.CoordinateSpace);
        }

        diagnostics.Add(new(
            VisualDiagnosticSeverity.Error,
            "EVAL020",
            $"Inputs to '{node.Operation}' do not have compatible value kinds.",
            node.Id));
        return DefaultValue(node.Contract);
    }

    private static VisualValue Multiply(
        VisualValue left,
        VisualValue right,
        VisualIRNode node,
        ICollection<VisualDiagnostic> diagnostics)
    {
        if (left is ScalarValue leftScalar &&
            right is ScalarValue rightScalar &&
            leftScalar.Unit == rightScalar.Unit)
        {
            return new ScalarValue(
                leftScalar.Value * rightScalar.Value,
                leftScalar.Unit);
        }

        if (left is ColorValue color && right is ScalarValue scalar)
        {
            return new ColorValue(
                color.Red * scalar.Value,
                color.Green * scalar.Value,
                color.Blue * scalar.Value,
                color.Alpha,
                color.ColorSpace);
        }

        if (left is ScalarValue scale && right is ColorValue colorRight)
        {
            return new ColorValue(
                colorRight.Red * scale.Value,
                colorRight.Green * scale.Value,
                colorRight.Blue * scale.Value,
                colorRight.Alpha,
                colorRight.ColorSpace);
        }

        if (left is VectorValue vector && right is ScalarValue vectorScale)
        {
            return new VectorValue(
                vector.Components.Select(component => component * vectorScale.Value),
                vector.Unit,
                vector.CoordinateSpace);
        }

        if (left is ScalarValue scalarScale && right is VectorValue rightVector)
        {
            return new VectorValue(
                rightVector.Components.Select(component => component * scalarScale.Value),
                rightVector.Unit,
                rightVector.CoordinateSpace);
        }

        diagnostics.Add(new(
            VisualDiagnosticSeverity.Error,
            "EVAL021",
            $"Inputs to '{node.Operation}' cannot be multiplied.",
            node.Id));
        return DefaultValue(node.Contract);
    }

    private static VisualValue Noise(VisualEvaluationContext context)
    {
        var position = context.Position;
        var n = Math.Sin(
                    position.X * 12.9898 +
                    position.Y * 78.233 +
                    position.Z * 37.719 +
                    context.Seed * 19.193 +
                    context.Time * 0.017)
                * 43758.5453;
        return new ScalarValue(n - Math.Floor(n));
    }

    private static VisualValue Unknown(
        VisualIRNode node,
        ICollection<VisualDiagnostic> diagnostics)
    {
        diagnostics.Add(new(
            VisualDiagnosticSeverity.Error,
            "EVAL001",
            $"Operation '{node.Operation}' is not in the CPU reference allowlist.",
            node.Id));
        return DefaultValue(node.Contract);
    }

    private static VisualValue ReadInput(
        IReadOnlyDictionary<string, VisualValue> inputs,
        string preferredName,
        int index)
    {
        if (inputs.TryGetValue(preferredName, out var preferred))
        {
            return preferred;
        }

        return inputs.Values
            .OrderBy(value => value.Kind)
            .ElementAtOrDefault(index)
            ?? new ScalarValue(0);
    }

    private static double ReadScalar(
        IReadOnlyDictionary<string, VisualValue> inputs,
        string name,
        double fallback) =>
        inputs.TryGetValue(name, out var value) && value is ScalarValue scalar
            ? scalar.Value
            : fallback;

    private static string? ReadText(
        IReadOnlyDictionary<string, VisualValue> inputs,
        string name) =>
        inputs.TryGetValue(name, out var value) && value is TextValue text
            ? text.Value
            : null;

    private static ColorValue ReadColor(
        IReadOnlyDictionary<string, VisualValue> inputs,
        string name,
        ColorValue fallback) =>
        inputs.TryGetValue(name, out var value) && value is ColorValue color
            ? color
            : fallback;

    private static VisualValue DefaultValue(VisualTypeContract contract) =>
        contract.ValueKind switch
        {
            VisualValueKind.Color => new ColorValue(
                0,
                0,
                0,
                1,
                contract.ColorSpace == ColorSpace.None
                    ? ColorSpace.LinearSrgb
                    : contract.ColorSpace),
            VisualValueKind.Vector => VectorValue.Create3(
                0,
                0,
                0,
                contract.Unit,
                contract.CoordinateSpace),
            VisualValueKind.Integer => new IntegerValue(0, contract.Unit),
            VisualValueKind.Boolean => new BooleanValue(false),
            VisualValueKind.Text => new TextValue(string.Empty),
            VisualValueKind.Material => new MaterialValue(
                "visual.material.default",
                VisualMaterialModel.StandardPbr,
                new ColorValue(0.75, 0.75, 0.78)),
            _ => new ScalarValue(contract.Unit == VisualUnit.Unitless ? 0 : 0, contract.Unit),
        };
}
