using System;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Vehicles
{
    /// <summary>One car the player owns (saved with the game).</summary>
    [Serializable]
    public class OwnedCarData
    {
        public int id;
        /// <summary><see cref="CarModelInfo.id"/>.</summary>
        public string model;
        /// <summary><see cref="CarPaint.id"/>.</summary>
        public string paint;
        public string plate;
        /// <summary>In a garage (true) or out in the city at <see cref="position"/>.</summary>
        public bool stored = true;
        /// <summary>Name of the garage it was last stored at (for the garage terminal).</summary>
        public string garage;
        public Vector3 position;
        public float yaw;
        /// <summary>DateTime ticks.</summary>
        public long bought;
        /// <summary>Mechanic work (<see cref="CarMods"/>): rims id, window tint level, underglow id ("" = none).</summary>
        public string rims = "";
        public int tint;
        public string underglow = "";
        /// <summary>Performance upgrade levels (0 = stock .. <see cref="CarMods.MaxLevel"/>).</summary>
        public int engine, turbo, tires, brakes;
        /// <summary>Health lost (0 = like new .. <see cref="CarDamage.Max"/> = broken down). Old saves load as 0.</summary>
        public float damage;

        public CarModelInfo Info => CarCatalog.Find(model);
        public CarPaint Paint => CarCatalog.Paint(paint);
        public string DisplayName => Info != null ? Info.name : "Car";
    }

    /// <summary>
    /// Marks a car in the world as somebody's own car: yours (simulated here, on your map) or, in co-op, a copy of
    /// a friend's car (locked: only they can drive it, but you can ride along).
    /// </summary>
    [DisallowMultipleComponent]
    public class OwnedVehicle : MonoBehaviour
    {
        public int carId;
        public byte owner = 255;
        public string ownerName = "";
        public string plate = "";
        public string modelId = "";
        public string paintId = "";
        /// <summary>Mechanic look (<see cref="CarMods.StyleOf"/>): rims|tint|glow.</summary>
        public string style = "";
        /// <summary>A copy of another player's car (co-op).</summary>
        public bool mirror;
        public CityVehicle Vehicle { get; internal set; }
    }

    /// <summary>
    /// Every car the player owns: buying (<see cref="Add"/>), taking them out (<see cref="Spawn"/>), putting them away
    /// (<see cref="Store"/>), saving and loading. Bought cars never go back into the traffic and only their owner can
    /// drive them. Co-op shares them through <see cref="Spawned"/> / <see cref="Removed"/> and the mirror methods.
    /// </summary>
    public static class OwnedCars
    {
        /// <summary>Co-op network numbers for players' own cars start here (traffic cars use 0..few hundred).</summary>
        public const int NetIndexBase = 40000;

        static readonly List<OwnedCarData> _cars = new List<OwnedCarData>();
        static readonly Dictionary<int, CityVehicle> _spawned = new Dictionary<int, CityVehicle>();
        static readonly Dictionary<int, CityVehicle> _mirrors = new Dictionary<int, CityVehicle>();
        static int _nextId = 1;
        static Transform _root;

        /// <summary>The list or a car's place changed (garage terminal, map).</summary>
        public static event Action Changed;
        /// <summary>One of your cars appeared in the world (bought, taken out of a garage, loaded). Co-op shares it.</summary>
        public static event Action<CityVehicle, OwnedCarData> Spawned;
        /// <summary>One of your cars left the world (stored). Co-op removes the copies.</summary>
        public static event Action<CityVehicle, OwnedCarData> Removed;
        /// <summary>A car was bought.</summary>
        public static event Action<OwnedCarData> Bought;
        /// <summary>A car out in the world was restyled at a mechanic (co-op re-sends its look).</summary>
        public static event Action<CityVehicle, OwnedCarData> Restyled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _cars.Clear();
            _spawned.Clear();
            _mirrors.Clear();
            _nextId = 1;
            _root = null;
            Changed = null;
            Spawned = null;
            Removed = null;
            Bought = null;
            Restyled = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            // Other players' cars: only they can take the wheel.
            CityVehicle.LockedReason = v =>
            {
                var o = v != null ? v.GetComponent<OwnedVehicle>() : null;
                return o != null && o.mirror ? (string.IsNullOrEmpty(o.ownerName) ? "Locked (someone's car)" : "Locked (" + o.ownerName + "'s car)") : null;
            };
        }

        public static IReadOnlyList<OwnedCarData> All => _cars;
        public static int Count => _cars.Count;

        /// <summary>The car in the world for one of your cars (null while it's stored).</summary>
        public static CityVehicle VehicleOf(OwnedCarData c)
        {
            if (c == null || !_spawned.TryGetValue(c.id, out var v)) return null;
            if (v == null) { _spawned.Remove(c.id); return null; }
            return v;
        }

        public static OwnedCarData Find(int id) => _cars.Find(c => c.id == id);

        /// <summary>Which of your cars this is (null for traffic / stolen cars and friends' cars).</summary>
        public static OwnedCarData DataOf(CityVehicle v)
        {
            if (v == null) return null;
            var o = v.GetComponent<OwnedVehicle>();
            return o != null && !o.mirror ? Find(o.carId) : null;
        }

        public static bool IsMine(CityVehicle v) => DataOf(v) != null;

        /// <summary>Your cars that are out in the city right now.</summary>
        public static IEnumerable<(OwnedCarData data, CityVehicle vehicle)> OutInWorld()
        {
            foreach (var c in _cars)
            {
                var v = VehicleOf(c);
                if (v != null) yield return (c, v);
            }
        }

        // ================================================================== buying / spawning / storing

        /// <summary>Adds a newly bought car (stored until it's delivered).</summary>
        public static OwnedCarData Add(CarModelInfo model, CarPaint paint)
        {
            var c = new OwnedCarData
            {
                id = _nextId++,
                model = model.id,
                paint = paint.id,
                plate = NewPlate(),
                stored = true,
                bought = DateTime.Now.Ticks,
            };
            _cars.Add(c);
            try { Bought?.Invoke(c); } catch (Exception e) { Debug.LogException(e); }
            RaiseChanged();
            return c;
        }

        /// <summary>
        /// Puts one of your cars in the world at a pose (parked, under this game's physics). With
        /// <paramref name="scripted"/> it starts frozen for a script to move (the garage lift).
        /// </summary>
        public static CityVehicle Spawn(OwnedCarData c, Vector3 position, Quaternion rotation, bool scripted = false)
        {
            if (c == null) return null;
            var existing = VehicleOf(c);
            if (existing != null) return existing;
            var info = c.Info ?? CarCatalog.Models[0];
            var v = Create(info, c.Paint, "My " + info.name + " [" + c.plate + "]", position, rotation);
            var o = v.gameObject.AddComponent<OwnedVehicle>();
            o.carId = c.id;
            o.owner = CityNet.LocalId;
            o.plate = c.plate;
            o.modelId = c.model;
            o.paintId = c.paint;
            o.style = CarMods.StyleOf(c);
            o.Vehicle = v;
            v.NetIndex = NetIndexFor(CityNet.LocalId, c.id);
            v.OwnerId = CityNet.Role == CityNet.NetRole.Offline ? (byte)255 : CityNet.LocalId;
            v.scriptedPose = scripted;
            v.EnterLocal(Vector3.zero);
            if (scripted) v.Body.isKinematic = true;
            CarCatalog.Tune(v, info, c);
            CarMods.ApplyLook(v, c);
            v.SetLights(false);
            var marker = MinimapMarker.Add(v.gameObject, MinimapIcon.Car, c.Paint.Swatch, "", "My " + info.name, clampToEdge: false, size: 22f, priority: 20);
            marker.rotateWithObject = true;
            marker.category = MapCategory.MyCars;
            _spawned[c.id] = v;
            c.stored = false;
            c.position = position;
            c.yaw = rotation.eulerAngles.y;
            try { Spawned?.Invoke(v, c); } catch (Exception e) { Debug.LogException(e); }
            // Dents and all, as it was left (after Spawned, so co-op friends already have their copy to show it on).
            if (c.damage > 0.01f) CarDamage.Of(v).Set(CarDamage.Max - c.damage);
            RaiseChanged();
            return v;
        }

        /// <summary>
        /// A car's paint, mods or upgrades changed (mechanic): if it's out in the world, it changes there too (and for
        /// co-op friends).
        /// </summary>
        public static void Refit(OwnedCarData c)
        {
            if (c == null) return;
            var v = VehicleOf(c);
            if (v != null)
            {
                CarCatalog.Tune(v, c.Info, c);
                CarMods.ApplyLook(v, c);
                var o = v.GetComponent<OwnedVehicle>();
                if (o != null) { o.paintId = c.paint; o.style = CarMods.StyleOf(c); }
                var marker = v.GetComponent<MinimapMarker>();
                if (marker != null) marker.color = c.Paint.Swatch;
                try { Restyled?.Invoke(v, c); } catch (Exception e) { Debug.LogException(e); }
            }
            RaiseChanged();
        }

        /// <summary>Takes one of your cars out of the world into a garage (anyone inside gets out first).</summary>
        public static void Store(OwnedCarData c, string garageName)
        {
            if (c == null) return;
            var v = VehicleOf(c);
            _spawned.Remove(c.id);
            c.stored = true;
            if (!string.IsNullOrEmpty(garageName)) c.garage = garageName;
            if (v != null)
            {
                c.damage = CarDamage.Max - CarDamage.HealthOf(v);   // stored as it is
                if (CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == v) CityPlayerDriver.Local.Exit(true);
                try { Removed?.Invoke(v, c); } catch (Exception e) { Debug.LogException(e); }
                UnityEngine.Object.Destroy(v.gameObject);
            }
            RaiseChanged();
        }

        static CityVehicle Create(CarModelInfo info, CarPaint paint, string name, Vector3 position, Quaternion rotation)
        {
            CityRuntimeMaterials.Ensure();
            if (_root == null) _root = new GameObject("Owned Cars").transform;
            var v = CityVehicle.Create(info.Model, paint.Material, null, false, _root, name);
            v.transform.SetPositionAndRotation(position, rotation);
            v.Body.position = position;
            v.Body.rotation = rotation;
            return v;
        }

        /// <summary>
        /// A clear spot for a car near <paramref name="position"/>: tries there, then further along
        /// <paramref name="rotation"/>'s forward / back. Returns false if everything nearby is blocked.
        /// </summary>
        public static bool FindClearSpot(CarModelInfo info, ref Vector3 position, Quaternion rotation, float step = 6.5f, int tries = 5)
        {
            var fwd = rotation * Vector3.forward;
            for (int i = 0; i < tries; i++)
            {
                float off = i == 0 ? 0f : ((i + 1) / 2) * step * (i % 2 == 1 ? 1f : -1f);
                var p = position + fwd * off;
                if (IsClear(info, p, rotation)) { position = p; return true; }
            }
            return false;
        }

        /// <summary>No car, wall or person where a car of this type would stand.</summary>
        public static bool IsClear(CarModelInfo info, Vector3 position, Quaternion rotation)
        {
            var m = info.Model;
            if (m == null) return true;
            var half = new Vector3(m.HalfWidth + 0.15f, 0.65f, m.HalfLength + 0.25f);
            var center = position + rotation * new Vector3(0f, half.y + 0.35f, 0f);
            foreach (var col in Physics.OverlapBox(center, half, rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (col == null) continue;
                if (col.GetComponentInParent<CityVehicle>() != null) return false;
                if (col.GetComponentInParent<CharacterController>() != null) return false;
                // Ramps and low kerbs are fine; anything else solid at car height isn't.
                if (col.bounds.max.y > position.y + 0.6f) return false;
            }
            return true;
        }

        public static void RaiseChanged()
        {
            try { Changed?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }

        static string NewPlate()
        {
            const string L = "ABCDEFGHJKLMNPRSTUVWXYZ", D = "0123456789";
            var r = new System.Random(Environment.TickCount ^ (_nextId * 7919));
            string s;
            do s = "" + L[r.Next(L.Length)] + L[r.Next(L.Length)] + L[r.Next(L.Length)] + "-" + D[r.Next(10)] + D[r.Next(10)] + D[r.Next(10)] + D[r.Next(10)];
            while (_cars.Exists(c => c.plate == s));
            return s;
        }

        // ================================================================== saving

        /// <summary>Your cars for the save file (cars out in the city with where they are now).</summary>
        public static List<OwnedCarData> Capture()
        {
            var list = new List<OwnedCarData>(_cars.Count);
            foreach (var c in _cars)
            {
                var v = VehicleOf(c);
                if (v != null)
                {
                    c.position = v.transform.position;
                    c.yaw = v.transform.eulerAngles.y;
                    c.stored = false;
                    c.damage = CarDamage.Max - CarDamage.HealthOf(v);
                    // Lost under the world: towed back to a garage.
                    if (c.position.y < -30f) c.stored = true;
                }
                list.Add(Copy(c));
            }
            return list;
        }

        /// <summary>Loads your cars from a save (null = a new game: no cars) and parks the ones that were out.</summary>
        public static void Restore(List<OwnedCarData> saved)
        {
            foreach (var v in _spawned.Values) if (v != null) UnityEngine.Object.Destroy(v.gameObject);
            _spawned.Clear();
            _cars.Clear();
            _nextId = 1;
            if (saved != null)
                foreach (var s in saved)
                {
                    if (s == null || CarCatalog.Find(s.model) == null) continue;
                    var c = Copy(s);
                    _cars.Add(c);
                    _nextId = Mathf.Max(_nextId, c.id + 1);
                }
            foreach (var c in _cars)
            {
                if (c.stored) continue;
                var rot = Quaternion.Euler(0f, c.yaw, 0f);
                var pos = c.position;
                // The street changed under it, or something's parked there now: back to a garage.
                if (c.position.y < -30f || !IsClear(c.Info, pos, rot)) { c.stored = true; continue; }
                Spawn(c, pos, rot);
            }
            RaiseChanged();
        }

        static OwnedCarData Copy(OwnedCarData c) => new OwnedCarData
        {
            id = c.id, model = c.model, paint = c.paint, plate = c.plate, stored = c.stored, garage = c.garage,
            position = c.position, yaw = c.yaw, bought = c.bought,
            rims = c.rims ?? "", tint = c.tint, underglow = c.underglow ?? "",
            engine = c.engine, turbo = c.turbo, tires = c.tires, brakes = c.brakes,
            damage = Mathf.Clamp(c.damage, 0f, CarDamage.Max),
        };

        /// <summary>Health lost by one of your cars (live from the car when it's out, else from the record).</summary>
        public static float DamageOf(OwnedCarData c)
        {
            if (c == null) return 0f;
            var v = VehicleOf(c);
            return v != null ? CarDamage.Max - CarDamage.HealthOf(v) : Mathf.Clamp(c.damage, 0f, CarDamage.Max);
        }

        /// <summary>Repaired (or damaged): the record and, if it's out, the car itself.</summary>
        public static void SetDamage(OwnedCarData c, float damage)
        {
            if (c == null) return;
            c.damage = Mathf.Clamp(damage, 0f, CarDamage.Max);
            var v = VehicleOf(c);
            if (v != null) CarDamage.Of(v).Set(CarDamage.Max - c.damage);
            RaiseChanged();
        }

        // ================================================================== co-op

        /// <summary>Co-op network number of a player's car.</summary>
        public static int NetIndexFor(byte owner, int carId) => NetIndexBase + (owner == 255 ? 0 : owner) * 2000 + (carId % 2000);

        /// <summary>The local player's id changed (joined / left a session): renumber your cars.</summary>
        public static void Reindex()
        {
            foreach (var kv in _spawned)
            {
                var v = kv.Value;
                if (v == null) continue;
                v.NetIndex = NetIndexFor(CityNet.LocalId, kv.Key);
                v.OwnerId = CityNet.Role == CityNet.NetRole.Offline ? (byte)255 : CityNet.LocalId;
                var o = v.GetComponent<OwnedVehicle>();
                if (o != null) o.owner = CityNet.LocalId;
            }
        }

        /// <summary>Your cars out in the world (co-op announces them to friends who join).</summary>
        public static IEnumerable<(CityVehicle vehicle, OwnedCarData data)> SpawnedCars()
        {
            foreach (var kv in _spawned)
                if (kv.Value != null) yield return (kv.Value, Find(kv.Key));
        }

        /// <summary>Co-op: a copy of another player's car (moved by their game).</summary>
        public static CityVehicle SpawnMirror(byte owner, int netIndex, string modelId, string paintId, string plate, string ownerName, Vector3 position, Quaternion rotation,
                                              string style = null)
        {
            if (_mirrors.TryGetValue(netIndex, out var old) && old != null)
            {
                // Already here: it was restyled (paint, rims...).
                var oo = old.GetComponent<OwnedVehicle>();
                if (oo != null) { oo.paintId = paintId; oo.style = style ?? ""; }
                CarMods.ApplyStyle(old, paintId, style);
                return old;
            }
            var info = CarCatalog.Find(modelId) ?? CarCatalog.Models[0];
            var paint = CarCatalog.Paint(paintId);
            var v = Create(info, paint, (string.IsNullOrEmpty(ownerName) ? "Friend" : ownerName) + "'s " + info.name, position, rotation);
            var o = v.gameObject.AddComponent<OwnedVehicle>();
            o.mirror = true;
            o.owner = owner;
            o.ownerName = ownerName ?? "";
            o.plate = plate ?? "";
            o.modelId = info.id;
            o.paintId = paint.id;
            o.style = style ?? "";
            o.Vehicle = v;
            v.NetIndex = netIndex;
            v.EnterRemote();
            CityVehicles.SetRemote(v, owner, false);
            v.PushRemoteState(position, rotation, Vector3.zero, 0f, false, false, true);
            CarMods.ApplyStyle(v, paint.id, style);
            _mirrors[netIndex] = v;
            return v;
        }

        public static CityVehicle Mirror(int netIndex) => _mirrors.TryGetValue(netIndex, out var v) ? v : null;

        public static void RemoveMirror(int netIndex)
        {
            if (!_mirrors.TryGetValue(netIndex, out var v)) return;
            _mirrors.Remove(netIndex);
            if (v == null) return;
            if (CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == v) CityPlayerDriver.Local.Exit(true);
            UnityEngine.Object.Destroy(v.gameObject);
        }

        /// <summary>Removes the copies of one player's cars (255 = everyone's), e.g. when they leave.</summary>
        public static void RemoveMirrors(byte owner = 255)
        {
            var gone = new List<int>();
            foreach (var kv in _mirrors)
            {
                if (owner != 255 && kv.Value != null && kv.Value.GetComponent<OwnedVehicle>()?.owner != owner) continue;
                gone.Add(kv.Key);
            }
            foreach (int idx in gone) RemoveMirror(idx);
        }

        /// <summary>Is this net index one of the friends' cars we have copies of?</summary>
        public static bool IsMirrorIndex(int netIndex) => _mirrors.ContainsKey(netIndex);
    }
}
