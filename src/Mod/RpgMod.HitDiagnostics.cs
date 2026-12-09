using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HollowKnightRPG
{
    // 0.1.32: diagnostico de golpes a enemigos (amuletos como el Grimmchild). Anota en el log los primeros 25
    // tipos distintos de golpe que llegan a un enemigo (origen, padre, capa, tipo y daño) y si el mod los cuenta
    // como tuyos. Sirve para reconocer los ataques de amuletos que no pasan por las vias normales.
    public sealed partial class RpgMod
    {
        private static readonly HashSet<string> LoggedHitKinds = new HashSet<string>();

        [HarmonyPatch]
        private static class HitTakerDiagnosticPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HitTaker), "Hit");
            }

            private static void Prefix(GameObject targetGameObject, HitInstance damageInstance)
            {
                try
                {
                    if (LoggedHitKinds.Count >= 25 || targetGameObject == null || damageInstance.Source == null)
                    {
                        return;
                    }

                    HealthManager enemy = targetGameObject.GetComponentInParent<HealthManager>();
                    if (enemy == null)
                    {
                        return;
                    }

                    GameObject source = damageInstance.Source;
                    string key = source.name + "|" + damageInstance.AttackType;
                    if (!LoggedHitKinds.Add(key))
                    {
                        return;
                    }

                    LogInfo("Golpe a enemigo: " + source.name + " (padre " +
                        (source.transform.parent != null ? source.transform.parent.name : "-") + ", capa " +
                        LayerMask.LayerToName(source.layer) + ", tipo " + damageInstance.AttackType + ", daño " +
                        damageInstance.DamageDealt + ") -> " + enemy.gameObject.name +
                        (IsPlayerHit(HeroController.instance, damageInstance) ? " [cuenta como tuyo]" : " [NO cuenta como tuyo]") +
                        (enemy.IsInvincible ? " [enemigo invulnerable]" : string.Empty));
                }
                catch (Exception)
                {
                    // Solo diagnostico.
                }
            }
        }
    }
}
