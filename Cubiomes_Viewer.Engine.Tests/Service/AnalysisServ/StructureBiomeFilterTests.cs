using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Biomes;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Service.AnalysisServ;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;
using Cubiomes_Viewer.Engine.Tests.Service.ConditionServ;

namespace Cubiomes_Viewer.Engine.Tests.Service.AnalysisServ;

public sealed class StructureBiomeFilterTests : IDisposable
{
    private const int NetherWastes = 8;
    private const int SoulSandValley = 170;
    private const int CrimsonForest = 171;

    private readonly ConditionTestBench _bench = new();

    public void Dispose() => _bench.Dispose();

    private StructureBiomeFilter NetherFilter(long seed = 42)
        => new(_bench.GetGenerator(McVersion.V1_16_5, seed, Dimension.Nether), Dimension.Nether, McVersion.V1_16_5);

    [Fact]
    public void Center_MatchesOnlyWhenPointIsInChosenBiome()
    {
        var wastes = Find(SoulSandValley, NetherWastes);
        var filter = NetherFilter();
        var structure = Details(wastes[SoulSandValley]);

        Assert.Equal(BiomeSet.Of(SoulSandValley), filter.Match(StructureType.Fortress, wastes[SoulSandValley], structure, StructureBiomeMode.Center, BiomeSet.Of(SoulSandValley)));
        Assert.Null(filter.Match(StructureType.Fortress, wastes[SoulSandValley], structure, StructureBiomeMode.Center, BiomeSet.Of(NetherWastes)));
        Assert.Equal(BiomeSet.Of(SoulSandValley), filter.Match(StructureType.Fortress, wastes[SoulSandValley], structure, StructureBiomeMode.Center, BiomeSet.Of(SoulSandValley, NetherWastes)));
    }

    [Fact]
    public void AnyPiece_MatchesWhenAtLeastOnePieceIsInChosenBiome()
    {
        var wastes = Find(SoulSandValley, NetherWastes);
        var filter = NetherFilter();
        var spanning = Details(wastes[SoulSandValley], wastes[NetherWastes]);

        Assert.Equal(BiomeSet.Of(SoulSandValley, NetherWastes), filter.Match(StructureType.Fortress, default, spanning, StructureBiomeMode.AnyPiece, BiomeSet.Of(SoulSandValley)));
        Assert.Equal(BiomeSet.Of(SoulSandValley, NetherWastes), filter.Match(StructureType.Fortress, default, spanning, StructureBiomeMode.AnyPiece, BiomeSet.Of(NetherWastes)));
        Assert.Null(filter.Match(StructureType.Fortress, default, spanning, StructureBiomeMode.AnyPiece, BiomeSet.Of(CrimsonForest)));
    }

    [Fact]
    public void EntireStructure_RequiresAllBiomesToBeChosen()
    {
        var wastes = Find(SoulSandValley, NetherWastes);
        var filter = NetherFilter();
        var spanning = Details(wastes[SoulSandValley], wastes[NetherWastes]);

        Assert.Null(filter.Match(StructureType.Fortress, default, spanning, StructureBiomeMode.EntireStructure, BiomeSet.Of(SoulSandValley)));
        Assert.Equal(BiomeSet.Of(SoulSandValley, NetherWastes), filter.Match(StructureType.Fortress, default, spanning, StructureBiomeMode.EntireStructure, BiomeSet.Of(SoulSandValley, NetherWastes)));
        Assert.Equal(BiomeSet.Of(SoulSandValley, NetherWastes), filter.Match(StructureType.Fortress, default, spanning, StructureBiomeMode.EntireStructure, BiomeSet.Of(SoulSandValley, NetherWastes, CrimsonForest)));
        Assert.Null(filter.Match(StructureType.Fortress, default, spanning, StructureBiomeMode.EntireStructure, BiomeSet.Of(NetherWastes)));
    }

    [Fact]
    public void StructureWithoutPieces_UsesVariantBox()
    {
        var wastes = Find(SoulSandValley, NetherWastes);
        var filter = NetherFilter();
        var structure = new StructureDetails
        {
            Type = StructureType.Fortress,
            Position = wastes[SoulSandValley],
            Pieces = [],
            Variant = new StructureVariant { Box = BoxAt(wastes[SoulSandValley]) },
        };

        Assert.Equal(BiomeSet.Of(SoulSandValley), filter.Match(StructureType.Fortress, default, structure, StructureBiomeMode.AnyPiece, BiomeSet.Of(SoulSandValley)));
        Assert.Equal(BiomeSet.Of(SoulSandValley), filter.Match(StructureType.Fortress, default, structure, StructureBiomeMode.EntireStructure, BiomeSet.Of(SoulSandValley)));
        Assert.Null(filter.Match(StructureType.Fortress, default, structure, StructureBiomeMode.EntireStructure, BiomeSet.Of(NetherWastes)));
    }

    [Fact]
    public void StructureWithoutExtent_UsesItsPosition()
    {
        var wastes = Find(SoulSandValley);
        var filter = NetherFilter();
        var structure = new StructureDetails
        {
            Type = StructureType.Village,
            Position = wastes[SoulSandValley],
            Pieces = [],
        };

        Assert.Equal(BiomeSet.Of(SoulSandValley), filter.Match(StructureType.Village, wastes[SoulSandValley], structure, StructureBiomeMode.AnyPiece, BiomeSet.Of(SoulSandValley)));
        Assert.Equal(BiomeSet.Of(SoulSandValley), filter.Match(StructureType.Village, wastes[SoulSandValley], structure, StructureBiomeMode.Center, BiomeSet.Of(SoulSandValley)));
        Assert.Null(filter.Match(StructureType.Village, wastes[SoulSandValley], structure, StructureBiomeMode.Center, BiomeSet.Of(NetherWastes)));
    }

    private static StructureDetails Details(params BlockPos[] positions)
        => new()
        {
            Type = StructureType.Fortress,
            Position = positions[0],
            Pieces = [.. positions.Select(PieceAt)],
        };

    private static StructurePiece PieceAt(BlockPos position) => new(0, 0, 0, BoxAt(position));

    private static BlockBox BoxAt(BlockPos position) => new(position.X, 0, position.Z, position.X, 0, position.Z);

    private Dictionary<int, BlockPos> Find(params int[] biomes)
    {
        const int scale = 4;
        const int half = 512;
        var size = half * 2;
        var buffer = new byte[size * size];

        _bench.GetGenerator(McVersion.V1_16_5, 42, Dimension.Nether)
            .GenerateBiomes(new BiomeArea(scale, -half, -half, size, size, 0), buffer);

        var wanted = biomes.ToHashSet();
        var found = new Dictionary<int, BlockPos>();

        for (var index = 0; index < buffer.Length && found.Count < wanted.Count; index++)
        {
            var biome = buffer[index];
            if (wanted.Contains(biome) && !found.ContainsKey(biome))
            {
                var x = -half + index % size;
                var z = -half + index / size;
                found[biome] = new BlockPos(x * scale, z * scale);
            }
        }

        foreach (var biome in biomes)
        {
            if (!found.ContainsKey(biome))
                throw new InvalidOperationException($"Biome {biome} was not found within {half} cells of the origin.");
        }

        return found;
    }
}