using DG.Tweening;
using UnityEngine;

public class InventoryUIAnimator : MonoBehaviour
{
    public void InventoryInitialize(CanvasGroup canvasGroup)
    {
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }

    public void InventoryFadeIn(CanvasGroup canvasGroup, float fadeTime)
    {
        canvasGroup.alpha = 0f;
        canvasGroup.DOFade(1, fadeTime);
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;
    }

    public void InventoryFadeOut(CanvasGroup canvasGroup, float fadeTime)
    {
        canvasGroup.alpha = 1f;
        canvasGroup.DOFade(0, fadeTime);
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }
}
