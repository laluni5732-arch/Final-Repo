namespace CyberpunkCity
{
    /// <summary>Physics layers the city uses (besides Default).</summary>
    public static class CityLayers
    {
        /// <summary>
        /// Living pedestrians. Cars don't collide with this layer (they'd stop dead against a kinematic body):
        /// <c>Districts.PedestrianSystem</c> detects who a car runs into and sends them flying instead. Players and
        /// bullets still hit them.
        /// </summary>
        public const int Pedestrian = 9;

        /// <summary>Unity's built-in "Ignore Raycast" layer: dead bodies (ragdolls) — cars push them around, but wheels,
        /// cameras and ground probes look straight through them.</summary>
        public const int Corpse = 2;
    }
}
