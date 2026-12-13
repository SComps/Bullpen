using Godot;

namespace BullPen.UI
{
    public static class UiThemeFactory
    {
        public static Theme CreateBullPenTheme()
        {
            var theme = new Theme();
            theme.DefaultFontSize = 12;

            if (ResourceLoader.Exists("res://Assets/Fonts/ibmplexmono.ttf"))
            {
                var monoFont = ResourceLoader.Load<Font>("res://Assets/Fonts/ibmplexmono.ttf");
                if (monoFont != null)
                    theme.SetFont("mono_font", "Label", monoFont);
            }

            // PanelContainer / Window Panel
            var panelBox = new StyleBoxFlat
            {
                BgColor = new Color(0.06f, 0.09f, 0.14f, 0.95f),
                BorderColor = new Color(0.24f, 0.48f, 0.74f, 0.90f),
                BorderWidthLeft = 2,
                BorderWidthRight = 2,
                BorderWidthTop = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomLeft = 6,
                CornerRadiusBottomRight = 6,
                ContentMarginLeft = 12,
                ContentMarginRight = 12,
                ContentMarginTop = 10,
                ContentMarginBottom = 10
            };
            theme.SetStylebox("panel", "PanelContainer", panelBox);

            // Inner Section Card StyleBox helper is used directly, plus default Button styles
            var btnNormal = MakeButtonBox(new Color(0.14f, 0.22f, 0.34f, 0.96f), new Color(0.28f, 0.46f, 0.68f, 0.85f));
            var btnHover = MakeButtonBox(new Color(0.20f, 0.34f, 0.52f, 1.0f), new Color(0.45f, 0.72f, 0.98f, 1.0f));
            var btnPressed = MakeButtonBox(new Color(0.11f, 0.25f, 0.42f, 1.0f), new Color(0.60f, 0.85f, 1.0f, 1.0f));
            var btnDisabled = MakeButtonBox(new Color(0.10f, 0.13f, 0.18f, 0.65f), new Color(0.22f, 0.26f, 0.32f, 0.5f));

            foreach (string cls in new[] { "Button", "OptionButton", "CheckButton" })
            {
                theme.SetStylebox("normal", cls, btnNormal);
                theme.SetStylebox("hover", cls, btnHover);
                theme.SetStylebox("pressed", cls, btnPressed);
                theme.SetStylebox("disabled", cls, btnDisabled);
                theme.SetColor("font_color", cls, new Color(0.93f, 0.96f, 1.0f));
                theme.SetColor("font_hover_color", cls, Colors.White);
                theme.SetColor("font_pressed_color", cls, Colors.White);
                theme.SetColor("font_disabled_color", cls, new Color(0.55f, 0.60f, 0.68f));
            }

            var inputBox = new StyleBoxFlat
            {
                BgColor = new Color(0.04f, 0.06f, 0.10f, 0.98f),
                BorderColor = new Color(0.26f, 0.44f, 0.66f, 0.85f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 4,
                ContentMarginBottom = 4
            };
            theme.SetStylebox("normal", "LineEdit", inputBox);
            theme.SetColor("font_color", "LineEdit", Colors.White);
            theme.SetColor("font_color", "Label", new Color(0.90f, 0.94f, 0.98f));

            // PopupMenu (used by OptionButton)
            var popupBox = new StyleBoxFlat
            {
                BgColor = new Color(0.07f, 0.11f, 0.18f, 0.99f),
                BorderColor = new Color(0.32f, 0.58f, 0.86f, 0.95f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4,
                ContentMarginLeft = 6,
                ContentMarginRight = 6,
                ContentMarginTop = 6,
                ContentMarginBottom = 6
            };
            theme.SetStylebox("panel", "PopupMenu", popupBox);

            return theme;
        }

        public static StyleBoxFlat MakeSectionCard(Color? borderColor = null)
        {
            return new StyleBoxFlat
            {
                BgColor = new Color(0.08f, 0.13f, 0.21f, 0.92f),
                BorderColor = borderColor ?? new Color(0.20f, 0.36f, 0.56f, 0.75f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 5,
                CornerRadiusTopRight = 5,
                CornerRadiusBottomLeft = 5,
                CornerRadiusBottomRight = 5,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 6,
                ContentMarginBottom = 6
            };
        }

        private static Font _hudLightFont;

        public static Font GetHudLightFont()
        {
            if (_hudLightFont != null) return _hudLightFont;

            _hudLightFont = new SystemFont
            {
                FontNames = new[] { "Segoe UI", "Inter", "Helvetica Neue", "Liberation Sans", "DejaVu Sans", "sans-serif" },
                FontWeight = 300,
                Antialiasing = TextServer.FontAntialiasing.Gray,
                SubpixelPositioning = TextServer.SubpixelPositioning.Auto
            };
            return _hudLightFont;
        }

        public static StyleBoxFlat MakeAccentButton(Color bg, Color border) => MakeButtonBox(bg, border);

        public static StyleBoxFlat MakeCompactHudPanel(float bgAlpha = 0.56f, float borderAlpha = 0.26f)
        {
            return new StyleBoxFlat
            {
                BgColor = new Color(0.04f, 0.07f, 0.11f, bgAlpha),
                BorderColor = new Color(0.26f, 0.46f, 0.68f, borderAlpha),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 3,
                CornerRadiusTopRight = 3,
                CornerRadiusBottomLeft = 3,
                CornerRadiusBottomRight = 3,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 1,
                ContentMarginBottom = 1
            };
        }

        public static void ApplyCompactHudLabelStyle(Label label, int fontSize, Color color)
        {
            label.AddThemeFontOverride("font", GetHudLightFont());
            label.AddThemeFontSizeOverride("font_size", fontSize);
            label.AddThemeColorOverride("font_color", color);
        }

        public static void ApplyCompactHudButtonStyle(Button button, bool accent = false, bool danger = false)
        {
            StyleBoxFlat normal, hover, pressed;
            if (danger)
            {
                normal = MakeCompactHudButton(new Color(0.42f, 0.14f, 0.16f, 0.78f), new Color(0.78f, 0.32f, 0.34f, 0.65f));
                hover = MakeCompactHudButton(new Color(0.58f, 0.18f, 0.20f, 0.92f), new Color(0.94f, 0.42f, 0.44f, 0.90f));
                pressed = MakeCompactHudButton(new Color(0.36f, 0.10f, 0.12f, 0.96f), new Color(0.98f, 0.50f, 0.50f, 0.95f));
            }
            else if (accent)
            {
                normal = MakeCompactHudButton(new Color(0.14f, 0.30f, 0.52f, 0.72f), new Color(0.36f, 0.62f, 0.88f, 0.55f));
                hover = MakeCompactHudButton(new Color(0.19f, 0.40f, 0.68f, 0.88f), new Color(0.48f, 0.76f, 0.98f, 0.85f));
                pressed = MakeCompactHudButton(new Color(0.09f, 0.20f, 0.34f, 0.92f), new Color(0.52f, 0.80f, 0.98f, 0.90f));
            }
            else
            {
                normal = MakeCompactHudButton();
                hover = MakeCompactHudButton(new Color(0.16f, 0.27f, 0.42f, 0.85f), new Color(0.40f, 0.64f, 0.88f, 0.78f));
                pressed = MakeCompactHudButton(new Color(0.09f, 0.20f, 0.34f, 0.92f), new Color(0.52f, 0.80f, 0.98f, 0.90f));
            }

            button.AddThemeFontOverride("font", GetHudLightFont());
            button.AddThemeFontSizeOverride("font_size", 10);
            button.AddThemeColorOverride("font_color", danger ? new Color(0.98f, 0.86f, 0.86f, 0.92f) : new Color(0.82f, 0.88f, 0.94f, 0.84f));
            button.AddThemeStyleboxOverride("normal", normal);
            button.AddThemeStyleboxOverride("hover", hover);
            button.AddThemeStyleboxOverride("pressed", pressed);
        }

        public static StyleBoxFlat MakeCompactHudButton(Color? bg = null, Color? border = null)
        {
            return new StyleBoxFlat
            {
                BgColor = bg ?? new Color(0.10f, 0.16f, 0.25f, 0.66f),
                BorderColor = border ?? new Color(0.24f, 0.42f, 0.62f, 0.42f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 3,
                CornerRadiusTopRight = 3,
                CornerRadiusBottomLeft = 3,
                CornerRadiusBottomRight = 3,
                ContentMarginLeft = 6,
                ContentMarginRight = 6,
                ContentMarginTop = 1,
                ContentMarginBottom = 1
            };
        }

        private static StyleBoxFlat MakeButtonBox(Color bg, Color border)
        {
            return new StyleBoxFlat
            {
                BgColor = bg,
                BorderColor = border,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 3,
                ContentMarginBottom = 3
            };
        }
    }
}
