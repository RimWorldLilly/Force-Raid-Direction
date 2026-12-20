using Verse;

namespace TSA.ForceRaidDirection
{
    /// <summary>
    /// Detects actual space layers using RimWorld 1.7's PlanetLayerDef flag.
    /// Do not infer a space map from biome/parent Def names or an invalid tile:
    /// ordinary modded maps may use those names or may not belong to a world tile.
    /// </summary>
    public static class SpaceMapGuard
    {
        public static bool IsSpaceLike(Map map)
        {
            if (map == null)
                return false;

            // RimWorld 1.7 exposes the authoritative layer classification here.
            // An invalid tile alone is not proof that the map is in space.
            var tile = map.Tile;
            return tile.Valid && tile.LayerDef.isSpace;
        }
    }
}
