namespace tca_autopilot;

internal static class FlightGamePausePatches
{
    /// <summary>
    /// Prevents the game's pause toggle from fighting the autopilot setup panel.
    /// </summary>
    internal static bool TogglePauseFromButtonPrefix()
    {
        AutopilotController controller = Plugin.Controller;
        return controller == null || !controller.IsSetupPanelOpen;
    }

    /// <summary>
    /// Prevents the pause menu from opening while the autopilot setup panel owns pause/input state.
    /// </summary>
    internal static bool StartPauseMenuPrefix()
    {
        AutopilotController controller = Plugin.Controller;
        return controller == null || !controller.IsSetupPanelOpen;
    }
}
