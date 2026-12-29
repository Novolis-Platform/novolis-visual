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

    public static string LookRecipeId(string lookName) =>
        "look." + Normalize(lookName);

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

        foreach (var look in Looks)
        {
            graphs.Add(CreateGraph(
                LookRecipeId(look.Name),
                look.Name,
                look,
                MaterialLayerKind.Emission,
                ["material"]));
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
        MaterialLayerKind kind,
        IEnumerable<string>? tags = null)
    {
        return CadLookGraphBuilder.Build(
            materialId,
            displayName,
            finish.ToValue(materialId),
            kind,
            tags);
    }

    private static string Normalize(string name) =>
        name.Trim().ToLowerInvariant()
            .Replace(" / ", "-")
            .Replace('/', '-')
            .Replace(' ', '-');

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
        string Surface,
        double EmissionR = 0,
        double EmissionG = 0,
        double EmissionB = 0,
        double EmissionStrength = 0,
        double Absorption = 0,
        double Pattern = 0,
        double PatternScaleMm = 0,
        double PatternContrast = 0,
        double PatternR = 0.5,
        double PatternG = 0.5,
        double PatternB = 0.5,
        string? AlbedoMap = null,
        string? BumpMap = null,
        string? NormalMap = null)
    {
        public MaterialValue ToValue(string materialId) =>
            new(
                materialId,
                Transmission > 0.001
                    ? VisualMaterialModel.Glass
                    : EmissionStrength > 0.001
                        ? VisualMaterialModel.Emissive
                        : VisualMaterialModel.StandardPbr,
                new ColorValue(R, G, B),
                Roughness,
                Metallic,
                new ColorValue(EmissionR, EmissionG, EmissionB),
                EmissionStrength,
                Transmission,
                Ior,
                Absorption,
                Coat,
                Anisotropy,
                Alpha,
                sheen: Sheen,
                grainMm: GrainMm,
                reliefMm: ReliefMm,
                coatThicknessMm: CoatThicknessMm,
                surface: Surface,
                pattern: Pattern,
                patternScaleMm: PatternScaleMm,
                patternContrast: PatternContrast,
                patternColor: new ColorValue(PatternR, PatternG, PatternB),
                albedoMap: AlbedoMap,
                bumpMap: BumpMap,
                normalMap: NormalMap);
    }

    private static readonly LookFinish[] Stocks =
    [
        new("Steel", 0.66, 0.69, 0.72, 0.28, 0.92, 0, 0, 0, 0, 0, 1.5, 1, 0.35, 0, "Machined steel", Pattern: 4, PatternScaleMm: 1.2, PatternContrast: 0.18, PatternR: 0.58, PatternG: 0.60, PatternB: 0.63),
        new("Mild-steel", 0.62, 0.64, 0.66, 0.38, 0.82, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Mild steel"),
        new("Stainless", 0.74, 0.76, 0.78, 0.22, 0.95, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Stainless steel"),
        new("Hull-steel", 0.42, 0.48, 0.55, 0.40, 0.65, 0.08, 0, 2, 0.09, 0, 1.5, 1, 0, 0, "Hardened hull steel"),
        new("Aluminum", 0.77, 0.79, 0.82, 0.24, 0.88, 0, 0, 0, 0, 0, 1.5, 1, 0.28, 0, "Aluminum", Pattern: 4, PatternScaleMm: 1.4, PatternContrast: 0.14, PatternR: 0.70, PatternG: 0.72, PatternB: 0.75),
        new("Aluminium", 0.77, 0.79, 0.82, 0.24, 0.88, 0, 0, 0, 0, 0, 1.5, 1, 0.28, 0, "Aluminium", Pattern: 4, PatternScaleMm: 1.4, PatternContrast: 0.14, PatternR: 0.70, PatternG: 0.72, PatternB: 0.75),
        new("Copper", 0.72, 0.45, 0.28, 0.26, 0.95, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Copper"),
        new("Brass", 0.77, 0.64, 0.33, 0.30, 0.90, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Brass"),
        new("Titanium", 0.62, 0.60, 0.58, 0.32, 0.86, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Titanium"),
        new("Plastic", 0.18, 0.46, 0.78, 0.42, 0.04, 0.12, 0, 0, 0, 0, 1.5, 1, 0, 0, "Molded plastic"),
        new("ABS", 0.22, 0.24, 0.26, 0.38, 0.02, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "ABS"),
        new("PLA", 0.86, 0.84, 0.78, 0.46, 0.02, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "PLA"),
        new("Concrete", 0.61, 0.60, 0.58, 0.82, 0.02, 0, 0, 4, 0.4, 0, 1.5, 1, 0, 0, "Concrete"),
        new("Glass", 0.64, 0.77, 0.82, 0.06, 0.02, 0.4, 0, 0, 0, 0.92, 1.52, 0.22, 0, 0, "Glass", Absorption: 0.35),
        new("Rubber", 0.19, 0.20, 0.23, 0.78, 0.02, 0, 0.2, 0, 0, 0, 1.5, 1, 0, 0, "Rubber"),
        new("Elastomer", 0.18, 0.18, 0.20, 0.74, 0.02, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Elastomer"),
        new("Oak", 0.55, 0.38, 0.22, 0.58, 0.02, 0, 0, 3, 0.2, 0, 1.5, 1, 0, 0, "Oak"),
        new("Pine", 0.72, 0.58, 0.36, 0.62, 0.02, 0, 0, 2.5, 0.16, 0, 1.5, 1, 0, 0, "Pine"),
        new("Plywood", 0.68, 0.54, 0.34, 0.64, 0.02, 0, 0, 2, 0, 0, 1.5, 1, 0, 0, "Plywood"),
        new("Water", 0.18, 0.38, 0.52, 0.08, 0.02, 0.2, 0, 0, 0, 0.72, 1.33, 0.42, 0, 0, "Water"),
        new("Granite", 0.46, 0.45, 0.43, 0.62, 0.04, 0.06, 0, 0, 0.18, 0, 1.5, 1, 0, 0, "Granite", Pattern: 1, PatternScaleMm: 3.5, PatternContrast: 0.55, PatternR: 0.18, PatternG: 0.17, PatternB: 0.16),
        new("Tooth", 0.90, 0.86, 0.74, 0.28, 0.02, 0.18, 0.12, 0, 0.04, 0.18, 1.63, 1, 0, 0, "Tooth enamel", Absorption: 0.22, Pattern: 3, PatternScaleMm: 0.8, PatternContrast: 0.16, PatternR: 0.82, PatternG: 0.76, PatternB: 0.62),
        new("Carbon", 0.08, 0.08, 0.09, 0.34, 0.18, 0.22, 0, 0, 0.08, 0, 1.5, 1, 0.72, 0, "Carbon / Graphite", Pattern: 2, PatternScaleMm: 1.6, PatternContrast: 0.42, PatternR: 0.16, PatternG: 0.16, PatternB: 0.17),
        new("Denim", 0.16, 0.24, 0.42, 0.78, 0.02, 0, 0.28, 0, 0.12, 0, 1.5, 1, 0.15, 0, "Denim", Pattern: 2, PatternScaleMm: 1.1, PatternContrast: 0.38, PatternR: 0.10, PatternG: 0.16, PatternB: 0.32),
        new("Skin", 0.76, 0.56, 0.46, 0.52, 0.02, 0.04, 0.22, 0, 0.06, 0.08, 1.4, 1, 0, 0, "Skin", Absorption: 0.18, Pattern: 3, PatternScaleMm: 0.7, PatternContrast: 0.22, PatternR: 0.62, PatternG: 0.38, PatternB: 0.32),
        new("ALON", 0.78, 0.84, 0.86, 0.04, 0.02, 0.15, 0, 0, 0, 0.94, 1.79, 0.18, 0, 0, "ALON ceramic", Absorption: 0.08),
        new("Red-Brick", 0.52, 0.16, 0.11, 0.82, 0.02, 0, 0, 0, 0.42, 0, 1.5, 1, 0, 0, "Red brick", Pattern: 5, PatternScaleMm: 8, PatternContrast: 0.78, PatternR: 0.62, PatternG: 0.58, PatternB: 0.52),
    ];

    private static readonly LookFinish[] Coatings =
    [
        new("Industrial-yellow", 0.93, 0.74, 0.12, 0.46, 0.08, 0.18, 0, 0, 0, 0, 1.5, 1, 0, 0.08, "Industrial yellow paint"),
        new("Primer", 0.55, 0.22, 0.16, 0.62, 0.04, 0.08, 0, 0, 0, 0, 1.5, 1, 0, 0.08, "Primer"),
        new("Anti-glare-display", 0.08, 0.09, 0.10, 0.72, 0.02, 0, 0, 0, 0, 0, 1.5, 1, 0, 0.08, "anti-glare-display"),
        new("Cabin-white", 0.86, 0.87, 0.84, 0.48, 0.04, 0.12, 0, 0, 0, 0, 1.5, 1, 0, 0.08, "Cabin white paint"),
        new("Hazard-black", 0.08, 0.08, 0.09, 0.52, 0.06, 0.10, 0, 0, 0, 0, 1.5, 1, 0, 0.08, "Hazard black paint"),
        new("Piano-lacquer", 0.03, 0.03, 0.035, 0.04, 0.04, 0.95, 0, 0, 0, 0, 1.5, 1, 0, 0.14, "Piano lacquer"),
    ];

    private static readonly LookFinish[] Looks =
    [
        new("Neon-Lightsaber", 0.04, 0.08, 0.12, 0.18, 0.02, 0.2, 0, 0, 0, 0, 1.5, 1, 0, 0, "Neon / Lightsaber", EmissionR: 0.25, EmissionG: 0.78, EmissionB: 1.0, EmissionStrength: 18),
        new("Star-Sun", 1.0, 0.86, 0.42, 0.35, 0.0, 0, 0, 0, 0, 0, 1.5, 1, 0, 0, "Star / Sun", EmissionR: 1.0, EmissionG: 0.82, EmissionB: 0.35, EmissionStrength: 48),
    ];
}
