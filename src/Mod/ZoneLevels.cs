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
            if (!IsWorldGgScene(scene) && (Contains(scene, "Grimm") || IsGodhomeScene(scene) ||
                zone == MapZone.COLOSSEUM || zone == MapZone.GODS_GLORY ||
                zone == MapZone.GODSEEKER_WASTE))
            {
                return Mastery;
            }

            zone = GetGeneralZone(zone);
            if (zone == MapZone.CITY)
            {
                return CityEast;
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

        // Nivel de los enemigos: un valor FIJO por zona general (no depende del nivel del jugador ni de la sala).
        // Las subzonas (Lago de Unn, Santuario de Piedra, Montículo Ancestral, Aldea Mantis, Archivos...)
        // usan el nivel del area general a la que pertenecen en el mapa del juego.
        // "data" se mantiene en la firma por compatibilidad. "crossroadsInfected" sube los Cruces a 35.
        internal static int GetEnemyLevel(
            ProgressionData data,
            MapZone zone,
            string sceneName,
            bool crossroadsInfected)
        {
            return GetFixedLevel(zone, sceneName, crossroadsInfected);
        }

        internal static int GetFixedLevel(MapZone zone, string sceneName, bool crossroadsInfected)
        {
            string scene = sceneName ?? string.Empty;
            // 0.1.26: la Acechadora Pálida (GG_Lurker) se alcanza desde el Límite del Reino.
            if (Contains(scene, "GG_Lurker"))
            {
                return 33;
            }

            if (IsGodhomeScene(scene) || zone == MapZone.GODS_GLORY || zone == MapZone.GODSEEKER_WASTE)
            {
                return 50;
            }

            // 0.0.85: cada prueba del Coliseo con su nivel.
            if (Contains(scene, "Colosseum_Bronze"))
            {
                return 30;   // Prueba del Guerrero
            }

            if (Contains(scene, "Colosseum_Silver"))
            {
                return 40;   // Prueba del Conquistador
            }

            if (Contains(scene, "Colosseum_Gold"))
            {
                return 50;   // Prueba del Necio
            }

            // 0.1.2: la sala de Uumuu (protector de la Maestra Monomon) se pelea tras la Capa Sombria del Abismo
            // (nivel 30), asi que va a nivel 35 aunque los Archivos esten dentro del Cañon Nublado (nivel 9).
            if (Contains(scene, "Fungus3_archive_02"))
            {
                return 35;
            }

            // 0.1.27: la Torre del Amor (El Coleccionista) solo se abre con la Llave del Amor de los Jardines de la
            // Reina (nivel 32), asi que va a nivel 35 aunque este dentro de la Ciudad de Lagrimas (17).
            if (Contains(scene, "Ruins2_11"))
            {
                return 35;
            }

            if (Contains(scene, "Grimm"))
            {
                return 46;
            }

            switch (GetGeneralZone(zone))
            {
                case MapZone.TOWN: return 1;              // Bocasucia y Paso del Rey
                // 0.1.1: los Cruces infectados (tras las Alas de Monarca o matar a un Soñador) suben a 35.
                case MapZone.CROSSROADS: return crossroadsInfected ? 35 : 4;   // Cruces Olvidados y el Montículo
                case MapZone.GREEN_PATH: return 7;        // Sendero Verde
                case MapZone.FOG_CANYON: return 9;        // Cañón de la Niebla
                case MapZone.WASTES: return 12;           // Páramos Fúngicos
                case MapZone.PEAK: return 16;             // Cumbre de Cristal
                case MapZone.CITY: return CityLevel;      // Ciudad de las Lágrimas
                case MapZone.RESTING_GROUNDS: return 18;  // Tierras de Reposo
                case MapZone.WATERWAYS: return 20;        // Canales Reales
                case MapZone.CLIFFS: return 25;           // Riscos Aulladores
                case MapZone.DEEPNEST: return 28;         // Nido Profundo
                // 0.0.81: la Cuenca Antigua va antes que los Limites del Reino (alli se consiguen las Alas de Monarca
                // al vencer a la Vasija Rota, y hacen falta para llegar a Hornet Centinela).
                case MapZone.ABYSS: return 30;            // Cuenca Antigua (y el Abismo)
                case MapZone.ROYAL_GARDENS: return 32;    // Jardines de la Reina
                case MapZone.OUTSKIRTS: return 33;        // Límites del Reino
                case MapZone.HIVE: return 35;             // Colmena
                case MapZone.WHITE_PALACE: return 38;     // Palacio Blanco
                case MapZone.DREAM_WORLD: return 38;      // Jefes de sueño
                case MapZone.FINAL_BOSS: return 40;       // Templo del Huevo Negro
                case MapZone.COLOSSEUM: return 30;        // Coliseo de los Necios (vestibulo; cada prueba tiene el suyo)
                default: return 1;
            }
        }

        // Agrupa cada subzona del juego con el area general en la que aparece en el mapa.
        internal static MapZone GetGeneralZone(MapZone zone)
        {
            switch (zone)
            {
                case MapZone.KINGS_PASS:
                case MapZone.TOWN:
                case MapZone.TEST_AREA:
                    return MapZone.TOWN;
                case MapZone.CROSSROADS:
                case MapZone.SHAMAN_TEMPLE:
                case MapZone.TRAM_UPPER:
                    return MapZone.CROSSROADS;
                case MapZone.GREEN_PATH:
                case MapZone.ACID_LAKE:
                case MapZone.NOEYES_TEMPLE:
                    return MapZone.GREEN_PATH;
                case MapZone.FOG_CANYON:
                case MapZone.MONOMON_ARCHIVE:
                case MapZone.OVERGROWN_MOUND:
                    return MapZone.FOG_CANYON;
                case MapZone.WASTES:
                case MapZone.QUEENS_STATION:
                case MapZone.MANTIS_VILLAGE:
                    return MapZone.WASTES;
                case MapZone.MINES:
                case MapZone.PEAK:
                case MapZone.CRYSTAL_MOUND:
                    return MapZone.PEAK;
                case MapZone.CITY:
                case MapZone.SOUL_SOCIETY:
                case MapZone.MAGE_TOWER:
                case MapZone.KINGS_STATION:
                case MapZone.LOVE_TOWER:
                case MapZone.ROYAL_QUARTER:
                    return MapZone.CITY;
                case MapZone.RESTING_GROUNDS:
                case MapZone.GLADE:
                case MapZone.BLUE_LAKE:
                    return MapZone.RESTING_GROUNDS;
                case MapZone.WATERWAYS:
                case MapZone.ISMAS_GROVE:
                    return MapZone.WATERWAYS;
                case MapZone.CLIFFS:
                case MapZone.JONI_GRAVE:
                    return MapZone.CLIFFS;
                case MapZone.DEEPNEST:
                case MapZone.BEASTS_DEN:
                case MapZone.DISTANT_VILLAGE:
                case MapZone.RUINED_TRAMWAY:
                case MapZone.TRAM_LOWER:
                case MapZone.BONE_FOREST:
                    return MapZone.DEEPNEST;
                case MapZone.OUTSKIRTS:
                case MapZone.WYRMSKIN:
                    return MapZone.OUTSKIRTS;
                case MapZone.ABYSS:
                case MapZone.ABYSS_DEEP:
                case MapZone.PALACE_GROUNDS:
                    return MapZone.ABYSS;
                default:
                    return zone;
            }
        }

        internal const int CityLevel = 17;

        // Texto del rombo del mapa para una zona entera.
        internal static string GetAreaLevelText(MapZone zone, bool crossroadsInfected)
        {
            return GetFixedLevel(zone, string.Empty, crossroadsInfected).ToString();
        }

        private static bool IsGodhomeScene(string scene)
        {
            return (Contains(scene, "GG_") && !IsWorldGgScene(scene)) || Contains(scene, "Godhome") ||
                Contains(scene, "Pantheon");
        }

        // 0.1.26: salas del mundo normal que el juego nombra con "GG_" (añadidas con Godmaster): la guarida de la
        // Acechadora Pálida, el Vertedero y la tubería de los Canales Reales. No son el Hogar de los Dioses.
        internal static bool IsWorldGgScene(string scene)
        {
            return !string.IsNullOrEmpty(scene) &&
                (Contains(scene, "GG_Lurker") || Contains(scene, "GG_Waterways") || Contains(scene, "GG_Pipeway"));
        }

        private static bool Contains(string value, string search)
        {
            return value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
