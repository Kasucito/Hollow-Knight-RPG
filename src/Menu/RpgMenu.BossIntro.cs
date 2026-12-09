using TMProOld;
using UnityEngine;

namespace HollowKnightRPG
{
    // 0.0.63: la barra de un jefe no tapa su nombre. Mientras el juego muestra el titulo del jefe
    // ("DEFENSOR DEL ESTIERCOL") la barra queda invisible, y cuando el nombre se va entra con una animacion:
    // se abre desde el centro, sube un poco y destella.
    public sealed partial class RpgMenu
    {
        private const float BossIntroDuration = 0.75f;
        private int titleCheckFrame = -1;
        private bool titleVisibleCached;
        private TMP_Text[] titleTexts;
        private AreaTitle titleOwner;
        private string visibleTitleText;

        // ¿Hay ahora mismo un titulo de zona o de jefe en pantalla?
        private bool BossTitleVisible()
        {
            if (titleCheckFrame == Time.frameCount)
            {
                return titleVisibleCached;
            }

            titleCheckFrame = Time.frameCount;
            titleVisibleCached = false;
            AreaTitle owner = AreaTitle.instance;
            if (owner == null || !owner.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (owner != titleOwner || titleTexts == null)
            {
                titleOwner = owner;
                titleTexts = owner.GetComponentsInChildren<TMP_Text>(true);
            }

            for (int i = 0; i < titleTexts.Length; i++)
            {
                TMP_Text text = titleTexts[i];
                if (text != null && text.gameObject.activeInHierarchy && text.enabled &&
                    text.color.a * text.alpha > 0.05f && !string.IsNullOrEmpty(text.text))
                {
                    titleVisibleCached = true;
                    visibleTitleText = text.text;
                    break;
                }
            }

            return titleVisibleCached;
        }

        // 0.0.65: la barra de un jefe no sale al entrar en la sala, sino cuando empieza la pelea: al salir su
        // nombre en pantalla o al recibir el primer golpe (jefes sin titulo).
        private bool BossFightStarted(EnemyInfo info)
        {
            if (info.FightStarted)
            {
                return true;
            }

            bool hit = info.WasHit || info.HitByPlayer;
            if (!hit && info.Group != null)
            {
                for (int i = 0; i < info.Group.Members.Count && !hit; i++)
                {
                    EnemyInfo member = RpgMod.GetEnemyInfo(info.Group.Members[i]);
                    hit = member != null && (member.WasHit || member.HitByPlayer);
                }
            }

            if (hit || BossTitleVisible())
            {
                info.FightStarted = true;
            }

            return info.FightStarted;
        }

        // Devuelve la opacidad objetivo de una barra grande de jefe y anima su entrada.
        private float BossBarIntroAlpha(EnemyBar bar, float now, float targetAlpha)
        {
            if (!bar.Boss || bar.Info == null || !bar.Info.IsBoss || bar.Breaking)
            {
                return targetAlpha;
            }

            if (BossTitleVisible())
            {
                // Si ya se veia, se apaga rapido; una vez invisible se cierra para la entrada.
                if (!bar.HeldByTitle)
                {
                    RpgMod.LogInfo("Barra de jefe en espera: titulo en pantalla (\"" + visibleTitleText + "\").");
                }

                bar.HeldByTitle = true;
                bar.IntroStart = -1f;
                bar.Group.alpha = Mathf.MoveTowards(bar.Group.alpha, 0f, Time.unscaledDeltaTime * 8f);
                if (bar.Group.alpha <= 0f)
                {
                    bar.Root.localScale = new Vector3(0.05f, 1f, 1f);
                }

                return 0f;
            }

            if (bar.HeldByTitle)
            {
                bar.HeldByTitle = false;
                bar.IntroStart = now;
            }

            if (bar.IntroStart < 0f)
            {
                return targetAlpha;
            }

            float t = Mathf.Clamp01((now - bar.IntroStart) / BossIntroDuration);
            float open = 1f - Mathf.Pow(1f - t, 3f);
            bar.Root.localScale = new Vector3(Mathf.Lerp(0.05f, 1f, open), 1f, 1f);
            bar.Group.alpha = Mathf.Min(targetAlpha, Mathf.Clamp01(t * 3f));
            if (bar.Flash != null)
            {
                Color flash = bar.Flash.color;
                flash.a = t < 1f ? Mathf.Sin(t * Mathf.PI) * 0.55f : 0f;
                bar.Flash.color = flash;
            }

            if (t >= 1f)
            {
                bar.IntroStart = -1f;
                bar.Root.localScale = Vector3.one;
            }

            return targetAlpha;
        }
    }
}
