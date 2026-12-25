static int cv_is_valid_structure(int32_t stype)
{
    return stype >= 0 && stype < FEATURE_NUM;
}

/* Feature only marks generation attempts before 1.13, End_Island has no viability check in cubiomes, and strongholds
   are placed in rings rather than regions (cv_strongholds). */
static int cv_is_locatable_structure(int32_t stype)
{
    return cv_is_valid_structure(stype) && stype != Feature && stype != End_Island && stype != Stronghold;
}

/* A nether fossil settles on the first floor below a height picked by chance and is left out when there is none above
   the lava sea. Writes the Y of that floor where y is given. */
static int32_t cv_find_nether_fossil_floor(cv_world *world, int32_t x, int32_t z, int32_t *y)
{
    const Generator *generator = &world->generator;
    StructureVariant variant;
    if (!getVariant(&variant, Nether_Fossil, generator->mc, generator->seed, x, z, -1))
        return 0;

    TerrainNoise *terrain = cv_terrain(world);
    if (!terrain)
        return CV_ERR_MEMORY;
    if (!isViableNetherFossilTerrain(x >> 4, z >> 4, &variant, &terrain->base3dNoise, generator->mc))
        return 0;
    if (y)
        *y = variant.y;
    return 1;
}

/* 1 when a structure generates at a position its type attempts, 0 when it does not, or a negative status. */
static int cv_can_generate_at(cv_world *world, int32_t stype, Pos pos)
{
    Generator *generator = &world->generator;
    if (!isViableStructurePos(stype, generator, pos.x, pos.z, 0))
        return 0;
    if (stype == End_City)
        return isViableEndCityTerrain(generator, cv_surface(world), pos.x, pos.z) != 0;
    if (stype == Nether_Fossil)
        return cv_find_nether_fossil_floor(world, pos.x, pos.z, NULL);
    return !cv_estimates_terrain() || isViableStructureTerrain(stype, generator, pos.x, pos.z) != 0;
}

/* CV_OK when the world can answer questions about the structure type; 'config' is then filled. */
static int cv_check_structure_world(const cv_world *world, int32_t stype, StructureConfig *config, int *exists)
{
    if (!world || !cv_is_valid_structure(stype))
        return CV_ERR_ARGUMENT;
    if (!world->is_seeded)
        return CV_ERR_STATE;
    if (!cv_is_locatable_structure(stype))
        return CV_ERR_UNSUPPORTED;

    *exists = getStructureConfig(stype, world->generator.mc, config);
    if (*exists && config->dim != world->generator.dim)
        return CV_ERR_STATE;
    return CV_OK;
}

/* The types isViableFeatureBiome knows; it ends the process for any other. */
static int cv_has_biome_rule(int32_t stype)
{
    switch (stype)
    {
    case Desert_Pyramid:
    case Jungle_Pyramid:
    case Swamp_Hut:
    case Igloo:
    case Village:
    case Ocean_Ruin:
    case Shipwreck:
    case Monument:
    case Mansion:
    case Outpost:
    case Ruined_Portal:
    case Ruined_Portal_N:
    case Ancient_City:
    case Treasure:
    case Mineshaft:
    case Desert_Well:
    case Fortress:
    case Bastion:
    case End_City:
    case End_Gateway:
    case Trail_Ruins:
    case Trial_Chambers:
    case Nether_Fossil:
    case Abandoned_Camp:
        return 1;
    default:
        return 0;
    }
}

const char *cv_structure_name(int32_t stype)
{
    return cv_is_valid_structure(stype) ? struct2str(stype) : NULL;
}

int32_t cv_structure_biome_viable(int32_t stype, int32_t mc, int32_t biome)
{
    if (!cv_is_valid_structure(stype) || !cv_is_valid_mc(mc) || biome < 0 || biome >= CV_BIOME_NONE)
        return CV_ERR_ARGUMENT;
    if (!cv_has_biome_rule(stype))
        return CV_ERR_UNSUPPORTED;
    return isViableFeatureBiome(mc, stype, biome) != 0;
}

int32_t cv_structure_config(int32_t stype, int32_t mc, int32_t *dimension, int32_t *region_blocks)
{
    if (!cv_is_valid_structure(stype) || !cv_is_valid_mc(mc) || !dimension || !region_blocks)
        return CV_ERR_ARGUMENT;

    StructureConfig config;
    int exists = getStructureConfig(stype, mc, &config);
    *dimension = config.dim;
    *region_blocks = config.regionSize * 16;
    return exists ? 1 : 0;
}

static int32_t cv_find_structure_pos(int32_t stype, int32_t mc, uint64_t seed, int32_t reg_x, int32_t reg_z, int32_t *x, int32_t *z)
{
    if (!cv_is_valid_structure(stype) || !cv_is_valid_mc(mc) || !x || !z)
        return CV_ERR_ARGUMENT;

    Pos pos = {0, 0};
    int found = getStructurePos(stype, mc, seed, reg_x, reg_z, &pos);
    *x = pos.x;
    *z = pos.z;
    return found ? 1 : 0;
}

int32_t cv_structure_pos(const cv_rules *rules, int32_t stype, int32_t mc, uint64_t seed, int32_t reg_x, int32_t reg_z, int32_t *x, int32_t *z)
{
    if (!cv_are_valid_rules(rules))
        return CV_ERR_ARGUMENT;

    const cv_rules *previous = cv_enter_rules(rules);
    int32_t result = cv_find_structure_pos(stype, mc, seed, reg_x, reg_z, x, z);
    cv_enter_rules(previous);
    return result;
}

static int32_t cv_check_structure_viable(cv_world *world, int32_t stype, int32_t x, int32_t z)
{
    StructureConfig config;
    int exists = 0;
    int status = cv_check_structure_world(world, stype, &config, &exists);
    if (status != CV_OK)
        return status;
    if (!exists)
        return 0;

    Pos pos = {x, z};
    return cv_can_generate_at(world, stype, pos);
}

int32_t cv_structure_viable(cv_world *world, int32_t stype, int32_t x, int32_t z)
{
    const cv_rules *previous = cv_enter_rules(world ? &world->rules : NULL);
    int32_t result = cv_check_structure_viable(world, stype, x, z);
    cv_enter_rules(previous);
    return result;
}

/* Collects the generation attempts of a structure type in [x0, x1) x [z0, z1), region by region.
   With a world only the attempts at which a structure can generate are kept. */
static int32_t cv_collect_structures(cv_world *world, int32_t stype, int32_t mc, uint64_t seed, const StructureConfig *config,
    int32_t x0, int32_t z0, int32_t x1, int32_t z1, int32_t *positions, int32_t capacity)
{
    if (x1 <= x0 || z1 <= z0 || !positions || capacity < 0)
        return CV_ERR_ARGUMENT;

    int region_blocks = config->regionSize * 16;
    int rx0 = floordiv(x0, region_blocks), rx1 = floordiv(x1 - 1, region_blocks);
    int rz0 = floordiv(z0, region_blocks), rz1 = floordiv(z1 - 1, region_blocks);
    if ((int64_t)(rx1 - rx0 + 1) * (rz1 - rz0 + 1) > CV_MAX_STRUCTURE_ATTEMPTS)
        return CV_ERR_ARGUMENT;

    int32_t count = 0;
    for (int rz = rz0; rz <= rz1; rz++)
    {
        for (int rx = rx0; rx <= rx1; rx++)
        {
            Pos pos = {0, 0};
            if (!getStructurePos(stype, mc, seed, rx, rz, &pos))
                continue;
            if (pos.x < x0 || pos.x >= x1 || pos.z < z0 || pos.z >= z1)
                continue;
            int viable = world ? cv_can_generate_at(world, stype, pos) : 1;
            if (viable < 0)
                return viable;
            if (!viable)
                continue;
            if (count >= capacity)
                return CV_ERR_CAPACITY;

            positions[2 * count] = pos.x;
            positions[2 * count + 1] = pos.z;
            count++;
        }
    }
    return count;
}

static int32_t cv_find_structures_in_area(cv_world *world, int32_t stype, int32_t x0, int32_t z0, int32_t x1, int32_t z1, int32_t *positions, int32_t capacity)
{
    StructureConfig config;
    int exists = 0;
    int status = cv_check_structure_world(world, stype, &config, &exists);
    if (status != CV_OK)
        return status;
    if (!exists)
        return x1 <= x0 || z1 <= z0 || !positions || capacity < 0 ? CV_ERR_ARGUMENT : 0;

    const Generator *generator = &world->generator;
    return cv_collect_structures(world, stype, generator->mc, generator->seed, &config, x0, z0, x1, z1, positions, capacity);
}

int32_t cv_structures_in_area(cv_world *world, int32_t stype, int32_t x0, int32_t z0, int32_t x1, int32_t z1, int32_t *positions, int32_t capacity)
{
    const cv_rules *previous = cv_enter_rules(world ? &world->rules : NULL);
    int32_t result = cv_find_structures_in_area(world, stype, x0, z0, x1, z1, positions, capacity);
    cv_enter_rules(previous);
    return result;
}

static int32_t cv_find_attempts_in_area(int32_t stype, int32_t mc, uint64_t seed, int32_t x0, int32_t z0, int32_t x1, int32_t z1, int32_t *positions, int32_t capacity)
{
    if (!cv_is_valid_structure(stype) || !cv_is_valid_mc(mc))
        return CV_ERR_ARGUMENT;
    if (!cv_is_locatable_structure(stype))
        return CV_ERR_UNSUPPORTED;

    StructureConfig config;
    if (!getStructureConfig(stype, mc, &config))
        return x1 <= x0 || z1 <= z0 || !positions || capacity < 0 ? CV_ERR_ARGUMENT : 0;
    return cv_collect_structures(NULL, stype, mc, seed, &config, x0, z0, x1, z1, positions, capacity);
}

int32_t cv_structure_attempts_in_area(const cv_rules *rules, int32_t stype, int32_t mc, uint64_t seed, int32_t x0, int32_t z0, int32_t x1, int32_t z1, int32_t *positions, int32_t capacity)
{
    if (!cv_are_valid_rules(rules))
        return CV_ERR_ARGUMENT;

    const cv_rules *previous = cv_enter_rules(rules);
    int32_t result = cv_find_attempts_in_area(stype, mc, seed, x0, z0, x1, z1, positions, capacity);
    cv_enter_rules(previous);
    return result;
}

/* The managed side names these piece kinds; a changed order in cubiomes must not go unnoticed. */
typedef char cv_assert_end_ship[(END_SHIP == 12) ? 1 : -1];
typedef char cv_assert_spawner[(BRIDGE_SPAWNER == 5) ? 1 : -1];
typedef char cv_assert_nether_wart[(CORRIDOR_NETHER_WART == 13) ? 1 : -1];
typedef char cv_assert_library[(SH_LIBRARY == 9) ? 1 : -1];
typedef char cv_assert_portal_room[(SH_PORTAL_ROOM == 10) ? 1 : -1];

/* Like cv_check_structure_world, for the details of one structure: strongholds have details too, in the Overworld. */
static int cv_check_details_world(const cv_world *world, int32_t stype, int *exists)
{
    if (stype != Stronghold)
    {
        StructureConfig config;
        return cv_check_structure_world(world, stype, &config, exists);
    }
    if (!world)
        return CV_ERR_ARGUMENT;
    if (!world->is_seeded || world->generator.dim != DIM_OVERWORLD)
        return CV_ERR_STATE;

    *exists = 1;
    return CV_OK;
}

/* The biome that decides the variant: villages report it through their viability check, ruined portals use the chunk centre. */
static int cv_variant_biome(cv_world *world, int32_t stype, Pos pos)
{
    Generator *generator = &world->generator;
    if (stype == Village)
    {
        int biome = isViableStructurePos(Village, generator, pos.x, pos.z, 0);
        return biome > 0 ? biome : -1;
    }
    if (stype == Ruined_Portal || stype == Ruined_Portal_N)
    {
        int y = generator->dim == DIM_OVERWORLD ? 64 >> 2 : 0;
        return getBiomeAt(generator, 4, (pos.x >> 2) + 2, y, (pos.z >> 2) + 2);
    }
    return -1;
}

/* What getVariant writes for a height it does not know. */
#define CV_UNKNOWN_Y 320

static int cv_count_bits(uint32_t bits)
{
    int count = 0;
    for (; bits; bits &= bits - 1)
        count++;
    return count;
}

/* From 1.21.6 a nether fossil holds a dried ghast by chance, once the game has found a floor for it. */
static int32_t cv_has_dried_ghast(cv_world *world, int32_t x, int32_t z, const StructureVariant *found)
{
    const Generator *generator = &world->generator;
    if (generator->mc < MC_1_21_6)
        return 0;

    TerrainNoise *terrain = cv_terrain(world);
    if (!terrain)
        return CV_ERR_MEMORY;

    StructureVariant settled = *found;
    if (!isViableNetherFossilTerrain(x >> 4, z >> 4, &settled, &terrain->base3dNoise, generator->mc))
        return 0;
    return netherFossilHasGhast(x >> 4, z >> 4, generator->seed, &settled) != 0;
}

/* A stronghold's variant is how many of the twelve frames of its end portal already hold an eye of ender, from 1.13 on. */
static int32_t cv_find_stronghold_variant(cv_world *world, int32_t x, int32_t z, cv_variant *variant)
{
    const Generator *generator = &world->generator;
    StructureSaltConfig salts;
    if (generator->mc < MC_1_8 || !getStructureSaltConfig(Stronghold, generator->mc, -1, &salts))
        return 0;

    Piece *pieces = (Piece *)calloc(CV_MAX_PIECES, sizeof(Piece));
    if (!pieces)
        return CV_ERR_MEMORY;

    int count = getStrongholdLoot(pieces, CV_MAX_PIECES, salts, generator->mc, generator->seed, x >> 4, z >> 4);
    int found = 0;
    for (int i = 0; i < count && !found; i++)
    {
        if (pieces[i].type != SH_PORTAL_ROOM)
            continue;
        variant->portal_eyes = cv_count_bits((uint32_t)pieces[i].additionalData);
        found = 1;
    }
    free(pieces);

    variant->start = -1;
    variant->biome = -1;
    variant->y = CV_UNKNOWN_Y;
    return found;
}

static int32_t cv_find_structure_variant(cv_world *world, int32_t stype, int32_t x, int32_t z, cv_variant *variant)
{
    int exists = 0;
    int status = cv_check_details_world(world, stype, &exists);
    if (status != CV_OK)
        return status;
    if (!variant)
        return CV_ERR_ARGUMENT;

    memset(variant, 0, sizeof(*variant));
    if (!exists)
        return 0;
    if (stype == Stronghold)
        return cv_find_stronghold_variant(world, x, z, variant);
    /* getVariant only hands the biome back for an ocean ruin. */
    if (stype == Ocean_Ruin)
        return 0;

    Pos pos = {x, z};
    StructureVariant found;
    const Generator *generator = &world->generator;
    if (!getVariant(&found, stype, generator->mc, generator->seed, x, z, cv_variant_biome(world, stype, pos)))
        return 0;

    variant->abandoned = found.abandoned;
    variant->giant = found.giant;
    variant->underground = found.underground;
    variant->airpocket = found.airpocket;
    variant->basement = found.basement;
    variant->cracked = found.cracked;
    variant->size = found.size;
    variant->start = found.start == (uint8_t)-1 ? -1 : found.start;
    variant->biome = found.biome;
    variant->rotation = found.rotation;
    variant->mirror = found.mirror;
    variant->x = found.x;
    variant->y = found.y;
    variant->z = found.z;
    variant->sx = found.sx;
    variant->sy = found.sy;
    variant->sz = found.sz;
    if (stype == Nether_Fossil)
    {
        int32_t ghast = cv_has_dried_ghast(world, x, z, &found);
        if (ghast < 0)
            return ghast;
        variant->dried_ghast = ghast;
    }
    return 1;
}

int32_t cv_structure_variant(cv_world *world, int32_t stype, int32_t x, int32_t z, cv_variant *variant)
{
    const cv_rules *previous = cv_enter_rules(world ? &world->rules : NULL);
    int32_t result = cv_find_structure_variant(world, stype, x, z, variant);
    cv_enter_rules(previous);
    return result;
}

/* The pieces cubiomes builds the way the game does. Strongholds and mineshafts keep the height they start at, as the game
   moves them up or down by chance afterwards. */
static int cv_generate_pieces(const Generator *generator, int32_t stype, int32_t x, int32_t z, Piece *found)
{
    switch (stype)
    {
    case End_City:
        return getEndCityPieces(found, generator->seed, x >> 4, z >> 4);
    case Fortress:
        return getFortressPieces(found, CV_MAX_PIECES, generator->mc, generator->seed, x >> 4, z >> 4);
    case Stronghold:
        return generator->mc >= MC_1_8 ? getStrongholdPieces(found, CV_MAX_PIECES, generator->mc, generator->seed, x >> 4, z >> 4) : 0;
    case Mineshaft:
        return getMineshaftPieces(found, CV_MAX_PIECES, generator->mc, generator->seed, x >> 4, z >> 4);
    default:
        return 0;
    }
}

int32_t cv_structure_pieces(cv_world *world, int32_t stype, int32_t x, int32_t z, cv_piece *pieces, int32_t capacity)
{
    int exists = 0;
    int status = cv_check_details_world(world, stype, &exists);
    if (status != CV_OK)
        return status;
    if (!pieces || capacity < 0)
        return CV_ERR_ARGUMENT;
    if (!exists)
        return 0;

    Piece *found = (Piece *)calloc(CV_MAX_PIECES, sizeof(Piece));
    if (!found)
        return CV_ERR_MEMORY;

    int count = cv_generate_pieces(&world->generator, stype, x, z, found);
    if (count > capacity)
    {
        free(found);
        return CV_ERR_CAPACITY;
    }

    for (int i = 0; i < count; i++)
    {
        pieces[i].type = found[i].type;
        pieces[i].rotation = found[i].rot;
        pieces[i].depth = found[i].depth;
        pieces[i].x0 = found[i].bb0.x;
        pieces[i].y0 = found[i].bb0.y;
        pieces[i].z0 = found[i].bb0.z;
        pieces[i].x1 = found[i].bb1.x;
        pieces[i].y1 = found[i].bb1.y;
        pieces[i].z1 = found[i].bb1.z;
    }
    free(found);
    return count;
}

/* ---- the height a structure is built at ---- */

#define CV_SEA_LEVEL 63
#define CV_MANSION_MIN_GROUND 60
#define CV_MANSION_CORNER 7
#define CV_MANSION_REACH 5

/* The lowest air block above the ground or the sea, which is where the game's world-surface height map lies. */
static int32_t cv_find_world_surface(cv_world *world, int32_t x, int32_t z, int32_t *y)
{
    int16_t ground;
    int32_t status = cv_fill_surface(world, x, z, 1, 1, &ground);
    if (status < 0)
        return status;

    *y = ground < CV_SEA_LEVEL ? CV_SEA_LEVEL : ground;
    return 1;
}

/* A mansion is built on the lowest of four corners of a square that its rotation turns, and is left out below Y 60. */
static int32_t cv_find_mansion_floor(cv_world *world, int32_t x, int32_t z, int32_t *y)
{
    const Generator *generator = &world->generator;
    if (cv_terrain_supported(generator->mc, generator->dim) != 1)
        return 0;

    uint64_t rng = chunkGenerateRnd(generator->seed, x >> 4, z >> 4);
    int rotation = nextInt(&rng, 4);
    int reach_x = rotation == 1 || rotation == 2 ? -CV_MANSION_REACH : CV_MANSION_REACH;
    int reach_z = rotation == 2 || rotation == 3 ? -CV_MANSION_REACH : CV_MANSION_REACH;
    int corner_x = (x & ~15) + CV_MANSION_CORNER;
    int corner_z = (z & ~15) + CV_MANSION_CORNER;
    const int corners[4][2] = {{0, 0}, {0, reach_z}, {reach_x, 0}, {reach_x, reach_z}};

    int32_t lowest = INT32_MAX;
    for (int i = 0; i < 4; i++)
    {
        int32_t surface;
        int32_t status = cv_find_world_surface(world, corner_x + corners[i][0], corner_z + corners[i][1], &surface);
        if (status < 0)
            return status;
        if (surface < lowest)
            lowest = surface;
    }

    if (lowest - 1 < CV_MANSION_MIN_GROUND)
        return 0;
    *y = lowest;
    return 1;
}

static int32_t cv_find_end_city_floor(cv_world *world, int32_t x, int32_t z, int32_t *y)
{
    int height = isViableEndCityTerrain(&world->generator, cv_surface(world), x, z);
    if (height <= 0)
        return 0;

    *y = height;
    return 1;
}

static int32_t cv_find_structure_floor(cv_world *world, int32_t stype, int32_t x, int32_t z, int32_t *y)
{
    StructureConfig config;
    int exists = 0;
    int status = cv_check_structure_world(world, stype, &config, &exists);
    if (status != CV_OK)
        return status;
    if (!y)
        return CV_ERR_ARGUMENT;
    if (!exists)
        return 0;

    switch (stype)
    {
    case End_City:
        return cv_find_end_city_floor(world, x, z, y);
    case Nether_Fossil:
        return cv_find_nether_fossil_floor(world, x, z, y);
    case Mansion:
        return cv_find_mansion_floor(world, x, z, y);
    default:
        return 0;
    }
}

int32_t cv_structure_floor(cv_world *world, int32_t stype, int32_t x, int32_t z, int32_t *y)
{
    const cv_rules *previous = cv_enter_rules(world ? &world->rules : NULL);
    int32_t result = cv_find_structure_floor(world, stype, x, z, y);
    cv_enter_rules(previous);
    return result;
}
