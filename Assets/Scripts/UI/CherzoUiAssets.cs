using TMPro;
using UnityEngine;

namespace GameDevelopmentProject.UI
{
    [CreateAssetMenu(menuName = "Cherzo/UI Assets")]
    public sealed class CherzoUiAssets : ScriptableObject
    {
        public TMP_FontAsset cinzelFont;
        public TMP_FontAsset redactionRegularFont;
        public TMP_FontAsset redactionBoldFont;
        public TMP_FontAsset redactionItalicFont;
        public TMP_FontAsset liberationSansFont;
        public Texture2D mainMenuBackdrop;

        private static CherzoUiAssets cached;

        public static CherzoUiAssets Load()
        {
            if (cached == null)
            {
                cached = Resources.Load<CherzoUiAssets>("UI/CherzoUiAssets");
            }
            return cached;
        }
    }
}
