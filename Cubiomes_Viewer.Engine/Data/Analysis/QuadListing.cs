using Cubiomes_Viewer.Engine.Data.Biomes;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;

namespace Cubiomes_Viewer.Engine.Data.Analysis;

/// <summary>The quads of a structure type in an area, best constellation first and then nearest to the reference point.</summary>
public sealed class QuadListing
{
    public required StructureType Type { get; init; }

    public required QuadEntry[] Entries { get; init; }
}

/// <summary>
/// Four structures in range of one point: how close they are, their middle, where each attempts to generate, how many of
/// them the biomes let generate and, when it was asked for, the biomes a biome filter kept the quad for.
/// </summary>
public sealed record QuadEntry(QuadQuality Quality, BlockPos Middle, BlockPos[] Structures, int Generating, BiomeSet Biomes = default);
