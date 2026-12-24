using Cubiomes_Viewer.Engine.Data.Analysis;
using Cubiomes_Viewer.Engine.Data.Biomes;
using Cubiomes_Viewer.Engine.Data.Structures;
using Cubiomes_Viewer.Engine.Service.WorldGenServ;

namespace Cubiomes_Viewer.Engine.Service.StructureServ;

/// <summary>Tells the biomes a structure lies in.</summary>
public interface IStructureBiomeService
{
    /// <summary>
    /// The biomes of the part of a structure that <paramref name="mode"/> looks at, read every 4 blocks as the game does when it
    /// places structures: at the height the generator places the structure at, or at the surface when it follows the terrain. A
    /// structure of unknown size counts with its middle alone. The generator must be seeded for the dimension of the structure.
    /// </summary>
    BiomeSet Find(IWorldGenerator generator, StructureDetails details, StructureBiomeMode mode);
}
