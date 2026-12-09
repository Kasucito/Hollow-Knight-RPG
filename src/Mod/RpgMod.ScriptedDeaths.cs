using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HollowKnightRPG
{
    // 0.1.17: muertes por script.
    // Revisando el codigo del juego (Assembly-CSharp), un enemigo puede "morir" sin pasar por HealthManager.Die:
    // - La accion de PlayMaker SendDeathEvent llama a EnemyDeathEffects.RecieveDeathEvent (efectos de muerte y
    //   registro en el diario) aunque al jefe le quede vida. La usan las maquinas de estados de los jefes cuyo
    //   final es una escena (se derrumban, huyen, se rinden...).
    // - La accion SendHealthManagerDeathEvent llama a HealthManager.SendDeathEvent (avisa de la muerte) sin Die.
    // El mod ya escuchaba Die; ahora escucha tambien esas dos llamadas y trata al enemigo como derrotado en ese
    // momento: camara lenta, rotura de la barra, EXP y puntos, igual que una muerte normal.
    public sealed partial class RpgMod
    {
        private static readonly System.Collections.Generic.HashSet<HealthManager> DyingNow =
            new System.Collections.Generic.HashSet<HealthManager>();

        private static void HandleScriptedDeath(HealthManager enemy, string source)
        {
            if (enemy != null && !DyingNow.Contains(enemy))
            {
                LogSpawnedDeath(enemy, source);
            }

            // Dentro de HealthManager.Die (muerte normal) ya se encarga el parche de Die.
            if (enemy == null || enemy.isDead || SaveData == null || DyingNow.Contains(enemy))
            {
                return;
            }

            EnemyInfo info = GetEnemyInfo(enemy);
            if (info == null || info.Killed)
            {
                return;
            }

            LogInfo("Muerte por script de " + enemy.gameObject.name + " (" + source + ", vida " + enemy.hp + ").");

            // Caballero Hueco con el Corazon del Vacio aun con vida (invadido con el Aguijon Onirico): se cierra
            // la pelea sin camara lenta (la tiene la Radiance).
            if (IsHollowKnightBoss(enemy) && enemy.hp > 0 && PlayerData.instance != null && PlayerData.instance.gotShadeCharm)
            {
                if (info.Group != null && !info.Group.Finished)
                {
                    FinishBossGroup(info.Group, enemy, false);
                }

                return;
            }

            OnEnemyKilled(enemy);
        }

        private static HealthManager FindHealthManager(Component component)
        {
            if (component == null)
            {
                return null;
            }

            HealthManager manager = component.GetComponent<HealthManager>();
            return manager != null ? manager : component.GetComponentInParent<HealthManager>();
        }

        [HarmonyPatch]
        private static class ScriptedDeathEffectsPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(EnemyDeathEffects), "RecieveDeathEvent");
            }

            private static void Postfix(EnemyDeathEffects __instance)
            {
                try
                {
                    HandleScriptedDeath(FindHealthManager(__instance), "efectos de muerte");
                }
                catch (Exception exception)
                {
                    LogWarning("Muerte por script (efectos): " + exception.Message);
                }
            }
        }

        [HarmonyPatch]
        private static class ScriptedHealthManagerDeathPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HealthManager), "SendDeathEvent");
            }

            private static void Postfix(HealthManager __instance)
            {
                try
                {
                    HandleScriptedDeath(__instance, "aviso de muerte");
                }
                catch (Exception exception)
                {
                    LogWarning("Muerte por script (aviso): " + exception.Message);
                }
            }
        }

        // 0.1.39: en el Hogar de los Dioses el juego cuenta los jefes que quedan (BossSceneController.bossesLeft)
        // y cierra la sala cuando llega a 0. Ese es el momento exacto en que caen todos: si alguna pelea del mod
        // sigue abierta (jefes que terminan por escena, como el Falso Caballero o Oro y Mato), se cierra ahi, con
        // camara lenta en el ultimo golpe.
        private static readonly FieldInfo BossesLeftField = AccessTools.Field(typeof(BossSceneController), "bossesLeft");

        [HarmonyPatch]
        private static class BossSceneEndPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(BossSceneController), "CheckBossesDead");
            }

            private static void Prefix(BossSceneController __instance)
            {
                try
                {
                    if (__instance == null || BossesLeftField == null || (int)BossesLeftField.GetValue(__instance) > 0)
                    {
                        return;
                    }

                    for (int i = 0; i < BossGroups.Count; i++)
                    {
                        BossGroup group = BossGroups[i];
                        if (group != null && !group.Finished && group.Leader != null &&
                            group.Leader.gameObject.scene == __instance.gameObject.scene)
                        {
                            LogInfo("Hogar de los Dioses: el juego da a todos los jefes por derrotados, se cierra la pelea.");
                            // 0.1.40: el ultimo golpe aun no se ha anotado (el juego cierra la sala dentro del propio
                            // golpe): la camara lenta va donde esta el jefe ahora, no donde recibio el golpe anterior
                            // (el Guerrero de Almas se teletransporta).
                            if (group.Leader.gameObject.activeInHierarchy)
                            {
                                group.LastBossPosition = BossCenter(group.Leader);
                                group.HasBossPosition = true;
                            }

                            FinishBossGroup(group, null);
                        }
                    }
                }
                catch (Exception exception)
                {
                    LogWarning("Fin de sala de jefe: " + exception.Message);
                }
            }
        }
    }
}
