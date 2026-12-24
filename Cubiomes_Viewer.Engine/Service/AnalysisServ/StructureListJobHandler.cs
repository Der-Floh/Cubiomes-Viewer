using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Compute;
using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Service.ComputeServ;
using Cubiomes_Viewer.Engine.Service.StructureServ;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;

namespace Cubiomes_Viewer.Engine.Service.AnalysisServ;

/// <summary>Lists the structures of one type that generate in an area, in the dimension the type generates in.</summary>
public sealed class StructureListJobHandler(IStructureFinder structureFinder, IStructureBiomeService structureBiomes) : IJobHandler<StructureListJob, StructureListing>
{
    public StructureListing Handle(StructureListJob job, IWorkerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(context);

        var request = job.Request;
        if (!structureFinder.TryGetPlacement(request.Type, request.World.Version, out var placement))
            return new StructureListing { Type = request.Type, Dimension = request.World.Dimension, Entries = [] };

        var generator = context.GetGenerator(request.World with { Dimension = placement.Dimension });
        var positions = generator.FindStructures(request.Type, request.Area.ToBlocks(request.Reference))
            .Where(position => request.Area.Contains(request.Reference, position))
            .OrderBy(position => position.SquaredDistanceTo(request.Reference))
            .ThenBy(position => position.Z)
            .ThenBy(position => position.X);

        List<StructureEntry> entries = [];
        foreach (var position in positions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (CreateEntry(request, generator, position) is { } entry)
                entries.Add(entry);
        }

        return new StructureListing { Type = request.Type, Dimension = placement.Dimension, Entries = [.. entries] };
    }

    /// <returns><see langword="null"/> when the biome filter leaves the structure out.</returns>
    private StructureEntry? CreateEntry(StructureListRequest request, IWorldGenerator generator, BlockPos position)
    {
        if (request.BiomeFilter is not { } filter)
            return new StructureEntry(position, request.Describe ? generator.DescribeStructure(request.Type, position) : null);

        var details = generator.DescribeStructure(request.Type, position);
        var biomes = structureBiomes.Find(generator, details, filter.Mode);
        return filter.IsMetBy(biomes) ? new StructureEntry(position, request.Describe ? details : null, biomes) : null;
    }
}
