using Cubiomes_Viewer.Engine.Data;
using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Biomes;
using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Service.ConditionServ;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;

namespace Cubiomes_Viewer.Engine.Service.StructureServ;

public sealed class StructureBiomeService : IStructureBiomeService
{
    private const int SampleScale = 4;
    private const int SurfaceY = ViewSettings.DefaultSampleHeight;
    private const int ChunkMask = ~15;
    private const int HalfChunk = 8;
    private const int MansionCorner = 7;

    public BiomeSet Find(IWorldGenerator generator, StructureDetails details, StructureBiomeMode mode)
    {
        ArgumentNullException.ThrowIfNull(generator);
        ArgumentNullException.ThrowIfNull(details);

        var y = details.Variant?.Height ?? SurfaceY;
        var found = BiomeSet.Empty;
        foreach (var part in FindParts(generator.Version, details, mode))
            found = found.Union(ReadBiomes(generator, part, y));
        return found;
    }

    private static BlockArea[] FindParts(McVersion version, StructureDetails details, StructureBiomeMode mode)
    {
        if (mode != StructureBiomeMode.Center)
        {
            if (details.Pieces.Length > 0)
                return Array.ConvertAll(details.Pieces, piece => piece.Box.ToBlocks());
            if (details.Variant?.Box is { } start)
                return [start.ToBlocks()];
        }

        var spot = FindJudgedSpot(version, details);
        return [new BlockArea(spot.X, spot.Z, 1, 1)];
    }

    /// <summary>
    /// The spot whose biome decides whether the game places a structure: the middle of its chunk, the corner a mansion is built from
    /// or, from 1.18 on, the middle of the start piece of the structures built from jigsaw pieces. Outposts and camps turn around
    /// their position, which stands in for that middle, as the size of their start piece is unknown.
    /// </summary>
    private static BlockPos FindJudgedSpot(McVersion version, StructureDetails details) => details.Type switch
    {
        StructureType.DesertWell => details.Position,
        StructureType.Mansion => FromChunkCorner(details.Position, MansionCorner),
        StructureType.Village or StructureType.Bastion or StructureType.AncientCity or StructureType.TrialChambers or StructureType.Outpost or StructureType.AbandonedCamp
            when version >= McVersion.V1_18_2 => details.Variant?.Box?.GetMiddle() ?? details.Position,
        _ => FromChunkCorner(details.Position, HalfChunk),
    };

    private static BlockPos FromChunkCorner(BlockPos position, int offset) => new((position.X & ChunkMask) + offset, (position.Z & ChunkMask) + offset);

    private static BiomeSet ReadBiomes(IWorldGenerator generator, BlockArea blocks, int y)
    {
        var grid = SampleGrid.Create(blocks, SampleScale, y);
        var samples = new byte[grid.SampleCount];
        generator.GenerateBiomes(grid, samples);

        var found = BiomeSet.Empty;
        foreach (var biome in samples)
        {
            if (biome != Constants.NoBiomeTileValue)
                found = found.With(biome);
        }

        return found;
    }
}
