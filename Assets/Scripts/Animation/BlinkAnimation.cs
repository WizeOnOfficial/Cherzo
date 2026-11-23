using DG.Tweening;
using UnityEngine;

public class BlinkAnimation : MonoBehaviour
{
    private int _blinkID;
    private Tween _blinkTween;

    private void Awake()
    {
        _blinkID = Shader.PropertyToID("_BlinkAmount");
        PlayGlobalBlink();
    }

    private void PlayGlobalBlink()
    {
        _blinkTween?.Kill();

        float currentBlink = 1f;
        Shader.SetGlobalFloat(_blinkID, currentBlink); // Set immediately on frame 0

        _blinkTween = DOTween.To(() => currentBlink, x => {
            currentBlink = x;
            Shader.SetGlobalFloat(_blinkID, currentBlink);
            Debug.Log($"Blink value: {currentBlink}");
        }, 0f, 2f)
        .SetEase(Ease.InBounce)
        .OnComplete(() =>
        {
            Destroy(this.gameObject);
        });
    }

    void OnDestroy()
    {
        _blinkTween?.Kill();
    }
}
