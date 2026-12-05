using System;
using BepInEx;
using BepInEx.Logging;
using Falcon.Game2;
using Falcon.Game2.UI.HUD;
using HarmonyLib;
using UnityEngine;

namespace tca_autopilot;

[BepInPlugin(Guid, "TCA Autopilot", Version)]
[BepInProcess("Arena.exe")]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tca-autopilot";
    public const string Version = "0.1.0";

    internal static Plugin Instance { get; private set; }

    internal static AutopilotConfig Settings { get; private set; }

    internal static AutopilotController Controller { get; private set; }

    internal static ManualLogSource Log => Instance != null ? Instance.Logger : null;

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
    }

    private void OnDestroy()
    {
        Controller?.Shutdown();
        harmony?.UnpatchSelf();
    }

    private void ApplyPatches()
    {
        PatchPlayerInput();
        PatchGameHud();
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
}
