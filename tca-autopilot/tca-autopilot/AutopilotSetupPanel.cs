using System;
using System.Reflection;
using Falcon.Game2;
using Falcon.Game2.Settings;
using Falcon.Game2.UI;
using Falcon.Game2.UI.HUD;
using Falcon.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace tca_autopilot;

internal static class AutopilotSetupPanel
{
    /// <summary>Root canvas object for the setup panel.</summary>
    private static GameObject root;

    /// <summary>Panel body that can be shown/hidden.</summary>
    private static GameObject panel;

    /// <summary>Backdrop image for the panel (gauge-style).</summary>
    private static Image panelBackdrop;

    /// <summary>Content root inside the panel.</summary>
    private static RectTransform contentRoot;

    /// <summary>Top title bar overlaid on the backdrop.</summary>
    private static RectTransform titleBar;

    /// <summary>Status text showing engagement and mode.</summary>
    private static TextMeshProUGUI statusText;

    /// <summary>Heading setpoint label.</summary>
    private static TextMeshProUGUI headingText;

    /// <summary>Heading setpoint value label.</summary>
    private static TextMeshProUGUI headingValueText;

    /// <summary>Altitude setpoint label.</summary>
    private static TextMeshProUGUI altitudeText;

    /// <summary>Altitude setpoint value label.</summary>
    private static TextMeshProUGUI altitudeValueText;

    /// <summary>Speed setpoint label.</summary>
    private static TextMeshProUGUI speedText;

    /// <summary>Speed setpoint value label.</summary>
    private static TextMeshProUGUI speedValueText;

    /// <summary>Text showing active nav destination.</summary>
    private static TextMeshProUGUI destinationText;

    /// <summary>Button label that toggles engage/disengage.</summary>
    private static TextMeshProUGUI engageButtonText;

    /// <summary>Background image for the engage/disengage button.</summary>
    private static Image engageButtonImage;

    /// <summary>Background image for the HDG mode button.</summary>
    private static Image modeHdgImage;

    /// <summary>Background image for the NAV mode button.</summary>
    private static Image modeNavImage;

    /// <summary>Background image for the ORBIT mode button.</summary>
    private static Image modeOrbitImage;

    /// <summary>Title label tinted with the game instrument accent color.</summary>
    private static TextMeshProUGUI titleText;

    /// <summary>Version label tinted with the game instrument accent color.</summary>
    private static TextMeshProUGUI versionText;

    /// <summary>Mode section label tinted with the game instrument accent color.</summary>
    private static TextMeshProUGUI modeSectionText;

    /// <summary>Setpoints section label tinted with the game instrument accent color.</summary>
    private static TextMeshProUGUI setpointsSectionText;

    /// <summary>Navigation section label tinted with the game instrument accent color.</summary>
    private static TextMeshProUGUI navigationSectionText;

    /// <summary>Control section label tinted with the game instrument accent color.</summary>
    private static TextMeshProUGUI controlSectionText;

    /// <summary>Bottom help text that also shows hover hints.</summary>
    private static TextMeshProUGUI helpText;

    /// <summary>Native button cloned as a visual/interaction template.</summary>
    private static Button templateButton;

    /// <summary>Native panel image cloned as a visual template.</summary>
    private static Image templatePanelImage;

    /// <summary>Default button background color captured from the native template.</summary>
    private static Color templateButtonColor = new Color(0.20f, 0.24f, 0.29f, 0.98f);

    private sealed class HoverHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>Hint text shown while the pointer hovers the target.</summary>
        public Func<string> Hint;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (helpText != null && Hint != null)
            {
                helpText.text = Hint();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (helpText != null)
            {
                helpText.text = GetDefaultHelp();
            }
        }
    }

    private sealed class StepScrollHandler : MonoBehaviour, IScrollHandler
    {
        /// <summary>Reads the current configured step value.</summary>
        public Func<float> GetValue;

        /// <summary>Writes the selected step value.</summary>
        public Action<float> SetValue;

        /// <summary>Minimum allowed step value.</summary>
        public float Min;

        /// <summary>Maximum allowed step value.</summary>
        public float Max;

        /// <summary>Hint text shown after changing the step.</summary>
        public Func<string> Hint;

        public void OnScroll(PointerEventData eventData)
        {
            if (GetValue == null || SetValue == null || eventData == null)
            {
                return;
            }

            float delta = eventData.scrollDelta.y;
            if (Mathf.Abs(delta) < 0.01f)
            {
                return;
            }

            float current = GetValue();
            float next = GetNextStepValue(current, delta > 0f, Min, Max);
            if (Mathf.Abs(next - current) < 0.001f)
            {
                return;
            }

            SetValue(next);
            if (helpText != null && Hint != null)
            {
                helpText.text = Hint();
            }
        }
    }

    internal static void Show()
    {
        EnsureBuilt();
        if (panel != null)
        {
            panel.SetActive(true);
            Refresh(Plugin.Controller);
        }
    }

    internal static void Hide()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    internal static void Destroy()
    {
        if (root != null)
        {
            UnityEngine.Object.Destroy(root);
        }

        root = null;
        panel = null;
        statusText = null;
        headingText = null;
        headingValueText = null;
        altitudeText = null;
        altitudeValueText = null;
        speedText = null;
        speedValueText = null;
        destinationText = null;
        engageButtonText = null;
        engageButtonImage = null;
        modeHdgImage = null;
        modeNavImage = null;
        modeOrbitImage = null;
        titleText = null;
        versionText = null;
        modeSectionText = null;
        setpointsSectionText = null;
        navigationSectionText = null;
        controlSectionText = null;
        helpText = null;
        panelBackdrop = null;
        contentRoot = null;
        titleBar = null;
        templateButton = null;
        templatePanelImage = null;
    }

    internal static void Refresh(AutopilotController controller)
    {
        if (controller == null || panel == null || !panel.activeSelf)
        {
            return;
        }

        Color accent = GetAccentColor();
        ApplyAccent(accent);
        ApplyHudLayout();

        if (statusText != null)
        {
            statusText.text = "STATUS  " + controller.GetStatusLine();
            statusText.color = controller.IsEngaged ? accent : new Color(0.75f, 0.78f, 0.82f, 1f);
        }

        ApplyValues(controller);

        if (destinationText != null)
        {
            string name = controller.DestinationName;
            destinationText.text = "DEST  " + (string.IsNullOrEmpty(name) ? "None" : name);
        }

        if (engageButtonText != null)
        {
            engageButtonText.text = controller.IsEngaged ? "DISENGAGE" : "ENGAGE";
        }

        if (engageButtonImage != null)
        {
            Color engageColor = controller.IsEngaged
                ? new Color(0.45f, 0.16f, 0.16f, 0.95f)
                : GetActiveButtonColor(accent);
            SetButtonChromeColor(engageButtonImage.gameObject, engageColor);
        }

        StyleModeButton(
            modeHdgImage,
            controller.IsEngaged && controller.Mode == AutopilotMode.Heading,
            accent
        );
        StyleModeButton(
            modeNavImage,
            controller.IsEngaged && controller.Mode == AutopilotMode.Nav,
            accent
        );
        StyleModeButton(
            modeOrbitImage,
            controller.IsEngaged && controller.Mode == AutopilotMode.Orbit,
            accent
        );
    }

    private static void EnsureBuilt()
    {
        if (root != null && panel != null)
        {
            EnsureEventSystem();
            return;
        }

        CaptureNativeTemplates();
        TextMeshProUGUI styleSource = FindStyleSource();
        Color accent = GetAccentColor();

        root = new GameObject("TCA_Autopilot_SetupPanel");
        UnityEngine.Object.DontDestroyOnLoad(root);

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;
        root.AddComponent<GraphicRaycaster>();

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        panel = CreatePanel(root.transform, accent);
        BuildContent(contentRoot != null ? contentRoot : panel.transform, styleSource, accent);
        ApplyHudLayout();
        EnsureEventSystem();
    }

    private static GameObject CreatePanel(Transform parent, Color accent)
    {
        GameObject go = new GameObject("Panel", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(780f, 580f);
        rect.anchoredPosition = Vector2.zero;

        GameObject backdropGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
        backdropGo.transform.SetParent(go.transform, false);
        RectTransform backdropRect = backdropGo.GetComponent<RectTransform>();
        backdropRect.anchorMin = Vector2.zero;
        backdropRect.anchorMax = Vector2.one;
        backdropRect.offsetMin = Vector2.zero;
        backdropRect.offsetMax = Vector2.zero;
        panelBackdrop = backdropGo.GetComponent<Image>();
        ApplyTemplatePanelImage(panelBackdrop, InstrumentBorder.Transparent);
        panelBackdrop.raycastTarget = true;

        GameObject contentGo = new GameObject(
            "ContentRoot",
            typeof(RectTransform),
            typeof(VerticalLayoutGroup)
        );
        contentGo.transform.SetParent(go.transform, false);
        contentRoot = contentGo.GetComponent<RectTransform>();
        contentRoot.anchorMin = Vector2.zero;
        contentRoot.anchorMax = Vector2.one;
        contentRoot.offsetMin = new Vector2(24f, 20f);
        contentRoot.offsetMax = new Vector2(-24f, -20f);

        VerticalLayoutGroup layout = contentGo.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, 0, 0);
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        return go;
    }

    private static void BuildContent(Transform parent, TextMeshProUGUI styleSource, Color accent)
    {
        CreateTitleBar(styleSource, Color.white);

        statusText = CreateLabel(
            parent,
            "STATUS  STANDBY",
            styleSource,
            22f,
            FontStyles.Bold,
            accent,
            TextAlignmentOptions.Center,
            30f
        );

        destinationText = CreateLabel(
            parent,
            "DEST  None",
            styleSource,
            17f,
            FontStyles.Normal,
            new Color(accent.r, accent.g, accent.b, 0.85f),
            TextAlignmentOptions.Center,
            24f
        );

        Transform rowValues = CreateRow(parent, 100f);
        rowValues.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;

        Transform colHdgInfo = CreateColumn(rowValues, TextAnchor.MiddleLeft);
        headingText = CreateLabel(
            colHdgInfo,
            "HDG",
            styleSource,
            24f,
            FontStyles.Bold,
            accent,
            TextAlignmentOptions.Midline,
            34f
        );
        headingValueText = CreateLabel(
            colHdgInfo,
            "000",
            styleSource,
            24f,
            FontStyles.Normal,
            accent,
            TextAlignmentOptions.Midline,
            34f
        );

        Transform colAltInfo = CreateColumn(rowValues, TextAnchor.MiddleCenter);
        altitudeText = CreateLabel(
            colAltInfo,
            "ALT",
            styleSource,
            24f,
            FontStyles.Bold,
            accent,
            TextAlignmentOptions.Midline,
            34f
        );
        altitudeValueText = CreateLabel(
            colAltInfo,
            "0",
            styleSource,
            24f,
            FontStyles.Normal,
            accent,
            TextAlignmentOptions.Midline,
            34f
        );

        Transform colSpdInfo = CreateColumn(rowValues, TextAnchor.MiddleRight);
        speedText = CreateLabel(
            colSpdInfo,
            "SPD",
            styleSource,
            24f,
            FontStyles.Bold,
            accent,
            TextAlignmentOptions.Midline,
            34f
        );
        speedValueText = CreateLabel(
            colSpdInfo,
            "0",
            styleSource,
            24f,
            FontStyles.Normal,
            accent,
            TextAlignmentOptions.Midline,
            34f
        );

        setpointsSectionText = CreateSectionLabel(parent, "SETPOINTS", styleSource, accent);
        Transform rowSet = CreateRow(parent, 100f);
        rowSet.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;

        Transform colHdg = CreateColumn(rowSet, TextAnchor.UpperLeft);
        CreateButton(
            colHdg,
            "HDG+",
            styleSource,
            () => Plugin.Controller?.UiAdjustHeading(Plugin.Settings.HeadingStepDeg.Value),
            () =>
                "Heading +"
                + StepLabel(Plugin.Settings.HeadingStepDeg.Value, "°")
                + " (scroll: step)",
            TextAlignmentOptions.Midline,
            () => Plugin.Settings.HeadingStepDeg.Value,
            value => Plugin.Settings.HeadingStepDeg.Value = value,
            1f,
            1000f
        );
        CreateButton(
            colHdg,
            "HDG-",
            styleSource,
            () => Plugin.Controller?.UiAdjustHeading(-Plugin.Settings.HeadingStepDeg.Value),
            () =>
                "Heading -"
                + StepLabel(Plugin.Settings.HeadingStepDeg.Value, "°")
                + " (scroll: step)",
            TextAlignmentOptions.Midline,
            () => Plugin.Settings.HeadingStepDeg.Value,
            value => Plugin.Settings.HeadingStepDeg.Value = value,
            1f,
            1000f
        );

        Transform colAlt = CreateColumn(rowSet, TextAnchor.UpperCenter);
        CreateButton(
            colAlt,
            "ALT+",
            styleSource,
            () => Plugin.Controller?.UiAdjustAltitude(Plugin.Settings.AltitudeStepFt.Value),
            () =>
                "Altitude +"
                + FormatAltitudeStep(Plugin.Settings.AltitudeStepFt.Value)
                + " (scroll: step)",
            TextAlignmentOptions.Midline,
            () => Plugin.Settings.AltitudeStepFt.Value,
            value => Plugin.Settings.AltitudeStepFt.Value = value,
            1f,
            1000f
        );
        CreateButton(
            colAlt,
            "ALT-",
            styleSource,
            () => Plugin.Controller?.UiAdjustAltitude(-Plugin.Settings.AltitudeStepFt.Value),
            () =>
                "Altitude -"
                + FormatAltitudeStep(Plugin.Settings.AltitudeStepFt.Value)
                + " (scroll: step)",
            TextAlignmentOptions.Midline,
            () => Plugin.Settings.AltitudeStepFt.Value,
            value => Plugin.Settings.AltitudeStepFt.Value = value,
            1f,
            1000f
        );

        Transform colSpd = CreateColumn(rowSet, TextAnchor.UpperRight);
        CreateButton(
            colSpd,
            "SPD+",
            styleSource,
            () => Plugin.Controller?.UiAdjustSpeed(Plugin.Settings.SpeedStepKt.Value),
            () =>
                "Speed +" + FormatSpeedStep(Plugin.Settings.SpeedStepKt.Value) + " (scroll: step)",
            TextAlignmentOptions.Midline,
            () => Plugin.Settings.SpeedStepKt.Value,
            value => Plugin.Settings.SpeedStepKt.Value = value,
            1f,
            1000f
        );
        CreateButton(
            colSpd,
            "SPD-",
            styleSource,
            () => Plugin.Controller?.UiAdjustSpeed(-Plugin.Settings.SpeedStepKt.Value),
            () =>
                "Speed -" + FormatSpeedStep(Plugin.Settings.SpeedStepKt.Value) + " (scroll: step)",
            TextAlignmentOptions.Midline,
            () => Plugin.Settings.SpeedStepKt.Value,
            value => Plugin.Settings.SpeedStepKt.Value = value,
            1f,
            1000f
        );

        modeSectionText = CreateSectionLabel(parent, "MODE", styleSource, accent);
        Transform rowMode = CreateRow(parent, 46f);
        modeHdgImage = CreateButton(
                rowMode,
                "HDG HOLD",
                styleSource,
                () => Plugin.Controller?.UiSelectMode(AutopilotMode.Heading),
                () => "Mode: Heading hold"
            )
            .GetComponent<Image>();
        modeNavImage = CreateButton(
                rowMode,
                "NAV",
                styleSource,
                () => Plugin.Controller?.UiSelectMode(AutopilotMode.Nav),
                () => "Mode: Navigate to destination"
            )
            .GetComponent<Image>();
        modeOrbitImage = CreateButton(
                rowMode,
                "ORBIT",
                styleSource,
                () => Plugin.Controller?.UiSelectMode(AutopilotMode.Orbit),
                () => "Mode: Orbit / loiter"
            )
            .GetComponent<Image>();

        navigationSectionText = CreateSectionLabel(parent, "NAVIGATION", styleSource, accent);
        Transform rowNavigation = CreateRow(parent, 48f);
        CreateButton(
            rowNavigation,
            "DIRECT TO",
            styleSource,
            () => Plugin.Controller?.UiDirectTo(),
            () => "Navigate to selected destination"
        );
        CreateButton(
            rowNavigation,
            "NEXT AIRFIELD",
            styleSource,
            () => Plugin.Controller?.UiNextAirfield(),
            () => "Cycle to next airfield"
        );
        CreateButton(
            rowNavigation,
            "SYNC",
            styleSource,
            () => Plugin.Controller?.UiSync(),
            () => "Sync setpoints to current flight state"
        );

        controlSectionText = CreateSectionLabel(parent, "CONTROL", styleSource, accent);
        Transform rowControl = CreateRow(parent, 48f);

        Button engageButton = CreateButton(
            rowControl,
            "ENGAGE",
            styleSource,
            () => Plugin.Controller?.UiToggleEngage(),
            () => "Engage or disengage autopilot"
        );
        engageButtonImage = engageButton.GetComponent<Image>();
        engageButtonText = engageButton.GetComponentInChildren<TextMeshProUGUI>();

        CreateButton(
            rowControl,
            "CLOSE",
            styleSource,
            () => Plugin.Controller?.CloseSetupPanel(),
            () =>
                "Close panel (" + KeyLabel(Plugin.Settings?.SetupPanelKey.Value, KeyCode.F11) + ")"
        );

        helpText = CreateLabel(
            parent,
            GetDefaultHelp(),
            styleSource,
            14f,
            FontStyles.Normal,
            new Color(accent.r, accent.g, accent.b, 0.75f),
            TextAlignmentOptions.Center,
            22f
        );
    }

    private static TextMeshProUGUI CreateSectionLabel(
        Transform parent,
        string text,
        TextMeshProUGUI styleSource,
        Color accent
    )
    {
        return CreateLabel(
            parent,
            text,
            styleSource,
            14f,
            FontStyles.Bold,
            new Color(accent.r, accent.g, accent.b, 0.9f),
            TextAlignmentOptions.Left,
            18f
        );
    }

    private static Transform CreateRow(Transform parent, float height)
    {
        GameObject go = new GameObject(
            "Row",
            typeof(RectTransform),
            typeof(HorizontalLayoutGroup),
            typeof(LayoutElement)
        );
        go.transform.SetParent(parent, false);

        HorizontalLayoutGroup layout = go.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        LayoutElement le = go.GetComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
        return go.transform;
    }

    private static Transform CreateColumn(Transform parent, TextAnchor alignment)
    {
        GameObject go = new GameObject(
            "Column",
            typeof(RectTransform),
            typeof(VerticalLayoutGroup),
            typeof(LayoutElement)
        );
        go.transform.SetParent(parent, false);

        VerticalLayoutGroup layout = go.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.childAlignment = alignment;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        LayoutElement le = go.GetComponent<LayoutElement>();
        le.flexibleWidth = 1f;
        return go.transform;
    }

    private static void CreateSpacer(Transform parent, float height)
    {
        GameObject go = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        LayoutElement le = go.GetComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
    }

    private static void CreateSpacerFlexible(Transform parent)
    {
        GameObject go = new GameObject("SpacerFlex", typeof(RectTransform), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        LayoutElement le = go.GetComponent<LayoutElement>();
        le.flexibleWidth = 1f;
    }

    private static void CreateTitleBar(TextMeshProUGUI styleSource, Color accent)
    {
        if (panel == null)
        {
            return;
        }

        GameObject go = new GameObject(
            "TitleBar",
            typeof(RectTransform),
            typeof(HorizontalLayoutGroup),
            typeof(LayoutElement)
        );
        go.transform.SetParent(panel.transform, false);
        go.transform.SetAsLastSibling(); // render over backdrop

        titleBar = go.GetComponent<RectTransform>();
        titleBar.anchorMin = new Vector2(0f, 1f);
        titleBar.anchorMax = new Vector2(1f, 1f);
        titleBar.pivot = new Vector2(0.5f, 1f);
        titleBar.anchoredPosition = new Vector2(0f, 2f);
        titleBar.sizeDelta = new Vector2(0f, 24f);

        HorizontalLayoutGroup layout = go.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, 0, 0);
        layout.spacing = 0f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        LayoutElement le = go.GetComponent<LayoutElement>();
        le.ignoreLayout = true;

        // Title + version centered together on the backdrop (native gauge title is centered).
        titleText = CreateLabel(
            go.transform,
            "AUTOPILOT",
            styleSource,
            16f,
            FontStyles.Bold,
            accent,
            TextAlignmentOptions.Center,
            24f
        );

        LayoutElement titleLe = titleText.GetComponent<LayoutElement>();
        titleLe.preferredWidth = 1f;
        titleLe.flexibleWidth = 0f;

        versionText = CreateLabel(
            go.transform,
            "v0.1.1 by niziul",
            styleSource,
            16f,
            FontStyles.Normal,
            new Color(accent.r, accent.g, accent.b, 0.85f),
            TextAlignmentOptions.Center,
            24f
        );

        LayoutElement versionLe = versionText.GetComponent<LayoutElement>();
        versionLe.preferredWidth = 1f;
        versionLe.flexibleWidth = 0f;
    }

    private static TextMeshProUGUI CreateLabel(
        Transform parent,
        string text,
        TextMeshProUGUI styleSource,
        float fontSize,
        FontStyles style,
        Color color,
        TextAlignmentOptions alignment,
        float preferredHeight
    )
    {
        GameObject go = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI),
            typeof(LayoutElement)
        );
        go.transform.SetParent(parent, false);

        TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
        ApplyStyle(label, styleSource);
        label.text = text;
        label.fontSize = fontSize;
        label.fontStyle = style;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;

        LayoutElement le = go.GetComponent<LayoutElement>();
        le.preferredHeight = preferredHeight;
        return label;
    }

    private static Button CreateButton(
        Transform parent,
        string text,
        TextMeshProUGUI styleSource,
        Action onClick,
        Func<string> hoverHint = null,
        TextAlignmentOptions labelAlignment = TextAlignmentOptions.Center,
        Func<float> getStepValue = null,
        Action<float> setStepValue = null,
        float stepMin = 1f,
        float stepMax = 1000f
    )
    {
        GameObject go;
        Button button;
        Image image;
        TextMeshProUGUI label;

        if (templateButton != null)
        {
            go = UnityEngine.Object.Instantiate(templateButton.gameObject, parent, false);
            go.name = "Button_" + text;
            button = go.GetComponent<Button>();
            image = go.GetComponent<Image>();
            label = go.GetComponentInChildren<TextMeshProUGUI>(true);

            if (button != null)
            {
                button.onClick = new Button.ButtonClickedEvent();
            }

            if (image != null)
            {
                templateButtonColor = GetButtonBaseColor(GetAccentColor());
                SetButtonChromeColor(go, templateButtonColor);
            }
        }
        else
        {
            go = new GameObject(
                "Button_" + text,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button),
                typeof(LayoutElement)
            );
            go.transform.SetParent(parent, false);
            image = go.GetComponent<Image>();
            templateButtonColor = GetButtonBaseColor(GetAccentColor());
            SetButtonChromeColor(go, templateButtonColor);
            button = go.GetComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            button.targetGraphic = image;

            GameObject labelGo = new GameObject(
                "Label",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI)
            );
            labelGo.transform.SetParent(go.transform, false);
            RectTransform labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 0f);
            labelRect.offsetMax = new Vector2(-8f, 0f);
            label = labelGo.GetComponent<TextMeshProUGUI>();
            ApplyStyle(label, styleSource);
        }

        LayoutElement le = go.GetComponent<LayoutElement>();
        if (le == null)
        {
            le = go.AddComponent<LayoutElement>();
        }
        le.preferredHeight = 46f;
        le.minHeight = 42f;
        le.minWidth = 96f;
        le.preferredWidth = 120f;
        le.flexibleWidth = 1f;

        if (button == null)
        {
            button = go.AddComponent<Button>();
        }
        if (button != null)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            if (image != null)
            {
                button.targetGraphic = image;
            }
        }
        button.onClick.AddListener(() => SafeInvoke(onClick));

        if (label != null)
        {
            label.text = text;
            label.alignment = labelAlignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;

            if (styleSource != null)
            {
                ApplyStyle(label, styleSource);
            }
            if (label.fontSize < 18f)
            {
                label.fontSize = 18f;
            }
            label.color = GetAccentColor();
        }

        if (hoverHint != null)
        {
            HoverHint hint = go.GetComponent<HoverHint>();
            if (hint == null)
            {
                hint = go.AddComponent<HoverHint>();
            }
            hint.Hint = hoverHint;
        }

        if (getStepValue != null && setStepValue != null)
        {
            StepScrollHandler scroll = go.GetComponent<StepScrollHandler>();
            if (scroll == null)
            {
                scroll = go.AddComponent<StepScrollHandler>();
            }
            scroll.GetValue = getStepValue;
            scroll.SetValue = setStepValue;
            scroll.Min = stepMin;
            scroll.Max = stepMax;
            scroll.Hint = hoverHint;
        }

        return button;
    }

    private static void StyleModeButton(Image image, bool active, Color accent)
    {
        if (image == null)
        {
            return;
        }

        SetButtonChromeColor(
            image.gameObject,
            active ? GetActiveButtonColor(accent) : GetButtonBaseColor(accent)
        );
    }

    private static void SetButtonChromeColor(GameObject buttonObject, Color color)
    {
        if (buttonObject == null)
        {
            return;
        }

        Image[] images = buttonObject.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image img = images[i];
            if (img == null || img.color.a <= 0.01f)
            {
                continue;
            }

            img.color = color;
        }
    }

    private static string GetDefaultHelp()
    {
        AutopilotConfig config = Plugin.Settings;
        return KeyLabel(config?.SetupPanelKey.Value, KeyCode.F11)
            + " close  •  "
            + KeyLabel(config?.ToggleKey.Value, KeyCode.F6)
            + " toggle  •  "
            + KeyLabel(config?.CycleModeKey.Value, KeyCode.F7)
            + " mode  •  "
            + KeyLabel(config?.SyncKey.Value, KeyCode.F8)
            + " sync";
    }

    private static string KeyLabel(KeyCode? key, KeyCode fallback)
    {
        return (key ?? fallback).ToString();
    }

    private static void ApplyHudLayout()
    {
        if (panel == null)
        {
            return;
        }

        RectTransform rect = panel.GetComponent<RectTransform>();
        if (rect == null)
        {
            return;
        }

        HudSettings hud = null;
        try
        {
            hud = GameSettings.Hud;
        }
        catch
        {
            // Best-effort.
        }

        float scale = 1f;
        HudAspectRatio aspect = HudAspectRatio.SixteenByNine;
        HudStyle style = HudStyle.Fixed;
        InstrumentBorder border = InstrumentBorder.Transparent;

        if (hud != null)
        {
            scale = Mathf.Clamp(hud.Scale, 0.5f, 1.5f);
            aspect = hud.AspectRatio;
            style = hud.PositionStyle;
            border = hud.BorderStyle;
        }

        Vector2 size = GetPanelBaseSize(aspect, border);
        rect.sizeDelta = size;
        rect.localScale = new Vector3(scale, scale, 1f);

        // HUD style: "Fixed" behaves like a centered fixed panel; "HMD" biases up a bit.
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = style == HudStyle.HMD ? new Vector2(0f, 120f) : Vector2.zero;

        ApplyBorder(border);
    }

    private static Vector2 GetPanelBaseSize(HudAspectRatio aspect, InstrumentBorder border)
    {
        Vector2 size = aspect switch
        {
            HudAspectRatio.FourByThree => new Vector2(700f, 580f),
            HudAspectRatio.ScreenEdge => new Vector2(860f, 560f),
            _ => new Vector2(780f, 580f),
        };

        // Native gauge grows when bordered; preserve aspect width.
        if (border == InstrumentBorder.Borders)
        {
            size.y += 40f;
        }

        return size;
    }

    private static void ApplyBorder(InstrumentBorder border)
    {
        // Mirror native GameHUDGauge.SetBorder behavior (visibility/padding/size semantics).
        if (panel != null)
        {
            RectTransform rect = panel.GetComponent<RectTransform>();
            if (rect != null)
            {
                HudAspectRatio aspect = HudAspectRatio.SixteenByNine;
                try
                {
                    if (GameSettings.Hud != null)
                    {
                        aspect = GameSettings.Hud.AspectRatio;
                    }
                }
                catch
                {
                    // Best-effort.
                }

                rect.sizeDelta = GetPanelBaseSize(aspect, border);
            }
        }

        if (panelBackdrop != null)
        {
            panelBackdrop.enabled = true;
            ApplyTemplatePanelImage(panelBackdrop, border);
        }

        // Native gauge uses backdrop sprite/material + color by border mode (no Outline effect).

        if (contentRoot != null)
        {
            switch (border)
            {
                case InstrumentBorder.Clear:
                case InstrumentBorder.Transparent:
                    contentRoot.offsetMin = new Vector2(24f, 20f);
                    contentRoot.offsetMax = new Vector2(-24f, -20f);
                    break;
                default:
                    // Borders: inset content like native gauge.
                    contentRoot.offsetMin = new Vector2(44f, 40f);
                    contentRoot.offsetMax = new Vector2(-44f, -40f);
                    break;
            }
        }

        // Native gauges hide title in Clear/Transparent and show it in Borders.
        bool showTitle = border == InstrumentBorder.Borders;
        if (titleBar != null)
        {
            titleBar.gameObject.SetActive(showTitle);
            // Put title in the top backdrop border strip (centered), not below it.
            titleBar.anchoredPosition = new Vector2(0f, 2f);
            titleBar.sizeDelta = new Vector2(0f, 24f);
        }
        if (titleText != null)
            titleText.enabled = showTitle;
        if (versionText != null)
            versionText.enabled = showTitle;
    }

    private static void ApplyAccent(Color accent)
    {
        // Native gauge border is driven by backdrop sprite/material + border color mode.

        if (headingText != null)
            headingText.color = accent;
        if (headingValueText != null)
            headingValueText.color = accent;
        if (altitudeText != null)
            altitudeText.color = accent;
        if (altitudeValueText != null)
            altitudeValueText.color = accent;
        if (speedText != null)
            speedText.color = accent;
        if (speedValueText != null)
            speedValueText.color = accent;

        if (destinationText != null)
        {
            destinationText.color = new Color(accent.r, accent.g, accent.b, 0.85f);
        }

        if (helpText != null)
        {
            helpText.color = new Color(accent.r, accent.g, accent.b, 0.75f);
        }

        SetSectionAccent(modeSectionText, accent);
        SetSectionAccent(setpointsSectionText, accent);
        SetSectionAccent(navigationSectionText, accent);
        SetSectionAccent(controlSectionText, accent);
        ApplyAccentToButtons(accent);
    }

    private static void ApplyAccentToButtons(Color accent)
    {
        if (panel == null)
        {
            return;
        }

        templateButtonColor = GetButtonBaseColor(accent);
        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button == null)
            {
                continue;
            }

            Image img = button.GetComponent<Image>();
            if (
                img != null
                && img != engageButtonImage
                && img != modeHdgImage
                && img != modeNavImage
                && img != modeOrbitImage
            )
            {
                SetButtonChromeColor(button.gameObject, templateButtonColor);
            }

            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.color = accent;
            }
        }
    }

    private static void SetSectionAccent(TextMeshProUGUI label, Color accent)
    {
        if (label != null)
        {
            label.color = new Color(accent.r, accent.g, accent.b, 0.9f);
        }
    }

    private static void ApplyStyle(TextMeshProUGUI target, TextMeshProUGUI source)
    {
        if (target == null || source == null)
        {
            return;
        }

        if (source.font != null)
        {
            target.font = source.font;
        }

        if (source.fontSharedMaterial != null)
        {
            target.fontSharedMaterial = source.fontSharedMaterial;
        }
    }

    private static TextMeshProUGUI FindStyleSource()
    {
        try
        {
            if (templateButton != null)
            {
                TextMeshProUGUI label = templateButton.GetComponentInChildren<TextMeshProUGUI>(
                    true
                );
                if (label != null && label.font != null)
                {
                    return label;
                }
            }

            FlightGame game = FlightGame.Instance;
            if (game != null)
            {
                TextMeshProUGUI label = FindText(game.RearmRefuel);
                if (label == null)
                {
                    label = FindText(game.PauseMenu);
                }
                if (label != null)
                {
                    return label;
                }
            }

            TextMeshProUGUI[] texts = UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>(
                FindObjectsSortMode.None
            );
            for (int i = 0; i < texts.Length; i++)
            {
                TextMeshProUGUI text = texts[i];
                if (text != null && text.font != null)
                {
                    return text;
                }
            }
        }
        catch
        {
            // Best-effort style clone only.
        }

        return null;
    }

    private static TextMeshProUGUI FindText(Component root)
    {
        if (root == null)
        {
            return null;
        }

        TextMeshProUGUI[] texts = root.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].font != null)
            {
                return texts[i];
            }
        }

        return null;
    }

    private static void CaptureNativeTemplates()
    {
        if (templateButton != null && templatePanelImage != null)
        {
            return;
        }

        try
        {
            FlightGame game = FlightGame.Instance;
            if (game == null)
            {
                // Still try HUD gauge prefab/template even outside FlightGame.
                CaptureHudGaugeTemplate();
                return;
            }

            if (templateButton == null)
            {
                templateButton = FindTemplateButton(game.RearmRefuel);
                if (templateButton == null)
                {
                    templateButton = FindTemplateButton(game.PauseMenu);
                }
            }

            if (templatePanelImage == null)
            {
                CaptureHudGaugeTemplate();
            }

            if (templatePanelImage == null)
            {
                SettingsMenu settingsMenu = UnityEngine.Object.FindFirstObjectByType<SettingsMenu>(
                    FindObjectsInactive.Include
                );
                templatePanelImage = FindTemplatePanelImage(settingsMenu);

                if (templatePanelImage == null)
                {
                    ModalConfirmDialog confirm =
                        UnityEngine.Object.FindFirstObjectByType<ModalConfirmDialog>(
                            FindObjectsInactive.Include
                        );

                    templatePanelImage = FindTemplatePanelImage(confirm);
                }
                if (templatePanelImage == null)
                {
                    templatePanelImage = FindTemplatePanelImage(game.RearmRefuel);
                }
                if (templatePanelImage == null)
                {
                    templatePanelImage = FindTemplatePanelImage(game.PauseMenu);
                }
            }
        }
        catch
        {
            // Best-effort native style capture only.
        }
    }

    private static void CaptureHudGaugeTemplate()
    {
        if (templatePanelImage != null)
        {
            return;
        }

        try
        {
            GameHUDGauge[] gauges = UnityEngine.Object.FindObjectsByType<GameHUDGauge>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );
            for (int i = 0; i < gauges.Length; i++)
            {
                Image backdrop = GetGaugeBackdrop(gauges[i]);
                if (backdrop != null)
                {
                    templatePanelImage = backdrop;
                    return;
                }
            }
        }
        catch
        {
            // Best-effort only.
        }
    }

    private static Image GetGaugeBackdrop(GameHUDGauge gauge)
    {
        if (gauge == null)
        {
            return null;
        }

        try
        {
            FieldInfo field = typeof(GameHUDGauge).GetField(
                "Backdrop",
                BindingFlags.Instance | BindingFlags.NonPublic
            );
            if (field != null)
            {
                return field.GetValue(gauge) as Image;
            }
        }
        catch
        {
            // Fall back to heuristic.
        }

        return FindTemplatePanelImage(gauge);
    }

    private static Button FindTemplateButton(Component root)
    {
        if (root == null)
        {
            return null;
        }

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button b = buttons[i];
            if (b == null || b.GetComponentInChildren<TextMeshProUGUI>(true) == null)
            {
                continue;
            }

            return b;
        }

        return null;
    }

    private static Image FindTemplatePanelImage(Component root)
    {
        if (root == null)
        {
            return null;
        }

        Image[] images = root.GetComponentsInChildren<Image>(true);
        Image bestNamed = null;
        Image bestSprite = null;
        Image bestAny = null;
        float bestNamedArea = 0f;
        float bestSpriteArea = 0f;
        float bestAnyArea = 0f;

        for (int i = 0; i < images.Length; i++)
        {
            Image img = images[i];
            if (img == null || img.GetComponent<Button>() != null)
            {
                continue;
            }

            RectTransform rt = img.rectTransform;
            float area = 0f;
            if (rt != null)
            {
                Vector2 size = rt.rect.size;
                area = Mathf.Abs(size.x * size.y);
            }

            // Skip likely full-screen dimmers/overlays.
            if (area > 900000f && img.sprite == null)
            {
                continue;
            }

            if (area >= bestAnyArea)
            {
                bestAny = img;
                bestAnyArea = area;
            }

            if (img.sprite != null && area >= bestSpriteArea)
            {
                bestSprite = img;
                bestSpriteArea = area;
            }

            string name =
                img.gameObject != null ? img.gameObject.name.ToLowerInvariant() : string.Empty;
            bool named =
                name.Contains("panel")
                || name.Contains("background")
                || name.Contains("window")
                || name.Contains("dialog")
                || name.Contains("frame")
                || name.Contains("box");
            if (named && area >= bestNamedArea)
            {
                bestNamed = img;
                bestNamedArea = area;
            }
        }

        return bestNamed ?? bestSprite ?? bestAny;
    }

    private static void ApplyTemplatePanelImage(Image target, InstrumentBorder border)
    {
        if (target == null)
        {
            return;
        }

        // Match native GameHUDGauge.SetBorder colors exactly.
        Color borderColor = border switch
        {
            InstrumentBorder.Clear => new Color(0f, 0f, 0f, 0.5f),
            InstrumentBorder.Transparent => new Color(0f, 0f, 0f, 0.6f),
            _ => new Color(1f, 1f, 1f, 1f),
        };

        if (templatePanelImage == null)
        {
            target.sprite = null;
            target.type = Image.Type.Simple;
            target.material = null;
            target.raycastTarget = true;
            target.color = borderColor;
            return;
        }

        // Prefer actual HUD gauge backdrop (prefab instance) for native look.
        target.sprite = templatePanelImage.sprite;
        target.type = templatePanelImage.type;
        target.material = templatePanelImage.material;
        target.raycastTarget = true;
        target.color = borderColor;
    }

    private static void EnsureEventSystem()
    {
        try
        {
            if (EventSystem.current != null)
            {
                return;
            }

            EventSystem existing = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (existing != null)
            {
                return;
            }
        }
        catch
        {
            // If lookup fails, do not create a duplicate blindly.
        }
    }

    private static void SafeInvoke(Action action)
    {
        try
        {
            action?.Invoke();
            Refresh(Plugin.Controller);
        }
        catch (Exception exception)
        {
            Plugin.Log?.LogError("Autopilot setup panel action failed: " + exception);
        }
    }

    private static Color GetButtonBaseColor(Color accent)
    {
        return new Color(accent.r * 0.18f, accent.g * 0.18f, accent.b * 0.18f, 0.85f);
    }

    private static Color GetActiveButtonColor(Color accent)
    {
        return new Color(accent.r * 0.40f, accent.g * 0.40f, accent.b * 0.40f, 0.95f);
    }

    private static Color GetAccentColor()
    {
        try
        {
            Color c = GameHUD.InstrumentColorSet.BaseColor;
            if (c.a > 0.01f)
            {
                c.a = 1f;
                return c;
            }
        }
        catch
        {
            // Fallback below.
        }

        return new Color(0.35f, 0.85f, 0.45f, 1f);
    }

    private static void ApplyValues(AutopilotController controller)
    {
        HudUnits units = GetHudUnits();
        int altitude = Mathf.RoundToInt(controller.AltitudeFt);
        int speed = Mathf.RoundToInt(controller.SpeedKt);

        if (units == HudUnits.Metric)
        {
            altitude = Mathf.RoundToInt(controller.AltitudeFt * 0.3048f);
            speed = Mathf.RoundToInt(controller.SpeedKt * 1.852f);
        }

        if (headingValueText != null)
            headingValueText.text = FormatHeading(controller.HeadingDeg);
        if (altitudeValueText != null)
            altitudeValueText.text = altitude.ToString();
        if (speedValueText != null)
            speedValueText.text = speed.ToString();
    }

    private static HudUnits GetHudUnits()
    {
        try
        {
            return GameSettings.Hud != null ? GameSettings.Hud.Units : HudUnits.Imperial;
        }
        catch
        {
            return HudUnits.Imperial;
        }
    }

    private static float GetNextStepValue(float current, bool increase, float min, float max)
    {
        int[] steps = { 1, 5, 10, 100, 1000 };
        float clampedCurrent = Mathf.Clamp(Mathf.Round(current), min, max);

        int index = -1;
        for (int i = 0; i < steps.Length; i++)
        {
            if (steps[i] < min || steps[i] > max)
            {
                continue;
            }

            if (
                index < 0
                || Mathf.Abs(steps[i] - clampedCurrent) < Mathf.Abs(steps[index] - clampedCurrent)
            )
            {
                index = i;
            }
        }

        if (index < 0)
        {
            return Mathf.Clamp(clampedCurrent, min, max);
        }

        if (Mathf.Abs(steps[index] - clampedCurrent) > 0.01f)
        {
            if (increase)
            {
                for (int i = 0; i < steps.Length; i++)
                {
                    if (steps[i] >= min && steps[i] <= max && steps[i] > clampedCurrent)
                    {
                        return steps[i];
                    }
                }
                return steps[index];
            }

            for (int i = steps.Length - 1; i >= 0; i--)
            {
                if (steps[i] >= min && steps[i] <= max && steps[i] < clampedCurrent)
                {
                    return steps[i];
                }
            }
            return steps[index];
        }

        do
        {
            index += increase ? 1 : -1;
        } while (index >= 0 && index < steps.Length && (steps[index] < min || steps[index] > max));

        if (index < 0 || index >= steps.Length)
        {
            return steps[Mathf.Clamp(index, 0, steps.Length - 1)];
        }

        return steps[index];
    }

    private static string FormatAltitudeStep(float feet)
    {
        HudUnits units = GetHudUnits();
        if (units == HudUnits.Metric)
        {
            return " " + Mathf.RoundToInt(feet * 0.3048f) + " m";
        }

        return " " + Mathf.RoundToInt(feet) + " ft";
    }

    private static string FormatSpeedStep(float knots)
    {
        HudUnits units = GetHudUnits();
        if (units == HudUnits.Metric)
        {
            return " " + Mathf.RoundToInt(knots * 1.852f) + " km/h";
        }

        return " " + Mathf.RoundToInt(knots) + " kt";
    }

    private static string StepLabel(float value, string unit)
    {
        return " " + Mathf.RoundToInt(value) + unit;
    }

    private static string FormatHeading(float heading)
    {
        int rounded = Mathf.RoundToInt(Mathf.Repeat(heading, 360f)) % 360;
        return rounded.ToString("000");
    }
}
