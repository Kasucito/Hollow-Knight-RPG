using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    public sealed partial class RpgMenu : MonoBehaviour
    {
        private const KeyCode ToggleKey = KeyCode.F6;
        private static readonly MethodInfo SetGamePausedMethod =
            typeof(GameManager).GetMethod("SetPausedState", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly StatKind[] StatKinds =
        {
            StatKind.Power,
            StatKind.Speed,
            StatKind.Vitality,
            StatKind.Arcana
        };
        private static readonly string[] StatNamesEs = { "FUERZA", "AGILIDAD", "VITALIDAD", "ALMA" };
        private static readonly string[] StatNamesEn = { "STRENGTH", "AGILITY", "VITALITY", "SOUL" };
        private static string[] StatNames { get { return Loc.Spanish ? StatNamesEs : StatNamesEn; } }
        // Descripcion de cada estadistica con su efecto ACTUAL (se actualiza al asignar puntos)
        // y, entre parentesis, lo que suma cada punto.
        // 0.1.82: efectos de la estadistica en una linea corta; el proximo hito va en su propia linea debajo.
        private static string DescribeStat(StatKind stat, ProgressionData data)
        {
            switch (stat)
            {
                case StatKind.Power:
                    return Loc.T("Aguijón +", "Nail +") + FormatPct1(data.PowerDamageBonus) + Loc.T("%   ·   Crítico ", "%   ·   Critical ") +
                        FormatPct1(data.CriticalChance) + "% (x" + (data.CriticalMultiplierNow >= 2f ? "2" : Loc.T("1,75", "1.75")) +
                        Loc.T(")   ·   Retroceso +", ")   ·   Knockback +") + FormatPct1(data.PowerKnockbackBonus) + "%";
                case StatKind.Speed:
                    return Loc.T("Golpes ", "Strikes ") + FormatPct1(data.AttackSpeedBonus) + Loc.T("% más rápidos", "% faster");
                case StatKind.Vitality:
                    return (data.Vitality > 0
                        ? Loc.T("1 máscara cada ", "1 mask every ") + Mathf.RoundToInt(data.RegenerationInterval) + " s"
                        : Loc.T("Sin regeneración", "No regeneration")) +
                        Loc.T("   ·   Concentración +", "   ·   Focus +") + FormatPct1(data.FocusSpeedBonus) + "%";
                case StatKind.Arcana:
                    return Loc.T("Hechizos +", "Spells +") + FormatPct1(data.SpellDamageBonus) + Loc.T("%   ·   Coste de alma -", "%   ·   Soul cost -") +
                        FormatPct1(data.SoulCostReduction) + "%";
                default:
                    return string.Empty;
            }
        }

        // El proximo hito de la estadistica ("Próximo hito · 20: ...") o que ya los tiene todos.
        private static string DescribeNextMilestone(StatKind stat, ProgressionData data)
        {
            Milestone next = RpgMod.NextMilestone(data, stat);
            return next != null
                ? Loc.T("Próximo hito (", "Next milestone (") + next.Threshold + "):  " + next.Short
                : Loc.T("<color=#FFDB85>Hitos completos</color>", "<color=#FFDB85>All milestones</color>");
        }

        // Porcentaje con hasta dos decimales y coma: 0.004 -> "0,4", 0.0025 -> "0,25", 0.1 -> "10".
        private static string FormatPct1(float value)
        {
            float pct = Mathf.Round(value * 10000f) / 100f;
            string text = pct.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            return Loc.Spanish ? text.Replace('.', ',') : text;
        }

        private static RpgMenu instance;
        private static Sprite solidSprite;
        private static Sprite roundedPanelSprite;
        private static Sprite dialogueOrnamentSprite;

        private readonly List<FloatingToast> experienceToasts = new List<FloatingToast>();
        private readonly List<UpgradeSparkle> upgradeSparkles = new List<UpgradeSparkle>();
        private static bool warnedMissingUiAudio;
        private bool statsPageOpen;
        private bool restoreMenuInputPending;
        private bool pauseInputLockedByStatsMenu;
        private bool navigationLockedByStatsMenu;
        private bool previousPauseAllowed;
        private bool pausedGameForStatsMenu;
        private bool previousNavigationEvents;
        private bool inventoryMenuOpen;
        private GameObject previousSelectedObject;
        private bool submitArmed = true;
        private int lastActivatedFrame = -1;
        private int selectedStatIndex;
        private RectTransform statsRoot;
        private CanvasGroup statsGroup;
        private float statsOpenedAt;
        private RectTransform statsPanel;
        // 0.1.66: el menu del mod abierto dentro de la pestaña RPG del inventario (sin oscurecer, mas pequeño, sin
        // adornos propios: el marco y el fondo son los del inventario).
        private bool statsEmbedded;
        private Image statsPanelBack;
        private Image statsTopOrnament;
        private Image statsBottomOrnament;
        private int statsClosedFrame = -10;

        internal static bool StatsJustClosed
        {
            get { return instance != null && Time.frameCount - instance.statsClosedFrame <= 1; }
        }

        private void OpenEmbeddedStats(int tab)
        {
            SetStatsPageOpen(true);
            if (!statsPageOpen)
            {
                return;
            }

            statsEmbedded = true;
            SetStatsTab(tab);
            ApplyStatsEmbeddedLook(true);
            RefreshStatsPage();
        }

        private void ApplyStatsEmbeddedLook(bool embedded)
        {
            if (statsDimmer != null && embedded)
            {
                statsDimmer.color = new Color(0f, 0f, 0f, 0f);
            }

            // 0.1.68: ocupa todo el hueco dentro del marco (de debajo del titulo a encima del adorno de abajo),
            // sin escalar: mas grande y menos apretado.
            if (statsPanel != null)
            {
                statsPanel.localScale = Vector3.one;
                statsPanel.anchorMin = embedded ? new Vector2(0.135f, -0.013f) : new Vector2(0.13f, 0.04f);
                statsPanel.anchorMax = embedded ? new Vector2(0.865f, 0.888f) : new Vector2(0.87f, 0.96f);
            }

            // 0.1.67: sin fondo propio dentro de la pestaña (vale el del inventario).
            if (statsPanelBack != null)
            {
                statsPanelBack.color = new Color(0f, 0f, 0f, embedded ? 0f : 0.8f);
            }

            if (statsTopOrnament != null)
            {
                statsTopOrnament.gameObject.SetActive(!embedded);
            }

            if (statsBottomOrnament != null)
            {
                statsBottomOrnament.gameObject.SetActive(!embedded);
            }
        }
        private RectTransform statsContent;
        private UiLabel statsHeading;
        private UiLabel statsControls;
        private UiLabel levelLabel;
        private UiLabel experienceLabel;
        private UiLabel pointsLabel;
        private UiLabel benchNotice;
        private UiLabel[] statLabels;
        private UiLabel[] statDescriptions;
        private UiLabel[] statMilestoneLabels;
        private UiLabel ascensionNote;
        private UiLabel[] statValueLabels;
        private RectTransform[] statBarFills;
        private Image statsDimmer;
        private UiLabel inventoryHint;
        private bool inventoryHintVisible;
        private bool openedFromInventory;
        private Button[] statButtons;
        private Image[] statButtonImages;
        private Image[] statAccents;
        private UiLabel ascensionLabel;
        private Button ascensionButton;
        private RectTransform experienceFill;
        private Canvas feedbackCanvas;
        private RectTransform feedbackRoot;
        private RectTransform levelToastRoot;
        private UiLabel levelToast;
        private UiLabel levelNumberLabel;
        private CanvasGroup levelToastGroup;
        private Vector2 levelToastTargetPosition;
        private float levelToastStarted;
        private float levelToastExpires;
        private RectTransform pointToastRoot;
        private UiLabel pointToast;
        private UiLabel mapZoneLabel;
        private CanvasGroup pointToastGroup;
        private Vector2 pointToastTargetPosition;
        private float pointToastStarted;
        private float pointToastExpires;
        private Font gameFont;
        private float nativeFontSize = 32f;
        private FontStyle nativeFontStyle = FontStyle.Normal;

        private void Awake()
        {
            instance = this;
            CreateFeedbackCanvas();
        }

        private void Update()
        {
            bool togglePressed = Input.GetKeyDown(ToggleKey) ||
                Input.GetKeyDown(KeyCode.JoystickButton8);
            // 0.1.67: F6 / L3 abren el inventario en la pestaña RPG (el menu aparte se quito).
            if (togglePressed)
            {
                HandleRpgShortcut();
            }

            UpdateRpgShortcut();
            UpdateLanguage();

            if (statsPageOpen && HeroController.instance == null)
            {
                SetStatsPageOpen(false);
            }

            if (statsPageOpen)
            {
                HandleStatsMenuInput();
                RefreshStatsPage();
                // 0.1.0: ya no salta solo a HITOS: las roturas pendientes se ven al entrar en su pestaña.
                RefreshCurrentTab();
                if (statsGroup != null)
                {
                    statsGroup.alpha = Mathf.Clamp01((Time.unscaledTime - statsOpenedAt) / 0.18f);
                }
            }

            if (inventoryHint != null)
            {
                inventoryHint.gameObject.SetActive(inventoryHintVisible && !statsPageOpen && !IsRpgPaneOpen);
                RefreshInventoryHint();
            }

            UpdateFeedback();
            UpdateMapBadges();
            UpdateHealthBars();
            UpdateDamagePopups();
            UpdateKillCam();
            UpdateBenchHint();
            UpdateExpBar();
            UpdatePrewarm();
            UpdateExperienceOrbs();
            UpdateCombo();
            UpdateVersionLabel();
            UpdateRpgPane();
        }

        // Detecta "pasar al panel de la derecha" cuando ya estamos en el ultimo panel del inventario.
        // 0.1.67: antes, pasar de la ultima pestaña del inventario abria el menu aparte; ahora esta la pestaña RPG.
        private void LateUpdate()
        {
            KeepGamePaneHidden();
            UpdateSideLabel();
            KeepRpgPaneNames();
            HideGameCursor();
        }

        // Ya no hace falta (0.1.67); se deja para los parches que la llaman.
        internal static void NotePaneListener(bool right, bool hasTransition)
        {
        }

        private void SetInventoryHintVisible(bool visible)
        {
            inventoryHintVisible = visible;
            if (!visible)
            {
                if (inventoryHint != null)
                {
                    inventoryHint.gameObject.SetActive(false);
                }

                return;
            }

            if (feedbackRoot == null)
            {
                CreateFeedbackCanvas();
            }

            if (inventoryHint == null)
            {
                inventoryHint = CreateAnchoredLabel(
                    feedbackRoot, "Inventory Stats Hint", "", new Vector2(0.55f, 0.012f),
                    new Vector2(0.985f, 0.06f), Mathf.Clamp(nativeFontSize * 0.7f, 22f, 28f),
                    TextAnchor.MiddleRight, LabelFont.Heading);
                inventoryHint.color = new Color(0.96f, 0.93f, 0.84f, 1f);
                inventoryHint.AddShadow();
            }

            RefreshInventoryHint();
            inventoryHint.gameObject.SetActive(true);
        }

        private void RefreshInventoryHint()
        {
            if (inventoryHint == null || RpgMod.SaveData == null)
            {
                return;
            }

            string hint = StatsHintText();

            if (inventoryHint.text != hint)
            {
                inventoryHint.text = hint;
            }
        }

        internal static bool IsStatsPageOpen
        {
            get
            {
                return instance != null &&
                    (instance.statsPageOpen || instance.restoreMenuInputPending);
            }
        }

        internal static bool IsInventoryMenuOpen
        {
            get
            {
                return instance != null && instance.inventoryMenuOpen;
            }
        }

        internal static void SetInventoryMenuOpen(bool isOpen)
        {
            if (instance != null && !IsStatsPageOpen)
            {
                instance.inventoryMenuOpen = isOpen;
                instance.SetInventoryHintVisible(isOpen);
            }
        }

        private static bool CanOpenStatsPage()
        {
            GameManager gameManager = GameManager.instance;
            HeroController hero = HeroController.instance;
            InputHandler inputHandler = InputHandler.Instance;
            if (hero == null || PlayerData.instance == null || gameManager == null)
            {
                return false;
            }

            if (IsInventoryMenuOpen)
            {
                return gameManager.IsGameplayScene();
            }

            // 0.1.83: las mismas condiciones que el boton del inventario del juego (HeroController.CanOpenInventory:
            // sin retroceso por golpe, sin volver a una zona segura, sin muerte por peligro, sin cambio de sala, sin
            // tiempo ralentizado, sin pausa bloqueada, sin dash y aceptando la entrada; o sentado en un banco), mas
            // la camara lenta del mod. Antes se podia abrir, por ejemplo, durante el regreso tras caer en acido o
            // durante el grito de un jefe.
            bool heroAllows;
            try
            {
                heroAllows = hero.CanOpenInventory();
            }
            catch (Exception)
            {
                heroAllows = RpgMod.IsAtBench() || hero.acceptingInput;
            }

            return gameManager.IsGameplayScene() &&
                gameManager.HasFinishedEnteringScene &&
                !gameManager.IsInSceneTransition &&
                !gameManager.IsGamePaused() &&
                !IsInventoryMenuOpen &&
                !(instance != null && instance.killCamActive) &&
                inputHandler != null &&
                inputHandler.acceptingInput &&
                heroAllows;
        }

        private void OnDestroy()
        {
            ClearKillCam();
            if (instance == this)
            {
                instance = null;
            }
        }

        private void HandleStatsMenuInput()
        {
            HeroActions actions = InputHandler.Instance != null
                ? InputHandler.Instance.inputActions
                : null;
            bool cancel = actions != null && actions.menuCancel != null && actions.menuCancel.WasPressed;
            bool paneLeft = actions != null && actions.paneLeft != null && actions.paneLeft.WasPressed;
            bool paneRight = actions != null && actions.paneRight != null && actions.paneRight.WasPressed;
            bool tabLeft = paneLeft || Input.GetKeyDown(KeyCode.LeftArrow) ||
                (actions != null && actions.left != null && actions.left.WasPressed);
            bool tabRight = paneRight || Input.GetKeyDown(KeyCode.RightArrow) ||
                (actions != null && actions.right != null && actions.right.WasPressed);

            // Pestañas: ESTADISTICAS · HITOS · ASCENSION · RESUMEN, en circulo con izquierda / derecha.
            // Fuera de ESTADISTICAS, cancelar vuelve a ella. Abierto desde el inventario, LT en ESTADISTICAS
            // vuelve al inventario como antes.
            // 0.1.66: dentro de la pestaña RPG, cancelar vuelve a las tarjetas desde cualquier parte.
            if (statsEmbedded && (cancel || Input.GetKeyDown(KeyCode.Escape)))
            {
                SetStatsPageOpen(false);
                PlayUiSound(UiSound.Cancel);
                return;
            }

            bool paneBack = openedFromInventory && !statsEmbedded && paneLeft && statsTab == TabStats;
            if (tabRight || (tabLeft && !paneBack))
            {
                SetStatsTab(statsTab + (tabRight ? 1 : -1));
                PlayUiSound(UiSound.Select);
                return;
            }

            if (statsTab != TabStats)
            {
                if (cancel || Input.GetKeyDown(KeyCode.Escape))
                {
                    SetStatsTab(TabStats);
                    PlayUiSound(UiSound.Select);
                }
                else if (statsTab == TabSkills)
                {
                    HandleSkillsInput(actions);
                }

                return;
            }

            if (cancel || paneBack || Input.GetKeyDown(KeyCode.Escape))
            {
                SetStatsPageOpen(false);
                PlayUiSound(UiSound.Cancel);
                return;
            }

            HandleRespecInput();
            bool moveUp = Input.GetKeyDown(KeyCode.UpArrow) ||
                (actions != null && actions.up != null && actions.up.WasPressed);
            bool moveDown = Input.GetKeyDown(KeyCode.DownArrow) ||
                (actions != null && actions.down != null && actions.down.WasPressed);
            if (moveUp)
            {
                selectedStatIndex =
                    (selectedStatIndex + StatKinds.Length) % (StatKinds.Length + 1);
                RefreshStatsPage();
                PlayUiSound(UiSound.Select);
            }
            else if (moveDown)
            {
                selectedStatIndex =
                    (selectedStatIndex + 1) % (StatKinds.Length + 1);
                RefreshStatsPage();
                PlayUiSound(UiSound.Select);
            }

            bool submit = Input.GetKeyDown(KeyCode.Z) ||
                Input.GetKeyDown(KeyCode.JoystickButton0) ||
                Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.Space) ||
                (actions != null && actions.menuSubmit != null && actions.menuSubmit.WasPressed);
            if (!submit)
            {
                submitArmed = true;
            }
            else if (submitArmed)
            {
                ActivateSelectedOption();
                submitArmed = false;
            }
        }

        internal static void ShowEnemyExperiencePopup(Vector3 worldPosition, int amount)
        {
            if (instance != null && amount > 0)
            {
                instance.CreateExperienceToast(worldPosition, amount);
            }
        }

        internal static void ShowLevelUp(int level, int levelsGained)
        {
            if (instance == null || levelsGained <= 0)
            {
                return;
            }

            instance.CreateLevelToast(level, levelsGained);
        }

        internal static void ShowBonusPoints(int points, bool ascension = false)
        {
            if (instance != null)
            {
                instance.ShowPointToast(points, ascension);
            }
        }

        internal static void ShowMapZoneLevel(bool visible)
        {
            if (instance != null)
            {
                instance.SetMapZoneLevelVisible(visible);
            }
        }

        internal void Close()
        {
            if (statsPageOpen)
            {
                SetStatsPageOpen(false);
            }
            if (pausedGameForStatsMenu)
            {
                SetGamePaused(false);
            }
            if (restoreMenuInputPending)
            {
                StopAllCoroutines();
                RestorePauseMenuInput();
                restoreMenuInputPending = false;
            }
            if (statsRoot != null)
            {
                Destroy(statsRoot.gameObject);
                statsRoot = null;
            }
            ClearHealthBars();
            ClearDamagePopups();
            ClearKillCam();
            ClearExpBar();
            if (feedbackCanvas != null)
            {
                Destroy(feedbackCanvas.gameObject);
                feedbackCanvas = null;
                feedbackRoot = null;
            }
        }

        private void BuildStatsUi()
        {
            if (statsRoot != null)
            {
                return;
            }

            gameFont = null;
            nativeFontSize = 32f;
            nativeFontStyle = FontStyle.Normal;
            Canvas canvas = CreateStatsCanvas();
            if (canvas == null)
            {
                return;
            }

            GameObject rootObject = new GameObject(
                "HollowKnightRPG Statistics Overlay",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            rootObject.transform.SetParent(canvas.transform, false);
            statsRoot = rootObject.GetComponent<RectTransform>();
            statsRoot.anchorMin = Vector2.zero;
            statsRoot.anchorMax = Vector2.one;
            statsRoot.offsetMin = Vector2.zero;
            statsRoot.offsetMax = Vector2.zero;
            Image dimmer = rootObject.GetComponent<Image>();
            dimmer.sprite = SolidSprite();
            dimmer.color = new Color(0f, 0f, 0f, 0.58f);
            statsDimmer = dimmer;
            dimmer.raycastTarget = true;
            statsGroup = rootObject.AddComponent<CanvasGroup>();

            CreateStatsPanel();
            statsRoot.gameObject.SetActive(false);
            RefreshStatsPage();
        }

        private Canvas CreateStatsCanvas()
        {
            GameObject canvasObject = new GameObject(
                "HollowKnightRPG Statistics Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            canvas.overrideSorting = true;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private void CreateFeedbackCanvas()
        {
            GameObject canvasObject = new GameObject(
                "HollowKnightRPG Feedback",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            feedbackCanvas = canvasObject.GetComponent<Canvas>();
            feedbackCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            feedbackCanvas.sortingOrder = 32000;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            CanvasGroup group = canvasObject.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            feedbackRoot = canvasObject.GetComponent<RectTransform>();
            feedbackRoot.anchorMin = Vector2.zero;
            feedbackRoot.anchorMax = Vector2.one;
            feedbackRoot.offsetMin = Vector2.zero;
            feedbackRoot.offsetMax = Vector2.zero;
        }

        private void CreateExperienceToast(Vector3 worldPosition, int amount)
        {
            if (feedbackRoot == null)
            {
                return;
            }

            Camera camera = Camera.main;
            if (camera == null)
            {
                Camera[] cameras = Camera.allCameras;
                for (int i = 0; i < cameras.Length; i++)
                {
                    if (cameras[i] != null && cameras[i].enabled && cameras[i].gameObject.activeInHierarchy)
                    {
                        camera = cameras[i];
                        break;
                    }
                }
            }
            if (camera == null)
            {
                return;
            }

            Vector3 screenPoint = camera.WorldToScreenPoint(worldPosition + Vector3.up * 0.75f);
            if (screenPoint.z <= 0f)
            {
                return;
            }

            Vector2 localPosition;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                feedbackRoot,
                screenPoint,
                null,
                out localPosition))
            {
                return;
            }

            UiLabel label = CreateLabel(
                feedbackRoot, "Enemy EXP", "+" + amount + " EXP",
                Mathf.Clamp(nativeFontSize * 0.62f, 22f, 38f),
                TextAnchor.MiddleCenter);
            label.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(260f, 56f);
            label.rectTransform.anchoredPosition = localPosition;
            label.fontStyle = FontStyle.Bold;
            label.color = Color.white;

            experienceToasts.Add(new FloatingToast
            {
                Label = label,
                StartPosition = label.rectTransform.anchoredPosition,
                StartTime = Time.unscaledTime,
                Duration = 0.78f
            });
        }

        private void SetMapZoneLevelVisible(bool visible)
        {
            mapBadgesWanted = visible;
            if (!visible)
            {
                if (mapZoneLabel != null)
                {
                    mapZoneLabel.gameObject.SetActive(false);
                }

                return;
            }

            if (feedbackRoot == null)
            {
                CreateFeedbackCanvas();
            }

            if (mapZoneLabel == null)
            {
                mapZoneLabel = CreateAnchoredLabel(
                    feedbackRoot,
                    "Map Zone Level",
                    "",
                    new Vector2(0.55f, 0.93f),
                    new Vector2(0.97f, 0.98f),
                    Mathf.Clamp(nativeFontSize * 0.72f, 22f, 28f),
                    TextAnchor.MiddleRight, LabelFont.Heading);
                mapZoneLabel.fontStyle = FontStyle.Bold;
                mapZoneLabel.color = new Color(0.96f, 0.93f, 0.84f, 1f);
                AddTextShadow(mapZoneLabel);
            }

            mapZoneLabel.text = Loc.T("NIVEL DE ZONA: ", "ZONE LEVEL: ") + RpgMod.GetCurrentZoneLevel();
            mapZoneLabel.gameObject.SetActive(true);
        }

        private static void AddTextShadow(UiLabel label)
        {
            label.AddShadow();
        }

        private void UpdateFeedback()
        {
            float now = Time.unscaledTime;
            for (int i = upgradeSparkles.Count - 1; i >= 0; i--)
            {
                UpgradeSparkle sparkle = upgradeSparkles[i];
                if (sparkle.Image == null)
                {
                    upgradeSparkles.RemoveAt(i);
                    continue;
                }

                float progress = (now - sparkle.StartTime) / sparkle.Duration;
                if (progress >= 1f)
                {
                    Destroy(sparkle.Image.gameObject);
                    upgradeSparkles.RemoveAt(i);
                    continue;
                }

                // Se abre rapido desde el centro (primer 25%) y se apaga estrechandose.
                float open = 1f - Mathf.Pow(1f - Mathf.Clamp01(progress * 4f), 3f);
                RectTransform rect = sparkle.Image.rectTransform;
                rect.localScale = new Vector3(Mathf.Lerp(0.35f, 1.04f, open), Mathf.Lerp(1f, 0.35f, progress), 1f);
                float fade = progress < 0.1f ? progress / 0.1f : Mathf.Pow(1f - (progress - 0.1f) / 0.9f, 1.6f);
                Color color = sparkle.Color;
                color.a = sparkle.Color.a * fade;
                sparkle.Image.color = color;
            }

            for (int i = experienceToasts.Count - 1; i >= 0; i--)
            {
                FloatingToast toast = experienceToasts[i];
                if (toast.Label == null)
                {
                    experienceToasts.RemoveAt(i);
                    continue;
                }

                float elapsed = now - toast.StartTime;
                if (elapsed >= toast.Duration)
                {
                    Destroy(toast.Label.gameObject);
                    experienceToasts.RemoveAt(i);
                    continue;
                }

                float fade = Mathf.Clamp01((toast.Duration - elapsed) / 0.24f);
                toast.Label.color = new Color(1f, 1f, 1f, fade);
                toast.Label.rectTransform.anchoredPosition =
                    toast.StartPosition + Vector2.up * (elapsed * 38f);
            }

            if (levelToastRoot != null && levelToastRoot.gameObject.activeSelf)
            {
                float remaining = levelToastExpires - now;
                if (remaining <= 0f)
                {
                    levelToastRoot.gameObject.SetActive(false);
                }
                else
                {
                    float elapsed = now - levelToastStarted;
                    float entrance = Mathf.Clamp01(elapsed / 0.32f);
                    float easedEntrance = 1f - Mathf.Pow(1f - entrance, 3f);
                    float fadeOut = Mathf.Clamp01(remaining / 0.42f);
                    levelToastRoot.anchoredPosition = Vector2.Lerp(
                        levelToastTargetPosition + new Vector2(0f, -22f),
                        levelToastTargetPosition,
                        easedEntrance);
                    levelToastRoot.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, easedEntrance);
                    if (levelToastGroup != null)
                    {
                        levelToastGroup.alpha = Mathf.Min(easedEntrance, fadeOut);
                    }
                }
            }

            if (pointToastRoot != null && pointToastRoot.gameObject.activeSelf)
            {
                float remaining = pointToastExpires - now;
                if (remaining <= 0f)
                {
                    pointToastRoot.gameObject.SetActive(false);
                }
                else
                {
                    float elapsed = now - pointToastStarted;
                    float entrance = Mathf.Clamp01(elapsed / 0.28f);
                    float easedEntrance = 1f - Mathf.Pow(1f - entrance, 3f);
                    float fadeOut = Mathf.Clamp01(remaining / 0.45f);
                    pointToastRoot.anchoredPosition = Vector2.Lerp(
                        pointToastTargetPosition + new Vector2(36f, 0f),
                        pointToastTargetPosition,
                        easedEntrance);
                    pointToastRoot.localScale =
                        Vector3.one * Mathf.Lerp(0.94f, 1f, easedEntrance);
                    pointToastGroup.alpha = Mathf.Min(easedEntrance, fadeOut);
                }
            }
        }

        private void SetStatsPageOpen(bool open)
        {
            if (open)
            {
                if (statsPageOpen || !CanOpenStatsPage())
                {
                    return;
                }

                if (statsRoot == null)
                {
                    BuildStatsUi();
                }
                if (statsRoot == null)
                {
                    return;
                }

                statsPageOpen = true;
                openedFromInventory = IsInventoryMenuOpen;
                if (statsDimmer != null)
                {
                    statsDimmer.color = new Color(0f, 0f, 0f, openedFromInventory ? 0.97f : 0.58f);
                }

                GameManager gameManager = GameManager.instance;
                if (!openedFromInventory && gameManager != null && !gameManager.IsGamePaused())
                {
                    pausedGameForStatsMenu = SetGamePaused(true);
                }

                InputHandler handler = InputHandler.Instance;
                if (handler != null)
                {
                    previousPauseAllowed = handler.pauseAllowed;
                    handler.PreventPause();
                    pauseInputLockedByStatsMenu = true;
                }

                EventSystem eventSystem = EventSystem.current;
                if (eventSystem != null)
                {
                    previousNavigationEvents = eventSystem.sendNavigationEvents;
                    previousSelectedObject = eventSystem.currentSelectedGameObject;
                    eventSystem.sendNavigationEvents = false;
                    eventSystem.SetSelectedGameObject(null);
                    navigationLockedByStatsMenu = true;
                }

                statsOpenedAt = Time.unscaledTime;
                SetStatsTab(0);
                if (statsGroup != null)
                {
                    statsGroup.alpha = 0f;
                }

                statsRoot.gameObject.SetActive(true);
                selectedStatIndex = 0;
                submitArmed = true;
            }
            else
            {
                if (!statsPageOpen)
                {
                    return;
                }

                statsPageOpen = false;
                submitArmed = true;
                statsClosedFrame = Time.frameCount;
                if (statsEmbedded)
                {
                    statsEmbedded = false;
                    ApplyStatsEmbeddedLook(false);
                }

                if (statsRoot != null)
                {
                    statsRoot.gameObject.SetActive(false);
                }
                if (pausedGameForStatsMenu)
                {
                    SetGamePaused(false);
                }
                if (navigationLockedByStatsMenu || pauseInputLockedByStatsMenu)
                {
                    restoreMenuInputPending = true;
                    StartCoroutine(RestorePauseMenuInputAtEndOfFrame());
                }
            }

            RefreshStatsPage();
        }

        private IEnumerator RestorePauseMenuInputAtEndOfFrame()
        {
            yield return new WaitForEndOfFrame();
            RestorePauseMenuInput();
            restoreMenuInputPending = false;
        }

        private void RestorePauseMenuInput()
        {
            if (pauseInputLockedByStatsMenu && InputHandler.Instance != null)
            {
                if (previousPauseAllowed)
                {
                    InputHandler.Instance.AllowPause();
                }
                else
                {
                    InputHandler.Instance.PreventPause();
                }
            }
            pauseInputLockedByStatsMenu = false;

            if (navigationLockedByStatsMenu && EventSystem.current != null)
            {
                EventSystem.current.sendNavigationEvents = previousNavigationEvents;
                if (previousSelectedObject != null && previousSelectedObject.activeInHierarchy)
                {
                    EventSystem.current.SetSelectedGameObject(previousSelectedObject);
                }
            }
            navigationLockedByStatsMenu = false;
            previousSelectedObject = null;
        }

        private bool SetGamePaused(bool paused)
        {
            GameManager gameManager = GameManager.instance;
            if (gameManager == null)
            {
                RpgMod.LogError("Cannot change game pause state: GameManager is unavailable.");
                return false;
            }
            if (SetGamePausedMethod == null)
            {
                RpgMod.LogError("Cannot change game pause state: GameManager.SetPausedState was not found.");
                return false;
            }

            try
            {
                SetGamePausedMethod.Invoke(gameManager, new object[] { paused });
                if (paused)
                {
                    pausedGameForStatsMenu = true;
                }

                HeroController hero = HeroController.instance;
                if (hero != null)
                {
                    if (paused)
                    {
                        hero.Pause();
                    }
                    else
                    {
                        hero.UnPause();
                    }
                }
                if (!paused)
                {
                    pausedGameForStatsMenu = false;
                }
                return paused;
            }
            catch (TargetInvocationException exception)
            {
                RpgMod.LogError(
                    "GameManager.SetPausedState failed.",
                    exception.InnerException ?? exception);
                return false;
            }
        }

        private void ActivateSelectedOption()
        {
            ActivateOption(selectedStatIndex);
        }

        private void ActivateOption(int optionIndex)
        {
            if (lastActivatedFrame == Time.frameCount)
            {
                return;
            }
            lastActivatedFrame = Time.frameCount;
            selectedStatIndex = Mathf.Clamp(optionIndex, 0, StatKinds.Length);

            bool succeeded;
            if (selectedStatIndex < StatKinds.Length)
            {
                succeeded = RpgMod.SpendStatPoint(StatKinds[selectedStatIndex]);
                if (succeeded && statButtons != null)
                {
                    CreateUpgradeFlash(statButtons[selectedStatIndex].GetComponent<RectTransform>());
                }
            }
            else
            {
                succeeded = RpgMod.AscendAtBench();
                if (succeeded && ascensionButton != null)
                {
                    CreateUpgradeFlash(ascensionButton.GetComponent<RectTransform>());
                }
            }

            // Sin puntos, fuera del banco o al tope: sonido de error apagado en vez del de confirmar.
            PlayUiSound(succeeded ? UiSound.Submit : UiSound.Error);
            RefreshStatsPage();
        }

        // Destello al confirmar, como el del menu de pausa del juego: una franja de luz blanca que cruza
        // todo el texto de la fila desde el centro y se apaga enseguida.
        private void CreateUpgradeFlash(RectTransform target, float strength = 1f)
        {
            if (target == null)
            {
                return;
            }

            float longer = 1f + 0.45f * (strength - 1f);
            AddFlashLayer(target, "Confirm Glow", new Vector2(-0.02f, -0.25f), new Vector2(1.02f, 1.25f),
                Mathf.Min(0.9f, 0.38f * strength), 0.42f * longer);
            AddFlashLayer(target, "Confirm Streak", new Vector2(0.04f, 0.36f), new Vector2(0.96f, 0.64f), 0.95f, 0.3f * longer);
            if (strength > 1f)
            {
                // 0.1.91: destello fuerte (hitos): un halo dorado mas grande que tarda mas en apagarse.
                AddFlashLayer(target, "Confirm Halo", new Vector2(-0.12f, -0.9f), new Vector2(1.12f, 1.9f),
                    Mathf.Min(0.75f, 0.3f * strength), 0.75f * longer, new Color(1f, 0.88f, 0.55f, 1f));
            }
        }

        private void AddFlashLayer(RectTransform target, string name, Vector2 min, Vector2 max, float alpha, float duration)
        {
            AddFlashLayer(target, name, min, max, alpha, duration, new Color(1f, 0.98f, 0.92f, 1f));
        }

        private void AddFlashLayer(RectTransform target, string name, Vector2 min, Vector2 max, float alpha, float duration, Color tint)
        {
            RectTransform rect = CreateRect(name, target, min, max);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = GlowSprite();
            image.raycastTarget = false;
            image.color = new Color(1f, 1f, 1f, 0f);
            rect.localScale = new Vector3(0.35f, 1f, 1f);
            upgradeSparkles.Add(new UpgradeSparkle
            {
                Image = image,
                Color = new Color(tint.r, tint.g, tint.b, alpha),
                StartTime = Time.unscaledTime,
                Duration = duration
            });
        }

        private static void PlayUiSound(UiSound sound)
        {
            UIManager manager = UIManager.instance;
            if (manager == null || manager.uiAudioPlayer == null)
            {
                if (!warnedMissingUiAudio)
                {
                    warnedMissingUiAudio = true;
                    RpgMod.LogWarning("Hollow Knight UI audio is unavailable; RPG menu sounds were skipped.");
                }
                return;
            }

            switch (sound)
            {
                case UiSound.Select:
                    manager.uiAudioPlayer.PlaySelect();
                    break;
                case UiSound.Submit:
                    manager.uiAudioPlayer.PlaySubmit();
                    break;
                case UiSound.Cancel:
                    manager.uiAudioPlayer.PlayCancel();
                    break;
                case UiSound.Error:
                    PlayErrorSound(manager);
                    break;
            }
        }

        private static string FormatPct(float value)
        {
            return Mathf.RoundToInt(value * 100f).ToString();
        }

        private UiLabel CreateAnchoredLabel(
            RectTransform parent,
            string name,
            string text,
            Vector2 anchorMin,
            Vector2 anchorMax,
            float fontSize,
            TextAnchor alignment,
            LabelFont kind = LabelFont.Body)
        {
            UiLabel label = CreateLabel(parent, name, text, fontSize, alignment, kind);
            label.rectTransform.anchorMin = anchorMin;
            label.rectTransform.anchorMax = anchorMax;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            return label;
        }

        private UiLabel CreateLabel(
            RectTransform parent,
            string name,
            string text,
            float fontSize,
            TextAnchor alignment,
            LabelFont kind = LabelFont.Body)
        {
            UiLabel label = UiLabel.Create(
                parent, name, kind, ResolveGameFont(), fontSize, alignment, nativeFontStyle);
            label.text = text;
            return label;
        }

        private static void ConfigureButton(Button button, Image image)
        {
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
        }

        private static RectTransform CreateRect(
            string name,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            GameObject rectObject = new GameObject(name, typeof(RectTransform));
            rectObject.transform.SetParent(parent, false);
            RectTransform rect = rectObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image CreateDecorativeImage(
            RectTransform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Color color,
            float rotation = 0f)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax);
            rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = SolidSprite();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image CreateOrnamentImage(
            RectTransform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            bool flip)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax);
            if (flip)
            {
                rect.localRotation = Quaternion.Euler(0f, 0f, 180f);
            }

            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = DialogueOrnamentSprite();
            image.preserveAspect = true;
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        // 0.0.68: ornamento limpio (antes eran curvas a mano): rombo central con su contorno, una linea fina que
        // se afina y se apaga hacia los extremos, un rombo pequeño a cada lado y un punto cerca de cada punta.
        // Dibujado con distancias (bordes suaves) y con mipmaps para que se vea nitido a cualquier tamaño.
        private static Sprite DialogueOrnamentSprite()
        {
            if (dialogueOrnamentSprite != null)
            {
                return dialogueOrnamentSprite;
            }

            const int width = 1024;
            const int height = 96;
            const float x0 = 40f;     // inicio de la linea
            const float length = 500f;
            float smallX = x0 + (length - x0) * 0.38f;
            float dotX = x0 + (length - x0) * 0.7f;
            Color32[] pixels = new Color32[width * height];
            for (int py = 0; py < height; py++)
            {
                for (int px = 0; px < width; px++)
                {
                    float x = px + 0.5f - width * 0.5f;
                    float y = py + 0.5f - height * 0.5f;
                    float ax = Mathf.Abs(x);
                    float ay = Mathf.Abs(y);
                    // 0.1.0: rombos con esquinas redondeadas (distancias en pixeles).
                    float alpha = Mathf.Clamp01(-IconFactory.RoundedDiamond(x, y, 0f, 0f, 16f, 2.5f) + 0.5f);             // rombo
                    alpha = Mathf.Max(alpha, Mathf.Clamp01(1.6f - Mathf.Abs(IconFactory.RoundedDiamond(x, y, 0f, 0f, 28f, 3.5f)) + 0.5f)); // contorno

                    float s = Mathf.Clamp01((ax - x0) / (length - x0));
                    float thickness = Mathf.Lerp(3f, 1f, s);
                    float line = Mathf.Clamp01(thickness * 0.5f - ay + 0.5f) * Mathf.Pow(1f - s, 1.3f) *
                        Mathf.Clamp01((ax - (x0 - 2f)) / 4f);
                    float smallD = Mathf.Abs(ax - smallX) + ay;
                    line *= Mathf.Clamp01((smallD - 14f) / 2f + 0.5f);   // hueco alrededor del rombo pequeño
                    alpha = Mathf.Max(alpha, line);
                    alpha = Mathf.Max(alpha, Mathf.Clamp01(-IconFactory.RoundedDiamond(ax, y, smallX, 0f, 7f, 1.5f) + 0.5f));
                    alpha = Mathf.Max(alpha, 0.9f * Mathf.Clamp01(1.2f - Mathf.Abs(IconFactory.RoundedDiamond(ax, y, smallX, 0f, 12f, 2f)) + 0.5f));
                    float dot = Mathf.Sqrt((ax - dotX) * (ax - dotX) + y * y);
                    alpha = Mathf.Max(alpha, 0.9f * Mathf.Clamp01(2.6f - dot + 0.5f));
                    pixels[py * width + px] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
            texture.name = "HollowKnightRPG Ornament";
            texture.filterMode = FilterMode.Trilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            dialogueOrnamentSprite = Sprite.Create(
                texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
            dialogueOrnamentSprite.name = "HollowKnightRPG Ornament";
            return dialogueOrnamentSprite;
        }

        private Font ResolveGameFont()
        {
            Font external = GameFonts.ExternalFont;
            if (external != null)
            {
                return external;
            }

            if (gameFont != null)
            {
                return gameFont;
            }

            gameFont = Font.CreateDynamicFontFromOSFont(
                "Georgia",
                Mathf.RoundToInt(nativeFontSize));
            if (gameFont == null)
            {
                gameFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            if (gameFont == null)
            {
                RpgMod.LogWarning("Georgia and the built-in Arial font could not be loaded for the RPG menu.");
            }
            return gameFont;
        }

        private static Sprite SolidSprite()
        {
            if (solidSprite == null)
            {
                solidSprite = Sprite.Create(
                    Texture2D.whiteTexture,
                    new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                    new Vector2(0.5f, 0.5f));
            }
            return solidSprite;
        }

        private static Sprite RoundedPanelSprite()
        {
            if (roundedPanelSprite != null)
            {
                return roundedPanelSprite;
            }

            const int textureSize = 128;
            const float cornerRadius = 32f;
            const float featherSize = 12f;
            float halfSize = textureSize * 0.5f;
            Color[] pixels = new Color[textureSize * textureSize];
            for (int y = 0; y < textureSize; y++)
            {
                for (int x = 0; x < textureSize; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - halfSize) - (halfSize - cornerRadius);
                    float qy = Mathf.Abs(y + 0.5f - halfSize) - (halfSize - cornerRadius);
                    float outsideX = Mathf.Max(qx, 0f);
                    float outsideY = Mathf.Max(qy, 0f);
                    float signedDistance =
                        Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY) +
                        Mathf.Min(Mathf.Max(qx, qy), 0f) -
                        cornerRadius;
                    float alpha = 1f - Mathf.SmoothStep(0f, featherSize, signedDistance);
                    pixels[y * textureSize + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            Texture2D texture = new Texture2D(textureSize, textureSize, TextureFormat.ARGB32, false);
            texture.name = "HollowKnightRPG Soft Rounded Panel";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels(pixels);
            texture.Apply(false, true);

            float border = cornerRadius + featherSize;
            roundedPanelSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, textureSize, textureSize),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            roundedPanelSprite.name = "HollowKnightRPG Soft Rounded Panel";
            return roundedPanelSprite;
        }


        private enum UiSound
        {
            Select,
            Submit,
            Cancel,
            Error
        }

        private sealed class UpgradeSparkle
        {
            internal Image Image;
            internal Color Color;
            internal float StartTime;
            internal float Duration;
        }

        private sealed class FloatingToast
        {
            internal UiLabel Label;
            internal Vector2 StartPosition;
            internal float StartTime;
            internal float Duration;
        }
    }
}
