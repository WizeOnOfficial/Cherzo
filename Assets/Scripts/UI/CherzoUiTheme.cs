using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameDevelopmentProject.UI
{
    /// <summary>
    /// Hybrid A+C ("Tungsten Architectural + Forensic Audit") design tokens,
    /// font pairings, procedural gradients, and uGUI layout primitives for CHERZO.
    /// </summary>
    public static class CherzoUiTheme
    {
        public static readonly Color Obsidian = new Color(0.039f, 0.051f, 0.063f, 1f);         // #0A0D10
        public static readonly Color Scrim = new Color(0.039f, 0.051f, 0.063f, 0.84f);           // #0A0D10 D6
        public static readonly Color Surface = new Color(0.078f, 0.098f, 0.118f, 0.96f);         // #14191E
        public static readonly Color Elevated = new Color(0.122f, 0.149f, 0.180f, 1f);           // #1F262E
        public static readonly Color Stroke = new Color(0.224f, 0.263f, 0.302f, 1f);             // #39434D
        public static readonly Color Tungsten = new Color(0.910f, 0.725f, 0.420f, 1f);           // #E8B96B
        public static readonly Color TungstenSoft = new Color(0.910f, 0.725f, 0.420f, 0.28f);
        public static readonly Color TungstenGlow = new Color(0.659f, 0.482f, 0.208f, 0.16f);
        public static readonly Color Crimson = new Color(0.898f, 0.224f, 0.208f, 1f);            // #E53935
        public static readonly Color CrimsonWash = new Color(0.361f, 0.078f, 0.078f, 0.85f);
        public static readonly Color Verified = new Color(0.424f, 0.761f, 0.541f, 1f);           // #6CC28A
        public static readonly Color LabCyan = new Color(0.349f, 0.722f, 0.788f, 1f);            // #59B8C9
        public static readonly Color PrimaryText = new Color(0.925f, 0.906f, 0.863f, 1f);        // #ECE7DC
        public static readonly Color MutedText = new Color(0.553f, 0.588f, 0.620f, 1f);          // #8D969E
        public static readonly Color Recessed = new Color(0.055f, 0.071f, 0.086f, 0.96f);          // #0E1216
        public static readonly Color Bezel = new Color(0.165f, 0.200f, 0.235f, 1f);              // #2A333C
        public static readonly Color DangerWash = new Color(0.361f, 0.078f, 0.078f, 0.35f);
        public static readonly Color VerifiedWash = new Color(0.118f, 0.282f, 0.192f, 0.35f);
        public static readonly Color LabCyanWash = new Color(0.098f, 0.267f, 0.314f, 0.32f);
        public static readonly Color PaperSop = new Color(0.902f, 0.882f, 0.839f, 1f);           // #E6E1D6
        public static readonly Color PaperReport = new Color(0.886f, 0.902f, 0.910f, 1f);        // #E2E6E8
        public static readonly Color PaperNote = new Color(0.929f, 0.898f, 0.824f, 1f);          // #EDE5D2
        public static readonly Color PaperCard = new Color(0.835f, 0.816f, 0.776f, 1f);          // #D5D0C6
        public static readonly Color PaperInk = new Color(0.102f, 0.118f, 0.133f, 1f);           // #1A1E22
        public static readonly Color PaperMutedInk = new Color(0.310f, 0.345f, 0.380f, 1f);      // #4F5861
        public static readonly Color PaperDivider = new Color(0.678f, 0.659f, 0.616f, 1f);       // #ADA89D

        private static Sprite leftVignetteSprite;
        private static Sprite radialVignetteSprite;
        private static Sprite horizontalBannerSprite;

        public static TMP_FontAsset Cinzel
        {
            get
            {
                CherzoUiAssets assets = CherzoUiAssets.Load();
                return assets != null && assets.cinzelFont != null ? assets.cinzelFont : TMP_Settings.defaultFontAsset;
            }
        }

        public static TMP_FontAsset Redaction
        {
            get
            {
                CherzoUiAssets assets = CherzoUiAssets.Load();
                return assets != null && assets.redactionRegularFont != null ? assets.redactionRegularFont : Sans;
            }
        }

        public static TMP_FontAsset RedactionBold
        {
            get
            {
                CherzoUiAssets assets = CherzoUiAssets.Load();
                return assets != null && assets.redactionBoldFont != null ? assets.redactionBoldFont : Redaction;
            }
        }

        public static TMP_FontAsset RedactionItalic
        {
            get
            {
                CherzoUiAssets assets = CherzoUiAssets.Load();
                return assets != null && assets.redactionItalicFont != null ? assets.redactionItalicFont : Redaction;
            }
        }

        public static TMP_FontAsset Sans
        {
            get
            {
                CherzoUiAssets assets = CherzoUiAssets.Load();
                return assets != null && assets.liberationSansFont != null ? assets.liberationSansFont : TMP_Settings.defaultFontAsset;
            }
        }

        public static Sprite GetLeftVignetteSprite()
        {
            if (leftVignetteSprite != null) return leftVignetteSprite;

            const int width = 256;
            const int height = 64;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "CherzoLeftVignette"
            };

            for (int y = 0; y < height; y++)
            {
                float ny = y / (float)(height - 1);
                float bottomFade = Mathf.Clamp01(1f - ny / 0.25f) * 0.35f;
                float topFade = Mathf.Clamp01((ny - 0.80f) / 0.20f) * 0.28f;

                for (int x = 0; x < width; x++)
                {
                    float nx = x / (float)(width - 1);
                    float leftAlpha;
                    if (nx < 0.22f)
                    {
                        leftAlpha = Mathf.Lerp(0.92f, 0.72f, nx / 0.22f);
                    }
                    else if (nx < 0.50f)
                    {
                        leftAlpha = Mathf.Lerp(0.72f, 0.14f, (nx - 0.22f) / 0.28f);
                    }
                    else
                    {
                        leftAlpha = Mathf.Lerp(0.14f, 0.0f, (nx - 0.50f) / 0.30f);
                    }

                    float alpha = Mathf.Clamp01(Mathf.Max(leftAlpha, bottomFade + topFade * 0.5f));
                    tex.SetPixel(x, y, new Color(Obsidian.r, Obsidian.g, Obsidian.b, alpha));
                }
            }

            tex.Apply();
            leftVignetteSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
            return leftVignetteSprite;
        }

        public static Sprite GetRadialVignetteSprite()
        {
            if (radialVignetteSprite != null) return radialVignetteSprite;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "CherzoRadialVignette"
            };

            for (int y = 0; y < size; y++)
            {
                float dy = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (float)(size - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((dist - 0.55f) / 0.85f) * 0.72f;
                    tex.SetPixel(x, y, new Color(Obsidian.r, Obsidian.g, Obsidian.b, alpha));
                }
            }

            tex.Apply();
            radialVignetteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return radialVignetteSprite;
        }

        public static RectTransform CreateRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        public static void StretchFull(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        public static void AnchorTopStretch(RectTransform rt, float topInset, float height, float leftInset, float rightInset)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(leftInset, -topInset - height);
            rt.offsetMax = new Vector2(-rightInset, -topInset);
        }

        public static void AnchorBottomStretch(RectTransform rt, float bottomInset, float height, float leftInset, float rightInset)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(leftInset, bottomInset);
            rt.offsetMax = new Vector2(-rightInset, bottomInset + height);
        }

        public static Image CreateImage(Transform parent, string name, Color color, bool raycastTarget = false)
        {
            RectTransform rt = CreateRect(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycastTarget;
            return img;
        }

        public static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string content,
            TMP_FontAsset font,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left,
            float characterSpacing = 0f)
        {
            RectTransform rt = CreateRect(parent, name);
            TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = font != null ? font : TMP_Settings.defaultFontAsset;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.characterSpacing = characterSpacing;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static void CreateHairlineBorder(RectTransform parent, Color color, float thickness = 1f)
        {
            Image top = CreateImage(parent, "BorderTop", color);
            top.rectTransform.anchorMin = new Vector2(0f, 1f);
            top.rectTransform.anchorMax = new Vector2(1f, 1f);
            top.rectTransform.pivot = new Vector2(0.5f, 1f);
            top.rectTransform.sizeDelta = new Vector2(0f, thickness);

            Image bottom = CreateImage(parent, "BorderBottom", color);
            bottom.rectTransform.anchorMin = new Vector2(0f, 0f);
            bottom.rectTransform.anchorMax = new Vector2(1f, 0f);
            bottom.rectTransform.pivot = new Vector2(0.5f, 0f);
            bottom.rectTransform.sizeDelta = new Vector2(0f, thickness);

            Image left = CreateImage(parent, "BorderLeft", color);
            left.rectTransform.anchorMin = new Vector2(0f, 0f);
            left.rectTransform.anchorMax = new Vector2(0f, 1f);
            left.rectTransform.pivot = new Vector2(0f, 0.5f);
            left.rectTransform.sizeDelta = new Vector2(thickness, 0f);

            Image right = CreateImage(parent, "BorderRight", color);
            right.rectTransform.anchorMin = new Vector2(1f, 0f);
            right.rectTransform.anchorMax = new Vector2(1f, 1f);
            right.rectTransform.pivot = new Vector2(1f, 0.5f);
            right.rectTransform.sizeDelta = new Vector2(thickness, 0f);
        }

        public static void CreateCornerBrackets(RectTransform parent, Color color, float armLength = 14f, float thickness = 2f, float inset = -1f)
        {
            CreateCornerPair(parent, "TL", new Vector2(0f, 1f), new Vector2(inset, -inset), 1f, -1f, color, armLength, thickness);
            CreateCornerPair(parent, "TR", new Vector2(1f, 1f), new Vector2(-inset, -inset), -1f, -1f, color, armLength, thickness);
            CreateCornerPair(parent, "BL", new Vector2(0f, 0f), new Vector2(inset, inset), 1f, 1f, color, armLength, thickness);
            CreateCornerPair(parent, "BR", new Vector2(1f, 0f), new Vector2(-inset, inset), -1f, 1f, color, armLength, thickness);
        }

        private static void CreateCornerPair(
            RectTransform parent,
            string cornerName,
            Vector2 anchor,
            Vector2 offset,
            float dirX,
            float dirY,
            Color color,
            float armLength,
            float thickness)
        {
            Image h = CreateImage(parent, $"Bracket_{cornerName}_H", color);
            h.rectTransform.anchorMin = anchor;
            h.rectTransform.anchorMax = anchor;
            h.rectTransform.pivot = new Vector2(dirX > 0 ? 0f : 1f, dirY > 0 ? 0f : 1f);
            h.rectTransform.anchoredPosition = offset;
            h.rectTransform.sizeDelta = new Vector2(armLength, thickness);

            Image v = CreateImage(parent, $"Bracket_{cornerName}_V", color);
            v.rectTransform.anchorMin = anchor;
            v.rectTransform.anchorMax = anchor;
            v.rectTransform.pivot = new Vector2(dirX > 0 ? 0f : 1f, dirY > 0 ? 0f : 1f);
            v.rectTransform.anchoredPosition = offset;
            v.rectTransform.sizeDelta = new Vector2(thickness, armLength);
        }

        public static Sprite GetHorizontalBannerSprite()
        {
            if (horizontalBannerSprite != null) return horizontalBannerSprite;

            const int width = 256;
            const int height = 8;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "CherzoHorizontalBanner"
            };

            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)(width - 1);
                float alpha;
                if (nx < 0.62f)
                {
                    alpha = Mathf.Lerp(0.92f, 0.72f, nx / 0.62f);
                }
                else
                {
                    alpha = Mathf.Lerp(0.72f, 0f, (nx - 0.62f) / 0.38f);
                }

                var col = new Color(Obsidian.r, Obsidian.g, Obsidian.b, alpha);
                for (int y = 0; y < height; y++)
                {
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            horizontalBannerSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
            return horizontalBannerSprite;
        }

        public static Canvas CreateOverlayCanvas(string name, int sortingOrder, bool interactive = true)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = false;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (interactive)
            {
                go.AddComponent<GraphicRaycaster>();
            }

            return canvas;
        }

        public static Image CreateDivider(Transform parent, string name, Color color, float height = 1f)
        {
            Image img = CreateImage(parent, name, color);
            img.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            img.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            img.rectTransform.sizeDelta = new Vector2(0f, height);
            return img;
        }

        public static Button CreateStyledButton(
            Transform parent,
            string name,
            string label,
            Color bgColor,
            Color borderColor,
            Color textColor,
            UnityAction onClick,
            float fontSize = 15f,
            TMP_FontAsset font = null,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center,
            float characterSpacing = 2f)
        {
            Image bg = CreateImage(parent, name, bgColor, raycastTarget: true);
            CreateHairlineBorder(bg.rectTransform, borderColor, 1f);

            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock cb = button.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.16f, 1.13f, 1.08f, 1f);
            cb.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            cb.disabledColor = new Color(0.65f, 0.65f, 0.65f, 0.55f);
            cb.fadeDuration = 0.08f;
            button.colors = cb;

            button.onClick.AddListener(() => Audio.CherzoAudioManager.Instance?.PlayUiClick());
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }

            TextMeshProUGUI tmp = CreateText(
                bg.rectTransform,
                "Label",
                label,
                font != null ? font : Sans,
                fontSize,
                textColor,
                alignment,
                characterSpacing);
            StretchFull(tmp.rectTransform, 8f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return button;
        }
    }
}
