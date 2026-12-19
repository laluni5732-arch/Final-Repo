using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// The trunk of a car, as far as bodies go: a spot at the back you look at to put the body you're carrying in, or to
    /// take the one in there out, and a lid that swings up while that happens.
    ///
    /// Only the cars near a hunter who's carrying a body (or that have a body in them) get one (<see cref="BodyCarrier"/>
    /// makes them), so the traffic doesn't each carry an extra collider. The trigger lives on its own object that follows
    /// the car (the car's physics never sees it); the lid is a plain panel drawn on the car while it's open.
    /// </summary>
    [DefaultExecutionOrder(450)]
    public sealed class CarTrunk : CityInteractable
    {
        static readonly Dictionary<CityVehicle, CarTrunk> Trunks = new Dictionary<CityVehicle, CarTrunk>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Trunks.Clear();

        /// <summary>The trunk made for <paramref name="car"/> (null: none yet).</summary>
        public static CarTrunk For(CityVehicle car) =>
            car != null && Trunks.TryGetValue(car, out var t) && t != null ? t : null;

        /// <summary>The trunk of <paramref name="car"/>, made if needed (null for bikes).</summary>
        public static CarTrunk Ensure(CityVehicle car)
        {
            if (car == null || car.Model == null || car.Model.twoWheeler) return null;
            var t = For(car);
            if (t != null) return t;
            var go = new GameObject("Trunk - " + car.name);
            go.layer = 2;   // Ignore Raycast: only the interaction look-around (every layer) finds it
            t = go.AddComponent<CarTrunk>();
            t.Init(car);
            Trunks[car] = t;
            return t;
        }

        /// <summary>Every trunk there is (into <paramref name="into"/>).</summary>
        public static void Collect(List<CarTrunk> into)
        {
            into.Clear();
            foreach (var t in Trunks.Values) into.Add(t);
        }

        public CityVehicle Car { get; private set; }
        /// <summary>The body in this car's trunk (null: empty).</summary>
        public BountyBody Body
        {
            get
            {
                if (Car == null) return null;
                foreach (var b in BountyBody.All.Values)
                    if (b != null && b.Mode == BodyMode.Trunk && b.Vehicle == Car) return b;
                return null;
            }
        }
        public bool IsOpen => _open;
        /// <summary>Shut and not moving: safe to take away.</summary>
        public bool IsIdle => !_open && _lidAngle <= 0.01f && _closeAt < 0f;

        BoxCollider _box;
        Transform _hinge, _lid, _cavity;
        float _lidAngle, _closeAt = -1f;
        bool _open;
        Vector3 _boxCenter;

        const float OpenAngle = 68f;
        const float Swing = 0.35f;   // seconds to open / shut

        static Mesh _cube;

        void Init(CityVehicle car)
        {
            Car = car;
            var m = car.Model;
            var box = m.lowerBox;
            // From just behind the bumper to the back of the rear window, a little above the deck: what you look at.
            _boxCenter = new Vector3(0f, box.max.y + 0.05f, box.min.z + 0.35f);
            _box = gameObject.AddComponent<BoxCollider>();
            _box.isTrigger = true;
            _box.size = new Vector3(Mathf.Max(0.8f, m.width * 0.8f), 0.7f, 1.0f);
            Follow();
        }

        void LateUpdate()
        {
            if (Car == null) { Remove(); return; }
            Follow();
            if (_closeAt >= 0f && Time.time >= _closeAt) { _closeAt = -1f; Close(); }
            float goal = _open ? OpenAngle : 0f;
            if (!Mathf.Approximately(_lidAngle, goal))
            {
                _lidAngle = Mathf.MoveTowards(_lidAngle, goal, OpenAngle / Swing * Time.deltaTime);
                PoseLid();
            }
        }

        void Follow()
        {
            var ct = Car.transform;
            transform.SetPositionAndRotation(ct.TransformPoint(_boxCenter), ct.rotation);
            bool on = Car.gameObject.activeInHierarchy && !Car.DistantTraffic;
            if (_box.enabled != on) _box.enabled = on;
        }

        // ================================================================== prompt

        public override string Prompt
        {
            get
            {
                if (Car == null || !Car.gameObject.activeInHierarchy) return null;
                var c = BodyCarrier.Local;
                if (c == null || c.Busy) return null;
                var inside = Body;
                var held = c.Holding;
                if (held != null && held.CarriedOnFootByLocal)
                {
                    if (!Usable(Car)) return null;
                    return inside != null ? "There's already a body in this trunk" : "Put " + held.Definition.subjectName + "'s body in the trunk";
                }
                if (held == null && inside != null && Car.Speed < 1f)
                {
                    if (inside.GrabPending) return "...";
                    return "Take " + inside.Definition.subjectName + "'s body out of the trunk";
                }
                return null;
            }
        }

        /// <summary>A car whose trunk you can use: standing still, and not one somebody's driving through traffic.</summary>
        static bool Usable(CityVehicle car)
        {
            if (car.Model == null || car.Model.twoWheeler) return false;
            if (car.interactionProxy != null) return false;   // a taxi: not yours
            if (car.Speed > 1f) return false;
            if (car.State == CityVehicle.Mode.Traffic && car.Occupant != null) return false;   // someone's at the wheel
            return true;
        }

        public override void Interact()
        {
            var c = BodyCarrier.Local;
            if (c == null || Car == null) return;
            var held = c.Holding;
            if (held != null && held.CarriedOnFootByLocal && Body != null) return;   // full: the prompt says so
            if (held != null && held.CarriedOnFootByLocal && !Usable(Car)) return;
            c.UseTrunk(this);
        }

        // ================================================================== the lid

        public void Open()
        {
            _open = true;
            _closeAt = -1f;
            EnsureLid();
            BountyFX.Sound(BountyFX.Thud, transform.position, 0.35f, 1.7f);
        }

        public void Close()
        {
            _open = false;
            _closeAt = -1f;
        }

        /// <summary>Opens now and shuts by itself after <paramref name="seconds"/>.</summary>
        public void CloseSoon(float seconds)
        {
            if (!_open) Open();
            _closeAt = Time.time + Mathf.Max(0f, seconds);
        }

        /// <summary>Takes the trunk away (the lid off the car, the prompt gone). The body in it stays where it is.</summary>
        public void Remove()
        {
            if (Car != null && Trunks.TryGetValue(Car, out var t) && t == this) Trunks.Remove(Car);
            if (_hinge != null) Destroy(_hinge.gameObject);
            if (_cavity != null) Destroy(_cavity.gameObject);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (Car != null && Trunks.TryGetValue(Car, out var t) && t == this) Trunks.Remove(Car);
            if (_hinge != null) Destroy(_hinge.gameObject);
            if (_cavity != null) Destroy(_cavity.gameObject);
        }

        void EnsureLid()
        {
            if (_hinge != null || Car == null) return;
            if (_cube == null)
            {
                var prim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _cube = prim.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(prim);
            }
            var m = Car.Model;
            var box = m.lowerBox;
            float len = Mathf.Min(0.95f, box.size.z * 0.24f);
            float w = box.size.x * 0.84f;
            var frame = Car.RideFrame;

            // The lid: a painted panel hinged at its front edge (by the rear window), swinging up.
            _hinge = new GameObject("Trunk Lid Hinge").transform;
            _hinge.SetParent(frame, false);
            _hinge.localPosition = new Vector3(0f, box.max.y + 0.014f, box.min.z + len);
            _lid = Panel("Trunk Lid", _hinge, new Vector3(0f, 0.012f, -len * 0.5f), new Vector3(w, 0.035f, len), PaintOf(Car));

            // The dark opening under it while it's up.
            _cavity = Panel("Trunk Opening", frame, new Vector3(0f, box.max.y + 0.006f, box.min.z + len * 0.5f + 0.02f),
                            new Vector3(w * 0.94f, 0.01f, len * 0.9f), CityRuntimeMaterials.Underbody);
            PoseLid();
        }

        static Transform Panel(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = _cube;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go.transform;
        }

        /// <summary>The car's paint (its body's Paint submesh).</summary>
        static Material PaintOf(CityVehicle car)
        {
            var m = car.Model;
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name != "Body") continue;
                var mats = r.sharedMaterials;
                if (m.bodySlots != null)
                    for (int i = 0; i < m.bodySlots.Length && i < mats.Length; i++)
                        if (m.bodySlots[i] == CityCarFactory.Slot.Paint && mats[i] != null) return mats[i];
                if (mats.Length > 0) return mats[0];
            }
            return CityRuntimeMaterials.TrimBlack;
        }

        void PoseLid()
        {
            if (_hinge == null) return;
            bool show = _lidAngle > 0.5f;
            _hinge.localRotation = Quaternion.Euler(_lidAngle, 0f, 0f);   // + lifts the back edge
            if (_hinge.gameObject.activeSelf != show) _hinge.gameObject.SetActive(show);
            if (_cavity != null && _cavity.gameObject.activeSelf != show) _cavity.gameObject.SetActive(show);
        }

        // ================================================================== for tests

        /// <summary>How far the lid is up (degrees).</summary>
        public float LidAngle => _lidAngle;
    }
}
