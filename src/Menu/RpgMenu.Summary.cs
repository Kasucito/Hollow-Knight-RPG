using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace HollowKnightRPG
{
    // Pestaña RESUMEN: los valores del Caballero en el juego original y con el mod, lado a lado.
    // Se abre con derecha (o RT / R1) desde la pagina de estadisticas y se vuelve con izquierda o cancelar.
    public sealed partial class RpgMenu
    {
        private int statsTab;
        private RectTransform summaryContent;
        private UiLabel tabLeftLabel;
        private UiLabel tabRightLabel;
        private readonly List<SummaryLine> summaryLines = new List<SummaryLine>();
        private UiLabel summaryPerks;

        private sealed class SummaryLine
        {
            internal string Key;
            internal UiLabel Name;
            internal UiLabel Value;
        }


        private void CreateTabLabels(float smallSize)
        {
            tabLeftLabel = CreateAnchoredLabel(
                statsPanel, "Tab Stats", "ESTADÍSTICAS", new Vector2(0.03f, 0.875f),
                new Vector2(0.3f, 0.92f), smallSize, TextAnchor.MiddleLeft, LabelFont.Heading);
            tabRightLabel = CreateAnchoredLabel(
                statsPanel, "Tab Summary", "RESUMEN", new Vector2(0.7f, 0.875f),
                new Vector2(0.97f, 0.92f), smallSize, TextAnchor.MiddleRight, LabelFont.Heading);
            tabLeftLabel.AddShadow();
            tabRightLabel.AddShadow();
        }

        private void SetStatsTab(int tab)
        {
            statsTab = (tab + TabCount) % TabCount;
            if (statsContent != null)
            {
                statsContent.gameObject.SetActive(statsTab == TabStats);
            }

            if (milestonesContent != null)
            {
                milestonesContent.gameObject.SetActive(statsTab == TabMilestones);
            }

            if (skillsContent != null)
            {
                skillsContent.gameObject.SetActive(statsTab == TabSkills);
            }

            if (summaryContent != null)
            {
                summaryContent.gameObject.SetActive(statsTab == TabSummary);
            }

            if (statsHeading != null)
            {
                statsHeading.text = TabNames[statsTab];
            }

            if (tabLeftLabel != null)
            {
                // Como en el inventario del juego: en cada esquina, el nombre de la pestaña vecina.
                tabLeftLabel.text = "‹  " + TabNames[(statsTab + TabCount - 1) % TabCount];
                tabRightLabel.text = TabNames[(statsTab + 1) % TabCount] + "  ›";
                tabLeftLabel.color = TextNormal;
                tabRightLabel.color = TextNormal;
            }

            if (statsControls != null)
            {
                switch (statsTab)
                {
                    case TabStats:
                        statsControls.text = Loc.T("L3 / F6  CERRAR     ARRIBA / ABAJO  ELEGIR     Z / A  ASIGNAR     R / Y  REASIGNAR     IZQ. / DER.  PESTAÑAS", "L3 / F6  CLOSE     UP / DOWN  SELECT     Z / A  ASSIGN     R / Y  RESPEC     LEFT / RIGHT  TABS");
                        break;
                    case TabSkills:
                        statsControls.text = Loc.T("L3 / F6  CERRAR     ARRIBA / ABAJO  ELEGIR     Z / A  COMPRAR / MEJORAR     IZQ. / DER.  PESTAÑAS", "L3 / F6  CLOSE     UP / DOWN  SELECT     Z / A  BUY / UPGRADE     LEFT / RIGHT  TABS");
                        break;
                    default:
                        statsControls.text = Loc.T("L3 / F6  CERRAR     IZQUIERDA / DERECHA  PESTAÑAS", "L3 / F6  CLOSE     LEFT / RIGHT  TABS");
                        break;
                }
            }

            RefreshCurrentTab();
        }

        private void RefreshCurrentTab()
        {
            switch (statsTab)
            {
                case TabMilestones:
                    RefreshMilestonesPage();
                    break;
                case TabSkills:
                    RefreshSkillsPage();
                    break;
                case TabSummary:
                    RefreshSummaryPage();
                    break;
            }
        }

        private void CreateSummaryPage(float bodySize, float smallSize)
        {
            summaryContent = CreateRect("Summary Content", statsPanel, Vector2.zero, Vector2.one);
            // 1.0.2: con Localize para que cambie con el idioma (se quedaba en el idioma en que se creo el menu).
            UiLabel legend = Localize(CreateAnchoredLabel(
                summaryContent, "Legend", string.Empty, new Vector2(0.1f, 0.79f),
                new Vector2(0.9f, 0.835f), smallSize, TextAnchor.MiddleCenter, LabelFont.Heading),
                "JUEGO ORIGINAL   →   CON EL MOD", "ORIGINAL GAME   →   WITH THE MOD");
            legend.color = TextDim;

            string[][] left =
            {
                new[] { "#", "COMBATE", "COMBAT" },
                new[] { "nail", "Daño del aguijón", "Nail damage" },
                new[] { "crit", "Golpe crítico", "Critical hit" },
                new[] { "cooldown", "Tiempo entre golpes", "Time between strikes" },
                new[] { "knock", "Retroceso causado", "Knockback dealt" },
                new[] { "#", "HECHIZOS Y ALMA", "SPELLS AND SOUL" },
                new[] { "spell", "Daño de hechizos", "Spell damage" },
                new[] { "fireball", "Espíritu vengativo", "Vengeful Spirit" },
                new[] { "quake", "Salto desolador", "Desolate Dive" },
                new[] { "scream", "Espectros aulladores", "Howling Wraiths" },
                new[] { "cost", "Alma por hechizo", "Soul per spell" },
                new[] { "mp", "Alma máxima", "Max soul" }
            };
            string[][] right =
            {
                new[] { "#", "VIDA", "LIFE" },
                new[] { "masks", "Máscaras", "Masks" },
                new[] { "regen", "Regeneración", "Regeneration" },
                new[] { "focus", "Curar 1 máscara", "Heal 1 mask" },
                new[] { "resist", "Resistencia al retroceso", "Knockback resistance" },
                new[] { "#", "RECOMPENSAS Y ENEMIGOS", "REWARDS AND ENEMIES" },
                new[] { "exp", "EXP por enemigo", "EXP per enemy" },
                new[] { "geo", "Geo por enemigo", "Geo per enemy" },
                new[] { "enemyres", "Resistencia de enemigos", "Enemy resistance" }
            };

            CreateSummaryColumn(left, 0.06f, 0.48f, bodySize, smallSize);
            CreateSummaryColumn(right, 0.52f, 0.94f, bodySize, smallSize);

            // Hitos alcanzados y habilidades de ascension, a lo ancho.
            UiLabel perksTitle = CreateAnchoredLabel(summaryContent, "Perks Title", "",
                new Vector2(0.06f, 0.27f), new Vector2(0.94f, 0.306f), bodySize * 0.82f, TextAnchor.MiddleLeft, LabelFont.Heading);
            Localize(perksTitle, "HITOS Y HABILIDADES", "MILESTONES AND SKILLS");
            perksTitle.color = TextBright;
            perksTitle.AddShadow();
            CreateDivider(summaryContent, "Perks Line", 0.272f, 0.06f, 0.94f, false);
            summaryPerks = CreateAnchoredLabel(summaryContent, "Perks", "", new Vector2(0.07f, 0.185f),
                new Vector2(0.93f, 0.266f), smallSize, TextAnchor.UpperLeft);
            summaryPerks.color = TextNormal;
        }

        private void CreateSummaryColumn(string[][] rows, float x0, float x1, float bodySize, float smallSize)
        {
            // 0.1.91: filas un poco mas juntas y todo un poco mas arriba: queda centrado entre la leyenda y el adorno de
            // abajo del inventario (antes la ultima linea lo pisaba).
            const float rowHeight = 0.037f;   // 0.0.74: 11 filas a la izquierda (los 3 hechizos)
            float y = 0.775f;
            for (int i = 0; i < rows.Length; i++)
            {
                string key = rows[i][0];
                if (key == "#")
                {
                    if (i > 0)
                    {
                        y -= rowHeight * 0.45f;
                    }

                    UiLabel section = CreateAnchoredLabel(
                        summaryContent, "Section " + rows[i][1], "", new Vector2(x0, y - rowHeight),
                        new Vector2(x1, y), bodySize * 0.82f, TextAnchor.MiddleLeft, LabelFont.Heading);
                    Localize(section, rows[i][1], rows[i][2]);
                    section.color = TextBright;
                    section.AddShadow();
                    CreateDivider(summaryContent, "Section Line " + rows[i][1], y - rowHeight + 0.004f, x0, x1, false);
                    y -= rowHeight;
                    continue;
                }

                UiLabel name = CreateAnchoredLabel(
                    summaryContent, "Name " + key, "", new Vector2(x0 + 0.01f, y - rowHeight),
                    new Vector2(x0 + (x1 - x0) * 0.55f, y), smallSize * 1.02f, TextAnchor.MiddleLeft);
                Localize(name, rows[i][1], rows[i][2]);
                name.color = TextNormal;
                UiLabel value = CreateAnchoredLabel(
                    summaryContent, "Value " + key, string.Empty, new Vector2(x0 + (x1 - x0) * 0.45f, y - rowHeight),
                    new Vector2(x1, y), smallSize * 1.02f, TextAnchor.MiddleRight);
                value.color = TextNormal;
                summaryLines.Add(new SummaryLine { Key = key, Name = name, Value = value });
                y -= rowHeight;
            }
        }

        private void RefreshSummaryPage()
        {
            ProgressionData data = RpgMod.SaveData;
            PlayerData player = PlayerData.instance;
            HeroController hero = HeroController.instance;
            if (summaryContent == null || data == null || player == null)
            {
                return;
            }

            bool quickSlash = player.GetBool("equippedCharm_32");
            bool quickFocus = player.GetBool("equippedCharm_7");
            bool spellTwister = player.GetBool("equippedCharm_33");

            for (int i = 0; i < summaryLines.Count; i++)
            {
                SummaryLine line = summaryLines[i];
                string text;
                bool visible = true;
                bool locked = false;
                switch (line.Key)
                {
                    case "nail":
                        text = Compare(Num(player.nailDamage), Num(player.nailDamage * (1f + data.PowerDamageBonus)));
                        break;
                    case "crit":
                        text = Compare("0%", Pct(data.CriticalChance) + "%") +
                            (data.CriticalChance > 0f ? "  (x" + Num(data.CriticalMultiplierNow) + ")" : string.Empty);
                        break;
                    case "cooldown":
                        float cooldown = hero != null
                            ? (quickSlash ? hero.ATTACK_COOLDOWN_TIME_CH : hero.ATTACK_COOLDOWN_TIME)
                            : (quickSlash ? 0.25f : 0.41f);
                        // Tres decimales: con pocos puntos la mejora es de milesimas y con dos no se veia.
                        text = Compare(Num3(cooldown) + " s", Num3(cooldown / (1f + data.AttackSpeedBonus)) + " s");
                        break;
                    case "knock":
                        text = Compare("100%", Pct(1f + data.PowerKnockbackBonus) + "%");
                        break;
                    case "spell":
                        text = Compare("100%", Pct(1f + data.SpellDamageBonus) + "%");
                        break;
                    // 0.0.74: los tres hechizos. Sin conseguir salen apagados como bloqueados; al conseguirlos o
                    // mejorarlos (nivel 2) cambian de nombre y de daño solos, porque se leen del juego cada frame.
                    // Daño del juego original sin Piedra del Chamán (wiki).
                    case "fireball":
                        locked = player.fireballLevel <= 0;
                        line.Name.text = player.fireballLevel >= 2 ? Loc.T("Alma sombría", "Shade Soul") : Loc.T("Espíritu vengativo", "Vengeful Spirit");
                        text = SpellLine(locked, player.fireballLevel >= 2 ? 30 : 15, data);
                        break;
                    case "quake":
                        locked = player.quakeLevel <= 0;
                        line.Name.text = player.quakeLevel >= 2 ? Loc.T("Oscuridad descendente", "Descending Dark") : Loc.T("Salto desolador", "Desolate Dive");
                        text = SpellLine(locked, player.quakeLevel >= 2 ? 60 : 35, data);
                        break;
                    case "scream":
                        locked = player.screamLevel <= 0;
                        line.Name.text = player.screamLevel >= 2 ? Loc.T("Chillido del Abismo", "Abyss Shriek") : Loc.T("Espectros aulladores", "Howling Wraiths");
                        text = SpellLine(locked, player.screamLevel >= 2 ? 80 : 39, data);
                        break;
                    case "cost":
                        int cost = spellTwister ? 24 : 33;
                        // 0.0.96: con el hito de Alma 10 (-3) ademas del -0,2% por punto, igual que en el juego.
                        int discount = Mathf.Min(cost - 1, Mathf.FloorToInt(cost * data.SoulCostReduction) +
                            RpgMod.SpellCostMilestoneDiscount(cost));
                        text = Compare(cost.ToString(), (cost - discount).ToString());
                        break;
                    case "mp":
                        text = (player.maxMP + player.MPReserveMax).ToString();
                        break;
                    case "masks":
                        text = player.maxHealth.ToString();
                        break;
                    case "regen":
                        text = Compare(Loc.T("no", "none"), data.Vitality > 0
                            ? Loc.T("1 cada ", "1 every ") + Mathf.RoundToInt(data.RegenerationInterval) + " s"
                            : Loc.T("no", "none"));
                        break;
                    case "focus":
                        float focus = RpgMod.GetBaseFocusSeconds(quickFocus);
                        text = Compare(Num(focus) + " s", Num(focus / (1f + data.FocusSpeedBonus)) + " s");
                        break;
                    case "resist":
                        text = Compare("0%", Pct(data.VitalityKnockbackResistance) + "%");
                        break;
                    case "exp":
                        text = Compare("100%", Pct((1f + data.ExperienceBonus) * (1f + data.WorldExperienceBonus)) + "%");
                        break;
                    case "geo":
                        text = Compare("100%", Pct(1f + data.GeoBonus) + "%");
                        break;
                    case "enemyres":
                        text = Compare("0%", Pct(1f - data.WorldEnemyDamageReduction) + "%");
                        break;
                    default:
                        text = string.Empty;
                        break;
                }

                line.Name.gameObject.SetActive(visible);
                line.Value.gameObject.SetActive(visible);
                line.Value.text = text;
                line.Name.color = locked ? SummaryLockedColor : TextNormal;
                line.Value.color = locked ? SummaryLockedColor : TextNormal;
            }

            if (summaryPerks != null)
            {
                // 0.0.76: con 20 hitos la lista no cabe: se resume por estadistica (detalle en la pestaña HITOS).
                List<string> reached = new List<string>();
                for (int i = 0; i < StatKinds.Length; i++)
                {
                    reached.Add(StatNames[i].Substring(0, 1) + StatNames[i].Substring(1).ToLowerInvariant() + " " +
                        RpgMod.MilestonesReached(data, StatKinds[i]) + "/5");
                }

                string skills = SkillListText(data);
                summaryPerks.text = Loc.T("Hitos: ", "Milestones: ") + string.Join("  ·  ", reached.ToArray()) +
                    Loc.T("\n<color=#FFDB85>Habilidades: ", "\n<color=#FFDB85>Skills: ") + (skills.Length > 0 ? skills : Loc.T("ninguna", "none")) +
                    Loc.T("</color>   ·   Puntos de ascenso: ", "</color>   ·   Ascension points: ") + data.AscensionPoints;
            }
        }

        private static readonly Color SummaryLockedColor = new Color(0.6f, 0.58f, 0.55f, 0.35f);

        // Daño total de un hechizo (todos sus golpes): original -> con el bono de Alma. Bloqueado si aun no se tiene.
        private static string SpellLine(bool locked, int damage, ProgressionData data)
        {
            return locked ? Loc.T("bloqueado", "locked") : Compare(Num(damage), Num(damage * (1f + data.SpellDamageBonus)));
        }

        // "original  →  mod", con el valor del mod en dorado cuando cambia.
        private static string Compare(string original, string modded)
        {
            if (original == modded)
            {
                return original;
            }

            return original + "   →   <color=#FFDB85>" + modded + "</color>";
        }

        private static string Num(float value)
        {
            string text = value.ToString("0.##", CultureInfo.InvariantCulture);
            return Loc.Decimal(text);
        }

        private static string Num3(float value)
        {
            string text = value.ToString("0.000", CultureInfo.InvariantCulture);
            return Loc.Decimal(text);
        }

        private static string Pct(float value)
        {
            return Num(Mathf.Round(value * 10000f) / 100f);
        }
    }
}
