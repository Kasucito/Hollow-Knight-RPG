using System.Reflection;
using UnityEngine;

namespace HollowKnightRPG
{
    // 0.1.3: los tres Soñadores (Lurien, Monomon y Herrah) dan 1 punto de estadistica y 1 de ascenso la primera
    // vez (como un jefe principal), segun el dato de la partida que pone el juego al derrotarlos
    // (lurienDefeated, monomonDefeated, hegemolDefeated). Si ya estaban derrotados con una version anterior
    // del mod, el punto se da al cargar la partida.
    // 0.1.4: sin camara lenta ni barra de vida (el cuerpo del Soñador no es un enemigo normal del juego).
    public sealed partial class RpgMod
    {
        private static readonly string[][] Dreamers =
        {
            new[] { "lurienDefeated", "Dreamer_Lurien", "Lurien el Vigía" },
            new[] { "monomonDefeated", "Dreamer_Monomon", "Monomon la Maestra" },
            new[] { "hegemolDefeated", "Dreamer_Herrah", "Herrah la Bestia" }
        };

        private static float nextDreamerCheck;

        private static void UpdateDreamers()
        {
            float now = Time.unscaledTime;
            if (now < nextDreamerCheck || SaveData == null || PlayerData.instance == null || IsGodhomeEncounter())
            {
                return;
            }

            nextDreamerCheck = now + 1f;
            GameManager gameManager = GameManager.instance;
            if (gameManager == null || (gameManager.gameState != GlobalEnums.GameState.PLAYING &&
                gameManager.gameState != GlobalEnums.GameState.CUTSCENE))
            {
                return;
            }

            for (int i = 0; i < Dreamers.Length; i++)
            {
                string id = Dreamers[i][1];
                if (DefeatedBossIds.Contains(id) || !ReadPlayerBool(Dreamers[i][0]))
                {
                    continue;
                }

                DefeatedBossIds.Add(id);
                LogInfo("Soñador derrotado: " + Dreamers[i][2] + ".");
                GrantBossRewards(id);
            }
        }

        private static bool ReadPlayerBool(string name)
        {
            FieldInfo field = typeof(PlayerData).GetField(name, BindingFlags.Instance | BindingFlags.Public);
            return field != null && field.FieldType == typeof(bool) && (bool)field.GetValue(PlayerData.instance);
        }
    }
}
