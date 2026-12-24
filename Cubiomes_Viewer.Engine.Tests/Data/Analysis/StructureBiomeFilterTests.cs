using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Biomes;

namespace Cubiomes_Viewer.Engine.Tests.Data.Analysis;

public sealed class StructureBiomeFilterTests
{
    private const int Plains = 1;
    private const int Desert = 2;
    private const int Taiga = 5;

    [Theory]
    [InlineData(StructureBiomeMode.Center, new[] { Plains }, true)]
    [InlineData(StructureBiomeMode.Center, new[] { Taiga }, false)]
    [InlineData(StructureBiomeMode.AnyPiece, new[] { Plains, Taiga }, true)]
    [InlineData(StructureBiomeMode.AnyPiece, new[] { Taiga }, false)]
    [InlineData(StructureBiomeMode.EntireStructure, new[] { Plains, Desert }, true)]
    [InlineData(StructureBiomeMode.EntireStructure, new[] { Plains, Taiga }, false)]
    public void IsMetBy_AsMuchOfTheStructureAsTheModeAsks(StructureBiomeMode mode, int[] found, bool expected)
        => Assert.Equal(expected, new StructureBiomeFilter(BiomeSet.Of(Plains, Desert), mode).IsMetBy(BiomeSet.Of(found)));

    [Theory]
    [InlineData(StructureBiomeMode.Center)]
    [InlineData(StructureBiomeMode.AnyPiece)]
    [InlineData(StructureBiomeMode.EntireStructure)]
    public void IsMetBy_StructureInNoBiome_IsNeverKept(StructureBiomeMode mode)
        => Assert.False(new StructureBiomeFilter(BiomeSet.Of(Plains), mode).IsMetBy(BiomeSet.Empty));
}
