using System;
using System.Reflection;
using Falcon.Game2.UI.HUD;
using TMPro;
using UnityEngine;

namespace tca_autopilot;

internal static class GameHudPatches
{
    /// <summary>
    /// Name assigned to the cloned HUD text object so it can be found and reused.
    /// </summary>
    private const string WidgetName = "TCA_Autopilot_HudText";

    private static readonly string[] SourceFieldNames =
    {
        "Brake",
        "Gear",
        "Flaps",
        "AirspeedMode",
    };

    internal static void Postfix(GameHUD __instance)
    {
        AutopilotConfig config = Plugin.Settings;
        if (__instance == null || config == null || !config.UseNativeHud.Value)
        {
            return;
        }

        try
        {
            TextMeshProUGUI source = FindSource(__instance);
            if (source == null)
            {
                Plugin.Log?.LogWarning(
                    "No suitable native HUD text was found; autopilot HUD annunciator is disabled."
                );
                return;
            }

            CreateWidget(source, config);
        }
        catch (Exception exception)
        {
            Plugin.Log?.LogError("Failed to create the autopilot HUD annunciator: " + exception);
        }
    }

    private static TextMeshProUGUI FindSource(GameHUD hud)
    {
        Type hudType = typeof(GameHUD);

        for (int i = 0; i < SourceFieldNames.Length; i++)
        {
            FieldInfo field = hudType.GetField(
                SourceFieldNames[i],
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
            );

            if (field == null || !typeof(TextMeshProUGUI).IsAssignableFrom(field.FieldType))
            {
                continue;
            }

            var text = field.GetValue(hud) as TextMeshProUGUI;
            if (text != null)
            {
                return text;
            }
        }

        return null;
    }

    private static void CreateWidget(TextMeshProUGUI source, AutopilotConfig config)
    {
        Transform parent = source.transform.parent;
        if (parent == null)
        {
            return;
        }

        if (parent.Find(WidgetName) != null)
        {
            return;
        }

        TextMeshProUGUI clone = UnityEngine.Object.Instantiate(source, parent);
        clone.name = WidgetName;
        clone.gameObject.SetActive(true);
        clone.enabled = true;
        clone.text = string.Empty;
        clone.richText = true;
        clone.textWrappingMode = TextWrappingModes.NoWrap;
        clone.overflowMode = TextOverflowModes.Overflow;
        clone.raycastTarget = false;

        RectTransform sourceRect = source.rectTransform;
        RectTransform cloneRect = clone.rectTransform;
        cloneRect.localPosition =
            sourceRect.localPosition
            + new Vector3(config.HudOffsetX.Value, config.HudOffsetY.Value, 0f);

        clone.transform.SetSiblingIndex(source.transform.GetSiblingIndex() + 1);

        AutopilotHudWidget widget = clone.gameObject.AddComponent<AutopilotHudWidget>();
        widget.Initialize(clone, config);

        Plugin.Log?.LogInfo("Created autopilot HUD annunciator from " + source.name + ".");
    }
}
