using System;
using System.Collections.Generic;
using UnityEngine;

namespace Districts
{
    public enum FacilityKind { Police, Hospital, Hotel, Jail, Casino, House }

    /// <summary>A police station, hospital, hotel, jail, casino or house the city generator built.</summary>
    public sealed class Facility
    {
        public FacilityKind kind;
        public ZoneId zone;
        /// <summary>Stable id (same in every co-op game and every session with the same city seed).</summary>
        public string id;
        public string name;
        public Transform root;
        /// <summary>Entrance (floor level, on the threshold) and the way out.</summary>
        public Vector3 door, outward;
        /// <summary>Street level in front of the entrance (on the road edge).</summary>
        public Vector3 curb;
        /// <summary>Hospital beds, hotel / house beds: where a body lies (position = mattress top, rotation = head → feet along forward).</summary>
        public readonly List<Pose> beds = new List<Pose>();
        /// <summary>Houses: the asking price.</summary>
        public long price;
        /// <summary>Houses: number shown on the sign; hotels: room count.</summary>
        public int number;
        /// <summary>Where to stand after getting out of bed (by each bed, same order).</summary>
        public readonly List<Pose> standSpots = new List<Pose>();
        /// <summary>Jails and police stations: holding cells (floor centre, facing out through the bars).</summary>
        public readonly List<Pose> cells = new List<Pose>();
        /// <summary>Houses: the garage (car lift) that belongs to it, if any.</summary>
        public Vehicles.PublicGarage garage;

        public string ZoneName => CityZones.Get(zone).displayName;
    }

    /// <summary>Every facility in the current city. Filled by the generator, cleared when it rebuilds.</summary>
    public static class CityFacilities
    {
        static readonly List<Facility> _all = new List<Facility>();
        public static IReadOnlyList<Facility> All => _all;

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _all.Clear(); Changed = null; }

        public static void Clear() { _all.Clear(); Changed?.Invoke(); }

        public static void Register(Facility f)
        {
            if (f == null) return;
            _all.RemoveAll(x => x.id == f.id);
            _all.Add(f);
            Changed?.Invoke();
        }

        public static Facility Find(string id) => string.IsNullOrEmpty(id) ? null : _all.Find(f => f.id == id);

        public static IEnumerable<Facility> OfKind(FacilityKind kind)
        {
            foreach (var f in _all) if (f.kind == kind) yield return f;
        }

        /// <summary>The nearest facility of a kind (optionally only in <paramref name="zone"/>).</summary>
        public static Facility Nearest(FacilityKind kind, Vector3 from, ZoneId? zone = null)
        {
            Facility best = null;
            float bestD = float.MaxValue;
            foreach (var f in _all)
            {
                if (f.kind != kind || (zone.HasValue && f.zone != zone.Value)) continue;
                float d = (f.door - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        /// <summary>The hospital for someone who went down at <paramref name="at"/>: the one in that zone, else the nearest.</summary>
        public static Facility HospitalFor(Vector3 at) =>
            Nearest(FacilityKind.Hospital, at, CityZones.ZoneAt(at)) ?? Nearest(FacilityKind.Hospital, at);
    }
}
