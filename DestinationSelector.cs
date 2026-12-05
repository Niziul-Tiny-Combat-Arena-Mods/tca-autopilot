using System.Collections.Generic;
using Falcon.Factions;
using Falcon.Game2;
using Falcon.Game2.Arena2;
using Falcon.Targeting;
using Falcon.UniversalAircraft;
using UnityEngine;

namespace tca_autopilot;

internal sealed class NavDestination
{
    public Target Target { get; }
    public StrategicTarget2 StrategicTarget { get; }
    public string Name { get; }

    public NavDestination(Target target, string name)
    {
        Target = target;
        Name = name;
    }

    public NavDestination(StrategicTarget2 target, string name)
    {
        StrategicTarget = target;
        Name = name;
    }

    public bool IsValid
    {
        get
        {
            if (Target != null)
            {
                return Target.IsTargetable;
            }

            return StrategicTarget != null && !StrategicTarget.IsTargetDestroyed;
        }
    }

    public Vector3 Position
    {
        get
        {
            if (Target != null)
            {
                return Target.Position;
            }

            if (StrategicTarget != null)
            {
                return StrategicTarget.transform.position;
            }

            return Vector3.zero;
        }
    }

    public float HorizontalDistanceTo(Vector3 position)
    {
        Vector3 destination = Position;
        float dx = destination.x - position.x;
        float dz = destination.z - position.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}

internal sealed class DestinationSelector
{
    private StrategicTarget2 lastAirfield;

    public NavDestination LockedOrNearest(UniAircraft aircraft)
    {
        return TryLockedTarget(aircraft) ?? NearestAirfield(aircraft);
    }

    public NavDestination TryLockedTarget(UniAircraft aircraft)
    {
        if (aircraft == null || aircraft.Radar == null || !aircraft.Radar.IsLocked)
        {
            return null;
        }

        Target locked = aircraft.Radar.LockedTarget;
        if (locked == null || !locked.IsTargetable)
        {
            return null;
        }

        return new NavDestination(locked, GetName(locked));
    }

    public NavDestination NearestAirfield(UniAircraft aircraft)
    {
        List<StrategicTarget2> airfields = GetFriendlyAirfields(aircraft);
        if (airfields.Count == 0)
        {
            lastAirfield = null;
            return null;
        }

        lastAirfield = airfields[0];
        return new NavDestination(lastAirfield, GetName(lastAirfield));
    }

    public NavDestination NextAirfield(UniAircraft aircraft)
    {
        List<StrategicTarget2> airfields = GetFriendlyAirfields(aircraft);
        if (airfields.Count == 0)
        {
            lastAirfield = null;
            return null;
        }

        int index = 0;
        if (lastAirfield != null)
        {
            int current = airfields.IndexOf(lastAirfield);
            if (current >= 0)
            {
                index = (current + 1) % airfields.Count;
            }
        }

        lastAirfield = airfields[index];
        return new NavDestination(lastAirfield, GetName(lastAirfield));
    }

    private static List<StrategicTarget2> GetFriendlyAirfields(UniAircraft aircraft)
    {
        var airfields = new List<StrategicTarget2>();
        List<StrategicTarget2> allTargets = StrategicTarget2.AllLoadedTarget;
        if (aircraft == null || allTargets == null)
        {
            return airfields;
        }

        Coalition ownCoalition = GetOwnCoalition(aircraft);
        Vector3 position = aircraft.transform.position;

        for (int i = 0; i < allTargets.Count; i++)
        {
            StrategicTarget2 target = allTargets[i];
            if (target == null || !target.HasAirfield || target.Faction == null)
            {
                continue;
            }

            if (target.Coalition != ownCoalition || target.IsTargetDestroyed)
            {
                continue;
            }

            airfields.Add(target);
        }

        airfields.Sort((a, b) => HorizontalSqrDistance(a.transform.position, position)
            .CompareTo(HorizontalSqrDistance(b.transform.position, position)));

        return airfields;
    }

    private static float HorizontalSqrDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private static Coalition GetOwnCoalition(UniAircraft aircraft)
    {
        if (aircraft != null && aircraft.Target != null)
        {
            return aircraft.Target.Coalition;
        }

        FlightGame game = FlightGame.Instance;
        if (game != null)
        {
            return game.PlayerCoalition;
        }

        return Coalition.Blue;
    }

    private static string GetName(StrategicTarget2 target)
    {
        if (!string.IsNullOrEmpty(target.HudName))
        {
            return target.HudName;
        }

        if (!string.IsNullOrEmpty(target.DisplayName))
        {
            return target.DisplayName;
        }

        return target.name;
    }

    private static string GetName(Target target)
    {
        if (target != null && !string.IsNullOrEmpty(target.name))
        {
            return target.name;
        }

        return target != null ? target.TargetType.ToString() : "TARGET";
    }
}
