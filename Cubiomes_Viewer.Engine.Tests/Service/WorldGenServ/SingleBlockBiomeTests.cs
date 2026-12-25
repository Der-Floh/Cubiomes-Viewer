using System.Buffers.Binary;
using System.Security.Cryptography;

using Cubiomes_Viewer.Engine.Data.Worlds;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;

namespace Cubiomes_Viewer.Engine.Tests.Service.WorldGenServ;

/// <summary>Checks the biomes of single blocks against the way the game's <c>BiomeManager</c> picks them from the cells of four blocks around a block.</summary>
public sealed class SingleBlockBiomeTests
{
    private const long Seed = 262;
    private const int Side = 128;
    private const int Height = 62;
    private const int CellScale = 4;
    private const int CellCenter = 2;
    private const int CellsAcross = Side / CellScale + 2;
    private const int Corners = 8;

    private static readonly BlockPos[] _areas = [new(-1200, 500), new(1500, -700), new(-2200, 3100), new(4100, 900)];

    [Theory]
    [InlineData(McVersion.V1_15_2, Dimension.Overworld)]
    [InlineData(McVersion.V1_16_5, Dimension.Overworld)]
    [InlineData(McVersion.V1_17_1, Dimension.Overworld)]
    [InlineData(McVersion.V1_18_2, Dimension.Overworld)]
    [InlineData(McVersion.V26_4, Dimension.Overworld)]
    [InlineData(McVersion.V1_16_5, Dimension.Nether)]
    [InlineData(McVersion.V26_4, Dimension.Nether)]
    [InlineData(McVersion.V1_15_2, Dimension.End)]
    [InlineData(McVersion.V1_21_3, Dimension.End)]
    [InlineData(McVersion.V26_4, Dimension.End)]
    public void GenerateBiomes_SingleBlocks_AreTheBiomesTheGamePicks(McVersion version, Dimension dimension)
    {
        using var generator = new CubiomesWorldGenerator(version, GeneratorFlags.None);
        generator.Apply(dimension, Seed);

        var blocks = _areas.Select(corner => Generate(generator, new BiomeArea(1, corner.X, corner.Z, Side, Side, Height))).ToArray();

        Assert.True(blocks.SelectMany(area => area).Distinct().Count() > 1, "The areas show a single biome.");
        Assert.Equal(_areas.Select(corner => PickLikeTheGame(generator, corner, GetPickHeight(version, dimension))), blocks);
    }

    /// <summary>Until 1.17 the Overworld had one biome per column, which the game picked at Y 0.</summary>
    private static int GetPickHeight(McVersion version, Dimension dimension)
        => dimension == Dimension.Overworld && version < McVersion.V1_18_2 ? 0 : Height;

    private static byte[] PickLikeTheGame(CubiomesWorldGenerator generator, BlockPos corner, int y)
    {
        var (firstX, firstY, firstZ) = ((corner.X - CellCenter) >> 2, (y - CellCenter) >> 2, (corner.Z - CellCenter) >> 2);
        byte[][] layers = [.. Enumerable.Range(firstY, 2).Select(cellY => Generate(generator, new BiomeArea(CellScale, firstX, firstZ, CellsAcross, CellsAcross, cellY)))];
        var zoomSeed = GetZoomSeed(Seed);

        var picked = new byte[Side * Side];
        for (var index = 0; index < picked.Length; index++)
        {
            var (cellX, cellY, cellZ) = FindNearestCell(zoomSeed, corner.X + index % Side, y, corner.Z + index / Side);
            picked[index] = layers[cellY - firstY][(cellZ - firstZ) * CellsAcross + cellX - firstX];
        }

        return picked;
    }

    private static (int X, int Y, int Z) FindNearestCell(long zoomSeed, int blockX, int blockY, int blockZ)
    {
        var (x, y, z) = (blockX - CellCenter, blockY - CellCenter, blockZ - CellCenter);
        var nearest = (X: 0, Y: 0, Z: 0);
        var least = double.PositiveInfinity;
        for (var corner = 0; corner < Corners; corner++)
        {
            var (right, up, down) = (corner >> 2, (corner >> 1) & 1, corner & 1);
            var cell = (X: (x >> 2) + right, Y: (y >> 2) + up, Z: (z >> 2) + down);
            var distance = GetFiddledDistance(zoomSeed, cell, (x & 3) / 4.0 - right, (y & 3) / 4.0 - up, (z & 3) / 4.0 - down);
            if (distance < least)
                (nearest, least) = (cell, distance);
        }

        return nearest;
    }

    private static double GetFiddledDistance(long zoomSeed, (int X, int Y, int Z) cell, double x, double y, double z)
    {
        var state = zoomSeed;
        foreach (var step in (ReadOnlySpan<long>)[cell.X, cell.Y, cell.Z, cell.X, cell.Y, cell.Z])
            state = GetNext(state, step);

        var fiddledX = x + GetFiddle(state);
        state = GetNext(state, zoomSeed);
        var fiddledY = y + GetFiddle(state);
        state = GetNext(state, zoomSeed);
        var fiddledZ = z + GetFiddle(state);
        return fiddledZ * fiddledZ + fiddledY * fiddledY + fiddledX * fiddledX;
    }

    private static long GetNext(long state, long step)
        => unchecked(state * (state * 6364136223846793005L + 1442695040888963407L) + step);

    private static double GetFiddle(long state) => (((state >> 24) & 1023) / 1024.0 - 0.5) * 0.9;

    private static long GetZoomSeed(long seed)
    {
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, seed);
        return BinaryPrimitives.ReadInt64LittleEndian(SHA256.HashData(bytes));
    }

    private static byte[] Generate(CubiomesWorldGenerator generator, BiomeArea area)
    {
        var biomes = new byte[area.SampleCount];
        generator.GenerateBiomes(area, biomes);
        return biomes;
    }
}
