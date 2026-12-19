using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// Put on a character model whose hands are one solid piece (a scan, mittens: no fingers that bend). In first
    /// person its own hands are cut off at the wrists and replaced with jointed hands on its finger bones, so they
    /// close round grips instead of covering the gun. The rest of the arms (the sleeves) stay the model's own.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FirstPersonHands : MonoBehaviour
    {
        [Tooltip("Colour of the hands (skin or gloves).")]
        public Color skin = new Color(0.86f, 0.69f, 0.62f);
        [Range(0f, 1f)] public float smoothness = 0.3f;
        [Range(0.6f, 1.5f), Tooltip("Finger and palm thickness.")]
        public float thickness = 1f;
        [Tooltip("The first-person arms are scaled so hands are the same size for everyone; no more than this (keeps thick sleeves from filling the view).")]
        public float maxArmScale = 1.12f;
        [Range(0.1f, 3f), Tooltip("How far up the forearm the model's own arm is cut (in palm lengths from the wrist): more takes off big cuffs; bare forearm fills the gap.")]
        public float cutBack = 0.12f;
    }
}
