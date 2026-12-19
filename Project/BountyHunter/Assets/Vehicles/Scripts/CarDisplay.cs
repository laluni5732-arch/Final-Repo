using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vehicles
{
    /// <summary>
    /// A car that's only for looking at (showroom turntables, the dealership preview): the same meshes as a real
    /// car with lights on, but no physics and nothing to steal.
    /// </summary>
    public static class CarDisplay
    {
        /// <summary>Builds the car under <paramref name="parent"/> (wheels on the parent's floor, nose along +Z).</summary>
        public static GameObject Build(Transform parent, CityCarFactory.Kind kind, Material paint, bool collider, string name = null,
                                       Material rim = null, Material glass = null)
        {
            CityRuntimeMaterials.Ensure();
            var model = CityCarFactory.Get(kind);
            var go = new GameObject(name ?? "Display Car (" + kind + ")");
            go.transform.SetParent(parent, false);
            if (model == null) return go;
            var slots = CityCarFactory.SlotMaterials(paint, null, true, false);
            if (rim != null) slots[(int)CityCarFactory.Slot.Rim] = rim;
            if (glass != null) slots[(int)CityCarFactory.Slot.Glass] = glass;
            return Assemble(go, model, slots, collider);
        }

        static Material _filmCabin, _filmSeat, _filmCarpet;

        /// <summary>
        /// A car for a film shot from inside it: the model with a real cabin below the windows
        /// (<see cref="CityCarFactory.GetFilm"/>), dressed in a warmer, lighter interior than the traffic cars'
        /// near-black one so the seats, dash and door cards read on camera.
        /// </summary>
        public static GameObject BuildFilm(Transform parent, CityCarFactory.Kind kind, Material paint, string name = null)
        {
            CityRuntimeMaterials.Ensure();
            var model = CityCarFactory.GetFilm(kind);
            var go = new GameObject(name ?? "Film Car (" + kind + ")");
            go.transform.SetParent(parent, false);
            if (model == null) return go;
            var slots = CityCarFactory.SlotMaterials(paint, null, true, false);
            if (_filmCabin == null) _filmCabin = Tint(CityRuntimeMaterials.CabinPlastic, "Film Car Cabin", new Color(0.11f, 0.105f, 0.1f), 0.35f);
            if (_filmSeat == null) _filmSeat = Tint(CityRuntimeMaterials.SeatFabric, "Film Car Seat", new Color(0.26f, 0.23f, 0.19f), 0.12f);
            if (_filmCarpet == null) _filmCarpet = Tint(CityRuntimeMaterials.SeatFabric, "Film Car Carpet", new Color(0.065f, 0.06f, 0.055f), 0.05f);
            slots[(int)CityCarFactory.Slot.Cabin] = _filmCabin;
            slots[(int)CityCarFactory.Slot.Seat] = _filmSeat;
            slots[(int)CityCarFactory.Slot.Under] = _filmCarpet;   // the film body's carpet (the underbody is never in shot)
            return Assemble(go, model, slots, false);
        }

        static Material Tint(Material from, string name, Color c, float smooth)
        {
            var m = from != null ? new Material(from) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name = name;
            m.hideFlags = HideFlags.DontSave;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        static GameObject Assemble(GameObject go, CityCarFactory.Model model, Material[] slots, bool collider)
        {
            // A motorbike rests on its side stand, leaning a little to the left.
            var frame = go.transform;
            if (model.twoWheeler)
            {
                frame = new GameObject("Side Stand Lean").transform;
                frame.SetParent(go.transform, false);
                frame.localRotation = Quaternion.Euler(0f, 0f, 9f);
            }
            Part(frame, "Body", model.body, CityCarFactory.Model.Materials(model.bodySlots, slots), model.twoWheeler ? ShadowCastingMode.TwoSided : ShadowCastingMode.On);
            for (int i = 0; i < 4; i++)
            {
                if (!model.HasWheel(i)) continue;
                var mesh = model.WheelMesh(i, out var ws);
                var w = Part(frame, "Wheel " + i, mesh, CityCarFactory.Model.Materials(ws, slots), model.twoWheeler ? ShadowCastingMode.On : ShadowCastingMode.Off);
                w.transform.localPosition = model.WheelVisualPosition(i);
                w.transform.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 180f : 0f, 0f);
            }
            if (model.steeringWheel != null)
            {
                var sw = Part(frame, model.twoWheeler ? "Handlebars" : "Steering Wheel", model.steeringWheel, CityCarFactory.Model.Materials(model.steeringSlots, slots), ShadowCastingMode.Off);
                sw.transform.localPosition = model.wheelCenter;
                sw.transform.localRotation = model.wheelRotation;
            }
            var shadow = Part(go.transform, "Contact Shadow", model.shadow, new[] { CityRuntimeMaterials.ContactShadow }, ShadowCastingMode.Off);
            shadow.receiveShadows = false;
            if (collider)
            {
                var lower = go.AddComponent<BoxCollider>();
                lower.center = model.lowerBox.center; lower.size = model.lowerBox.size;
                var cabin = go.AddComponent<BoxCollider>();
                cabin.center = model.cabinBox.center; cabin.size = model.cabinBox.size;
            }
            return go;
        }

        static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material[] mats, ShadowCastingMode shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows;
            return mr;
        }

        public static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
