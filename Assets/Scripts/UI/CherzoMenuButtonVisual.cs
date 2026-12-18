using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameDevelopmentProject.UI
{
    /// <summary>
    /// Interactive Hybrid A+C tungsten bracket menu button visual powered by iTween.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CherzoMenuButtonVisual : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        ISelectHandler,
        IDeselectHandler,
        IPointerClickHandler
    {
        private CanvasGroup highlightGroup;
        private TMP_Text labelText;
        private TMP_Text chevronText;
        private bool isActive;

        public event Action<CherzoMenuButtonVisual> Activated;

        public void Initialize(CanvasGroup highlight, TMP_Text label, TMP_Text chevron)
        {
            highlightGroup = highlight;
            labelText = label;
            chevronText = chevron;
            SetHighlighted(false, true);
        }

        public void SetHighlighted(bool active, bool instant = false)
        {
            isActive = active;

            if (labelText != null)
            {
                labelText.color = active ? CherzoUiTheme.PrimaryText : CherzoUiTheme.MutedText;
            }

            if (chevronText != null)
            {
                chevronText.color = active ? CherzoUiTheme.Tungsten : CherzoUiTheme.MutedText;
            }

            if (instant)
            {
                if (highlightGroup != null) highlightGroup.alpha = active ? 1f : 0f;
                transform.localScale = active ? new Vector3(1.025f, 1.025f, 1f) : Vector3.one;
                return;
            }

            if (highlightGroup != null)
            {
                CherzoUiITween.AnimateFade(highlightGroup.gameObject, active ? 1f : 0f, 0.16f, "MenuHighlightFade");
            }
            CherzoUiITween.AnimateHoverScale(gameObject, active);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!isActive) Audio.CherzoAudioManager.Instance?.PlayUiHover();
            Activated?.Invoke(this);
            SetHighlighted(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject != gameObject)
            {
                SetHighlighted(false);
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!isActive) Audio.CherzoAudioManager.Instance?.PlayUiHover();
            Activated?.Invoke(this);
            SetHighlighted(true);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            if (isActive)
            {
                SetHighlighted(false);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            Audio.CherzoAudioManager.Instance?.PlayUiClick();
            CherzoUiITween.AnimatePunch(gameObject, 0.04f, 0.18f);
        }

        private void OnDestroy()
        {
            iTween.Stop(gameObject);
            if (highlightGroup != null) iTween.Stop(highlightGroup.gameObject);
        }
    }
}
