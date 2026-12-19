using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// A baked motorbike: meshes in vehicle space (+Z forward, ground at y = 0, centred on the wheelbase), which
    /// <see cref="CityCarFactory.Slot"/> each submesh uses (so paint, rims, tint and lights work like on a car), and
    /// where the rider sits. Made by the editor's MotorcycleBuilder (Tools ▸ Vehicles ▸ Build Motorcycle) from
    /// <c>Vehicles/Models/Motorcycle/Motor.fbx</c> and loaded from Resources by <see cref="CityCarFactory"/>.
    /// </summary>
    public class CityBikeAsset : ScriptableObject
    {
        public const string ResourcePath = "Vehicles/Motorcycle";

        public Mesh body, lod, frontWheel, rearWheel, bars;
        public int[] bodySlots, lodSlots, frontWheelSlots, rearWheelSlots, barSlots;

        [Header("Measurements (metres)")]
        public float length, width, height, wheelRadius, frontAxleZ, rearAxleZ;

        [Header("Handlebars")]
        [Tooltip("Pivot of the bars on the steering head (local).")]
        public Vector3 barPivot;
        [Tooltip("Bars frame: Z down the fork towards the front axle, X to the right.")]
        public Quaternion barRotation = Quaternion.identity;
        [Tooltip("Centre of the bars to each grip, metres.")]
        public float gripHalfWidth = 0.2f;

        [Header("Rider")]
        public Vector3 riderHip, pillionHip, riderEye;
        public float mass = 300f;

        public static CityCarFactory.Slot[] Slots(int[] s)
        {
            if (s == null) return new CityCarFactory.Slot[0];
            var r = new CityCarFactory.Slot[s.Length];
            for (int i = 0; i < s.Length; i++) r[i] = (CityCarFactory.Slot)s[i];
            return r;
        }
    }
}
