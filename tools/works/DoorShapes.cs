namespace CastleWorks;

/// <summary>Size of the doors that are boarded up, by mesh: a door record does not tell which way it faces.</summary>
static class DoorShapes
{
    /// <summary>Local axis along which a door is wide. Flat: trapdoor.</summary>
    public enum Axis { X, Y, Flat }

    /// <param name="Offset">Distance of the boards from the door.</param>
    public record Leaf(Axis Wide, float Width, float Height, float Offset);

    static readonly Dictionary<string, Leaf> ByMesh = new(StringComparer.OrdinalIgnoreCase)
    {
        ["WinterholdLDoor02.nif"] = new(Axis.X, 256, 320, 16),
        ["WinterholdLDoor01.nif"] = new(Axis.X, 118, 188, 14),
        ["WinterholdAnimDoor01.nif"] = new(Axis.X, 118, 188, 14),
        ["WinterholdTrapdoor01.nif"] = new(Axis.Flat, 96, 96, 14),
        ["DwemerSmallDoorLoad01.nif"] = new(Axis.X, 150, 238, 20),
        ["DLC2RRDoorLoad01.nif"] = new(Axis.X, 96, 176, 18),
        ["SERuinsDoor01.nif"] = new(Axis.Y, 322, 515, 24),
        ["CasExFreeLgDoorLoad01.nif"] = new(Axis.X, 272, 376, 24),
        ["SERuinsDoorLoad01.nif"] = new(Axis.Y, 286, 515, 24),
    };

    public static Leaf Of(string mesh) => ByMesh.TryGetValue(Path.GetFileName(mesh), out var leaf)
        ? leaf
        : throw new InvalidOperationException($"unknown door mesh {mesh}: add its size to {nameof(DoorShapes)}");
}
