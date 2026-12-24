
using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Biomes;
using Cubiomes_Viewer.Engine.Data.Search;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Extensions;
using Cubiomes_Viewer.Engine.Repository.AppDataRepo;
using Cubiomes_Viewer.Engine.Service.AnalysisServ;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;
using Cubiomes_Viewer.Engine.Tests.Service.ConditionServ;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Engine.Tests.Service.AnalysisServ;

public sealed class StructureBiomeListingTests : IDisposable
{
    private const int SoulSandValley = 170;
    private const int CrimsonForest = 171;

    private static readonly BlockPos _reference = new(0, 0);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cubiomes-viewer-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider _services;
    private readonly IAnalysisService _analysis;
    private readonly ConditionTestBench _bench = new();

    public StructureBiomeListingTests()
    {
        _services = new ServiceCollection()
            .AddLogging()
            .AddCubiomesEngine()
            .AddSingleton<IAppDataStore>(new FileSystemAppDataStore(_directory))
            .BuildServiceProvider();

        _analysis = _services.GetRequiredService<IAnalysisService>();
    }

    public void Dispose()
    {
        _services.Dispose();
        _bench.Dispose();

        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Theory]
    [InlineData(StructureType.Fortress, McVersion.V1_16_5, 42L, Dimension.Nether)]
    [InlineData(StructureType.Fortress, McVersion.V1_21_3, 77L, Dimension.Nether)]
    [InlineData(StructureType.Village, McVersion.V1_16_5, 1234L, Dimension.Overworld)]
    [InlineData(StructureType.Village, McVersion.V1_21_3, 99L, Dimension.Overworld)]
    [InlineData(StructureType.EndCity, McVersion.V1_21_3, 42L, Dimension.End)]
    public async Task ListStructuresAsync_FiltersByBiomeCorrectly(
        StructureType type, McVersion version, long seed, Dimension dimension)
    {
        var area = SearchArea.Square(4096);
        var world = new WorldKey(seed, version, dimension, new SearchDefinition().Flags);
        var generator = _bench.GetGenerator(version, seed, dimension);

        var facts = DescribeAll(generator, dimension, version, type, area);
        Assert.NotEmpty(facts);

        var chosen = MostCommonExtentBiome(facts);
        Assert.False(chosen.IsEmpty);

        foreach (var mode in Enum.GetValues<StructureBiomeMode>())
        {
            var expected = facts.Where(fact => Meets(fact, mode, chosen)).ToList();

            var listing = Assert.Single(await _analysis.ListStructuresAsync(
                [new StructureListRequest(world, type, area, _reference, Describe: true, Biomes: chosen, Mode: mode)],
                cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal(expected.Select(fact => fact.Position), listing.Entries.Select(entry => entry.Position));
            Assert.Equal(expected.Select(fact => Reported(fact, mode)), listing.Entries.Select(entry => entry.Biomes));
        }
    }

    [Fact]
    public async Task ListStructuresAsync_AnyPieceReportsAllBiomes()
    {
        var world = new WorldKey(42, McVersion.V1_16_5, Dimension.Nether, new SearchDefinition().Flags);
        var area = SearchArea.Square(4096);

        var listing = Assert.Single(await _analysis.ListStructuresAsync(
            [new StructureListRequest(world, StructureType.Fortress, area, _reference, Describe: true, Biomes: BiomeSet.Of(SoulSandValley), Mode: StructureBiomeMode.AnyPiece)],
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.NotEmpty(listing.Entries);
        Assert.All(listing.Entries, entry => Assert.True(entry.Biomes.Contains(SoulSandValley)));
        Assert.Contains(listing.Entries, entry => entry.Biomes.Count > 1);
    }

    [Fact]
    public async Task ListStructuresAsync_EntireStructureOnlyKeepsMatchingFortresses()
    {
        var world = new WorldKey(42, McVersion.V1_16_5, Dimension.Nether, new SearchDefinition().Flags);
        var area = SearchArea.Square(4096);
        var chosen = BiomeSet.Of(SoulSandValley, CrimsonForest);

        var entire = Assert.Single(await _analysis.ListStructuresAsync(
            [new StructureListRequest(world, StructureType.Fortress, area, _reference, Describe: true, Biomes: chosen, Mode: StructureBiomeMode.EntireStructure)],
            cancellationToken: TestContext.Current.CancellationToken));

        var anyPiece = Assert.Single(await _analysis.ListStructuresAsync(
            [new StructureListRequest(world, StructureType.Fortress, area, _reference, Describe: true, Biomes: chosen, Mode: StructureBiomeMode.AnyPiece)],
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.All(entire.Entries, entry =>
        {
            Assert.False(entry.Biomes.IsEmpty);
            Assert.True(entry.Biomes.IsSubsetOf(chosen));
            Assert.Contains(anyPiece.Entries, other => other.Position == entry.Position);
        });
    }

    [Fact]
    public async Task ListStructuresAsync_IncludesPiecesOutsideSearchArea()
    {
        var world = new WorldKey(42, McVersion.V1_16_5, Dimension.Nether, new SearchDefinition().Flags);
        var area = SearchArea.Square(4096);
        var blocks = area.ToBlocks(_reference);

        var listing = Assert.Single(await _analysis.ListStructuresAsync(
            [new StructureListRequest(world, StructureType.Fortress, area, _reference, Describe: true, Biomes: BiomeSet.Of(SoulSandValley), Mode: StructureBiomeMode.AnyPiece)],
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.NotEmpty(listing.Entries);
        Assert.All(listing.Entries, entry => Assert.True(area.Contains(_reference, entry.Position)));

        Assert.Contains(listing.Entries, entry => entry.Details!.Pieces.Any(piece =>
            piece.Box.MinX < blocks.X || piece.Box.MaxX >= blocks.Right || piece.Box.MinZ < blocks.Z || piece.Box.MaxZ >= blocks.Bottom));
    }

    [Fact]
    public async Task ListStructuresAsync_UsesBiomesAvailableInThatVersion()
    {
        var area = SearchArea.Square(4096);

        var old = Assert.Single(await _analysis.ListStructuresAsync(
            [new StructureListRequest(new WorldKey(42, McVersion.V1_15_2, Dimension.Nether, new SearchDefinition().Flags), StructureType.Fortress, area, _reference, Describe: false, Biomes: BiomeSet.Of(SoulSandValley), Mode: StructureBiomeMode.AnyPiece)],
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Empty(old.Entries);

        var modern = Assert.Single(await _analysis.ListStructuresAsync(
            [new StructureListRequest(new WorldKey(42, McVersion.V1_16_5, Dimension.Nether, new SearchDefinition().Flags), StructureType.Fortress, area, _reference, Describe: false, Biomes: BiomeSet.Of(SoulSandValley), Mode: StructureBiomeMode.AnyPiece)],
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.NotEmpty(modern.Entries);
    }

    private List<Fact> DescribeAll(IWorldGenerator generator, Dimension dimension, McVersion version, StructureType type, SearchArea area)
    {
        var positions = generator.FindStructures(type, area.ToBlocks(_reference))
            .Where(position => area.Contains(_reference, position))
            .OrderBy(position => position.SquaredDistanceTo(_reference))
            .ThenBy(position => position.Z)
            .ThenBy(position => position.X);

        List<Fact> facts = [];

        foreach (var position in positions)
        {
            var details = generator.DescribeStructure(type, position);
            facts.Add(new Fact(
                position,
                ExtentBiomes(generator, dimension, version, details),
                CentreBiome(generator, dimension, version, details)));
        }

        return facts;
    }

    private static bool Meets(Fact fact, StructureBiomeMode mode, BiomeSet chosen) => mode switch
    {
        StructureBiomeMode.Center => fact.Centre.Intersects(chosen),
        StructureBiomeMode.AnyPiece => fact.Extent.Intersects(chosen),
        StructureBiomeMode.EntireStructure => !fact.Extent.IsEmpty && fact.Extent.IsSubsetOf(chosen),
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };

    private static BiomeSet Reported(Fact fact, StructureBiomeMode mode)
        => mode == StructureBiomeMode.Center ? fact.Centre : fact.Extent;

    private static BiomeSet MostCommonExtentBiome(List<Fact> facts)
    {
        var tally = new Dictionary<int, int>();

        foreach (var fact in facts)
        {
            foreach (var biome in fact.Extent.ToArray())
                tally[biome] = tally.GetValueOrDefault(biome) + 1;
        }

        if (tally.Count == 0)
            return BiomeSet.Empty;

        var best = tally.OrderByDescending(pair => pair.Value).First().Key;
        return BiomeSet.Of(best);
    }

    private readonly record struct Fact(BlockPos Position, BiomeSet Extent, BiomeSet Centre);

    private BiomeSet ExtentBiomes(IWorldGenerator generator, Dimension dimension, McVersion version, StructureDetails details)
    {
        var met = BiomeSet.Empty;

        foreach (var box in FootprintBoxes(details))
            met = met.Union(SampleBoxDirectly(generator, dimension, version, box));

        return met;
    }

    private BiomeSet CentreBiome(IWorldGenerator generator, Dimension dimension, McVersion version, StructureDetails details)
    {
        var y = MiddleY(details);
        var box = new BlockBox(details.Position.X, y, details.Position.Z, details.Position.X, y, details.Position.Z);
        return SampleBoxDirectly(generator, dimension, version, box);
    }

    private static BlockBox[] FootprintBoxes(StructureDetails details)
    {
        if (details.Pieces is { Length: > 0 } pieces)
            return [.. pieces.Select(piece => piece.Box)];

        if (details.Variant?.Box is { } box)
            return [box];

        var y = MiddleY(details);
        return [new BlockBox(details.Position.X, y, details.Position.Z, details.Position.X, y, details.Position.Z)];
    }

    private static int MiddleY(StructureDetails details)
    {
        if (details.Pieces is { Length: > 0 } pieces)
            return (pieces.Min(piece => piece.Box.MinY) + pieces.Max(piece => piece.Box.MaxY)) / 2;

        if (details.Variant?.Box is { } box)
            return (box.MinY + box.MaxY) / 2;

        return 0;
    }

    private static BiomeSet SampleBoxDirectly(IWorldGenerator generator, Dimension dimension, McVersion version, BlockBox box)
    {
        var scale = ScaleFor(dimension);
        var met = BiomeSet.Empty;

        for (var x = FloorDivide(box.MinX, scale); x <= FloorDivide(box.MaxX, scale); x++)
        {
            for (var z = FloorDivide(box.MinZ, scale); z <= FloorDivide(box.MaxZ, scale); z++)
            {
                foreach (var y in HeightsFor(dimension, version, box))
                {
                    var biome = generator.GetBiomeAt(scale, x, y, z);
                    if (biome is >= 0 and < BiomeSet.MaxBiome)
                        met = met.With(biome);
                }
            }
        }

        return met;
    }

    private static int ScaleFor(Dimension dimension) => dimension == Dimension.Nether ? 4 : 1;

    private static IEnumerable<int> HeightsFor(Dimension dimension, McVersion version, BlockBox box)
    {
        if (dimension == Dimension.Nether)
        {
            yield return box.MinY >> 2;
            yield break;
        }

        var changesWithHeight = (dimension == Dimension.Overworld && version >= McVersion.V1_18_2)
            || (dimension == Dimension.End && version >= McVersion.V1_15_2);

        if (!changesWithHeight)
        {
            yield return box.MinY;
            yield break;
        }

        for (var y = box.MinY; y <= box.MaxY; y++)
            yield return y;
    }

    private static int FloorDivide(int value, int divisor) => (int)Math.Floor(value / (double)divisor);
}
