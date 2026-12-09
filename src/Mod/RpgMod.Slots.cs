using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace HollowKnightRPG
{
    // Progreso RPG POR PARTIDA (version 0.0.43).
    // Antes el nivel, los puntos, las estadisticas y los jefes / elites / emboscadas vencidos se guardaban en el
    // .cfg general y todas las ranuras compartian un solo progreso. Ahora cada ranura del juego tiene su archivo:
    //   BepInEx\config\hollowknight.rpg.partida1.cfg ... partida4.cfg
    // - Partida nueva en una ranura: su progreso empieza de cero.
    // - Borrar una partida desde el menu del juego: se borra tambien su progreso RPG.
    // - Cargar una partida: se carga su progreso. La primera partida que se cargue tras actualizar hereda el
    //   progreso antiguo del .cfg general (una sola vez), asi no se pierde lo que ya tenias.
    // El .cfg general queda solo para las opciones del mod.
    public sealed partial class RpgMod
    {
        private ConfigFile slotFile;
        private ConfigEntry<string> talentsConfig;   // talentos de la 0.0.56 (solo para convertirlos)
        private ConfigEntry<string> skillsConfig;
        private ConfigEntry<string> seenMilestonesConfig;
        // Talentos de la version anterior, para convertirlos en habilidades del arbol (RewardRules 6).
        internal static readonly List<string> LegacyTalents = new List<string>();
        private ConfigEntry<int> respecConfig;
        private static int currentSlot = -1;
        private static bool pendingFresh;
        private static readonly Dictionary<int, int> SlotLevelCache = new Dictionary<int, int>();

        private static string SlotPath(int slot)
        {
            return Path.Combine(Paths.ConfigPath, PluginGuid + ".partida" + slot + ".cfg");
        }

        // Sin partida cargada (menu principal): progreso vacio que no se guarda en ningun sitio.
        private void UseBlankProgress()
        {
            slotFile = null;
            currentSlot = -1;
            SaveData = new ProgressionData { Level = 1 };
            SaveData.Normalize();
            DefeatedBossIds.Clear();
            DefeatedEliteIds.Clear();
            CompletedAmbushIds.Clear();
            LegacyTalents.Clear();
            progressDirty = false;
        }

        // Habilidades del arbol guardadas como "id:nivel;id:nivel".
        private static void ParseSkills(string text, Dictionary<string, int> skills)
        {
            skills.Clear();
            foreach (string part in (text ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] pair = part.Split(':');
                int level;
                Skill skill = FindSkill(pair[0].Trim());
                if (skill != null && pair.Length == 2 && int.TryParse(pair[1], out level) && level > 0)
                {
                    skills[skill.Id] = Math.Min(level, skill.MaxLevel);
                }
            }
        }

        private static string FormatSkills(Dictionary<string, int> skills)
        {
            List<string> parts = new List<string>();
            foreach (KeyValuePair<string, int> pair in skills)
            {
                if (pair.Value > 0)
                {
                    parts.Add(pair.Key + ":" + pair.Value);
                }
            }

            return string.Join(";", parts.ToArray());
        }

        private void LoadSlot(int slot, bool fresh)
        {
            if (slot <= 0)
            {
                return;
            }

            if (slotFile != null && currentSlot != slot)
            {
                SaveProgress();
            }

            string path = SlotPath(slot);
            if (fresh && File.Exists(path))
            {
                File.Delete(path);
            }

            bool migrate = !fresh && !File.Exists(path) && LegacyProgressPending();
            slotFile = new ConfigFile(path, true) { SaveOnConfigSet = false };
            currentSlot = slot;

            levelConfig = slotFile.Bind("Progression", "Level", 1);
            experienceConfig = slotFile.Bind("Progression", "Experience", 0);
            statPointsConfig = slotFile.Bind("Progression", "StatPoints", 0);
            ascensionPointsConfig = slotFile.Bind("Progression", "AscensionPoints", 0);
            ascensionRankConfig = slotFile.Bind("Progression", "AscensionRank", 0);
            powerConfig = slotFile.Bind("Stats", "Power", 0);
            speedConfig = slotFile.Bind("Stats", "Speed", 0);
            vitalityConfig = slotFile.Bind("Stats", "Vitality", 0);
            arcanaConfig = slotFile.Bind("Stats", "Arcana", 0);
            luckConfig = slotFile.Bind("Stats", "Luck", 0);
            defeatedBossesConfig = slotFile.Bind("Progression", "DefeatedBosses", string.Empty);
            talentsConfig = slotFile.Bind("Progression", "Talents", string.Empty);
            skillsConfig = slotFile.Bind("Progression", "Skills", string.Empty);
            seenMilestonesConfig = slotFile.Bind("Progression", "SeenMilestones", "-");
            respecConfig = slotFile.Bind("Progression", "RespecCount", 0);
            if (migrate)
            {
                CopyLegacyProgress();
            }

            DefeatedBossIds.Clear();
            LoadIdSet(defeatedBossesConfig.Value, DefeatedBossIds);
            SaveData = new ProgressionData
            {
                Level = levelConfig.Value,
                Experience = experienceConfig.Value,
                StatPoints = statPointsConfig.Value,
                AscensionPoints = ascensionPointsConfig.Value,
                AscensionRank = ascensionRankConfig.Value,
                Power = powerConfig.Value,
                Speed = speedConfig.Value,
                Vitality = vitalityConfig.Value,
                Arcana = arcanaConfig.Value,
                Luck = luckConfig.Value,
                RespecCount = respecConfig.Value
            };
            LegacyTalents.Clear();
            LegacyTalents.AddRange(talentsConfig.Value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
            ParseSkills(skillsConfig.Value, SaveData.Skills);
            SaveData.Normalize();
            // Hitos ya vistos. Partidas de antes de los candados: los que ya tenias quedan abiertos sin animacion.
            SaveData.SeenMilestones.Clear();
            if (seenMilestonesConfig.Value == "-")
            {
                for (int i = 0; i < Milestones.Length; i++)
                {
                    if (SaveData.GetStat(Milestones[i].Stat) >= Milestones[i].Threshold)
                    {
                        SaveData.SeenMilestones.Add(MilestoneId(Milestones[i]));
                    }
                }
            }
            else
            {
                SaveData.SeenMilestones.UnionWith(seenMilestonesConfig.Value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
            }

            // 0.1.0: columnas de nivel del arbol de ascension. Las que ya tenias abiertas no se rompen otra vez.
            if (!SaveData.SeenMilestones.Contains("TiersInit"))
            {
                SaveData.SeenMilestones.Add("TiersInit");
                int[] tiers = { 10, 15, 20, 30, 40, 45, 50 };
                for (int i = 0; i < tiers.Length; i++)
                {
                    if (SaveData.Level >= tiers[i])
                    {
                        SaveData.SeenMilestones.Add("Tier" + tiers[i]);
                        SaveData.SeenMilestones.Add("Wis" + tiers[i]);
                    }
                }
            }

            // Estado de la partida anterior que no debe pasar a esta.
            BossGroups.Clear();
            AmbushWatches.Clear();
            Enemies.Clear();
            bossSceneSeen = null;
            eliteSceneSeen = null;
            nextMissedBossCheck = Time.unscaledTime + 3f;

            BindRewards(slotFile, fresh);
            progressDirty = true;
            SaveProgress();
            Logger.LogInfo("Partida " + slot + (fresh ? " nueva: progreso RPG desde cero." :
                migrate ? ": se le asigno el progreso RPG anterior (nivel " + SaveData.Level + ")." :
                ": progreso RPG cargado (nivel " + SaveData.Level + ")."));
        }

        // ---- Progreso antiguo del .cfg general ----

        private bool LegacyProgressPending()
        {
            ConfigEntry<bool> migrated = Config.Bind("Progression", "ProgresoAsignadoAPartida", false,
                "Uso interno: el progreso antiguo (de antes de guardarse por partida) ya se paso a una partida.");
            if (migrated.Value)
            {
                return false;
            }

            ConfigEntry<int> level = Config.Bind("Progression", "Level", 1);
            ConfigEntry<int> experience = Config.Bind("Progression", "Experience", 0);
            ConfigEntry<string> bosses = Config.Bind("Progression", "DefeatedBosses", string.Empty);
            bool hasData = level.Value > 1 || experience.Value > 0 || !string.IsNullOrEmpty(bosses.Value);
            if (!hasData)
            {
                migrated.Value = true;
                RemoveLegacyEntries();
                Config.Save();
            }

            return hasData;
        }

        private void CopyLegacyProgress()
        {
            levelConfig.Value = Config.Bind("Progression", "Level", 1).Value;
            experienceConfig.Value = Config.Bind("Progression", "Experience", 0).Value;
            statPointsConfig.Value = Config.Bind("Progression", "StatPoints", 0).Value;
            ascensionPointsConfig.Value = Config.Bind("Progression", "AscensionPoints", 0).Value;
            ascensionRankConfig.Value = Config.Bind("Progression", "AscensionRank", 0).Value;
            powerConfig.Value = Config.Bind("Stats", "Power", 0).Value;
            speedConfig.Value = Config.Bind("Stats", "Speed", 0).Value;
            vitalityConfig.Value = Config.Bind("Stats", "Vitality", 0).Value;
            arcanaConfig.Value = Config.Bind("Stats", "Arcana", 0).Value;
            luckConfig.Value = Config.Bind("Stats", "Luck", 0).Value;
            defeatedBossesConfig.Value = Config.Bind("Progression", "DefeatedBosses", string.Empty).Value;
            slotFile.Bind("Progression", "DefeatedElites", string.Empty).Value =
                Config.Bind("Progression", "DefeatedElites", string.Empty).Value;
            slotFile.Bind("Progression", "CompletedAmbushes", string.Empty).Value =
                Config.Bind("Progression", "CompletedAmbushes", string.Empty).Value;
            slotFile.Bind("Progression", "RewardRulesVersion", 0).Value =
                Config.Bind("Progression", "RewardRulesVersion", 0).Value;

            Config.Bind("Progression", "ProgresoAsignadoAPartida", false).Value = true;
            RemoveLegacyEntries();
            Config.Save();
        }

        // Quita del .cfg general las claves de progreso antiguas y las de balance que ya no se usan.
        private void RemoveLegacyEntries()
        {
            string[] intKeys = { "Level", "Experience", "StatPoints", "AscensionPoints", "AscensionRank", "RewardRulesVersion" };
            for (int i = 0; i < intKeys.Length; i++)
            {
                Config.Bind("Progression", intKeys[i], 0);
                Config.Remove(new ConfigDefinition("Progression", intKeys[i]));
            }

            string[] stringKeys = { "DefeatedBosses", "DefeatedElites", "CompletedAmbushes" };
            for (int i = 0; i < stringKeys.Length; i++)
            {
                Config.Bind("Progression", stringKeys[i], string.Empty);
                Config.Remove(new ConfigDefinition("Progression", stringKeys[i]));
            }

            string[] statKeys = { "Power", "Speed", "Vitality", "Arcana", "Luck" };
            for (int i = 0; i < statKeys.Length; i++)
            {
                Config.Bind("Stats", statKeys[i], 0);
                Config.Remove(new ConfigDefinition("Stats", statKeys[i]));
            }

            string[] oldBalance = { "EnemyHealthBonusPerLevel", "BossHealthBonusPerLevel" };
            for (int i = 0; i < oldBalance.Length; i++)
            {
                Config.Bind("Balance", oldBalance[i], 0f);
                Config.Remove(new ConfigDefinition("Balance", oldBalance[i]));
            }
        }

        // ---- Ranura activa ----

        // Respaldo: si el juego esta en marcha con una ranura distinta de la cargada (por cualquier camino que
        // no pase por LoadGame / StartNewGame), se carga la suya.
        private void UpdateSlotBinding()
        {
            GameManager gameManager = GameManager.instance;
            if (gameManager == null || gameManager.profileID <= 0 || PlayerData.instance == null)
            {
                return;
            }

            if (pendingFresh)
            {
                pendingFresh = false;
                LoadSlot(gameManager.profileID, true);
                return;
            }

            if (gameManager.gameState == GlobalEnums.GameState.PLAYING && gameManager.profileID != currentSlot)
            {
                LoadSlot(gameManager.profileID, false);
            }
        }

        internal static int PeekSlotLevel(int slot)
        {
            if (slot <= 0)
            {
                return 0;
            }

            int level;
            if (SlotLevelCache.TryGetValue(slot, out level))
            {
                return level;
            }

            level = 0;
            try
            {
                string path = SlotPath(slot);
                if (File.Exists(path))
                {
                    foreach (string line in File.ReadAllLines(path))
                    {
                        string trimmed = line.Trim();
                        if (trimmed.StartsWith("Level", StringComparison.Ordinal) && trimmed.Contains("="))
                        {
                            int.TryParse(trimmed.Substring(trimmed.IndexOf('=') + 1).Trim(), out level);
                            break;
                        }
                    }
                }
            }
            catch (Exception)
            {
                level = 0;
            }

            SlotLevelCache[slot] = level;
            return level;
        }

        // ---- Parches del juego ----

        [HarmonyPatch]
        private static class StartNewGamePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(GameManager), "StartNewGame", new[] { typeof(bool), typeof(bool) });
            }

            private static void Prefix(GameManager __instance)
            {
                if (instance == null || __instance == null)
                {
                    return;
                }

                if (__instance.profileID > 0)
                {
                    instance.LoadSlot(__instance.profileID, true);
                }
                else
                {
                    pendingFresh = true;
                }
            }
        }

        [HarmonyPatch]
        private static class LoadGamePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(GameManager), "LoadGame", new[] { typeof(int), typeof(Action<bool>) });
            }

            private static void Prefix(int saveSlot)
            {
                if (instance != null && saveSlot > 0)
                {
                    instance.LoadSlot(saveSlot, false);
                }
            }
        }

        [HarmonyPatch]
        private static class ClearSaveFilePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(GameManager), "ClearSaveFile", new[] { typeof(int), typeof(Action<bool>) });
            }

            private static void Prefix(int saveSlot)
            {
                if (instance == null || saveSlot <= 0)
                {
                    return;
                }

                try
                {
                    if (currentSlot == saveSlot)
                    {
                        instance.UseBlankProgress();
                    }

                    string path = SlotPath(saveSlot);
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }

                    SlotLevelCache.Remove(saveSlot);
                    instance.Logger.LogInfo("Partida " + saveSlot + " borrada: se borro tambien su progreso RPG.");
                }
                catch (Exception exception)
                {
                    instance.Logger.LogWarning("No se pudo borrar el progreso RPG de la partida " + saveSlot + ": " + exception.Message);
                }
            }
        }
    }
}
