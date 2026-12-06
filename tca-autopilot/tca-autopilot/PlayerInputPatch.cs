using System;
using Falcon.Game2;

namespace tca_autopilot;

internal static class PlayerInputPatch
{
    internal static void Postfix(PlayerInput __instance, float deltaTime, bool isWeightOnWheels)
    {
        AutopilotController controller = Plugin.Controller;
        if (controller == null)
        {
            return;
        }

        try
        {
            controller.OnPlayerInputUpdated(__instance, deltaTime, isWeightOnWheels);
        }
        catch (Exception exception)
        {
            controller.FailSafe(exception);
        }
    }
}
