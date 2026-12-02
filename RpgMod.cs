using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using HutongGames.PlayMaker;
using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInProcess("hollow_knight.exe")]
    public sealed class RpgMod : BaseUnityPlugin
    {
        internal const string PluginGuid = "hollowknight.rpg";
        private const string PluginName = "HollowKnightRPG";
        private const string PluginVersion = "0.0.1";

        private static readonly FieldInfo AttackDurationField =
            typeof(HeroController).GetField("attackDuration", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo AtBenchField =
            typeof(PlayerData).GetField("atBench", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo HeroControllerStateField =
            typeof(HeroController).GetField("cState", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo NearBenchField =
            typeof(HeroControllerStates).GetField("nearBench", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo UnlockBossSceneField =
            typeof(HealthManager).GetField("unlockBossScene", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo ShowGodfinderIconField =
            typeof(HealthManager).GetField("showGodfinderIcon", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo BossSceneIdField =
            typeof(BossScene).GetField("sceneName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo SmallGeoDropsField =
            typeof(HealthManager).GetField("smallGeoDrops", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo MediumGeoDropsField =
            typeof(HealthManager).GetField("mediumGeoDrops", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo LargeGeoDropsField =
            typeof(HealthManager).GetField("largeGeoDrops", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo SaveSlotCompletionTextField =
            typeof(SaveSlotButton).GetField("completionText", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly Dictionary<string, float> OriginalFocusDrains = new Dictionary<string, float>();
        private static readonly HashSet<HealthManager> PendingLuckGeoDrops = new HashSet<HealthManager>();
        private static readonly HashSet<string> DefeatedBossIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<HealthManager, int> EnemyMaxHealth =
            new Dictionary<HealthManager, int>();

        private static RpgMod instance;
        private static PlayMakerFSM focusFsm;
        private static HeroController attackSpeedHero;
        private static float baseAttackDuration;
        private static float nextStatSpendTime;
        private static bool warnedAboutFocusDrain;
        private static bool warnedAboutGeoDropFields;
        private static bool benchRestConfirmed;
        private static bool statsMenuWasOpen;
        private static bool damageValuesCompatibilityAttempted;
        private static float nextDamageValuesCompatibilityCheck;
        private static FieldInfo damageValuesHealthManagerField;
        private static FieldInfo damageValuesNumbersTextField;
        private static FieldInfo damageValuesBossHealthManagerField;
        private static FieldInfo damageValuesBossNumbersTextField;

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
        private ConfigEntry<int> luckConfig;
        private ConfigEntry<string> defeatedBossesConfig;
        private float nextRegeneration;
        private float nextSaveTime;
        private bool progressDirty;

        internal static ProgressionData SaveData { get; private set; }

        internal static void LogError(string message, Exception exception = null)
        {
            string details = exception == null ? message : message + Environment.NewLine + exception;
            if (instance != null)
            {
                instance.Logger.LogError(details);
            }
            else
            {
                Debug.LogError(details);
            }
        }

        internal static void LogWarning(string message)
        {
            if (instance != null)
            {
                instance.Logger.LogWarning(message);
            }
            else
            {
                Debug.LogWarning(message);
            }
        }

        private void Awake()
        {
            instance = this;
            MigrateLegacyConfig();
            nextStatSpendTime = Time.unscaledTime;
            BindProgression();

            harmony = new Harmony(PluginGuid);
            harmony.PatchAll(typeof(RpgMod).Assembly);

            GameObject menuObject = new GameObject("HollowKnightRPG Menu");
            UnityEngine.Object.DontDestroyOnLoad(menuObject);
            menu = menuObject.AddComponent<RpgMenu>();

            nextSaveTime = Time.unscaledTime + 10f;
            Logger.LogInfo("HollowKnightRPG loaded through BepInEx; no Hollow Knight Modding API is required.");
        }

        private void MigrateLegacyConfig()
        {
            string newConfigPath = Path.Combine(Paths.ConfigPath, PluginGuid + ".cfg");
            string legacyConfigPath = Path.Combine(
                Paths.ConfigPath,
                "copilot.hollowknight.rpg.cfg");
            bool newConfigHasContent = File.Exists(newConfigPath) &&
                new FileInfo(newConfigPath).Length > 0;
            if (!newConfigHasContent && File.Exists(legacyConfigPath))
            {
                File.Copy(legacyConfigPath, newConfigPath, true);
                Config.Reload();
                Logger.LogInfo("Migrated RPG progression to " + PluginGuid + ".cfg.");
            }
        }

        private void Update()
        {
            bool statsMenuOpen = RpgMenu.IsStatsPageOpen;
            PlayerData currentPlayerData = PlayerData.instance;
            bool gameMarksAtBench = currentPlayerData != null && AtBenchField != null &&
                AtBenchField.FieldType == typeof(bool) &&
                (bool)AtBenchField.GetValue(currentPlayerData);
            if (gameMarksAtBench)
            {
                benchRestConfirmed = true;
            }
            else if (!statsMenuOpen && (statsMenuWasOpen || !IsNearBench()))
            {
                benchRestConfirmed = false;
            }
            statsMenuWasOpen = statsMenuOpen;

            if (!damageValuesCompatibilityAttempted &&
                Time.unscaledTime >= nextDamageValuesCompatibilityCheck)
            {
                TryInstallDamageValuesCompatibility();
            }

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
                PendingLuckGeoDrops.Clear();
                DefeatedBossIds.Clear();
                EnemyMaxHealth.Clear();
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
                ApplyAttackSpeed(HeroController.instance);
            }

            return spent;
        }

        internal static bool AscendAtBench()
        {
            if (SaveData == null || !IsAtBench() || Time.unscaledTime < nextStatSpendTime)
            {
                return false;
            }

            PlayerData playerData = PlayerData.instance;
            int cost = SaveData.AscensionGeoCost;
            if (!SaveData.CanAscend || playerData == null || playerData.geo < cost)
            {
                return false;
            }

            int previousLevel = SaveData.Level;
            if (!SaveData.Ascend())
            {
                return false;
            }

            playerData.TakeGeo(cost);
            nextStatSpendTime = Time.unscaledTime + 0.18f;
            instance.MarkProgressDirty();
            int levelsGained = SaveData.Level - previousLevel;
            if (levelsGained > 0)
            {
                RpgMenu.ShowLevelUp(SaveData.Level, levelsGained);
            }

            return true;
        }

        internal static bool CanAffordAscension()
        {
            return SaveData != null && SaveData.CanAscend && PlayerData.instance != null &&
                PlayerData.instance.geo >= SaveData.AscensionGeoCost;
        }

        internal static bool IsAtBench()
        {
            PlayerData playerData = PlayerData.instance;
            if (playerData == null || AtBenchField == null ||
                AtBenchField.FieldType != typeof(bool))
            {
                return false;
            }

            if ((bool)AtBenchField.GetValue(playerData))
            {
                benchRestConfirmed = true;
                return true;
            }

            return benchRestConfirmed && (RpgMenu.IsStatsPageOpen || IsNearBench());
        }

        private static bool IsNearBench()
        {
            HeroController hero = HeroController.instance;
            if (hero == null || HeroControllerStateField == null || NearBenchField == null)
            {
                return false;
            }

            HeroControllerStates state = HeroControllerStateField.GetValue(hero) as HeroControllerStates;
            return state != null && NearBenchField.FieldType == typeof(bool) &&
                (bool)NearBenchField.GetValue(state);
        }

        private void TryInstallDamageValuesCompatibility()
        {
            nextDamageValuesCompatibilityCheck = Time.unscaledTime + 1f;
            Type regularBarType = AccessTools.TypeByName("DamageValues.HPBar.HPBarComponent");
            Type bossBarType = AccessTools.TypeByName("DamageValues.HPBar.BossHPBarComponent");
            if (regularBarType == null || bossBarType == null)
            {
                return;
            }

            MethodInfo regularUpdate = AccessTools.Method(regularBarType, "LateUpdate");
            MethodInfo bossUpdate = AccessTools.Method(bossBarType, "Update");
            MethodInfo postfix = AccessTools.Method(
                typeof(RpgMod),
                nameof(UpdateDamageValuesLevelLabel));
            damageValuesHealthManagerField = AccessTools.Field(regularBarType, "_hm");
            damageValuesNumbersTextField = AccessTools.Field(regularBarType, "_numbersText");
            FieldInfo bossHealthField = AccessTools.Field(bossBarType, "_hm");
            FieldInfo bossNumbersField = AccessTools.Field(bossBarType, "_numbersText");
            if (regularUpdate == null || bossUpdate == null || postfix == null ||
                damageValuesHealthManagerField == null || damageValuesNumbersTextField == null ||
                bossHealthField == null || bossNumbersField == null)
            {
                Logger.LogWarning(
                    "DamageValues was found, but its health-bar API is incompatible; enemy level labels were not installed.");
                damageValuesCompatibilityAttempted = true;
                return;
            }

            damageValuesBossHealthManagerField = bossHealthField;
            damageValuesBossNumbersTextField = bossNumbersField;
            harmony.Patch(regularUpdate, postfix: new HarmonyMethod(postfix));
            harmony.Patch(bossUpdate, postfix: new HarmonyMethod(postfix));
            damageValuesCompatibilityAttempted = true;
            Logger.LogInfo("DamageValues compatibility enabled: enemy levels appear beside current/max HP.");
        }

        private static void UpdateDamageValuesLevelLabel(object __instance)
        {
            Component barComponent = __instance as Component;
            if (barComponent == null || SaveData == null)
            {
                return;
            }

            bool isBossBar = barComponent.GetType().FullName ==
                "DamageValues.HPBar.BossHPBarComponent";
            FieldInfo healthField = isBossBar
                ? damageValuesBossHealthManagerField
                : damageValuesHealthManagerField;
            FieldInfo numbersField = isBossBar
                ? damageValuesBossNumbersTextField
                : damageValuesNumbersTextField;
            HealthManager enemy = healthField != null
                ? healthField.GetValue(barComponent) as HealthManager
                : null;
            Text numbers = numbersField != null
                ? numbersField.GetValue(barComponent) as Text
                : null;
            if (enemy == null || numbers == null || enemy.hp <= 0 ||
                string.IsNullOrEmpty(numbers.text))
            {
                return;
            }

            const string levelMarker = "  NIV ";
            int existingMarker = numbers.text.LastIndexOf(levelMarker, StringComparison.Ordinal);
            string hpText = existingMarker >= 0
                ? numbers.text.Substring(0, existingMarker)
                : numbers.text;
            numbers.text = hpText + levelMarker + GetCurrentEnemyLevel();
        }

        internal static void AddExperience(int amount, Vector3 enemyPosition)
        {
            if (SaveData == null || amount <= 0 || SaveData.Level >= ProgressionData.MaxLevel)
            {
                return;
            }

            int previousLevel = SaveData.Level;
            SaveData.AddExperience(amount);
            instance.MarkProgressDirty();
            int levelsGained = SaveData.Level - previousLevel;
            RpgMenu.ShowEnemyExperiencePopup(enemyPosition, amount);
            if (levelsGained > 0)
            {
                RpgMenu.ShowLevelUp(SaveData.Level, levelsGained);
                instance.Logger.LogInfo("Reached RPG level " + SaveData.Level + ".");
            }
        }

        internal static void ShowBossPointReward()
        {
            if (instance != null && SaveData != null)
            {
                SaveData.StatPoints++;
                instance.MarkProgressDirty();
                RpgMenu.ShowBossPoint();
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

            float speedFactor = 1f / (1f + SaveData.AttackSpeedBonus);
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
                body.linearVelocity *= 1f - SaveData.VitalityKnockbackResistance;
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

                float speed = 1f / (1f + SaveData.FocusSpeedBonus);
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
            if (hero == null || SaveData == null || !IsPlayerHit(hero, hit))
            {
                return;
            }

            string attackType = hit.AttackType.ToString();
            if (IsSpell(attackType) && SaveData.SpellDamageBonus > 0f)
            {
                hit.DamageDealt = Mathf.Max(
                    1,
                    Mathf.RoundToInt(hit.DamageDealt * (1f + SaveData.SpellDamageBonus)));
            }
            else if ((hit.AttackType == AttackTypes.Nail ||
                      hit.AttackType == AttackTypes.NailBeam) &&
                     SaveData.PowerDamageBonus > 0f)
            {
                hit.DamageDealt = Mathf.Max(
                    1,
                    Mathf.RoundToInt(hit.DamageDealt * (1f + SaveData.PowerDamageBonus)));
            }

            if (hit.DamageDealt > 0)
            {
                hit.DamageDealt = Mathf.Max(
                    1,
                    Mathf.RoundToInt(hit.DamageDealt * SaveData.WorldEnemyDamageReduction));
            }

            ScaleKnockback(ref hit, 1f + SaveData.PowerKnockbackBonus);
        }

        internal static bool IsPlayerHit(HeroController hero, HitInstance hit)
        {
            GameObject source = hit.Source;
            return source != null &&
                (source == hero.gameObject || source.transform.IsChildOf(hero.transform));
        }

        internal static void ReduceSoulCost(PlayerData playerData, ref int amount)
        {
            if (playerData != PlayerData.instance || amount <= 1 || SaveData == null ||
                SaveData.SoulCostReduction <= 0f)
            {
                return;
            }

            int discount = Mathf.Min(amount - 1, Mathf.FloorToInt(amount * SaveData.SoulCostReduction));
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
                instance.nextRegeneration = Time.time + SaveData.RegenerationInterval;
            }
        }

        private void BindProgression()
        {
            Config.SaveOnConfigSet = false;
            levelConfig = Config.Bind("Progression", "Level", 1);
            experienceConfig = Config.Bind("Progression", "Experience", 0);
            int savedLevel = levelConfig.Value;
            int savedExperience = experienceConfig.Value;
            statPointsConfig = Config.Bind("Progression", "StatPoints", 0);
            ascensionPointsConfig = Config.Bind("Progression", "AscensionPoints", 0);
            ascensionRankConfig = Config.Bind("Progression", "AscensionRank", 0);
            int savedStatPoints = statPointsConfig.Value;
            int savedAscensionPoints = ascensionPointsConfig.Value;
            int savedAscensionRank = ascensionRankConfig.Value;
            powerConfig = Config.Bind("Stats", "Power", 0);
            speedConfig = Config.Bind("Stats", "Speed", 0);
            vitalityConfig = Config.Bind("Stats", "Vitality", 0);
            arcanaConfig = Config.Bind("Stats", "Arcana", 0);
            luckConfig = Config.Bind("Stats", "Luck", 0);
            defeatedBossesConfig = Config.Bind("Progression", "DefeatedBosses", string.Empty);
            DefeatedBossIds.Clear();
            string[] savedBossIds = defeatedBossesConfig.Value.Split(
                new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < savedBossIds.Length; i++)
            {
                DefeatedBossIds.Add(savedBossIds[i]);
            }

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
                Luck = luckConfig.Value
            };
            SaveData.Normalize();
            if (SaveData.Level != savedLevel || SaveData.Experience != savedExperience ||
                SaveData.StatPoints != savedStatPoints ||
                SaveData.AscensionPoints != savedAscensionPoints ||
                SaveData.AscensionRank != savedAscensionRank ||
                SaveData.Power != powerConfig.Value || SaveData.Speed != speedConfig.Value ||
                SaveData.Vitality != vitalityConfig.Value || SaveData.Arcana != arcanaConfig.Value ||
                SaveData.Luck != luckConfig.Value)
            {
                MarkProgressDirty();
                SaveProgress();
            }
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
            luckConfig.Value = SaveData.Luck;
            List<string> bossIds = new List<string>(DefeatedBossIds);
            bossIds.Sort(StringComparer.OrdinalIgnoreCase);
            defeatedBossesConfig.Value = string.Join(";", bossIds.ToArray());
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
            int enemyLevel = GetCurrentEnemyLevel();
            int maxHealth;
            if (enemy == null || !EnemyMaxHealth.TryGetValue(enemy, out maxHealth))
            {
                maxHealth = enemy != null ? Mathf.Max(1, enemy.hp) : 1;
            }

            float levelMultiplier = 1f + Mathf.Max(0, enemyLevel - 1) * 0.06f;
            float healthMultiplier = Mathf.Clamp(
                0.75f + 0.25f * Mathf.Sqrt(maxHealth / 10f),
                1f,
                3f);
            float worldMultiplier = 1f + SaveData.WorldExperienceBonus;
            float luckMultiplier = 1f + SaveData.LuckRewardBonus;
            float experience = 10f * levelMultiplier * healthMultiplier *
                worldMultiplier * luckMultiplier;
            return Mathf.Max(10, Mathf.RoundToInt(experience));
        }

        internal static ZoneLevelRange GetMapZoneRange(GlobalEnums.MapZone zone)
        {
            GameManager gameManager = GameManager.instance;
            PlayerData playerData = PlayerData.instance;
            return ZoneLevels.GetRange(
                zone,
                gameManager != null ? gameManager.sceneName : string.Empty,
                playerData != null && playerData.crossroadsInfected);
        }

        internal static ZoneLevelRange GetCurrentMapZoneRange()
        {
            PlayerData playerData = PlayerData.instance;
            return GetMapZoneRange(
                playerData != null ? playerData.mapZone : GlobalEnums.MapZone.NONE);
        }

        private static int GetCurrentEnemyLevel()
        {
            PlayerData playerData = PlayerData.instance;
            GameManager gameManager = GameManager.instance;
            return ZoneLevels.GetEnemyLevel(
                SaveData,
                playerData != null ? playerData.mapZone : GlobalEnums.MapZone.NONE,
                gameManager != null ? gameManager.sceneName : string.Empty,
                playerData != null && playerData.crossroadsInfected);
        }

        private static bool IsGodhomeEncounter()
        {
            PlayerData playerData = PlayerData.instance;
            GameManager gameManager = GameManager.instance;
            if (playerData != null &&
                (playerData.bossRushMode ||
                 playerData.mapZone == GlobalEnums.MapZone.GODS_GLORY ||
                 playerData.mapZone == GlobalEnums.MapZone.GODSEEKER_WASTE))
            {
                return true;
            }

            string sceneName = gameManager != null ? gameManager.sceneName : string.Empty;
            return sceneName.IndexOf("GG_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Godhome", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Pantheon", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsBossEnemy(HealthManager enemy)
        {
            if (enemy == null)
            {
                return false;
            }

            BossScene unlockScene = GetUnlockBossScene(enemy);
            bool hasGodfinderIcon = ShowGodfinderIconField != null &&
                ShowGodfinderIconField.FieldType == typeof(bool) &&
                (bool)ShowGodfinderIconField.GetValue(enemy);
            return unlockScene != null || hasGodfinderIcon;
        }

        private static string GetBossId(HealthManager enemy)
        {
            BossScene unlockScene = GetUnlockBossScene(enemy);
            if (unlockScene != null && BossSceneIdField != null)
            {
                string sceneName = BossSceneIdField.GetValue(unlockScene) as string;
                if (!string.IsNullOrEmpty(sceneName))
                {
                    return sceneName;
                }
            }

            GameManager gameManager = GameManager.instance;
            string currentScene = gameManager != null ? gameManager.sceneName : "Unknown";
            string bossName = unlockScene != null
                ? unlockScene.name
                : enemy.gameObject.name;
            return currentScene + ":" + bossName;
        }

        private static BossScene GetUnlockBossScene(HealthManager enemy)
        {
            return UnlockBossSceneField != null
                ? UnlockBossSceneField.GetValue(enemy) as BossScene
                : null;
        }

        private static void AwardUniqueBossPoint(HealthManager enemy)
        {
            if (SaveData == null || IsGodhomeEncounter() || !IsBossEnemy(enemy) ||
                DefeatedBossIds.Count >= 47)
            {
                return;
            }

            string bossId = GetBossId(enemy);
            if (string.IsNullOrEmpty(bossId) || !DefeatedBossIds.Add(bossId))
            {
                return;
            }

            ShowBossPointReward();
            if (instance != null)
            {
                instance.Logger.LogInfo("Awarded a first-defeat stat point for " + bossId + ".");
            }
        }

        private static void ScaleBossHealth(HealthManager enemy)
        {
            if (enemy == null || enemy.hp <= 0)
            {
                return;
            }

            if (SaveData != null && IsBossEnemy(enemy))
            {
                int level = GetCurrentEnemyLevel();
                float healthMultiplier = 1f + level * 0.015f;
                enemy.hp = Mathf.Max(enemy.hp, Mathf.RoundToInt(enemy.hp * healthMultiplier));
            }

            EnemyMaxHealth[enemy] = Mathf.Max(1, enemy.hp);
        }

        private static void ScaleEnemyGeoDrops(HealthManager enemy, float bonus)
        {
            if (!IsGeoDropFieldValid(SmallGeoDropsField) ||
                !IsGeoDropFieldValid(MediumGeoDropsField) ||
                !IsGeoDropFieldValid(LargeGeoDropsField))
            {
                if (!warnedAboutGeoDropFields && instance != null)
                {
                    instance.Logger.LogWarning("Enemy Geo drop fields were not found; Luck still increases EXP.");
                    warnedAboutGeoDropFields = true;
                }

                return;
            }

            ScaleGeoDropField(enemy, SmallGeoDropsField, bonus);
            ScaleGeoDropField(enemy, MediumGeoDropsField, bonus);
            ScaleGeoDropField(enemy, LargeGeoDropsField, bonus);
        }

        private static bool IsGeoDropFieldValid(FieldInfo field)
        {
            return field != null && field.FieldType == typeof(int);
        }

        private static void ScaleGeoDropField(HealthManager enemy, FieldInfo field, float bonus)
        {
            int count = (int)field.GetValue(enemy);
            field.SetValue(enemy, ScaleGeoDropCount(count, bonus));
        }

        private static int ScaleGeoDropCount(int count, float bonus)
        {
            if (count <= 0 || bonus <= 0f)
            {
                return count;
            }

            float expectedExtra = count * bonus;
            int extra = Mathf.FloorToInt(expectedExtra);
            if (UnityEngine.Random.value < expectedExtra - extra)
            {
                extra++;
            }

            return count + extra;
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
        private static class PlayerDataSetBenchRespawnPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo[] methods = typeof(PlayerData).GetMethods(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name == "SetBenchRespawn")
                    {
                        yield return methods[i];
                    }
                }
            }

            private static void Postfix(PlayerData __instance)
            {
                if (__instance == PlayerData.instance && IsNearBench())
                {
                    benchRestConfirmed = true;
                }
            }
        }

        [HarmonyPatch]
        private static class PlayerDataSetBoolBenchStatePatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo setBoolMethod = AccessTools.Method(
                    typeof(PlayerData),
                    "SetBool",
                    new[] { typeof(string), typeof(bool) });
                if (setBoolMethod != null)
                {
                    yield return setBoolMethod;
                }
            }

            private static void Postfix(PlayerData __instance, object[] __args)
            {
                if (__instance != PlayerData.instance || __args == null || __args.Length < 2 ||
                    !string.Equals(__args[0] as string, "atBench", StringComparison.OrdinalIgnoreCase) ||
                    !(__args[1] is bool))
                {
                    return;
                }

                bool atBench = (bool)__args[1];
                if (atBench)
                {
                    benchRestConfirmed = true;
                }
                else if (!RpgMenu.IsStatsPageOpen)
                {
                    benchRestConfirmed = false;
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
                instance.nextRegeneration = Time.time +
                    (SaveData != null ? SaveData.RegenerationInterval : 30f);
                ApplyFocusSpeed(__instance);
            }
        }

        [HarmonyPatch]
        private static class PlayerDataCurrentMaxHealthPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.PropertyGetter(typeof(PlayerData), "CurrentMaxHealth");
            }

            private static void Postfix(PlayerData __instance, ref int __result)
            {
                if (__instance == PlayerData.instance && SaveData != null)
                {
                    __result += SaveData.VitalityBonusMasks;
                }
            }
        }

        [HarmonyPatch]
        private static class HealthManagerBossHealthPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HealthManager), "Start", Type.EmptyTypes);
            }

            private static void Postfix(HealthManager __instance)
            {
                ScaleBossHealth(__instance);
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

            private static void Prefix(GameObject go, ref int damageAmount)
            {
                if (SaveData == null || go == null || damageAmount <= 0 ||
                    SaveData.WorldLevel <= 1)
                {
                    return;
                }

                HealthManager source = go.GetComponent<HealthManager>();
                if (source == null)
                {
                    source = go.GetComponentInParent<HealthManager>();
                }

                if (source != null)
                {
                    damageAmount = Mathf.Max(
                        1,
                        Mathf.RoundToInt(damageAmount * SaveData.WorldEnemyDamageMultiplier));
                }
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
                if (SaveData.LuckRewardBonus > 0f && __0.DamageDealt > 0 &&
                    __instance.hp <= __0.DamageDealt)
                {
                    PendingLuckGeoDrops.Add(__instance);
                }
                __state = true;
            }

            private static void Postfix(HealthManager __instance, bool __state)
            {
                if (__instance != null)
                {
                    PendingLuckGeoDrops.Remove(__instance);
                }

                if (__state && __instance != null && __instance.isDead && !IsGodhomeEncounter())
                {
                    AddExperience(GetEnemyExperience(__instance), __instance.transform.position);
                    AwardUniqueBossPoint(__instance);
                }
                if (__instance != null && __instance.isDead)
                {
                    EnemyMaxHealth.Remove(__instance);
                }
            }
        }

        [HarmonyPatch]
        private static class HealthManagerDiePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HealthManager), "Die");
            }

            private static void Prefix(HealthManager __instance)
            {
                if (__instance != null && PendingLuckGeoDrops.Remove(__instance) &&
                    SaveData != null)
                {
                    ScaleEnemyGeoDrops(__instance, SaveData.LuckRewardBonus);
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
        private static class InventoryMenuInputGuardPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(GameManager), "SetIsInventoryOpen", new[] { typeof(bool) });
            }

            private static bool Prefix(bool __0)
            {
                if (RpgMenu.IsStatsPageOpen)
                {
                    return false;
                }

                RpgMenu.SetInventoryMenuOpen(__0);
                return true;
            }

            private static void Postfix(bool __0)
            {
                if (!__0)
                {
                    RpgMenu.ShowMapZoneLevel(false);
                }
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

            private static void Postfix()
            {
                if (!RpgMenu.IsStatsPageOpen)
                {
                    RpgMenu.ShowMapZoneLevel(true);
                }
            }
        }

        [HarmonyPatch]
        private static class QuickMapClosePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(GameMap), "CloseQuickMap", Type.EmptyTypes);
            }

            private static void Postfix()
            {
                RpgMenu.ShowMapZoneLevel(false);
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
