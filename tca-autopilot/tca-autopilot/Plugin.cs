using System;
using BepInEx;
using BepInEx.Logging;
using Falcon.Game2;
using Falcon.Game2.UI.HUD;
using HarmonyLib;

namespace tca_autopilot;

[BepInPlugin(Guid, "TCA Autopilot", Version)]
[BepInProcess("Arena.exe")]
public sealed class Plugin : BaseUnityPlugin
{
    /// <summary>
    /// BepInEx plugin identifier.
    /// </summary>
    public const string Guid = "tca-autopilot";

    /// <summary>
    /// Plugin version reported to BepInEx and logs.
    /// </summary>
    public const string Version = "0.1.1";

    /// <summary>
    /// The active plugin instance created by BepInEx.
    /// </summary>
    internal static Plugin Instance { get; private set; }

    /// <summary>
    /// Loaded BepInEx configuration for the autopilot.
    /// </summary>
    internal static AutopilotConfig Settings { get; private set; }

    /// <summary>
    /// Runtime autopilot controller that owns mode, setpoints, and flight commands.
    /// </summary>
    internal static AutopilotController Controller { get; private set; }

    /// <summary>
    /// Convenience logger for static code paths; null before the plugin is initialized.
    /// </summary>
    internal static ManualLogSource Log => Instance != null ? Instance.Logger : null;

    /// <summary>
    /// Harmony instance used to install and remove runtime patches.
    /// </summary>
    private Harmony harmony;

    private void Awake()
    {
        Instance = this;
        Settings = new AutopilotConfig(Config);
        Controller = new AutopilotController(Settings, Logger);

        harmony = new Harmony(Guid);
        ApplyPatches();

        Logger.LogInfo("TCA Autopilot " + Version + " loaded.");
    }

    private void Update()
    {
        Controller?.HandleHotkeys();
        Controller?.Tick();
    }

    private void OnDestroy()
    {
        Controller?.Shutdown();
        AutopilotSetupPanel.Destroy();
        harmony?.UnpatchSelf();
    }

    private void ApplyPatches()
    {
        PatchPlayerInput();
        PatchGameHud();
        PatchFlightGamePause();
    }

    private void PatchPlayerInput()
    {
        try
        {
            var target = AccessTools.Method(typeof(PlayerInput), nameof(PlayerInput.Update));
            if (target == null)
            {
                Logger.LogError(
                    "Could not find PlayerInput.Update; autopilot input injection is disabled."
                );
                return;
            }

            var postfix = AccessTools.Method(
                typeof(PlayerInputPatch),
                nameof(PlayerInputPatch.Postfix)
            );
            harmony.Patch(target, postfix: new HarmonyMethod(postfix));
            Logger.LogInfo("Patched PlayerInput.Update.");
        }
        catch (Exception exception)
        {
            Logger.LogError("Failed to patch PlayerInput.Update: " + exception);
        }
    }

    private void PatchGameHud()
    {
        try
        {
            var target = AccessTools.Method(typeof(GameHUD), "Awake");
            if (target == null)
            {
                Logger.LogWarning(
                    "Could not find GameHUD.Awake; native HUD annunciator is disabled."
                );
                return;
            }

            var postfix = AccessTools.Method(
                typeof(GameHudPatches),
                nameof(GameHudPatches.Postfix)
            );
            harmony.Patch(target, postfix: new HarmonyMethod(postfix));
            Logger.LogInfo("Patched GameHUD.Awake.");
        }
        catch (Exception exception)
        {
            Logger.LogWarning("Failed to patch GameHUD.Awake: " + exception);
        }
    }

    private void PatchFlightGamePause()
    {
        try
        {
            var toggle = AccessTools.Method(typeof(FlightGame), "TogglePauseFromButton");
            if (toggle != null)
            {
                var prefix = AccessTools.Method(
                    typeof(FlightGamePausePatches),
                    nameof(FlightGamePausePatches.TogglePauseFromButtonPrefix)
                );
                harmony.Patch(toggle, prefix: new HarmonyMethod(prefix));
                Logger.LogInfo("Patched FlightGame.TogglePauseFromButton.");
            }
            else
            {
                Logger.LogWarning(
                    "Could not find FlightGame.TogglePauseFromButton; pause-menu conflict guard is partial."
                );
            }

            var startPause = AccessTools.Method(typeof(FlightGame), "StartPauseMenu");
            if (startPause != null)
            {
                var prefix = AccessTools.Method(
                    typeof(FlightGamePausePatches),
                    nameof(FlightGamePausePatches.StartPauseMenuPrefix)
                );
                harmony.Patch(startPause, prefix: new HarmonyMethod(prefix));
                Logger.LogInfo("Patched FlightGame.StartPauseMenu.");
            }
            else
            {
                Logger.LogWarning(
                    "Could not find FlightGame.StartPauseMenu; pause-menu conflict guard is partial."
                );
            }
        }
        catch (Exception exception)
        {
            Logger.LogWarning("Failed to patch FlightGame pause methods: " + exception);
        }
    }
}
