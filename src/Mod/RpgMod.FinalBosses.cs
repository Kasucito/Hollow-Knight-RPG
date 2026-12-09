using System;
using UnityEngine;

namespace HollowKnightRPG
{
    // 0.1.10: final verdadero (Sueño No Más).
    // - Radiance (en su sueño, no la de Godhome): la pelea empieza con 3000 de vida y termina por script en 1300
    //   (wiki: hay que quitarle 1700). La barra solo cuenta esos 1700 y la pelea se cierra (camara lenta, punto)
    //   con el golpe final en lo alto de la subida.
    // - Caballero Hueco con el Corazón del Vacío: no muere, Hornet lo sujeta y lo invade el Aguijón Onírico
    //   (0.1.11: sin camara lenta; la pelea se cierra al cambiar de sala con su punto).
    public sealed partial class RpgMod
    {
        private const int RadianceScriptEnd = 1300;
        // 0.1.55: 1900 hasta la subida + 300 de la fase final (registro: la fase final empieza en 1000 y el golpe que la
        // baja de 711 a 699 es el ultimo; termina al llegar a 700). La wiki dice 281.
        private const int AbsoluteRadianceFightHealth = 2200;

        private const float RadianceClimbSeconds = 10f;
        private static int loggedNonNailTopHits;

        // Vida a la que el juego termina la pelea por script (0 = muere de forma normal).
        private static int ScriptEndHealth(HealthManager enemy)
        {
            if (enemy == null)
            {
                return 0;
            }

            string scene = enemy.gameObject.scene.name ?? string.Empty;
            string name = enemy.gameObject.name ?? string.Empty;

            // 0.1.38: Radiancia Absoluta (Hogar de los Dioses y Panteones): segun la wiki la pelea suma 2181 de vida
            // (400 + 450 + 300 + 750 + 281) y el juego la termina por script; la barra cuenta solo esos 2181 y el
            // golpe que los completa cierra la pelea (es el ultimo, en lo alto de la subida).
            if (scene.StartsWith("GG_Radiance", StringComparison.OrdinalIgnoreCase) &&
                name.IndexOf("Radiance", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return Mathf.Max(0, enemy.hp - AbsoluteRadianceFightHealth);
            }

            if (IsGodhomeEncounter())
            {
                return 0;
            }
            if (scene.StartsWith("Dream_Final_Boss", StringComparison.OrdinalIgnoreCase) &&
                name.StartsWith("Radiance", StringComparison.OrdinalIgnoreCase))
            {
                return RadianceScriptEnd;
            }

            return 0;
        }

        // 0.1.53: Radiancia Absoluta (wiki: 400 + 450 + 300 + 750 + 281). Registro del Panteon de Hallownest: empieza
        // con 3000; las fases 1-4 acaban en 1100, pero se le sigue pegando un poco hasta la subida (llego a 985) y
        // al empezar la fase final el juego le pone 1000 de vida. La fase final son 281 desde ese valor.
        private const int AbsoluteRadianceFinalPool = 300;
        private const int AbsoluteRadiancePhasesBeforeClimb = 1900;
        private static int loggedRadianceFinalHits;

        private static void SetupAbsoluteRadiance(HealthManager enemy, EnemyInfo info)
        {
            if (enemy == null || info == null || info.ScriptEndRaw <= 0 ||
                !enemy.gameObject.scene.name.StartsWith("GG_Radiance", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            info.ClimbRaw = Mathf.Max(1, enemy.hp - AbsoluteRadiancePhasesBeforeClimb);
            info.FinalPoolRaw = AbsoluteRadianceFinalPool;
            info.FinalEndRaw = 0;
            loggedRadianceFinalHits = 0;
        }

        // 0.1.54: el juego empieza la fase final con la accion SetHP (pone 1000 de vida, venga de mas o de menos).
        internal static void OnSetHpAction(HealthManager enemy, int value)
        {
            EnemyInfo info = GetEnemyInfo(enemy);
            if (info == null || info.ClimbRaw <= 0 || info.FinalEndRaw > 0 || info.Group == null || info.Group.Finished ||
                value <= 0 || value > info.ClimbRaw + 200)
            {
                return;
            }

            int last;
            info.Group.LastHealth.TryGetValue(enemy, out last);
            if (StartAbsoluteRadianceFinal(info.Group, enemy, info, Mathf.Min(last, info.ClimbRaw), value, true))
            {
                info.Group.LastHealth[enemy] = enemy.hp;
            }
        }

        // Diagnostico de la fase final de la Radiancia Absoluta: estados de su maquina de estados y su vida, para
        // saber en que vida termina de verdad.
        private static HealthManager radianceDiagTarget;
        // 0.1.56: el registro muestra que no muere justo al bajar de 700 (una vez a 699, otra a 636): el juego la mata
        // en un golpe posterior: tras bajar de 700 pasa a "Death Ready" y el siguiente golpe tuyo es el final.
        private static bool radianceBelowEnd;
        private static int radianceEndLines;
        private static readonly System.Collections.Generic.Dictionary<string, string> radianceDiagStates =
            new System.Collections.Generic.Dictionary<string, string>();
        private static int radianceDiagLines;

        private static void UpdateAbsoluteRadianceDiag()
        {
            HealthManager target = radianceDiagTarget;
            if (target == null)
            {
                return;
            }

            EnemyInfo info = GetEnemyInfo(target);
            BossGroup group = info != null ? info.Group : null;
            PlayMakerFSM[] fsms = target.GetComponents<PlayMakerFSM>();
            for (int i = 0; i < fsms.Length; i++)
            {
                PlayMakerFSM fsm = fsms[i];
                if (fsm == null)
                {
                    continue;
                }

                string state = fsm.ActiveStateName ?? "-";
                string previous;
                bool changed = !radianceDiagStates.TryGetValue(fsm.FsmName, out previous) || previous != state;
                if (!changed)
                {
                    continue;
                }

                radianceDiagStates[fsm.FsmName] = state;
                bool control = fsm.FsmName == "Control";
                if (radianceBelowEnd ? (control && radianceEndLines++ < 30) : radianceDiagLines++ < 40)
                {
                    LogInfo("Radiancia Absoluta, fase final: FSM " + fsm.FsmName + " -> " + state + " (vida " + target.hp +
                        (target.IsInvincible ? ", invulnerable" : "") + ").");
                }

                if (!control)
                {
                    continue;
                }

                // 0.1.57: registro: tras bajar de 700 pasa a "Death Ready" (espera el ultimo golpe) y con ese golpe a
                // "Knight Break Antic". El golpe final se cierra en CheckScriptedBossEnd; esto es el respaldo.
                radianceDeathReady = state == "Death Ready";
                if (state.StartsWith("Knight Break", StringComparison.OrdinalIgnoreCase) && group != null && !group.Finished)
                {
                    LogInfo("Pelea de jefe: la Radiancia Absoluta cae (estado " + state + ", vida " + target.hp + ").");
                    FinishBossGroup(group, target);
                }
            }
        }

        private static bool radianceDeathReady;

        // Llamado cuando el juego le sube la vida a un jefe: si es la Radiancia Absoluta tras la fase 4, empieza la
        // fase final; la barra pasa a contar sus 281 desde ahi.
        private static bool StartAbsoluteRadianceFinal(BossGroup group, HealthManager member, EnemyInfo info, int last, int now,
            bool fromSetHp = false)
        {
            if (info == null || info.ClimbRaw <= 0 || info.FinalEndRaw > 0 || last <= 0 || last > info.ClimbRaw ||
                (!fromSetHp && now <= last))
            {
                return false;
            }

            radianceDiagTarget = member;
            radianceDiagStates.Clear();
            radianceDiagLines = 0;
            radianceBelowEnd = false;
            radianceEndLines = 0;
            radianceDeathReady = false;

            info.FinalEndRaw = Mathf.Max(1, now - info.FinalPoolRaw);
            group.Consumed = Mathf.Max(0, group.TotalEffective - info.EffectiveFromRaw(now));
            LogInfo("Pelea de jefe: fase final de la Radiancia Absoluta (vida " + last + " -> " + now + "), termina en " +
                info.FinalEndRaw + "; barra " + group.CurrentEffective + " / " + group.TotalEffective + ".");
            return true;
        }

        // Golpe del jugador a un jefe que termina por script: el golpe final cierra la pelea.
        private static void CheckScriptedBossEnd(HealthManager enemy, EnemyInfo info, int healthBefore, bool playerHit, bool nailHit)
        {
            if (info == null || info.ScriptEndRaw <= 0)
            {
                return;
            }

            // 0.1.38: en la Radiancia Absoluta el final por script llega con el ultimo golpe: se cierra en ese golpe.
            if (enemy.gameObject.scene.name.StartsWith("GG_Radiance", StringComparison.OrdinalIgnoreCase))
            {
                // 0.1.53: solo en la fase final (antes se cerraba al bajar de 819, cuando aun quedaba la fase final).
                if (info.ClimbRaw > 0)
                {
                    if (info.FinalEndRaw <= 0)
                    {
                        return;
                    }

                    if (playerHit && loggedRadianceFinalHits++ < 50)
                    {
                        LogInfo("Radiancia Absoluta, fase final: vida " + healthBefore + " -> " + enemy.hp + " (termina en " + info.FinalEndRaw + ").");
                    }

                    // 0.1.57: si ya estaba en "Death Ready", este es el golpe final de verdad.
                    if (playerHit && radianceDeathReady && info.Group != null && !info.Group.Finished)
                    {
                        LogInfo("Pelea de jefe: golpe final a la Radiancia Absoluta (vida " + healthBefore + " -> " + enemy.hp + ").");
                        FinishBossGroup(info.Group, enemy);
                        return;
                    }

                    // 0.1.56: por debajo de 700 ya no se cierra con el golpe: se espera a que el juego la de por vencida.
                    if (playerHit && enemy.hp <= info.FinalEndRaw)
                    {
                        if (!radianceBelowEnd)
                        {
                            LogInfo("Pelea de jefe: la Radiancia Absoluta baja de " + info.FinalEndRaw + " (vida " + healthBefore +
                                " -> " + enemy.hp + "); se espera su caida.");
                        }

                        radianceBelowEnd = true;
                    }

                    return;
                }

                if (playerHit && enemy.hp <= info.ScriptEndRaw && info.Group != null && !info.Group.Finished)
                {
                    LogInfo("Pelea de jefe: golpe final a la Radiancia Absoluta (vida " + healthBefore + " -> " + enemy.hp + ").");
                    FinishBossGroup(info.Group, enemy);
                }

                return;
            }

            // 0.1.11: al llegar a 1300 la Radiance se aturde y aun recibe golpes antes de la subida. La pelea solo se
            // cierra con el golpe final en lo alto, que llega bastante despues (la subida dura mas de 10 s).
            if (info.ScriptEndReachedTime < 0f && enemy.hp <= info.ScriptEndRaw)
            {
                info.ScriptEndReachedTime = Time.time;
                LogInfo("Pelea de jefe: " + enemy.gameObject.name + " llega a " + enemy.hp + " de vida (empieza la subida).");
                return;
            }

            if (!playerHit || healthBefore > info.ScriptEndRaw || info.ScriptEndReachedTime < 0f ||
                Time.time - info.ScriptEndReachedTime < RadianceClimbSeconds)
            {
                return;
            }

            // 0.1.97: en lo alto la Radiance solo cae con un golpe de aguijon (wiki: "she must be struck with the Nail
            // just once"); un hechizo le quita vida pero no la termina, y antes cerraba la pelea antes de tiempo.
            if (!nailHit)
            {
                if (loggedNonNailTopHits++ < 5)
                    LogInfo("Pelea de jefe: golpe que no es de aguijon a " + enemy.gameObject.name + " en lo alto; no la termina.");
                return;
            }

            BossGroup group = info.Group;
            if (group != null && !group.Finished)
            {
                LogInfo("Pelea de jefe: golpe final a " + enemy.gameObject.name + " (vida " + healthBefore + ", termina por script en " +
                    info.ScriptEndRaw + ").");
                FinishBossGroup(group, enemy);
            }
        }

        // 0.1.11: el Caballero Hueco con el Corazon del Vacio ya no tiene camara lenta propia (la tiene la Radiance).
        // Si se le invade con el Aguijon Onirico, la pelea se cierra al cambiar de sala sin camara lenta. Si muere
        // de verdad (final 1, o con Hornet de Soñadora) la cierra su muerte normal, con camara lenta.
        private static bool IsHollowKnightBoss(HealthManager enemy)
        {
            return enemy != null && enemy.gameObject.name.StartsWith("Hollow Knight Boss", StringComparison.OrdinalIgnoreCase);
        }

        // 0.1.12: el Caballero Hueco tiene 1000 de vida y al vaciarla el juego le da 250 mas para la fase 4 (wiki).
        // La barra cuenta las dos desde el principio, asi no empieza en 2500 y luego crece.
        private const int HollowKnightPhase4Health = 250;

        private static int HollowKnightPhase4Extra(BossGroup group, HealthManager boss)
        {
            if (!IsHollowKnightBoss(boss))
            {
                return 0;
            }

            EnemyInfo info = GetEnemyInfo(boss);
            float multiplier = info != null ? info.HealthMultiplier : 1f;
            return Mathf.RoundToInt(HollowKnightPhase4Health * multiplier);
        }

        // 0.1.15: con el Corazon del Vacio, mientras Hornet sujeta al Caballero Hueco (se queda invulnerable en la
        // fase 4 despues de golpearlo) su barra se oculta. Si se le ignora y se suelta, vuelve a verse y la pelea
        // sigue; si se le invade con el Aguijon Onirico, se pasa a la Radiance.
        private const float HollowKnightHoldSeconds = 0.35f;
        private static HealthManager hkTracked;
        private static int hkPhase4Peak;
        private static float hkInvincibleSince = -1f;
        private static bool hkBarHidden;

        internal static bool HideBossBar(HealthManager enemy)
        {
            if (enemy == null)
            {
                return false;
            }

            // 0.1.18: la Radiance ya vacia (aturdida y durante la subida) no muestra la barra en 0.
            EnemyInfo info = GetEnemyInfo(enemy);
            if (info != null && info.ScriptEndRaw > 0 && info.ScriptEndReachedTime >= 0f)
            {
                return true;
            }

            // 0.1.43: Oro y Mato entre la primera y la segunda fase.
            if (info != null && info.Group != null && info.Group.StageHidden && !info.Group.Finished)
            {
                return true;
            }

            return hkBarHidden && enemy == hkTracked;
        }

        private static void UpdateFinalBosses()
        {
            UpdateAbsoluteRadianceDiag();
            GameManager gameManager = GameManager.instance;
            string scene = gameManager != null ? gameManager.sceneName : null;
            if (scene == null || !scene.StartsWith("Room_Final_Boss_Core", StringComparison.OrdinalIgnoreCase) ||
                PlayerData.instance == null || !PlayerData.instance.gotShadeCharm)
            {
                hkTracked = null;
                hkBarHidden = false;
                return;
            }

            if (hkTracked == null)
            {
                foreach (System.Collections.Generic.KeyValuePair<HealthManager, EnemyInfo> pair in Enemies)
                {
                    if (IsHollowKnightBoss(pair.Key))
                    {
                        hkTracked = pair.Key;
                        hkPhase4Peak = 0;
                        hkInvincibleSince = -1f;
                        hkBarHidden = false;
                        hkLastHp = pair.Key.hp;
                        hkLastDamageTime = -100f;
                        hkHornetSeen = false;
                        hkHornetReleased = false;
                        hkHornetCached = false;
                        hkNextHornetScan = 0f;
                        hkLastStates = string.Empty;
                        hkStateLogs = 0;
                        hkSealedArmed = false;
                        hkHornetSceneStarted = false;
                        hkSealedPlayed = false;
                        break;
                    }
                }

                if (hkTracked == null)
                {
                    return;
                }
            }

            EnemyInfo info = GetEnemyInfo(hkTracked);
            BossGroup group = info != null ? info.Group : null;

            // 0.1.94: final de los Hermanos Sellados. La pelea ya se cerro (con camara lenta) al derrumbarse; si se
            // ignora el Aguijon Onirico, el juego le devuelve vida y el golpe que lo deja a 0 de nuevo confirma el
            // final: segunda camara lenta, sin premios (ya se dieron).
            // 0.1.96: se arma al empezar la escena de Hornet (estados "H ...") o si el juego le devuelve vida; salta
            // solo en el golpe que lo pasa de vida > 0 a 0 (no en el derrumbe que puede venir justo tras el grito).
            if (group != null && group.Finished)
            {
                int hp = hkTracked.hp;
                string control = HollowKnightControlState();
                if (control.StartsWith("H ", StringComparison.Ordinal) || hp > hkPostLastHp)
                {
                    hkSealedArmed = true;
                }

                if (hkSealedArmed && !hkSealedPlayed && hkPostLastHp > 0 && hp <= 0)
                {
                    hkSealedPlayed = true;
                    LogInfo("Caballero Hueco: golpe final con Hornet (Hermanos Sellados), camara lenta.");
                    RpgMenu.PlayKillCam(hkTracked, info, hkTracked.transform.position, KillCamKind.Boss);
                }

                hkPostLastHp = hp;
            }
            else
            {
                hkPostLastHp = hkTracked.hp;
            }

            if (group == null || group.Finished || hkTracked.hp <= 0 || !group.Revived.Contains(hkTracked))
            {
                SetHollowKnightBarHidden(false);
                return;
            }

            hkPhase4Peak = Mathf.Max(hkPhase4Peak, hkTracked.hp);
            bool hitInPhase4 = hkTracked.hp < hkPhase4Peak;
            float now = Time.time;
            if (hkTracked.hp < hkLastHp)
            {
                hkLastDamageTime = now;
            }

            hkLastHp = hkTracked.hp;

            // 0.1.16: tres señales de que Hornet lo sujeta (la 0.1.15 solo miraba la invulnerabilidad y no basto):
            // 1) el estado de sus maquinas de estados (Hornet / atado / sujeto...), 2) Hornet en escena mientras
            // el Caballero Hueco no recibe daño, 3) invulnerable un momento tras golpearlo en la fase 4.
            bool stateSaysHeld = HollowKnightStateSaysHeld();

            // 0.1.95: con el Corazon del Vacio, Hornet puede llegar antes de vaciar la fase 4 (registro: con 85 de
            // vida, estados "H Stab Antic" -> "H Scene 1"...). Al empezar esa escena se cierra la pelea con su camara
            // lenta, como cuando se derrumba con 0 de vida.
            if (hkHornetSceneStarted)
            {
                hkHornetSceneStarted = false;
                LogInfo("Pelea de jefe: grito del Caballero Hueco antes de la escena de Hornet (vida " + hkTracked.hp + "): se cierra la pelea.");
                FinishBossGroup(group, hkTracked);
                SetHollowKnightBarHidden(false);
                return;
            }
            bool hornetPresent = HornetActive(now);
            if (hornetPresent && !hkHornetSeen)
            {
                hkHornetSeen = true;
                hkHornetSeenTime = now;
            }

            // Si recibe daño despues de que apareciera Hornet (se solto y la pelea sigue), esa señal ya no cuenta.
            if (hkHornetSeen && hkLastDamageTime > hkHornetSeenTime + 0.5f)
            {
                hkHornetReleased = true;
            }

            bool hornetHolds = hornetPresent && !hkHornetReleased && now - hkLastDamageTime > 0.5f;
            bool invincibleHold = false;
            if (hkTracked.IsInvincible && hitInPhase4)
            {
                if (hkInvincibleSince < 0f)
                {
                    hkInvincibleSince = now;
                }

                invincibleHold = now - hkInvincibleSince >= HollowKnightHoldSeconds;
            }
            else
            {
                hkInvincibleSince = -1f;
            }

            SetHollowKnightBarHidden(stateSaysHeld || hornetHolds || invincibleHold);
        }

        private static bool hkHornetSceneStarted;
        private static int hkPostLastHp;

        private static bool IsHornetSceneState(string state)
        {
            return state.StartsWith("H ", StringComparison.Ordinal) ||
                state.IndexOf("Roar", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string HollowKnightControlState()
        {
            PlayMakerFSM[] fsms = hkTracked.GetComponents<PlayMakerFSM>();
            for (int i = 0; i < fsms.Length; i++)
            {
                if (fsms[i] != null && fsms[i].FsmName == "Control")
                {
                    return fsms[i].ActiveStateName ?? string.Empty;
                }
            }

            return string.Empty;
        }
        private static bool hkSealedArmed;
        private static bool hkSealedPlayed;
        private static float hkLastDamageTime = -100f;
        private static int hkLastHp;
        private static bool hkHornetSeen;
        private static bool hkHornetReleased;
        private static float hkHornetSeenTime;
        private static float hkNextHornetScan;
        private static bool hkHornetCached;
        private static string hkLastStates = string.Empty;
        private static int hkStateLogs;

        private static readonly string[] HeldStateWords = { "hornet", "bind", "bound", "tied", "tie ", "grab", "held", "hold", "dream", "struggle" };

        // Estados activos de las maquinas del Caballero Hueco (se anotan en el log cuando cambian, en la fase 4).
        private static bool HollowKnightStateSaysHeld()
        {
            PlayMakerFSM[] fsms = hkTracked.GetComponents<PlayMakerFSM>();
            string states = string.Empty;
            bool held = false;
            for (int i = 0; i < fsms.Length; i++)
            {
                string state = fsms[i] != null ? fsms[i].ActiveStateName ?? string.Empty : string.Empty;
                states += (i > 0 ? ", " : string.Empty) + fsms[i].FsmName + "@" + state;
                string lower = state.ToLowerInvariant();
                // 0.1.96: la escena de Hornet empieza con el grito del Caballero Hueco ("Tele Out RoarP4" / "Roar
                // Antic" / "Long Roar"), justo tras el golpe que lo deja bajo el umbral; en la 0.1.95 se esperaba a
                // "H Stab Antic" y la camara lenta salia un buen rato despues del grito.
                if (fsms[i].FsmName == "Control" && IsHornetSceneState(state))
                {
                    hkHornetSceneStarted = true;
                }

                // 0.1.95: "Waiting for Hornet Scene" (Phase Control) dura toda la fase 4: no es que Hornet lo sujete
                // (ocultaba la barra en toda la fase 4).
                if (lower.Contains("waiting"))
                {
                    continue;
                }

                for (int w = 0; w < HeldStateWords.Length && !held; w++)
                {
                    held = lower.Contains(HeldStateWords[w]);
                }
            }

            if (states != hkLastStates)
            {
                hkLastStates = states;
                if (hkStateLogs++ < 60)
                {
                    LogInfo("Caballero Hueco (fase 4, vida " + hkTracked.hp + (hkTracked.IsInvincible ? ", invulnerable" : "") + "): " + states);
                }
            }

            return held;
        }

        // Hornet aparece en la sala del Caballero Hueco solo para sujetarlo (final con el Corazon del Vacio).
        private static bool HornetActive(float now)
        {
            if (now < hkNextHornetScan)
            {
                return hkHornetCached;
            }

            hkNextHornetScan = now + 0.25f;
            bool found = false;
            string name = null;
            GameObject[] roots = hkTracked.gameObject.scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length && !found; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(false);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name.IndexOf("Hornet", StringComparison.OrdinalIgnoreCase) >= 0 && all[i].gameObject.activeInHierarchy)
                    {
                        found = true;
                        name = all[i].name;
                        break;
                    }
                }
            }

            if (found != hkHornetCached)
            {
                LogInfo(found ? "Hornet en la sala del Caballero Hueco ('" + name + "')." : "Hornet ya no esta activa en la sala.");
            }

            hkHornetCached = found;
            return found;
        }

        private static void SetHollowKnightBarHidden(bool hidden)
        {
            if (hkBarHidden != hidden)
            {
                hkBarHidden = hidden;
                LogInfo(hidden
                    ? "Caballero Hueco sujeto por Hornet: barra oculta (vida " + (hkTracked != null ? hkTracked.hp : 0) + ")."
                    : "Caballero Hueco libre: barra visible de nuevo.");
            }
        }

        private static bool SkipKillCamOnRoomChange(BossGroup group)
        {
            return group != null && group.BossId == "GG_Hollow_Knight";
        }
    }
}
