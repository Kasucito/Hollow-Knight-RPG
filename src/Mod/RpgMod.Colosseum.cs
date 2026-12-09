using System;
using UnityEngine;

namespace HollowKnightRPG
{
    // 0.0.85: Coliseo de los Necios.
    //  - Cada prueba tiene su nivel: Guerrero 30, Conquistador 40, Necio 50 (antes todo el Coliseo era 45).
    //  - Ganar cada prueba por primera vez da 1 punto de estadistica (la del Necio tambien 1 de ascenso, por el
    //    Domador de Dioses). Los jefes de dentro (Zote, Oblobbles, Domador) ya no dan puntos por separado.
    //  - Camara lenta asegurada al derrotar al ultimo enemigo de la prueba:
    //      Guerrero: Zote el Poderoso · Conquistador: los dos Oblobbles · Necio: el Domador de Dioses y su bestia.
    //    Si la prueba termina con otro enemigo, sale al marcarse la prueba como ganada.
    public sealed partial class RpgMod
    {
        private static readonly string[][] ColosseumTrials =
        {
            // escena, dato del juego, id de la recompensa, jefe que ya daba punto antes, nombre
            new[] { "Room_Colosseum_Bronze", "colosseumBronzeCompleted", "Coliseo:Guerrero", "", "Prueba del Guerrero" },
            new[] { "Room_Colosseum_Silver", "colosseumSilverCompleted", "Coliseo:Conquistador", "GG_Oblobbles", "Prueba del Conquistador" },
            new[] { "Room_Colosseum_Gold", "colosseumGoldCompleted", "Coliseo:Necio", "GG_God_Tamer", "Prueba del Necio" }
        };

        // Enemigos con los que termina cada prueba (prefijo del nombre del objeto).
        private static readonly string[] ColosseumFinalNames = { "Zote", "Mega Fat Bee", "Lancer", "Lobster", "Oblobble" };

        private static readonly bool[] trialWasCompleted = new bool[3];
        private static string trialScene;

        internal static bool IsColosseumTrialScene(string sceneName)
        {
            return TrialIndex(sceneName) >= 0;
        }

        private static int TrialIndex(string sceneName)
        {
            string scene = sceneName ?? string.Empty;
            for (int i = 0; i < ColosseumTrials.Length; i++)
            {
                if (scene.StartsWith(ColosseumTrials[i][0], StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private static string CurrentSceneName()
        {
            GameManager gameManager = GameManager.instance;
            return gameManager != null ? gameManager.sceneName : null;
        }

        // 0.0.88: enemigos grandes del Coliseo (los Necios acorazados, alados, etc.) tambien llevan camara lenta.
        // Se reconocen por su vida original: 100 o mas.
        private const int ColosseumBigEnemyHealth = 100;
        private static readonly System.Collections.Generic.HashSet<string> LoggedColosseumKills =
            new System.Collections.Generic.HashSet<string>();

        // Ultimo enemigo de la prueba o enemigo grande: camara lenta de jefe aunque no lo sea (Zote).
        internal static bool IsColosseumFinalEnemy(HealthManager enemy)
        {
            if (enemy == null || !IsColosseumTrialScene(CurrentSceneName()))
            {
                return false;
            }

            string name = enemy.gameObject.name;
            EnemyInfo info = GetEnemyInfo(enemy);
            int baseHealth = info != null ? info.BaseMaxHealth : enemy.hp;
            string species = System.Text.RegularExpressions.Regex.Replace(name, "\\s*\\(\\d+\\)$", string.Empty);
            if (LoggedColosseumKills.Count < 30 && LoggedColosseumKills.Add(species))
            {
                LogInfo("Coliseo: derrotado " + species + " (vida original " + baseHealth + ").");
            }

            return IsColosseumBigEnemy(enemy, baseHealth);
        }

        // 0.0.92: enemigo grande o final de una prueba (sin registrar nada). Lleva camara lenta y barra grande.
        internal static bool IsColosseumBigEnemy(HealthManager enemy, int baseHealth)
        {
            if (enemy == null || !IsColosseumTrialScene(CurrentSceneName()))
            {
                return false;
            }

            if (baseHealth >= ColosseumBigEnemyHealth)
            {
                return true;
            }

            string name = enemy.gameObject.name;
            for (int i = 0; i < ColosseumFinalNames.Length; i++)
            {
                if (name.StartsWith(ColosseumFinalNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TrialFlag(int index)
        {
            PlayerData data = PlayerData.instance;
            return data != null && data.GetBool(ColosseumTrials[index][1]);
        }

        // Cada frame: recompensa al ganar una prueba y camara lenta de respaldo.
        private static void UpdateColosseum()
        {
            if (SaveData == null || PlayerData.instance == null || IsGodhomeEncounter())
            {
                return;
            }

            string scene = CurrentSceneName();
            int current = TrialIndex(scene);
            if (scene != trialScene)
            {
                trialScene = scene;
                for (int i = 0; i < trialWasCompleted.Length; i++)
                {
                    trialWasCompleted[i] = TrialFlag(i);
                }
            }

            for (int i = 0; i < ColosseumTrials.Length; i++)
            {
                bool completed = TrialFlag(i);
                bool justWon = completed && !trialWasCompleted[i];
                trialWasCompleted[i] = completed;
                if (completed)
                {
                    GrantTrialReward(i);
                }

                // Respaldo solo si en la prueba no salio ninguna camara lenta hace poco (el Domador se rinde y la
                // victoria se marca varios segundos despues de la muerte de su bestia).
                if (justWon && i == current && Time.unscaledTime - LastKillTime < 4f && !RpgMenu.KillCamRecentlyPlayed(15f))
                {
                    RpgMenu.PlayKillCam(null, null, LastKillPosition, KillCamKind.Boss);
                }
            }
        }

        private static void GrantTrialReward(int index)
        {
            string id = ColosseumTrials[index][2];
            if (!DefeatedBossIds.Add(id))
            {
                return;
            }

            // Partidas anteriores: si su jefe ya dio punto, la prueba no da otro.
            string oldBoss = ColosseumTrials[index][3];
            if (oldBoss.Length > 0 && DefeatedBossIds.Contains(oldBoss))
            {
                instance.MarkProgressDirty();
                LogInfo(ColosseumTrials[index][4] + " ya premiada por su jefe (" + oldBoss + ").");
                return;
            }

            bool ascension = index == 2;
            SaveData.StatPoints += 1;
            if (ascension)
            {
                SaveData.AscensionPoints++;
            }

            instance.MarkProgressDirty();
            instance.SaveProgress();
            RpgMenu.ShowBonusPoints(1, ascension);
            LogInfo(ColosseumTrials[index][4] + " ganada por primera vez: +1 punto" + (ascension ? " y +1 de ascenso." : "."));
        }
    }
}
