using Cubiomes_Viewer.Engine.Data.Biomes;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;

namespace Cubiomes_Viewer.Engine.Data.Analysis;

/// <summary>The structures of one type in an area, nearest to the reference point first.</summary>
public sealed class StructureListing
{
    public required StructureType Type { get; init; }

    /// <summary>The dimension the structures generate in.</summary>
    public required Dimension Dimension { get; init; }

    public required StructureEntry[] Entries { get; init; }
}

/// <summary>
/// One structure: where it is, and when it was asked for, its details. <see cref="Biomes"/> holds the biomes the structure's
/// extent meets, when a biome filter was asked for; it is empty otherwise.
/// </summary>
public sealed record StructureEntry(BlockPos Position, StructureDetails? Details, BiomeSet Biomes = default);
