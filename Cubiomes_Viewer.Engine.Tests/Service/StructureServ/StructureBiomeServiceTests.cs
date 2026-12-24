using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Biomes;
using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Extensions;
using Cubiomes_Viewer.Engine.Service.StructureServ;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;
using Cubiomes_Viewer.Engine.Tests.Service.WorldGenServ;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Engine.Tests.Service.StructureServ;

/// <summary>The biomes of real structures, against the biomes their types can generate in and against reading them block by block.</summary>
public sealed class StructureBiomeServiceTests : IDisposable
{
    private const long Seed = 262;
    private const int DarkForest = 29;
    private const int LushCaves = 175;

    private static readonly long[] _seedsWithEveryType = [4, 5, 6];
    private static readonly StructureType[] _typesWithUnknownStartPiece = [StructureType.Outpost, StructureType.AbandonedCamp];

    private readonly ServiceProvider _services = new ServiceCollection().AddLogging().AddCubiomesEngine().BuildServiceProvider();
    private readonly IStructureBiomeService _service;

    public StructureBiomeServiceTests()
    {
        _service = _services.GetRequiredService<IStructureBiomeService>();
    }

    public void Dispose() => _services.Dispose();

    /// <summary>Every type with a biome rule, except from 1.18 on those whose middle the generator does not know.</summary>
    public static TheoryData<StructureType, McVersion> TypesWithABiomeRule()
    {
        var catalog = TestEngine.CreateStructureCatalog();
        var cases = new TheoryData<StructureType, McVersion>();
        foreach (var version in new[] { McVersion.V1_16_5, McVersion.V1_21_3, McVersion.V26_3 })
        {
            foreach (var type in Enum.GetValues<Dimension>().SelectMany(dimension => catalog.GetWithBiomeRule(version, dimension)).Select(info => info.Type))
            {
                if (version < McVersion.V1_18_2 || !_typesWithUnknownStartPiece.Contains(type))
                    cases.Add(type, version);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(TypesWithABiomeRule))]
    public void Find_Middle_IsABiomeTheGamePlacesTheTypeIn(StructureType type, McVersion version)
    {
        const int structuresPerWorld = 25;
        var finder = new CubiomesStructureFinder();
        Assert.True(finder.TryGetPlacement(type, version, out var placement));
        Assert.True(finder.TryGetViableBiomes(type, version, out var viable));

        List<int> found = [];
        foreach (var seed in _seedsWithEveryType)
        {
            using var generator = CreateGenerator(version, placement.Dimension, seed);
            found.AddRange(StructureSamples.FindSome(generator, type, structuresPerWorld).Select(position => Assert.Single(Find(generator, type, position, StructureBiomeMode.Center).ToArray())));
        }

        Assert.NotEmpty(found);
        Assert.All(found, biome => Assert.Contains(biome, viable));
    }

    [Fact]
    public void Find_MansionAboveLushCaves_IsInTheForestItStandsIn()
    {
        var mansion = new BlockPos(-4400, -736);
        using var generator = CreateGenerator(McVersion.V1_21_3, Dimension.Overworld);

        var found = Enum.GetValues<StructureBiomeMode>().Select(mode => Find(generator, StructureType.Mansion, mansion, mode));

        Assert.Equal(LushCaves, generator.GetBiomeAt(1, mansion.X, 0, mansion.Z));
        Assert.All(found, biomes => Assert.Equal(BiomeSet.Of(DarkForest), biomes));
    }

    [Theory]
    [InlineData(StructureType.Fortress, McVersion.V1_16_5, Dimension.Nether)]
    [InlineData(StructureType.EndCity, McVersion.V1_21_3, Dimension.End)]
    [InlineData(StructureType.Mineshaft, McVersion.V1_21_3, Dimension.Overworld)]
    public void Find_StructureKnownPieceByPiece_IsInTheBiomesUnderAllOfThem(StructureType type, McVersion version, Dimension dimension)
    {
        const int structures = 5;
        using var generator = CreateGenerator(version, dimension);

        Assert.All(StructureSamples.FindSome(generator, type, structures), position =>
        {
            var pieces = generator.DescribeStructure(type, position).Pieces;
            var expected = ReadBlockByBlock(generator, pieces.Select(piece => piece.Box), ViewSettings.DefaultSampleHeight);

            Assert.NotEmpty(pieces);
            Assert.Equal(expected, Find(generator, type, position, StructureBiomeMode.AnyPiece));
            Assert.Equal(expected, Find(generator, type, position, StructureBiomeMode.EntireStructure));
        });
    }

    [Theory]
    [InlineData(StructureType.Village, null)]
    [InlineData(StructureType.RuinedPortal, null)]
    [InlineData(StructureType.AncientCity, -27)]
    public void Find_StructureKnownByItsStartPiece_IsInTheBiomesUnderItAtItsHeight(StructureType type, int? height)
    {
        const int structures = 20;
        using var generator = CreateGenerator(McVersion.V1_21_3, Dimension.Overworld);

        Assert.All(StructureSamples.FindSome(generator, type, structures), position =>
        {
            var start = Assert.NotNull(generator.DescribeStructure(type, position).Variant?.Box);

            Assert.Equal(ReadBlockByBlock(generator, [start], height ?? ViewSettings.DefaultSampleHeight), Find(generator, type, position, StructureBiomeMode.AnyPiece));
        });
    }

    private BiomeSet Find(IWorldGenerator generator, StructureType type, BlockPos position, StructureBiomeMode mode)
        => _service.Find(generator, generator.DescribeStructure(type, position), mode);

    private static BiomeSet ReadBlockByBlock(IWorldGenerator generator, IEnumerable<BlockBox> boxes, int y)
    {
        var cells = boxes
            .SelectMany(box => Enumerable.Range(box.MinX, box.SizeX).SelectMany(x => Enumerable.Range(box.MinZ, box.SizeZ).Select(z => (X: x >> 2, Z: z >> 2))))
            .Distinct();
        return BiomeSet.Of([.. cells.Select(cell => generator.GetBiomeAt(4, cell.X, y >> 2, cell.Z))]);
    }

    private static CubiomesWorldGenerator CreateGenerator(McVersion version, Dimension dimension, long seed = Seed)
    {
        var generator = new CubiomesWorldGenerator(version, GeneratorFlags.None);
        generator.Apply(dimension, seed);
        return generator;
    }
}
