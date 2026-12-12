using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // Reasignacion de puntos en un banco (R / Y) y texto de las habilidades compradas.
    public sealed partial class RpgMenu
    {
        private float respecConfirmUntil = -100f;
        private string respecMessage;
        private float respecMessageUntil = -100f;

        // R (teclado) o Y / triangulo (mando): reasignar puntos en un banco. Hay que pulsarlo dos veces.
        private void HandleRespecInput()
        {
            if (!(Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.JoystickButton3)))
            {
                return;
            }

            ProgressionData data = RpgMod.SaveData;
            float now = Time.unscaledTime;
            if (data == null || !RpgMod.IsAtBench())
            {
                ShowRespecMessage(Loc.T("Siéntate en un banco para reasignar tus puntos", "Rest at a bench to respec your points"));
                PlayUiSound(UiSound.Error);
                return;
            }

            if (data.SpentStatPoints <= 0)
            {
                ShowRespecMessage(Loc.T("No tienes puntos asignados que reasignar", "You have no assigned points to respec"));
                PlayUiSound(UiSound.Error);
                return;
            }

            int cost = data.RespecGeoCost;
            if (PlayerData.instance == null || PlayerData.instance.geo < cost)
            {
                ShowRespecMessage(Loc.T("Reasignar cuesta ", "Respec costs ") + cost + " " + Loc.T("Geo", "Geo"));
                PlayUiSound(UiSound.Error);
                return;
            }

            if (now > respecConfirmUntil)
            {
                respecConfirmUntil = now + 3f;
                ShowRespecMessage(Loc.T("Pulsa otra vez para devolver todos tus puntos por ", "Press again to refund all your points for ") + cost + " " + Loc.T("Geo", "Geo"));
                PlayUiSound(UiSound.Select);
                return;
            }

            respecConfirmUntil = -100f;
            bool done = RpgMod.RespecAtBench();
            ShowRespecMessage(done ? Loc.T("Puntos devueltos: repártelos de nuevo", "Points refunded: assign them again") : Loc.T("No se pudo reasignar", "Could not respec"));
            PlayUiSound(done ? UiSound.Submit : UiSound.Error);
        }

        private void ShowRespecMessage(string message)
        {
            respecMessage = message;
            respecMessageUntil = Time.unscaledTime + 3f;
        }

        // Linea bajo los puntos disponibles: el aviso de reasignar tiene prioridad unos segundos.
        private string RespecNoticeOverride()
        {
            return Time.unscaledTime < respecMessageUntil ? respecMessage : null;
        }

        // "Furia 2, Codicia 1..." con las habilidades del arbol compradas.
        private static string SkillListText(ProgressionData data)
        {
            List<string> names = new List<string>();
            for (int i = 0; i < RpgMod.Skills.Length; i++)
            {
                Skill skill = RpgMod.Skills[i];
                int level = data.SkillLevel(skill.Id);
                if (level > 0)
                {
                    names.Add(skill.MaxLevel > 1 ? skill.Name + " " + level : skill.Name);
                }
            }

            return string.Join(", ", names.ToArray());
        }
    }
}
