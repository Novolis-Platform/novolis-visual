using System.Text.Json.Nodes;

namespace Novolis.Visual.Definitions;

internal sealed class LegacyVisualSchemaMigration : IVisualSchemaMigration
{
    public int FromVersion => 0;

    public int ToVersion => 1;

    public JsonObject Apply(JsonObject document)
    {
        var migrated = (JsonObject)document.DeepClone();
        ApplyLegacyRecipeAliases(migrated);
        EnsureRecipeCollections(migrated);
        MigrateLegacyNodes(migrated);
        migrated["schemaVersion"] = ToVersion;
        return migrated;
    }

    private static void ApplyLegacyRecipeAliases(JsonObject migrated)
    {
        if (migrated["recipeId"] is null &&
            migrated["id"] is JsonNode legacyId)
        {
            migrated["recipeId"] = legacyId.DeepClone();
        }

        if (migrated["connections"] is null &&
            migrated["links"] is JsonNode links)
        {
            migrated["connections"] = links.DeepClone();
        }

        migrated.Remove("links");
    }

    private static void EnsureRecipeCollections(JsonObject migrated)
    {
        migrated["recipeId"] ??= "migrated-recipe";
        migrated["nodes"] ??= new JsonArray();
        migrated["connections"] ??= new JsonArray();
        migrated["parameters"] ??= new JsonArray();
        migrated["outputs"] ??= new JsonArray();
        migrated["dependencies"] ??= new JsonArray();
        migrated["capabilities"] ??= new JsonArray();
        migrated["seedPolicy"] ??= new JsonObject
        {
            ["mode"] = nameof(VisualSeedMode.None),
            ["scope"] = null,
            ["seed"] = 0,
        };
    }

    private static void MigrateLegacyNodes(JsonObject migrated)
    {
        if (migrated["nodes"] is not JsonArray nodes)
        {
            return;
        }

        foreach (var node in nodes.OfType<JsonObject>())
        {
            MigrateLegacyNode(node);
        }
    }

    private static void MigrateLegacyNode(JsonObject node)
    {
        node["version"] ??= 1;
        node["values"] ??= new JsonObject();

        if (node["type"] is null &&
            node["nodeType"] is JsonNode legacyType)
        {
            node["type"] = legacyType.DeepClone();
        }
    }
}
