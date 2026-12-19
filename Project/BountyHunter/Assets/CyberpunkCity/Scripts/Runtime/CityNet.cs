using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Hooks between the city's shared world (elevators, traffic, traffic lights, cars, doors) and a multiplayer
    /// layer. Offline (the default) everything simulates locally. In a co-op session the host's game is the
    /// authority for the world: guests send their requests (elevator buttons, "I want to drive that car") to the
    /// host and show the host's state. The co-op module (Coop.CoopWorld) fills these hooks in; the city never
    /// depends on it.
    /// </summary>
    public static class CityNet
    {
        public enum NetRole { Offline, Host, Client }

        /// <summary>Offline / hosting a world / a guest in someone else's world.</summary>
        public static NetRole Role { get; set; }
        public static bool IsClient => Role == NetRole.Client;
        public static bool IsHost => Role == NetRole.Host;
        /// <summary>This game decides what the world does (offline or host).</summary>
        public static bool Authority => Role != NetRole.Client;

        /// <summary>
        /// Shared world clock in seconds (traffic-light timing). Advanced by the traffic system every frame;
        /// a guest's clock is pulled onto the host's.
        /// </summary>
        public static double Clock;

        /// <summary>Other people walking around this world (co-op avatars). Doors, elevator door sensors and traffic react to them.</summary>
        public static readonly List<Transform> OtherPlayers = new List<Transform>();

        /// <summary>Guest: an elevator button was pressed (elevator index, <see cref="CityElevatorButton.Kind"/>, stop). The host presses it.</summary>
        public static Action<int, int, int> ElevatorPress;

        /// <summary>
        /// Co-op: the local player wants to drive a car. Return true if the network takes care of it (the host
        /// decides who gets the wheel and answers through <see cref="CityVehicles.SetOwner"/>); false = just do it.
        /// </summary>
        public static Func<CityVehicle, bool> DriveRequest;

        /// <summary>Co-op: the local player got out of a car.</summary>
        public static Action<CityVehicle> DriveExited;

        /// <summary>
        /// Co-op: the local player wants to ride along in a car someone else drives. Return true while the host
        /// decides (it answers through <see cref="CityVehicles.SetPassengers"/>). Null offline (nobody to ride with).
        /// </summary>
        public static Func<CityVehicle, bool> RideRequest;

        /// <summary>Co-op: the local player got out of a passenger seat.</summary>
        public static Action<CityVehicle> RideExited;

        /// <summary>This game's player id in seat tables (0 offline and for the host).</summary>
        public static byte LocalId;

        /// <summary>Co-op: our car knocked a car out of the traffic (it now rolls under our physics).</summary>
        public static Action<CityVehicle> KnockedLoose;

        /// <summary>Host: an abandoned car went back into the traffic at (lane, position along the lane).</summary>
        public static Action<CityVehicle, int, float> VehicleRecycled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Role = NetRole.Offline;
            Clock = 0;
            OtherPlayers.Clear();
            ElevatorPress = null;
            DriveRequest = null;
            DriveExited = null;
            RideRequest = null;
            RideExited = null;
            LocalId = 0;
            KnockedLoose = null;
            VehicleRecycled = null;
        }

        public static void RegisterPlayer(Transform t)
        {
            if (t != null && !OtherPlayers.Contains(t)) OtherPlayers.Add(t);
        }

        public static void UnregisterPlayer(Transform t) => OtherPlayers.Remove(t);

        /// <summary>Is any person (the local player or another player) within <paramref name="radius"/> of a point? Vertical distance counts half.</summary>
        public static bool AnyoneNear(Vector3 point, float radius)
        {
            float r2 = radius * radius;
            var local = CityPlayerController.Active;
            if (local != null)
            {
                var d = local.transform.position - point;
                d.y *= 0.5f;
                if (d.sqrMagnitude < r2) return true;
            }
            for (int i = OtherPlayers.Count - 1; i >= 0; i--)
            {
                var t = OtherPlayers[i];
                if (t == null) { OtherPlayers.RemoveAt(i); continue; }
                if (!t.gameObject.activeInHierarchy) continue;
                var d = t.position - point;
                d.y *= 0.5f;
                if (d.sqrMagnitude < r2) return true;
            }
            return false;
        }

        /// <summary>Feet positions of every person in the world (local player first). Reuses <paramref name="into"/>.</summary>
        public static List<Vector3> PeoplePositions(List<Vector3> into)
        {
            into.Clear();
            var local = CityPlayerController.Active;
            if (local != null && local.isActiveAndEnabled) into.Add(local.transform.position);
            for (int i = OtherPlayers.Count - 1; i >= 0; i--)
            {
                var t = OtherPlayers[i];
                if (t == null) { OtherPlayers.RemoveAt(i); continue; }
                if (t.gameObject.activeInHierarchy) into.Add(t.position);
            }
            return into;
        }
    }
}
