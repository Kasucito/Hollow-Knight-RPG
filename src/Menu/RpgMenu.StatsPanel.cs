using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // Pagina de estadisticas con el estilo de las interfaces del juego:
    // sin cajas, separadores finos que se desvanecen, punteros ornamentales a ambos lados de la opcion
    // seleccionada, barras por segmentos (uno cada 10 puntos) y un rombo con los puntos disponibles.
    // El boton de ascender brilla y late cuando el nivel llega al tope y hace falta ascender.
    public sealed partial class RpgMenu
    {
        private const int StatSegments = 5;
        private const float RowStep = 0.1f;
        private const float RowHeight = 0.094f;

        private static readonly Color TextBright = new Color(0.98f, 0.96f, 0.9f, 1f);
        private static readonly Color TextNormal = new Color(0.84f, 0.84f, 0.86f, 1f);
        private static readonly Color TextDim = new Color(0.55f, 0.55f, 0.58f, 1f);
        private static readonly Color AscendGold = new Color(1f, 0.86f, 0.52f, 1f);
        private static readonly Color WarnRed = new Color(0.92f, 0.5f, 0.45f, 1f);

        private static Sprite glowSprite;
        private static Sprite fadeLineSprite;

        private Image[] statCursorLeft;
        private Image[] statCursorRight;
        private GemFx[][] statGemFx;
        private GemFx[] statBadgeFx;
        private Image[] statBadgeRings;
        private Image[] statBullets;
        private int[] statLastValues;
        private Image ascensionGlow;
        private Image ascensionCursorLeft;
        private Image ascensionCursorRight;
        private UiLabel ascensionDetail;
        private UiLabel ascensionCost;
        private RectTransform experienceHead;

        private void CreateStatsPanel()
        {
            GameObject panelObject = new GameObject(
                "HollowKnightRPG Statistics Page",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            panelObject.transform.SetParent(statsRoot, false);
            statsPanel = panelObject.GetComponent<RectTransform>();
            statsPanel.anchorMin = new Vector2(0.13f, 0.04f);
            statsPanel.anchorMax = new Vector2(0.87f, 0.96f);
            statsPanel.offsetMin = Vector2.zero;
            statsPanel.offsetMax = Vector2.zero;
            Image panelImage = statsPanelBack = panelObject.GetComponent<Image>();
            panelImage.sprite = RoundedPanelSprite();
            panelImage.type = Image.Type.Sliced;
            panelImage.color = new Color(0f, 0f, 0f, 0.8f);
            panelImage.raycastTarget = true;

            Image topOrnament = statsTopOrnament = CreateOrnamentImage(
                statsPanel, "Top Ornament", new Vector2(0.3f, 0.935f), new Vector2(0.7f, 0.995f), false);
            topOrnament.color = new Color(0.96f, 0.96f, 0.96f, 0.98f);
            Image bottomOrnament = statsBottomOrnament = CreateOrnamentImage(
                statsPanel, "Bottom Ornament", new Vector2(0.3f, 0.005f), new Vector2(0.7f, 0.05f), true);
            bottomOrnament.color = new Color(0.96f, 0.96f, 0.96f, 0.9f);

            float headingSize = Mathf.Clamp(nativeFontSize * 1.4f, 46f, 60f);
            float bodySize = Mathf.Clamp(nativeFontSize * 0.78f, 27f, 34f);
            // 0.1.68: letra pequeña mas legible (antes 19).
            float smallSize = Mathf.Clamp(bodySize * 0.82f, 22f, 26f);

            UiLabel heading = statsHeading = CreateAnchoredLabel(
                statsPanel, "Heading", "ESTADÍSTICAS", new Vector2(0.04f, 0.862f),
                new Vector2(0.96f, 0.93f), headingSize, TextAnchor.MiddleCenter, LabelFont.Heading);
            heading.color = TextBright;
            heading.AddShadow();
            CreateDivider(statsPanel, "Heading Divider", 0.849f, 0.2f, 0.8f, true);
            // Contenido de la pagina de estadisticas (se oculta al pasar a la pestaña de resumen).
            statsContent = CreateRect("Stats Content", statsPanel, Vector2.zero, Vector2.one);
            // Cabecera centrada: nivel, barra de experiencia, experiencia, puntos y aviso del banco.
            levelLabel = CreateAnchoredLabel(
                statsContent, "Level", "", new Vector2(0.2f, 0.79f),
                new Vector2(0.8f, 0.842f), bodySize * 1.12f, TextAnchor.MiddleCenter, LabelFont.Heading);
            levelLabel.AddShadow();

            // 1.0.6: barra de grosor fijo con extremos redondos, como las barras de las estadisticas.
            RectTransform expBack = CreateRect(
                "Experience Bar", statsContent, new Vector2(0.1f, 0.7795f), new Vector2(0.9f, 0.7795f));
            expBack.sizeDelta = new Vector2(0f, ExpPageBarThickness);
            Image expBackImage = expBack.gameObject.AddComponent<Image>();
            expBackImage.color = new Color(1f, 1f, 1f, 0.16f);
            expBackImage.raycastTarget = false;
            MakePill(expBackImage, ExpPageBarThickness);
            Image expFill = CreateDecorativeImage(expBack, "Experience Fill", Vector2.zero, Vector2.one, TextBright);
            MakePill(expFill, ExpPageBarThickness);
            experienceFill = expFill.rectTransform;
            experienceHead = CreateRect("Experience Head", expBack, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            experienceHead.sizeDelta = new Vector2(16f, 16f);
            Image head = experienceHead.gameObject.AddComponent<Image>();
            head.sprite = IconFactory.Get(IconKind.DiamondFill);
            head.color = TextBright;
            head.raycastTarget = false;

            experienceLabel = CreateAnchoredLabel(
                statsContent, "Experience", "", new Vector2(0.1f, 0.738f),
                new Vector2(0.9f, 0.77f), smallSize, TextAnchor.MiddleCenter);
            pointsLabel = CreateAnchoredLabel(
                statsContent, "Points", "", new Vector2(0.1f, 0.705f),
                new Vector2(0.9f, 0.738f), smallSize * 1.08f, TextAnchor.MiddleCenter, LabelFont.Heading);
            benchNotice = CreateAnchoredLabel(
                statsContent, "Bench Notice", "", new Vector2(0.1f, 0.677f),
                new Vector2(0.9f, 0.705f), smallSize * 0.92f, TextAnchor.MiddleCenter);

            // Filas de estadisticas.
            int count = StatKinds.Length;
            statButtons = new Button[count];
            statButtonImages = new Image[count];
            statAccents = new Image[count];
            statLabels = new UiLabel[count];
            statValueLabels = new UiLabel[count];
            statDescriptions = new UiLabel[count];
            statMilestoneLabels = new UiLabel[count];
            statBarFills = new RectTransform[count];
            statCursorLeft = new Image[count];
            statCursorRight = new Image[count];
            statMilestoneGems = new Image[count][];
            statGemFx = new GemFx[count][];
            statBadgeFx = new GemFx[count];
            statBadgeRings = new Image[count];
            statBullets = new Image[count];
            statLastValues = new int[count];
            for (int i = 0; i <= count; i++)
            {
                // Columna centrada con el mismo margen a ambos lados que la cabecera.
                // 0.1.82: filas mas altas (aprovechan el hueco de abajo) con tres lineas alineadas: nombre y valor,
                // efectos, y el proximo hito.
                float top = 0.665f - i * RowStep;
                RectTransform row = CreateRect(
                    i < count ? "Stat " + StatNames[i] : "Ascension Option",
                    statsContent,
                    new Vector2(0.08f, top - RowHeight),
                    new Vector2(0.92f, top));
                Image hit = row.gameObject.AddComponent<Image>();
                hit.sprite = SolidSprite();
                hit.color = new Color(0f, 0f, 0f, 0f);
                Button button = row.gameObject.AddComponent<Button>();
                ConfigureButton(button, hit);
                int optionIndex = i;
                button.onClick.AddListener(delegate { ActivateOption(optionIndex); });

                Image glow = CreateDecorativeImage(row, "Selection Glow", new Vector2(0.02f, -0.05f), new Vector2(0.98f, 1.05f), new Color(1f, 1f, 1f, 0f));
                glow.sprite = GlowSprite();
                CreateDivider(row, "Separator", 0f, 0.06f, 0.94f, false);

                Image cursorLeft = CreateDecorativeImage(row, "Cursor Left", new Vector2(-0.045f, 0.22f), new Vector2(0.0f, 0.78f), TextBright);
                cursorLeft.sprite = IconFactory.Get(IconKind.Cursor);
                cursorLeft.preserveAspect = true;
                Image cursorRight = CreateDecorativeImage(row, "Cursor Right", new Vector2(1.0f, 0.22f), new Vector2(1.045f, 0.78f), TextBright, 180f);
                cursorRight.sprite = IconFactory.Get(IconKind.Cursor);
                cursorRight.preserveAspect = true;

                // 0.1.91: rombo pequeño antes del nombre; los textos empiezan todos en el mismo margen.
                bool isStat = i < count;
                float textLeft = isStat ? 0.05f : 0.025f;
                UiLabel name = CreateAnchoredLabel(
                    row, "Name", "", new Vector2(textLeft, 0.6f), new Vector2(0.6f, 1f),
                    bodySize, TextAnchor.MiddleLeft, LabelFont.Heading);
                UiLabel description = CreateAnchoredLabel(
                    row, "Description", "", new Vector2(textLeft, 0.32f), new Vector2(0.63f, 0.6f),
                    smallSize, TextAnchor.MiddleLeft);
                UiLabel note = CreateAnchoredLabel(
                    row, "Note", "", new Vector2(textLeft, 0.05f), new Vector2(0.63f, 0.32f),
                    smallSize * 0.92f, TextAnchor.MiddleLeft);
                UiLabel value;
                if (isStat)
                {
                    RectTransform bullet = CreateRect("Bullet", row, new Vector2(0.03f, 0.8f), new Vector2(0.03f, 0.8f));
                    bullet.sizeDelta = new Vector2(15f, 15f);
                    statBullets[i] = bullet.gameObject.AddComponent<Image>();
                    statBullets[i].sprite = GemSprite(false);
                    statBullets[i].raycastTarget = false;
                    value = CreateStatBadge(row, i, bodySize);
                }
                else
                {
                    value = CreateAnchoredLabel(
                        row, "Value", "", new Vector2(0.62f, 0.6f), new Vector2(0.975f, 1f),
                        bodySize, TextAnchor.MiddleRight, LabelFont.Heading);
                }

                if (i < count)
                {
                    statButtons[i] = button;
                    statButtonImages[i] = hit;
                    statAccents[i] = glow;
                    statLabels[i] = name;
                    statDescriptions[i] = description;
                    statMilestoneLabels[i] = note;
                    statValueLabels[i] = value;
                    statCursorLeft[i] = cursorLeft;
                    statCursorRight[i] = cursorRight;
                    statBarFills[i] = CreateStatBar(row);
                    statMilestoneGems[i] = CreateMilestoneGems(row, i);
                }
                else
                {
                    ascensionButton = button;
                    ascensionGlow = glow;
                    ascensionLabel = name;
                    ascensionDetail = description;
                    ascensionNote = note;
                    ascensionCost = value;
                    ascensionCursorLeft = cursorLeft;
                    ascensionCursorRight = cursorRight;
                }
            }

            // 0.1.68: los controles van abajo del todo, debajo del marco del inventario (fuera del panel).
            // (sin separador de controles)
            UiLabel controls = statsControls = Localize(CreateAnchoredLabel(
                statsRoot, "Controls", string.Empty,
                new Vector2(0.15f, 0.012f), new Vector2(0.85f, 0.052f),
                smallSize, TextAnchor.MiddleCenter),
                "L3 / F6  CERRAR      ARRIBA / ABAJO  ELEGIR      Z / A  ASIGNAR", "L3 / F6  CLOSE      UP / DOWN  SELECT      Z / A  ASSIGN");
            controls.color = new Color(0.7f, 0.7f, 0.73f, 1f);
            CreateTabLabels(smallSize);
            CreateMilestonesPage(bodySize, smallSize);
            CreateSkillsPage(bodySize, smallSize);
            CreateSummaryPage(bodySize, smallSize);
            SetStatsTab(0);
            RefreshStatsPage();
        }

        // 0.0.76: 5 hitos (10, 20, 30, 40, 50), un rombo al final de cada segmento de la barra de progreso.
        private static readonly int[] MilestoneThresholds = { 10, 20, 30, 40, 50 };
        private Image[][] statMilestoneGems;

        // 0.1.91: barra continua con extremos redondos (como las demas barras del mod), un poco mas a la izquierda para
        // dejar sitio al rombo de nivel; los rombos de los hitos van sobre ella en 10, 20, 30, 40 y 50.
        private const float StatBarLeft = 0.655f;
        private const float StatBarRight = 0.875f;
        private const float StatBarY = 0.46f;
        private const float StatBarThickness = 6f;
        private const float ExpPageBarThickness = 5f;

        private RectTransform CreateStatBar(RectTransform row)
        {
            RectTransform back = CreateRect("Bar", row, new Vector2(StatBarLeft, StatBarY), new Vector2(StatBarRight, StatBarY));
            back.sizeDelta = new Vector2(0f, StatBarThickness);
            Image backImage = back.gameObject.AddComponent<Image>();
            backImage.color = new Color(1f, 1f, 1f, 0.14f);
            backImage.raycastTarget = false;
            MakePill(backImage, StatBarThickness);
            Image fill = CreateDecorativeImage(back, "Fill", Vector2.zero, Vector2.one, TextBright);
            MakePill(fill, StatBarThickness);
            return fill.rectTransform;
        }

        private Image[] CreateMilestoneGems(RectTransform row, int stat)
        {
            Image[] gems = new Image[MilestoneThresholds.Length];
            statGemFx[stat] = new GemFx[MilestoneThresholds.Length];
            for (int g = 0; g < gems.Length; g++)
            {
                float x = StatBarLeft + (StatBarRight - StatBarLeft) * (g + 1f) / gems.Length;
                GemFx fx = CreateGemFx(row, "Milestone Gem " + g, new Vector2(x, StatBarY), 17f, 2.6f);
                statGemFx[stat][g] = fx;
                gems[g] = fx.Gem;
            }

            return gems;
        }

        // Rombo grande al final de la fila con el valor de la estadistica (un solo numero). Se va volviendo dorado con
        // cada punto y, al maximo, tiene detras una estrella de 4 puntas que brilla.
        private UiLabel CreateStatBadge(RectTransform row, int stat, float bodySize)
        {
            const float badgeSize = 62f;
            GemFx fx = CreateGemFx(row, "Level Badge", new Vector2(0.945f, 0.5f), badgeSize, 2.3f);
            fx.Gem.sprite = IconFactory.Get(IconKind.DiamondFill);
            fx.Gem.color = new Color(0.02f, 0.02f, 0.025f, 0.9f);
            Image ring = CreateDecorativeImage(fx.Gem.rectTransform, "Ring", Vector2.zero, Vector2.one, TextNormal);
            ring.sprite = IconFactory.Get(IconKind.DiamondRing);
            ring.preserveAspect = true;
            statBadgeRings[stat] = ring;
            statBadgeFx[stat] = fx;
            UiLabel number = CreateAnchoredLabel(
                fx.Gem.rectTransform, "Number", "", Vector2.zero, Vector2.one, bodySize * 0.9f, TextAnchor.MiddleCenter, LabelFont.Heading);
            number.CenterByGeometry();
            number.AddShadow();
            return number;
        }

        // Linea fina que se desvanece en los extremos, opcionalmente con un rombo en el centro.
        private void CreateDivider(RectTransform parent, string name, float y, float x0, float x1, bool diamond)
        {
            Image line = CreateDecorativeImage(
                parent, name, new Vector2(x0, y), new Vector2(x1, y), new Color(1f, 1f, 1f, diamond ? 0.55f : 0.13f));
            line.sprite = FadeLineSprite();
            line.rectTransform.sizeDelta = new Vector2(0f, diamond ? 2f : 1.5f);
            if (diamond)
            {
                RectTransform gem = CreateRect(name + " Gem", parent, new Vector2((x0 + x1) * 0.5f, y), new Vector2((x0 + x1) * 0.5f, y));
                gem.sizeDelta = new Vector2(14f, 14f);
                Image gemImage = gem.gameObject.AddComponent<Image>();
                gemImage.sprite = IconFactory.Get(IconKind.DiamondFill);
                gemImage.color = new Color(0.96f, 0.94f, 0.88f, 0.9f);
                gemImage.raycastTarget = false;
            }
        }

        private void RefreshStatsPage()
        {
            ProgressionData data = RpgMod.SaveData;
            if (statsPanel == null || data == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 4.2f);
            bool atBench = RpgMod.IsAtBench();
            bool atCap = data.Level >= data.LevelCap && data.AscensionRank < ProgressionData.MaxAscensionRank;
            bool hasPoints = data.StatPoints > 0;

            levelLabel.text = Loc.T("NIVEL ", "LEVEL ") + data.Level + " / " + data.LevelCap;
            levelLabel.color = TextBright;
            if (data.Level >= ProgressionData.MaxLevel)
            {
                experienceLabel.text = Loc.T("NIVEL MÁXIMO", "MAX LEVEL");
                experienceLabel.color = AscendGold;
            }
            else if (data.Level >= data.LevelCap)
            {
                experienceLabel.text = atCap
                    ? "EXP " + data.Experience + Loc.T(" GUARDADA   ·   TOPE ALCANZADO, ASCIENDE EN UN BANCO", " STORED   ·   LEVEL CAP REACHED, ASCEND AT A BENCH")
                    : "EXP " + data.Experience + Loc.T(" GUARDADA", " STORED");
                experienceLabel.color = atCap
                    ? new Color(AscendGold.r, AscendGold.g, AscendGold.b, 0.7f + 0.3f * pulse)
                    : TextNormal;
            }
            else
            {
                experienceLabel.text = "EXP " + data.Experience + " / " + data.ExperienceForNextLevel;
                experienceLabel.color = TextNormal;
            }

            float progress = data.Level >= data.LevelCap
                ? 1f
                : Mathf.Clamp01((float)data.Experience / data.ExperienceForNextLevel);
            experienceFill.anchorMax = new Vector2(progress, 1f);
            experienceFill.offsetMax = Vector2.zero;
            experienceHead.anchorMin = new Vector2(progress, 0.5f);
            experienceHead.anchorMax = new Vector2(progress, 0.5f);
            experienceHead.anchoredPosition = Vector2.zero;

            pointsLabel.text = Loc.T("PUNTOS DISPONIBLES   ", "POINTS AVAILABLE   ") + data.StatPoints + Loc.T("      ASCENSO   ", "      ASCENSION   ") + data.AscensionPoints;
            pointsLabel.color = !hasPoints
                ? TextDim
                : atBench ? Color.Lerp(TextBright, AscendGold, pulse * 0.7f) : TextBright;

            string respecNotice = RespecNoticeOverride();
            benchNotice.text = respecNotice ?? (atBench
                ? (hasPoints ? Loc.T("Descansando en un banco: elige dónde asignar tus puntos", "Resting at a bench: choose where to assign your points") : Loc.T("Descansando en un banco", "Resting at a bench"))
                : Loc.T("Descansa en un banco para asignar puntos o ascender", "Rest at a bench to assign points or ascend"));
            benchNotice.color = respecNotice != null ? AscendGold : atBench ? TextNormal : TextDim;

            float cursorOffset = Mathf.Sin(now * 5f) * 4f;
            for (int i = 0; i < StatKinds.Length; i++)
            {
                int value = data.GetStat(StatKinds[i]);
                bool selected = selectedStatIndex == i;
                bool canSpend = atBench && hasPoints && value < data.StatCap;
                statLabels[i].text = StatNames[i];
                statDescriptions[i].text = DescribeStat(StatKinds[i], data);
                statMilestoneLabels[i].text = DescribeNextMilestone(StatKinds[i], data);
                statValueLabels[i].text = value.ToString();
                // Sin iconos: el nombre seleccionado late en dorado cuando se puede asignar un punto.
                statLabels[i].color = selected
                    ? (canSpend ? Color.Lerp(TextBright, AscendGold, pulse * 0.6f) : TextBright)
                    : TextNormal;
                // 0.1.91: de blanco a dorado con cada punto; al maximo, dorado con la estrella detras.
                float toGold = data.StatCap > 0 ? Mathf.Clamp01((float)value / data.StatCap) : 0f;
                Color badgeColor = Color.Lerp(new Color(0.9f, 0.89f, 0.86f, 1f), AscendGold, toGold);
                if (!selected && value < data.StatCap)
                {
                    badgeColor = Color.Lerp(badgeColor, TextDim, 0.25f);
                }

                statValueLabels[i].color = value >= data.StatCap ? Color.Lerp(AscendGold, Color.white, 0.15f) : badgeColor;
                statBadgeRings[i].color = badgeColor;
                statBullets[i].sprite = GemSprite(value >= data.StatCap);
                statBullets[i].color = Color.Lerp(badgeColor, Color.white, 0.1f);
                if (statLastValues[i] != 0 && value > statLastValues[i] && value < data.StatCap)
                {
                    Pulse(statBadgeFx[i], now, 0.35f);   // pequeño pulso con cada punto
                }

                statLastValues[i] = value;
                AnimateGemFx(statBadgeFx[i], value >= data.StatCap, now, 1f, 1f);
                statDescriptions[i].color = selected ? TextNormal : TextDim;
                statMilestoneLabels[i].color = selected ? new Color(0.72f, 0.7f, 0.64f, 1f) : new Color(0.5f, 0.5f, 0.52f, 1f);
                statAccents[i].color = new Color(1f, 1f, 1f, selected ? 0.07f : 0f);
                SetCursor(statCursorLeft[i], statCursorRight[i], selected, cursorOffset);
                float fraction = data.StatCap > 0 ? Mathf.Clamp01((float)value / data.StatCap) : 0f;
                statBarFills[i].gameObject.SetActive(value > 0);
                Image barFill = statBarFills[i].GetComponent<Image>();
                if (barFill != null)
                {
                    barFill.color = value >= data.StatCap ? AscendGold : TextBright;
                }

                statBarFills[i].anchorMax = new Vector2(fraction, 1f);
                statBarFills[i].offsetMax = Vector2.zero;

                // Rombos de hitos sobre la barra: rellenos = hitos conseguidos (10, 20, 30, 40, 50).
                for (int g = 0; g < statMilestoneGems[i].Length; g++)
                {
                    bool has = value >= MilestoneThresholds[g];
                    statMilestoneGems[i][g].sprite = GemSprite(has);
                    statMilestoneGems[i][g].color = has ? AscendGold : new Color(0.75f, 0.75f, 0.75f, selected ? 0.75f : 0.55f);
                    AnimateGemFx(statGemFx[i][g], has, now);
                }

                statButtons[i].interactable = true;
            }

            RefreshAscension(data, atBench, atCap, pulse, cursorOffset);
            ForgetLostMilestones(data);
        }

        // 0.1.92: al reasignar puntos, los hitos perdidos dejan de contar como vistos aunque no se entre en HITOS; asi,
        // al recuperarlos, su bloqueo se vuelve a romper (antes a veces no salia la animacion).
        private static void ForgetLostMilestones(ProgressionData data)
        {
            for (int m = 0; m < RpgMod.Milestones.Length; m++)
            {
                Milestone milestone = RpgMod.Milestones[m];
                if (data.GetStat(milestone.Stat) >= milestone.Threshold)
                {
                    continue;
                }

                if (data.SeenMilestones.Remove(RpgMod.MilestoneId(milestone)))
                {
                    RpgMod.MarkProgressDirtyPublic();
                }
            }
        }

        private void RefreshAscension(ProgressionData data, bool atBench, bool atCap, float pulse, float cursorOffset)
        {
            bool selected = selectedStatIndex == StatKinds.Length;
            bool maxed = data.AscensionRank >= ProgressionData.MaxAscensionRank;
            bool affordable = PlayerData.instance != null && PlayerData.instance.geo >= data.AscensionGeoCost;
            int cost = data.AscensionGeoCost;
            ascensionButton.interactable = true;
            ascensionLabel.text = maxed ? Loc.T("ASCENSIÓN MÁXIMA", "MAX ASCENSION") : Loc.T("ASCENDER", "ASCEND");
            ascensionCost.text = maxed ? string.Empty : cost + " " + Loc.T("GEO", "GEO");

            int nextCap = Mathf.Min(ProgressionData.MaxLevel, data.LevelCap + 10);
            ascensionNote.text = maxed ? string.Empty : Loc.T("Habilidades en la pestaña ASCENSIÓN", "Skills are in the ASCENSION tab");
            if (maxed)
            {
                ascensionDetail.text = Loc.T("Has alcanzado el nivel 50", "You have reached level 50");
            }
            else if (!atCap)
            {
                ascensionDetail.text = Loc.T("Sube el tope de nivel a ", "Raises the level cap to ") + nextCap + Loc.T("   ·   disponible en el nivel ", "   ·   available at level ") + data.LevelCap;
            }
            else if (!affordable)
            {
                ascensionDetail.text = Loc.T("Tope alcanzado   ·   necesitas ", "Cap reached   ·   you need ") + cost + " " + Loc.T("Geo", "Geo");
            }
            else if (!atBench)
            {
                ascensionDetail.text = Loc.T("Tope alcanzado   ·   asciende en un banco", "Cap reached   ·   ascend at a bench");
            }
            else
            {
                ascensionDetail.text = Loc.T("Tope alcanzado   ·   asciende para llegar al nivel ", "Cap reached   ·   ascend to reach level ") + nextCap;
            }

            // Cuando hace falta ascender, la opcion brilla en dorado y late aunque no este seleccionada.
            Color glow = atCap && !maxed
                ? new Color(AscendGold.r, AscendGold.g, AscendGold.b, 0.08f + 0.1f * pulse + (selected ? 0.05f : 0f))
                : new Color(1f, 1f, 1f, selected ? 0.07f : 0f);
            ascensionGlow.color = glow;
            Color main = atCap && !maxed
                ? Color.Lerp(AscendGold, Color.white, (selected ? 0.25f : 0f) + pulse * 0.2f)
                : selected ? TextBright : TextDim;
            ascensionLabel.color = main;
            ascensionDetail.color = atCap && !maxed ? TextNormal : selected ? TextNormal : TextDim;
            ascensionNote.color = selected ? new Color(0.72f, 0.7f, 0.64f, 1f) : new Color(0.5f, 0.5f, 0.52f, 1f);
            ascensionCost.color = maxed ? TextDim : atCap && !affordable ? WarnRed : main;
            SetCursor(ascensionCursorLeft, ascensionCursorRight, selected, cursorOffset);
            if (ascensionCursorLeft.enabled && atCap && !maxed)
            {
                ascensionCursorLeft.color = AscendGold;
                ascensionCursorRight.color = AscendGold;
            }
        }

        private static void SetCursor(Image left, Image right, bool visible, float offset)
        {
            left.enabled = visible;
            right.enabled = visible;
            if (!visible)
            {
                return;
            }

            left.color = TextBright;
            right.color = TextBright;
            left.rectTransform.anchoredPosition = new Vector2(offset, 0f);
            right.rectTransform.anchoredPosition = new Vector2(-offset, 0f);
        }

        // Brillo horizontal suave (se desvanece hacia los bordes) para la opcion seleccionada.
        private static Sprite GlowSprite()
        {
            if (glowSprite != null)
            {
                return glowSprite;
            }

            const int width = 256;
            const int height = 64;
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height * 2f - 1f;
                float vertical = 1f - v * v;
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    float horizontal = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.4f);
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(horizontal * vertical) * 255f);
                    pixels[y * width + x] = new Color32(255, 255, 255, alpha);
                }
            }

            glowSprite = CreateRuntimeSprite(pixels, width, height, "HollowKnightRPG Glow");
            return glowSprite;
        }

        // Linea que se desvanece en ambos extremos (separadores).
        private static Sprite FadeLineSprite()
        {
            if (fadeLineSprite != null)
            {
                return fadeLineSprite;
            }

            const int width = 256;
            const int height = 4;
            Color32[] pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 1.4f) * 255f);
                for (int y = 0; y < height; y++)
                {
                    pixels[y * width + x] = new Color32(255, 255, 255, alpha);
                }
            }

            fadeLineSprite = CreateRuntimeSprite(pixels, width, height, "HollowKnightRPG Fade Line");
            return fadeLineSprite;
        }

        private static Sprite gemFilledSprite;
        private static Sprite gemRingSprite;

        // Rombo pequeño para los hitos y niveles: suavizado y con mipmaps para que se vea limpio a 12-16 px
        // (el icono grande de 160 px se pixelaba al reducirlo tanto).
        internal static Sprite GemSprite(bool filled)
        {
            Sprite cached = filled ? gemFilledSprite : gemRingSprite;
            if (cached != null)
            {
                return cached;
            }

            const int size = 64;
            Color32[] pixels = new Color32[size * size];
            float aa = 2.2f / size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    float v = ((y + 0.5f) / size) * 2f - 1f;
                    // 0.1.0: esquinas redondeadas.
                    float outerD = IconFactory.RoundedDiamond(u, v, 0f, 0f, 0.9f, 0.16f);
                    float outer = Mathf.Clamp01(-outerD / aa + 0.5f);
                    float alpha = outer;
                    if (!filled)
                    {
                        float innerD = IconFactory.RoundedDiamond(u, v, 0f, 0f, 0.5f, 0.08f);
                        float inner = Mathf.Clamp01(-innerD / aa + 0.5f);
                        alpha = outer * (1f - inner) + inner * 0.12f;
                    }

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.name = filled ? "HollowKnightRPG Gem" : "HollowKnightRPG Gem Ring";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = texture.name;
            if (filled)
            {
                gemFilledSprite = sprite;
            }
            else
            {
                gemRingSprite = sprite;
            }

            return sprite;
        }

        private static Sprite CreateRuntimeSprite(Color32[] pixels, int width, int height, string name)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = name;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            return sprite;
        }
    }
}
