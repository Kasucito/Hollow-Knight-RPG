using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HutongGames.PlayMaker;
using UnityEngine;

namespace HollowKnightRPG
{
    // Puntos de estadistica extra (version 0.0.25):
    //  - Jefes principales: 2 puntos la primera vez. Jefes menores (Madre Gruz, Mawlek, Cargador de Musgo...): 1.
    //  - Enemigos de elite: enemigos unicos del mundo que no reaparecen (Rey Vengamosca, Baldur Anciano,
    //    Guerrero de Almas...). Llevan una calavera junto al rombo de nivel y dan 1 punto la primera vez.
    //  - Emboscadas: salas que cierran sus salidas hasta vencer a todos los enemigos. 1 punto por cada una.
    // Nada de esto cuenta en el Coliseo, en Godhome ni en los sueños.
    public sealed partial class RpgMod
    {
        private const int MainBossPoints = 1;   // 0.0.45: todos los jefes dan 1 punto
        private const int MinorBossPoints = 1;
        private const int RewardRulesVersion = 10;

        // Jefes menores: se reconocen por su identificador de Godhome (GG_...).
        private static readonly string[] MinorBossKeys =
        {
            "Gruz_Mother", "Vengefly", "Moss_Charger", "Mawlek", "Crystal_Guardian", "Oblobble"
        };

        // Enemigos de elite por el nombre de su objeto en el juego (prefijo).
        private static readonly string[] EliteNames =
        {
            "Giant Buzzer",            // Rey Vengamosca (Sendero Verde)
            "Giant Fly",               // Madre Gruz (si el juego no la marca como jefe)
            "Mega Moss Charger",       // Cargador de Musgo Masivo
            "Mawlek Body",             // Mawlek Melancolico
            "Blocker",                 // Baldur Anciano (Sendero Verde, Montículo, Riscos)
            "Mage Knight",             // Guerrero de Almas (Santuario de Almas y Ciudad)
            "Mega Zombie Beam Miner",  // Guardian de Cristal
            "Zombie Beam Miner Rematch", // Guardian Furioso
            "Pale Lurker",             // Acechador Palido
            "Flamebearer"              // Grimmkin (Compañía de Grimm)
        };

        // 0.0.70: "elites de emboscada": se ven como elite (barra grande, calavera, camara lenta) solo mientras su
        // emboscada no se ha ganado, pero no dan punto propio: la sala da el punto de la emboscada.
        // Fuera de la emboscada (el ogro que vuelve a aparecer despues) son enemigos normales.
        private static readonly string[] AmbushEliteNames =
        {
            "Mushroom Brawler"         // Ogro Shrumal (emboscada de los Paramos Fungicos, Fungus2_05)
        };
        private static string ambushEliteRoom;

        private static readonly HashSet<string> DefeatedEliteIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> CompletedAmbushIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private ConfigEntry<string> defeatedElitesConfig;
        private ConfigEntry<string> completedAmbushesConfig;
        private ConfigEntry<int> rewardRulesConfig;
        private static string bossSceneSeen;
        // Enemigos normales (no jefes ni elites) derrotados en la sala actual. Si no cayo ninguno, la "emboscada"
        // era la pelea de un jefe que usa el mismo sistema de puertas (Defensor del Estiercol) y no da punto.
        // 0.0.69: el minimo baja de 3 a 1: la emboscada del Caballero de Musgo del Sendero Verde (Fungus1_32)
        // es un solo enemigo.
        private const int MinAmbushKills = 1;
        // Emboscadas de un solo enemigo que la 0.0.62-0.0.68 no premiaron: se revisan una vez en la partida.
        private static readonly string[][] SingleEnemyAmbushes =
        {
            new[] { "Fungus1_32", "Battle Scene v2:Battle Control" }
        };
        private static bool pendingAmbushRecheck;
        private static string roomKillScene;
        private static int roomKills;
        private static string eliteSceneSeen;

        // Se llama al cargar el archivo de una partida. En una partida NUEVA las reglas ya estan al dia
        // (fresh = true): no hay correcciones de versiones anteriores que aplicar.
        private void BindRewards(ConfigFile file, bool fresh)
        {
            defeatedElitesConfig = file.Bind("Progression", "DefeatedElites", string.Empty);
            completedAmbushesConfig = file.Bind("Progression", "CompletedAmbushes", string.Empty);
            rewardRulesConfig = file.Bind("Progression", "RewardRulesVersion", 0);
            if (fresh)
            {
                rewardRulesConfig.Value = RewardRulesVersion;
            }

            int startRulesVersion = rewardRulesConfig.Value;
            LoadIdSet(defeatedElitesConfig.Value, DefeatedEliteIds);
            LoadIdSet(completedAmbushesConfig.Value, CompletedAmbushIds);

            // Partidas anteriores: los jefes principales ya derrotados dieron 1 punto; se completa el segundo.
            if (rewardRulesConfig.Value < 1 && SaveData != null)
            {
                int extra = 0;
                foreach (string bossId in DefeatedBossIds)
                {
                    if (!IsMinorBossId(bossId))
                    {
                        extra += MainBossPoints - 1;
                    }
                }

                SaveData.StatPoints += extra;
                rewardRulesConfig.Value = 1;
                MarkProgressDirty();
                Logger.LogInfo("Reglas de recompensa nuevas: +" + extra + " puntos por jefes principales ya derrotados.");
            }

            // 0.0.27: la 0.0.25/0.0.26 podia dar un punto falso por las puertas de una emboscada al volver a la sala
            // despues de morir dentro. Se quitan esos registros ("/Puertas") y el punto que dieron.
            if (rewardRulesConfig.Value < 2 && SaveData != null)
            {
                List<string> wrong = new List<string>();
                foreach (string id in CompletedAmbushIds)
                {
                    if (id.EndsWith("/Puertas", StringComparison.OrdinalIgnoreCase))
                    {
                        wrong.Add(id);
                    }
                }

                for (int i = 0; i < wrong.Count; i++)
                {
                    CompletedAmbushIds.Remove(wrong[i]);
                }

                int removed = Math.Min(wrong.Count, SaveData.StatPoints);
                SaveData.StatPoints -= removed;
                rewardRulesConfig.Value = 2;
                MarkProgressDirty();
                if (wrong.Count > 0)
                {
                    Logger.LogInfo("Corregidas " + wrong.Count + " emboscadas contadas por error; -" + removed + " punto(s).");
                }
            }

            // 0.0.35: una emboscada cuyo rival era un enemigo de elite (p. ej. el Guerrero del Alma) daba 2 puntos
            // (elite + emboscada). Ahora solo cuenta el de elite; se corrige el punto de mas ya dado.
            if (rewardRulesConfig.Value < 3 && SaveData != null)
            {
                List<string> wrong = new List<string>();
                foreach (string ambushId in CompletedAmbushIds)
                {
                    string ambushScene = SceneOfId(ambushId);
                    foreach (string eliteId in DefeatedEliteIds)
                    {
                        if (string.Equals(SceneOfId(eliteId), ambushScene, StringComparison.OrdinalIgnoreCase))
                        {
                            wrong.Add(ambushId);
                            break;
                        }
                    }
                }

                for (int i = 0; i < wrong.Count; i++)
                {
                    CompletedAmbushIds.Remove(wrong[i]);
                }

                int removed = Math.Min(wrong.Count, SaveData.StatPoints);
                SaveData.StatPoints -= removed;
                rewardRulesConfig.Value = 3;
                MarkProgressDirty();
                if (wrong.Count > 0)
                {
                    Logger.LogInfo("Emboscadas de enemigos de elite contadas dos veces: " + wrong.Count + "; -" + removed + " punto(s).");
                }
            }

            // 0.0.45: los jefes principales vuelven a dar 1 punto (antes 2). Se quita el punto de mas ya dado.
            if (rewardRulesConfig.Value < 4 && SaveData != null && startRulesVersion < 1)
            {
                rewardRulesConfig.Value = 4;   // nunca recibio el segundo punto: nada que quitar
            }

            if (rewardRulesConfig.Value < 4 && SaveData != null)
            {
                int extra = 0;
                foreach (string bossId in DefeatedBossIds)
                {
                    if (!IsMinorBossId(bossId))
                    {
                        extra++;
                    }
                }

                int removed = Math.Min(extra, SaveData.StatPoints);
                SaveData.StatPoints -= removed;
                rewardRulesConfig.Value = 4;
                MarkProgressDirty();
                if (extra > 0)
                {
                    Logger.LogInfo("Jefes principales a 1 punto: -" + removed + " punto(s) sin gastar.");
                }
            }

            // 0.0.46: puntos de ascenso de los jefes principales ya vencidos (menos las ascensiones ya hechas).
            if (rewardRulesConfig.Value < 5 && SaveData != null)
            {
                int main = 0;
                foreach (string bossId in DefeatedBossIds)
                {
                    if (!IsMinorBossId(bossId))
                    {
                        main++;
                    }
                }

                SaveData.AscensionPoints = Math.Max(SaveData.AscensionPoints, main - SaveData.AscensionRank);
                rewardRulesConfig.Value = 5;
                MarkProgressDirty();
                Logger.LogInfo("Puntos de ascenso de jefes ya vencidos: " + SaveData.AscensionPoints + ".");
            }

            // 0.0.57: ascender ya no gasta puntos de ascenso (solo Geo) y los talentos pasan a ser el arbol de
            // habilidades. Se devuelven los puntos gastados en ascender y los talentos que tenias se compran
            // a nivel 1 con ellos (si alcanzan).
            if (rewardRulesConfig.Value < 6 && SaveData != null)
            {
                SaveData.AscensionPoints += SaveData.AscensionRank;
                for (int i = 0; i < LegacyTalents.Count; i++)
                {
                    Skill skill = FindSkill(LegacyTalents[i]);
                    int[] oldCosts;
                    int cost = skill != null && OldSkillCosts.TryGetValue(skill.Id, out oldCosts) ? oldCosts[0] : 1;
                    if (skill != null && SaveData.SkillLevel(skill.Id) == 0 && SaveData.AscensionPoints >= cost)
                    {
                        SaveData.AscensionPoints -= cost;
                        SaveData.Skills[skill.Id] = 1;
                    }
                }

                rewardRulesConfig.Value = 6;
                MarkProgressDirty();
                Logger.LogInfo("Arbol de ascension: " + SaveData.Skills.Count + " talento(s) convertidos, " +
                    SaveData.AscensionPoints + " punto(s) de ascenso libres.");
            }

            // 0.0.61: la pelea contra el Defensor del Estiercol contaba tambien como emboscada (el jefe esta en
            // una escena aparte, "Waterways_05_boss", y no se reconocia la sala). Se quita ese punto de mas.
            if (rewardRulesConfig.Value < 7 && SaveData != null)
            {
                List<string> wrong = new List<string>();
                foreach (string ambushId in CompletedAmbushIds)
                {
                    if (string.Equals(SceneOfId(ambushId), "Waterways_05", StringComparison.OrdinalIgnoreCase))
                    {
                        wrong.Add(ambushId);
                    }
                }

                for (int i = 0; i < wrong.Count; i++)
                {
                    CompletedAmbushIds.Remove(wrong[i]);
                }

                int removed = Math.Min(wrong.Count, SaveData.StatPoints);
                SaveData.StatPoints -= removed;
                rewardRulesConfig.Value = 7;
                MarkProgressDirty();
                if (wrong.Count > 0)
                {
                    Logger.LogInfo("Emboscada falsa en la sala del Defensor del Estiercol: -" + removed + " punto(s).");
                }
            }

            // 0.0.66: el arbol pasa a 5 niveles por habilidad. Se devuelven todos los puntos de ascenso gastados
            // con los costes de la 0.0.57 y las habilidades vuelven a 0 para repartirlos de nuevo.
            if (rewardRulesConfig.Value < 8 && SaveData != null)
            {
                int refund = 0;
                foreach (KeyValuePair<string, int> pair in SaveData.Skills)
                {
                    int[] old;
                    if (OldSkillCosts.TryGetValue(pair.Key, out old))
                    {
                        for (int i = 0; i < pair.Value && i < old.Length; i++)
                        {
                            refund += old[i];
                        }
                    }
                }

                SaveData.Skills.Clear();
                SaveData.AscensionPoints += refund;
                rewardRulesConfig.Value = 8;
                MarkProgressDirty();
                Logger.LogInfo("Arbol de ascension nuevo (5 niveles): devueltos " + refund + " punto(s) de ascenso; total " +
                    SaveData.AscensionPoints + ".");
            }

            // 0.0.69: revisar en la partida (cuando el juego ya cargo sus datos) las emboscadas de 1 enemigo.
            pendingAmbushRecheck = false;
            if (rewardRulesConfig.Value < 9 && SaveData != null)
            {
                pendingAmbushRecheck = true;
                rewardRulesConfig.Value = 9;
                MarkProgressDirty();
            }

            // 0.0.70: los Ogros Shrumal dejan de ser elites con punto propio. Su emboscada (Fungus2_05) da 1 punto
            // como emboscada; se quitan los puntos de elite que dieron los ogros y queda solo ese.
            if (rewardRulesConfig.Value < 10 && SaveData != null)
            {
                List<string> ogres = new List<string>();
                foreach (string eliteId in DefeatedEliteIds)
                {
                    if (eliteId.IndexOf("/Mushroom Brawler", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        ogres.Add(eliteId);
                    }
                }

                for (int i = 0; i < ogres.Count; i++)
                {
                    DefeatedEliteIds.Remove(ogres[i]);
                }

                int extra = 0;
                if (ogres.Count > 0)
                {
                    bool ambushPaid = AmbushWonInRoom("Fungus2_05");
                    CompletedAmbushIds.Add("Fungus2_05/Battle Scene v2:Battle Control");
                    extra = ogres.Count - (ambushPaid ? 0 : 1);
                }

                int removed = Math.Min(Math.Max(0, extra), SaveData.StatPoints);
                SaveData.StatPoints -= removed;
                rewardRulesConfig.Value = 10;
                MarkProgressDirty();
                if (ogres.Count > 0)
                {
                    Logger.LogInfo("Ogros Shrumal: " + ogres.Count + " punto(s) de elite pasan a 1 de emboscada; -" + removed + " punto(s).");
                }
            }

            if (progressDirty)
            {
                SaveProgress();
            }
        }

        // Llamado desde la comprobacion periodica en juego: da el punto de las emboscadas de un enemigo que el juego
        // marca como completadas y el mod no premio.
        private static void RecheckSingleEnemyAmbushes()
        {
            if (!pendingAmbushRecheck || SaveData == null)
            {
                return;
            }

            SceneData sceneData = SceneData.instance;
            if (sceneData == null || sceneData.persistentBoolItems == null)
            {
                return;
            }

            pendingAmbushRecheck = false;
            for (int i = 0; i < SingleEnemyAmbushes.Length; i++)
            {
                string scene = SingleEnemyAmbushes[i][0];
                string id = scene + "/" + SingleEnemyAmbushes[i][1];
                if (CompletedAmbushIds.Contains(id))
                {
                    continue;
                }

                foreach (PersistentBoolData item in sceneData.persistentBoolItems)
                {
                    if (item != null && item.activated && item.sceneName == scene && item.id != null &&
                        item.id.StartsWith("Battle Scene", StringComparison.OrdinalIgnoreCase))
                    {
                        CompletedAmbushIds.Add(id);
                        GrantBonusPoints(1);
                        LogInfo("Emboscada de un enemigo ya ganada antes (" + id + "): +1 punto.");
                        break;
                    }
                }
            }
        }

        private static readonly Dictionary<string, int[]> OldSkillCosts = new Dictionary<string, int[]>
        {
            { "furia", new[] { 1, 2 } }, { "cazador", new[] { 1, 2 } }, { "certero", new[] { 1, 2 } },
            { "sed", new[] { 1, 1 } }, { "hechicero", new[] { 1, 2 } }, { "serena", new[] { 1, 1 } },
            { "vigor", new[] { 1, 2 } }, { "codicia", new[] { 1, 1, 1 } }, { "sabiduria", new[] { 3 } }
        };

        private static void CountRoomKill(HealthManager enemy)
        {
            string room = RoomOfScene(enemy != null ? enemy.gameObject.scene.name : null);
            if (room != roomKillScene)
            {
                roomKillScene = room;
                roomKills = 0;
            }

            roomKills++;
        }

        private static int KillsInRoom(string scene)
        {
            return roomKillScene == RoomOfScene(scene) ? roomKills : 0;
        }

        // "Waterways_05_boss" / "Waterways_05_boss_defeated" -> "Waterways_05".
        private static string RoomOfScene(string scene)
        {
            if (string.IsNullOrEmpty(scene))
            {
                return scene;
            }

            int boss = scene.IndexOf("_boss", StringComparison.OrdinalIgnoreCase);
            return boss > 0 ? scene.Substring(0, boss) : scene;
        }

        private static string SceneOfId(string id)
        {
            int slash = string.IsNullOrEmpty(id) ? -1 : id.IndexOf('/');
            return slash > 0 ? id.Substring(0, slash) : id;
        }

        private void SaveRewards()
        {
            if (defeatedElitesConfig == null)
            {
                return;
            }

            defeatedElitesConfig.Value = JoinIds(DefeatedEliteIds);
            completedAmbushesConfig.Value = JoinIds(CompletedAmbushIds);
        }

        private static void LoadIdSet(string value, HashSet<string> set)
        {
            set.Clear();
            string[] ids = (value ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < ids.Length; i++)
            {
                set.Add(ids[i]);
            }
        }

        private static string JoinIds(HashSet<string> set)
        {
            List<string> ids = new List<string>(set);
            ids.Sort(StringComparer.OrdinalIgnoreCase);
            return string.Join(";", ids.ToArray());
        }

        internal static bool IsMinorBossId(string bossId)
        {
            if (string.IsNullOrEmpty(bossId))
            {
                return false;
            }

            for (int i = 0; i < MinorBossKeys.Length; i++)
            {
                if (bossId.IndexOf(MinorBossKeys[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        // Coliseo, Godhome y sueños no cuentan para elites ni emboscadas.
        private static bool IsSpecialEventScene(string sceneName, GlobalEnums.MapZone zone)
        {
            string scene = sceneName ?? string.Empty;
            if (ZoneLevels.IsWorldGgScene(scene))
            {
                return IsGodhomeEncounter();
            }

            return IsGodhomeEncounter() ||
                zone == GlobalEnums.MapZone.COLOSSEUM || zone == GlobalEnums.MapZone.DREAM_WORLD ||
                scene.IndexOf("Colosseum", StringComparison.OrdinalIgnoreCase) >= 0 ||
                scene.IndexOf("Dream", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (scene.StartsWith("GG_", StringComparison.OrdinalIgnoreCase) && !ZoneLevels.IsWorldGgScene(scene));
        }

        // Se llama al registrar un enemigo: decide si lleva calavera.
        internal static void ClassifyElite(HealthManager enemy, EnemyInfo info)
        {
            if (enemy == null || info == null)
            {
                return;
            }

            if (info.IsBoss)
            {
                // 0.0.61: muchos jefes viven en una escena aparte cargada encima de la sala ("Waterways_05_boss").
                // Se guarda el nombre de la sala, que es el que usan las emboscadas.
                bossSceneSeen = RoomOfScene(enemy.gameObject.scene.name);
                // 0.1.40: en el Hogar de los Dioses todos son jefes: sin calavera de elite.
                info.IsElite = IsMinorBossId(GetBossId(enemy)) && !IsGodhomeEncounter();
                return;
            }

            string name = enemy.gameObject.name ?? string.Empty;
            if (name.IndexOf(" Col", StringComparison.OrdinalIgnoreCase) >= 0 ||
                IsSpecialEventScene(enemy.gameObject.scene.name, GetEnemyZone(enemy)))
            {
                return;
            }

            for (int i = 0; i < EliteNames.Length; i++)
            {
                if (name.StartsWith(EliteNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    info.IsElite = true;
                    info.EliteId = enemy.gameObject.scene.name + "/" + name;
                    return;
                }
            }

            for (int i = 0; i < AmbushEliteNames.Length; i++)
            {
                // 0.1.33: solo en la sala de su emboscada (Fungus2_05). En otras salas de los Paramos (Fungus2_29...)
                // los ogros son enemigos normales.
                if (name.StartsWith(AmbushEliteNames[i], StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(RoomOfScene(enemy.gameObject.scene.name), "Fungus2_05", StringComparison.OrdinalIgnoreCase) &&
                    !AmbushWonInRoom(enemy.gameObject.scene.name))
                {
                    info.IsElite = true;
                    info.AmbushElite = true;   // sin EliteId: no da punto propio
                    return;
                }
            }
        }

        private static bool AmbushWonInRoom(string scene)
        {
            string prefix = RoomOfScene(scene) + "/";
            foreach (string id in CompletedAmbushIds)
            {
                if (id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        // Se llama al derrotar a un elite de emboscada: su camara lenta ya salio, no hace falta otra al final.
        internal static void NoteAmbushEliteKilled(HealthManager enemy)
        {
            ambushEliteRoom = RoomOfScene(enemy != null ? enemy.gameObject.scene.name : null);
        }

        internal static void AwardElitePoint(EnemyInfo info)
        {
            if (info == null || !info.IsElite || info.IsBoss || string.IsNullOrEmpty(info.EliteId))
            {
                return;
            }

            // La sala de este elite ya no da punto de emboscada (el rival de la emboscada es el propio elite).
            eliteSceneSeen = RoomOfScene(SceneOfId(info.EliteId));
            if (SaveData == null || !DefeatedEliteIds.Add(info.EliteId))
            {
                return;
            }

            GrantBonusPoints(1);
            LogInfo("Enemigo de elite derrotado por primera vez: " + info.EliteId + " (+1 punto).");
        }

        internal static void GrantBonusPoints(int points)
        {
            if (instance == null || SaveData == null || points <= 0)
            {
                return;
            }

            SaveData.StatPoints += points;
            instance.MarkProgressDirty();
            RpgMenu.ShowBonusPoints(points, false);
        }

        // ---- Emboscadas ----
        // Las salas de emboscada tienen un objeto "Battle Scene" con una maquina de estados ("Battle Control")
        // y puertas "Battle Gate". Se vigila el estado activo: si la pelea empieza (oleadas / puertas cerradas)
        // y despues termina (fin / puertas abiertas) sin salir de la sala, cuenta como emboscada ganada.

        private sealed class AmbushWatch
        {
            internal PlayMakerFSM Fsm;
            internal string Id;
            internal string LastState;
            internal bool IsGate;
            internal bool Started;
            internal bool Finished;
            internal float StartTime;
            internal bool KillCamPlayed;
        }

        private static readonly List<AmbushWatch> AmbushWatches = new List<AmbushWatch>();
        private static string ambushScene;
        private static float nextAmbushScan;
        private static int ambushScansLeft;
        private static int ambushLogLines;

        private static readonly string[] StartWords = { "wave", "start", "started", "begin", "spawn", "fight", "close", "closed", "closing", "enemies", "go", "battle" };
        private static readonly string[] EndWords = { "end", "ended", "complete", "completed", "finish", "finished", "open", "opened", "opening", "done", "cleared", "clear", "win", "victory" };
        private static readonly string[] IdleWords = { "init", "idle", "wait", "detect", "check", "dormant", "pause", "inactive", "deactivate" };

        private static void UpdateAmbushes()
        {
            GameManager gameManager = GameManager.instance;
            string scene = gameManager != null ? gameManager.sceneName : null;
            if (string.IsNullOrEmpty(scene))
            {
                return;
            }

            float now = Time.unscaledTime;
            if (scene != ambushScene)
            {
                ambushScene = scene;
                roomKillScene = RoomOfScene(scene);
                roomKills = 0;
                ambushEliteRoom = null;
                AmbushWatches.Clear();
                ambushScansLeft = 3;
                ambushLogLines = 0;
                nextAmbushScan = now + 0.5f;
                bossSceneSeen = bossSceneSeen == scene ? scene : null;
            }

            // 0.0.88: el Coliseo, Godhome y los sueños no tienen emboscadas: la "Battle Control" del Coliseo
            // sacaba una camara lenta al terminar cada oleada.
            if (ambushScansLeft > 0 && IsSpecialEventScene(scene, GlobalEnums.MapZone.NONE))
            {
                ambushScansLeft = 0;
                AmbushWatches.Clear();
            }

            if (ambushScansLeft > 0 && now >= nextAmbushScan)
            {
                ambushScansLeft--;
                nextAmbushScan = now + 1.5f;
                ScanAmbushes(scene);
            }

            if (AmbushWatches.Count == 0)
            {
                return;
            }

            for (int i = AmbushWatches.Count - 1; i >= 0; i--)
            {
                AmbushWatch watch = AmbushWatches[i];
                if (watch.Fsm == null)
                {
                    // La sala se recargo (por ejemplo al morir dentro): la pelea a medias no cuenta.
                    AmbushWatches.RemoveAt(i);
                    continue;
                }

                string state = watch.Fsm.ActiveStateName ?? string.Empty;
                TryEarlyAmbushKillCam(watch, state, scene);
                if (state == watch.LastState)
                {
                    continue;
                }

                if (ambushLogLines++ < 40)
                {
                    LogInfo("Emboscada " + watch.Id + ": " + (watch.LastState ?? "-") + " -> " + state);
                }

                watch.LastState = state;
                // Solo cuenta la maquina de la pelea ("Battle Control"): tiene que verse empezar (Wave...)
                // y terminar (End...) la MISMA instancia, sin salir ni recargar la sala entre medias.
                // Las puertas solo se registran en el log; no dan puntos por si solas.
                if (watch.IsGate)
                {
                    continue;
                }

                if (!watch.Started && HasWord(state, StartWords) && !HasWord(state, EndWords) && !HasWord(state, IdleWords))
                {
                    watch.Started = true;
                    watch.StartTime = now;
                }
                else if (watch.Started && !watch.Finished && HasWord(state, EndWords) && now - watch.StartTime > 2f)
                {
                    watch.Finished = true;
                    if (IsHeroAlive())
                    {
                        // Camara lenta sobre el ultimo enemigo de la emboscada (si murio hace poco).
                        if (!watch.KillCamPlayed && IsRealAmbush(scene) && ambushEliteRoom != RoomOfScene(scene))
                        {
                            bool recent = Time.unscaledTime - LastKillTime < 2.5f;
                            Vector3 position = recent ? LastKillPosition :
                                HeroController.instance != null ? HeroController.instance.transform.position : Vector3.zero;
                            RpgMenu.PlayKillCam(null, null, position, KillCamKind.Ambush);
                        }

                        CompleteAmbush(watch.Id, scene);
                    }
                }
            }
        }

        private static bool IsHeroAlive()
        {
            PlayerData playerData = PlayerData.instance;
            return playerData == null || playerData.health > 0;
        }

        // Camara lenta en el momento del ultimo golpe, sin esperar a que se abran las puertas (que tarda unos
        // segundos): si acabas de matar a un enemigo con la pelea en marcha, no queda ningun otro enemigo vivo en
        // la sala y la pelea no paso a una pausa entre oleadas, era el ultimo.
        private static readonly string[] WaveWords = { "wave", "pause", "spawn", "start", "started", "next", "wait" };

        private static void TryEarlyAmbushKillCam(AmbushWatch watch, string state, string scene)
        {
            float now = Time.unscaledTime;
            float sinceKill = now - LastKillTime;
            if (watch.IsGate || !watch.Started || watch.Finished || watch.KillCamPlayed || sinceKill < 0.05f || sinceKill > 0.6f)
            {
                return;
            }

            // "End Wait" cuenta como final aunque lleve "wait".
            bool ending = HasWord(state, EndWords) || state.IndexOf("killed", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!ending && HasWord(state, WaveWords))
            {
                return;
            }

            foreach (KeyValuePair<HealthManager, EnemyInfo> pair in Enemies)
            {
                HealthManager enemy = pair.Key;
                if (enemy != null && pair.Value != null && !pair.Value.Killed && !enemy.isDead && enemy.hp > 0 &&
                    enemy.gameObject.activeInHierarchy && enemy.gameObject.scene.name == scene)
                {
                    return;
                }
            }

            if (!IsHeroAlive() || !IsRealAmbush(scene) || ambushEliteRoom == RoomOfScene(scene))
            {
                return;
            }

            watch.KillCamPlayed = true;
            RpgMenu.PlayKillCam(null, null, LastKillPosition, KillCamKind.Ambush);
        }

        private static void ScanAmbushes(string scene)
        {
            PlayMakerFSM[] fsms = UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None);
            for (int i = 0; i < fsms.Length; i++)
            {
                PlayMakerFSM fsm = fsms[i];
                if (fsm == null || fsm.gameObject.scene.name != scene || fsm.GetComponent<HealthManager>() != null)
                {
                    continue;
                }

                string objectName = fsm.gameObject.name ?? string.Empty;
                string fsmName = fsm.FsmName ?? string.Empty;
                bool gate = objectName.IndexOf("Battle Gate", StringComparison.OrdinalIgnoreCase) >= 0;
                bool battle = !gate &&
                    (objectName.IndexOf("Battle Scene", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     fsmName.IndexOf("Battle Control", StringComparison.OrdinalIgnoreCase) >= 0);
                if (!gate && !battle)
                {
                    continue;
                }

                bool known = false;
                for (int w = 0; w < AmbushWatches.Count; w++)
                {
                    if (AmbushWatches[w].Fsm == fsm)
                    {
                        known = true;
                        break;
                    }
                }

                if (known)
                {
                    continue;
                }

                AmbushWatch watch = new AmbushWatch
                {
                    Fsm = fsm,
                    Id = scene + "/" + objectName + (gate ? string.Empty : ":" + fsmName),
                    IsGate = gate,
                    LastState = fsm.ActiveStateName
                };
                AmbushWatches.Add(watch);
                if (ambushLogLines++ < 40)
                {
                    LogInfo("Emboscada vigilada: " + watch.Id + " (estado " + watch.LastState + ")" +
                        (CompletedAmbushIds.Contains(watch.Id) ? " ya completada" : string.Empty));
                }
            }
        }

        // 0.0.63: la camara lenta de final de emboscada solo sale en emboscadas de verdad. En la sala de un jefe
        // o de un elite ya salio la suya al derrotarlo (antes salia otra al abrirse las puertas).
        private static bool IsRealAmbush(string scene)
        {
            string room = RoomOfScene(scene);
            return bossSceneSeen != room && eliteSceneSeen != room && KillsInRoom(scene) >= MinAmbushKills;
        }

        private static void CompleteAmbush(string id, string scene)
        {
            if (SaveData == null || string.IsNullOrEmpty(id) ||
                IsSpecialEventScene(scene, GetSceneMapZone()))
            {
                return;
            }

            // En las salas de jefe la recompensa es la del jefe, y en las de un elite la del elite.
            if (bossSceneSeen == RoomOfScene(scene))
            {
                LogInfo("Emboscada " + id + " terminada en una sala de jefe; no da punto extra.");
                return;
            }

            if (eliteSceneSeen == RoomOfScene(scene))
            {
                LogInfo("Emboscada " + id + " con un enemigo de elite; solo cuenta el punto del elite.");
                return;
            }

            int kills = KillsInRoom(scene);
            if (kills < MinAmbushKills)
            {
                LogInfo("Emboscada " + id + " terminada con solo " + kills + " enemigo(s) normal(es) derrotados; " +
                    "no parece una emboscada de verdad (jefe o evento) y no da punto.");
                return;
            }

            if (!CompletedAmbushIds.Add(id))
            {
                return;
            }

            GrantBonusPoints(1);
            LogInfo("Emboscada ganada por primera vez: " + id + " (+1 punto).");
        }

        private static bool HasWord(string text, string[] words)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            string[] tokens = text.ToLowerInvariant().Split(
                new[] { ' ', '_', '-', '.', '(', ')', '/', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' },
                StringSplitOptions.RemoveEmptyEntries);
            for (int t = 0; t < tokens.Length; t++)
            {
                for (int w = 0; w < words.Length; w++)
                {
                    if (tokens[t] == words[w])
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
