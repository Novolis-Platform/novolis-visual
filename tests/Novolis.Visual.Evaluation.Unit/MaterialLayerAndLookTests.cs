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
    }
}
