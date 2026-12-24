using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Biomes;
using Cubiomes_Viewer.Engine.Data.Compute;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Extensions;
using Cubiomes_Viewer.Engine.Service.ComputeServ;
using Cubiomes_Viewer.Engine.Service.StructureServ;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;

namespace Cubiomes_Viewer.Engine.Service.AnalysisServ;

/// <summary>Lists the quads of a structure type whose middle lies in an area, with how many of the four the biomes let generate.</summary>
public sealed class QuadListJobHandler(IQuadFinder quadFinder, IStructureFinder structureFinder, IStructureBiomeService structureBiomes) : IJobHandler<QuadListJob, QuadListing>
{
    public QuadListing Handle(QuadListJob job, IWorkerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(context);

        var request = job.Request;
        var version = request.World.Version;
        if (!quadFinder.SupportsQuads(request.Type, version) || !structureFinder.TryGetPlacement(request.Type, version, out var placement))
            return new QuadListing { Type = request.Type, Entries = [] };

        var quads = FindQuads(request, placement.RegionBlocks);
        var generator = context.GetGenerator(request.World with { Dimension = placement.Dimension });
        List<QuadEntry> entries = [];
        Span<BlockPos> positions = stackalloc BlockPos[StructureFinderExtensions.StructuresPerQuad];

        foreach (var quad in quads)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (quad.Quality > request.Worst || !structureFinder.TryGetQuadPositions(request.Type, version, request.World.Rules, request.World.Seed, quad, positions))
                continue;

            var middle = BlockPos.MiddleOf(positions);
            if (request.Area.Contains(request.Reference, middle) && CreateEntry(request, generator, quad.Quality, middle, positions.ToArray()) is { } entry)
                entries.Add(entry);
        }

        return new QuadListing { Type = request.Type, Entries = [.. entries.OrderBy(entry => entry.Quality).ThenBy(entry => entry.Middle.SquaredDistanceTo(request.Reference))] };
    }

    /// <summary>The quads whose first region lies one region before the area up to its end, so that every quad with its middle inside is among them.</summary>
    private ReadOnlySpan<QuadPosition> FindQuads(QuadListRequest request, int regionBlocks)
    {
        var blocks = request.Area.ToBlocks(request.Reference);
        var (x0, z0) = (FloorDivide(blocks.X, regionBlocks) - 1, FloorDivide(blocks.Z, regionBlocks) - 1);
        var (x1, z1) = (FloorDivide(blocks.Right - 1, regionBlocks), FloorDivide(blocks.Bottom - 1, regionBlocks));
        var quads = new QuadPosition[(x1 - x0 + 1) * (z1 - z0 + 1)];
        var count = quadFinder.FindQuads(request.Type, request.World.Version, request.World.Rules, request.World.Seed, x0, z0, x1, z1, quads);
        return quads.AsSpan(0, count);
    }

    /// <returns><see langword="null"/> when the biome filter leaves the quad out.</returns>
    private QuadEntry? CreateEntry(QuadListRequest request, IWorldGenerator generator, QuadQuality quality, BlockPos middle, BlockPos[] structures)
    {
        BlockPos[] generating = [.. structures.Where(position => generator.CanGenerateStructure(request.Type, position))];
        if (request.BiomeFilter is not { } filter)
            return new QuadEntry(quality, middle, structures, generating.Length);

        var biomes = generating
            .Select(position => structureBiomes.Find(generator, generator.DescribeStructure(request.Type, position), filter.Mode))
            .Aggregate(BiomeSet.Empty, (found, next) => found.Union(next));
        return filter.IsMetBy(biomes) ? new QuadEntry(quality, middle, structures, generating.Length, biomes) : null;
    }

    private static int FloorDivide(int value, int divisor) => (int)Math.Floor(value / (double)divisor);
}
