using Cubiomes_Viewer.Engine.Data;
using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Biomes;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;

namespace Cubiomes_Viewer.Engine.Service.AnalysisServ;

internal sealed class StructureBiomeFilter
{
    private readonly IWorldGenerator _generator;
    private readonly Dimension _dimension;
    private readonly McVersion _version;

    public StructureBiomeFilter(IWorldGenerator generator, Dimension dimension, McVersion version)
    {
        _generator = generator;
        _dimension = dimension;
        _version = version;
    }

    public BiomeSet? Match(StructureType type, BlockPos position, StructureDetails? details, StructureBiomeMode mode, BiomeSet chosen)
    {
        if (mode == StructureBiomeMode.Center)
        {
            var center = SampleBox(CenterBox(position, details));
            return center.Intersects(chosen) ? center : null;
        }

        var met = BiomeSet.Empty;
        foreach (var box in FootprintBoxes(position, details))
            met = met.Union(SampleBox(box));

        return mode switch
        {
            StructureBiomeMode.AnyPiece when met.Intersects(chosen) => met,
            StructureBiomeMode.EntireStructure when !met.IsEmpty && met.IsSubsetOf(chosen) => met,
            _ => null,
        };
    }

    private static BlockBox CenterBox(BlockPos position, StructureDetails? details)
    {
        var y = MiddleY(details);
        return new BlockBox(position.X, y, position.Z, position.X, y, position.Z);
    }

    private static int MiddleY(StructureDetails? details)
    {
        if (details?.Pieces is { Length: > 0 } pieces)
            return (pieces.Min(piece => piece.Box.MinY) + pieces.Max(piece => piece.Box.MaxY)) / 2;
        if (details?.Variant?.Box is { } box)
            return (box.MinY + box.MaxY) / 2;
        return 0;
    }

    private static BlockBox[] FootprintBoxes(BlockPos position, StructureDetails? details)
    {
        if (details?.Pieces is { Length: > 0 } pieces)
            return [.. pieces.Select(piece => piece.Box)];
        if (details?.Variant?.Box is { } box)
            return [box];
        return [CenterBox(position, details)];
    }

    private BiomeSet SampleBox(BlockBox box)
    {
        var scale = ScaleFor(_dimension);
        var left = FloorDivide(box.MinX, scale);
        var right = FloorDivide(box.MaxX, scale);
        var top = FloorDivide(box.MinZ, scale);
        var bottom = FloorDivide(box.MaxZ, scale);
        var sizeX = right - left + 1;
        var sizeZ = bottom - top + 1;
        var buffer = new byte[sizeX * sizeZ];
        var met = BiomeSet.Empty;

        foreach (var y in YCellsFor(box))
        {
            _generator.GenerateBiomes(new BiomeArea(scale, left, top, sizeX, sizeZ, y), buffer);
            for (var index = 0; index < buffer.Length; index++)
            {
                var biome = buffer[index];
                if (biome < Constants.NoBiomeTileValue)
                    met = met.With(biome);
            }
        }

        return met;
    }

    private static int ScaleFor(Dimension dimension) => dimension switch
    {
        Dimension.Nether => 4,
        _ => 1,
    };

    private IEnumerable<int> YCellsFor(BlockBox box)
    {
        if (_dimension == Dimension.Nether)
        {
            yield return box.MinY >> 2;
            yield break;
        }

        var changesWithHeight = (_dimension == Dimension.Overworld && _version >= McVersion.V1_18_2)
            || (_dimension == Dimension.End && _version >= McVersion.V1_15_2);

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