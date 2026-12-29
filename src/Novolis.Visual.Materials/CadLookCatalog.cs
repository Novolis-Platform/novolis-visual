using Novolis.Visual.Definitions;

namespace Novolis.Visual.Materials;

/// <summary>
/// Canonical Visual recipes for CAD stocks and coatings. Recipe ids are the
/// look authority; CAD keeps a resolved scalar cache for Draft 3D preview.
/// </summary>
public static class CadLookCatalog
{
    public static string StockRecipeId(string stockName) =>
        "cad.stock." + Normalize(stockName);

    public static string CoatingRecipeId(string coatingName) =>
        "cad.coating." + Normalize(coatingName);

    public static IReadOnlyList<MaterialGraph> CreateDefault()
    {
        var graphs = new List<MaterialGraph>();
        foreach (var stock in Stocks)
        {
            graphs.Add(CreateGraph(StockRecipeId(stock.Name), stock.Name, stock, MaterialLayerKind.Stock));
        }

        foreach (var coating in Coatings)
        {
            graphs.Add(CreateGraph(CoatingRecipeId(coating.Name), coating.Name, coating, MaterialLayerKind.Coating));
        }

        return graphs;
    }

    public static MaterialGraph? Find(string recipeId) =>
        CreateDefault().FirstOrDefault(
            graph => string.Equals(graph.MaterialId, recipeId, StringComparison.OrdinalIgnoreCase));

    private static MaterialGraph CreateGraph(
        string materialId,
        string displayName,
        LookFinish finish,
        MaterialLayerKind kind)
    {
        var material = finish.ToValue(materialId);
        var recipe = new VisualRecipe(
            materialId + ".graph",
            [
                VisualNode.Create(
                    new NodeId(StableGuid(materialId)),
                    VisualBuiltInNodeTypes.ConstantMaterial,
                    1,
                    [new KeyValuePair<string, VisualValue>("value", material)]),
            ],
            outputs:
            [
                new VisualOutput(
                    "material",
                    "Material",
                    new VisualPortReference(
                        new NodeId(StableGuid(materialId)),
                        new PortId("value")),
                    material.Contract),
            ]);
        return new MaterialGraph(
            materialId,
            displayName,
            recipe,
            layers:
            [
                new MaterialLayer(
                    kind == MaterialLayerKind.Coating ? "coating" : "stock",
                    displayName,
                    0,
                    kind: kind,
                    finish: material),
            ],
            tags: kind == MaterialLayerKind.Coating ? ["coating"] : ["stock"]);
    }

    private static string Normalize(string name) =>
        name.Trim().ToLowerInvariant().Replace(' ', '-');

    private static Guid StableGuid(string materialId)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes("cad.look|" + materialId));
        return new Guid(bytes.AsSpan(0, 16));
    }

    private readonly record struct LookFinish(
        string Name,
        double R,
        double G,
        double B,
        double Roughness,
        double Metallic,
        double Coat,
        double Sheen,
        double GrainMm,
        double ReliefMm,
        double Transmission,
        double Ior,
        double Alpha,
        double Anisotropy,
        double CoatThicknessMm,
        string Surface)
    {
        public MaterialValue ToValue(string materialId) =>
            new(
                materialId,
                Transmission > 0.001 ? VisualMaterialModel.Glass : VisualMaterialModel.StandardPbr,
                new ColorValue(R, G, B),
                Roughness,
                Metallic,
                transmission: Transmission,
                ior: Ior,
                clearcoat: Coat,
                anisotropy: Anisotropy,
                alpha: Alpha,
                sheen: Sheen,
                grainMm: GrainMm,
                reliefMm: ReliefMm,
                coatThicknessMm: CoatThicknessMm,
                surface: Surface);
    }

    private static readonly LookFinish[] Stocks =
    [
        new("Steel", 0.66, 0.69, 0.72, 0.28, 0.92, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Machined steel"),
        new("Mild-steel", 0.62, 0.64, 0.66, 0.38, 0.82, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Mild steel"),
        new("Stainless", 0.74, 0.76, 0.78, 0.22, 0.95, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Stainless steel"),
        new("Hull-steel", 0.42, 0.48, 0.55, 0.40, 0.65, 0.08, 0, 2, 0.09, 0, 1.5, 1, 0, 0, "Hardened hull steel"),
        new("Aluminum", 0.77, 0.79, 0.82, 0.24, 0.88, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Aluminum"),
        new("Aluminium", 0.77, 0.79, 0.82, 0.24, 0.88, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Aluminium"),
        new("Copper", 0.72, 0.45, 0.28, 0.26, 0.95, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Copper"),
        new("Brass", 0.77, 0.64, 0.33, 0.30, 0.90, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Brass"),
        new("Titanium", 0.62, 0.60, 0.58, 0.32, 0.86, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Titanium"),
        new("Plastic", 0.18, 0.46, 0.78, 0.42, 0.04, 0.12, 0, 0, 0, 0, 1.5, 1, 0, 0, "Molded plastic"),
        new("ABS", 0.22, 0.24, 0.26, 0.38, 0.02, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "ABS"),
        new("PLA", 0.86, 0.84, 0.78, 0.46, 0.02, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "PLA"),
        new("Concrete", 0.61, 0.60, 0.58, 0.82, 0.02, 0, 0, 4, 0.4, 0, 1.5, 1, 0, 0, "Concrete"),
        new("Glass", 0.64, 0.77, 0.82, 0.06, 0.02, 0.4, 0, 0, 0, 0.92, 1.52, 0.22, 0, 0, "Glass"),
        new("Rubber", 0.19, 0.20, 0.23, 0.78, 0.02, 0, 0.2, 0, 0, 0, 1.5, 1, 0, 0, "Rubber"),
        new("Elastomer", 0.18, 0.18, 0.20, 0.74, 0.02, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Elastomer"),
        new("Oak", 0.55, 0.38, 0.22, 0.58, 0.02, 0, 0, 3, 0.2, 0, 1.5, 1, 0, 0, "Oak"),
        new("Pine", 0.72, 0.58, 0.36, 0.62, 0.02, 0, 0, 2.5, 0.16, 0, 1.5, 1, 0, 0, "Pine"),
        new("Plywood", 0.68, 0.54, 0.34, 0.64, 0.02, 0, 0, 2, 0, 0, 1.5, 1, 0, 0, "Plywood"),
        new("Water", 0.18, 0.38, 0.52, 0.08, 0.02, 0.2, 0, 0, 0, 0.72, 1.33, 0.42, 0, 0, "Water"),
    ];

    private static readonly LookFinish[] Coatings =
    [
        new("Industrial-yellow", 0.93, 0.74, 0.12, 0.46, 0.08, 0.18, 0, 0, 0, 0, 1.5, 1, 0, 0.08, "Industrial yellow paint"),
        new("Primer", 0.55, 0.22, 0.16, 0.62, 0.04, 0.08, 0, 0, 0, 0, 1.5, 1, 0, 0.08, "Primer"),
        new("Anti-glare-display", 0.08, 0.09, 0.10, 0.72, 0.02, 0, 0, 0, 0, 0, 1.5, 1, 0, 0.08, "anti-glare-display"),
        new("Cabin-white", 0.86, 0.87, 0.84, 0.48, 0.04, 0.12, 0, 0, 0, 0, 1.5, 1, 0, 0.08, "Cabin white paint"),
        new("Hazard-black", 0.08, 0.08, 0.09, 0.52, 0.06, 0.10, 0, 0, 0, 0, 1.5, 1, 0, 0.08, "Hazard black paint"),
    ];
}
