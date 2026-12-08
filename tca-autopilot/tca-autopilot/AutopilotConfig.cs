using BepInEx.Configuration;
using UnityEngine;

namespace tca_autopilot;

internal sealed class AutopilotConfig
{
    /// <summary>
    /// Master switch for the autopilot.
    /// </summary>
    public readonly ConfigEntry<bool> Enabled;

    /// <summary>
    /// Default mode when the autopilot is engaged: Heading, Nav, or Orbit.
    /// </summary>
    public readonly ConfigEntry<AutopilotMode> DefaultMode;

    /// <summary>
    /// Clone a native TCA HUD text element for the autopilot annunciator.
    /// </summary>
    public readonly ConfigEntry<bool> UseNativeHud;

    /// <summary>
    /// Hold indicated airspeed. Disable to hold true airspeed.
    /// </summary>
    public readonly ConfigEntry<bool> UseIndicatedSpeed;

    /// <summary>
    /// Let the autopilot control throttle to hold the speed setpoint.
    /// </summary>
    public readonly ConfigEntry<bool> AutoThrottle;

    /// <summary>
    /// Allow the autopilot to use afterburner to reach the speed setpoint.
    /// </summary>
    public readonly ConfigEntry<bool> AllowAfterburner;

    /// <summary>
    /// Log autopilot state and control output once per second. Use this to diagnose flight behaviour.
    /// </summary>
    public readonly ConfigEntry<bool> VerboseLogging;

    /// <summary>
    /// Key for toggling the autopilot on/off.
    /// </summary>
    public readonly ConfigEntry<KeyCode> ToggleKey;

    /// <summary>
    /// Key to cycle between Heading, Nav, and Orbit modes.
    /// </summary>
    public readonly ConfigEntry<KeyCode> CycleModeKey;

    /// <summary>
    /// Key to sync setpoints with current heading/altitude/speed.
    /// </summary>
    public readonly ConfigEntry<KeyCode> SyncKey;

    /// <summary>
    /// Key to turn the heading setpoint left.
    /// </summary>
    public readonly ConfigEntry<KeyCode> HeadingLeftKey;

    /// <summary>
    /// Key to turn the heading setpoint right.
    /// </summary>
    public readonly ConfigEntry<KeyCode> HeadingRightKey;

    /// <summary>
    /// Key to raise the altitude setpoint.
    /// </summary>
    public readonly ConfigEntry<KeyCode> AltitudeUpKey;

    /// <summary>
    /// Key to raise or lower the altitude setpoint.
    /// </summary>
    public readonly ConfigEntry<KeyCode> AltitudeDownKey;

    /// <summary>
    /// Key to raise the speed setpoint.
    /// </summary>
    public readonly ConfigEntry<KeyCode> SpeedUpKey;

    /// <summary>
    /// Key to lower the speed setpoint.
    /// </summary>
    public readonly ConfigEntry<KeyCode> SpeedDownKey;

    /// <summary>
    /// Key to fly to a locked radar target or the nearest friendly airfield.
    /// </summary>
    public readonly ConfigEntry<KeyCode> DirectToKey;

    /// <summary>
    /// Key to cycle to the next friendly airfield.
    /// </summary>
    public readonly ConfigEntry<KeyCode> NextAirfieldKey;

    /// <summary>
    /// Key to open or close the paused mouse-only autopilot setup panel.
    /// </summary>
    public readonly ConfigEntry<KeyCode> SetupPanelKey;

    /// <summary>
    /// Heading change per key press, in degrees.
    /// </summary>
    public readonly ConfigEntry<float> HeadingStepDeg;

    /// <summary>
    /// Altitude change per key press, in feet.
    /// </summary>
    public readonly ConfigEntry<float> AltitudeStepFt;

    /// <summary>
    /// Speed change per key press, in knots.
    /// </summary>
    public readonly ConfigEntry<float> SpeedStepKt;

    /// <summary>
    /// How quickly the commanded heading slews toward the selected heading, in lerp rate per second.
    /// </summary>
    public readonly ConfigEntry<float> HeadingLerpRate;

    /// <summary>
    /// How quickly the commanded speed slews toward the selected speed, in lerp rate per second.
    /// </summary>
    public readonly ConfigEntry<float> SpeedLerpRate;

    /// <summary>
    /// Maximum pitch command passed to the native control law.
    /// </summary>
    public readonly ConfigEntry<float> MaxPitchPower;

    /// <summary>
    /// Maximum roll command applied by the autopilot.
    /// </summary>
    public readonly ConfigEntry<float> MaxRollPower;

    /// <summary>
    /// Extra yaw multiplier at low speed during direction changes. Roll is reduced at low speed.
    /// </summary>
    public readonly ConfigEntry<float> LowSpeedYawBoost;

    /// <summary>
    /// Distance at which a nav destination counts as reached, in meters.
    /// </summary>
    public readonly ConfigEntry<float> NavCaptureRadiusM;

    /// <summary>
    /// Horizontal offset of the cloned HUD annunciator.
    /// </summary>
    public readonly ConfigEntry<float> HudOffsetX;

    /// <summary>
    /// Vertical offset of the cloned HUD annunciator.
    /// </summary>
    public readonly ConfigEntry<float> HudOffsetY;

    /// <summary>
    /// Scale applied to the cloned HUD annunciator font.
    /// </summary>
    public readonly ConfigEntry<float> HudFontScale;

    /// <summary>
    /// Minimum altitude above ground for engaging and staying engaged, in feet.
    /// </summary>
    public readonly ConfigEntry<float> MinEngageAglFt;

    /// <summary>
    /// Determines if the autopilot will disengage when the pilot moves the stick.
    /// </summary>
    public readonly ConfigEntry<bool> DisengageOnPilotInput;

    /// <summary>
    /// Minimum stick travel that counts as pilot input, in feet.
    /// </summary>
    public readonly ConfigEntry<float> PilotInputDeadzone;

    /// <summary>
    /// Minimum speed above stall used for the speed setpoint, in knots.
    /// </summary>
    public readonly ConfigEntry<float> StallMarginKt;

    /// <summary>
    /// Lowest altitude setpoint, in feet MSL.
    /// </summary>
    public readonly ConfigEntry<float> MinAltitudeFt;

    /// <summary>
    /// Highest altitude setpoint, in feet MSL.
    /// </summary>
    public readonly ConfigEntry<float> MaxAltitudeFt;

    /// <summary>
    /// Minimum speed setpoint, in knots.
    /// </summary>
    public readonly ConfigEntry<float> MinSpeedKt;

    /// <summary>
    /// Maximum speed setpoint, in knots.
    /// </summary>
    public readonly ConfigEntry<float> MaxSpeedKt;

    /// <summary>
    /// overspeed dis engage margin above MaxSpeedKt, in knots.
    /// </summary>
    public readonly ConfigEntry<float> OverspeedMarginKt;

    public AutopilotConfig(ConfigFile config)
    {
        Enabled = config.Bind("General", "Enabled", true, "Master switch for the autopilot.");

        DefaultMode = config.Bind(
            "General",
            "DefaultMode",
            AutopilotMode.Heading,
            "Mode selected when the autopilot is engaged: Heading, Nav, or Orbit."
        );

        UseNativeHud = config.Bind(
            "General",
            "UseNativeHud",
            true,
            "Clone a native TCA HUD text element for the autopilot annunciator."
        );

        UseIndicatedSpeed = config.Bind(
            "General",
            "UseIndicatedSpeed",
            true,
            "Hold indicated airspeed. Disable to hold true airspeed."
        );

        AutoThrottle = config.Bind(
            "General",
            "AutoThrottle",
            false,
            "Let the autopilot control throttle to hold the speed setpoint. When disabled, the player keeps throttle control."
        );

        AllowAfterburner = config.Bind(
            "General",
            "AllowAfterburner",
            false,
            "Allow the autopilot to use afterburner to reach the speed setpoint (requires AutoThrottle)."
        );

        VerboseLogging = config.Bind(
            "General",
            "VerboseLogging",
            false,
            "Log autopilot state and control output once per second. Use this to diagnose flight behaviour."
        );

        ToggleKey = config.Bind("Keys", "Toggle", KeyCode.F6, "Toggle the autopilot on or off.");
        CycleModeKey = config.Bind(
            "Keys",
            "CycleMode",
            KeyCode.F7,
            "Cycle Heading, Nav, and Orbit modes."
        );
        SyncKey = config.Bind(
            "Keys",
            "Sync",
            KeyCode.F8,
            "Sync setpoints to current heading, altitude, and speed."
        );
        HeadingLeftKey = config.Bind(
            "Keys",
            "HeadingLeft",
            KeyCode.LeftBracket,
            "Turn the heading setpoint left."
        );
        HeadingRightKey = config.Bind(
            "Keys",
            "HeadingRight",
            KeyCode.RightBracket,
            "Turn the heading setpoint right."
        );
        AltitudeUpKey = config.Bind(
            "Keys",
            "AltitudeUp",
            KeyCode.PageUp,
            "Raise the altitude setpoint."
        );
        AltitudeDownKey = config.Bind(
            "Keys",
            "AltitudeDown",
            KeyCode.PageDown,
            "Lower the altitude setpoint."
        );
        SpeedUpKey = config.Bind("Keys", "SpeedUp", KeyCode.Home, "Raise the speed setpoint.");
        SpeedDownKey = config.Bind("Keys", "SpeedDown", KeyCode.End, "Lower the speed setpoint.");
        DirectToKey = config.Bind(
            "Keys",
            "DirectTo",
            KeyCode.F9,
            "Fly to the locked radar target or the nearest friendly airfield."
        );
        NextAirfieldKey = config.Bind(
            "Keys",
            "NextAirfield",
            KeyCode.F10,
            "Cycle to the next friendly airfield."
        );
        SetupPanelKey = config.Bind(
            "Keys",
            "SetupPanel",
            KeyCode.F11,
            "Open or close the paused mouse-only autopilot setup panel."
        );

        HeadingStepDeg = config.Bind(
            "Autopilot",
            "HeadingStepDeg",
            1f,
            "Heading change per key press, in degrees."
        );
        AltitudeStepFt = config.Bind(
            "Autopilot",
            "AltitudeStepFt",
            1000f,
            "Altitude change per key press, in feet."
        );
        SpeedStepKt = config.Bind(
            "Autopilot",
            "SpeedStepKt",
            10f,
            "Speed change per key press, in knots."
        );
        HeadingLerpRate = config.Bind(
            "Autopilot",
            "HeadingLerpRate",
            1f,
            "How quickly the commanded heading moves toward the selected heading. Higher is faster."
        );
        SpeedLerpRate = config.Bind(
            "Autopilot",
            "SpeedLerpRate",
            0.5f,
            "How quickly the commanded speed moves toward the selected speed. Higher is faster."
        );
        MaxPitchPower = config.Bind(
            "Autopilot",
            "MaxPitchPower",
            0.8f,
            "Maximum pitch command passed to the native control law."
        );
        MaxRollPower = config.Bind(
            "Autopilot",
            "MaxRollPower",
            0.6f,
            "Maximum roll command applied by the autopilot. Lower values make direction changes smoother."
        );
        LowSpeedYawBoost = config.Bind(
            "Autopilot",
            "LowSpeedYawBoost",
            3.6f,
            "Yaw multiplier at low speed during direction changes. Higher values use more yaw and less roll when slow."
        );
        NavCaptureRadiusM = config.Bind(
            "Autopilot",
            "NavCaptureRadiusM",
            2000f,
            "Distance at which a nav destination counts as reached, in meters."
        );

        HudOffsetX = config.Bind(
            "Hud",
            "OffsetX",
            0f,
            "Horizontal offset of the cloned HUD annunciator."
        );
        HudOffsetY = config.Bind(
            "Hud",
            "OffsetY",
            -28f,
            "Vertical offset of the cloned HUD annunciator."
        );
        HudFontScale = config.Bind(
            "Hud",
            "FontScale",
            1f,
            "Scale applied to the cloned HUD annunciator font."
        );

        MinEngageAglFt = config.Bind(
            "Safety",
            "MinEngageAglFt",
            300f,
            "Minimum height above ground for engaging and staying engaged, in feet."
        );
        DisengageOnPilotInput = config.Bind(
            "Safety",
            "DisengageOnPilotInput",
            true,
            "Disengage when the pilot moves the stick."
        );
        PilotInputDeadzone = config.Bind(
            "Safety",
            "PilotInputDeadzone",
            0.15f,
            "Stick travel that counts as pilot input."
        );
        StallMarginKt = config.Bind(
            "Safety",
            "StallMarginKt",
            20f,
            "Minimum speed above stall used for the speed setpoint, in knots."
        );
        MinAltitudeFt = config.Bind(
            "Safety",
            "MinAltitudeFt",
            100f,
            "Lowest altitude setpoint, in feet MSL."
        );
        MaxAltitudeFt = config.Bind(
            "Safety",
            "MaxAltitudeFt",
            60000f,
            "Highest altitude setpoint, in feet MSL."
        );
        MinSpeedKt = config.Bind("Safety", "MinSpeedKt", 120f, "Lowest speed setpoint, in knots.");
        MaxSpeedKt = config.Bind("Safety", "MaxSpeedKt", 700f, "Highest speed setpoint, in knots.");
        OverspeedMarginKt = config.Bind(
            "Safety",
            "OverspeedMarginKt",
            50f,
            "Overspeed disengage margin above MaxSpeedKt, in knots."
        );
    }
}
