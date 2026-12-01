using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using HutongGames.PlayMaker;
using UnityEngine;
using UnityEngine.UI;

namespace HKRPG
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInProcess("hollow_knight.exe")]
    public sealed class RpgMod : BaseUnityPlugin
    {
        internal const string PluginGuid = "copilot.hollowknight.rpg";
        private const string PluginName = "Hollow Knight RPG";
        private const string PluginVersion = "0.9.3";

        private static readonly FieldInfo AttackDurationField =
            typeof(HeroController).GetField("attackDuration", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo AtBenchField =
            typeof(PlayerData).GetField("atBench", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo SaveSlotCompletionTextField =
            typeof(SaveSlotButton).GetField("completionText", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly Dictionary<string, float> OriginalFocusDrains = new Dictionary<string, float>();

        private static RpgMod instance;
        private static PlayMakerFSM focusFsm;
        private static HeroController attackSpeedHero;
        private static float baseAttackDuration;
        private static float nextStatSpendTime;
        private static bool warnedAboutFocusDrain;

        private Harmony harmony;
        private RpgMenu menu;
        private ConfigEntry<int> levelConfig;
        private ConfigEntry<int> experienceConfig;
        private ConfigEntry<int> statPointsConfig;
        private ConfigEntry<int> ascensionPointsConfig;
        private ConfigEntry<int> ascensionRankConfig;
        private ConfigEntry<int> powerConfig;
        private ConfigEntry<int> speedConfig;
        private ConfigEntry<int> vitalityConfig;
        private ConfigEntry<int> arcanaConfig;
        private float nextRegeneration;
        private float nextSaveTime;
        private bool progressDirty;

        internal static ProgressionData SaveData { get; private set; }
        internal static bool IsInventoryMenuOpen { get; private set; }

        private void Awake()
        {
            instance = this;
            IsInventoryMenuOpen = false;
            nextStatSpendTime = Time.unscaledTime;
            BindProgression();

            harmony = new Harmony(PluginGuid);
            harmony.PatchAll(typeof(RpgMod).Assembly);

            GameObject menuObject = new GameObject("HKRPG Menu");
            UnityEngine.Object.DontDestroyOnLoad(menuObject);
            menu = menuObject.AddComponent<RpgMenu>();

            nextSaveTime = Time.unscaledTime + 10f;
            Logger.LogInfo("Hollow Knight RPG loaded through BepInEx; no Hollow Knight Modding API is required.");
        }

        private void Update()
        {
            if (progressDirty && Time.unscaledTime >= nextSaveTime)
            {
                SaveProgress();
            }
        }

        private void OnDestroy()
        {
            SaveProgress();
            if (harmony != null)
            {
                harmony.UnpatchSelf();
            }

            if (menu != null)
            {
                menu.Close();
                UnityEngine.Object.Destroy(menu.gameObject);
            }

            if (instance == this)
            {
                instance = null;
                IsInventoryMenuOpen = false;
            }
        }

        internal static bool SpendStatPoint(StatKind stat)
        {
            if (SaveData == null || !IsAtBench() || Time.unscaledTime < nextStatSpendTime)
            {
                return false;
            }

            bool spent = SaveData.SpendStatPoint(stat);
            if (spent)
            {
                nextStatSpendTime = Time.unscaledTime + 0.18f;
                instance.MarkProgressDirty();
                ApplyFocusSpeed(HeroController.instance);
            }

            return spent;
        }

        internal static bool SpendAscensionPoint()
        {
            if (SaveData == null || !IsAtBench() || Time.unscaledTime < nextStatSpendTime)
            {
                return false;
            }

            bool spent = SaveData.SpendAscensionPoint();
            if (spent)
            {
                nextStatSpendTime = Time.unscaledTime + 0.18f;
                instance.MarkProgressDirty();
            }

            return spent;
        }

        internal static bool IsAtBench()
        {
            PlayerData playerData = PlayerData.instance;
            return playerData != null && AtBenchField != null &&
                AtBenchField.FieldType == typeof(bool) &&
                (bool)AtBenchField.GetValue(playerData);
        }

        internal static void AddExperience(int amount, Vector3 enemyPosition)
        {
            if (SaveData == null || amount <= 0 || SaveData.Level >= 1000)
            {
                return;
            }

            int previousLevel = SaveData.Level;
            int previousAscensions = SaveData.AscensionPoints;
            SaveData.AddExperience(amount);
            instance.MarkProgressDirty();
            int levelsGained = SaveData.Level - previousLevel;
            int ascensionsGained = SaveData.AscensionPoints - previousAscensions;
            RpgMenu.ShowEnemyExperiencePopup(enemyPosition, amount);
            if (levelsGained > 0)
            {
                RpgMenu.ShowLevelUp(SaveData.Level, levelsGained, ascensionsGained);
                instance.Logger.LogInfo("Reached RPG level " + SaveData.Level + ".");
            }
        }

        internal static void ApplyAttackSpeed(HeroController hero)
        {
            if (hero == null || AttackDurationField == null || SaveData == null)
            {
                return;
            }

            if (attackSpeedHero != hero || baseAttackDuration <= 0f)
            {
                attackSpeedHero = hero;
                baseAttackDuration = (float)AttackDurationField.GetValue(hero);
            }

            float speedFactor = Mathf.Max(0.35f, 1f - SaveData.Speed * 0.00065f);
            AttackDurationField.SetValue(hero, baseAttackDuration * speedFactor);
        }

        internal static void ApplyPlayerKnockbackResistance(HeroController hero)
        {
            if (hero == null || SaveData == null || SaveData.Vitality <= 0)
            {
                return;
            }

            Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                float resistance = Mathf.Min(0.55f, SaveData.Vitality * 0.00055f);
                body.linearVelocity *= 1f - resistance;
            }
        }

        internal static void ApplyFocusSpeed(HeroController hero)
        {
            if (hero == null || hero.spellControl == null || SaveData == null)
            {
                return;
            }

            if (focusFsm != hero.spellControl)
            {
                focusFsm = hero.spellControl;
                OriginalFocusDrains.Clear();
            }

            string[] variableNames =
            {
                "Time Per MP Drain",
                "Time Per MP Drain UnCH",
                "Time Per MP Drain CH"
            };

            int found = 0;
            foreach (string variableName in variableNames)
            {
                FsmFloat drain = hero.spellControl.FsmVariables.FindFsmFloat(variableName);
                if (drain == null)
                {
                    continue;
                }

                found++;
                if (!OriginalFocusDrains.ContainsKey(variableName))
                {
                    OriginalFocusDrains.Add(variableName, drain.Value);
                }

                float speed = Mathf.Max(0.4f, 1f - SaveData.Vitality * 0.0006f);
                drain.Value = OriginalFocusDrains[variableName] * speed;
            }

            if (found == 0 && !warnedAboutFocusDrain)
            {
                instance.Logger.LogWarning("Focus-time variables were not found; the other RPG effects remain active.");
                warnedAboutFocusDrain = true;
            }
        }

        internal static void ApplySpellDamageAndPower(ref HitInstance hit, HeroController hero)
        {
            if (hero == null || !IsPlayerHit(hero, hit))
            {
                return;
            }

            string attackType = hit.AttackType.ToString();
            if (IsSpell(attackType) && SaveData.Arcana > 0)
            {
                hit.DamageDealt = Mathf.Max(
                    1,
                    Mathf.RoundToInt(hit.DamageDealt * (1f + SaveData.Arcana * 0.002f)));
            }

            ScaleKnockback(ref hit, 1f + SaveData.Power * 0.0015f);
        }

        internal static bool IsPlayerHit(HeroController hero, HitInstance hit)
        {
            GameObject source = hit.Source;
            return source != null &&
                (source == hero.gameObject || source.transform.IsChildOf(hero.transform));
        }

        internal static void ApplyNailDamage(string fieldName, ref int result)
        {
            if (fieldName == nameof(PlayerData.nailDamage) && SaveData.Power > 0)
            {
                result = Mathf.Max(1, Mathf.RoundToInt(result * (1f + SaveData.Power * 0.002f)));
            }
        }

        internal static void ReduceSoulCost(PlayerData playerData, ref int amount)
        {
            if (playerData != PlayerData.instance || amount <= 1 || SaveData.Arcana <= 0)
            {
                return;
            }

            float reduction = Mathf.Min(0.5f, SaveData.Arcana * 0.0005f);
            int discount = Mathf.Min(amount - 1, Mathf.FloorToInt(amount * reduction));
            amount -= discount;
        }

        internal static void Regenerate(HeroController hero)
        {
            if (hero == null || SaveData.Vitality <= 0 || PlayerData.instance == null)
            {
                return;
            }

            if (hero.gameObject.activeInHierarchy && Time.time >= instance.nextRegeneration &&
                PlayerData.instance.health < PlayerData.instance.CurrentMaxHealth)
            {
                hero.AddHealth(1);
                instance.nextRegeneration = Time.time + Mathf.Lerp(28f, 1f, SaveData.Vitality / 999f);
            }
        }

        private void BindProgression()
        {
            Config.SaveOnConfigSet = false;
            levelConfig = Config.Bind("Progression", "Level", 1);
            experienceConfig = Config.Bind("Progression", "Experience", 0);
            statPointsConfig = Config.Bind("Progression", "StatPoints", 0);
            ascensionPointsConfig = Config.Bind("Progression", "AscensionPoints", 0);
            ascensionRankConfig = Config.Bind("Progression", "AscensionRank", 0);
            powerConfig = Config.Bind("Stats", "Power", 0);
            speedConfig = Config.Bind("Stats", "Speed", 0);
            vitalityConfig = Config.Bind("Stats", "Vitality", 0);
            arcanaConfig = Config.Bind("Stats", "Arcana", 0);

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
                Arcana = arcanaConfig.Value
            };
            SaveData.Normalize();
        }

        private void MarkProgressDirty()
        {
            progressDirty = true;
        }

        private void SaveProgress()
        {
            if (!progressDirty || SaveData == null)
            {
                return;
            }

            SaveData.Normalize();
            levelConfig.Value = SaveData.Level;
            experienceConfig.Value = SaveData.Experience;
            statPointsConfig.Value = SaveData.StatPoints;
            ascensionPointsConfig.Value = SaveData.AscensionPoints;
            ascensionRankConfig.Value = SaveData.AscensionRank;
            powerConfig.Value = SaveData.Power;
            speedConfig.Value = SaveData.Speed;
            vitalityConfig.Value = SaveData.Vitality;
            arcanaConfig.Value = SaveData.Arcana;
            Config.Save();

            progressDirty = false;
            nextSaveTime = Time.unscaledTime + 10f;
        }

        private static bool IsSpell(string attackType)
        {
            return attackType.IndexOf("spell", StringComparison.OrdinalIgnoreCase) >= 0 ||
                attackType.IndexOf("fireball", StringComparison.OrdinalIgnoreCase) >= 0 ||
                attackType.IndexOf("scream", StringComparison.OrdinalIgnoreCase) >= 0 ||
                attackType.IndexOf("quake", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int GetEnemyExperience(HealthManager enemy)
        {
            return enemy.hasSpecialDeath ? 40 : 15;
        }

        private static void ScaleKnockback(ref HitInstance hit, float multiplier)
        {
            FieldInfo field = typeof(HitInstance).GetField(
                "MagnitudeMultiplier",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (field != null && field.FieldType == typeof(float))
            {
                object boxedHit = hit;
                float value = (float)field.GetValue(boxedHit);
                field.SetValue(boxedHit, value * multiplier);
                hit = (HitInstance)boxedHit;
            }
        }

        [HarmonyPatch]
        private static class PlayerDataGetIntPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(PlayerData), "GetInt", new[] { typeof(string) });
            }

            private static void Postfix(object[] __args, ref int __result)
            {
                if (__args != null && __args.Length > 0 && __args[0] is string fieldName)
                {
                    ApplyNailDamage(fieldName, ref __result);
                }
            }
        }

        [HarmonyPatch]
        private static class HeroStartPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HeroController), "Start", Type.EmptyTypes);
            }

            private static void Postfix(HeroController __instance)
            {
                instance.nextRegeneration = Time.time + 28f;
                ApplyFocusSpeed(__instance);
            }
        }

        [HarmonyPatch]
        private static class HeroUpdatePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HeroController), "Update", Type.EmptyTypes);
            }

            private static void Postfix(HeroController __instance)
            {
                Regenerate(__instance);
            }
        }

        [HarmonyPatch]
        private static class HeroAttackPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HeroController), "Attack", new[] { typeof(GlobalEnums.AttackDirection) });
            }

            private static void Postfix(HeroController __instance)
            {
                ApplyAttackSpeed(__instance);
            }
        }

        [HarmonyPatch]
        private static class HeroTakeDamagePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HeroController), "TakeDamage");
            }

            private static void Postfix(HeroController __instance)
            {
                ApplyPlayerKnockbackResistance(__instance);
            }
        }

        [HarmonyPatch]
        private static class HealthManagerTakeDamagePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HealthManager), "TakeDamage", new[] { typeof(HitInstance) });
            }

            private static void Prefix(HealthManager __instance, ref HitInstance __0, out bool __state)
            {
                __state = false;
                HeroController hero = HeroController.instance;
                if (hero == null || __instance == null || __instance.isDead || !IsPlayerHit(hero, __0))
                {
                    return;
                }

                ApplySpellDamageAndPower(ref __0, hero);
                __state = true;
            }

            private static void Postfix(HealthManager __instance, bool __state)
            {
                if (__state && __instance != null && __instance.isDead)
                {
                    AddExperience(GetEnemyExperience(__instance), __instance.transform.position);
                }
            }
        }

        [HarmonyPatch]
        private static class SaveSlotLevelLabelPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(SaveSlotButton), "PresentSaveSlot");
            }

            private static void Postfix(SaveSlotButton __instance)
            {
                if (__instance == null || SaveData == null || SaveSlotCompletionTextField == null)
                {
                    return;
                }

                Text completionText = SaveSlotCompletionTextField.GetValue(__instance) as Text;
                if (completionText == null)
                {
                    return;
                }

                const string levelMarker = "  ·  Nivel RPG ";
                string text = completionText.text ?? string.Empty;
                int markerIndex = text.IndexOf(levelMarker, StringComparison.Ordinal);
                if (markerIndex >= 0)
                {
                    text = text.Substring(0, markerIndex);
                }
                completionText.text = text + levelMarker + SaveData.Level;
            }
        }

        [HarmonyPatch]
        private static class InventoryMenuStatePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(GameManager), "SetIsInventoryOpen", new[] { typeof(bool) });
            }

            private static bool Prefix()
            {
                return !RpgMenu.IsStatsPageOpen;
            }

            private static void Postfix(bool __0)
            {
                IsInventoryMenuOpen = __0;
            }
        }

        [HarmonyPatch]
        private static class MapOpenDuringStatsPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo worldMapMethod = AccessTools.Method(typeof(GameMap), "WorldMap");
                if (worldMapMethod != null)
                {
                    yield return worldMapMethod;
                }

                MethodInfo[] methods = typeof(GameMap).GetMethods(
                    BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name.StartsWith("QuickMap", StringComparison.Ordinal))
                    {
                        yield return methods[i];
                    }
                }
            }

            private static bool Prefix()
            {
                return !RpgMenu.IsStatsPageOpen;
            }
        }

        [HarmonyPatch]
        private static class HeroMenuAccessDuringStatsPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo inventoryMethod = AccessTools.Method(typeof(HeroController), "CanOpenInventory");
                if (inventoryMethod != null)
                {
                    yield return inventoryMethod;
                }

                MethodInfo quickMapMethod = AccessTools.Method(typeof(HeroController), "CanQuickMap");
                if (quickMapMethod != null)
                {
                    yield return quickMapMethod;
                }
            }

            private static bool Prefix(ref bool __result)
            {
                if (!RpgMenu.IsStatsPageOpen)
                {
                    return true;
                }

                __result = false;
                return false;
            }
        }

        [HarmonyPatch]
        private static class PauseMenuToggleDuringStatsPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(UIManager), "TogglePauseGame", Type.EmptyTypes);
            }

            private static bool Prefix()
            {
                return !RpgMenu.IsStatsPageOpen;
            }
        }

        [HarmonyPatch]
        private static class PlayerDataTakeMPPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(PlayerData), "TakeMP", new[] { typeof(int) });
            }

            private static void Prefix(PlayerData __instance, ref int __0)
            {
                ReduceSoulCost(__instance, ref __0);
            }
        }

    }
}
