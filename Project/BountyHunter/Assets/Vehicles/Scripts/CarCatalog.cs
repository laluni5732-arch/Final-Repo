using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;

namespace Vehicles
{
    /// <summary>A car you can buy at a dealership. Ids are saved with the player's cars: don't change them.</summary>
    public sealed class CarModelInfo
    {
        public string id;
        public CityCarFactory.Kind kind;
        public string name;
        public string bodyStyle;
        public string blurb;
        public long price;
        /// <summary>Physics multipliers on top of the standard car (1 = a stolen car of the same type).</summary>
        public float power = 1f, topSpeed = 1f, grip = 1f;
        /// <summary>Shown as bars at the dealership (0..1).</summary>
        public float speedRating, accelRating, handlingRating;

        public CityCarFactory.Model Model => CityCarFactory.Get(kind);
        public int Seats => Model != null ? Model.SeatCount : 4;
    }

    /// <summary>A paint colour offered at the dealership (ids are saved).</summary>
    public sealed class CarPaint
    {
        public string id, name;
        public Color color;
        public float metallic = 0.45f, smoothness = 0.88f;

        public Material Material => CityRuntimeMaterials.CustomPaint(id, color, metallic, smoothness);
        /// <summary>
        /// The colour for UI swatches and map icons: paint values are dark material albedos, so lift them to read
        /// the way the car looks under lights.
        /// </summary>
        public Color Swatch => new Color(Mathf.Pow(color.r, 0.6f), Mathf.Pow(color.g, 0.6f), Mathf.Pow(color.b, 0.6f), 1f);
    }

    /// <summary>
    /// What the dealerships sell and in which colours. To add a car: add a line to <see cref="Models"/> (any
    /// <see cref="CityCarFactory.Kind"/>, a new id, a price and its handling). To add a paint: add a line to
    /// <see cref="Paints"/>. Prices are in bank dollars.
    /// </summary>
    public static class CarCatalog
    {
        public static readonly CarModelInfo[] Models =
        {
            new CarModelInfo { id = "ex-fleet-cab", kind = CityCarFactory.Kind.Taxi, name = "Ex-Fleet Cab", bodyStyle = "Sedan (ex-taxi)",
                blurb = "A retired yellow cab with a fresh tune-up. Cheap, tough, and nobody looks twice at it.",
                price = 16500, power = 0.92f, topSpeed = 0.94f, grip = 0.96f, speedRating = 0.48f, accelRating = 0.42f, handlingRating = 0.5f },
            new CarModelInfo { id = "orbis-zip", kind = CityCarFactory.Kind.Hatchback, name = "Orbis Zip", bodyStyle = "Hatchback",
                blurb = "Tiny, nimble and easy to park. Darts through gaps in traffic that bigger cars can only dream about.",
                price = 22000, power = 0.95f, topSpeed = 0.95f, grip = 1.1f, speedRating = 0.5f, accelRating = 0.5f, handlingRating = 0.82f },
            new CarModelInfo { id = "vanta-meridian", kind = CityCarFactory.Kind.Sedan, name = "Vanta Meridian", bodyStyle = "Sedan",
                blurb = "The sensible four-door: quiet, comfortable and forgettable on purpose. Seats your whole crew.",
                price = 38000, power = 1.05f, topSpeed = 1.02f, grip = 1.02f, speedRating = 0.62f, accelRating = 0.58f, handlingRating = 0.64f },
            new CarModelInfo { id = "hexa-courier", kind = CityCarFactory.Kind.Van, name = "Hexa Courier 9", bodyStyle = "Van",
                blurb = "Room for the crew and everything they carry. Slow off the line, impossible to push around.",
                price = 41000, power = 1.0f, topSpeed = 0.9f, grip = 0.92f, speedRating = 0.42f, accelRating = 0.4f, handlingRating = 0.38f },
            new CarModelInfo { id = "kessel-haulmark", kind = CityCarFactory.Kind.Pickup, name = "Kessel Haulmark", bodyStyle = "Pickup",
                blurb = "Body-on-frame pickup with a bed for anything and a V8 that shrugs off a rough night.",
                price = 52000, power = 1.18f, topSpeed = 0.98f, grip = 0.96f, speedRating = 0.6f, accelRating = 0.66f, handlingRating = 0.46f },
            new CarModelInfo { id = "vanta-bulwark", kind = CityCarFactory.Kind.Suv, name = "Vanta Bulwark", bodyStyle = "SUV",
                blurb = "High, heavy and hard to stop. Built for hunters who'd rather go through traffic than around it.",
                price = 64000, power = 1.22f, topSpeed = 1.02f, grip = 1.0f, speedRating = 0.66f, accelRating = 0.68f, handlingRating = 0.55f },
            new CarModelInfo { id = "orbis-razorline", kind = CityCarFactory.Kind.Coupe, name = "Orbis Razorline GT", bodyStyle = "Coupe",
                blurb = "Two doors, too much power. The fastest thing on four wheels in the city, and it knows it.",
                price = 145000, power = 1.55f, topSpeed = 1.22f, grip = 1.18f, speedRating = 0.95f, accelRating = 0.92f, handlingRating = 0.88f },
            // Dealership only: motorbikes never drive around in the traffic.
            new CarModelInfo { id = "vexa-wraith", kind = CityCarFactory.Kind.Motorcycle, name = "Vexa Wraith R", bodyStyle = "Sport bike",
                blurb = "A blacked-out superbike with bladed wheels and a fairing like a knife. Seats you and one brave passenger.",
                price = 92000, power = 1.7f, topSpeed = 1.3f, grip = 1.05f, speedRating = 1f, accelRating = 1f, handlingRating = 0.92f },
        };

        public static readonly CarPaint[] Paints =
        {
            new CarPaint { id = "arctic-white", name = "Arctic White", color = new Color(0.84f, 0.85f, 0.86f), metallic = 0.05f, smoothness = 0.86f },
            new CarPaint { id = "midnight-black", name = "Midnight Black", color = new Color(0.018f, 0.019f, 0.022f), metallic = 0.4f, smoothness = 0.9f },
            new CarPaint { id = "chrome-silver", name = "Chrome Silver", color = new Color(0.58f, 0.59f, 0.61f), metallic = 0.8f, smoothness = 0.8f },
            new CarPaint { id = "gunmetal", name = "Gunmetal", color = new Color(0.2f, 0.21f, 0.23f), metallic = 0.7f, smoothness = 0.8f },
            new CarPaint { id = "signal-red", name = "Signal Red", color = new Color(0.55f, 0.025f, 0.03f), metallic = 0.3f, smoothness = 0.88f },
            new CarPaint { id = "sunset-orange", name = "Sunset Orange", color = new Color(0.8f, 0.24f, 0.02f), metallic = 0.35f, smoothness = 0.88f },
            new CarPaint { id = "cab-yellow", name = "Cab Yellow", color = new Color(0.85f, 0.6f, 0.04f), metallic = 0.1f, smoothness = 0.85f },
            new CarPaint { id = "toxic-green", name = "Toxic Green", color = new Color(0.22f, 0.58f, 0.04f), metallic = 0.4f, smoothness = 0.86f },
            new CarPaint { id = "neon-cyan", name = "Neon Cyan", color = new Color(0.02f, 0.52f, 0.58f), metallic = 0.5f, smoothness = 0.9f },
            new CarPaint { id = "electric-blue", name = "Electric Blue", color = new Color(0.04f, 0.17f, 0.62f), metallic = 0.55f, smoothness = 0.88f },
            new CarPaint { id = "ultraviolet", name = "Ultraviolet", color = new Color(0.26f, 0.04f, 0.55f), metallic = 0.55f, smoothness = 0.88f },
            new CarPaint { id = "hot-pink", name = "Hot Pink", color = new Color(0.72f, 0.03f, 0.3f), metallic = 0.45f, smoothness = 0.88f },
        };

        static Dictionary<string, CarModelInfo> _models;
        static Dictionary<string, CarPaint> _paints;

        public static CarModelInfo Find(string id)
        {
            if (_models == null)
            {
                _models = new Dictionary<string, CarModelInfo>();
                foreach (var m in Models) _models[m.id] = m;
            }
            return id != null && _models.TryGetValue(id, out var info) ? info : null;
        }

        public static CarPaint Paint(string id)
        {
            if (_paints == null)
            {
                _paints = new Dictionary<string, CarPaint>();
                foreach (var p in Paints) _paints[p.id] = p;
            }
            return id != null && _paints.TryGetValue(id, out var paint) ? paint : Paints[0];
        }

        /// <summary>
        /// Applies a model's handling, plus any mechanic upgrades on <paramref name="car"/>, to a car's physics (called
        /// whenever one of your cars is spawned or upgraded).
        /// </summary>
        public static void Tune(CityVehicle v, CarModelInfo m, OwnedCarData car = null)
        {
            if (v == null || m == null || v.Physics == null) return;
            var p = v.Physics;
            var d = DefaultPhysics;
            var mm = v.Model;
            float ds = mm != null ? mm.driveScale : 1f, ss = mm != null ? mm.speedScale : 1f;
            float power = m.power * CarMods.PowerMul(car != null ? car.engine : 0);
            float grip = m.grip * CarMods.GripMul(car != null ? car.tires : 0);
            p.enginePower = d.enginePower * power * ds;
            p.maxDriveForce = d.maxDriveForce * Mathf.Lerp(1f, power, 0.6f) * ds;
            p.maxSpeed = d.maxSpeed * m.topSpeed * ss * CarMods.TopSpeedMul(car != null ? car.turbo : 0);
            p.gripFront = d.gripFront * grip;
            p.gripRear = d.gripRear * grip;
            p.brakeForce = d.brakeForce * ds * CarMods.BrakeMul(car != null ? car.brakes : 0);
        }

        struct Physics0 { public float enginePower, maxDriveForce, maxSpeed, gripFront, gripRear, brakeForce; }
        static Physics0? _defaults;

        /// <summary>The standard car's numbers (read once from a fresh CityCarPhysics).</summary>
        static Physics0 DefaultPhysics
        {
            get
            {
                if (_defaults.HasValue) return _defaults.Value;
                var go = new GameObject("Physics Defaults") { hideFlags = HideFlags.HideAndDontSave };
                go.SetActive(false);
                var p = go.AddComponent<CityCarPhysics>();
                _defaults = new Physics0 { enginePower = p.enginePower, maxDriveForce = p.maxDriveForce, maxSpeed = p.maxSpeed, gripFront = p.gripFront, gripRear = p.gripRear, brakeForce = p.brakeForce };
                Object.DestroyImmediate(go);
                return _defaults.Value;
            }
        }
    }
}
