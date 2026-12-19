using UnityEngine;

namespace CyberpunkCity
{
    public static partial class CityCarFactory
    {
        /// <summary>
        /// The motorbike (<see cref="Kind.Motorcycle"/>): meshes baked from a model file (<see cref="CityBikeAsset"/>),
        /// set up as a two-wheeler: handlebars instead of a steering wheel, rider and pillion seats, narrow physics
        /// outriggers and light-vehicle physics scales. Null if the baked asset is missing.
        /// </summary>
        static Model BuildBike()
        {
            var a = Resources.Load<CityBikeAsset>(CityBikeAsset.ResourcePath);
            if (a == null || a.body == null || a.rearWheel == null)
            {
                Debug.LogWarning("[Cars] The baked motorcycle is missing (Tools ▸ Vehicles ▸ Build Motorcycle); showing a coupe instead.");
                return null;
            }
            float R = Mathf.Max(0.2f, a.wheelRadius);
            var m = new Model
            {
                kind = Kind.Motorcycle,
                twoWheeler = true,
                length = a.length, width = a.width, height = a.height, wheelRadius = R,
                frontAxleZ = a.frontAxleZ, rearAxleZ = a.rearAxleZ, wheelBase = a.frontAxleZ - a.rearAxleZ,
                // Physics contact points: two pairs of narrow outriggers under each tyre (they keep it standing).
                wheelX = 0.26f,
                belt = a.riderHip.y, bottom = R * 0.75f, mass = Mathf.Max(120f, a.mass),
                body = a.body, bodySlots = CityBikeAsset.Slots(a.bodySlots),
                lod = a.lod != null ? a.lod : a.body, lodSlots = CityBikeAsset.Slots(a.lod != null ? a.lodSlots : a.bodySlots),
                wheel = a.rearWheel, wheelSlots = CityBikeAsset.Slots(a.rearWheelSlots),
                frontWheel = a.frontWheel, frontWheelSlots = a.frontWheel != null ? CityBikeAsset.Slots(a.frontWheelSlots) : null,
                steeringWheel = a.bars, steeringSlots = a.bars != null ? CityBikeAsset.Slots(a.barSlots) : null,
                wheelCenter = a.barPivot, wheelRotation = a.barRotation, steeringRadius = Mathf.Max(0.08f, a.gripHalfWidth),
                steerRatio = 1f,
                driverEye = a.riderEye,
                seats = new[] { a.riderHip, a.pillionHip },
                // A sport bike and rider weigh about a fifth of a car: forces scale with the mass (so it pulls like a
                // car with the catalog's multipliers on top), and it pushes much less air.
                driveScale = Mathf.Max(120f, a.mass) / 1450f,
                speedScale = 1f,
                aero = 0.3f,
            };

            // Colliders: the bike from just above the tyres' bottom to the saddle, and the tank / fairing above it.
            float w = Mathf.Min(a.width, 0.62f);
            float lowBottom = R * 0.75f, saddle = a.riderHip.y - 0.08f;
            float zMid = (a.frontAxleZ + a.rearAxleZ) * 0.5f;
            m.lowerBox = new Bounds(new Vector3(0f, (lowBottom + saddle) * 0.5f, zMid),
                                    new Vector3(w * 0.8f, Mathf.Max(0.2f, saddle - lowBottom), Mathf.Max(1f, a.length - 0.15f)));
            float cabRear = a.riderHip.z + 0.22f, cabFront = a.frontAxleZ + R * 0.55f;
            float top = Mathf.Max(saddle + 0.25f, a.height * 0.9f);
            m.cabinBox = new Bounds(new Vector3(0f, (saddle + top) * 0.5f, (cabRear + cabFront) * 0.5f),
                                    new Vector3(w * 0.75f, top - saddle, Mathf.Max(0.3f, cabFront - cabRear)));

            m.shadow = BikeShadow(m);
            m.lightPool = BikePool(m);
            return m;
        }

        static Mesh BikeShadow(Model m)
        {
            var b = new MB();
            float hx = m.width * 0.5f + 0.2f, z0 = m.rearAxleZ - m.wheelRadius - 0.2f, z1 = m.frontAxleZ + m.wheelRadius + 0.2f, y = 0.018f;
            int a = b.Add(new Vector3(-hx, y, z0), new Vector2(0, 0)), c = b.Add(new Vector3(hx, y, z0), new Vector2(1, 0));
            int d = b.Add(new Vector3(hx, y, z1), new Vector2(1, 1)), e = b.Add(new Vector3(-hx, y, z1), new Vector2(0, 1));
            b.Quad(Slot.Under, a, c, d, e);
            var mesh = b.ToMesh("CarShadow_Motorcycle", out _, false);
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            return mesh;
        }

        static Mesh BikePool(Model m)
        {
            var b = new MB();
            float nose = m.frontAxleZ + m.wheelRadius + 0.1f;
            float z0 = nose + 0.2f, z1 = nose + 10f, y = 0.025f;
            int a = b.Add(new Vector3(-0.5f, y, z0), new Vector2(0f, 0.22f)), c = b.Add(new Vector3(0.5f, y, z0), new Vector2(1f, 0.22f));
            int d = b.Add(new Vector3(2.6f, y, z1), new Vector2(1f, 1f)), e = b.Add(new Vector3(-2.6f, y, z1), new Vector2(0f, 1f));
            b.Quad(Slot.Head, a, c, d, e);
            var mesh = b.ToMesh("CarLightPool_Motorcycle", out _, false);
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            return mesh;
        }
    }
}
