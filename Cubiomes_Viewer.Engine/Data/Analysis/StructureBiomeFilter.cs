using Cubiomes_Viewer.Engine.Data.Biomes;

namespace Cubiomes_Viewer.Engine.Data.Analysis;

/// <summary>Keeps only the structures that lie in certain biomes.</summary>
public sealed record StructureBiomeFilter(BiomeSet Biomes, StructureBiomeMode Mode)
{
    /// <summary>Whether a structure is kept, given the biomes of the part that <see cref="Mode"/> looks at.</summary>
    public bool IsMetBy(BiomeSet found)
        => Mode == StructureBiomeMode.EntireStructure ? !found.IsEmpty && found.IsSubsetOf(Biomes) : found.Intersects(Biomes);
}
