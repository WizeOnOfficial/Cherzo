using DG.Tweening;
using UnityEngine;

public class InventoryUIAnimator : MonoBehaviour
{
    private Tween fade;

    private void Fade(CanvasGroup group, float alpha, float duration)
    {
        fade?.Kill();
        fade = group.DOFade(alpha, duration).SetUpdate(true).SetLink(group.gameObject);
    }

    private void OnDestroy()
    {
        fade?.Kill();
        fade = null;
    }

    public void InventoryInitialize(CanvasGroup canvasGroup)
    {
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }

    public void InventoryFadeIn(CanvasGroup canvasGroup, float fadeTime)
    {
        Fade(canvasGroup, 1f, fadeTime);
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;
    }

    public void InventoryFadeOut(CanvasGroup canvasGroup, float fadeTime)
    {
        Fade(canvasGroup, 0f, fadeTime);
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }
}
