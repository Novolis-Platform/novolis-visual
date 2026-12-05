using Novolis.Visual.Definitions;

namespace Novolis.Visual.Assets;

/// <summary>
/// Applies asset instance controls to a recipe before compilation.
/// </summary>
public static class AssetRecipeResolver
{
    public static VisualRecipe Resolve(
        AssetRecipe asset,
        AssetInstance? instance = null)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ValidateInstance(asset, instance);

        var nodes = asset.Graph.Nodes.ToDictionary(node => node.Id);
        var parameters = BuildGraphParameters(asset.Graph.Parameters, instance);
        ApplyAssetParameterOverrides(nodes, asset.Parameters, instance);

        return CreateResolvedRecipe(asset, nodes, parameters);
    }

    private static void ValidateInstance(AssetRecipe asset, AssetInstance? instance)
    {
        if (instance is null ||
            string.Equals(instance.Parent.AssetId, asset.AssetId, StringComparison.Ordinal))
        {
            return;
        }

        throw new ArgumentException(
            "The instance does not belong to the asset recipe.",
            nameof(instance));
    }

    private static VisualParameter[] BuildGraphParameters(
        IEnumerable<VisualParameter> graphParameters,
        AssetInstance? instance) =>
        graphParameters
            .Select(parameter =>
                new VisualParameter(
                    parameter.Id,
                    parameter.Name,
                    parameter.Contract,
                    ResolveOverride(parameter.Id, parameter.Value, instance)))
            .ToArray();

    private static void ApplyAssetParameterOverrides(
        Dictionary<NodeId, VisualNode> nodes,
        IEnumerable<AssetParameterDefinition> parameters,
        AssetInstance? instance)
    {
        foreach (var parameter in parameters)
        {
            ApplyAssetParameterOverride(nodes, parameter, instance);
        }
    }

    private static void ApplyAssetParameterOverride(
        Dictionary<NodeId, VisualNode> nodes,
        AssetParameterDefinition parameter,
        AssetInstance? instance)
    {
        if (parameter.Target is not { } target ||
            !nodes.TryGetValue(target.NodeId, out var node))
        {
            return;
        }

        var value = ResolveOverride(parameter.Id, parameter.DefaultValue, instance);
        nodes[target.NodeId] = node.WithValue(target.ValueName, value);
    }

    private static VisualValue ResolveOverride(
        string parameterId,
        VisualValue defaultValue,
        AssetInstance? instance) =>
        instance?.Overrides.TryGetValue(parameterId, out var overrideValue) == true
            ? overrideValue
            : defaultValue;

    private static VisualRecipe CreateResolvedRecipe(
        AssetRecipe asset,
        Dictionary<NodeId, VisualNode> nodes,
        VisualParameter[] parameters) =>
        new(
            asset.Graph.RecipeId,
            nodes.Values,
            asset.Graph.Connections,
            parameters,
            asset.Graph.Outputs,
            asset.Graph.SeedPolicy,
            asset.Graph.Dependencies,
            asset.Graph.Capabilities,
            asset.Graph.SchemaVersion);
}
