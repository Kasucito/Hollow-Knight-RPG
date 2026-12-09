using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HollowKnightRPG
{
    // Datos que el mod guarda de cada enemigo vivo.
    // La vida real del juego (HealthManager.hp) NO se modifica: la vida extra por nivel se aplica dividiendo
    // el dano que recibe el enemigo. Asi los jefes cuyas fases dependen de valores fijos de vida
    // (Radiance, Caballero Hueco, etc.) cambian de fase en la misma proporcion que en el juego original.
    internal sealed class EnemyInfo
    {
        internal int BaseMaxHealth;      // vida original del juego, sin el mod
        internal int Level;              // nivel que le da la zona
        internal int ZoneMaximum;        // nivel maximo de la zona (para la penalizacion de EXP)
        internal float HealthMultiplier; // 1 + nivel * bono por nivel
        internal bool IsBoss;
        internal bool IsElite;           // enemigo unico del mundo o jefe menor: calavera junto al nivel
        internal bool AmbushElite;       // 0.0.70: elite solo dentro de su emboscada (sin punto propio)
        internal string EliteId;         // escena/objeto, para dar su punto una sola vez
        internal bool Killed;
        internal float LastDamageTime = -100f; // Time.unscaledTime del ultimo golpe recibido
        internal bool WasHit;
        internal bool FightStarted;             // 0.0.65: jefe: ya empezo la pelea (golpe o titulo en pantalla)
        internal bool Harmless;                 // 0.0.65: no puede hacer dano (decoracion que el juego trata como enemigo)
        internal bool HurtHero;
        internal bool ColosseumBig;
        internal int KnownHp = -1;              // 0.1.34: ultima vida vista por el mod (para daño que no pasa por golpes)
        internal float ScriptEndReachedTime = -1f; // 0.1.11: momento en que llego a esa vida (empieza la subida)
        internal int ScriptEndRaw;              // 0.1.10: vida a la que el juego acaba la pelea por script (Radiance: 1300)
        // 0.1.53: Radiancia Absoluta. Fin de la fase 4 (antes de la subida), vida de la fase final y vida a la que
        // termina la fase final (se fija cuando el juego le devuelve la vida al empezarla).
        internal int ClimbRaw;
        internal int FinalPoolRaw;
        internal int FinalEndRaw;
        internal int OwnComboDamage;            // 0.0.94: daño acumulado de esta parte (barra partida)
        internal float OwnComboTime;             // 0.0.92: enemigo grande del Coliseo (barra grande y camara lenta)
        internal bool LastHitSpell;             // 0.0.76: el ultimo golpe fue un hechizo (hito de Alma 50)                 // 0.0.73: te hizo dano alguna vez
        internal bool HitByPlayer;              // el Caballero (o sus aliados de amuletos) le dio al menos un golpe
        internal int NailCombo;                 // hito de Fuerza 25: golpes seguidos de aguijon
        internal float NailComboTime = -100f;                  // golpeado directamente (no por otra parte de su pelea)
        internal float SegmentSeenTime = -100f; // ultima vez activo en una barra partida
        // Componentes cacheados para las barras de vida (GetComponent solo una vez por enemigo).
        internal bool ComponentsCached;
        // Dano acumulado de la racha actual (se reinicia tras 2 s sin golpes); lo muestra la barra del jefe.
        internal int ComboDamage;
        internal float ComboLastTime = -100f;
        // Jefe con varias partes (armadura + cabeza...): todas comparten una barra (ver RpgMod.BossGroups.cs).
        internal BossGroup Group;
        internal Collider2D Collider;
        internal Renderer Renderer;

        internal int EffectiveMax => Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(1, BaseMaxHealth - ScriptEndRaw) * HealthMultiplier));

        internal int EffectiveCurrent(HealthManager enemy)
        {
            return enemy == null || Killed ? 0 : EffectiveFromRaw(enemy.hp);
        }

        // Vida del juego -> vida que muestra el mod. Se redondea igual que la vida maxima, asi la barra
        // llena coincide con el maximo, y un enemigo vivo nunca aparece con 0.
        // El numero de dano se calcula como la diferencia de este valor antes y despues del golpe,
        // por eso siempre coincide con lo que baja la barra.
        internal int EffectiveFromRaw(int rawHealth)
        {
            if (rawHealth <= 0)
            {
                return 0;
            }

            // Jefes que acaban por script: solo cuenta la vida por encima de ese punto (vivo nunca baja de 1).
            int usable = rawHealth - ScriptEndRaw;
            if (ClimbRaw > 0)
            {
                // Radiancia Absoluta: hasta la subida, lo que queda de las fases 1-4 mas la fase final; en la fase
                // final, lo que le queda hasta su final por script.
                usable = FinalEndRaw > 0 ? rawHealth - FinalEndRaw : Mathf.Max(0, rawHealth - ClimbRaw) + FinalPoolRaw;
            }

            if (usable <= 0)
            {
                return 1;
            }

            int current = Mathf.Max(1, Mathf.RoundToInt(usable * HealthMultiplier));
            return Mathf.Min(current, EffectiveMax);
        }
    }

    public sealed partial class RpgMod
    {
        // Valores de balance (verificados con la simulacion, ver simulacion_balance.py).
        private const float ExperienceBase = 3f;
        private const float ExperiencePerSqrtHealth = 2.5f;
        private const float ExperienceCap = 150f;
        private const float ExperiencePerZoneLevel = 0.06f;

        private static readonly Dictionary<HealthManager, EnemyInfo> Enemies =
            new Dictionary<HealthManager, EnemyInfo>();
        private static readonly List<HealthManager> DeadEnemyKeys = new List<HealthManager>();
        private static readonly FieldInfo AttackCooldownField =
            typeof(HeroController).GetField("attack_cooldown", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static int heroAttackLayer = int.MinValue;
        private static float nextEnemyPrune;

        internal static float BossMaxHitFraction = 0.15f;

        internal static EnemyInfo GetEnemyInfo(HealthManager enemy)
        {
            EnemyInfo info;
            return enemy != null && Enemies.TryGetValue(enemy, out info) ? info : null;
        }

        // Se llama en HealthManager.Start y, por seguridad, en el primer golpe y al morir.
        internal static EnemyInfo RegisterEnemy(HealthManager enemy)
        {
            if (enemy == null)
            {
                return null;
            }

            EnemyInfo info;
            if (Enemies.TryGetValue(enemy, out info))
            {
                // Algunos jefes reciben su vida real desde una maquina de estados despues de Start.
                if (!info.Killed && enemy.hp > info.BaseMaxHealth)
                {
                    info.BaseMaxHealth = enemy.hp;
                }

                return info;
            }

            bool boss = IsBossEnemy(enemy);
            ZoneLevelRange range = GetMapZoneRange(GetEnemyZone(enemy));
            int level = GetEnemyLevel(enemy);
            float perLevel = boss ? BossHealthPerLevel : EnemyHealthPerLevel;
            float baseBonus = boss ? BossHealthBase : EnemyHealthBase;
            info = new EnemyInfo
            {
                BaseMaxHealth = InitialBaseHealth(enemy),
                Level = level,
                ZoneMaximum = range.Maximum,
                IsBoss = boss,
                HealthMultiplier = 1f + baseBonus + level * perLevel
            };
            info.ScriptEndRaw = boss ? ScriptEndHealth(enemy) : 0;
            if (boss)
            {
                SetupAbsoluteRadiance(enemy, info);
            }

            info.Harmless = !boss && IsHarmlessEnemy(enemy);
            info.ColosseumBig = !boss && IsColosseumBigEnemy(enemy, info.BaseMaxHealth);
            Enemies[enemy] = info;
            ClassifyElite(enemy, info);
            // 0.1.59: un elite nunca es "sin ataque" (Baldur: no hace dano al tocarlo, ataca con lo que lanza).
            if (info.IsElite)
            {
                info.Harmless = false;
            }
            // Primero se intenta unir a un jefe agrupado ya activo (p. ej. la cabeza del Falso Caballero);
            // si no pertenece a ninguno y es jefe, crea su propio grupo.
            if (!TryJoinBossGroup(enemy, info) && boss && !enemy.isDead)
            {
                SetupBossGroup(enemy, info);
            }

            RpgMenu.TrackEnemy(enemy, info);
            return info;
        }

        // EXP fija por especie: depende de la vida ORIGINAL del enemigo en el juego y se multiplica
        // por el nivel de la zona. Si vas por encima del nivel maximo de la zona, la EXP baja un 15% por nivel.
        // Jefes: EXP fija = nivel del area x 10 (Falso Caballero, nivel 4: 40; Hornet, nivel 7: 70).
        // Sin penalizacion por sobrenivel ni bonos: siempre el mismo valor.
        internal static int GetBossExperience(EnemyInfo info)
        {
            return info == null ? 0 : Mathf.Max(10, info.Level * 10);
        }

        // 0.0.65: "enemigos" sin ningun ataque (no tienen DamageHero), como los cumulos de larvas de decoracion
        // del Nido Profundo: el juego los trata como enemigos, pero solo dan 1 de EXP.
        private static readonly HashSet<string> LoggedHarmless = new HashSet<string>();
        private static readonly HashSet<string> LoggedNoExperience = new HashSet<string>();
        private static readonly HashSet<string> LoggedSpawnDeaths = new HashSet<string>();
        // 0.1.60: posicion del enemigo al empezar a morir. Los enemigos reciclados (rodadores de Baldur) cambian de
        // sitio al morir y la EXP (numero y orbes) salia lejos, fuera de la pantalla.
        internal static readonly Dictionary<HealthManager, Vector3> DeathPositions = new Dictionary<HealthManager, Vector3>();
        private static int loggedSpawnExperience;

        // 0.1.59: diagnostico de los enemigos invocados (los rodadores de Baldur no daban EXP): como mueren.
        internal static void LogSpawnedDeath(HealthManager enemy, string how)
        {
            if (enemy == null || enemy.gameObject.name.IndexOf("(Clone)", StringComparison.Ordinal) < 0 ||
                LoggedSpawnDeaths.Count >= 20 || !LoggedSpawnDeaths.Add(enemy.gameObject.name + how))
            {
                return;
            }

            EnemyInfo info;
            Enemies.TryGetValue(enemy, out info);
            LogInfo("Enemigo invocado muere (" + how + "): " + enemy.gameObject.name + " vida " + enemy.hp +
                (info == null ? ", sin registrar" : ", golpeado por ti " + info.HitByPlayer + ", sin ataque " + info.Harmless +
                ", ya contado " + info.Killed) + ".");
        }

        // 0.0.72: tambien cuentan como inofensivos los que tienen la pieza de dano pero con 0 de dano (la Seticria,
        // "Cap Hit"). Se mira al registrarlo y otra vez al morir: si en algun momento podia hacer dano, da su EXP.
        // 0.0.73: enemigos que se disfrazan de inofensivos (Mimico larva) y la pieza de dano se activa o va aparte.
        private static readonly string[] NeverHarmlessNames = { "Grub Mimic", "Blocker" };

        // 0.1.59: enemigos que atacan lanzando o invocando cosas y no hacen dano al tocarlos (Baldur, Gulka,
        // torretas de Mawlek...): si su maquina de estados tiene estados de ataque, no son "sin ataque".
        private static readonly string[] AttackStateWords =
        {
            "attack", "shoot", "spit", "fire", "throw", "summon", "spawn", "roll", "charge", "lunge", "projectile", "shot"
        };

        private static bool HasAttackStates(HealthManager enemy)
        {
            PlayMakerFSM[] fsms = enemy.GetComponentsInChildren<PlayMakerFSM>(true);
            for (int i = 0; i < fsms.Length; i++)
            {
                HutongGames.PlayMaker.FsmState[] states = fsms[i] != null ? fsms[i].FsmStates : null;
                if (states == null)
                {
                    continue;
                }

                for (int j = 0; j < states.Length; j++)
                {
                    string state = states[j] != null && states[j].Name != null ? states[j].Name.ToLowerInvariant() : string.Empty;
                    for (int k = 0; k < AttackStateWords.Length; k++)
                    {
                        if (state.Contains(AttackStateWords[k]))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static bool IsHarmlessEnemy(HealthManager enemy)
        {
            string ownName = enemy.gameObject.name ?? string.Empty;
            for (int i = 0; i < NeverHarmlessNames.Length; i++)
            {
                if (ownName.StartsWith(NeverHarmlessNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            DamageHero[] parts = enemy.GetComponentsInChildren<DamageHero>(true);
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] != null && parts[i].damageDealt > 0)
                {
                    return false;
                }
            }

            Transform parent = enemy.transform.parent;
            DamageHero parentDamage = parent != null ? parent.GetComponent<DamageHero>() : null;
            if (parentDamage != null && parentDamage.damageDealt > 0)
            {
                return false;
            }

            if (HasAttackStates(enemy))
            {
                return false;
            }

            string name = enemy.gameObject.name;

            string species = System.Text.RegularExpressions.Regex.Replace(name, "\\s*\\(\\d+\\)$", string.Empty);
            if (LoggedHarmless.Count < 40 && LoggedHarmless.Add(species))
            {
                LogInfo("Enemigo sin ataque (da 1 de EXP): " + name + " en " + enemy.gameObject.scene.name + " (vida " + enemy.hp + ").");
            }

            return true;
        }

        internal static int GetEnemyExperience(EnemyInfo info)
        {
            if (SaveData == null || info == null)
            {
                return 0;
            }

            if (info.Harmless)
            {
                return 1;
            }

            float baseExperience = Mathf.Min(
                ExperienceCap,
                ExperienceBase + ExperiencePerSqrtHealth * Mathf.Sqrt(Mathf.Max(1, info.BaseMaxHealth)));
            float zoneMultiplier = 1f + Mathf.Max(0, info.Level - 1) * ExperiencePerZoneLevel;
            // 0.0.56: sin penalizacion por sobrenivel: cada especie da siempre su EXP, tengas el nivel que tengas.
            float experience = baseExperience * zoneMultiplier *
                (1f + SaveData.WorldExperienceBonus) * (1f + SaveData.ExperienceBonus);
            return Mathf.Max(1, Mathf.RoundToInt(experience));
        }

        // Golpes del jugador: el propio Caballero o sus hijos, cualquier hechizo o proyectil del jugador
        // (Espiritu Vengativo, rayos de Grubberfly, Sombra Afilada) y todo lo que este en la capa "Hero Attack"
        // (amuletos que crean objetos aparte: Tejecancion, Estiercol, crias del Utero, etc.).
        internal static bool IsPlayerHit(HeroController hero, HitInstance hit)
        {
            string attackType = hit.AttackType.ToString();
            if (attackType == "Spell" || attackType == "SharpShadow" || attackType == "NailBeam")
            {
                return true;
            }

            GameObject source = hit.Source;
            if (source == null)
            {
                return false;
            }

            if (hero != null &&
                (source == hero.gameObject || source.transform.IsChildOf(hero.transform)))
            {
                return true;
            }

            if (heroAttackLayer == int.MinValue)
            {
                heroAttackLayer = LayerMask.NameToLayer("Hero Attack");
            }

            if (heroAttackLayer >= 0 && source.layer == heroAttackLayer)
            {
                return true;
            }

            // Aliados de amuletos (crias, tejedoras, Grimmchild, nubes de estiercol, esporas, escudo de sueno,
            // espinas): cuentan como golpes del jugador.
            for (Transform node = source.transform; node != null; node = node.parent)
            {
                string name = node.name;
                for (int i = 0; i < PlayerAllyNames.Length; i++)
                {
                    if (name.IndexOf(PlayerAllyNames[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }

            LogForeignHit(hit);
            return false;
        }

        // 0.1.49: aliados que atacan solos (no son golpes que el jugador apunta).
        private static readonly string[] CompanionNames =
        {
            "Grimmchild", "Grimm Ball", "Grimmball", "Grimm Fireball", "Hatchling", "Weaverling", "Knight Dung",
            "Dung Trail", "Spore Cloud", "Knight Spore", "Orbit Shield", "Dreamshield", "Thorn Hit"
        };

        internal static bool IsCompanionSource(GameObject source)
        {
            for (Transform node = source != null ? source.transform : null; node != null; node = node.parent)
            {
                for (int i = 0; i < CompanionNames.Length; i++)
                {
                    if (node.name.IndexOf(CompanionNames[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static readonly string[] PlayerAllyNames =
        {
            "Hatchling", "Weaverling", "Grimmchild", "Knight Dung", "Dung Trail", "Spore Cloud", "Knight Spore",
            "Orbit Shield", "Dreamshield", "Thorn Hit", "Grimm Ball", "Grimmball",
            // 0.1.32: estallido del Corazon de Cristal (Super Dash) y bola del Grimmchild.
            "SD Burst", "Super Dash", "Grimm Fireball",
            // 0.0.87: piezas de los hechizos que el juego crea fuera del Caballero (Salto desolador / Oscuridad
            // descendente, Espectros aulladores, Espiritu vengativo).
            "Q Slam", "Q Fall", "Q Mega", "Q Trail", "Q Pillar", "Scr Heads", "Scream", "Fireball", "Shade Soul"
        };

        private static readonly HashSet<string> LoggedForeignHits = new HashSet<string>();

        // Diagnostico: golpes a enemigos que no cuentan como del jugador (los primeros 15 tipos distintos).
        private static void LogForeignHit(HitInstance hit)
        {
            string source = hit.Source != null ? hit.Source.name : "(sin origen)";
            string key = source + "|" + hit.AttackType;
            if (LoggedForeignHits.Count < 15 && LoggedForeignHits.Add(key))
            {
                string parent = hit.Source != null && hit.Source.transform.parent != null ? hit.Source.transform.parent.name : "-";
                LogInfo("Golpe que no cuenta como tuyo: " + source + " (padre " + parent + ", tipo " + hit.AttackType +
                    ", capa " + (hit.Source != null ? LayerMask.LayerToName(hit.Source.layer) : "-") + ").");
            }
        }

        // Aplica la vida extra del nivel (dividiendo el dano) y el tope de dano por golpe contra jefes.
        private static void ApplyEnemyHealthScaling(ref HitInstance hit, EnemyInfo info, bool playerHit)
        {
            if (info == null || hit.DamageDealt <= 0)
            {
                return;
            }

            int damage = hit.DamageDealt;
            if (info.HealthMultiplier > 1.0001f)
            {
                damage = RoundDamage(damage / info.HealthMultiplier);
            }

            if (info.IsBoss && playerHit && BossMaxHitFraction > 0f)
            {
                int cap = Mathf.Max(1, Mathf.CeilToInt(info.BaseMaxHealth * BossMaxHitFraction));
                damage = Mathf.Min(damage, cap);
            }

            hit.DamageDealt = damage;
        }

        private static void OnEnemyKilled(HealthManager enemy)
        {
            EnemyInfo info = RegisterEnemy(enemy);
            if (info == null || info.Killed)
            {
                return;
            }

            // Partes de un jefe agrupado: la EXP y la rotura de la barra las gestiona el grupo una sola vez.
            if (info.Group != null)
            {
                info.Killed = true;
                HandleGroupDeath(enemy, info);
                Enemies.Remove(enemy);
                return;
            }

            info.Killed = true;
            if (!info.IsBoss && !info.IsElite)
            {
                // Solo si tampoco podia hacer dano al aparecer (al morir algunos apagan su dano).
                info.Harmless = info.Harmless && !info.HurtHero && IsHarmlessEnemy(enemy);
            }

            if (!info.IsBoss && (!info.IsElite || info.AmbushElite))
            {
                CountRoomKill(enemy);
            }

            if (info.AmbushElite)
            {
                NoteAmbushEliteKilled(enemy);
            }

            // Sin un golpe tuyo (lo mataron pinchos, estalactitas, otro enemigo o se mato solo) no da nada.
            if (!info.HitByPlayer && !info.IsBoss)
            {
                if (LoggedNoExperience.Count < 20 && LoggedNoExperience.Add(enemy.gameObject.name))
                {
                    LogInfo("Enemigo derrotado sin EXP (no lo golpeaste tu): " + enemy.gameObject.name + " en " +
                        enemy.gameObject.scene.name + (info.WasHit ? ", recibio otros golpes" : ", sin golpes") + ".");
                }

                RpgMenu.NotifyEnemyKilled(enemy, info);
                Enemies.Remove(enemy);
                return;
            }

            Vector3 deathPosition;
            if (!DeathPositions.TryGetValue(enemy, out deathPosition))
            {
                deathPosition = enemy.transform.position;
            }

            DeathPositions.Remove(enemy);
            if (SaveData != null && !IsGodhomeEncounter())
            {
                int gained = info.IsBoss ? GetBossExperience(info) : ApplyComboExperience(ApplyKillPerks(GetEnemyExperience(info)));
                if (enemy.gameObject.name.IndexOf("(Clone)", StringComparison.Ordinal) >= 0 && loggedSpawnExperience++ < 10)
                {
                    LogInfo("EXP por enemigo invocado: " + enemy.gameObject.name + " +" + gained + " (muere en " + deathPosition +
                        ", ahora en " + enemy.transform.position + ").");
                }

                AddExperience(gained, deathPosition);
                ApplySpellKillSoul(info);
                AwardUniqueBossPoint(enemy);
                AwardElitePoint(info);
            }

            RpgMenu.NotifyEnemyKilled(enemy, info);
            LastKillPosition = deathPosition;
            LastKillTime = Time.unscaledTime;
            RpgMenu.PlayKillCam(enemy, info, deathPosition, info.IsBoss || IsColosseumFinalEnemy(enemy) ? KillCamKind.Boss :
                info.IsElite ? KillCamKind.Elite : KillCamKind.Normal);
            Enemies.Remove(enemy);
        }

        // Agilidad: Attack() vuelve a poner la duracion y el enfriamiento base en cada golpe,
        // asi que basta con reducir los valores actuales justo despues (sin guardar una base en cache).
        internal static void ApplyAttackSpeed(HeroController hero)
        {
            if (hero == null || SaveData == null || SaveData.AttackSpeedBonus <= 0f)
            {
                return;
            }

            float factor = 1f / (1f + SaveData.AttackSpeedBonus);
            ScaleFloatField(AttackDurationField, hero, factor);
            ScaleFloatField(AttackCooldownField, hero, factor);
        }

        private static void ScaleFloatField(FieldInfo field, object target, float factor)
        {
            if (field == null || field.FieldType != typeof(float))
            {
                return;
            }

            field.SetValue(target, (float)field.GetValue(target) * factor);
        }

        private static void PruneEnemies()
        {
            if (Time.unscaledTime < nextEnemyPrune)
            {
                return;
            }

            nextEnemyPrune = Time.unscaledTime + 5f;
            DeadEnemyKeys.Clear();
            foreach (KeyValuePair<HealthManager, EnemyInfo> pair in Enemies)
            {
                if (pair.Key == null)
                {
                    DeadEnemyKeys.Add(pair.Key);
                }
            }

            for (int i = 0; i < DeadEnemyKeys.Count; i++)
            {
                Enemies.Remove(DeadEnemyKeys[i]);
            }
        }

        // 0.0.73: si un enemigo te hace dano, deja de contar como inofensivo aunque su pieza de dano se vea en 0
        // o este en otro objeto (Mimico larva). Lo llama el parche de HeroController.TakeDamage.
        internal static void NoteHeroDamagedBy(GameObject source)
        {
            HealthManager enemy = source != null ? source.GetComponentInParent<HealthManager>() : null;
            EnemyInfo info = enemy != null ? GetEnemyInfo(enemy) : null;
            if (info != null)
            {
                info.HurtHero = true;
                info.Harmless = false;
            }
        }
    }
}
