using System.Numerics;
using Novolis.Modeling;

namespace Novolis.Visual.Adapters.Rendering;

internal sealed record AssetGeometrySpec(
    string Suffix,
    string Name,
    MeshPrimitiveKind Primitive,
    Vector3 Size,
    Vector3 Position,
    Vector3 Rotation);