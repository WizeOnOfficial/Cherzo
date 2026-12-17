using System;
using UnityEngine;

namespace GameDevelopmentProject.UI
{
    /// <summary>
    /// Centralized iTween animation recipes for CHERZO UI panels, banners, and buttons.
    /// Every animation uses ignoretimeScale = true so transitions remain responsive while paused.
    /// </summary>
    public static class CherzoUiITween
    {
        public static void AnimatePanelOpen(GameObject panel, CanvasGroup canvasGroup, float duration = 0.24f)
        {
            if (panel == null) return;
            iTween.Stop(panel);
            panel.transform.localScale = Vector3.one;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                iTween.FadeTo(panel, iTween.Hash(
                    "name", "PanelFade",
                    "alpha", 1f,
                    "time", duration,
                    "easetype", iTween.EaseType.easeOutCubic,
                    "ignoretimeScale", true));
            }

            iTween.ScaleFrom(panel, iTween.Hash(
                "name", "PanelScale",
                "scale", new Vector3(0.96f, 0.96f, 1f),
                "time", duration,
                "easetype", iTween.EaseType.easeOutCubic,
                "ignoretimeScale", true));
        }

        public static void AnimatePanelClose(GameObject panel, CanvasGroup canvasGroup, Action onComplete, float duration = 0.16f)
        {
            if (panel == null)
            {
                onComplete?.Invoke();
                return;
            }

            iTween.Stop(panel);

            if (canvasGroup != null)
            {
                iTween.FadeTo(panel, iTween.Hash(
                    "name", "PanelFade",
                    "alpha", 0f,
                    "time", duration,
                    "easetype", iTween.EaseType.easeInQuad,
                    "ignoretimeScale", true,
                    "oncomplete", onComplete));

                iTween.ScaleTo(panel, iTween.Hash(
                    "name", "PanelScale",
                    "scale", new Vector3(0.97f, 0.97f, 1f),
                    "time", duration,
                    "easetype", iTween.EaseType.easeInQuad,
                    "ignoretimeScale", true));
            }
            else
            {
                onComplete?.Invoke();
            }
        }

        public static void AnimateSlideIn(GameObject target, CanvasGroup canvasGroup, Vector2 offset, float duration = 0.36f, float delay = 0f)
        {
            if (target == null) return;
            iTween.StopByName(target, "SlideMove");
            iTween.StopByName(target, "SlideFade");

            if (target.transform is RectTransform rt)
            {
                Vector3 finalPos = rt.anchoredPosition3D;
                iTween.MoveFrom(target, iTween.Hash(
                    "name", "SlideMove",
                    "position", finalPos + new Vector3(offset.x, offset.y, 0f),
                    "islocal", true,
                    "time", duration,
                    "delay", delay,
                    "easetype", iTween.EaseType.easeOutQuart,
                    "ignoretimeScale", true));
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                iTween.FadeTo(target, iTween.Hash(
                    "name", "SlideFade",
                    "alpha", 1f,
                    "time", duration * 0.85f,
                    "delay", delay,
                    "easetype", iTween.EaseType.easeOutQuad,
                    "ignoretimeScale", true));
            }
        }

        public static void AnimateHoverScale(GameObject target, bool hovered)
        {
            if (target == null) return;
            iTween.ScaleTo(target, iTween.Hash(
                "name", "HoverScale",
                "scale", hovered ? new Vector3(1.025f, 1.025f, 1f) : Vector3.one,
                "time", 0.14f,
                "easetype", iTween.EaseType.easeOutCubic,
                "ignoretimeScale", true));
        }

        public static void AnimateFade(GameObject target, float toAlpha, float duration = 0.16f, string tweenName = "Fade")
        {
            if (target == null) return;
            iTween.FadeTo(target, iTween.Hash(
                "name", tweenName,
                "alpha", toAlpha,
                "time", duration,
                "easetype", iTween.EaseType.easeOutCubic,
                "ignoretimeScale", true));
        }

        public static void AnimatePunch(GameObject target, float amount = 0.05f, float duration = 0.20f)
        {
            if (target == null) return;
            iTween.PunchScale(target, iTween.Hash(
                "name", "Punch",
                "amount", new Vector3(amount, amount, 0f),
                "time", duration,
                "ignoretimeScale", true));
        }

        public static void AnimateErrorShake(GameObject target, float xAmount = 10f, float duration = 0.24f)
        {
            if (target == null) return;
            iTween.ShakePosition(target, iTween.Hash(
                "name", "ErrorShake",
                "x", xAmount,
                "islocal", true,
                "time", duration,
                "ignoretimeScale", true));
        }
    }
}
