namespace tca_autopilot;

/// <summary>
/// Defines the available autopilot modes.
/// </summary>
internal enum AutopilotMode
{
    /// <summary>
    /// Autopilot is turned off.
    /// </summary>
    Off,

    /// <summary>
    /// Heading mode is active.
    /// </summary>
    Heading,

    /// <summary>
    /// Navigation mode is active.
    /// </summary>
    Nav,

    /// <summary>
    /// Orbit mode is active.
    /// </summary>
    Orbit,
}
