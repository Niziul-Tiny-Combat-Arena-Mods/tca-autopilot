using Falcon.Game2.UI.HUD;
using TMPro;
using UnityEngine;

namespace tca_autopilot;

public sealed class AutopilotHudWidget : MonoBehaviour
{
    private TextMeshProUGUI text;
    private AutopilotConfig config;
    private float baseFontSize;
    private bool hasBaseFontSize;

    internal void Initialize(TextMeshProUGUI target, AutopilotConfig settings)
    {
        text = target;
        config = settings;

        if (text != null)
        {
            baseFontSize = text.fontSize;
            hasBaseFontSize = baseFontSize > 0.01f;
        }
    }

    private void LateUpdate()
    {
        if (text == null || config == null)
        {
            return;
        }

        AutopilotController controller = Plugin.Controller;
        if (controller == null)
        {
            if (text.enabled)
            {
                text.enabled = false;
            }

            return;
        }

        bool visible = controller.IsHudVisible;
        if (text.enabled != visible)
        {
            text.enabled = visible;
        }

        if (!visible)
        {
            return;
        }

        string value = controller.GetHudText();
        if (text.text != value)
        {
            text.text = value;
        }

        Color color = GameHUD.HudColorSet.BaseColor;
        if (text.color != color)
        {
            text.color = color;
        }

        if (hasBaseFontSize)
        {
            float scale = Mathf.Max(0.01f, config.HudFontScale.Value);
            float size = baseFontSize * scale;
            if (Mathf.Abs(text.fontSize - size) > 0.01f)
            {
                text.fontSize = size;
            }
        }
    }
}
