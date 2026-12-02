using System;
using GlobalEnums;

namespace HollowKnightRPG
{
    internal struct ZoneLevelRange
    {
        internal ZoneLevelRange(int minimum, int maximum)
        {
            Minimum = minimum;
            Maximum = maximum;
        }

        internal int Minimum { get; }
        internal int Maximum { get; }
    }

    internal static class ZoneLevels
    {
        private static readonly ZoneLevelRange Dirtmouth = new ZoneLevelRange(1, 5);
        private static readonly ZoneLevelRange Greenpath = new ZoneLevelRange(6, 10);
        private static readonly ZoneLevelRange FungalWastes = new ZoneLevelRange(11, 16);
        private static readonly ZoneLevelRange CityEast = new ZoneLevelRange(17, 24);
        private static readonly ZoneLevelRange Midgame = new ZoneLevelRange(17, 24);
        private static readonly ZoneLevelRange LateGame = new ZoneLevelRange(25, 32);
        private static readonly ZoneLevelRange Endgame = new ZoneLevelRange(33, 40);
        private static readonly ZoneLevelRange Mastery = new ZoneLevelRange(41, 50);

        internal static ZoneLevelRange GetRange(
            MapZone zone,
            string sceneName,
            bool crossroadsInfected)
        {
            string scene = sceneName ?? string.Empty;
            if (Contains(scene, "Grimm") || IsGodhomeScene(scene) ||
                zone == MapZone.COLOSSEUM || zone == MapZone.GODS_GLORY ||
                zone == MapZone.GODSEEKER_WASTE)
            {
                return Mastery;
            }

            if (zone == MapZone.CROSSROADS && crossroadsInfected)
            {
                return Endgame;
            }

            if (zone == MapZone.CITY)
            {
                if (Contains(scene, "Ruins2"))
                {
                    return CityEast;
                }

                if (Contains(scene, "Ruins1"))
                {
                    return FungalWastes;
                }

                return new ZoneLevelRange(FungalWastes.Minimum, CityEast.Maximum);
            }

            switch (zone)
            {
                case MapZone.KINGS_PASS:
                case MapZone.TOWN:
                case MapZone.CROSSROADS:
                case MapZone.TEST_AREA:
                    return Dirtmouth;

                case MapZone.GREEN_PATH:
                case MapZone.FOG_CANYON:
                case MapZone.ACID_LAKE:
                case MapZone.MONOMON_ARCHIVE:
                case MapZone.NOEYES_TEMPLE:
                    return Greenpath;

                case MapZone.WASTES:
                case MapZone.MINES:
                case MapZone.QUEENS_STATION:
                case MapZone.MAGE_TOWER:
                case MapZone.MANTIS_VILLAGE:
                case MapZone.SHAMAN_TEMPLE:
                case MapZone.OVERGROWN_MOUND:
                case MapZone.CRYSTAL_MOUND:
                case MapZone.PEAK:
                    return FungalWastes;

                case MapZone.WATERWAYS:
                case MapZone.RESTING_GROUNDS:
                case MapZone.ROYAL_QUARTER:
                case MapZone.KINGS_STATION:
                case MapZone.TRAM_UPPER:
                case MapZone.ISMAS_GROVE:
                case MapZone.LOVE_TOWER:
                case MapZone.GLADE:
                case MapZone.BLUE_LAKE:
                case MapZone.WYRMSKIN:
                    return Midgame;

                case MapZone.CLIFFS:
                case MapZone.DEEPNEST:
                case MapZone.ROYAL_GARDENS:
                case MapZone.BONE_FOREST:
                case MapZone.OUTSKIRTS:
                case MapZone.TRAM_LOWER:
                case MapZone.JONI_GRAVE:
                case MapZone.DISTANT_VILLAGE:
                case MapZone.BEASTS_DEN:
                case MapZone.RUINED_TRAMWAY:
                    return LateGame;

                case MapZone.HIVE:
                case MapZone.ABYSS:
                case MapZone.ABYSS_DEEP:
                case MapZone.PALACE_GROUNDS:
                case MapZone.WHITE_PALACE:
                case MapZone.FINAL_BOSS:
                case MapZone.SOUL_SOCIETY:
                case MapZone.DREAM_WORLD:
                    return Endgame;

                default:
                    return Dirtmouth;
            }
        }

        internal static int GetEnemyLevel(
            ProgressionData data,
            MapZone zone,
            string sceneName,
            bool crossroadsInfected)
        {
            ZoneLevelRange range = GetRange(zone, sceneName, crossroadsInfected);
            int playerLevel = data != null ? data.Level : range.Minimum;
            return Math.Max(range.Minimum, Math.Min(range.Maximum, playerLevel));
        }

        private static bool IsGodhomeScene(string scene)
        {
            return Contains(scene, "GG_") || Contains(scene, "Godhome") ||
                Contains(scene, "Pantheon");
        }

        private static bool Contains(string value, string search)
        {
            return value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
