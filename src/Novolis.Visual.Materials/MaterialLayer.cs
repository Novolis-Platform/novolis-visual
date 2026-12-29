using Novolis.Visual.Definitions;

namespace Novolis.Visual.Materials;

/// <summary>
/// Ordered material layer. Weight, mute, and solo affect resolved output.
/// </summary>
public sealed record MaterialLayer
{
    public MaterialLayer(
        string id,
        string name,
        int order,
        double weight = 1,
        bool muted = false,
        bool solo = false,
        MaterialLayerKind kind = MaterialLayerKind.Surface,
        MaterialValue? finish = null)
    {
        Id = Required(id, nameof(id));
        Name = Required(name, nameof(name));
        if (order < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(order));
        }

        if (!double.IsFinite(weight) || weight is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(weight));
        }

        Order = order;
        Weight = weight;
        Muted = muted;
        Solo = solo;
        Kind = kind;
        Finish = finish;
    }

    public string Id { get; }

    public string Name { get; }

    public int Order { get; }

    public double Weight { get; }

    public bool Muted { get; }

    public bool Solo { get; }

    public MaterialLayerKind Kind { get; }

    public MaterialValue? Finish { get; }

    private static string Required(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
                "A non-empty value is required.",
                name);
        }

        return value.Trim();
    }
}
