using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Vintagestory.Server;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;

// all kinds of ide errors here from harmony nonsense
// ReSharper disable RedundantAssignment
// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local
// ReSharper disable InconsistentNaming
// ReSharper disable UnusedMember.Global

namespace Biomes;

[HarmonyPatch]
internal static class HarmonyPatches
{
    private static Harmony harmony = null!;
    private static BiomesModSystem _mod = null!;

    internal static void Init(BiomesModSystem mod)
    {
        _mod = mod;
        harmony = new Harmony(_mod.Mod.Info.ModID);
        harmony.PatchAll();
    }

    internal static void Shutdown()
    {
        harmony.UnpatchAll(_mod.Mod.Info.ModID);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlockFruitTreeBranch), "TryPlaceBlockForWorldGen")]
    private static bool TryPlaceBlockForWorldGenPrefix(
        ref BlockFruitTreeBranch __instance,
        out FruitTreeWorldGenConds[] __state,
        ref bool __result,
        IBlockAccessor blockAccessor,
        BlockPos pos
    )
    {
        var code = __instance.Code!;
        // the fruit tree class does weird stuff with internal variants so there isn't a clean spot to just hook
        // and short out true or false early.
        // instead we're going to hook into the variants used for world gen and replace it for the length of the
        // function, then restore it in the postfix
        __state = __instance.WorldGenConds;

        var biomeData = _mod.Cache.ChunkData.GetBiomeData(pos);
        if (biomeData.IsNullData()) return true;

        var cached = _mod.Cache.Vegetation.GetFruitTrees(biomeData, code, ref __state);
        // the rand interface uses a non-inclusive max, and this length gets fed into that. Causes weird errors
        // if you don't check for that since the rand algorithms freak out getting 0 in divisor positions.
        // Since 0 length means no valid spawns just set the result to false and return false to not run the original
        // function at all.
        if (cached.Length == 0)
        {
            __result = false;
            return false;
        }

        __instance.WorldGenConds = cached;
        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BlockFruitTreeBranch), "TryPlaceBlockForWorldGen")]
    private static void TryPlaceBlockForWorldGenPostfix(
        ref BlockFruitTreeBranch __instance,
        FruitTreeWorldGenConds[] __state
    )
    {
        __instance.WorldGenConds = __state;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(ForestFloorSystem), "GenPatches")]
    private static bool GenPatchesTreePrefix(
        ref ForestFloorSystem __instance,
        out (List<BlockPatch>, List<BlockPatch>) __state,
        IBlockAccessor blockAccessor,
        BlockPos pos
    )
    {
        var underTreeField = Traverse.Create(__instance).Field("underTreePatches");
        var underTreeValue = underTreeField.GetValue() as List<BlockPatch>;

        var onTreeField = Traverse.Create(__instance).Field("onTreePatches");
        var onTreeValue = onTreeField.GetValue() as List<BlockPatch>;

        __state = (underTreeValue!, onTreeValue!);

        var biomeData = _mod.Cache.ChunkData.GetBiomeData(pos);
        if (biomeData.IsNullData()) return true;

        var cachedUnderTree = _mod.Cache.Vegetation.GetUnderTreePatches(biomeData, ref underTreeValue!);
        underTreeField.SetValue(cachedUnderTree);

        var cachedOnTree = _mod.Cache.Vegetation.GetTreePatches(biomeData, ref onTreeValue!);
        onTreeField.SetValue(cachedOnTree);

        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ForestFloorSystem), "GenPatches")]
    private static void GenPatchesTreePostfix(
        ref ForestFloorSystem __instance,
        (List<BlockPatch>, List<BlockPatch>) __state
    )
    {
        Traverse.Create(__instance).Field("underTreePatches").SetValue(__state.Item1);
        Traverse.Create(__instance).Field("onTreePatches").SetValue(__state.Item2);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GenVegetationAndPatches), "genPatches")]
    private static bool genPatchesPrefix(
        ref GenVegetationAndPatches __instance,
        out BlockPatch[] __state,
        int chunkX,
        int chunkZ,
        bool postPass
    )
    {
        var bpc = Traverse.Create(__instance).Field("bpc").GetValue() as BlockPatchConfig;
        __state = bpc!.PatchesNonTree;

        var biomeData = _mod.Cache.ChunkData.GetBiomeData(chunkX, chunkZ);
        if (biomeData.IsNullData()) return true;

        bpc.PatchesNonTree = _mod.Cache.Vegetation.GetGroundPatches(biomeData, ref bpc.PatchesNonTree);
        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GenVegetationAndPatches), "genPatches")]
    private static void genPatchesPostfix(
        ref GenVegetationAndPatches __instance,
        BlockPatch[] __state,
        int chunkX,
        int chunkZ,
        bool postPass
    )
    {
        var bpc = Traverse.Create(__instance).Field("bpc").GetValue() as BlockPatchConfig;
        bpc!.PatchesNonTree = __state;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GenVegetationAndPatches), "genShrubs")]
    private static bool genShrubsPrefix(
        ref GenVegetationAndPatches __instance,
        out TreeVariant[] __state,
        int chunkX,
        int chunkZ
    )
    {
        var treeSupplier = Traverse.Create(__instance).Field("treeSupplier").GetValue() as WgenTreeSupplier;
        var treeGenProps = Traverse.Create(treeSupplier).Field("treeGenProps").GetValue() as TreeGenProperties;
        __state = treeGenProps!.ShrubGens;

        var biomeData = _mod.Cache.ChunkData.GetBiomeData(chunkX, chunkZ);
        if (biomeData.IsNullData()) return true;

        treeGenProps.ShrubGens = _mod.Cache.Vegetation.GetShrubs(biomeData, ref treeGenProps.ShrubGens);
        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GenVegetationAndPatches), "genShrubs")]
    private static void genShrubsPostfix(
        ref GenVegetationAndPatches __instance,
        TreeVariant[] __state,
        int chunkX,
        int chunkZ
    )
    {
        var treeSupplier = Traverse.Create(__instance).Field("treeSupplier").GetValue() as WgenTreeSupplier;
        var treeGenProps = Traverse.Create(treeSupplier).Field("treeGenProps").GetValue() as TreeGenProperties;
        treeGenProps!.ShrubGens = __state;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GenVegetationAndPatches), "genTrees")]
    private static bool genTreesPrefix(
        ref GenVegetationAndPatches __instance,
        out TreeVariant[] __state,
        int chunkX,
        int chunkZ
    )
    {
        var treeSupplier = Traverse.Create(__instance).Field("treeSupplier").GetValue() as WgenTreeSupplier;
        var treeGenProps = Traverse.Create(treeSupplier).Field("treeGenProps").GetValue() as TreeGenProperties;
        __state = treeGenProps!.TreeGens;

        var biomeData = _mod.Cache.ChunkData.GetBiomeData(chunkX, chunkZ);
        if (biomeData.IsNullData()) return true;

        treeGenProps.TreeGens = _mod.Cache.Vegetation.GetTrees(biomeData, ref treeGenProps.TreeGens);
        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GenVegetationAndPatches), "genTrees")]
    private static void GenTreesPostfix(
        ref GenVegetationAndPatches __instance,
        TreeVariant[] __state,
        int chunkX,
        int chunkZ
    )
    {
        var treeSupplier = Traverse.Create(__instance).Field("treeSupplier").GetValue() as WgenTreeSupplier;
        var treeGenProps = Traverse.Create(treeSupplier).Field("treeGenProps").GetValue() as TreeGenProperties;
        treeGenProps!.TreeGens = __state;
    }

    // World-gen spawn
    [HarmonyPrefix]
    [HarmonyPatch(typeof(GenCreatures), "CanSpawnAtPosition")]
    private static bool CanSpawnAtPosition(
        ref bool __result,
        IBlockAccessor blockAccessor,
        EntityProperties type,
        BlockPos pos,
        BaseSpawnConditions sc
    )
    {
        __result = _mod.Cache.Entities.IsSpawnValid(type, pos);
        return __result;
    }

    // Run-time spawn
    [HarmonyPrefix]
    [HarmonyPatch(typeof(ServerSystemEntitySpawner), "CanSpawnAt_offthread")]
    private static bool CanSpawnAt(
        ref Vec3d? __result,
        EntityProperties type,
        BlockPos spawnPosition,
        RuntimeSpawnConditions sc,
        IWorldChunk[] chunkCol
    )
    {
        return chunkCol.Length != 0 && _mod.Cache.Entities.IsSpawnValid(type, spawnPosition);
    }
}
