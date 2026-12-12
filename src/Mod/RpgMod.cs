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
    public sealed partial class RpgMod : BaseUnityPlugin
    {
        internal const string PluginGuid = "hollowknight.rpg";
        private const string PluginName = "HollowKnightRPG";
        internal const string PluginVersion = "1.1.0";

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
        private static readonly PropertyInfo SaveSlotIndexProperty =
            typeof(SaveSlotButton).GetProperty("SaveSlotIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo SaveSlotCompletionTextField =
            typeof(SaveSlotButton).GetField("completionText", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly Dictionary<string, float> OriginalFocusDrains = new Dictionary<string, float>();
        private static readonly HashSet<string> DefeatedBossIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly FieldInfo MagnitudeMultiplierField =
            typeof(HitInstance).GetField("MagnitudeMultiplier", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static FieldInfo sceneManagerZoneField;
        private static Type sceneManagerZoneType;
        // En esta version del juego "sm" es una propiedad (no un campo); antes GetField("sm") devolvia null
        // y la zona se leia de PlayerData, que se actualiza tarde al cambiar de sala.
        private static readonly FieldInfo GameManagerSceneManagerField =
            typeof(GameManager).GetField("sm", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ??
            typeof(GameManager).GetField("<sm>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);

        private static RpgMod instance;
        private static PlayMakerFSM focusFsm;
        private static float nextStatSpendTime;
        private static bool warnedAboutFocusDrain;
        private static bool warnedAboutGeoDropFields;
        private static bool benchRestConfirmed;
        private static bool statsMenuWasOpen;
        private static bool damageValuesCompatibilityAttempted;
        private static int damageValuesChecks;
        private static float nextDamageValuesCompatibilityCheck;
        private static FieldInfo damageValuesHealthManagerField;
        private static FieldInfo damageValuesNumbersTextField;
        private static FieldInfo damageValuesBossHealthManagerField;
        private static FieldInfo damageValuesBossNumbersTextField;

        private Harmony harmony;
        private RpgMenu menu;
        internal static bool UseGameFonts;
        // Vida extra de enemigos por nivel de zona (0,02 = +2% por nivel). Se puede ajustar en el .cfg.
        internal static float EnemyHealthPerLevel = 0.015f;
        internal static float BossHealthPerLevel = 0.01875f;
        internal static float EnemyHealthBase = 0.15f;
        internal static float BossHealthBase = 0.75f;
        internal static bool ShowEnemyBars = true;
        internal static bool EnemyBarsAlwaysVisible;
        internal static bool ShowBossBars = true;
        internal static bool ShowDamageNumbers = true;
        internal static string KillCamMode = "Importantes";
        internal static bool KillCamRing;
        internal static bool ShowExperienceBar = true;
        internal static bool ShowExperienceOrbs = true;
        internal static Vector3 LastKillPosition;
        internal static float LastKillTime = -100f;
        private ConfigEntry<bool> useGameFontsConfig;
        private ConfigEntry<float> enemyHealthPerLevelConfig;
        private ConfigEntry<float> bossHealthPerLevelConfig;
        private ConfigEntry<float> enemyHealthBaseConfig;
        private ConfigEntry<float> bossHealthBaseConfig;
        private ConfigEntry<float> bossMaxHitConfig;
        private ConfigEntry<bool> enemyBarsConfig;
        private ConfigEntry<bool> enemyBarsAlwaysConfig;
        private ConfigEntry<bool> bossBarsConfig;
        private ConfigEntry<bool> damageNumbersConfig;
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

        internal static void LogInfo(string message)
        {
            if (instance != null)
            {
                instance.Logger.LogInfo(message);
            }
            else
            {
                Debug.Log(message);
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
            ApplyPatches();
            LogMissingGamePieces();

            GameObject menuObject = new GameObject("HollowKnightRPG Menu");
            UnityEngine.Object.DontDestroyOnLoad(menuObject);
            menu = menuObject.AddComponent<RpgMenu>();

            nextSaveTime = Time.unscaledTime + 10f;
            Logger.LogInfo("HollowKnightRPG loaded through BepInEx; no Hollow Knight Modding API is required.");
        }

        // Aplica cada parche por separado: si uno no encuentra su metodo en esta version del juego,
        // se avisa en el log y los demas siguen funcionando (antes uno roto podia tumbar todo el mod).
        private void ApplyPatches()
        {
            int applied = 0;
            List<string> failed = new List<string>();
            foreach (Type type in typeof(RpgMod).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0)
                {
                    continue;
                }

                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                    applied++;
                }
                catch (Exception exception)
                {
                    failed.Add(type.Name);
                    Logger.LogWarning("Parche " + type.Name + " no aplicado: " + exception.Message);
                }
            }

            Logger.LogInfo("Parches aplicados: " + applied + (failed.Count > 0 ? " | fallaron: " + string.Join(", ", failed.ToArray()) : "") + ".");
        }

        // Comprobacion al arrancar: piezas internas del juego que el mod busca por nombre y no encontro.
        // Si falta alguna, esa parte del mod no funciona en esta version del juego (antes fallaba en silencio).
        private void LogMissingGamePieces()
        {
            List<string> missing = new List<string>();
            foreach (FieldInfo field in typeof(RpgMod).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (typeof(MemberInfo).IsAssignableFrom(field.FieldType) && field.IsInitOnly && field.GetValue(null) == null)
                {
                    missing.Add(field.Name);
                }
            }

            if (missing.Count > 0)
            {
                Logger.LogWarning("Piezas del juego no encontradas (esas funciones no haran nada): " + string.Join(", ", missing.ToArray()));
            }
            else
            {
                Logger.LogInfo("Comprobacion del juego: todas las piezas internas encontradas.");
            }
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

            UpdateSlotBinding();
            PruneEnemies();
            UpdateUnexplainedDamage();
            UpdateBossGroups();
            UpdateAmbushes();
            UpdateColosseum();
            CheckMissedBossPoints();
            UpdateDreamers();
            UpdateCombo();
            UpdateFinalBosses();
        }

        private void OnApplicationQuit()
        {
            SaveProgress();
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
                DefeatedBossIds.Clear();
                DefeatedEliteIds.Clear();
                CompletedAmbushIds.Clear();
                AmbushWatches.Clear();
                Enemies.Clear();
                BossGroups.Clear();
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

            PayGeo(cost);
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

        // Sentado en el banco ahora mismo (sin el margen de "recien levantado" de IsAtBench).
        internal static bool IsSittingAtBench()
        {
            PlayerData playerData = PlayerData.instance;
            return playerData != null && AtBenchField != null && AtBenchField.FieldType == typeof(bool) &&
                (bool)AtBenchField.GetValue(playerData);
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
            // Antes se usaba AccessTools.TypeByName cada segundo: recorre todas las clases de todos los
            // ensamblados y provocaba un tiron cada segundo. Ahora solo se mira la lista de ensamblados
            // (barato), cada 5 s y solo durante el primer minuto; despues se deja de buscar.
            nextDamageValuesCompatibilityCheck = Time.unscaledTime + 5f;
            damageValuesChecks++;
            Assembly damageValues = FindLoadedAssembly("DamageValues");
            Type regularBarType = damageValues != null
                ? damageValues.GetType("DamageValues.HPBar.HPBarComponent", false)
                : null;
            Type bossBarType = damageValues != null
                ? damageValues.GetType("DamageValues.HPBar.BossHPBarComponent", false)
                : null;
            if (regularBarType == null || bossBarType == null)
            {
                if (damageValuesChecks >= 12)
                {
                    damageValuesCompatibilityAttempted = true;
                }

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

        private static Assembly FindLoadedAssembly(string name)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    if (string.Equals(assemblies[i].GetName().Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        return assemblies[i];
                    }
                }
                catch (Exception)
                {
                }
            }

            return null;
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
            EnemyInfo info = GetEnemyInfo(enemy);
            numbers.text = hpText + levelMarker + (info != null ? info.Level : GetCurrentEnemyLevel());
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
            RpgMenu.SpawnExperienceOrbs(enemyPosition, amount);
            RpgMenu.NotifyExperienceGained(amount);
            if (levelsGained > 0)
            {
                RpgMenu.ShowLevelUp(SaveData.Level, levelsGained);
                instance.Logger.LogInfo("Reached RPG level " + SaveData.Level + ".");
            }
        }

        // Primera victoria contra un jefe: 1 punto de estadistica y, si es principal, 1 punto de ascenso.
        internal static void GrantBossRewards(string bossId)
        {
            if (SaveData == null)
            {
                return;
            }

            bool main = !IsMinorBossId(bossId);
            if (main)
            {
                SaveData.AscensionPoints++;
            }

            int points = main ? MainBossPoints : MinorBossPoints;
            SaveData.StatPoints += points;
            instance.MarkProgressDirty();
            RpgMenu.ShowBonusPoints(points, main);
            LogInfo("Primera victoria contra " + bossId + ": +" + points + " punto(s)" + (main ? " y +1 de ascenso." : "."));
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

        // Segundos que tarda en curar 1 mascara con la concentracion SIN el mod (33 de alma).
        internal static float GetBaseFocusSeconds(bool quickFocus)
        {
            float drain;
            if (OriginalFocusDrains.TryGetValue(quickFocus ? "Time Per MP Drain CH" : "Time Per MP Drain UnCH", out drain) ||
                OriginalFocusDrains.TryGetValue("Time Per MP Drain", out drain))
            {
                return drain * 33f;
            }

            return quickFocus ? 0.594f : 0.891f;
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

            if (IsSpellHit(hit) && SaveData.SpellDamageBonus > 0f)
            {
                hit.DamageDealt = RoundDamage(hit.DamageDealt * (1f + SaveData.SpellDamageBonus));
            }
            else if ((hit.AttackType == AttackTypes.Nail ||
                      hit.AttackType == AttackTypes.NailBeam) &&
                     SaveData.PowerDamageBonus > 0f)
            {
                hit.DamageDealt = RoundDamage(hit.DamageDealt * (1f + SaveData.PowerDamageBonus));
            }

            if (hit.DamageDealt > 0)
            {
                hit.DamageDealt = RoundDamage(hit.DamageDealt * SaveData.WorldEnemyDamageReduction);
            }

            ScaleKnockback(ref hit, 1f + SaveData.PowerKnockbackBonus);
        }

        // Redondeo probabilistico: 5 * 1.1 = 5.5 da 6 la mitad de las veces y 5 la otra mitad,
        // asi cada punto de estadistica cuenta en promedio aunque el dano sea entero.
        internal static int RoundDamage(float value)
        {
            int whole = Mathf.FloorToInt(value);
            if (UnityEngine.Random.value < value - whole)
            {
                whole++;
            }

            return Mathf.Max(1, whole);
        }

        internal static void ReduceSoulCost(PlayerData playerData, ref int amount)
        {
            if (playerData != PlayerData.instance || amount <= 1 || SaveData == null ||
                (SaveData.SoulCostReduction <= 0f && SpellCostMilestoneDiscount(amount) == 0))
            {
                return;
            }

            int discount = Mathf.Min(amount - 1, Mathf.FloorToInt(amount * SaveData.SoulCostReduction) +
                SpellCostMilestoneDiscount(amount));
            amount -= discount;
        }

        internal static void Regenerate(HeroController hero)
        {
            if (hero == null || SaveData.Vitality <= 0 || PlayerData.instance == null)
            {
                return;
            }

            if (hero.gameObject.activeInHierarchy && Time.time >= instance.nextRegeneration &&
                PlayerData.instance.health > 0 &&
                PlayerData.instance.health < PlayerData.instance.CurrentMaxHealth)
            {
                HealWithoutPerks(hero, 1);
                instance.nextRegeneration = Time.time + SaveData.RegenerationInterval;
            }
        }

        private void BindProgression()
        {
            Config.SaveOnConfigSet = false;
            useGameFontsConfig = Config.Bind(
                "Interface",
                "UseGameFonts",
                false,
                "Usar las fuentes TextMeshPro del juego. Desactivado por defecto porque en algunas versiones les faltan letras (M, N, %). Si es false se usa Perpetua.ttf junto al DLL o, si no existe, Georgia.\nEN: Use the game's TextMeshPro fonts. Off by default because some versions miss letters (M, N, %). If false, Perpetua.ttf next to the DLL is used or, if missing, Georgia.");
            UseGameFonts = useGameFontsConfig.Value;
            // Claves nuevas en la version 0.0.7 para que se usen los valores del balance nuevo
            // aunque el .cfg ya tenga los valores antiguos.
            // Claves nuevas en la version 0.0.26 (vida = original x (1 + base + nivel x por nivel)).
            // Las antiguas EnemyHealthBonusPerLevel / BossHealthBonusPerLevel ya no se usan.
            enemyHealthBaseConfig = Config.Bind(
                "Balance",
                "EnemyHealthBase",
                0.15f,
                new ConfigDescription(
                    "Vida extra fija de los enemigos normales (0.15 = +15%), se suma al bono por nivel. Se aplica reduciendo el dano que reciben, asi las fases de los jefes no se rompen.\nEN: Flat extra health for normal enemies (0.15 = +15%), added to the per-level bonus. Applied by reducing the damage they take, so boss phases do not break.",
                    new AcceptableValueRange<float>(0f, 3f)));
            enemyHealthPerLevelConfig = Config.Bind(
                "Balance",
                "EnemyHealthPerLevel",
                0.015f,
                new ConfigDescription(
                    "Vida extra de los enemigos normales por nivel de zona (0.015 = +1,5% por nivel).\nEN: Extra health for normal enemies per zone level (0.015 = +1.5% per level).",
                    new AcceptableValueRange<float>(0f, 0.2f)));
            bossHealthBaseConfig = Config.Bind(
                "Balance",
                "BossHealthBase",
                0.75f,
                new ConfigDescription(
                    "Vida extra fija de los jefes (0.75 = +75%), se suma al bono por nivel.\nEN: Flat extra health for bosses (0.75 = +75%), added to the per-level bonus.",
                    new AcceptableValueRange<float>(0f, 3f)));
            bossHealthPerLevelConfig = Config.Bind(
                "Balance",
                "BossHealthPerLevel",
                0.01875f,
                new ConfigDescription(
                    "Vida extra de los jefes por nivel de zona (0.01875 = +1,875% por nivel). Hornet en el Sendero Verde (nivel 7): 225 x 1,88 = 423.\nEN: Extra health for bosses per zone level (0.01875 = +1.875% per level). Hornet in Greenpath (level 7): 225 x 1.88 = 423.",
                    new AcceptableValueRange<float>(0f, 0.2f)));
            bossMaxHitConfig = Config.Bind(
                "Balance",
                "BossMaxHitFraction",
                0.15f,
                new ConfigDescription(
                    "Un solo golpe del jugador no puede quitar mas de esta fraccion de la vida de un jefe (0.15 = 15%, minimo unos 7 golpes). 0 desactiva el tope.\nEN: A single player hit cannot remove more than this fraction of a boss's health (0.15 = 15%, at least about 7 hits). 0 disables the cap.",
                    new AcceptableValueRange<float>(0f, 1f)));
            enemyBarsConfig = Config.Bind(
                "HealthBars",
                "ShowEnemyHealthBars",
                true,
                "Mostrar la barra de vida y el nivel sobre los enemigos normales.\nEN: Show the health bar and level above normal enemies.");
            enemyBarsAlwaysConfig = Config.Bind(
                "HealthBars",
                "EnemyBarsAlwaysVisible",
                false,
                "Si es true, la barra de los enemigos normales se ve siempre que esten en pantalla; si es false, solo despues de golpearlos.\nEN: If true, normal enemy bars are always shown while on screen; if false, only after hitting them.");
            bossBarsConfig = Config.Bind(
                "HealthBars",
                "ShowBossHealthBars",
                true,
                "Mostrar la barra de vida de los jefes con su nivel en la parte inferior de la pantalla.\nEN: Show the boss health bar with its level at the bottom of the screen.");
            damageNumbersConfig = Config.Bind(
                "HealthBars",
                "ShowDamageNumbers",
                true,
                "Mostrar numeros de dano flotantes sobre los enemigos (crema: aguijon y amuletos; azul: hechizos; gris: otras fuentes).\nEN: Show floating damage numbers over enemies (cream: nail and charms; blue: spells; grey: other sources; combo hits use the combo counter colour).");
            ShowDamageNumbers = damageNumbersConfig.Value;
            ConfigEntry<string> killCamConfig = Config.Bind(
                "Efectos",
                "CamaraLentaAlDerrotar",
                "Importantes",
                new ConfigDescription(
                    "Camara lenta y efecto del golpe final. Importantes = jefes, enemigos de elite y el ultimo enemigo de cada emboscada; Jefes = solo jefes; Pruebas = cualquier enemigo; Desactivado = nunca.\nEN: Slow motion and final-hit effect. Importantes = bosses, elite enemies and the last enemy of each ambush; Jefes = bosses only; Pruebas = any enemy; Desactivado = never.",
                    new AcceptableValueList<string>("Importantes", "Jefes", "Pruebas", "Desactivado")));
            // 0.0.40: el modo de prueba pasa a "Importantes" una vez (lo pedido tras probarlo).
            ConfigEntry<int> effectsVersion = Config.Bind("Efectos", "EfectosVersion", 0, "Uso interno.");
            if (effectsVersion.Value < 40)
            {
                if (killCamConfig.Value == "Pruebas")
                {
                    killCamConfig.Value = "Importantes";
                }

                effectsVersion.Value = 40;
                Config.Save();
            }

            KillCamMode = killCamConfig.Value;
            // 0.0.89: solo el anillo que se expande es opcional (se veia raro al agrandarse); el resto se dibuja.
            // 0.0.90: lo que no gustaba eran los rayos en abanico (ahora son dos tajos); el anillo vuelve.
            Config.Remove(new ConfigDefinition("Efectos", "TexturaCamaraLenta"));
            Config.Remove(new ConfigDefinition("Efectos", "AnilloCamaraLenta"));
            KillCamRing = Config.Bind(
                "Efectos",
                "OndaCamaraLenta",
                true,
                "Dibujar la onda (anillo) que se expande desde el enemigo en la camara lenta.\nEN: Draw the expanding ring from the enemy during slow motion.").Value;
            ShowExperienceBar = Config.Bind(
                "Efectos",
                "BarraDeExperiencia",
                true,
                "Barra de experiencia abajo en el centro que aparece y se llena cada vez que ganas EXP (experimental).\nEN: Experience bar at the bottom centre that appears and fills each time you gain EXP (experimental).").Value;
            ShowExperienceOrbs = Config.Bind(
                "Efectos",
                "OrbesDeExperiencia",
                true,
                "Al derrotar un enemigo salen orbes blancos de experiencia que vuelan hacia el Caballero.\nEN: Defeated enemies release white experience orbs that fly to the Knight.").Value;
            CombosEnabled = Config.Bind(
                "Combo",
                "Activar",
                true,
                "Contador de combo: cada 10 golpes seguidos sin recibir daño, +10% de daño y +10% de EXP de enemigos (hasta 50 golpes).\nEN: Combo counter: every 10 hits in a row without taking damage, +10% damage and +10% enemy EXP (up to 50 hits).").Value;
            // 0.0.32: al quitar el dano extra de los enemigos, la vida de los jefes por nivel sube de 1% a 2,5%.
            // Si el .cfg conserva el valor anterior por defecto, se actualiza una vez.
            ConfigEntry<int> balanceVersion = Config.Bind("Balance", "BalanceVersion", 0,
                "Uso interno: version del balance aplicada a este archivo.");
            if (balanceVersion.Value < 32)
            {
                if (Mathf.Abs(bossHealthPerLevelConfig.Value - 0.01f) < 0.0001f)
                {
                    bossHealthPerLevelConfig.Value = 0.025f;
                }

                balanceVersion.Value = 32;
                Config.Save();
            }

            // 0.0.51: el aumento de vida de enemigos y jefes baja un 25%. Solo cambia los valores que siguen
            // en su valor por defecto anterior (si los cambiaste a mano, se respetan).
            if (balanceVersion.Value < 51)
            {
                MigrateDefault(enemyHealthBaseConfig, 0.2f, 0.15f);
                MigrateDefault(enemyHealthPerLevelConfig, 0.02f, 0.015f);
                MigrateDefault(bossHealthBaseConfig, 1f, 0.75f);
                MigrateDefault(bossHealthPerLevelConfig, 0.025f, 0.01875f);
                balanceVersion.Value = 51;
                Config.Save();
            }

            EnemyHealthPerLevel = enemyHealthPerLevelConfig.Value;
            EnemyHealthBase = enemyHealthBaseConfig.Value;
            BossHealthBase = bossHealthBaseConfig.Value;
            BossHealthPerLevel = bossHealthPerLevelConfig.Value;
            BossMaxHitFraction = bossMaxHitConfig.Value;
            ShowEnemyBars = enemyBarsConfig.Value;
            EnemyBarsAlwaysVisible = enemyBarsAlwaysConfig.Value;
            ShowBossBars = bossBarsConfig.Value;
            // El progreso RPG ya no vive aqui: cada partida tiene su archivo (RpgMod.Slots.cs).
            UseBlankProgress();
        }

        private static void MigrateDefault(ConfigEntry<float> entry, float oldDefault, float newDefault)
        {
            if (Mathf.Abs(entry.Value - oldDefault) < 0.0001f)
            {
                entry.Value = newDefault;
            }
        }

        private void MarkProgressDirty()
        {
            progressDirty = true;
        }

        private void SaveProgress()
        {
            if (!progressDirty || SaveData == null || slotFile == null)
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
            talentsConfig.Value = string.Empty;
            skillsConfig.Value = FormatSkills(SaveData.Skills);
            List<string> seen = new List<string>(SaveData.SeenMilestones);
            seen.Sort(StringComparer.Ordinal);
            seenMilestonesConfig.Value = string.Join(";", seen.ToArray());
            respecConfig.Value = SaveData.RespecCount;
            SaveRewards();
            slotFile.Save();
            SlotLevelCache[currentSlot] = SaveData.Level;

            progressDirty = false;
            nextSaveTime = Time.unscaledTime + 10f;
        }

        // 0.0.87: tambien por el objeto que golpea; las piezas del Salto desolador y de los Espectros pueden
        // llegar con otro tipo de ataque.
        private static readonly string[] SpellPieceNames = { "Q Slam", "Q Fall", "Q Mega", "Q Trail", "Q Pillar", "Scr Heads", "Scream", "Fireball", "Shade Soul" };

        internal static bool IsSpellHit(HitInstance hit)
        {
            if (IsSpell(hit.AttackType.ToString()))
            {
                return true;
            }

            for (Transform node = hit.Source != null ? hit.Source.transform : null; node != null; node = node.parent)
            {
                for (int i = 0; i < SpellPieceNames.Length; i++)
                {
                    if (node.name.IndexOf(SpellPieceNames[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsSpell(string attackType)
        {
            return attackType.IndexOf("spell", StringComparison.OrdinalIgnoreCase) >= 0 ||
                attackType.IndexOf("fireball", StringComparison.OrdinalIgnoreCase) >= 0 ||
                attackType.IndexOf("scream", StringComparison.OrdinalIgnoreCase) >= 0 ||
                attackType.IndexOf("quake", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Zona de la escena cargada. SceneManager.mapZone se rellena antes que PlayerData.mapZone,
        // asi los enemigos que se crean al entrar en una sala usan la zona correcta.
        internal static GlobalEnums.MapZone GetSceneMapZone()
        {
            GameManager gameManager = GameManager.instance;
            if (gameManager != null && GameManagerSceneManagerField != null)
            {
                try
                {
                    object sceneManager = GameManagerSceneManagerField.GetValue(gameManager);
                    if (sceneManager != null)
                    {
                        Type sceneManagerType = sceneManager.GetType();
                        if (sceneManagerZoneType != sceneManagerType)
                        {
                            sceneManagerZoneType = sceneManagerType;
                            sceneManagerZoneField = sceneManagerType.GetField(
                                "mapZone",
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        }

                        FieldInfo zoneField = sceneManagerZoneField;
                        if (zoneField != null && zoneField.FieldType == typeof(GlobalEnums.MapZone))
                        {
                            GlobalEnums.MapZone zone = (GlobalEnums.MapZone)zoneField.GetValue(sceneManager);
                            if (zone != GlobalEnums.MapZone.NONE)
                            {
                                return zone;
                            }
                        }
                    }
                }
                catch (Exception)
                {
                }
            }

            PlayerData playerData = PlayerData.instance;
            return playerData != null ? playerData.mapZone : GlobalEnums.MapZone.NONE;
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

        // Rango de una zona del mapa sin tener en cuenta la sala actual (para las insignias del mapa).
        internal static ZoneLevelRange GetAreaRange(GlobalEnums.MapZone zone)
        {
            PlayerData playerData = PlayerData.instance;
            return ZoneLevels.GetRange(
                zone,
                string.Empty,
                playerData != null && playerData.crossroadsInfected);
        }

        // Nivel fijo de una zona del mapa (para los rombos del mapa).
        internal static int GetAreaLevel(GlobalEnums.MapZone zone, bool highest)
        {
            PlayerData playerData = PlayerData.instance;
            return ZoneLevels.GetFixedLevel(zone, string.Empty, playerData != null && playerData.crossroadsInfected);
        }

        // Cruces infectados: los activan las Alas de Monarca o matar a un Soñador.
        private static bool CrossroadsInfected()
        {
            PlayerData playerData = PlayerData.instance;
            return playerData != null && playerData.crossroadsInfected;
        }

        internal static string GetAreaLevelText(GlobalEnums.MapZone zone)
        {
            PlayerData playerData = PlayerData.instance;
            return ZoneLevels.GetAreaLevelText(zone, playerData != null && playerData.crossroadsInfected);
        }

        internal static int GetCurrentZoneLevel()
        {
            GameManager gameManager = GameManager.instance;
            string sceneName = gameManager != null ? gameManager.sceneName : string.Empty;
            UnityEngine.SceneManagement.Scene scene =
                UnityEngine.SceneManagement.SceneManager.GetSceneByName(sceneName);
            return GetLevelForScene(scene, sceneName);
        }

        // Zona de cada escena leida de su propio "_SceneManager" (guardada por nombre de escena).
        // Antes se usaba la zona del GameManager, que al entrar en una sala a veces seguia siendo la de la sala
        // anterior: los enemigos de Cruces Olvidados salian con el nivel del Sendero Verde o del Montículo.
        private static readonly Dictionary<string, GlobalEnums.MapZone> SceneZones =
            new Dictionary<string, GlobalEnums.MapZone>(StringComparer.OrdinalIgnoreCase);

        internal static GlobalEnums.MapZone GetZoneForScene(UnityEngine.SceneManagement.Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.name))
            {
                return GlobalEnums.MapZone.NONE;
            }

            GlobalEnums.MapZone cached;
            if (SceneZones.TryGetValue(scene.name, out cached))
            {
                return cached;
            }

            GlobalEnums.MapZone zone = GlobalEnums.MapZone.NONE;
            try
            {
                Type managerType = typeof(global::SceneManager);
                if (managerType != null && typeof(Component).IsAssignableFrom(managerType))
                {
                    GameObject[] roots = scene.GetRootGameObjects();
                    for (int i = 0; i < roots.Length && zone == GlobalEnums.MapZone.NONE; i++)
                    {
                        Component manager = roots[i].GetComponentInChildren(managerType, true);
                        if (manager == null)
                        {
                            continue;
                        }

                        FieldInfo zoneField = managerType.GetField(
                            "mapZone", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (zoneField != null && zoneField.FieldType == typeof(GlobalEnums.MapZone))
                        {
                            zone = (GlobalEnums.MapZone)zoneField.GetValue(manager);
                        }
                    }
                }
            }
            catch (Exception)
            {
                zone = GlobalEnums.MapZone.NONE;
            }

            if (zone != GlobalEnums.MapZone.NONE)
            {
                SceneZones[scene.name] = zone;
            }

            return zone;
        }

        private static int GetLevelForScene(UnityEngine.SceneManagement.Scene scene, string sceneName)
        {
            GlobalEnums.MapZone zone = GetZoneForScene(scene);
            if (zone == GlobalEnums.MapZone.NONE)
            {
                zone = GetSceneMapZone();
            }

            return ZoneLevels.GetFixedLevel(zone, sceneName, CrossroadsInfected());
        }

        internal static GlobalEnums.MapZone GetEnemyZone(HealthManager enemy)
        {
            GlobalEnums.MapZone zone = enemy != null ? GetZoneForScene(enemy.gameObject.scene) : GlobalEnums.MapZone.NONE;
            return zone != GlobalEnums.MapZone.NONE ? zone : GetSceneMapZone();
        }

        internal static int GetEnemyLevel(HealthManager enemy)
        {
            string sceneName = enemy != null ? enemy.gameObject.scene.name : null;
            if (string.IsNullOrEmpty(sceneName))
            {
                GameManager gameManager = GameManager.instance;
                sceneName = gameManager != null ? gameManager.sceneName : string.Empty;
            }

            int level = ZoneLevels.GetFixedLevel(GetEnemyZone(enemy), sceneName, CrossroadsInfected());

            // 0.1.19: los guerreros de los sueños solo se pueden pelear con el Aguijón Onírico (Tierras de Reposo):
            // los de zonas de nivel mas bajo (Sin Ojos, Anciano Hu, Xero) suben a nivel 20.
            if (enemy != null && enemy.gameObject.name.StartsWith("Ghost Warrior", StringComparison.OrdinalIgnoreCase) &&
                !IsGodhomeEncounter())
            {
                level = Mathf.Max(level, DreamWarriorMinLevel);
            }

            // 0.1.30: los familiares de Grimm solo aparecen con la Linterna de las Pesadillas encendida, que necesita
            // el Aguijón Onírico: aprendiz al menos 20, maestro 25 y de pesadilla 30.
            if (enemy != null && enemy.gameObject.name.StartsWith("Flamebearer", StringComparison.OrdinalIgnoreCase))
            {
                string flame = enemy.gameObject.name;
                int floor = flame.IndexOf("Large", StringComparison.OrdinalIgnoreCase) >= 0 ? 30 :
                    flame.IndexOf("Med", StringComparison.OrdinalIgnoreCase) >= 0 ? 25 : DreamWarriorMinLevel;
                level = Mathf.Max(level, floor);
            }

            return level;
        }

        internal const int DreamWarriorMinLevel = 20;

        internal static ZoneLevelRange GetCurrentMapZoneRange()
        {
            return GetMapZoneRange(GetSceneMapZone());
        }

        private static int GetCurrentEnemyLevel()
        {
            PlayerData playerData = PlayerData.instance;
            GameManager gameManager = GameManager.instance;
            return ZoneLevels.GetEnemyLevel(
                SaveData,
                GetSceneMapZone(),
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
            return (sceneName.IndexOf("GG_", StringComparison.OrdinalIgnoreCase) >= 0 && !ZoneLevels.IsWorldGgScene(sceneName)) ||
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
            return unlockScene != null || hasGodfinderIcon || GetKnownBossId(enemy) != null || IsBossSceneBoss(enemy);
        }

        // 0.1.39: en el Hogar de los Dioses y los Panteones, BossSceneController guarda la lista de jefes de la sala
        // (campo "bosses"). Asi se reconocen como jefes el Rey Vengamosca, el Guerrero de Almas, Oro y Mato, etc.
        private static readonly FieldInfo BossSceneBossesField = AccessTools.Field(typeof(BossSceneController), "bosses");

        // 0.1.48: los otros jefes de la sala del Hogar de los Dioses (p. ej. los dos Reyes Vengamosca del Panteon de
        // Hallownest), con vida y que no son partes del jefe dado.
        private static List<HealthManager> OtherSceneBosses(HealthManager boss)
        {
            List<HealthManager> result = new List<HealthManager>();
            BossSceneController controller = BossSceneController.Instance;
            HealthManager[] bosses = controller != null && BossSceneBossesField != null
                ? BossSceneBossesField.GetValue(controller) as HealthManager[]
                : null;
            if (bosses == null || boss == null)
            {
                return result;
            }

            for (int i = 0; i < bosses.Length; i++)
            {
                HealthManager other = bosses[i];
                if (other != null && other != boss && other.hp > 0 && !result.Contains(other) &&
                    !other.transform.IsChildOf(boss.transform) && !boss.transform.IsChildOf(other.transform))
                {
                    result.Add(other);
                }
            }

            return result;
        }

        private static bool IsBossSceneBoss(HealthManager enemy)
        {
            BossSceneController controller = BossSceneController.Instance;
            if (controller == null || BossSceneBossesField == null || enemy == null)
            {
                return false;
            }

            HealthManager[] bosses = BossSceneBossesField.GetValue(controller) as HealthManager[];
            if (bosses == null)
            {
                return false;
            }

            for (int i = 0; i < bosses.Length; i++)
            {
                if (bosses[i] == enemy)
                {
                    return true;
                }
            }

            return false;
        }

        // Jefes que en el mundo no traen su escena de Godhome ni el icono del Buscador de Dioses
        // (los Señores Mantis, por ejemplo, desbloquean su estatua con un dato de la partida).
        // Se reconocen por el nombre de su objeto y usan el mismo identificador GG_ que tendrian en Godhome.
        private static readonly string[][] KnownBosses =
        {
            new[] { "Mantis Traitor Lord", "GG_Traitor_Lord" },
            new[] { "Mantis Lord", "GG_Mantis_Lords" },
            new[] { "Black Knight", "GG_Watcher_Knights" },
            new[] { "Mega Jellyfish", "GG_Uumuu" },
            new[] { "Dung Defender", "GG_Dung_Defender" },
            new[] { "White Defender", "GG_White_Defender" },
            new[] { "Mage Lord", "GG_Soul_Master" },
            // 0.1.9: jefes de sueño (versiones oniricas) que en el mundo no traen su escena de Godhome.
            new[] { "Dream Mage Lord", "GG_Soul_Tyrant" },
            new[] { "False Knight Dream", "GG_Failed_Champion" },
            new[] { "Infected Knight", "GG_Broken_Vessel" },
            new[] { "Lost Kin", "GG_Lost_Kin" },
            new[] { "Hive Knight", "GG_Hive_Knight" },
            new[] { "Mimic Spider", "GG_Nosk" },
            new[] { "Hornet Boss 2", "GG_Hornet_2" },
            new[] { "Jar Collector", "GG_Collector" },
            new[] { "Fluke Mother", "GG_Flukemarm" },
            new[] { "Grey Prince", "GG_Grey_Prince_Zote" },
            new[] { "Nightmare Grimm", "GG_Grimm_Nightmare" },
            new[] { "Grimm Boss", "GG_Grimm" },
            new[] { "Hollow Knight Boss", "GG_Hollow_Knight" },
            new[] { "Radiance", "GG_Radiance" },
            // 0.1.38: jefes que solo estan en el Hogar de los Dioses (por si su sala no trae la escena de jefe).
            new[] { "Absolute Radiance", "GG_Radiance" },
            new[] { "HK Prime", "GG_Hollow_Knight" },
            new[] { "Sly Boss", "GG_Sly" },
            new[] { "Sheo Boss", "GG_Painter" },
            // 0.1.40: Oro y Mato (Hermanos Maestros del Aguijon). Nombres exactos del objeto en el juego.
            new[] { "Oro", "GG_Nailmasters" },
            new[] { "Mato", "GG_Nailmasters" }
        };

        private static string GetKnownBossId(HealthManager enemy)
        {
            string name = enemy != null ? enemy.gameObject.name : null;
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            for (int i = 0; i < KnownBosses.Length; i++)
            {
                if (name.StartsWith(KnownBosses[i][0], StringComparison.OrdinalIgnoreCase))
                {
                    return KnownBosses[i][1];
                }
            }

            return null;
        }

        // Partidas en las que un jefe de la lista ya se vencio con una version que no lo reconocia:
        // se da su punto al ver el dato de la partida (solo los que el juego guarda de forma fiable).
        private static readonly string[][] VanillaBossFlags =
        {
            new[] { "defeatedMantisLords", "GG_Mantis_Lords" },
            new[] { "mageLordDefeated", "GG_Soul_Master" },
            // 0.0.86: datos del diario del cazador ("derrotado") como respaldo por si la pelea no lo detecto.
            new[] { "killedMimicSpider", "GG_Nosk" },
            new[] { "killedMegaJellyfish", "GG_Uumuu" },
            new[] { "killedDungDefender", "GG_Dung_Defender" },
            new[] { "killedJarCollector", "GG_Collector" },
            new[] { "killedFlukeMother", "GG_Flukemarm" },
            new[] { "killedHiveKnight", "GG_Hive_Knight" },
            new[] { "killedTraitorLord", "GG_Traitor_Lord" },
            new[] { "killedInfectedKnight", "GG_Broken_Vessel" },
            new[] { "killedWhiteDefender", "GG_White_Defender" },
            // 0.1.9: jefes de sueño.
            new[] { "mageLordDreamDefeated", "GG_Soul_Tyrant" },
            new[] { "falseKnightDreamDefeated", "GG_Failed_Champion" },
            new[] { "infectedKnightDreamDefeated", "GG_Lost_Kin" }
        };

        private static float nextMissedBossCheck;

        private static void CheckMissedBossPoints()
        {
            float now = Time.unscaledTime;
            if (now < nextMissedBossCheck || SaveData == null || PlayerData.instance == null || IsGodhomeEncounter())
            {
                return;
            }

            nextMissedBossCheck = now + 5f;
            GameManager gameManager = GameManager.instance;
            if (gameManager == null || gameManager.gameState != GlobalEnums.GameState.PLAYING)
            {
                return;
            }

            RecheckSingleEnemyAmbushes();

            for (int i = 0; i < VanillaBossFlags.Length; i++)
            {
                string bossId = VanillaBossFlags[i][1];
                if (DefeatedBossIds.Contains(bossId))
                {
                    continue;
                }

                FieldInfo flag = typeof(PlayerData).GetField(VanillaBossFlags[i][0], BindingFlags.Instance | BindingFlags.Public);
                if (flag == null || flag.FieldType != typeof(bool) || !(bool)flag.GetValue(PlayerData.instance))
                {
                    continue;
                }

                DefeatedBossIds.Add(bossId);
                GrantBossRewards(bossId);
            }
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

            string knownId = GetKnownBossId(enemy);
            if (knownId != null)
            {
                return knownId;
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
            // 0.0.85: en las pruebas del Coliseo el punto lo da la prueba entera, no su jefe.
            if (SaveData == null || IsGodhomeEncounter() || !IsBossEnemy(enemy) ||
                DefeatedBossIds.Count >= 60 || IsColosseumTrialScene(CurrentSceneName()))
            {
                return;
            }

            string bossId = GetBossId(enemy);
            if (string.IsNullOrEmpty(bossId) || !DefeatedBossIds.Add(bossId))
            {
                return;
            }

            GrantBossRewards(bossId);
        }

        private static void ScaleEnemyGeoDrops(HealthManager enemy, float bonus)
        {
            if (!IsGeoDropFieldValid(SmallGeoDropsField) ||
                !IsGeoDropFieldValid(MediumGeoDropsField) ||
                !IsGeoDropFieldValid(LargeGeoDropsField))
            {
                if (!warnedAboutGeoDropFields && instance != null)
                {
                    instance.Logger.LogWarning("Enemy Geo drop fields were not found; Codicia has no effect.");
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
            FieldInfo field = MagnitudeMultiplierField;

            if (field != null && field.FieldType == typeof(float))
            {
                object boxedHit = hit;
                float value = (float)field.GetValue(boxedHit);
                field.SetValue(boxedHit, value * multiplier);
                hit = (HitInstance)boxedHit;
            }
        }

        private static bool HasTransition(Fsm fsm, FsmEvent fsmEvent)
        {
            if (fsm == null || fsmEvent == null || fsm.ActiveState == null)
            {
                return true;
            }

            FsmTransition[] transitions = fsm.ActiveState.Transitions;
            for (int i = 0; transitions != null && i < transitions.Length; i++)
            {
                if (transitions[i] != null && transitions[i].EventName == fsmEvent.Name)
                {
                    return true;
                }
            }

            FsmTransition[] globals = fsm.GlobalTransitions;
            for (int i = 0; globals != null && i < globals.Length; i++)
            {
                if (globals[i] != null && globals[i].EventName == fsmEvent.Name)
                {
                    return true;
                }
            }

            return false;
        }

        [HarmonyPatch]
        private static class PaneRightListenerPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(
                    typeof(HutongGames.PlayMaker.Actions.ListenForPaneRight), "OnUpdate");
            }

            private static bool Prefix(HutongGames.PlayMaker.Actions.ListenForPaneRight __instance)
            {
                if (RpgMenu.IsStatsPageOpen)
                {
                    return false;
                }

                // 0.1.61: pestaña RPG entre la ultima pestaña y el Mapa.
                if (RpgMenu.TryInterceptPane(__instance.Fsm, __instance.wasPressed, true))
                {
                    return false;
                }

                RpgMenu.NotePaneListener(true, HasTransition(__instance.Fsm, __instance.wasPressed));
                return true;
            }
        }

        [HarmonyPatch]
        private static class PaneLeftListenerPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(
                    typeof(HutongGames.PlayMaker.Actions.ListenForPaneLeft), "OnUpdate");
            }

            private static bool Prefix(HutongGames.PlayMaker.Actions.ListenForPaneLeft __instance)
            {
                if (RpgMenu.IsStatsPageOpen)
                {
                    return false;
                }

                if (RpgMenu.TryInterceptPane(__instance.Fsm, __instance.wasPressed, false))
                {
                    return false;
                }

                RpgMenu.NotePaneListener(false, true);
                return true;
            }
        }

        // 0.1.77: sin sonidos del inventario mientras el juego pasa a Amuletos por debajo de la pestaña RPG.
        [HarmonyPatch]
        private static class MuteInventoryAudioPatch
        {
            private static readonly string[] AudioActions =
            {
                "AudioPlayV2", "AudioPlayerOneShot", "AudioPlayerOneShotSingle", "AudioPlayerOneShotSingleV2",
                "AudioPlayRandom", "AudioPlayRandomSingle", "AudioPlay", "AudioPlaySimple", "AudioPlayInState",
                "PlaySound", "PlayRandomSound",
            };

            private static IEnumerable<MethodBase> TargetMethods()
            {
                for (int i = 0; i < AudioActions.Length; i++)
                {
                    Type type = AccessTools.TypeByName("HutongGames.PlayMaker.Actions." + AudioActions[i]);
                    MethodInfo enter = type != null ? AccessTools.DeclaredMethod(type, "OnEnter") : null;
                    if (enter != null)
                    {
                        yield return enter;
                    }
                }
            }

            private static bool Prefix(FsmStateAction __instance)
            {
                if (!RpgMenu.ShouldMuteInventoryAction(__instance))
                {
                    return true;
                }

                __instance.Finish();
                return false;
            }
        }

        // 0.1.70: cambiar de pestaña con las flechas del borde (la pestaña manda su evento a "Inventory Control").
        [HarmonyPatch(typeof(Fsm), "ProcessEvent")]
        private static class InventoryPaneEventPatch
        {
            private static bool Prefix(Fsm __instance, FsmEvent __0, FsmEventData __1)
            {
                return RpgMenu.FilterInventoryEvent(__instance, __0, __1);
            }
        }

        // Mientras la pestaña de estadisticas esta abierta, el inventario y los menus
        // del juego no reciben la entrada (cursor, aceptar, cancelar, cambio de panel...).
        [HarmonyPatch]
        private static class BlockGameInputListenersPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                List<MethodBase> targets = new List<MethodBase>();
                Type[] types;
                try
                {
                    types = typeof(HutongGames.PlayMaker.Actions.ListenForPaneRight).Assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    types = exception.Types;
                }

                for (int i = 0; i < types.Length; i++)
                {
                    Type type = types[i];
                    if (type == null ||
                        type.Namespace != "HutongGames.PlayMaker.Actions" ||
                        !type.Name.StartsWith("ListenFor", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    MethodInfo update = type.GetMethod(
                        "OnUpdate",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                        BindingFlags.DeclaredOnly);
                    if (update != null)
                    {
                        targets.Add(update);
                    }
                }

                return targets;
            }

            private static bool Prefix(MethodBase __originalMethod)
            {
                // 0.1.87: solo con el inventario abierto. Si por algo (un teletransporte, un cambio de sala con el
                // inventario abierto...) quedara marcada la pestaña RPG o el menu del mod, nunca se bloquean las
                // acciones del juego fuera del inventario (bancos, NPC, hechizos...).
                if (!RpgMenu.IsInventoryMenuOpen && !RpgMenu.IsStatsPageOpen)
                {
                    return true;
                }

                // 0.1.66: tambien el frame en que se cierra (si no, el mismo ESC cerraba ademas el inventario).
                if (RpgMenu.IsStatsPageOpen || RpgMenu.StatsJustClosed)
                {
                    return false;
                }

                // 0.1.61: con la pestaña RPG puesta, el inventario de debajo no recibe el cursor ni aceptar; cerrar
                // el inventario si (la pestaña se quita sola).
                if (RpgMenu.IsRpgPaneOpen && __originalMethod != null)
                {
                    // 0.1.76: mientras la pestaña RPG se desliza, tampoco se puede cerrar el inventario (como en el
                    // juego durante su deslizamiento; antes se cerraba y los botones se quedaban un momento).
                    if (RpgMenu.IsRpgPaneAnimating || !RpgMenu.InventoryControlOpened)
                    {
                        return false;
                    }

                    string type = __originalMethod.DeclaringType != null ? __originalMethod.DeclaringType.Name : string.Empty;
                    // 0.1.64: cerrar con ESC / B es ListenForMenuCancel.
                    return type == "ListenForInventory" || type == "ListenForMenuCancel" || type == "ListenForQuickMap";
                }

                return true;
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
        private static class HealthManagerBossHealthPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HealthManager), "Start", Type.EmptyTypes);
            }

            private static void Postfix(HealthManager __instance)
            {
                RegisterEnemy(__instance);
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
                UpdateHeroPerks(__instance);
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

            // 0.0.32: el mod ya NO cambia el dano que hacen los enemigos. Antes el nivel del mundo sumaba un +2%
            // por nivel, pero como el dano se cuenta en mascaras enteras eso se convertia en golpes que, de vez
            // en cuando, quitaban el doble. Ahora cada golpe quita exactamente lo mismo que en el juego original.
            private static void Prefix(GameObject __0, out int __state)
            {
                NoteHeroDamagedBy(__0);
                PlayerData data = PlayerData.instance;
                __state = data != null ? data.health + data.healthBlue : -1;
            }

            private static void Postfix(HeroController __instance, int __state)
            {
                ApplyPlayerKnockbackResistance(__instance);
                // 0.1.5: recibir daño de verdad corta el combo.
                PlayerData data = PlayerData.instance;
                if (__state >= 0 && data != null && data.health + data.healthBlue < __state)
                {
                    EndCombo(true);
                }
            }
        }

        [HarmonyPatch]
        private static class HealthManagerTakeDamagePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HealthManager), "TakeDamage", new[] { typeof(HitInstance) });
            }

            private static void Prefix(HealthManager __instance, ref HitInstance __0, out DamageState __state)
            {
                takeDamageDepth++;   // 0.1.33: SubtractHealth dentro de un golpe normal no es dano de amuleto
                __state = new DamageState { HealthBefore = -1 };
                if (__instance == null || __instance.isDead || SaveData == null)
                {
                    return;
                }

                EnemyInfo info = RegisterEnemy(__instance);
                // 0.1.43: posicion del jefe justo ANTES del golpe (si este golpe lo mata, Die corre antes del
                // Postfix y la camara lenta usaba la del golpe anterior: el Defensor del Estiercol ya estaba lejos).
                if (info != null && info.Group != null && !info.Group.Finished)
                {
                    info.Group.LastBossPosition = BossCenter(__instance);
                    info.Group.HasBossPosition = true;
                }

                HeroController hero = HeroController.instance;
                bool playerHit = IsPlayerHit(hero, __0);
                if (playerHit && hero != null)
                {
                    ApplySpellDamageAndPower(ref __0, hero);
                    ApplyPerkDamage(ref __0, __instance, info);
                    ApplyComboDamage(ref __0, info);
                }

                // Golpe critico (Suerte): aguijon (y rayos de Grubberfly); hechizos con el hito de Alma 50.
                bool critical = false;
                bool nailHit = playerHit && (__0.AttackType == AttackTypes.Nail || __0.AttackType == AttackTypes.NailBeam);
                // 0.1.39: el combo suma +1% de probabilidad de critico por tramo (hasta +5%).
                float critChance = SaveData.CriticalChance + ComboCritBonus;
                if (playerHit && __0.DamageDealt > 0 && critChance > 0f && CanCritical(__0) &&
                    UnityEngine.Random.value < critChance)
                {
                    critical = true;
                    __0.DamageDealt = Mathf.Max(__0.DamageDealt + 1, RoundDamage(__0.DamageDealt * SaveData.CriticalMultiplierNow));
                }

                ApplyEnemyHealthScaling(ref __0, info, playerHit);
                if (info != null && __0.DamageDealt > 0)
                {
                    info.LastDamageTime = Time.unscaledTime;
                    info.WasHit = true;
                    info.LastHitSpell = playerHit && IsSpellHit(__0);
                    if (playerHit)
                    {
                        info.HitByPlayer = true;
                    }
                }

                __state = new DamageState
                {
                    HealthBefore = __instance.hp,
                    Info = info,
                    NailHit = nailHit,
                    StrictNail = playerHit && __0.AttackType == AttackTypes.Nail,
                    FromCompanion = IsCompanionSource(__0.Source),
                    Kind = !playerHit
                        ? DamageKind.Other
                        : critical ? DamageKind.Critical
                        : __0.AttackType.ToString() == "Spell" ? DamageKind.Spell : DamageKind.Nail
                };
            }

            private static void Finalizer()
            {
                takeDamageDepth = Mathf.Max(0, takeDamageDepth - 1);
            }

            // La vida realmente perdida se mide despues del golpe (incluye amuletos y multiplicadores del juego)
            // y se pasa a los valores del mod para el numero de dano.
            private static void Postfix(HealthManager __instance, DamageState __state)
            {
                if (__state.HealthBefore < 0 || __state.Info == null || __instance == null)
                {
                    return;
                }

                __state.Info.KnownHp = __instance.hp;
                int lost = __state.HealthBefore - Mathf.Max(0, __instance.hp);
                // 0.1.51: golpe tuyo a un jefe que ya estaba a 0 sin morir (Grimm del Panteon de Hallownest): este es
                // el golpe final de verdad, se cierra la pelea aqui.
                BossGroup zeroGroup = __state.Info.Group;
                if (lost <= 0 && __state.HealthBefore <= 0 && __instance.hp <= 0 && zeroGroup != null &&
                    !zeroGroup.Finished && zeroGroup.ScriptZeroAt >= 0f && __state.Kind != DamageKind.Other)
                {
                    LogInfo("Pelea de jefe: golpe final a " + __instance.gameObject.name + " (estaba a 0), se cierra la pelea.");
                    zeroGroup.LastBossPosition = BossCenter(__instance);
                    zeroGroup.HasBossPosition = true;
                    FinishBossGroup(zeroGroup, __instance);
                    return;
                }

                if (lost <= 0)
                {
                    return;
                }

                // Mismo calculo que la barra: vida mostrada antes menos vida mostrada despues.
                int shownBefore = __state.Info.EffectiveFromRaw(__state.HealthBefore);
                int shownAfter = __state.Info.EffectiveFromRaw(__instance.hp);

                int shown = Mathf.Max(1, shownBefore - shownAfter);
                noteGroupDamageFromCharm = __state.FromCompanion;
                try
                {
                    NoteGroupDamage(__instance, __state.Info, shown);
                }
                finally
                {
                    noteGroupDamageFromCharm = false;
                }

                RpgMenu.ShowDamage(__instance, __state.Info, shown, __state.Kind);
                if (__state.Kind == DamageKind.Critical)
                {
                    RpgMenu.PlayCriticalSound();
                }

                CheckScriptedBossEnd(__instance, __state.Info, __state.HealthBefore, __state.Kind != DamageKind.Other, __state.StrictNail);
                // 0.1.36: diagnostico: vida de un jefe tras cada golpe cuando le queda poca (para saber a que vida lo
                // da por muerto el juego y poner la camara lenta en el golpe final).
                if (__state.Info.Group != null && __state.Info.BaseMaxHealth > 0 && __instance.hp <= __state.Info.BaseMaxHealth * 0.15f &&
                    lowBossHpLogs < 40)
                {
                    lowBossHpLogs++;
                    LogInfo("Golpe a jefe con poca vida: " + __instance.gameObject.name + " " + __state.HealthBefore + " -> " + __instance.hp +
                        " (de " + __state.Info.BaseMaxHealth + ").");
                }
                if (__state.Kind != DamageKind.Other)
                {
                    RegisterComboHit(__instance, __state.Info);
                    GrantHitSoul(__state.NailHit, __state.Kind == DamageKind.Critical);
                }
            }
        }

        private static int lowBossHpLogs;

        private struct DamageState
        {
            internal int HealthBefore;
            internal bool NailHit;
            internal bool StrictNail;   // 0.1.97: solo el aguijon (y sus artes), sin hechizos ni haces de la Elegia
            internal bool FromCompanion;   // 0.1.49: golpe de un aliado de amuleto (Grimmchild, crias, esporas...)
            internal EnemyInfo Info;
            internal DamageKind Kind;
        }

        // La EXP se da en HealthManager.Die: cubre cualquier forma de matar (aguijon, hechizos,
        // amuletos, espinas, caidas...) y no solo los golpes que vienen del propio Caballero.
        private static readonly HashSet<HealthManager> SpecialDeathsHandled = new HashSet<HealthManager>();
        private static readonly FieldInfo SpecialDeathField = AccessTools.Field(typeof(HealthManager), "hasSpecialDeath");

        private static bool HasSpecialDeath(HealthManager enemy)
        {
            return SpecialDeathField != null && enemy != null && (bool)SpecialDeathField.GetValue(enemy);
        }

        [HarmonyPatch]
        private static class HealthManagerDiePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HealthManager), "Die");
            }

            private static void Prefix(HealthManager __instance, out bool __state)
            {
                LogSpawnedDeath(__instance, "Die");
                if (__instance != null)
                {
                    DeathPositions[__instance] = __instance.transform.position;
                }

                DyingNow.Add(__instance);
                __state = __instance != null && !__instance.isDead;
                if (__state && __instance.hp <= 0 && SaveData != null && SaveData.GeoBonus > 0f)
                {
                    ScaleEnemyGeoDrops(__instance, SaveData.GeoBonus);
                }
            }

            private static void Finalizer(HealthManager __instance)
            {
                DyingNow.Remove(__instance);
                if (__instance != null)
                {
                    DeathPositions.Remove(__instance);
                }

            }

            private static void Postfix(HealthManager __instance, bool __state)
            {
                DyingNow.Remove(__instance);
                if (__instance != null && SpecialDeathsHandled.Contains(__instance))
                {
                    return;   // ya contado por su muerte especial
                }

                if (__state && __instance != null && __instance.isDead)
                {
                    OnEnemyKilled(__instance);
                }
                else if (__state && __instance != null && __instance.hp <= 0 && HasSpecialDeath(__instance))
                {
                    // 0.1.29: enemigos con "muerte especial" (hasSpecialDeath): Die solo manda "ZERO HP" a su maquina
                    // de estados y no los marca como muertos (los familiares de Grimm, por ejemplo). Se cuentan como
                    // derrotados en ese momento. Los jefes no: sus fases se cierran con la barra vacia.
                    EnemyInfo info = GetEnemyInfo(__instance);
                    // 0.1.40: jefe con muerte especial en una pelea con camara lenta por parte (Oro al acabar su
                    // primera fase, y cada hermano al final): camara lenta en ese golpe.
                    if (info != null && info.Group != null && !info.Group.Finished && info.Group.Profile != null &&
                        info.Group.Profile.KillCamPerMember && !RpgMenu.KillCamRecentlyPlayed(1.5f))
                    {
                        LogInfo("Muerte especial de " + __instance.gameObject.name + " (jefe): camara lenta de fase.");
                        RpgMenu.PlayKillCam(__instance, info, BossCenter(__instance), KillCamKind.Boss);
                    }

                    if (info != null && info.Group != null && !info.Group.Finished)
                    {
                        AdvanceStagedGroup(info.Group, __instance);
                    }

                    if (info != null && info.Group == null && !info.IsBoss && SpecialDeathsHandled.Add(__instance))
                    {
                        LogInfo("Muerte especial de " + __instance.gameObject.name + ": cuenta como derrotado.");
                        OnEnemyKilled(__instance);
                    }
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
                if (__instance == null || SaveSlotCompletionTextField == null)
                {
                    return;
                }

                Text completionText = SaveSlotCompletionTextField.GetValue(__instance) as Text;
                if (completionText == null)
                {
                    return;
                }

                // 1.0.0: en el idioma del juego (antes salia "Nivel RPG" tambien en ingles).
                string levelMarker = Loc.T("  ·  Nivel RPG ", "  ·  RPG Level ");
                string text = completionText.text ?? string.Empty;
                foreach (string marker in Loc.AllVariants("  ·  Nivel RPG ", "  ·  RPG Level "))
                {
                    int markerIndex = text.IndexOf(marker, StringComparison.Ordinal);
                    if (markerIndex >= 0)
                    {
                        text = text.Substring(0, markerIndex);
                    }
                }

                // Cada ranura muestra el nivel de SU partida.
                int slotIndex = SaveSlotIndexProperty != null ? (int)SaveSlotIndexProperty.GetValue(__instance, null) : 0;
                int slotLevel = PeekSlotLevel(slotIndex);
                completionText.text = slotLevel > 0 ? text + levelMarker + slotLevel : text;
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

            private static void Postfix(MethodBase __originalMethod)
            {
                if (!RpgMenu.IsStatsPageOpen)
                {
                    RpgMenu.ShowMapZoneLevel(true);
                }

                // 0.1.78: con el mapa rapido abierto, F6 / L3 no abren el inventario (el juego tampoco deja).
                if (__originalMethod != null && __originalMethod.Name.StartsWith("QuickMap", StringComparison.Ordinal))
                {
                    RpgMenu.SetQuickMapOpen(true);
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
                RpgMenu.SetQuickMapOpen(false);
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
