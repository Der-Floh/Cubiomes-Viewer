using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Compute;
using Cubiomes_Viewer.Engine.Service.ComputeServ;
using Cubiomes_Viewer.Engine.Service.StructureServ;

namespace Cubiomes_Viewer.Engine.Service.AnalysisServ;

/// <summary>Lists the structures of one type that generate in an area, in the dimension the type generates in.</summary>
public sealed class StructureListJobHandler(IStructureFinder structureFinder) : IJobHandler<StructureListJob, StructureListing>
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

        var filtering = !request.Biomes.IsEmpty;
        var biomes = filtering ? new StructureBiomeFilter(generator, placement.Dimension, request.World.Version) : null;

        List<StructureEntry> entries = [];
        foreach (var position in positions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var details = request.Describe || filtering ? generator.DescribeStructure(request.Type, position) : null;
            var met = biomes?.Match(request.Type, position, details, request.Mode, request.Biomes);
            if (filtering && met is null)
                continue;
            entries.Add(new StructureEntry(position, request.Describe ? details : null, met ?? default));
        }

        return new StructureListing { Type = request.Type, Dimension = placement.Dimension, Entries = [.. entries] };
    }
}
