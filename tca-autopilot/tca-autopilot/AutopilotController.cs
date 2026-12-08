using System;
using BepInEx.Logging;
using Falcon;
using Falcon.Controls;
using Falcon.Game2;
using Falcon.Game2.UI;
using Falcon.UniversalAircraft;
using Falcon.Vehicles;
using Falcon.World;
using UnityEngine;

namespace tca_autopilot;

internal sealed class AutopilotController
{
    /// <summary>
    /// Maximum delta time (seconds) used when computing autopilot control commands.
    /// Values larger than this are clamped to prevent excessive integration steps.
    /// </summary>
    private const float MaxControlDeltaTime = 0.1f;

    /// <summary>
    /// Distance (meters) along the current heading at which the autopilot looks ahead
    /// to calculate its target position for heading mode.
    /// </summary>
    private const float HeadingLookAheadM = 8000f;

    /// <summary>
    /// The autopilot configuration, holding toggle keys, step sizes, and limits.
    /// </summary>
    private readonly AutopilotConfig config;

    /// <summary>
    /// The BepInEx logging source used for debug and diagnostic output.
    /// </summary>
    private readonly ManualLogSource log;

    /// <summary>
    /// The destination selector that provides nearest/locked airfields for nav mode.
    /// </summary>
    private readonly DestinationSelector destinations = new DestinationSelector();

    /// <summary>
    /// Currently active autopilot mode, or Off when disengaged.
    /// </summary>
    private AutopilotMode mode = AutopilotMode.Off;

    /// <summary>
    /// The player aircraft currently controlled by the autopilot.
    /// </summary>
    private UniAircraft aircraft;

    /// <summary>
    /// Reflection bridge to the aircraft's native UniPilot control laws.
    /// </summary>
    private NativePilotBridge bridge;

    /// <summary>
    /// Selected navigation destination for NAV mode; null when none is active.
    /// </summary>
    private NavDestination destination;

    /// <summary>
    /// Whether NAV mode has reached its destination and is now holding orbit.
    /// </summary>
    private bool navHold;

    /// <summary>
    /// Latch used to avoid repeated error logging after an internal autopilot failure.
    /// </summary>
    private bool faulted;

    /// <summary>
    /// The current target heading (degrees) captured at engage/sync and updated during heading mode.
    /// </summary>
    private float headingDeg;

    /// <summary>
    /// The current target altitude (feet MSL) captured at engage/sync and updated during all modes.
    /// </summary>
    private float altitudeFt;

    /// <summary>
    /// The current target speed (knots) captured at engage/sync and updated during all modes.
    /// </summary>
    private float speedKt;

    /// <summary>
    /// Smoothed heading command fed to the native control law.
    /// </summary>
    private float commandedHeadingDeg;

    /// <summary>
    /// Smoothed speed command fed to the native control law.
    /// </summary>
    private float commandedSpeedKt;

    /// <summary>
    /// Whether commanded heading/speed have been initialized from current setpoints.
    /// </summary>
    private bool hasCommandedSetpoints;

    /// <summary>
    /// Whether a control command has been computed for the current update.
    /// </summary>
    private bool hasCommand;

    /// <summary>
    /// Most recently computed control command to apply to player input.
    /// </summary>
    private ControlCommand lastCommand;

    /// <summary>
    /// Temporary HUD/message text shown after engage/mode/setpoint events.
    /// </summary>
    private string transientText;

    /// <summary>
    /// Unscaled game time when the transient HUD text expires.
    /// </summary>
    private float transientUntil;

    /// <summary>
    /// Accumulator used to throttle verbose state logging to once per second.
    /// </summary>
    private float logTimer;

    /// <summary>
    /// Whether the paused mouse-only setup panel is currently open.
    /// </summary>
    private bool setupPanelOpen;

    /// <summary>
    /// Whether this controller paused the game when opening the setup panel.
    /// </summary>
    private bool pausedByPanel;

    /// <summary>
    /// Whether this controller blocked player input when opening the setup panel.
    /// </summary>
    private bool inputBlockedByPanel;

    public AutopilotController(AutopilotConfig config, ManualLogSource log)
    {
        this.config = config;
        this.log = log;
    }

    /// <summary>
    /// Whether the autopilot is currently controlling the aircraft.
    /// </summary>
    public bool IsEngaged => mode != AutopilotMode.Off;

    /// <summary>
    /// Whether the HUD annunciator should be shown (engaged or showing a transient message).
    /// </summary>
    public bool IsHudVisible => mode != AutopilotMode.Off || Time.unscaledTime < transientUntil;

    /// <summary>
    /// Whether the paused mouse-only setup panel is currently open.
    /// </summary>
    public bool IsSetupPanelOpen => setupPanelOpen;

    /// <summary>
    /// Current autopilot mode selection.
    /// </summary>
    public AutopilotMode Mode => mode;

    /// <summary>
    /// Selected heading setpoint in degrees.
    /// </summary>
    public float HeadingDeg => headingDeg;

    /// <summary>
    /// Selected altitude setpoint in feet MSL.
    /// </summary>
    public float AltitudeFt => altitudeFt;

    /// <summary>
    /// Selected speed setpoint in knots.
    /// </summary>
    public float SpeedKt => speedKt;

    /// <summary>
    /// Name of the active navigation destination, or an empty string when none is selected.
    /// </summary>
    public string DestinationName => destination != null ? destination.Name : string.Empty;

    public void HandleHotkeys()
    {
        if (!config.Enabled.Value)
        {
            if (setupPanelOpen)
            {
                CloseSetupPanel();
            }

            if (IsEngaged)
            {
                Disengage("DISABLED", announce: false);
            }

            return;
        }

        FlightGame game = FlightGame.Instance;
        if (game == null)
        {
            if (setupPanelOpen)
            {
                CloseSetupPanel();
            }

            if (IsEngaged)
            {
                Disengage("NO GAME", announce: false);
            }

            return;
        }

        if (Input.GetKeyDown(config.SetupPanelKey.Value))
        {
            ToggleSetupPanel();
            return;
        }

        if (setupPanelOpen)
        {
            if (
                game.PlayerInput == null
                || !game.PlayerInput.IsInputBlockedFromGame
                || !GamePause.IsPaused
            )
            {
                CloseSetupPanel();
            }

            return;
        }

        PlayerInput input = game.PlayerInput;
        if (input == null || input.IsInputBlockedFromGame || GamePause.IsPaused)
        {
            return;
        }

        if (Input.GetKeyDown(config.ToggleKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.PushButtonLight);
            if (IsEngaged)
            {
                Disengage("PILOT COMMAND");
            }
            else
            {
                TryEngage(null);
            }

            return;
        }

        if (!IsEngaged)
        {
            return;
        }

        if (Input.GetKeyDown(config.CycleModeKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.SwitchMedium);

            CycleMode();
        }

        if (Input.GetKeyDown(config.SyncKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.SwitchMedium);

            CaptureSetpoints(aircraft);
            Transient("AP SYNC\nSETPOINTS CAPTURED", 3f);
            Message("Autopilot setpoints synced.");
        }

        if (Input.GetKeyDown(config.HeadingLeftKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.SwitchLightDown);
            headingDeg = NormalizeHeading(headingDeg - config.HeadingStepDeg.Value);
        }

        if (Input.GetKeyDown(config.HeadingRightKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.SwitchLightUp);
            headingDeg = NormalizeHeading(headingDeg + config.HeadingStepDeg.Value);
        }

        if (Input.GetKeyDown(config.AltitudeUpKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.SwitchLightUp);
            AdjustAltitude(config.AltitudeStepFt.Value);
        }

        if (Input.GetKeyDown(config.AltitudeDownKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.SwitchLightDown);
            AdjustAltitude(-config.AltitudeStepFt.Value);
        }

        if (Input.GetKeyDown(config.SpeedUpKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.SwitchLightUp);
            AdjustSpeed(config.SpeedStepKt.Value);
        }

        if (Input.GetKeyDown(config.SpeedDownKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.SwitchLightDown);
            AdjustSpeed(-config.SpeedStepKt.Value);
        }

        if (Input.GetKeyDown(config.DirectToKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.SwitchMedium);
            DirectTo();
        }

        if (Input.GetKeyDown(config.NextAirfieldKey.Value))
        {
            game?.PlayerInput.SwitchAudio.Play(Falcon.Audio.SwitchSounds.SwitchMedium);
            NextAirfield();
        }
    }

    public void OnPlayerInputUpdated(PlayerInput input, float deltaTime, bool isWeightOnWheels)
    {
        if (mode == AutopilotMode.Off || bridge == null)
        {
            return;
        }

        if (GamePause.IsPaused || input.IsInputBlockedFromGame)
        {
            return;
        }

        FlightGame game = FlightGame.Instance;
        UniAircraft current = game != null ? game.PlayerAircraft : null;
        if (current == null)
        {
            Disengage("AIRCRAFT LOST");
            return;
        }

        if (current != aircraft)
        {
            Disengage("AIRCRAFT CHANGED");
            return;
        }

        if (aircraft.ArePilotsEjected || aircraft.IsPilotBypassed || aircraft.HasBeenDestroyed)
        {
            Disengage("AIRCRAFT LOST");
            return;
        }

        if (
            isWeightOnWheels
            || (aircraft.LandingGear != null && aircraft.LandingGear.IsWeightOnWheels)
        )
        {
            Disengage("WEIGHT ON WHEELS");
            return;
        }

        if (aircraft.UniPilot != null && aircraft.UniPilot.IsLanding)
        {
            Disengage("LANDING CONFIG");
            return;
        }

        if (!input.FlightInput.IsEngineOn)
        {
            Disengage("ENGINE OFF");
            return;
        }

        float indicatedSpeed = aircraft.FlightStats.IndicatedAirspeedKnots;
        if (indicatedSpeed < aircraft.GetStallSpeedKt() * 1.02f)
        {
            Disengage("STALL");
            return;
        }

        if (indicatedSpeed > config.MaxSpeedKt.Value + config.OverspeedMarginKt.Value)
        {
            Disengage("OVERSPEED");
            return;
        }

        if (aircraft.FlightStats.AltitudeFeetAGL < config.MinEngageAglFt.Value)
        {
            Disengage("LOW ALTITUDE");
            return;
        }

        if (config.DisengageOnPilotInput.Value && !input.IsAnyInputBlocked)
        {
            float deadzone = config.PilotInputDeadzone.Value;
            if (
                Mathf.Abs(input.FlightInput.Pitch) > deadzone
                || Mathf.Abs(input.FlightInput.Yaw) > deadzone
                || Mathf.Abs(input.FlightInput.Roll) > deadzone
            )
            {
                Disengage("PILOT INPUT");
                return;
            }
        }

        ComputeStep(Mathf.Clamp(deltaTime, 0.001f, MaxControlDeltaTime));

        if (mode == AutopilotMode.Off)
        {
            return;
        }

        Apply(ref input.FlightInput);

        if (config.VerboseLogging.Value)
        {
            logTimer += Mathf.Max(0f, deltaTime);
            if (logTimer >= 1f)
            {
                logTimer = 0f;
                LogState();
            }
        }
    }

    public void FailSafe(Exception exception)
    {
        if (!faulted)
        {
            faulted = true;
            log.LogError("Autopilot disabled after an internal error: " + exception);
        }

        Disengage("INTERNAL ERROR", log: false);
    }

    public void Shutdown()
    {
        CloseSetupPanel(restoreState: true);
        Disengage("PLUGIN UNLOADED", log: false, announce: false);
    }

    public void ToggleSetupPanel()
    {
        if (setupPanelOpen)
        {
            CloseSetupPanel();
        }
        else
        {
            OpenSetupPanel();
        }
    }

    public void OpenSetupPanel()
    {
        if (setupPanelOpen)
        {
            return;
        }

        FlightGame game = FlightGame.Instance;
        if (game == null || game.PlayerInput == null)
        {
            return;
        }

        if (IsOtherMenuOpen(game))
        {
            Transient("AP PANEL\nMENU ACTIVE", 2f);
            return;
        }

        if (GamePause.IsPaused)
        {
            Transient("AP PANEL\nALREADY PAUSED", 2f);
            return;
        }

        try
        {
            pausedByPanel = true;
            inputBlockedByPanel = true;
            game.PlayerInput.IsInputBlockedFromGame = true;
            GamePause.PauseGame();
            TinyCursor.LockState = CursorLockMode.None;
            setupPanelOpen = true;
            AutopilotSetupPanel.Show();
            log.LogInfo("Autopilot setup panel opened.");
        }
        catch (Exception exception)
        {
            setupPanelOpen = false;
            pausedByPanel = false;
            inputBlockedByPanel = false;
            log.LogError("Failed to open autopilot setup panel: " + exception);
            SafeRestoreAfterPanel(game);
        }
    }

    public void CloseSetupPanel()
    {
        CloseSetupPanel(restoreState: true);
    }

    public void CloseSetupPanel(bool restoreState)
    {
        if (!setupPanelOpen && !pausedByPanel && !inputBlockedByPanel)
        {
            AutopilotSetupPanel.Hide();
            return;
        }

        FlightGame game = FlightGame.Instance;

        setupPanelOpen = false;
        AutopilotSetupPanel.Hide();

        if (!restoreState)
        {
            pausedByPanel = false;
            inputBlockedByPanel = false;
            return;
        }

        SafeRestoreAfterPanel(game);
        pausedByPanel = false;
        inputBlockedByPanel = false;
    }

    public void Tick()
    {
        if (!setupPanelOpen)
        {
            return;
        }

        FlightGame game = FlightGame.Instance;
        if (game == null || game.PlayerInput == null)
        {
            CloseSetupPanel();
            return;
        }

        if (IsOtherMenuOpen(game))
        {
            CloseSetupPanel();
            return;
        }

        if (!GamePause.IsPaused)
        {
            CloseSetupPanel();
            return;
        }

        AutopilotSetupPanel.Refresh(this);
    }

    public void UiToggleEngage()
    {
        if (IsEngaged)
        {
            Disengage("PILOT COMMAND");
        }
        else
        {
            TryEngage(null, allowWhilePaused: true);
        }
    }

    public void UiSelectMode(AutopilotMode newMode)
    {
        if (!EnsureEngaged())
        {
            return;
        }

        if (newMode == AutopilotMode.Nav)
        {
            DirectTo();
            return;
        }

        if (newMode == AutopilotMode.Orbit)
        {
            if (mode == AutopilotMode.Nav)
            {
                SetMode(AutopilotMode.Orbit, announce: true);
            }
            else
            {
                SetMode(AutopilotMode.Orbit, announce: true);
            }
            return;
        }

        SetMode(AutopilotMode.Heading, announce: true);
    }

    public void UiSync()
    {
        if (!EnsureEngaged())
        {
            return;
        }

        CaptureSetpoints(aircraft);
        Transient("AP SYNC\nSETPOINTS CAPTURED", 3f);
        Message("Autopilot setpoints synced.");
    }

    public void UiAdjustHeading(float delta)
    {
        if (!EnsureEngaged())
        {
            return;
        }

        headingDeg = NormalizeHeading(headingDeg + delta);
    }

    public void UiAdjustAltitude(float delta)
    {
        if (!EnsureEngaged())
        {
            return;
        }

        AdjustAltitude(delta);
    }

    public void UiAdjustSpeed(float delta)
    {
        if (!EnsureEngaged())
        {
            return;
        }

        AdjustSpeed(delta);
    }

    public void UiDirectTo()
    {
        if (!EnsureEngaged())
        {
            return;
        }

        DirectTo();
    }

    public void UiNextAirfield()
    {
        if (!EnsureEngaged())
        {
            return;
        }

        NextAirfield();
    }

    public string GetStatusLine()
    {
        if (!config.Enabled.Value)
        {
            return "DISABLED";
        }

        if (mode == AutopilotMode.Off)
        {
            return "STANDBY";
        }

        if (mode == AutopilotMode.Nav && destination != null)
        {
            return navHold ? "NAV HOLD - " + destination.Name : "NAV - " + destination.Name;
        }

        return GetModeName();
    }

    private bool EnsureEngaged()
    {
        if (IsEngaged)
        {
            return true;
        }

        return TryEngage(null, allowWhilePaused: setupPanelOpen);
    }

    private void SafeRestoreAfterPanel(FlightGame game)
    {
        try
        {
            if (game != null && game.PlayerInput != null && inputBlockedByPanel)
            {
                game.PlayerInput.IsInputBlockedFromGame = false;
            }

            TinyCursor.LockState = CursorLockMode.Locked;

            if (pausedByPanel && GamePause.IsPaused)
            {
                GamePause.ResumeGame();
            }
        }
        catch (Exception exception)
        {
            log.LogError("Failed to restore state after autopilot setup panel: " + exception);
        }
    }

    private static bool IsOtherMenuOpen(FlightGame game)
    {
        try
        {
            if (game == null)
            {
                return false;
            }

            return game.IsPauseMenuOpen;
        }
        catch
        {
            return false;
        }
    }

    public string GetHudText()
    {
        if (Time.unscaledTime < transientUntil && !string.IsNullOrEmpty(transientText))
        {
            return transientText;
        }

        if (mode == AutopilotMode.Off)
        {
            return string.Empty;
        }

        string firstLine = "AP " + GetModeName();

        if (mode == AutopilotMode.Heading)
        {
            firstLine += "  " + FormatHeading(headingDeg);
        }
        else if (mode == AutopilotMode.Nav && destination != null && aircraft != null)
        {
            float nauticalMiles =
                destination.HorizontalDistanceTo(aircraft.transform.position) / 1852f;
            firstLine += "  " + nauticalMiles.ToString("0.0") + "NM";
        }

        string secondLine =
            Mathf.RoundToInt(altitudeFt) + "FT  " + Mathf.RoundToInt(speedKt) + "KT";
        return firstLine + "\n" + secondLine;
    }

    private bool TryEngage(AutopilotMode? forcedMode, bool allowWhilePaused = false)
    {
        if (!config.Enabled.Value)
        {
            return false;
        }

        if (!CheckCanEngage(out string reason, allowWhilePaused))
        {
            Transient("AP UNAVAILABLE\n" + reason, 4f);
            Message("Autopilot unavailable: " + reason);
            return false;
        }

        UniAircraft player = FlightGame.Instance.PlayerAircraft;
        NativePilotBridge newBridge = NativePilotBridge.Create(player, out string error);
        if (newBridge == null)
        {
            log.LogError("Unable to create the native pilot bridge: " + error);
            Transient("AP UNAVAILABLE\nCONTROL BRIDGE", 5f);
            Message("Autopilot unavailable: control bridge not found.");
            return false;
        }

        aircraft = player;
        bridge = newBridge;
        faulted = false;
        hasCommand = false;
        hasCommandedSetpoints = false;
        navHold = false;
        destination = null;

        CaptureSetpoints(aircraft);

        AutopilotMode selectedMode = forcedMode ?? config.DefaultMode.Value;
        if (selectedMode == AutopilotMode.Off)
        {
            selectedMode = AutopilotMode.Heading;
        }

        mode = selectedMode;

        if (mode == AutopilotMode.Nav && !TrySetNavDestination(false, false))
        {
            mode = AutopilotMode.Heading;
        }

        log.LogInfo("Autopilot engaged: " + GetModeName());
        Transient("AP ENGAGED\n" + GetModeName(), 4f);
        Message("Autopilot engaged: " + GetModeName());
        AutopilotSetupPanel.Refresh(this);
        return true;
    }

    private void Disengage(string reason, bool log = true, bool announce = true)
    {
        bool wasEngaged = mode != AutopilotMode.Off;

        mode = AutopilotMode.Off;
        aircraft = null;
        bridge = null;
        destination = null;
        navHold = false;
        hasCommand = false;
        hasCommandedSetpoints = false;
        lastCommand = default;
        logTimer = 0f;

        if (!wasEngaged)
        {
            AutopilotSetupPanel.Refresh(this);
            return;
        }

        if (log)
        {
            this.log.LogInfo("Autopilot disengaged: " + reason);
        }

        if (announce)
        {
            Transient("AP OFF\n" + reason, 4f);
            Message("Autopilot off: " + reason);
        }

        AutopilotSetupPanel.Refresh(this);
    }

    private void CycleMode()
    {
        switch (mode)
        {
            case AutopilotMode.Heading:
                if (TrySetNavDestination(false, true))
                {
                    SetMode(AutopilotMode.Nav, announce: false);
                }
                else
                {
                    SetMode(AutopilotMode.Orbit, announce: true);
                }

                break;

            case AutopilotMode.Nav:
                SetMode(AutopilotMode.Orbit, announce: true);
                break;

            case AutopilotMode.Orbit:
                SetMode(AutopilotMode.Heading, announce: true);
                break;
        }
    }

    private void SetMode(AutopilotMode newMode, bool announce)
    {
        if (newMode == AutopilotMode.Off)
        {
            Disengage("PILOT COMMAND");
            return;
        }

        if (
            newMode == AutopilotMode.Nav
            && destination == null
            && !TrySetNavDestination(false, announce)
        )
        {
            return;
        }

        mode = newMode;
        navHold = false;

        if (newMode != AutopilotMode.Nav)
        {
            destination = null;
        }

        log.LogInfo("Autopilot mode: " + GetModeName());

        if (announce)
        {
            Transient("AP " + GetModeName(), 3f);
            Message("Autopilot mode: " + GetModeName());
        }

        AutopilotSetupPanel.Refresh(this);
    }

    private void DirectTo()
    {
        if (!IsEngaged && !TryEngage(AutopilotMode.Heading))
        {
            return;
        }

        if (TrySetNavDestination(true, true))
        {
            SetMode(AutopilotMode.Nav, announce: false);
        }
    }

    private void NextAirfield()
    {
        if (!IsEngaged && !TryEngage(AutopilotMode.Heading))
        {
            return;
        }

        NavDestination next = destinations.NextAirfield(aircraft);
        if (next == null)
        {
            Transient("AP HDG\nNO AIRFIELD", 4f);
            Message("No friendly airfield available.");
            return;
        }

        destination = next;
        navHold = false;
        log.LogInfo("Autopilot destination: " + next.Name);
        SetMode(AutopilotMode.Nav, announce: false);
        Transient("AP NAV\n" + next.Name, 4f);
        Message("Nav direct: " + next.Name);
    }

    private bool TrySetNavDestination(bool preferLockedTarget, bool announce)
    {
        if (aircraft == null)
        {
            return false;
        }

        NavDestination selected = preferLockedTarget
            ? destinations.TryLockedTarget(aircraft)
            : null;

        if (selected == null)
        {
            selected = destinations.NearestAirfield(aircraft);
        }

        if (selected == null)
        {
            if (announce)
            {
                Transient("AP HDG\nNO NAV TARGET", 4f);
                Message("No nav target available.");
            }

            return false;
        }

        destination = selected;
        navHold = false;
        log.LogInfo("Autopilot destination: " + selected.Name);

        if (announce)
        {
            Transient("AP NAV\n" + selected.Name, 4f);
            Message("Nav direct: " + selected.Name);
        }

        return true;
    }

    private void ComputeStep(float deltaTime)
    {
        if (aircraft == null || bridge == null)
        {
            Disengage("INTERNAL ERROR", log: false);
            return;
        }

        if (mode == AutopilotMode.Nav && destination != null && !destination.IsValid)
        {
            destination = null;
            navHold = false;
            mode = AutopilotMode.Heading;
            headingDeg = NormalizeHeading(aircraft.FlightStats.HeadingPrecise);
            commandedHeadingDeg = headingDeg;
            log.LogInfo("Autopilot: nav target lost; holding heading.");
            Transient("AP HDG\nTARGET LOST", 4f);
            Message("Nav target lost. Holding heading.");
        }

        if (mode == AutopilotMode.Nav && destination == null)
        {
            mode = AutopilotMode.Heading;
        }

        UpdateCommandedSetpoints(deltaTime);
        bridge.UpdateGForces(deltaTime);

        float throttle = 0f;
        float afterburner = 0f;

        if (config.AutoThrottle.Value)
        {
            throttle = bridge.Speed(commandedSpeedKt, config.UseIndicatedSpeed.Value, deltaTime);

            if (config.AllowAfterburner.Value)
            {
                (float abThrottle, float abAfterburner) = bridge.SpeedWithAfterburner(
                    commandedSpeedKt,
                    config.UseIndicatedSpeed.Value,
                    deltaTime
                );

                throttle = abThrottle;
                afterburner = abAfterburner;
            }
        }

        float pitch;
        float yaw;
        float roll;

        float maxRoll = Mathf.Clamp01(config.MaxRollPower.Value);
        float turnAuthority = GetTurnAuthority();
        float rollLimit = maxRoll * Mathf.Lerp(0.35f, 1f, turnAuthority);
        float yawBoost = Mathf.Lerp(
            Mathf.Max(1f, config.LowSpeedYawBoost.Value),
            1f,
            turnAuthority
        );

        if (mode == AutopilotMode.Orbit || (mode == AutopilotMode.Nav && navHold))
        {
            (float orbitPitch, float orbitRoll) = bridge.FlyOrbit(
                ToLocalAltitude(altitudeFt),
                deltaTime
            );
            pitch = orbitPitch;
            yaw = 0f;
            roll = Mathf.Clamp(orbitRoll, -rollLimit, rollLimit);
        }
        else
        {
            Vector3 targetPoint;

            if (mode == AutopilotMode.Nav && destination != null)
            {
                targetPoint = destination.Position;

                float distance = destination.HorizontalDistanceTo(aircraft.transform.position);
                if (!navHold && distance <= config.NavCaptureRadiusM.Value)
                {
                    navHold = true;
                    log.LogInfo(
                        "Autopilot: destination reached; holding orbit over "
                            + destination.Name
                            + "."
                    );
                    Transient("AP NAV HOLD\nDESTINATION REACHED", 5f);
                    Message("Autopilot: destination reached.");

                    (float holdPitch, float holdRoll) = bridge.FlyOrbit(
                        ToLocalAltitude(altitudeFt),
                        deltaTime
                    );
                    lastCommand = new ControlCommand
                    {
                        Pitch = holdPitch,
                        Yaw = 0f,
                        Roll = Mathf.Clamp(holdRoll, -rollLimit, rollLimit),
                        Throttle = throttle,
                        Afterburner = afterburner,
                    };
                    hasCommand = true;
                    return;
                }

                targetPoint.y = ToLocalAltitude(altitudeFt);
            }
            else
            {
                Vector3 position = aircraft.transform.position;
                Vector3 direction = Quaternion.Euler(0f, commandedHeadingDeg, 0f) * Vector3.forward;
                targetPoint = position + direction * HeadingLookAheadM;
                targetPoint.y = ToLocalAltitude(altitudeFt);
            }

            (float pointPitch, float pointYaw, float pointRoll) = bridge.FlyToPoint(
                targetPoint,
                deltaTime,
                config.MaxPitchPower.Value
            );

            pitch = pointPitch;
            yaw = Mathf.Clamp(pointYaw * yawBoost, -1f, 1f);
            roll = Mathf.Clamp(pointRoll, -rollLimit, rollLimit);
        }

        lastCommand = new ControlCommand
        {
            Pitch = pitch,
            Yaw = yaw,
            Roll = roll,
            Throttle = throttle,
            Afterburner = afterburner,
        };
        hasCommand = true;
    }

    private void Apply(ref FlightInput flightInput)
    {
        if (!hasCommand)
        {
            return;
        }

        flightInput.Pitch = lastCommand.Pitch;
        flightInput.Yaw = lastCommand.Yaw;
        flightInput.Roll = lastCommand.Roll;

        if (!config.AutoThrottle.Value)
        {
            return;
        }

        flightInput.Throttle = Mathf.Clamp01(lastCommand.Throttle);
        flightInput.Afterburner = Mathf.Clamp01(lastCommand.Afterburner);
    }

    private bool CheckCanEngage(out string reason, bool allowWhilePaused = false)
    {
        reason = null;

        FlightGame game = FlightGame.Instance;
        if (game == null || game.PlayerAircraft == null)
        {
            reason = "NO AIRCRAFT";
            return false;
        }

        UniAircraft player = game.PlayerAircraft;
        PlayerInput input = game.PlayerInput;

        if (!player.IsInitialized)
        {
            reason = "AIRCRAFT NOT READY";
            return false;
        }

        if (input == null)
        {
            reason = "NO INPUT";
            return false;
        }

        if (!allowWhilePaused && (input.IsInputBlockedFromGame || GamePause.IsPaused))
        {
            reason = "INPUT BLOCKED";
            return false;
        }

        if (player.ArePilotsEjected || player.IsPilotBypassed || player.HasBeenDestroyed)
        {
            reason = "AIRCRAFT LOST";
            return false;
        }

        if (player.LandingGear != null && player.LandingGear.IsWeightOnWheels)
        {
            reason = "WEIGHT ON WHEELS";
            return false;
        }

        if (
            player.LandingGear != null
            && player.LandingGear.IsGearLowered
            && player.FlightStats.AltitudeFeetAGL < 1000f
        )
        {
            reason = "GEAR DOWN";
            return false;
        }

        if (player.UniPilot != null && player.UniPilot.IsLanding)
        {
            reason = "LANDING CONFIG";
            return false;
        }

        if (player.FlightStats.AltitudeFeetAGL < config.MinEngageAglFt.Value)
        {
            reason = "TOO LOW";
            return false;
        }

        if (!player.FlightControls.IsEngineOn)
        {
            reason = "ENGINE OFF";
            return false;
        }

        float indicatedSpeed = player.FlightStats.IndicatedAirspeedKnots;
        if (indicatedSpeed < player.GetStallSpeedKt() * 1.05f)
        {
            reason = "TOO SLOW";
            return false;
        }

        if (indicatedSpeed > config.MaxSpeedKt.Value + config.OverspeedMarginKt.Value)
        {
            reason = "OVERSPEED";
            return false;
        }

        return true;
    }

    private void CaptureSetpoints(UniAircraft player)
    {
        if (player == null)
        {
            return;
        }

        headingDeg = NormalizeHeading(player.FlightStats.HeadingPrecise);
        altitudeFt = Mathf.Clamp(
            player.FlightStats.AltitudeFeet,
            config.MinAltitudeFt.Value,
            config.MaxAltitudeFt.Value
        );
        speedKt = Mathf.Clamp(
            player.FlightStats.IndicatedAirspeedKnots,
            GetMinimumSpeed(),
            config.MaxSpeedKt.Value
        );

        commandedHeadingDeg = headingDeg;
        commandedSpeedKt = speedKt;
        hasCommandedSetpoints = true;
    }

    private void AdjustAltitude(float delta)
    {
        altitudeFt = Mathf.Clamp(
            altitudeFt + delta,
            config.MinAltitudeFt.Value,
            config.MaxAltitudeFt.Value
        );
    }

    private void AdjustSpeed(float delta)
    {
        speedKt = Mathf.Clamp(speedKt + delta, GetMinimumSpeed(), config.MaxSpeedKt.Value);
    }

    private void UpdateCommandedSetpoints(float deltaTime)
    {
        float minSpeed = GetMinimumSpeed();
        float targetSpeed = Mathf.Clamp(speedKt, minSpeed, config.MaxSpeedKt.Value);

        if (!hasCommandedSetpoints)
        {
            commandedHeadingDeg = headingDeg;
            commandedSpeedKt = targetSpeed;
            hasCommandedSetpoints = true;
            return;
        }

        float headingRate = config.HeadingLerpRate.Value;
        if (headingRate <= 0f)
        {
            commandedHeadingDeg = headingDeg;
        }
        else
        {
            float headingT = 1f - Mathf.Exp(-headingRate * deltaTime);
            commandedHeadingDeg = NormalizeHeading(
                Mathf.LerpAngle(commandedHeadingDeg, headingDeg, headingT)
            );

            if (Mathf.Abs(Mathf.DeltaAngle(commandedHeadingDeg, headingDeg)) < 0.05f)
            {
                commandedHeadingDeg = headingDeg;
            }
        }

        float speedRate = config.SpeedLerpRate.Value;
        if (speedRate <= 0f)
        {
            commandedSpeedKt = targetSpeed;
        }
        else
        {
            float speedT = 1f - Mathf.Exp(-speedRate * deltaTime);
            commandedSpeedKt = Mathf.Lerp(commandedSpeedKt, targetSpeed, speedT);

            if (Mathf.Abs(commandedSpeedKt - targetSpeed) < 0.05f)
            {
                commandedSpeedKt = targetSpeed;
            }
        }
    }

    private float GetMinimumSpeed()
    {
        float minimum = config.MinSpeedKt.Value;

        if (aircraft != null)
        {
            minimum = Mathf.Max(minimum, aircraft.GetStallSpeedKt() + config.StallMarginKt.Value);
        }

        return minimum;
    }

    private float GetTurnAuthority()
    {
        if (aircraft == null)
        {
            return 1f;
        }

        float speed = aircraft.FlightStats.IndicatedAirspeedKnots;
        float min = GetMinimumSpeed();
        float max = Mathf.Max(min + 40f, config.MaxSpeedKt.Value);
        return Mathf.InverseLerp(min, max, speed);
    }

    private float ToLocalAltitude(float feetMsl)
    {
        return feetMsl / 3.28084f - FloatingOrigin.TotalOffset.y;
    }

    private void LogState()
    {
        if (aircraft == null)
        {
            return;
        }

        FlightStats stats = aircraft.FlightStats;
        string nav =
            destination != null
                ? " dest="
                    + destination.Name
                    + " dist="
                    + (
                        destination.HorizontalDistanceTo(aircraft.transform.position) / 1852f
                    ).ToString("0.00")
                    + "NM"
                : string.Empty;

        string command = hasCommand
            ? " cmd p="
                + lastCommand.Pitch.ToString("0.000")
                + " y="
                + lastCommand.Yaw.ToString("0.000")
                + " r="
                + lastCommand.Roll.ToString("0.000")
                + " thr="
                + lastCommand.Throttle.ToString("0.000")
                + " ab="
                + lastCommand.Afterburner.ToString("0.000")
            : " cmd=none";

        log.LogInfo(
            "AP "
                + GetModeName()
                + " set hdg="
                + headingDeg.ToString("0.0")
                + " alt="
                + altitudeFt.ToString("0")
                + "ft"
                + " spd="
                + speedKt.ToString("0")
                + "kt"
                + " | ac hdg="
                + stats.HeadingPrecise.ToString("0.0")
                + " alt="
                + stats.AltitudeFeet.ToString("0")
                + "ft"
                + " agl="
                + stats.AltitudeFeetAGL.ToString("0")
                + "ft"
                + " ias="
                + stats.IndicatedAirspeedKnots.ToString("0")
                + "kt"
                + nav
                + command
        );
    }

    private string GetModeName()
    {
        switch (mode)
        {
            case AutopilotMode.Heading:
                return "HDG";
            case AutopilotMode.Nav:
                return navHold ? "NAV HOLD" : "NAV";
            case AutopilotMode.Orbit:
                return "ORBIT";
            default:
                return "OFF";
        }
    }

    private static string FormatHeading(float heading)
    {
        int rounded = Mathf.RoundToInt(NormalizeHeading(heading)) % 360;
        return rounded.ToString("000");
    }

    private static float NormalizeHeading(float heading)
    {
        return Mathf.Repeat(heading, 360f);
    }

    private void Transient(string text, float seconds)
    {
        transientText = text;
        transientUntil = Time.unscaledTime + seconds;
    }

    private static void Message(string text)
    {
        try
        {
            FlightMessages2.AddMessage(text, FlightMessageType.Flight, FlightMessageSound.None, 4f);
        }
        catch
        {
            // Messages are cosmetic; never let them break the autopilot.
        }
    }

    /// <summary>
    /// Snapshot of flight-control outputs computed for one autopilot update.
    /// </summary>
    private struct ControlCommand
    {
        /// <summary>Pitch command to apply to flight input.</summary>
        public float Pitch;

        /// <summary>Yaw command to apply to flight input.</summary>
        public float Yaw;

        /// <summary>Roll command to apply to flight input.</summary>
        public float Roll;

        /// <summary>Throttle command to apply to flight input.</summary>
        public float Throttle;

        /// <summary>Afterburner command to apply to flight input.</summary>
        public float Afterburner;
    }
}
