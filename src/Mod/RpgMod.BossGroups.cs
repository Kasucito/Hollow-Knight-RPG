using System;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;

namespace HollowKnightRPG
{
    // Barra unica por pelea de jefe (Falso Caballero, Maestro / Tirano de Almas, Senores Mantis, Caballeros Vigia,
    // Oro y Mato, Hermanas de Batalla, Domador de Dioses, Oblobbles...).
    //
    // Version 0.0.19, a prueba de como el juego mueve la vida por dentro:
    //  - El MAXIMO se fija al empezar la pelea: vida de las partes encontradas (incluidas las aun inactivas)
    //    + las reservas extra conocidas del perfil (fases que rellenan el mismo objeto). Nunca sigue al dano.
    //  - La barra SOLO baja con el dano real de tus golpes (el mismo valor que el numero de dano).
    //    No se deducen fases a partir de subidas de vida (el juego las mueve por dentro y eso inflaba el dano).
    //  - Solo se unen las partes del propio jefe (objetos hijos) y otros jefes de la misma pelea,
    //    nunca enemigos que solo comparten la sala.
    //  - Unica excepcion al maximo fijo: un jefe sin perfil que revive de 0 (Caballero Hueco, +250) amplia el maximo.
    //  - La pelea termina con muertes conocidas (p. ej. 4 muertes de la cabeza del Falso Caballero) o cuando no
    //    queda ninguna parte con vida.
    internal sealed class BossGroup
    {
        internal readonly HashSet<int> HitMembers = new HashSet<int>();
        internal readonly HashSet<int> DownedMembers = new HashSet<int>();
        internal HealthManager Leader;
        internal EnemyInfo LeaderInfo;
        // 0.0.86: el juego a veces destruye al jefe antes de que acabe la pelea (Nosk): se guarda su id y su
        // ultima posicion para dar el punto y centrar la camara lenta en el, no en el Caballero.
        internal string BossId;
        internal Vector3 LastBossPosition;
        internal bool HasBossPosition;
        internal BossGroupProfile Profile;
        internal readonly List<HealthManager> Members = new List<HealthManager>();
        internal readonly Dictionary<HealthManager, int> LastHealth = new Dictionary<HealthManager, int>();
        internal readonly HashSet<HealthManager> Revived = new HashSet<HealthManager>();
        // Vida original con la que se conto cada parte al montar la barra (puede venir de la tabla de la wiki).
        internal readonly Dictionary<HealthManager, int> CountedRaw = new Dictionary<HealthManager, int>();
        internal int BaseTotal;
        internal int Growth;
        internal int Consumed;
        internal int LeaderDeaths;
        internal int OtherDeaths;
        internal int LeaderRefills;   // reservas del lider terminadas por cambio de fase (vida que vuelve a subir)
        internal int OtherRefills;    // idem para la otra parte (la cabeza)
        internal bool Finished;
        internal float LastActiveAlive;
        internal float EmptiedAt = -1f;     // 0.1.28: momento en que la barra quedo vacia sin partes con vida
        internal int LoggedJumps;
        // Etapa final (Falso Caballero / Campeon Fallido: la caida al vacio). La barra pasa a mostrar solo la
        // ultima reserva de esa parte y solo cuentan los golpes a ella.
        internal bool FinalStage;
        internal HealthManager FinalStageMember;
        internal HealthManager DisplayMember;   // parte que muestra la barra en modo de partes separadas
        internal bool HeadExposureLearned;      // se vio la cabeza dejar de ser golpeable: su estado es fiable
        internal bool HeadWasExposed;

        internal bool Split => Profile != null && Profile.SplitParts;
        internal float HeadShownAt = -100f;   // 0.1.49: cuando la barra paso a mostrar el cuerpo
        internal float ScriptZeroAt = -1f;    // 0.1.51: el jefe quedo a 0 sin golpe tuyo (se espera 1 s)
        internal float ScriptZeroHittableAt = -1f; // 0.1.54: ultima vez que aun se le podia golpear estando a 0
        internal float HeadLastHitAt = -100f; // 0.1.49: ultimo golpe que le quito vida al cuerpo
        // 0.1.43: peleas por etapas (Oro y Mato): etapa 1 = solo la primera fase del primero; etapa 2 = barra partida.
        internal int Stage = 1;
        internal bool StageHidden;
        internal int NextPartLastHp;
        internal float StageChangedAt = -1f;
        internal HealthManager StageOneMember;
        internal bool Segmented => Profile != null && (Profile.SegmentedBars || (Profile.StagedPhases && Stage >= 2));

        internal int TotalEffective => Math.Max(1, BaseTotal + Growth);

        internal int CurrentEffective => Math.Max(0, Math.Min(TotalEffective, TotalEffective - Consumed));
    }

    internal sealed class BossGroupProfile
    {
        internal string Name;
        internal string[] Scenes;
        internal string[] Objects;
        internal int LeaderExtraPools;            // reservas extra del lider (fases que rellenan el mismo objeto)
        internal float LeaderExtraFraction = 1f;  // tamano de cada reserva extra respecto a la primera
        internal int OtherExtraPools;             // reservas extra de la otra parte (la cabeza)
        internal float OtherExtraFraction = 1f;
        internal bool OnlyIfSingleMember;         // reservas extra solo si la fase 2 no es un objeto aparte
        internal bool IncludeAllInContainer;      // agrupa todas las vidas del contenedor de la pelea
        // Reservas que tiene la pelea; la ultima termina con la muerte (normal o por script al quedar poca vida).
        // Datos del registro real del juego: el Falso Caballero cambia de fase cuando a la armadura o a la cabeza
        // le quedan 1-5 de vida (no en 0) y muere por script en la 4.a reserva de la cabeza con unos 5 de vida.
        internal int OtherPoolsToFinish;          // reservas de la otra parte (cabeza): 4 en el Falso Caballero
        // Al terminar esta cantidad de reservas de la otra parte empieza la etapa final (0 = sin etapa final).
        // Datos del registro: tras la 3.a reserva de la cabeza la armadura se rellena una 4.a vez para el salto
        // final; esa reserva no cuenta y la barra pasa a ser solo la cabeza (la caida al vacio).
        internal int FinalStageAfterOtherPools = 0;
        internal float FinalStageFraction = 1f;   // tamano de la reserva final respecto a la primera de esa parte
        internal int LeaderPoolsToFinish;         // reservas del lider si va solo: 2 en Maestro / Tirano de Almas
        // Partes con barra propia que se alternan (Falso Caballero / Campeon Fallido): con armadura se ve la barra
        // de la armadura y con la cabeza fuera la del cuerpo, cada una con su vida del momento (sin acumular).
        // La pelea acaba cuando la otra parte (la cabeza) termina su ultima reserva (OtherPoolsToFinish).
        internal bool SplitParts;
        // Varios jefes a la vez (Señores Mantis, Hermanas de Batalla, Caballeros Vigia): la barra grande se parte
        // en una seccion por cada jefe que esta peleando en ese momento, cada una con su vida individual.
        internal bool SegmentedBars;
        // Fases que son objetos aparte en cualquier lugar de la sala (Maestro / Tirano de Almas: "Mage Lord" y
        // "Mage Lord Phase2"): se juntan en la misma pelea todas las vidas cuyo nombre empieza por JoinByName.
        internal string[] JoinByName;
        // Peleas de varios jefes con objetos de apoyo que nunca mueren (cada Señor Mantis tiene dos vidas):
        // termina cuando caen todos los que golpeaste, si al menos fueron estos (Mantis: 3; Hermanas: 4).
        internal int MinHitMembersToFinish;
        // Camara lenta al caer cada parte o fase (Maestro / Tirano de Almas: fase 1 y fase 2).
        internal bool KillCamPerMember;
        // Dato de la partida que el juego marca al ganar (respaldo para cerrar la pelea).
        internal string VanillaDefeatFlag;
        // La pelea termina cuando cae la parte cuyo nombre empieza asi (Domador: al morir la bestia se rinde).
        internal string FinishWhenMemberFalls;
        internal string LeaderPartName;
        internal string OtherPartName;
        // 0.1.43: etapa 1 solo con la primera fase de esta parte (nombre); despues, barra partida con la vida nueva.
        internal bool StagedPhases;
        // 0.1.84: fases en objetos aparte (Maestro de Almas): al caer una parte, la barra se oculta hasta que la
        // siguiente aparece (como Sly en el Hogar de los Dioses).
        internal bool HideUntilNextPart;
        internal string StageOneName;
        internal float StageTwoFraction = 1f;   // vida de esa parte en la etapa 2 respecto a la de la etapa 1
        // 0.1.44: una sola barra para las dos fases del mismo objeto (Sly): al llegar a 0 en la fase 1 sale la camara
        // lenta y la barra se oculta hasta que el juego le devuelve la vida; el golpe que lo deja a 0 en la ultima
        // fase cierra la pelea.
        internal bool HideBetweenPhases;
        // 0.1.44: al empezar la fase nueva, la barra se ajusta a la vida real que le da el juego.
        internal bool ExactPoolOnRefill;
    }

    public sealed partial class RpgMod
    {
        private static readonly List<BossGroup> BossGroups = new List<BossGroup>();
        // 0.1.49: el dano que se anota ahora viene de un amuleto (Grimmchild, esporas...), no de un golpe tuyo.
        internal static bool noteGroupDamageFromCharm;
        private static readonly BossGroupProfile MultiBossProfile = new BossGroupProfile
        {
            Name = "Varios jefes", Scenes = new string[0], SegmentedBars = true, KillCamPerMember = true
        };
        private static bool settingUpGroup;

        // Datos de la wiki (vida por fases y partes). Escenas del juego base y de Hogar de los Dioses.
        private static readonly BossGroupProfile[] GroupProfiles =
        {
            new BossGroupProfile
            {
                // 0.1.46: en el Hogar de los Dioses el cuerpo sale 3 veces (60, 40 y 40 de vida, registro) y cae en
                // la tercera, igual que el Falso Caballero del panteon.
                Name = "Campeon Fallido", Scenes = new[] { "gg_failed_champion" },
                LeaderExtraPools = 2, OtherExtraPools = 2, OtherExtraFraction = 40f / 60f, OtherPoolsToFinish = 3,
                SplitParts = true, LeaderPartName = "Armadura", OtherPartName = "Cuerpo"
            },
            new BossGroupProfile
            {
                Name = "Campeon Fallido", Scenes = new[] { "dream_01_false_knight" },
                Objects = new[] { "false knight dream" },
                LeaderExtraPools = 2, OtherExtraPools = 3, OtherExtraFraction = 40f / 60f, OtherPoolsToFinish = 4,
                SplitParts = true, LeaderPartName = "Armadura", OtherPartName = "Cuerpo"
            },
            new BossGroupProfile
            {
                // 0.1.42: en el Hogar de los Dioses el cuerpo sale 3 veces y cae en la tercera (registro: 3 subidas
                // de vida de la cabeza, la ultima justo al morir). Con 4 reservas sobraba una y la pelea no se cerraba.
                Name = "Falso Caballero", Scenes = new[] { "gg_false_knight" },
                LeaderExtraPools = 2, OtherExtraPools = 2, OtherPoolsToFinish = 3,
                SplitParts = true, LeaderPartName = "Armadura", OtherPartName = "Cuerpo"
            },
            new BossGroupProfile
            {
                Name = "Falso Caballero", Scenes = new[] { "crossroads_10" },
                Objects = new[] { "false knight" },
                LeaderExtraPools = 2, OtherExtraPools = 3, OtherPoolsToFinish = 4,
                SplitParts = true, LeaderPartName = "Armadura", OtherPartName = "Cuerpo"
            },
            new BossGroupProfile
            {
                Name = "Tirano de Almas", Scenes = new[] { "dream_02_mage_lord", "gg_soul_tyrant" },
                LeaderExtraPools = 1, LeaderExtraFraction = 350f / 900f, OnlyIfSingleMember = true,
                LeaderPoolsToFinish = 2, JoinByName = new[] { "dream mage lord", "mage lord" }, KillCamPerMember = true
            },
            new BossGroupProfile
            {
                Name = "Maestro de Almas", Scenes = new[] { "ruins1_24", "gg_soul_master" },
                Objects = new[] { "mage lord" },
                LeaderExtraPools = 1, LeaderExtraFraction = 110f / 275f, OnlyIfSingleMember = true,
                LeaderPoolsToFinish = 2, JoinByName = new[] { "mage lord" }, KillCamPerMember = true,
                HideUntilNextPart = true
            },
            new BossGroupProfile
            {
                // 0.1.44: Gran Maestro Sly. Fase 1 (800) y fase 2 (250 en el panteon) en el mismo objeto; barra
                // compartida como el Maestro de Almas, oculta durante el cambio de fase.
                Name = "Gran Maestro Sly", Scenes = new[] { "gg_sly" },
                LeaderExtraPools = 1, LeaderExtraFraction = 250f / 800f, KillCamPerMember = true,
                HideBetweenPhases = true, ExactPoolOnRefill = true
            },
            new BossGroupProfile
            {
                Name = "Hermanas de Batalla", Scenes = new[] { "gg_mantis_lords_v" },
                LeaderExtraPools = 1, LeaderExtraFraction = 750f / 500f, IncludeAllInContainer = true,
                SegmentedBars = true, JoinByName = new[] { "mantis lord" }, MinHitMembersToFinish = 4
            },
            new BossGroupProfile
            {
                Name = "Hermanos Oro y Mato", Scenes = new[] { "gg_nailmasters" },
                IncludeAllInContainer = true, JoinByName = new[] { "oro", "mato" }, KillCamPerMember = true,
                // Primero Oro solo (su primera fase); al caer, la barra se oculta y vuelve partida Oro | Mato.
                StagedPhases = true, StageOneName = "oro", StageTwoFraction = 600f / 500f
            },
            new BossGroupProfile
            {
                Name = "Senores Mantis", Scenes = new[] { "fungus2_15", "gg_mantis_lords" },
                IncludeAllInContainer = true, SegmentedBars = true, JoinByName = new[] { "mantis lord" },
                MinHitMembersToFinish = 3, VanillaDefeatFlag = "defeatedMantisLords"
            },
            new BossGroupProfile
            {
                Name = "Caballeros Vigia", Scenes = new[] { "ruins2_03", "gg_watcher_knights" },
                Objects = new[] { "black knight" }, IncludeAllInContainer = true, SegmentedBars = true
            },
            // 0.0.93: tambien en el Coliseo (antes solo en Godhome): una sola barra partida en dos, una seccion
            // por cada uno (Domador "Lancer" y su bestia "Lobster"; los dos Oblobbles "Mega Fat Bee"), y camara
            // lenta al caer cada uno.
            new BossGroupProfile
            {
                Name = "Domador de Dioses", Scenes = new[] { "gg_god_tamer" }, Objects = new[] { "lancer", "lobster" },
                JoinByName = new[] { "lancer", "lobster" }, SegmentedBars = true, KillCamPerMember = true,
                // 0.0.98: las pruebas del Coliseo se pueden repetir, asi que el dato "prueba ganada" ya esta marcado
                // y cerraba la pelea nada mas empezar. La pelea acaba cuando cae la bestia (el Domador se rinde).
                FinishWhenMemberFalls = "lobster"
            },
            new BossGroupProfile
            {
                Name = "Oblobbles", Scenes = new[] { "gg_oblobbles" }, Objects = new[] { "mega fat bee" },
                JoinByName = new[] { "mega fat bee" }, SegmentedBars = true, KillCamPerMember = true
            }
        };

        private static BossGroupProfile FindGroupProfile(HealthManager boss)
        {
            string objectName = boss.gameObject.name.ToLowerInvariant();
            GameManager gameManager = GameManager.instance;
            string scene = gameManager != null && gameManager.sceneName != null
                ? gameManager.sceneName.ToLowerInvariant()
                : string.Empty;
            for (int i = 0; i < GroupProfiles.Length; i++)
            {
                BossGroupProfile profile = GroupProfiles[i];
                for (int s = 0; s < profile.Scenes.Length; s++)
                {
                    if (scene == profile.Scenes[s] || scene.StartsWith(profile.Scenes[s] + "_"))
                    {
                        return profile;
                    }
                }

                if (profile.Objects != null)
                {
                    for (int o = 0; o < profile.Objects.Length; o++)
                    {
                        if (objectName.StartsWith(profile.Objects[o]))
                        {
                            return profile;
                        }
                    }
                }
            }

            return null;
        }

        // Se llama al registrar un jefe que no pertenece a ningun grupo activo.
        private static void SetupBossGroup(HealthManager boss, EnemyInfo info)
        {
            BossGroupProfile profile = FindGroupProfile(boss);
            // 0.1.48: sala del Hogar de los Dioses con varios jefes sin perfil propio (los dos Reyes Vengamosca del
            // Panteon de Hallownest): una sola barra partida, con camara lenta al caer cada uno.
            List<HealthManager> sceneBosses = null;
            if (profile == null && IsGodhomeEncounter())
            {
                sceneBosses = OtherSceneBosses(boss);
                if (sceneBosses.Count > 0)
                {
                    profile = MultiBossProfile;
                }
            }

            BossGroup group = new BossGroup
            {
                Leader = boss,
                LeaderInfo = info,
                Profile = profile,
                LastActiveAlive = Time.unscaledTime
            };
            AddGroupMember(group, boss, info);
            if (IsBossEnemy(boss))
            {
                group.BossId = GetBossId(boss);
            }

            group.LastBossPosition = boss.transform.position;
            group.HasBossPosition = true;
            BossGroups.Add(group);

            // Partes del propio jefe (hijos, incluidos inactivos) y otros jefes de la pelea en el mismo contenedor.
            Transform container = boss.transform.parent != null ? boss.transform.parent : boss.transform;
            HealthManager[] candidates = container.GetComponentsInChildren<HealthManager>(true);
            // Fases en objetos aparte repartidos por la sala (Maestro de Almas): se buscan por nombre en toda la escena.
            if (profile != null && profile.JoinByName != null)
            {
                List<HealthManager> all = new List<HealthManager>(candidates);
                GameObject[] roots = boss.gameObject.scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    HealthManager[] found = roots[r].GetComponentsInChildren<HealthManager>(true);
                    for (int f = 0; f < found.Length; f++)
                    {
                        if (found[f] != null && MatchesJoinName(profile, found[f]) && !all.Contains(found[f]))
                        {
                            all.Add(found[f]);
                        }
                    }
                }

                candidates = all.ToArray();
            }

            if (sceneBosses != null && sceneBosses.Count > 0)
            {
                List<HealthManager> all = new List<HealthManager>(candidates);
                for (int i = 0; i < sceneBosses.Count; i++)
                {
                    if (!all.Contains(sceneBosses[i]))
                    {
                        all.Add(sceneBosses[i]);
                    }
                }

                candidates = all.ToArray();
            }

            settingUpGroup = true;
            try
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    HealthManager candidate = candidates[i];
                    if (candidate == null || candidate == boss)
                    {
                        continue;
                    }

                    EnemyInfo existing = GetEnemyInfo(candidate);
                    if (existing != null && existing.Group != null)
                    {
                        continue;
                    }

                    bool include = candidate.transform.IsChildOf(boss.transform) || IsBossEnemy(candidate) ||
                        (profile != null && profile.IncludeAllInContainer) || MatchesJoinName(profile, candidate);
                    if (!include)
                    {
                        continue;
                    }

                    EnemyInfo memberInfo = RegisterEnemy(candidate);
                    if (memberInfo != null && memberInfo.Group == null)
                    {
                        JoinGroup(group, candidate, memberInfo);
                    }
                }
            }
            finally
            {
                settingUpGroup = false;
            }

            int total = 0;
            for (int i = 0; i < group.Members.Count; i++)
            {
                EnemyInfo memberInfo = GetEnemyInfo(group.Members[i]);
                if (memberInfo != null)
                {
                    total += memberInfo.EffectiveMax;
                    group.CountedRaw[group.Members[i]] = memberInfo.BaseMaxHealth;
                }
            }

            group.BaseTotal = total + ProfileExtra(group, info) + HollowKnightPhase4Extra(group, boss);
            group.DisplayMember = boss;
            SetupStagedGroup(group);
            LogGroupSetup(group);
        }

        // 0.1.43: Oro y Mato. Etapa 1: la barra es solo la primera fase de Oro.
        private static void SetupStagedGroup(BossGroup group)
        {
            BossGroupProfile profile = group.Profile;
            if (profile == null || !profile.StagedPhases || string.IsNullOrEmpty(profile.StageOneName))
            {
                return;
            }

            HealthManager first = null;
            for (int i = 0; i < group.Members.Count; i++)
            {
                HealthManager member = group.Members[i];
                if (member != null && member.gameObject.name.ToLowerInvariant().StartsWith(profile.StageOneName))
                {
                    first = member;
                    break;
                }
            }

            EnemyInfo firstInfo = first != null ? GetEnemyInfo(first) : null;
            if (firstInfo == null)
            {
                return;
            }

            group.Leader = first;
            group.LeaderInfo = firstInfo;
            group.DisplayMember = first;
            group.StageOneMember = first;
            group.Stage = 1;
            group.BaseTotal = firstInfo.EffectiveMax;
        }

        // Al caer la parte de la etapa 1 (Oro, con su muerte especial): se oculta la barra y se prepara la etapa 2
        // con la vida nueva de Oro y la de Mato. La camara lenta de esa caida ya salio.
        internal static void AdvanceStagedGroup(BossGroup group, HealthManager member)
        {
            HideUntilNextPart(group, member);
            BossGroupProfile profile = group.Profile;
            if (profile == null || !profile.StagedPhases || group.Stage != 1 || member == null ||
                member != group.StageOneMember)
            {
                return;
            }

            EnemyInfo info = GetEnemyInfo(member);
            if (info == null)
            {
                return;
            }

            group.Stage = 2;
            group.StageHidden = true;
            group.StageChangedAt = Time.unscaledTime;
            info.BaseMaxHealth = Mathf.Max(1, Mathf.RoundToInt(info.BaseMaxHealth * profile.StageTwoFraction));
            int total = 0;
            for (int i = 0; i < group.Members.Count; i++)
            {
                EnemyInfo memberInfo = group.Members[i] != null ? GetEnemyInfo(group.Members[i]) : null;
                if (memberInfo != null)
                {
                    total += memberInfo.EffectiveMax;
                }
            }

            group.BaseTotal = total;
            group.Growth = 0;
            group.Consumed = 0;
            LogInfo("Pelea de jefe: etapa 2 (" + profile.Name + "), barra oculta hasta que empiece; vida mostrada " + total);
        }

        // 0.1.84: Maestro de Almas. Cae la fase 1 (camara lenta) y la barra se oculta durante el cambio de fase.
        private static void HideUntilNextPart(BossGroup group, HealthManager fallen)
        {
            BossGroupProfile profile = group != null ? group.Profile : null;
            if (profile == null || !profile.HideUntilNextPart || group.StageHidden || group.Finished || fallen == null)
            {
                return;
            }

            HealthManager next = NextPart(group, fallen);
            if (next == null)
            {
                return;
            }

            group.StageHidden = true;
            group.StageChangedAt = Time.unscaledTime;
            group.NextPartLastHp = next.hp;
            LogInfo("Pelea de jefe: cayo " + fallen.gameObject.name + "; barra oculta hasta que salga " + next.gameObject.name +
                " (activo " + next.gameObject.activeInHierarchy + ", vida " + next.hp + ").");
        }

        // La parte que queda por pelear (viva y sin caer todavia).
        private static HealthManager NextPart(BossGroup group, HealthManager fallen)
        {
            for (int i = 0; i < group.Members.Count; i++)
            {
                HealthManager member = group.Members[i];
                if (member != null && member != fallen && !member.isDead && member.hp > 0 &&
                    !group.DownedMembers.Contains(member.GetInstanceID()))
                {
                    return member;
                }
            }

            return null;
        }

        // La barra vuelve cuando la siguiente parte esta en pelea: activa y golpeable, o ya recibio daño.
        private static void UpdateNextPartReveal(BossGroup group)
        {
            BossGroupProfile profile = group.Profile;
            if (profile == null || !profile.HideUntilNextPart || !group.StageHidden || group.Finished)
            {
                return;
            }

            float elapsed = Time.unscaledTime - group.StageChangedAt;
            HealthManager next = null;
            for (int i = 0; i < group.Members.Count; i++)
            {
                HealthManager member = group.Members[i];
                if (member != null && !member.isDead && member.hp > 0 && !group.DownedMembers.Contains(member.GetInstanceID()))
                {
                    next = member;
                    break;
                }
            }

            if (next == null)
            {
                return;
            }

            bool damaged = next.hp < group.NextPartLastHp;
            Collider2D collider = next.GetComponent<Collider2D>();
            bool hittable = next.gameObject.activeInHierarchy && collider != null && collider.enabled && !next.IsInvincible;
            if (damaged || (hittable && elapsed > 1f) || elapsed > 20f)
            {
                group.StageHidden = false;
                LogInfo("Pelea de jefe: sale " + next.gameObject.name + " (" + (damaged ? "recibio daño" : hittable ? "golpeable" : "tiempo") +
                    ", " + elapsed.ToString("0.0") + " s), barra visible.");
            }
        }

        // Etapa 2: la barra vuelve, ya partida, cuando el juego le devuelve la vida a Oro.
        private static void UpdateStagedGroup(BossGroup group)
        {
            if (!group.StageHidden || group.Profile == null || !group.Profile.StagedPhases)
            {
                return;
            }

            HealthManager first = group.StageOneMember;
            bool revived = first == null || (first.hp > 0 && !first.isDead);
            if (!revived || Time.unscaledTime - group.StageChangedAt < 0.5f)
            {
                return;
            }

            group.StageHidden = false;
            group.Consumed = 0;
            for (int i = 0; i < group.Members.Count; i++)
            {
                HealthManager member = group.Members[i];
                EnemyInfo memberInfo = member != null ? GetEnemyInfo(member) : null;
                if (memberInfo != null && member.hp > 0)
                {
                    // Las dos partes cuentan como "en pelea" desde ya, para que la barra salga partida al instante.
                    memberInfo.WasHit = true;
                    memberInfo.SegmentSeenTime = Time.unscaledTime;
                    group.LastHealth[member] = member.hp;
                    // Su caida en la etapa 2 vuelve a tener camara lenta.
                    group.DownedMembers.Remove(member.GetInstanceID());
                }
            }

            LogInfo("Pelea de jefe: empieza la etapa 2, barra partida visible.");
        }

        // Diagnostico en el registro de BepInEx: que partes se agruparon y con cuanta vida.
        private static void LogGroupSetup(BossGroup group)
        {
            List<string> parts = new List<string>();
            for (int i = 0; i < group.Members.Count; i++)
            {
                HealthManager member = group.Members[i];
                if (member != null)
                {
                    parts.Add(member.gameObject.name + " (" + member.hp + (member.gameObject.activeInHierarchy ? "" : ", inactivo") + ")" +
                        DescribeExpectedHealth(member));
                }
            }

            GameManager gameManager = GameManager.instance;
            LogInfo("Pelea de jefe en " + (gameManager != null ? gameManager.sceneName : "?") + ": " +
                (group.Profile != null ? group.Profile.Name : "sin perfil") + " | partes: " +
                string.Join(", ", parts.ToArray()) + " | vida total mostrada: " + group.BaseTotal);
        }

        private static int ProfileExtra(BossGroup group, EnemyInfo leaderInfo)
        {
            BossGroupProfile profile = group.Profile;
            if (profile == null || (profile.OnlyIfSingleMember && group.Members.Count > 1))
            {
                return 0;
            }

            int extra = 0;
            for (int p = 0; p < profile.LeaderExtraPools; p++)
            {
                extra += PoolEffective(leaderInfo.BaseMaxHealth * profile.LeaderExtraFraction, leaderInfo.HealthMultiplier);
            }

            if (profile.OtherExtraPools > 0)
            {
                HealthManager other = FirstOtherMember(group);
                EnemyInfo otherInfo = other != null ? GetEnemyInfo(other) : null;
                if (otherInfo != null)
                {
                    for (int p = 0; p < profile.OtherExtraPools; p++)
                    {
                        extra += PoolEffective(otherInfo.BaseMaxHealth * profile.OtherExtraFraction, otherInfo.HealthMultiplier);
                    }
                }
            }

            return extra;
        }

        private static int PoolEffective(float rawPool, float multiplier)
        {
            int raw = Mathf.Max(1, Mathf.RoundToInt(rawPool));
            return Mathf.Max(1, Mathf.RoundToInt(raw * multiplier));
        }

        private static HealthManager FirstOtherMember(BossGroup group)
        {
            for (int i = 0; i < group.Members.Count; i++)
            {
                if (group.Members[i] != null && group.Members[i] != group.Leader)
                {
                    return group.Members[i];
                }
            }

            return null;
        }

        private static bool MatchesJoinName(BossGroupProfile profile, HealthManager enemy)
        {
            if (profile == null || profile.JoinByName == null || enemy == null)
            {
                return false;
            }

            string name = enemy.gameObject.name.ToLowerInvariant();
            for (int i = 0; i < profile.JoinByName.Length; i++)
            {
                if (name.StartsWith(profile.JoinByName[i]))
                {
                    return true;
                }
            }

            return false;
        }

        // Partes que aparecen despues: hijos del jefe, o jefes hermanos. Nunca enemigos que solo comparten la sala.
        private static bool BelongsToGroup(BossGroup group, HealthManager enemy, bool enemyIsBoss)
        {
            if (group.Leader == null || enemy == null)
            {
                return false;
            }

            if (MatchesJoinName(group.Profile, enemy) && enemy.gameObject.scene == group.Leader.gameObject.scene)
            {
                return true;
            }

            Transform leader = group.Leader.transform;
            Transform candidate = enemy.transform;
            if (candidate.IsChildOf(leader) || leader.IsChildOf(candidate))
            {
                return true;
            }

            return enemyIsBoss && leader.parent != null && candidate.parent == leader.parent;
        }

        private static bool TryJoinBossGroup(HealthManager enemy, EnemyInfo info)
        {
            if (settingUpGroup)
            {
                return true;
            }

            for (int i = BossGroups.Count - 1; i >= 0; i--)
            {
                BossGroup group = BossGroups[i];
                if (group.Finished || group.Leader == null)
                {
                    continue;
                }

                if (BelongsToGroup(group, enemy, info.IsBoss))
                {
                    JoinGroup(group, enemy, info);
                    group.Growth += info.EffectiveMax;
                    return true;
                }
            }

            return false;
        }

        private static void JoinGroup(BossGroup group, HealthManager enemy, EnemyInfo info)
        {
            info.Level = group.LeaderInfo.Level;
            info.ZoneMaximum = group.LeaderInfo.ZoneMaximum;
            info.HealthMultiplier = group.LeaderInfo.HealthMultiplier;
            info.IsBoss = true;
            AddGroupMember(group, enemy, info);
        }

        private static void AddGroupMember(BossGroup group, HealthManager enemy, EnemyInfo info)
        {
            info.Group = group;
            if (!group.Members.Contains(enemy))
            {
                group.Members.Add(enemy);
            }

            group.LastHealth[enemy] = Mathf.Max(0, enemy.hp);
        }

        // Dano real mostrado a una parte del grupo (el mismo valor que el numero de dano).
        internal static void NoteGroupDamage(HealthManager enemy, EnemyInfo info, int shown)
        {
            BossGroup group = info != null ? info.Group : null;
            if (group == null || group.Finished)
            {
                return;
            }

            group.LastHealth[enemy] = Mathf.Max(0, enemy.hp);
            group.LastBossPosition = BossCenter(enemy);
            group.HasBossPosition = true;
            if (group.Split)
            {
                // 0.1.42: con el cuerpo expuesto la barra sigue en el cuerpo aunque algo golpee la armadura
                // (el Grimmchild la golpea durante el aturdimiento y antes la barra saltaba a la armadura).
                // 0.1.49: solo los golpes de amuletos; un golpe tuyo a la armadura siempre vuelve a la armadura
                // (si el cuerpo se escondio sin recibir dano, la barra se quedaba en el cuerpo).
                HealthManager head = FirstOtherMember(group);
                if (enemy != group.Leader)
                {
                    group.HeadLastHitAt = Time.unscaledTime;
                }

                bool keepHead = noteGroupDamageFromCharm && enemy == group.Leader && head != null &&
                    group.DisplayMember == head && head.hp > 0 && HeadExposed(head);
                if (!keepHead)
                {
                    SetSplitDisplay(group, enemy);
                }
            }

            if (group.FinalStage && enemy != group.FinalStageMember)
            {
                // En la etapa final solo cuenta la vida "real" (la cabeza).
                return;
            }

            group.Consumed += shown;
            if (group.LeaderInfo != null)
            {
                group.LeaderInfo.LastDamageTime = Time.unscaledTime;
            }

            // 0.1.44: Sly. Fin de la fase 1: camara lenta y barra oculta; fin de la ultima fase: se cierra la pelea.
            if (group.Profile != null && group.Profile.HideBetweenPhases && enemy == group.Leader && enemy.hp <= 0)
            {
                if (group.LeaderRefills < group.Profile.LeaderExtraPools)
                {
                    if (!group.StageHidden)
                    {
                        group.StageHidden = true;
                        group.StageChangedAt = Time.unscaledTime;
                        LogInfo("Pelea de jefe: fin de la fase " + (group.LeaderRefills + 1) + " de " +
                            enemy.gameObject.name + ", barra oculta hasta la siguiente.");
                        if (!RpgMenu.KillCamRecentlyPlayed(1.5f))
                        {
                            RpgMenu.PlayKillCam(enemy, info, BossCenter(enemy), KillCamKind.Boss);
                        }
                    }

                    return;
                }

                FinishBossGroup(group, enemy);
                return;
            }

            // 0.1.37: el golpe que deja al jefe a 0 y vacia la barra cierra la pelea en ese mismo golpe (el Rey de
            // las Pesadillas Grimm, por ejemplo, no muere por la via normal y antes se esperaba un cuarto de segundo).
            // 0.1.45: basta con el 90% de la barra: el Coleccionista del panteon llego a 0 con 30 de 2419 aun en la
            // barra (algun golpe que el mod no vio) y la camara lenta salia segundos despues.
            if (!group.Split && group.Profile == null && enemy.hp <= 0 && group.Consumed >= group.TotalEffective * 0.9f &&
                !IsHollowKnightBoss(enemy) && !AnyMemberAlive(group))
            {
                FinishBossGroup(group, enemy);
                return;
            }

            // 0.1.40: Falso Caballero (barra partida armadura/cuerpo): en la ultima reserva del cuerpo, el golpe que lo
            // deja a 0 cierra la pelea (en el Hogar de los Dioses el juego no lo rellena y lo mata con una animacion).
            if (group.Split && group.Profile != null && enemy != group.Leader && enemy.hp <= 0 &&
                group.Profile.OtherPoolsToFinish > 0 && group.OtherRefills >= group.Profile.OtherPoolsToFinish - 1)
            {
                FinishBossGroup(group, enemy);
                return;
            }

            if (!group.Split && FinalPoolSpent(group, enemy))
            {
                FinishBossGroup(group, enemy);
            }
        }

        private static void UpdateBossGroups()
        {
            float time = Time.unscaledTime;
            for (int g = BossGroups.Count - 1; g >= 0; g--)
            {
                BossGroup group = BossGroups[g];
                if (group.Finished)
                {
                    BossGroups.RemoveAt(g);
                    continue;
                }

                if (group.Leader == null && !PromoteLeader(group))
                {
                    // Cambio de sala: solo cuenta como victoria si ya le quitaste al menos el 80% de la vida.
                    if (group.Consumed >= group.TotalEffective * 0.8f)
                    {
                        FinishBossGroup(group, null);
                    }

                    BossGroups.RemoveAt(g);
                    continue;
                }

                for (int i = 0; i < group.Members.Count; i++)
                {
                    HealthManager member = group.Members[i];
                    if (member != null)
                    {
                        TrackRevival(group, member);
                    }
                }

                UpdateStagedGroup(group);
                UpdateNextPartReveal(group);
                if (group.Split)
                {
                    UpdateSplitDisplay(group);
                }

                if (AnyMemberActiveAlive(group))
                {
                    group.LastActiveAlive = time;
                }

                if (CheckHitMembersFinish(group))
                {
                    continue;
                }

                // 0.1.51: quedo a 0 sin golpe tuyo y en 1 s no murio por un golpe: muerte por script, se cierra.
                // 0.1.54: solo si ya no se le puede golpear (Grimm queda a -12 tras su ataque del globo y sigue
                // peleando hasta tu golpe). Como mucho 10 s.
                if (group.ScriptZeroAt >= 0f)
                {
                    bool hittable = group.Leader != null && group.Leader.gameObject.activeInHierarchy && !group.Leader.isDead &&
                        HeadExposed(group.Leader);
                    if (hittable)
                    {
                        group.ScriptZeroHittableAt = time;
                    }

                    if (AnyMemberAlive(group))
                    {
                        group.ScriptZeroAt = -1f;
                    }
                    else if ((time - group.ScriptZeroAt >= 1f && time - group.ScriptZeroHittableAt >= 1f) ||
                        time - group.ScriptZeroAt >= 10f)
                    {
                        LogInfo("Pelea de jefe: sigue a 0 sin golpe final, se cierra (muerte por script).");
                        FinishBossGroup(group, group.Leader);
                        continue;
                    }

                    if (!group.Finished)
                    {
                        continue;
                    }
                }

                // 0.1.28: barra vacia del todo y ninguna parte con vida (el jefe hace su animacion de muerte sin morir
                // todavia, como El Coleccionista): se cierra en ese momento, sin esperar los 8 s de abajo. Un cuarto
                // de segundo de margen por si el juego le devuelve vida en el mismo instante.
                if (group.Consumed >= group.TotalEffective && !AnyMemberAlive(group) && !group.StageHidden)
                {
                    if (group.EmptiedAt < 0f)
                    {
                        group.EmptiedAt = time;
                    }
                    else if (time - group.EmptiedAt >= 0.25f)
                    {
                        LogInfo("Pelea de jefe: barra vacia y sin partes con vida, se cierra ya.");
                        FinishBossGroup(group, group.Leader);
                        continue;
                    }
                }
                else
                {
                    group.EmptiedAt = -1f;
                }

                // Muerte por script o fases sin muerte normal (p. ej. la cabeza se esconde sin vaciarse): al menos la
                // mitad de la vida quitada, ninguna parte viva y nada activo durante 8 s. Entre fases la armadura o la
                // fase 2 reaparecen antes, asi que no cierra la pelea antes de tiempo.
                if (group.Consumed >= group.TotalEffective * 0.5f && !AnyMemberAlive(group) && !group.StageHidden &&
                    time - group.LastActiveAlive > 8f)
                {
                    FinishBossGroup(group, group.Leader);
                }
            }
        }

        private static bool CheckHitMembersFinish(BossGroup group)
        {
            BossGroupProfile profile = group.Profile;
            if (profile == null)
            {
                return false;
            }

            // Varios jefes a la vez o jefes por fases: camara lenta por cada uno que cae (no solo con el ultimo).
            if (profile.SegmentedBars || profile.KillCamPerMember)
            {
                HealthManager downedNow = null;
                for (int i = 0; i < group.Members.Count; i++)
                {
                    HealthManager member = group.Members[i];
                    EnemyInfo info = member != null ? GetEnemyInfo(member) : null;
                    if (info != null && info.WasHit && (member.isDead || member.hp <= 0) && !group.StageHidden &&
                        group.DownedMembers.Add(member.GetInstanceID()))
                    {
                        LogInfo("Pelea de jefe: cayo " + member.gameObject.name + ".");
                        if (!RpgMenu.KillCamRecentlyPlayed(1.5f))
                        {
                            RpgMenu.PlayKillCam(member, info, BossCenter(member), KillCamKind.Boss);
                        }

                        AdvanceStagedGroup(group, member);
                        downedNow = member;
                    }
                }

                // 0.1.50: cayo el ultimo (Mato, el ultimo Oblobble...) y su camara lenta ya salio: la pelea se cierra
                // ya, sin otra camara lenta. Antes la barra se quedaba con el resto (p. ej. 30 / 4300) y al rato
                // salia una tercera camara lenta al terminar la sala.
                if (downedNow != null && !group.StageHidden && !AnyMemberAlive(group))
                {
                    LogInfo("Pelea de jefe: cayo la ultima parte (" + downedNow.gameObject.name + "), se cierra la pelea.");
                    FinishBossGroup(group, downedNow, false);
                    return true;
                }
            }

            if (profile.MinHitMembersToFinish > 0)
            {
                HealthManager last = null;
                float lastTime = -1f;
                bool hitAlive = false;
                for (int i = 0; i < group.Members.Count; i++)
                {
                    HealthManager member = group.Members[i];
                    EnemyInfo info = member != null ? GetEnemyInfo(member) : null;
                    if (info == null || !info.WasHit)
                    {
                        continue;
                    }

                    group.HitMembers.Add(member.GetInstanceID());
                    if (!member.isDead && member.hp > 0)
                    {
                        hitAlive = true;
                    }

                    if (info.LastDamageTime > lastTime)
                    {
                        lastTime = info.LastDamageTime;
                        last = member;
                    }
                }

                if (!hitAlive && group.HitMembers.Count >= profile.MinHitMembersToFinish)
                {
                    LogInfo("Pelea de jefe: cayeron los " + group.HitMembers.Count + " jefes golpeados.");
                    FinishBossGroup(group, last != null ? last : group.Leader);
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(profile.FinishWhenMemberFalls))
            {
                for (int i = 0; i < group.Members.Count; i++)
                {
                    HealthManager member = group.Members[i];
                    EnemyInfo info = member != null ? GetEnemyInfo(member) : null;
                    if (info != null && info.WasHit && (member.isDead || member.hp <= 0) &&
                        member.gameObject.name.ToLowerInvariant().StartsWith(profile.FinishWhenMemberFalls))
                    {
                        LogInfo("Pelea de jefe: cayo " + member.gameObject.name + ", fin de la pelea.");
                        FinishBossGroup(group, member);
                        return true;
                    }
                }
            }

            // En Godhome el dato ya esta marcado de la pelea original: alli no sirve de respaldo.
            if (!string.IsNullOrEmpty(profile.VanillaDefeatFlag) && PlayerData.instance != null && !IsGodhomeEncounter())
            {
                FieldInfo flag = typeof(PlayerData).GetField(profile.VanillaDefeatFlag, BindingFlags.Instance | BindingFlags.Public);
                if (flag != null && flag.FieldType == typeof(bool) && (bool)flag.GetValue(PlayerData.instance))
                {
                    LogInfo("Pelea de jefe: el juego marco la victoria (" + profile.VanillaDefeatFlag + ").");
                    // 0.0.95: este cierre llega tarde (el Domador se rinde al morir su bestia y el juego marca la
                    // victoria segundos despues): sin camara lenta, ya salio con la ultima muerte.
                    FinishBossGroup(group, group.Leader, false);
                    return true;
                }
            }

            return false;
        }

        // Falso Caballero: en cuanto la cabeza se puede golpear (aturdido o al caer al vacio) se muestra la barra
        // del cuerpo, y al esconderse vuelve la de la armadura, sin esperar al primer golpe.
        // Solo se usa cuando ya se vio a la cabeza dejar de ser golpeable; si el juego la dejara siempre activa,
        // se mantiene el cambio por golpes y fases.
        private static void UpdateSplitDisplay(BossGroup group)
        {
            HealthManager head = FirstOtherMember(group);
            if (head == null || group.Leader == null)
            {
                return;
            }

            bool exposed = HeadExposed(head);
            if (!exposed)
            {
                group.HeadExposureLearned = true;
            }

            if (group.HeadExposureLearned && exposed != group.HeadWasExposed)
            {
                SetSplitDisplay(group, exposed ? head : group.Leader);
            }

            group.HeadWasExposed = exposed;

            // 0.1.49: el cuerpo se vuelve a proteger sin recibir dano (o sin el dano suficiente) y el juego no avisa:
            // 3,5 s sin golpes al cuerpo desde que salio o desde su ultimo golpe y la barra vuelve a la armadura.
            // Si el cuerpo sigue fuera, el siguiente golpe a el la devuelve al cuerpo.
            if (group.DisplayMember == head && !group.FinalStage)
            {
                float since = Time.unscaledTime - Mathf.Max(group.HeadShownAt, group.HeadLastHitAt);
                if (since > 3.5f)
                {
                    SetSplitDisplay(group, group.Leader);
                }
            }
        }

        // Cambia la parte mostrada en la barra partida (armadura / cuerpo) y anota cuando sale el cuerpo.
        private static void SetSplitDisplay(BossGroup group, HealthManager member)
        {
            if (member == null || group.DisplayMember == member)
            {
                return;
            }

            group.DisplayMember = member;
            if (member != group.Leader)
            {
                group.HeadShownAt = Time.unscaledTime;
            }
        }

        private static bool HeadExposed(HealthManager head)
        {
            if (!head.gameObject.activeInHierarchy)
            {
                return false;
            }

            EnemyInfo info = GetEnemyInfo(head);
            Collider2D collider;
            if (info != null)
            {
                if (!info.ComponentsCached)
                {
                    info.ComponentsCached = true;
                    info.Collider = head.GetComponent<Collider2D>();
                    info.Renderer = head.GetComponentInChildren<Renderer>();
                }

                collider = info.Collider;
            }
            else
            {
                collider = head.GetComponent<Collider2D>();
            }

            return collider == null || collider.enabled;
        }

        // Unica forma de ampliar el maximo: un jefe sin perfil que revive desde 0 (Caballero Hueco, fase 4).
        private static void TrackRevival(BossGroup group, HealthManager member)
        {
            int last;
            group.LastHealth.TryGetValue(member, out last);
            int now = Mathf.Max(0, member.hp);
            if (now > last && group.LoggedJumps < 25)
            {
                group.LoggedJumps++;
                LogInfo("Pelea de jefe: la vida de " + member.gameObject.name + " subio de " + last + " a " + now +
                    " (dano acumulado " + group.Consumed + " / " + group.TotalEffective + ")");
            }

            // 0.1.47: barras partidas o camara lenta por parte (Hermanas de Batalla: la primera hermana vuelve en la
            // fase 2 con mas vida). Si una parte se levanta desde 0, su proxima caida vuelve a tener camara lenta; y
            // si el juego le da mas vida que la que tenia al empezar, su seccion se mide con la nueva.
            if (group.Profile != null && (group.Segmented || group.Profile.KillCamPerMember) && now > 0)
            {
                if (last <= 0 && group.DownedMembers.Remove(member.GetInstanceID()))
                {
                    LogInfo("Pelea de jefe: " + member.gameObject.name + " vuelve a la pelea (" + now + " de vida).");
                }

                EnemyInfo memberInfo = GetEnemyInfo(member);
                if (memberInfo != null && group.Segmented && now > memberInfo.BaseMaxHealth && !group.StageHidden)
                {
                    LogInfo("Pelea de jefe: la seccion de " + member.gameObject.name + " pasa de " +
                        memberInfo.BaseMaxHealth + " a " + now + " de vida.");
                    memberInfo.BaseMaxHealth = now;
                }
            }

            if (now > last && StartAbsoluteRadianceFinal(group, member, GetEnemyInfo(member), last, now))
            {
                group.LastHealth[member] = now;
                return;
            }

            // 0.1.34: vida que baja sin pasar por un golpe del mod (el juego la quita por script, como el Rey de las
            // Pesadillas Grimm al final): tambien se descuenta de la barra, para que llegue a 0 cuando el jefe cae.
            // 0.1.58: el juego le baja la vida antes de empezar la pelea (Grimm del Salon de los Dioses en Ascendido:
            // 1300 -> 930 al empezar): la barra empezaba ya gastada (71%). Sin ningun golpe aun, baja el maximo.
            if (group.Profile == null && last > 0 && now > 0 && now < last && group.Consumed <= 0 && !AnyMemberWasHit(group))
            {
                int shrink = Mathf.Max(0, EffectiveOf(group, member, last) - EffectiveOf(group, member, now));
                group.BaseTotal = Mathf.Max(1, group.BaseTotal - shrink);
                group.LastHealth[member] = now;
                LogInfo("Pelea de jefe: la vida de " + member.gameObject.name + " bajo de " + last + " a " + now +
                    " antes del primer golpe; la barra empieza llena con " + group.TotalEffective + ".");
                return;
            }

            if (group.Profile == null && last > 0 && now < last)
            {
                EnemyInfo memberInfo = GetEnemyInfo(member);
                float multiplier = memberInfo != null ? memberInfo.HealthMultiplier : 1f;
                int drop = Mathf.Max(1, Mathf.RoundToInt((last - now) * multiplier));
                group.Consumed = Mathf.Min(group.TotalEffective, group.Consumed + drop);
                if (group.LoggedJumps < 25)
                {
                    group.LoggedJumps++;
                    LogInfo("Pelea de jefe: la vida de " + member.gameObject.name + " bajo de " + last + " a " + now +
                        " sin golpe del mod (se descuenta " + drop + " de la barra; ultimo golpe hace " +
                        (memberInfo != null ? (Time.unscaledTime - memberInfo.LastDamageTime).ToString("0.00") : "?") + " s).");
                }

                // 0.1.35: si el script lo deja a 0 (muerte del jefe), se cierra ya, sin el margen de 0,25 s.
                // 0.1.51: si fue justo con un golpe tuyo (el resto de ese golpe), se cierra ya; si no, se espera 1 s:
                // si el jefe sigue peleando a 0 (Grimm del Panteon de Hallownest), el golpe final tuyo cierra la pelea.
                if (now <= 0 && group.Consumed >= group.TotalEffective * 0.95f && !IsHollowKnightBoss(member) && !AnyMemberAlive(group))
                {
                    group.LastHealth[member] = now;
                    EnemyInfo zeroInfo = GetEnemyInfo(member);
                    bool withHit = zeroInfo != null && Time.unscaledTime - zeroInfo.LastDamageTime < 0.2f;
                    if (withHit)
                    {
                        LogInfo("Pelea de jefe: el juego dejo a " + member.gameObject.name + " a 0, se cierra ya.");
                        FinishBossGroup(group, member);
                        return;
                    }

                    if (group.ScriptZeroAt < 0f)
                    {
                        group.ScriptZeroAt = Time.unscaledTime;
                        group.ScriptZeroHittableAt = Time.unscaledTime;
                        LogInfo("Pelea de jefe: " + member.gameObject.name + " quedo a 0 sin golpe tuyo; se espera el golpe final.");
                    }
                }
            }

            if (group.Profile == null && last <= 0 && now > 0 && group.Consumed > 0 && group.Revived.Add(member))
            {
                // 0.1.12: la fase 4 del Caballero Hueco ya esta contada desde el principio (1000 + 250).
                if (!IsHollowKnightBoss(member))
                {
                    group.Growth += EffectiveOf(group, member, now);
                }
                else
                {
                    // 0.1.13: la barra se ajusta a la vida real de la fase 4 (la fase 1 puede acabar con algo de resto
                    // y la fase 4 no siempre da 250 justos); asi llega a 0 justo cuando se derrumba.
                    group.Consumed = Mathf.Max(0, group.TotalEffective - EffectiveOf(group, member, now));
                }
            }
            else if (group.Profile == null && last > 0 && now > last && group.Consumed <= 0)
            {
                // 0.0.59: el juego le sube la vida al empezar la pelea (Defensor del Estiercol: 700 -> 750)
                // antes de que haya dano. El maximo mostrado sube igual, si no la barra llegaba a 0 antes de tiempo.
                // 0.0.60: si la tabla de la wiki ya conto esa vida, no se suma otra vez.
                int counted;
                group.CountedRaw.TryGetValue(member, out counted);
                int from = Mathf.Max(last, counted);
                if (now > from)
                {
                    group.Growth += EffectiveOf(group, member, now - from);
                    group.CountedRaw[member] = now;
                }
            }
            else if (group.Profile == null && last > 0 && now > last && group.Consumed > 0 && IsHollowKnightBoss(member))
            {
                // 0.1.11: Caballero Hueco con Hornet de Soñadora: si no se le invade, el juego le devuelve vida y la
                // pelea sigue. El maximo sube igual, si no la barra llegaba a 0 con el aun peleando.
                group.Growth += EffectiveOf(group, member, now - last);
            }
            else if (group.Profile != null && now > last && IsPoolEnd(member, last))
            {
                // Cambio de fase: la reserva acabo con un pequeno resto (1-5 de vida). Se descuenta solo ese resto
                // de ESTA parte; el maximo no cambia porque las reservas ya estaban contadas en el perfil.
                if (!group.FinalStage)
                {
                    group.Consumed += EffectiveOf(group, member, last);
                }

                if (member == group.Leader)
                {
                    group.LeaderRefills++;
                    if (group.Profile.ExactPoolOnRefill)
                    {
                        // La barra queda con la vida real de la fase nueva (el maximo se ajusta a lo ya quitado + eso).
                        group.Growth = group.Consumed + EffectiveOf(group, member, now) - group.BaseTotal;
                    }

                    if (group.Profile.HideBetweenPhases && group.StageHidden)
                    {
                        group.StageHidden = false;
                        LogInfo("Pelea de jefe: empieza la fase " + (group.LeaderRefills + 1) + " de " +
                            member.gameObject.name + " (" + now + " de vida), barra visible.");
                    }

                    if (group.Split)
                    {
                        // La armadura se rellena al empezar el aturdimiento: sale la cabeza.
                        HealthManager other = FirstOtherMember(group);
                        SetSplitDisplay(group, other != null ? other : member);
                    }
                }
                else
                {
                    group.OtherRefills++;
                    if (group.Split)
                    {
                        // La cabeza termino una reserva: vuelve la armadura. En la ultima reserva el juego mata al
                        // jefe por script (registro: la 4.a reserva de la cabeza termina justo al morir).
                        SetSplitDisplay(group, group.Leader);
                        if (group.OtherRefills >= group.Profile.OtherPoolsToFinish)
                        {
                            group.LastHealth[member] = now;
                            FinishBossGroup(group, member);
                            return;
                        }
                    }
                    else if (!group.FinalStage && group.Profile.FinalStageAfterOtherPools > 0 &&
                        group.OtherRefills >= group.Profile.FinalStageAfterOtherPools)
                    {
                        EnterFinalStage(group, member);
                    }
                }
            }

            group.LastHealth[member] = now;

            // 0.1.12: el Caballero Hueco no muere al vaciar la fase 4 (se derrumba por script): ahi acaba la pelea.
            if (now <= 0 && IsHollowKnightBoss(member) && group.Revived.Contains(member) && !group.Finished)
            {
                LogInfo("Pelea de jefe: el Caballero Hueco se derrumba al vaciar la fase 4.");
                FinishBossGroup(group, member);
            }
        }

        // Segunda barra: la ultima reserva de la cabeza (la caida al vacio). Empieza llena y solo baja con
        // golpes a esa parte; los golpes a la armadura del salto final ya no cuentan.
        private static void EnterFinalStage(BossGroup group, HealthManager member)
        {
            EnemyInfo info = GetEnemyInfo(member);
            float multiplier = info != null ? info.HealthMultiplier : group.LeaderInfo.HealthMultiplier;
            int firstPool = info != null ? info.BaseMaxHealth : Mathf.Max(1, member.hp);
            group.FinalStage = true;
            group.FinalStageMember = member;
            group.BaseTotal = PoolEffective(firstPool * group.Profile.FinalStageFraction, multiplier);
            group.Growth = 0;
            group.Consumed = 0;
            LogInfo("Pelea de jefe: etapa final (" + member.gameObject.name + "), vida mostrada " + group.BaseTotal);
        }

        // Una subida de vida cuenta como fin de reserva si venia de poca vida (25% o menos de su maximo).
        private static bool IsPoolEnd(HealthManager member, int lastHealth)
        {
            EnemyInfo info = GetEnemyInfo(member);
            int baseHealth = info != null ? info.BaseMaxHealth : lastHealth;
            return lastHealth <= baseHealth * 0.25f;
        }

        // Ultima reserva casi vacia: el juego mata al jefe por script sin llegar a 0 (Falso Caballero).
        private static bool FinalPoolSpent(BossGroup group, HealthManager member)
        {
            BossGroupProfile profile = group.Profile;
            if (profile == null || member == null)
            {
                return false;
            }

            EnemyInfo info = GetEnemyInfo(member);
            int baseHealth = info != null ? info.BaseMaxHealth : 1;
            bool low = member.hp <= baseHealth * 0.15f;
            if (member == group.Leader)
            {
                return profile.LeaderPoolsToFinish > 0 && group.Members.Count == 1 &&
                    group.LeaderRefills >= profile.LeaderPoolsToFinish - 1 && low;
            }

            return profile.OtherPoolsToFinish > 0 && group.OtherRefills >= profile.OtherPoolsToFinish - 1 && low;
        }

        private static bool PromoteLeader(BossGroup group)
        {
            for (int i = 0; i < group.Members.Count; i++)
            {
                HealthManager member = group.Members[i];
                EnemyInfo info = member != null ? GetEnemyInfo(member) : null;
                if (member != null && info != null && member.hp > 0)
                {
                    group.Leader = member;
                    group.LeaderInfo = info;
                    return true;
                }
            }

            return false;
        }

        private static int EffectiveOf(BossGroup group, HealthManager member, int raw)
        {
            EnemyInfo info = GetEnemyInfo(member);
            if (info != null)
            {
                return info.EffectiveFromRaw(raw);
            }

            return raw <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(raw * group.LeaderInfo.HealthMultiplier));
        }

        private static bool MemberAlive(HealthManager member)
        {
            if (member == null || member.hp <= 0)
            {
                return false;
            }

            EnemyInfo info = GetEnemyInfo(member);
            return info == null || !info.Killed;
        }

        private static bool AnyMemberWasHit(BossGroup group)
        {
            for (int i = 0; i < group.Members.Count; i++)
            {
                EnemyInfo info = group.Members[i] != null ? GetEnemyInfo(group.Members[i]) : null;
                if (info != null && info.WasHit)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AnyMemberAlive(BossGroup group)
        {
            for (int i = 0; i < group.Members.Count; i++)
            {
                if (MemberAlive(group.Members[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AnyMemberActiveAlive(BossGroup group)
        {
            for (int i = 0; i < group.Members.Count; i++)
            {
                HealthManager member = group.Members[i];
                if (MemberAlive(member) && member.gameObject.activeInHierarchy)
                {
                    return true;
                }
            }

            return false;
        }

        // Muerte de una parte. Cierra la pelea segun el perfil (muertes conocidas) o cuando no queda nadie vivo.
        private static bool HandleGroupDeath(HealthManager enemy, EnemyInfo info)
        {
            BossGroup group = info.Group;
            if (group == null)
            {
                return false;
            }

            if (group.Finished)
            {
                return true;
            }

            // Varios jefes a la vez: el que muere con Die (como el primer Señor Mantis) tiene su camara lenta aqui,
            // porque despues ya no esta en la lista de enemigos y la comprobacion de cada frame no lo ve.
            if (group.Profile != null && (group.Profile.SegmentedBars || group.Profile.KillCamPerMember) && info.WasHit &&
                group.DownedMembers.Add(enemy.GetInstanceID()))
            {
                group.HitMembers.Add(enemy.GetInstanceID());
                LogInfo("Pelea de jefe: cayo " + enemy.gameObject.name + ".");
                RpgMenu.PlayKillCam(enemy, info, BossCenter(enemy), KillCamKind.Boss);
                AdvanceStagedGroup(group, enemy);
            }

            bool isLeader = enemy == group.Leader;
            if (isLeader)
            {
                group.LeaderDeaths++;
            }
            else
            {
                group.OtherDeaths++;
            }

            BossGroupProfile profile = group.Profile;
            bool finished;
            if (profile != null && profile.OtherPoolsToFinish > 0)
            {
                // Falso Caballero / Campeon Fallido: la pelea acaba al terminar la 4.a reserva de la cabeza
                // (contando cambios de fase y muertes) o si muere la propia armadura.
                finished = isLeader || group.OtherRefills + group.OtherDeaths >= profile.OtherPoolsToFinish;
            }
            else if (profile != null && profile.LeaderPoolsToFinish > 0 && group.Members.Count == 1)
            {
                // Maestro / Tirano de Almas con la fase 2 en el mismo objeto: la primera reserva es solo la fase 1.
                finished = group.LeaderRefills + group.LeaderDeaths >= profile.LeaderPoolsToFinish;
            }
            else
            {
                finished = !AnyMemberAlive(group);
            }

            if (finished)
            {
                FinishBossGroup(group, enemy);
            }

            return true;
        }

        // Fin de la pelea: EXP una sola vez segun la vida original total, un punto de jefe y rotura de la barra.
        private static void FinishBossGroup(BossGroup group, HealthManager lastHit, bool playKillCam = true)
        {
            if (group.Finished)
            {
                return;
            }

            group.Finished = true;
            EnemyInfo leaderInfo = group.LeaderInfo;
            int total = group.TotalEffective;
            LogInfo("Pelea de jefe terminada: dano real " + group.Consumed + " de " + total +
                " (muertes del lider " + group.LeaderDeaths + ", de otras partes " + group.OtherDeaths + ")");
            group.Consumed = total;
            if (SaveData != null && !IsGodhomeEncounter() && leaderInfo != null)
            {
                EnemyInfo totalInfo = new EnemyInfo
                {
                    BaseMaxHealth = Mathf.Max(1, Mathf.RoundToInt(total / Mathf.Max(1f, leaderInfo.HealthMultiplier))),
                    Level = leaderInfo.Level,
                    ZoneMaximum = leaderInfo.ZoneMaximum,
                    HealthMultiplier = leaderInfo.HealthMultiplier,
                    IsBoss = true
                };
                Vector3 position = lastHit != null ? lastHit.transform.position :
                    group.Leader != null ? group.Leader.transform.position : Vector3.zero;
                AddExperience(GetBossExperience(totalInfo), position);
                HealthManager pointSource = FirstBossMember(group);
                if (pointSource != null)
                {
                    AwardUniqueBossPoint(pointSource);
                }
                else if (!string.IsNullOrEmpty(group.BossId) && !IsColosseumTrialScene(CurrentSceneName()) &&
                    DefeatedBossIds.Add(group.BossId))
                {
                    // El jefe ya no existe (lo quito el juego al morir): se usa el id guardado al empezar.
                    GrantBossRewards(group.BossId);
                }
            }

            for (int i = 0; i < group.Members.Count; i++)
            {
                EnemyInfo memberInfo = group.Members[i] != null ? GetEnemyInfo(group.Members[i]) : null;
                if (memberInfo != null)
                {
                    memberInfo.Killed = true;
                }
            }

            if (leaderInfo != null)
            {
                leaderInfo.Killed = true;
            }

            RpgMenu.NotifyEnemyKilled(group.Leader, leaderInfo);
            HealthManager camTarget = lastHit != null ? lastHit : group.Leader;
            // 0.1.13: primero el centro del jefe en su ultimo golpe (el origen del objeto puede estar lejos de su
            // cuerpo, como en el Caballero Hueco al derrumbarse).
            Vector3 camPosition = group.HasBossPosition ? group.LastBossPosition :
                camTarget != null ? camTarget.transform.position :
                HeroController.instance != null ? HeroController.instance.transform.position : Vector3.zero;
            // 0.1.11: el Caballero Hueco invadido con el Aguijon Onirico se cierra al cambiar de sala: sin camara lenta.
            if (lastHit == null && group.Leader == null && SkipKillCamOnRoomChange(group))
            {
                playKillCam = false;
            }

            if (playKillCam && !RpgMenu.KillCamRecentlyPlayed(4f))
            {
                HealthManager boundsTarget = group.HasBossPosition ? null : camTarget;
                RpgMenu.PlayKillCam(boundsTarget, boundsTarget != null ? GetEnemyInfo(boundsTarget) : null, camPosition, KillCamKind.Boss);
            }
        }

        // Centro del jefe (sus colisiones) o su posicion si no tiene.
        private static Vector3 BossCenter(HealthManager enemy)
        {
            Collider2D collider = enemy.GetComponent<Collider2D>();
            return collider != null && collider.enabled ? collider.bounds.center : enemy.transform.position;
        }

        private static HealthManager FirstBossMember(BossGroup group)
        {
            if (group.Leader != null && IsBossEnemy(group.Leader))
            {
                return group.Leader;
            }

            for (int i = 0; i < group.Members.Count; i++)
            {
                if (group.Members[i] != null && IsBossEnemy(group.Members[i]))
                {
                    return group.Members[i];
                }
            }

            return null;
        }
    }
}
