using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HollowKnightRPG
{
    // Hitos de estadistica, arbol de ascension y reasignacion de puntos (version 0.0.57).
    //  - Hitos: al llegar a 10, 25 y 50 puntos en una estadistica se desbloquea un efecto (pestaña HITOS).
    //  - Arbol de ascension: los puntos de ascenso (solo de jefes principales) compran habilidades permanentes,
    //    algunas con varios niveles (pestaña ASCENSION). Se compran sentado en un banco.
    //  - Reasignar: en un banco, devuelve todos los puntos de estadistica por Geo (150, 300, 450...).
    internal sealed class Milestone
    {
        internal StatKind Stat;
        internal int Threshold;
        // 0.1.93: en español y en ingles (segun el idioma del juego).
        internal string NameEs, NameEn, ShortEs, ShortEn, DescriptionEs, DescriptionEn;
        internal string Name { get { return Loc.T(NameEs, NameEn); } }
        internal string Short { get { return Loc.T(ShortEs, ShortEn); } }
        internal string Description { get { return Loc.T(DescriptionEs, DescriptionEn); } }
    }

    // Habilidad del arbol de ascension (0.0.66): cada nivel tiene su coste en puntos de ascenso y el nivel
    // del Caballero con el que se desbloquea. Levels[i] = efecto TOTAL con el nivel i+1.
    internal sealed class Skill
    {
        internal string Id;
        internal string NameEs, NameEn, BranchEs, BranchEn;
        internal int[] Costs;
        internal int[] Unlocks;
        internal string[] LevelsEs, LevelsEn;
        internal string Name { get { return Loc.T(NameEs, NameEn); } }
        internal string Branch { get { return Loc.T(BranchEs, BranchEn); } }
        internal string[] Levels { get { return Loc.Spanish ? LevelsEs : LevelsEn; } }
        internal int MaxLevel { get { return Costs.Length; } }
    }

    public sealed partial class RpgMod
    {
        // 0.0.76: 5 hitos por estadistica, uno cada 10 puntos.
        internal static readonly Milestone[] Milestones =
        {
            M(StatKind.Power, 10, "Filo", "Edge", "aguijón +5%", "nail +5%",
                "Los golpes de aguijón hacen un 5% más de daño.", "Nail strikes deal 5% more damage."),
            M(StatKind.Power, 20, "Tercer golpe", "Third strike", "cada 3.er golpe +20%", "every 3rd hit +20%",
                "Cada 3.er golpe seguido al mismo enemigo: +20%.", "Every 3rd hit in a row on the same enemy: +20%."),
            M(StatKind.Power, 30, "Golpe brutal", "Brutal blow", "críticos x2", "critical x2",
                "Los críticos hacen x2 en vez de x1,75.", "Critical hits deal x2 instead of x1.75."),
            M(StatKind.Power, 40, "Rematar", "Finisher", "+20% a enemigos débiles", "+20% to weakened foes",
                "Aguijón +20% a enemigos bajo el 30% de vida.", "Nail +20% to enemies below 30% health."),
            M(StatKind.Power, 50, "Precisión", "Precision", "+5% de crítico", "+5% critical chance",
                "+5% de probabilidad de crítico.", "+5% critical hit chance."),
            M(StatKind.Speed, 10, "Paso ligero", "Light step", "dash 15% más rápido", "dash 15% faster",
                "El dash se recarga un 15% más rápido.", "Dash recharges 15% faster."),
            M(StatKind.Speed, 20, "Contraataque", "Counter", "golpe tras dash +20%", "hit after dash +20%",
                "Primer golpe en los 0,6 s tras un dash: +20%.", "First hit within 0.6 s after a dash: +20%."),
            M(StatKind.Speed, 30, "Reflejos", "Reflexes", "contraataque durante 1 s", "counter lasts 1 s",
                "El contraataque dura 1 s tras el dash.", "The counter window lasts 1 s after a dash."),
            M(StatKind.Speed, 40, "Viento", "Gale", "dash 30%, contraataque +35%", "dash 30%, counter +35%",
                "Dash 30% más rápido y contraataque +35%.", "Dash 30% faster and counter +35%."),
            M(StatKind.Speed, 50, "Ritmo", "Rhythm", "golpes 5% más rápidos", "strikes 5% faster",
                "Los golpes de aguijón son un 5% más rápidos.", "Nail strikes are 5% faster."),
            M(StatKind.Vitality, 10, "Alma serena", "Serene soul", "curarte da 8 de alma", "healing gives 8 soul",
                "Curarte con concentración te da 8 de alma.", "Healing with Focus gives you 8 soul."),
            M(StatKind.Vitality, 20, "Guardia", "Guard", "+0,25 s de invulnerabilidad", "+0.25 s invulnerability",
                "+0,25 s de invulnerabilidad tras un golpe.", "+0.25 s of invulnerability after being hit."),
            M(StatKind.Vitality, 30, "Recuperación", "Recovery", "regeneración 10% más rápida", "regeneration 10% faster",
                "Regeneración de máscaras un 10% más rápida.", "Mask regeneration is 10% faster."),
            M(StatKind.Vitality, 40, "Segundo aliento", "Second wind", "a 1 máscara, recuperas 1", "at 1 mask, recover 1",
                "Con 1 máscara recuperas otra (cada 90 s).", "At 1 mask you recover another (every 90 s)."),
            M(StatKind.Vitality, 50, "Sangre vital", "Lifeblood", "10% de curar al matar", "10% heal on kill",
                "10% de recuperar 1 máscara al derrotar.", "10% chance to recover 1 mask on a kill."),
            M(StatKind.Arcana, 10, "Ahorro", "Thrift", "hechizos -3 de alma", "spells -3 soul",
                "Cada hechizo cuesta 3 de alma menos.", "Each spell costs 3 less soul."),
            M(StatKind.Arcana, 20, "Eco del alma", "Soul echo", "aguijón +3 de alma", "nail +3 soul",
                "Cada golpe de aguijón da 3 de alma extra.", "Each nail hit gives 3 extra soul."),
            M(StatKind.Arcana, 30, "Poder arcano", "Arcane power", "hechizos +10%", "spells +10%",
                "Los hechizos hacen un 10% más de daño.", "Spells deal 10% more damage."),
            M(StatKind.Arcana, 40, "Hechizo crítico", "Spell critical", "hechizos críticos", "spell criticals",
                "Los hechizos también pueden ser críticos.", "Spells can also be critical hits."),
            M(StatKind.Arcana, 50, "Torrente", "Torrent", "matar con hechizo da 15 de alma", "spell kills give 15 soul",
                "Derrotar con un hechizo devuelve 15 de alma.", "Defeating an enemy with a spell restores 15 soul.")
        };

        private static Milestone M(StatKind stat, int threshold, string nameEs, string nameEn, string shortEs, string shortEn,
            string descriptionEs, string descriptionEn)
        {
            return new Milestone
            {
                Stat = stat, Threshold = threshold, NameEs = nameEs, NameEn = nameEn, ShortEs = shortEs, ShortEn = shortEn,
                DescriptionEs = descriptionEs, DescriptionEn = descriptionEn
            };
        }

        // 5 niveles de 1 punto que se desbloquean a los niveles 10, 20, 30, 40 y 50; Sabiduria, 3 niveles de 2 puntos
        // (niveles 15, 30 y 45). Todo el arbol cuesta 46 puntos y el juego da 29 (uno por jefe principal):
        // hay que elegir. Los valores por nivel salen de ProgressionData (SkillValue).
        private static readonly int[] TreeCosts = { 1, 1, 1, 1, 1 };
        private static readonly int[] TreeUnlocks = { 10, 20, 30, 40, 50 };

        private static Skill TreeSkill(string id, string nameEs, string nameEn, string branchEs, string branchEn,
            string formatEs, string formatEn, float perLevel, bool percent)
        {
            string[] es = new string[TreeCosts.Length];
            string[] en = new string[TreeCosts.Length];
            for (int i = 0; i < es.Length; i++)
            {
                float value = perLevel * (i + 1);
                int shown = percent ? Mathf.RoundToInt(value * 100f) : Mathf.RoundToInt(value);
                es[i] = string.Format(formatEs, shown);
                en[i] = string.Format(formatEn, shown);
            }

            return new Skill
            {
                Id = id, NameEs = nameEs, NameEn = nameEn, BranchEs = branchEs, BranchEn = branchEn,
                Costs = TreeCosts, Unlocks = TreeUnlocks, LevelsEs = es, LevelsEn = en
            };
        }

        internal static readonly Skill[] Skills =
        {
            TreeSkill("furia", "Furia", "Fury", "COMBATE", "COMBAT", "Con 2 máscaras o menos, el aguijón hace +{0}%",
                "At 2 masks or fewer, the nail deals +{0}%", ProgressionData.FuryPerLevel, true),
            TreeSkill("cazador", "Cazador", "Hunter", "COMBATE", "COMBAT", "+{0}% de daño a jefes y enemigos de élite",
                "+{0}% damage to bosses and elite enemies", ProgressionData.HunterPerLevel, true),
            TreeSkill("certero", "Ojo certero", "Keen eye", "COMBATE", "COMBAT", "+{0}% de probabilidad de crítico",
                "+{0}% critical hit chance", ProgressionData.CertainPerLevel, true),
            TreeSkill("sed", "Sed de alma", "Soul thirst", "COMBATE", "COMBAT", "Los golpes de aguijón dan +{0} de alma",
                "Nail hits give +{0} soul", ProgressionData.ThirstPerLevel, false),
            TreeSkill("hechicero", "Hechicero", "Sorcerer", "MAGIA Y VIDA", "MAGIC AND LIFE", "+{0}% de daño de hechizos",
                "+{0}% spell damage", ProgressionData.SorcererPerLevel, true),
            TreeSkill("serena", "Concentración serena", "Serene focus", "MAGIA Y VIDA", "MAGIC AND LIFE",
                "La concentración es un {0}% más rápida", "Focus is {0}% faster", ProgressionData.SerenePerLevel, true),
            TreeSkill("vigor", "Vigor", "Vigor", "MAGIA Y VIDA", "MAGIC AND LIFE", "La regeneración de máscaras es un {0}% más rápida",
                "Mask regeneration is {0}% faster", ProgressionData.VigorPerLevel, true),
            TreeSkill("codicia", "Codicia", "Greed", "FORTUNA", "FORTUNE", "+{0}% de Geo", "+{0}% Geo",
                ProgressionData.GreedPerLevel, true),
            new Skill
            {
                Id = "sabiduria", NameEs = "Sabiduría", NameEn = "Wisdom", BranchEs = "FORTUNA", BranchEn = "FORTUNE",
                Costs = new[] { 2, 2, 2 }, Unlocks = new[] { 15, 30, 45 },
                LevelsEs = new[] { "+10% de EXP", "+20% de EXP", "+30% de EXP" },
                LevelsEn = new[] { "+10% EXP", "+20% EXP", "+30% EXP" }
            }
        };

        internal static Skill FindSkill(string id)
        {
            for (int i = 0; i < Skills.Length; i++)
            {
                if (Skills[i].Id == id)
                {
                    return Skills[i];
                }
            }

            return null;
        }

        internal static string MilestoneId(Milestone milestone)
        {
            return milestone.Stat + "" + milestone.Threshold;
        }

        internal static void MarkProgressDirtyPublic()
        {
            if (instance != null)
            {
                instance.MarkProgressDirty();
            }
        }

        internal static int MilestonesReached(ProgressionData data, StatKind stat)
        {
            int count = 0;
            for (int i = 0; i < Milestones.Length; i++)
            {
                if (Milestones[i].Stat == stat && data.GetStat(stat) >= Milestones[i].Threshold)
                {
                    count++;
                }
            }

            return count;
        }

        // Proximo hito sin alcanzar de una estadistica (null si ya tiene los tres).
        internal static Milestone NextMilestone(ProgressionData data, StatKind stat)
        {
            for (int i = 0; i < Milestones.Length; i++)
            {
                if (Milestones[i].Stat == stat && data.GetStat(stat) < Milestones[i].Threshold)
                {
                    return Milestones[i];
                }
            }

            return null;
        }

        // Compra el siguiente nivel de una habilidad del arbol (en un banco, con puntos de ascenso).
        internal static bool BuySkill(string id)
        {
            Skill skill = FindSkill(id);
            if (SaveData == null || skill == null || !IsAtBench())
            {
                return false;
            }

            int level = SaveData.SkillLevel(id);
            if (level >= skill.MaxLevel || SaveData.AscensionPoints < skill.Costs[level] || SaveData.Level < skill.Unlocks[level])
            {
                return false;
            }

            SaveData.AscensionPoints -= skill.Costs[level];
            SaveData.Skills[id] = level + 1;
            instance.MarkProgressDirty();
            instance.SaveProgress();
            LogInfo("Habilidad de ascension: " + skill.Name + " nivel " + (level + 1) + ".");
            return true;
        }

        // 0.0.71: el Geo se cobra como en las tiendas del juego, con HeroController.TakeGeo, que descuenta de la
        // partida Y del contador de la pantalla. PlayerData.TakeGeo solo cambiaba el dato y el contador seguia
        // mostrando (y devolviendo) el Geo anterior.
        internal static void PayGeo(int cost)
        {
            if (cost <= 0)
            {
                return;
            }

            HeroController hero = HeroController.instance;
            if (hero != null)
            {
                hero.TakeGeo(cost);
            }
            else if (PlayerData.instance != null)
            {
                PlayerData.instance.TakeGeo(cost);
            }
        }

        internal static bool RespecAtBench()
        {
            PlayerData playerData = PlayerData.instance;
            if (SaveData == null || playerData == null || !IsAtBench() || SaveData.SpentStatPoints <= 0)
            {
                return false;
            }

            int cost = SaveData.RespecGeoCost;
            if (playerData.geo < cost)
            {
                return false;
            }

            if (!SaveData.Respec())
            {
                return false;
            }

            int geoBefore = playerData.geo;
            PayGeo(cost);

            instance.MarkProgressDirty();
            instance.SaveProgress();
            LogInfo("Puntos reasignados por " + cost + " Geo (vez " + SaveData.RespecCount + "; Geo " + geoBefore + " -> " +
                playerData.geo + ").");
            return true;
        }

        // ---- Efectos en combate ----

        private static float lastDashTime = -100f;
        private static bool counterAvailable;
        private static bool wasDashing;
        private static bool modHealing;
        private static float originalDashCooldown = -1f;
        private static float originalDashCooldownCharm = -1f;
        private static float originalInvulTime = -1f;

        // Multiplicadores de hitos y talentos sobre un golpe del jugador.
        internal static void ApplyPerkDamage(ref HitInstance hit, HealthManager enemy, EnemyInfo info)
        {
            if (SaveData == null || hit.DamageDealt <= 0)
            {
                return;
            }

            float factor = 1f;
            bool nail = hit.AttackType == AttackTypes.Nail || hit.AttackType == AttackTypes.NailBeam;
            if (nail)
            {
                if (SaveData.HasMilestone(StatKind.Power, 10))
                {
                    factor *= 1.05f;
                }

                if (SaveData.HasMilestone(StatKind.Power, 20) && info != null)
                {
                    float now = Time.time;
                    info.NailCombo = now - info.NailComboTime < 1.2f ? info.NailCombo + 1 : 1;
                    info.NailComboTime = now;
                    if (info.NailCombo % 3 == 0)
                    {
                        factor *= 1.2f;
                    }
                }

                if (SaveData.HasMilestone(StatKind.Power, 40) && info != null &&
                    enemy.hp <= info.BaseMaxHealth * 0.3f)
                {
                    factor *= 1.2f;
                }

                float counterWindow = SaveData.HasMilestone(StatKind.Speed, 30) ? 1f : 0.6f;
                if (SaveData.HasMilestone(StatKind.Speed, 20) && counterAvailable && Time.time - lastDashTime <= counterWindow)
                {
                    counterAvailable = false;
                    factor *= SaveData.HasMilestone(StatKind.Speed, 40) ? 1.35f : 1.2f;
                }

                PlayerData playerData = PlayerData.instance;
                int fury = SaveData.SkillLevel("furia");
                if (fury > 0 && playerData != null && playerData.health <= 2)
                {
                    factor *= 1f + ProgressionData.FuryPerLevel * fury;
                }
            }

            int hunter = SaveData.SkillLevel("cazador");
            if (hunter > 0 && info != null && (info.IsBoss || info.IsElite))
            {
                factor *= 1f + ProgressionData.HunterPerLevel * hunter;
            }

            if (factor > 1.001f)
            {
                hit.DamageDealt = RoundDamage(hit.DamageDealt * factor);
            }
        }

        // ¿Puede ser critico este golpe? Aguijon siempre; hechizos con el hito de Alma 50.
        internal static bool CanCritical(HitInstance hit)
        {
            if (hit.AttackType == AttackTypes.Nail || hit.AttackType == AttackTypes.NailBeam)
            {
                return true;
            }

            return SaveData != null && SaveData.HasMilestone(StatKind.Arcana, 40) && IsSpellHit(hit);
        }

        // Alma extra despues de un golpe que hizo dano.
        internal static void GrantHitSoul(bool nail, bool critical)
        {
            HeroController hero = HeroController.instance;
            if (SaveData == null || hero == null)
            {
                return;
            }

            int soul = 0;
            if (nail)
            {
                if (SaveData.HasMilestone(StatKind.Arcana, 20))
                {
                    soul += 3;
                }

                soul += Mathf.RoundToInt(ProgressionData.ThirstPerLevel * SaveData.SkillLevel("sed"));
            }

            if (soul > 0)
            {
                hero.AddMPCharge(soul);
            }
        }

        // Hito de Alma 10: los hechizos cuestan 3 menos (solo lanzamientos, no el drenaje de la concentracion).
        internal static int SpellCostMilestoneDiscount(int amount)
        {
            return SaveData != null && amount >= 20 && SaveData.HasMilestone(StatKind.Arcana, 10) ? 3 : 0;
        }

        // Al derrotar un enemigo normal: Vitalidad 50 (10% de curar 1 mascara).
        internal static int ApplyKillPerks(int experience)
        {
            if (SaveData == null)
            {
                return experience;
            }

            if (SaveData.HasMilestone(StatKind.Vitality, 50) && UnityEngine.Random.value < 0.1f)
            {
                HeroController hero = HeroController.instance;
                PlayerData playerData = PlayerData.instance;
                if (hero != null && playerData != null && playerData.health > 0 &&
                    playerData.health < playerData.CurrentMaxHealth)
                {
                    HealWithoutPerks(hero, 1);
                }
            }

            return experience;
        }

        internal static void HealWithoutPerks(HeroController hero, int amount)
        {
            modHealing = true;
            try
            {
                hero.AddHealth(amount);
            }
            finally
            {
                modHealing = false;
            }

            // 0.0.75: AddHealth solo avisa al Caballero ("HeroCtrl-Healed"). La concentracion del juego ademas
            // anuncia "HERO HEALED" a todas las maquinas de estados, que es lo que quita el humo negro de la
            // ultima mascara (estado de vida critica). Sin esto, al regenerar una mascara el efecto se quedaba.
            try
            {
                PlayMakerFSM.BroadcastEvent("HERO HEALED");
            }
            catch (Exception exception)
            {
                LogWarning("No se pudo avisar de la curacion al HUD: " + exception.Message);
            }
        }

        // Cada frame del Caballero: deteccion del dash y valores de dash / invulnerabilidad de los hitos.
        internal static void UpdateHeroPerks(HeroController hero)
        {
            if (hero == null || SaveData == null)
            {
                return;
            }

            bool dashing = hero.cState != null && hero.cState.dashing;
            if (dashing && !wasDashing)
            {
                lastDashTime = Time.time;
                counterAvailable = true;
            }

            wasDashing = dashing;

            if (originalDashCooldown < 0f)
            {
                originalDashCooldown = hero.DASH_COOLDOWN;
                originalDashCooldownCharm = hero.DASH_COOLDOWN_CH;
                originalInvulTime = hero.INVUL_TIME;
            }

            float dashFactor = SaveData.HasMilestone(StatKind.Speed, 40) ? 0.7f :
                SaveData.HasMilestone(StatKind.Speed, 10) ? 0.85f : 1f;
            hero.DASH_COOLDOWN = originalDashCooldown * dashFactor;
            hero.DASH_COOLDOWN_CH = originalDashCooldownCharm * dashFactor;
            hero.INVUL_TIME = originalInvulTime + (SaveData.HasMilestone(StatKind.Vitality, 20) ? 0.25f : 0f);

            // Hito de Vitalidad 40 (Segundo aliento): al quedar con 1 mascara, recuperas otra (cada 90 s como mucho).
            PlayerData playerData = PlayerData.instance;
            if (playerData != null && SaveData.HasMilestone(StatKind.Vitality, 40) && playerData.health == 1 &&
                playerData.maxHealth > 1 && Time.time >= secondWindReady && !hero.cState.dead)
            {
                secondWindReady = Time.time + 90f;
                HealWithoutPerks(hero, 1);
                LogInfo("Segundo aliento: +1 mascara.");
            }
        }

        private static float secondWindReady;

        // Hito de Alma 50 (Torrente): derrotar a un enemigo con un hechizo devuelve 15 de alma.
        internal static void ApplySpellKillSoul(EnemyInfo info)
        {
            HeroController hero = HeroController.instance;
            if (info != null && info.LastHitSpell && hero != null && SaveData != null && SaveData.HasMilestone(StatKind.Arcana, 50))
            {
                hero.AddMPCharge(15);
            }
        }

        // Hito de Vitalidad 10: curarse (concentracion, etc.) devuelve 8 de alma. La regeneracion del mod no cuenta.
        [HarmonyPatch]
        private static class HeroAddHealthPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HeroController), "AddHealth", new[] { typeof(int) });
            }

            private static void Postfix(HeroController __instance, int amount)
            {
                if (!modHealing && amount > 0 && SaveData != null && SaveData.HasMilestone(StatKind.Vitality, 10))
                {
                    __instance.AddMPCharge(8);
                }
            }
        }
    }
}
