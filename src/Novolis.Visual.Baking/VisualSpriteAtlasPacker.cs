using System.Collections.Immutable;
using Novolis.Visual.Definitions;

namespace Novolis.Visual.Baking;

/// <summary>
/// Packs decoded image frames using a deterministic, non-rotating shelf layout.
/// </summary>
public sealed class VisualSpriteAtlasPacker
{
    public VisualSpriteAtlasBakeResult Bake(
        IEnumerable<VisualImageAsset> assets,
        VisualSpriteAtlasOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(assets);
        options ??= new VisualSpriteAtlasOptions();
        options.Validate();

        var sources = CollectSources(assets);
        var layout = LayoutPlacements(sources, options);
        return BakePlacements(layout.Placements, layout.Width, layout.Height);
    }

    private static SourceFrame[] CollectSources(IEnumerable<VisualImageAsset> assets)
    {
        var sources = assets
            .SelectMany(
                asset =>
                {
                    ArgumentNullException.ThrowIfNull(asset);
                    return asset.Frames.Select(frame => new SourceFrame(asset, frame));
                })
            .OrderBy(source => source.Asset.AssetId, StringComparer.Ordinal)
            .ThenBy(source => source.Frame.Name, StringComparer.Ordinal)
            .ToArray();
        if (sources.Length == 0)
        {
            throw new ArgumentException(
                "At least one image frame is required.",
                nameof(assets));
        }

        return sources;
    }

    private static AtlasLayout LayoutPlacements(
        SourceFrame[] sources,
        VisualSpriteAtlasOptions options)
    {
        var placements = new List<Placement>(sources.Length);
        var x = options.Padding;
        var y = options.Padding;
        var rowHeight = 0;
        var usedWidth = options.Padding;
        foreach (var source in sources)
        {
            (x, y, rowHeight, usedWidth) = PlaceSource(
                source,
                options,
                placements,
                x,
                y,
                rowHeight,
                usedWidth);
        }

        var width = Math.Max(1, Math.Min(options.MaxWidth, usedWidth));
        var height = checked(y + rowHeight + options.Padding);
        return new AtlasLayout(placements, width, height);
    }

    private static (int X, int Y, int RowHeight, int UsedWidth) PlaceSource(
        SourceFrame source,
        VisualSpriteAtlasOptions options,
        List<Placement> placements,
        int x,
        int y,
        int rowHeight,
        int usedWidth)
    {
        if (source.Frame.Width + options.Padding * 2 > options.MaxWidth)
        {
            throw new InvalidOperationException(
                $"Frame '{source.Frame.Name}' is wider than the atlas limit.");
        }

        if (x + source.Frame.Width + options.Padding > options.MaxWidth)
        {
            x = options.Padding;
            y = checked(y + rowHeight + options.Padding);
            rowHeight = 0;
        }

        placements.Add(new Placement(source, x, y));
        x = checked(x + source.Frame.Width + options.Padding);
        rowHeight = Math.Max(rowHeight, source.Frame.Height);
        usedWidth = Math.Max(usedWidth, x);
        return (x, y, rowHeight, usedWidth);
    }

    private static VisualSpriteAtlasBakeResult BakePlacements(
        List<Placement> placements,
        int width,
        int height)
    {
        var pixels = new VisualRgba32[checked(width * height)];
        var frameManifest = BuildFrameManifest(placements, pixels, width);
        return new VisualSpriteAtlasBakeResult
        {
            Image = new VisualBakeImage
            {
                Width = width,
                Height = height,
                Pixels = pixels.ToImmutableArray(),
            },
            Frames = frameManifest,
        };
    }

    private static ImmutableArray<VisualSpriteAtlasFrame> BuildFrameManifest(
        List<Placement> placements,
        Span<VisualRgba32> pixels,
        int width)
    {
        var frameManifest = ImmutableArray.CreateBuilder<VisualSpriteAtlasFrame>(
            placements.Count);
        foreach (var placement in placements)
        {
            CopyFrame(placement, pixels, width);
            frameManifest.Add(CreateAtlasFrame(placement));
        }

        return frameManifest.ToImmutable();
    }

    private static VisualSpriteAtlasFrame CreateAtlasFrame(Placement placement) =>
        new()
        {
            AssetId = placement.Source.Asset.AssetId,
            SourceFrame = placement.Source.Frame.Name,
            X = placement.X,
            Y = placement.Y,
            Width = placement.Source.Frame.Width,
            Height = placement.Source.Frame.Height,
            PivotX = placement.Source.Frame.PivotX,
            PivotY = placement.Source.Frame.PivotY,
            DurationSeconds = placement.Source.Frame.DurationSeconds,
        };

    private static void CopyFrame(
        Placement placement,
        Span<VisualRgba32> destination,
        int destinationWidth)
    {
        var source = placement.Source;
        for (var row = 0; row < source.Frame.Height; row++)
        {
            CopyFrameRow(placement, source, row, destination, destinationWidth);
        }
    }

    private static void CopyFrameRow(
        Placement placement,
        SourceFrame source,
        int row,
        Span<VisualRgba32> destination,
        int destinationWidth)
    {
        var sourceOffset = checked(
            ((source.Frame.Y + row) * source.Asset.Width + source.Frame.X) * 4);
        var destinationOffset = checked(
            (placement.Y + row) * destinationWidth + placement.X);
        for (var column = 0; column < source.Frame.Width; column++)
        {
            WriteCopiedPixel(source, sourceOffset, column, destination, destinationOffset);
        }
    }

    private static void WriteCopiedPixel(
        SourceFrame source,
        int sourceOffset,
        int column,
        Span<VisualRgba32> destination,
        int destinationOffset)
    {
        var pixelOffset = sourceOffset + column * 4;
        destination[destinationOffset + column] = new VisualRgba32(
            source.Asset.RgbaPixels[pixelOffset],
            source.Asset.RgbaPixels[pixelOffset + 1],
            source.Asset.RgbaPixels[pixelOffset + 2],
            source.Asset.RgbaPixels[pixelOffset + 3]);
    }

    private sealed record SourceFrame(
        VisualImageAsset Asset,
        VisualSpriteFrame Frame);

    private sealed record Placement(
        SourceFrame Source,
        int X,
        int Y);

    private sealed record AtlasLayout(
        List<Placement> Placements,
        int Width,
        int Height);
}
