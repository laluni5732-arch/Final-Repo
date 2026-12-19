using System;
using CyberpunkCity;
using UnityEngine;

namespace Vehicles
{
    /// <summary>A set of rims a mechanic can fit (ids are saved with the car).</summary>
    public sealed class RimStyle
    {
        public string id, name;
        public Color color;
        public float metallic = 0.9f, smoothness = 0.75f;
        public long price;

        public Material Material => string.IsNullOrEmpty(id) || id == "stock"
            ? CityRuntimeMaterials.Rim
            : CityRuntimeMaterials.CustomPaint("rim-" + id, color, metallic, smoothness);
        public Color Swatch => new Color(Mathf.Pow(color.r, 0.6f), Mathf.Pow(color.g, 0.6f), Mathf.Pow(color.b, 0.6f), 1f);
    }

    /// <summary>Neon under the car (ids are saved with the car).</summary>
    public sealed class GlowKit
    {
        public string id, name;
        public Color color;
        public long price;
    }

    /// <summary>Performance parts: each goes up to <see cref="CarMods.MaxLevel"/>.</summary>
    public enum CarUpgrade { Engine, Turbo, Tires, Brakes }

    /// <summary>
    /// What a mechanic shop can do to a car you own: paint, rims, window tint, underglow, and performance upgrades
    /// (engine, turbo, tyres, brakes). Everything is saved on the car (<see cref="OwnedCarData"/>), applied whenever it's
    /// spawned, and shared with co-op friends. To add a rim or glow colour, add a line; ids are saved, so don't change them.
    /// </summary>
    public static class CarMods
    {
        public const long PaintPrice = 1800;
        public const int MaxLevel = 3;

        public static readonly RimStyle[] Rims =
        {
            new RimStyle { id = "stock", name = "Factory Alloy", color = new Color(0.62f, 0.63f, 0.65f), price = 0 },
            new RimStyle { id = "chrome", name = "Mirror Chrome", color = new Color(0.9f, 0.9f, 0.92f), metallic = 1f, smoothness = 0.95f, price = 2400 },
            new RimStyle { id = "satin-black", name = "Satin Black", color = new Color(0.03f, 0.03f, 0.035f), metallic = 0.5f, smoothness = 0.45f, price = 1600 },
            new RimStyle { id = "gunmetal", name = "Gunmetal", color = new Color(0.16f, 0.17f, 0.19f), metallic = 0.85f, smoothness = 0.7f, price = 1400 },
            new RimStyle { id = "gold", name = "24K Gold", color = new Color(0.85f, 0.62f, 0.2f), metallic = 1f, smoothness = 0.85f, price = 5200 },
            new RimStyle { id = "candy-red", name = "Candy Red", color = new Color(0.55f, 0.03f, 0.04f), metallic = 0.7f, smoothness = 0.85f, price = 2200 },
            new RimStyle { id = "neon-cyan", name = "Neon Cyan", color = new Color(0.03f, 0.55f, 0.62f), metallic = 0.7f, smoothness = 0.85f, price = 2600 },
            new RimStyle { id = "white", name = "Track White", color = new Color(0.86f, 0.87f, 0.88f), metallic = 0.1f, smoothness = 0.6f, price = 1800 },
        };

        /// <summary>Window tints: name, glass opacity (0.5 = factory), price.</summary>
        public static readonly (string name, float opacity, long price)[] Tints =
        {
            ("Factory", 0.5f, 0), ("Light Smoke", 0.66f, 600), ("Dark Smoke", 0.8f, 900), ("Limo Black", 0.93f, 1300),
        };

        public static readonly GlowKit[] Glows =
        {
            new GlowKit { id = "", name = "None", color = Color.black, price = 0 },
            new GlowKit { id = "cyan", name = "Ice Cyan", color = new Color(0.2f, 0.9f, 1f), price = 3500 },
            new GlowKit { id = "magenta", name = "Hot Magenta", color = new Color(1f, 0.15f, 0.7f), price = 3500 },
            new GlowKit { id = "violet", name = "Ultraviolet", color = new Color(0.55f, 0.2f, 1f), price = 3500 },
            new GlowKit { id = "lime", name = "Acid Lime", color = new Color(0.5f, 1f, 0.15f), price = 3500 },
            new GlowKit { id = "red", name = "Brake Red", color = new Color(1f, 0.1f, 0.08f), price = 3500 },
            new GlowKit { id = "amber", name = "Sodium Amber", color = new Color(1f, 0.6f, 0.1f), price = 3500 },
            new GlowKit { id = "white", name = "Xenon White", color = new Color(0.85f, 0.9f, 1f), price = 3500 },
        };

        /// <summary>Per upgrade: display name, the part names per level (index = level), price of each level (index = level).</summary>
        public static readonly (string name, string what, string[] parts, long[] prices)[] Upgrades =
        {
            ("ENGINE", "More power: faster off the line.", new[] { "Stock", "Street Tune", "Sport Block", "Race Build" }, new long[] { 0, 6000, 14000, 30000 }),
            ("TURBO", "Higher top speed.", new[] { "None", "Stage 1", "Stage 2", "Stage 3" }, new long[] { 0, 5000, 12000, 26000 }),
            ("TIRES", "More grip in the corners.", new[] { "Stock", "Sport", "Semi-Slick", "Race Slick" }, new long[] { 0, 3000, 7000, 15000 }),
            ("BRAKES", "Stops shorter.", new[] { "Stock", "Sport Pads", "Ceramic", "Carbon Race" }, new long[] { 0, 2500, 6000, 12000 }),
        };

        public static float PowerMul(int level) => 1f + 0.1f * Mathf.Clamp(level, 0, MaxLevel);
        public static float TopSpeedMul(int level) => 1f + 0.06f * Mathf.Clamp(level, 0, MaxLevel);
        public static float GripMul(int level) => 1f + 0.07f * Mathf.Clamp(level, 0, MaxLevel);
        public static float BrakeMul(int level) => 1f + 0.15f * Mathf.Clamp(level, 0, MaxLevel);

        public static RimStyle Rim(string id)
        {
            if (!string.IsNullOrEmpty(id)) foreach (var r in Rims) if (r.id == id) return r;
            return Rims[0];
        }

        public static GlowKit Glow(string id)
        {
            if (!string.IsNullOrEmpty(id)) foreach (var g in Glows) if (g.id == id) return g;
            return Glows[0];
        }

        public static int TintIndex(int tint) => Mathf.Clamp(tint, 0, Tints.Length - 1);

        public static int Level(OwnedCarData c, CarUpgrade u) => c == null ? 0 : u switch
        {
            CarUpgrade.Engine => c.engine,
            CarUpgrade.Turbo => c.turbo,
            CarUpgrade.Tires => c.tires,
            _ => c.brakes,
        };

        public static void SetLevel(OwnedCarData c, CarUpgrade u, int level)
        {
            if (c == null) return;
            level = Mathf.Clamp(level, 0, MaxLevel);
            switch (u)
            {
                case CarUpgrade.Engine: c.engine = level; break;
                case CarUpgrade.Turbo: c.turbo = level; break;
                case CarUpgrade.Tires: c.tires = level; break;
                default: c.brakes = level; break;
            }
        }

        // ================================================================== applying

        /// <summary>The visual mods as one string (co-op sends it with the car): rims|tint|glow.</summary>
        public static string StyleOf(OwnedCarData c) => c == null ? "" : (c.rims ?? "") + "|" + c.tint + "|" + (c.underglow ?? "");

        public static void ParseStyle(string style, out string rims, out int tint, out string glow)
        {
            rims = ""; tint = 0; glow = "";
            if (string.IsNullOrEmpty(style)) return;
            var p = style.Split('|');
            if (p.Length > 0) rims = p[0];
            if (p.Length > 1) int.TryParse(p[1], out tint);
            if (p.Length > 2) glow = p[2];
        }

        /// <summary>Paint, rims, tint and underglow on a car in the world.</summary>
        public static void ApplyLook(CityVehicle v, CarPaint paint, string rims, int tint, string glow)
        {
            if (v == null) return;
            try
            {
                v.Restyle(paint != null ? paint.Material : null, Rim(rims).Material, CityRuntimeMaterials.TintedGlass(Tints[TintIndex(tint)].opacity));
                CarUnderglow.Set(v.gameObject, v.Model, Glow(glow), v.gameObject.layer);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        public static void ApplyLook(CityVehicle v, OwnedCarData c)
        {
            if (c != null) ApplyLook(v, c.Paint, c.rims, c.tint, c.underglow);
        }

        /// <summary>Applies a car's style string (co-op copies of friends' cars).</summary>
        public static void ApplyStyle(CityVehicle v, string paintId, string style)
        {
            ParseStyle(style, out var rims, out int tint, out var glow);
            ApplyLook(v, CarCatalog.Paint(paintId), rims, tint, glow);
        }
    }

    /// <summary>
    /// Neon tubes under a car's sills and a light that pools on the road under it. One per car; <see cref="Set"/>
    /// with the "None" kit removes it.
    /// </summary>
    public class CarUnderglow : MonoBehaviour
    {
        Light _light;
        Renderer[] _tubes;
        Color _color;
        float _phase;

        public static void Set(GameObject car, CityCarFactory.Model model, GlowKit kit, int layer)
        {
            var old = car.GetComponentInChildren<CarUnderglow>(true);
            if (kit == null || string.IsNullOrEmpty(kit.id) || model == null)
            {
                if (old != null) Destroy(old.gameObject);
                return;
            }
            if (old != null && old._color == kit.color) return;
            if (old != null) Destroy(old.gameObject);

            var go = new GameObject("Underglow");
            // On a motorbike the tubes lean with it (its lean frame, or the display's side-stand frame).
            var parent = car.transform;
            if (model.twoWheeler)
            {
                var v = car.GetComponent<CityVehicle>();
                if (v != null) parent = v.RideFrame;
                else { var stand = car.transform.Find("Side Stand Lean"); if (stand != null) parent = stand; }
            }
            go.transform.SetParent(parent, false);
            go.layer = layer;
            var u = go.AddComponent<CarUnderglow>();
            u._color = kit.color;
            u._phase = UnityEngine.Random.value * 10f;
            var mat = Districts.DistrictMaterials.Glow(kit.color, 6f);
            float y = Mathf.Max(0.08f, model.wheelRadius * 0.45f);
            float len = model.length * 0.62f, halfW = model.width * 0.5f - 0.18f;
            if (model.twoWheeler)
            {
                // A bike: two strips along the belly, between the wheels.
                y = model.wheelRadius * 0.8f;
                halfW = 0.09f;
                len = Mathf.Max(0.3f, model.wheelBase - model.wheelRadius * 2f - 0.1f);
                u._tubes = new Renderer[2];
            }
            else u._tubes = new Renderer[4];
            for (int s = -1, i = 0; s <= 1; s += 2, i++)
                u._tubes[i] = Tube(go.transform, new Vector3(s * halfW, y, (model.frontAxleZ + model.rearAxleZ) * 0.5f), model.twoWheeler ? new Vector3(0.035f, 0.03f, len) : new Vector3(0.05f, 0.04f, len), mat, layer);
            if (!model.twoWheeler)
            {
                u._tubes[2] = Tube(go.transform, new Vector3(0f, y, model.frontAxleZ + model.wheelRadius + 0.1f), new Vector3(model.width * 0.62f, 0.04f, 0.05f), mat, layer);
                u._tubes[3] = Tube(go.transform, new Vector3(0f, y, model.rearAxleZ - model.wheelRadius - 0.1f), new Vector3(model.width * 0.62f, 0.04f, 0.05f), mat, layer);
            }

            var lg = new GameObject("Underglow Light");
            lg.transform.SetParent(go.transform, false);
            lg.transform.localPosition = new Vector3(0f, y, (model.frontAxleZ + model.rearAxleZ) * 0.5f);
            lg.layer = layer;
            u._light = lg.AddComponent<Light>();
            u._light.type = LightType.Point;
            u._light.color = kit.color;
            u._light.range = Mathf.Max(3.5f, model.length * 0.85f);
            u._light.intensity = 3.2f;
            u._light.shadows = LightShadows.None;
            if (layer == CarPreview.Layer) u._light.cullingMask = 1 << CarPreview.Layer;
        }

        static Renderer Tube(Transform parent, Vector3 pos, Vector3 size, Material m, int layer)
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
            t.name = "Tube";
            Destroy(t.GetComponent<Collider>());
            t.transform.SetParent(parent, false);
            t.transform.localPosition = pos;
            t.transform.localScale = size;
            t.layer = layer;
            var r = t.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        void Update()
        {
            if (_light == null) return;
            // A slow breathing glow, like a gas tube.
            _light.intensity = 3.2f * (0.85f + 0.15f * Mathf.Sin(Time.time * 2.2f + _phase));
        }
    }
}
