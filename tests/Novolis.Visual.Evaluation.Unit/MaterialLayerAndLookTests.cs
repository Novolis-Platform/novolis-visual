using Novolis.AssetStudio.Authoring;
using Novolis.Visual.Definitions;
using Novolis.Visual.Materials;

namespace Novolis.Visual.Evaluation.Unit;

public sealed class MaterialLayerAndLookTests
{
    [Test]
    public async Task Blank_material_exposes_coating_finish_channels()
    {
        var graph = AssetStudioBlankDocumentFactory.CreateBlankMaterial();
        await Assert.That(graph.HasChannel(MaterialChannel.Sheen)).IsTrue();
        await Assert.That(graph.HasChannel(MaterialChannel.GrainMm)).IsTrue();
        await Assert.That(graph.HasChannel(MaterialChannel.ReliefMm)).IsTrue();
        await Assert.That(graph.HasChannel(MaterialChannel.CoatThicknessMm)).IsTrue();
        await Assert.That(graph.Layers.Any(layer => layer.Kind == MaterialLayerKind.Stock)).IsTrue();
        await Assert.That(graph.Layers.Any(layer => layer.Kind == MaterialLayerKind.Coating)).IsTrue();
        await Assert.That(graph.FindParameter("roughness")!.Editor.Group).IsEqualTo("Surface");
        await Assert.That(graph.FindParameter("base-color")!.Editor.Group).IsEqualTo("Color");
        await Assert.That(graph.FindParameter("clearcoat")!.Editor.Group).IsEqualTo("Finish");
        await Assert.That(graph.FindParameter("absorption")!.Editor.Group).IsEqualTo("Optics");
    }

    [Test]
    public async Task Layer_evaluator_applies_coating_weight_and_respects_mute()
    {
        var stock = new MaterialValue(
            "stock",
            VisualMaterialModel.StandardPbr,
            new ColorValue(0.4, 0.4, 0.4),
            roughness: 0.3,
            metallic: 0.9);
        var coating = new MaterialValue(
            "coat",
            VisualMaterialModel.StandardPbr,
            new ColorValue(0.9, 0.8, 0.2),
            roughness: 0.5,
            metallic: 0.05,
            clearcoat: 0.2,
            sheen: 0.1,
            surface: "Cabin white paint");
        var graph = new MaterialGraph(
            "stack",
            "Stack",
            new VisualRecipe("stack.graph"),
            layers:
            [
                new MaterialLayer("stock", "Stock", 0, kind: MaterialLayerKind.Stock, finish: stock),
                new MaterialLayer("coating", "Coating", 1, weight: 1, kind: MaterialLayerKind.Coating, finish: coating),
            ]);

        var coated = MaterialLayerEvaluator.Evaluate(graph, stock);
        await Assert.That(coated.BaseColor.Red).IsEqualTo(0.9);
        await Assert.That(coated.Clearcoat).IsEqualTo(0.2);
        await Assert.That(coated.Surface).IsEqualTo("Cabin white paint");

        var muted = new MaterialGraph(
            "stack",
            "Stack",
            new VisualRecipe("stack.graph"),
            layers:
            [
                new MaterialLayer("stock", "Stock", 0, kind: MaterialLayerKind.Stock, finish: stock),
                new MaterialLayer("coating", "Coating", 1, weight: 1, muted: true, kind: MaterialLayerKind.Coating, finish: coating),
            ]);
        var uncoated = MaterialLayerEvaluator.Evaluate(muted, stock);
        await Assert.That(uncoated.BaseColor.Red).IsEqualTo(0.4);
    }

    [Test]
    public async Task Cad_look_catalog_covers_stocks_and_coatings()
    {
        var catalog = CadLookCatalog.CreateDefault();
        await Assert.That(catalog.Any(graph => graph.MaterialId == "cad.stock.hull-steel")).IsTrue();
        await Assert.That(catalog.Any(graph => graph.MaterialId == "cad.coating.cabin-white")).IsTrue();
        var oak = CadLookCatalog.Find("cad.stock.oak");
        await Assert.That(oak).IsNotNull();
        await Assert.That(oak!.Layers[0].Finish!.GrainMm).IsEqualTo(3);
        var cabin = CadLookCatalog.Find(CadLookCatalog.CoatingRecipeId("Cabin-white"));
        await Assert.That(cabin!.Layers[0].Finish!.Clearcoat).IsEqualTo(0.12);
        await Assert.That(cabin.FindParameter("base-color")).IsNotNull();
        await Assert.That(cabin.FindParameter("roughness")).IsNotNull();
        await Assert.That(cabin.FindParameter("clearcoat")).IsNotNull();
        await Assert.That(cabin.FindParameter("coat-thickness-mm")).IsNotNull();
        await Assert.That(cabin.FindParameter("pattern")).IsNotNull();
        await Assert.That(cabin.HasChannel(MaterialChannel.BaseColor)).IsTrue();
        await Assert.That(CadLookCatalog.Find("cad.stock.granite")!.FindParameter("pattern-scale-mm")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.denim")!.Layers[0].Finish!.Pattern).IsEqualTo(2);
        await Assert.That(CadLookCatalog.Find("cad.coating.piano-lacquer")!.Layers[0].Finish!.Clearcoat).IsEqualTo(0.95);
        await Assert.That(CadLookCatalog.Find("cad.stock.alon")!.Layers[0].Finish!.Ior).IsEqualTo(1.79);
        await Assert.That(CadLookCatalog.Find("look.neon-lightsaber")!.Layers[0].Finish!.EmissionStrength).IsEqualTo(18);
        await Assert.That(CadLookCatalog.Find("look.star-sun")!.FindParameter("emission-strength")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.steel")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.aluminium")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.plastic")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.glass")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.tooth")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.skin")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.carbon")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.red-brick")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.red-brick")!.Layers[0].Finish!.Pattern).IsEqualTo(5);
        await Assert.That(CadLookCatalog.Find("cad.stock.red-brick")!.FindParameter("albedo-map")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.red-brick")!.FindParameter("bump-map")).IsNotNull();
        await Assert.That(CadLookCatalog.Find("cad.stock.red-brick")!.FindParameter("normal-map")).IsNotNull();
        await Assert.That(oak!.FindParameter("grain-mm")!.DefaultValue)
            .IsEqualTo(new ScalarValue(3));
        foreach (var id in new[]
                 {
                     "cad.stock.granite",
                     "cad.stock.tooth",
                     "cad.coating.piano-lacquer",
                     "cad.stock.carbon",
                     "cad.stock.denim",
                     "cad.stock.skin",
                     "cad.stock.alon",
                     "cad.stock.red-brick",
                     "look.neon-lightsaber",
                     "look.star-sun",
                 })
        {
            var graph = CadLookCatalog.Find(id)!;
            var evaluated = MaterialLookFinish.FromGraph(graph);
            await Assert.That(graph.Parameters.Length).IsGreaterThan(15);
            await Assert.That(evaluated.BaseColor.Red).IsEqualTo(
                ((ColorValue)graph.FindParameter("base-color")!.DefaultValue).Red);
        }

        await Assert.That(
                MaterialLookFinish.FromGraph(CadLookCatalog.Find("look.neon-lightsaber")!)
                    .EmissionStrength)
            .IsEqualTo(18);
        await Assert.That(
                MaterialLookFinish.FromGraph(CadLookCatalog.Find("cad.stock.granite")!)
                    .Pattern)
            .IsEqualTo(1);
        await Assert.That(
                MaterialLookFinish.FromGraph(CadLookCatalog.Find("cad.stock.red-brick")!)
                    .Pattern)
            .IsEqualTo(5);
        await Assert.That(
                MaterialLookFinish.FromGraph(CadLookCatalog.Find("cad.stock.red-brick")!)
                    .ReliefMm)
            .IsEqualTo(0.42);
    }

    [Test]
    public async Task Blank_material_exposes_custom_map_paths()
    {
        var graph = AssetStudioBlankDocumentFactory.CreateBlankMaterial();
        await Assert.That(graph.HasChannel(MaterialChannel.AlbedoMap)).IsTrue();
        await Assert.That(graph.HasChannel(MaterialChannel.BumpMap)).IsTrue();
        await Assert.That(graph.HasChannel(MaterialChannel.NormalMap)).IsTrue();
        await Assert.That(graph.FindParameter("albedo-map")!.Editor.Group).IsEqualTo("Maps");
        await Assert.That(graph.FindParameter("bump-map")!.Editor.Group).IsEqualTo("Maps");
        await Assert.That(graph.FindParameter("normal-map")!.Editor.Group).IsEqualTo("Maps");
    }

    [Test]
    public async Task Cad_look_parameter_edit_updates_layer_finish()
    {
        var cabin = CadLookCatalog.Find("cad.coating.cabin-white")!;
        var session = AssetStudioAuthoringSession.Create(
            AssetStudioDocument.CreateMaterial(cabin));
        var result = session.SetMaterialControl(
            "roughness",
            new ScalarValue(0.21));
        await Assert.That(result.Succeeded).IsTrue();
        var edited = result.Session.Document.Material!;
        await Assert.That(
                ((ScalarValue)edited.FindParameter("roughness")!.DefaultValue).Value)
            .IsEqualTo(0.21);
        await Assert.That(edited.Layers[0].Finish!.Roughness).IsEqualTo(0.21);
    }

    [Test]
    public async Task Cad_look_custom_map_edit_updates_layer_finish()
    {
        var granite = CadLookCatalog.Find("cad.stock.granite")!;
        var session = AssetStudioAuthoringSession.Create(
            AssetStudioDocument.CreateMaterial(granite));
        var result = session.SetMaterialControl(
            "albedo-map",
            new TextValue(@"C:\maps\brick.png"));
        await Assert.That(result.Succeeded).IsTrue();
        var edited = result.Session.Document.Material!;
        await Assert.That(
                ((TextValue)edited.FindParameter("albedo-map")!.DefaultValue).Value)
            .IsEqualTo(@"C:\maps\brick.png");
        await Assert.That(edited.Layers[0].Finish!.AlbedoMap)
            .IsEqualTo(@"C:\maps\brick.png");
        await Assert.That(MaterialLookFinish.FromGraph(edited).AlbedoMap)
            .IsEqualTo(@"C:\maps\brick.png");
    }
}
