using Novolis.Visual.Definitions;

namespace Novolis.Visual.Materials;

/// <summary>
/// Applies material instance values to a graph without introducing a runtime
/// graph interpreter.
/// </summary>
public static class MaterialGraphResolver
{
    public static VisualRecipe Resolve(
        MaterialGraph graph,
        MaterialInstance? instance = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ValidateInstance(graph, instance);

        var nodes = graph.Recipe.Nodes.ToDictionary(node => node.Id);
        ApplyParameterOverrides(nodes, graph.Parameters, instance);

        return CreateResolvedRecipe(graph, nodes);
    }

    private static void ValidateInstance(MaterialGraph graph, MaterialInstance? instance)
    {
        if (instance is null)
        {
            return;
        }

        if (ReferenceEquals(instance.Parent, graph) ||
            string.Equals(
                instance.Parent.MaterialId,
                graph.MaterialId,
                StringComparison.Ordinal))
        {
            return;
        }

        throw new ArgumentException(
            "The instance does not belong to the material graph.",
            nameof(instance));
    }

    private static void ApplyParameterOverrides(
        Dictionary<NodeId, VisualNode> nodes,
        IEnumerable<MaterialParameterDefinition> parameters,
        MaterialInstance? instance)
    {
        foreach (var parameter in parameters)
        {
            ApplyParameterOverride(nodes, parameter, instance);
        }
    }

    private static void ApplyParameterOverride(
        Dictionary<NodeId, VisualNode> nodes,
        MaterialParameterDefinition parameter,
        MaterialInstance? instance)
    {
        if (parameter.Target is not { } target ||
            !nodes.TryGetValue(target.NodeId, out var node))
        {
            return;
        }

        var value = ResolveParameterValue(parameter, instance);
        nodes[target.NodeId] = node.WithValue(target.ValueName, value);
    }

    private static VisualValue ResolveParameterValue(
        MaterialParameterDefinition parameter,
        MaterialInstance? instance) =>
        instance?.Overrides.TryGetValue(parameter.Id, out var overrideValue) == true
            ? overrideValue
            : parameter.DefaultValue;

    private static VisualRecipe CreateResolvedRecipe(
        MaterialGraph graph,
        Dictionary<NodeId, VisualNode> nodes) =>
        new(
            graph.Recipe.RecipeId,
            nodes.Values,
            graph.Recipe.Connections,
            graph.Recipe.Parameters,
            graph.Recipe.Outputs,
            graph.Recipe.SeedPolicy,
            graph.Recipe.Dependencies,
            graph.Recipe.Capabilities,
            graph.Recipe.SchemaVersion);
}
