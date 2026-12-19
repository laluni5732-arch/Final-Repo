using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Traffic lights at every downtown intersection. Each intersection runs a two-phase cycle (north-south green,
    /// yellow, all-red, then east-west), offset per intersection so the city doesn't switch all at once.
    /// Pedestrian signals show WALK at the start of the parallel green and a flashing hand before it ends.
    /// Timing comes from <see cref="CityNet.Clock"/>, so in co-op every player sees the same lights.
    /// Axis 0 = roads along Z (north-south), axis 1 = roads along X (east-west).
    /// </summary>
    public class CityTrafficSignals : MonoBehaviour
    {
        public enum Light : byte { Green, Yellow, Red }

        public const float GreenTime = 15f, YellowTime = 3.5f, AllRedTime = 2f;
        public const float Half = GreenTime + YellowTime + AllRedTime;
        public const float Cycle = Half * 2f;
        const float FlashDontWalk = 5f;

        public sealed class Signal
        {
            public Vector3 center;
            public float offset;
            /// <summary>Lamp renderers per axis. Submeshes: red, yellow, green, walk, don't walk.</summary>
            public readonly Renderer[] lamps = new Renderer[2];
            public readonly int[] shown = { -1, -1 };
        }

        public readonly List<Signal> signals = new List<Signal>();

        public int Add(Vector3 center, float offset)
        {
            signals.Add(new Signal { center = center, offset = offset });
            return signals.Count - 1;
        }

        /// <summary>Seconds into the cycle at an intersection.</summary>
        float Phase(int signal)
        {
            double t = CityNet.Clock + signals[signal].offset;
            return (float)(t - System.Math.Floor(t / Cycle) * Cycle);
        }

        /// <summary>What drivers on <paramref name="axis"/> see at an intersection.</summary>
        public Light State(int signal, int axis)
        {
            if (signal < 0 || signal >= signals.Count) return Light.Green;
            float t = Phase(signal) - (axis == 0 ? 0f : Half);
            if (t < 0f) t += Cycle;
            if (t < GreenTime) return Light.Green;
            if (t < GreenTime + YellowTime) return Light.Yellow;
            return Light.Red;
        }

        /// <summary>Seconds of green left for <paramref name="axis"/> (0 if not green).</summary>
        public float GreenLeft(int signal, int axis)
        {
            if (signal < 0 || signal >= signals.Count) return 99f;
            float t = Phase(signal) - (axis == 0 ? 0f : Half);
            if (t < 0f) t += Cycle;
            return t < GreenTime ? GreenTime - t : 0f;
        }

        // 0 walk, 1 don't walk (lit), 2 don't walk (dark, flashing)
        int PedState(int signal, int axis)
        {
            float t = Phase(signal) - (axis == 0 ? 0f : Half);
            if (t < 0f) t += Cycle;
            if (t < GreenTime - FlashDontWalk) return 0;
            if (t < GreenTime + YellowTime) return Mathf.Repeat(t, 1f) < 0.5f ? 1 : 2;
            return 1;
        }

        Material[][] _sets;

        Material[] SetFor(int vehicle, int ped)
        {
            if (_sets == null)
            {
                CityRuntimeMaterials.Ensure();
                _sets = new Material[9][];
                for (int v = 0; v < 3; v++)
                    for (int p = 0; p < 3; p++)
                        _sets[v * 3 + p] = new[]
                        {
                            v == (int)Light.Red ? CityRuntimeMaterials.SignalRedOn : CityRuntimeMaterials.SignalRedOff,
                            v == (int)Light.Yellow ? CityRuntimeMaterials.SignalYellowOn : CityRuntimeMaterials.SignalYellowOff,
                            v == (int)Light.Green ? CityRuntimeMaterials.SignalGreenOn : CityRuntimeMaterials.SignalGreenOff,
                            p == 0 ? CityRuntimeMaterials.WalkOn : CityRuntimeMaterials.WalkOff,
                            p == 1 ? CityRuntimeMaterials.DontWalkOn : CityRuntimeMaterials.DontWalkOff,
                        };
            }
            return _sets[vehicle * 3 + ped];
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            var camPos = cam != null ? cam.transform.position : Vector3.zero;
            for (int i = 0; i < signals.Count; i++)
            {
                var s = signals[i];
                // Far-away lamps only refresh now and then (nobody can read them in the fog anyway).
                if (cam != null && (s.center - camPos).sqrMagnitude > 450f * 450f && (Time.frameCount + i) % 15 != 0) continue;
                for (int axis = 0; axis < 2; axis++)
                {
                    var r = s.lamps[axis];
                    if (r == null) continue;
                    int code = (int)State(i, axis) * 3 + PedState(i, axis);
                    if (code == s.shown[axis]) continue;
                    s.shown[axis] = code;
                    r.sharedMaterials = SetFor(code / 3, code % 3);
                }
            }
        }
    }
}
