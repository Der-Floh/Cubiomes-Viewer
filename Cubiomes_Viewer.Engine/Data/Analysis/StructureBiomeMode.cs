namespace Cubiomes_Viewer.Engine.Data.Analysis;

/// <summary>Which part of a structure has to lie in the biomes of a <see cref="StructureBiomeFilter"/>.</summary>
public enum StructureBiomeMode
{
    /// <summary>Its middle, the spot whose biome decides whether the game places it.</summary>
    Center,

    /// <summary>Any of the pieces the generator knows.</summary>
    AnyPiece,

    /// <summary>Every piece the generator knows.</summary>
    EntireStructure,
}
