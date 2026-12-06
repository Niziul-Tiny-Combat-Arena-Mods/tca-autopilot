using System;
using System.Reflection;
using Falcon.UniversalAircraft;
using UnityEngine;

namespace tca_autopilot;

/// <summary>
/// Calls the aircraft's own private UniPilot control laws through reflection.
/// A dedicated UniPilot instance is used so the AI pilot attached to the
/// aircraft (and its PID history) is never touched.
/// </summary>
internal sealed class NativePilotBridge
{
    /// <summary>
    /// Binding flags used to resolve non-public UniPilot instance members.
    /// </summary>
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>
    /// Dedicated UniPilot instance that owns the autopilot's control-law state.
    /// </summary>
    private readonly UniPilot pilot;

    /// <summary>Reflected UniPilot.ActionFlyToStaticPoint method.</summary>
    private readonly MethodInfo flyToPoint;

    /// <summary>Reflected UniPilot.ActionFlyOrbit method.</summary>
    private readonly MethodInfo flyOrbit;

    /// <summary>Reflected UniPilot.ActionFlySpeedKtWithoutAB method.</summary>
    private readonly MethodInfo speedWithoutAfterburner;

    /// <summary>Reflected UniPilot.ActionFlySpeedKtWithAB method, when available.</summary>
    private readonly MethodInfo speedWithAfterburner;

    /// <summary>Pitch field from ActionFlyToStaticPoint's return tuple.</summary>
    private readonly FieldInfo flyToPointPitch;

    /// <summary>Yaw field from ActionFlyToStaticPoint's return tuple.</summary>
    private readonly FieldInfo flyToPointYaw;

    /// <summary>Roll field from ActionFlyToStaticPoint's return tuple.</summary>
    private readonly FieldInfo flyToPointRoll;

    /// <summary>Pitch field from ActionFlyOrbit's return tuple.</summary>
    private readonly FieldInfo flyOrbitPitch;

    /// <summary>Roll field from ActionFlyOrbit's return tuple.</summary>
    private readonly FieldInfo flyOrbitRoll;

    /// <summary>Throttle field from ActionFlySpeedKtWithAB's return tuple.</summary>
    private readonly FieldInfo speedWithAfterburnerThrottle;

    /// <summary>Afterburner field from ActionFlySpeedKtWithAB's return tuple.</summary>
    private readonly FieldInfo speedWithAfterburnerAfterburner;

    /// <summary>Reusable argument buffer for ActionFlyToStaticPoint invocation.</summary>
    private readonly object[] flyToPointArgs = new object[6];

    /// <summary>Reusable argument buffer for ActionFlyOrbit invocation.</summary>
    private readonly object[] flyOrbitArgs = new object[2];

    /// <summary>Reusable argument buffer for speed-control invocations.</summary>
    private readonly object[] speedArgs = new object[3];

    private NativePilotBridge(
        UniPilot pilot,
        MethodInfo flyToPoint,
        MethodInfo flyOrbit,
        MethodInfo speedWithoutAfterburner,
        MethodInfo speedWithAfterburner)
    {
        this.pilot = pilot;
        this.flyToPoint = flyToPoint;
        this.flyOrbit = flyOrbit;
        this.speedWithoutAfterburner = speedWithoutAfterburner;
        this.speedWithAfterburner = speedWithAfterburner;

        flyToPointPitch = RequireTupleField(flyToPoint, 1);
        flyToPointYaw = RequireTupleField(flyToPoint, 2);
        flyToPointRoll = RequireTupleField(flyToPoint, 3);
        flyOrbitPitch = RequireTupleField(flyOrbit, 1);
        flyOrbitRoll = RequireTupleField(flyOrbit, 2);

        if (speedWithAfterburner != null)
        {
            speedWithAfterburnerThrottle = RequireTupleField(speedWithAfterburner, 1);
            speedWithAfterburnerAfterburner = RequireTupleField(speedWithAfterburner, 2);
        }
    }

    public static NativePilotBridge Create(UniAircraft aircraft, out string error)
    {
        error = null;

        try
        {
            MethodInfo flyToPoint = FindMethod(
                "ActionFlyToStaticPoint",
                typeof(Vector3),
                typeof(bool),
                typeof(bool),
                typeof(bool),
                typeof(float),
                typeof(float));

            MethodInfo flyOrbit = FindMethod("ActionFlyOrbit", typeof(float), typeof(float));

            MethodInfo speedWithoutAfterburner = FindMethod(
                "ActionFlySpeedKtWithoutAB",
                typeof(float),
                typeof(bool),
                typeof(float));

            MethodInfo speedWithAfterburner = FindMethod(
                "ActionFlySpeedKtWithAB",
                typeof(float),
                typeof(bool),
                typeof(float));

            if (flyToPoint == null || flyOrbit == null || speedWithoutAfterburner == null)
            {
                error = "UniPilot control methods were not found. This game build is not supported.";
                return null;
            }

            var pilot = new UniPilot(aircraft);
            return new NativePilotBridge(
                pilot,
                flyToPoint,
                flyOrbit,
                speedWithoutAfterburner,
                speedWithAfterburner);
        }
        catch (Exception exception)
        {
            error = exception.GetType().Name + ": " + exception.Message;
            return null;
        }
    }

    public void UpdateGForces(float deltaTime)
    {
        pilot.UpdateGForces(deltaTime);
    }

    public (float pitch, float yaw, float roll) FlyToPoint(Vector3 point, float deltaTime, float maxPitchPower)
    {
        flyToPointArgs[0] = point;
        flyToPointArgs[1] = true;
        flyToPointArgs[2] = false;
        flyToPointArgs[3] = true;
        flyToPointArgs[4] = maxPitchPower;
        flyToPointArgs[5] = deltaTime;

        object result = flyToPoint.Invoke(pilot, flyToPointArgs);
        return (
            ReadFloat(flyToPointPitch, result),
            ReadFloat(flyToPointYaw, result),
            ReadFloat(flyToPointRoll, result));
    }

    public (float pitch, float roll) FlyOrbit(float targetAltitudeLocal, float deltaTime)
    {
        flyOrbitArgs[0] = targetAltitudeLocal;
        flyOrbitArgs[1] = deltaTime;

        object result = flyOrbit.Invoke(pilot, flyOrbitArgs);
        return (
            ReadFloat(flyOrbitPitch, result),
            ReadFloat(flyOrbitRoll, result));
    }

    public float Speed(float targetSpeedKt, bool useIndicatedSpeed, float deltaTime)
    {
        speedArgs[0] = targetSpeedKt;
        speedArgs[1] = useIndicatedSpeed;
        speedArgs[2] = deltaTime;

        object result = speedWithoutAfterburner.Invoke(pilot, speedArgs);
        return Convert.ToSingle(result);
    }

    public (float throttle, float afterburner) SpeedWithAfterburner(
        float targetSpeedKt,
        bool useIndicatedSpeed,
        float deltaTime)
    {
        if (speedWithAfterburner == null)
        {
            return (Speed(targetSpeedKt, useIndicatedSpeed, deltaTime), 0f);
        }

        speedArgs[0] = targetSpeedKt;
        speedArgs[1] = useIndicatedSpeed;
        speedArgs[2] = deltaTime;

        object result = speedWithAfterburner.Invoke(pilot, speedArgs);
        return (
            ReadFloat(speedWithAfterburnerThrottle, result),
            ReadFloat(speedWithAfterburnerAfterburner, result));
    }

    private static MethodInfo FindMethod(string name, params Type[] parameterTypes)
    {
        return typeof(UniPilot).GetMethod(
            name,
            PrivateInstance,
            null,
            parameterTypes,
            null);
    }

    private static FieldInfo RequireTupleField(MethodInfo method, int itemNumber)
    {
        FieldInfo field = method.ReturnType.GetField("Item" + itemNumber);
        if (field == null)
        {
            throw new MissingFieldException(
                method.ReturnType.FullName,
                "Item" + itemNumber);
        }

        return field;
    }

    private static float ReadFloat(FieldInfo field, object tuple)
    {
        return Convert.ToSingle(field.GetValue(tuple));
    }
}
