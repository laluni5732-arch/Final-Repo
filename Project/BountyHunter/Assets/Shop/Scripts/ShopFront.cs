using System.Collections.Generic;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Shop
{
    /// <summary>
    /// The visible side of a staffed shop: the lit name sign over the door and the real item models on display
    /// (guns on the wall, ammo on the shelves, med kits behind the counter). Used by the city generator.
    /// </summary>
    public static class ShopFront
    {
        /// <summary>What a display spot shows.</summary>
        public enum Shelf { Weapon, Ammo, Health, Gear, Any, Handgun }

        /// <summary>
        /// A backlit sign: shop name and what it sells, facing <paramref name="outward"/> (centre on the wall).
        /// Built as a small world-space canvas so the name is readable.
        /// </summary>
        public static GameObject Sign(Transform parent, Vector3 center, Vector3 outward, float width, ShopDirectory.Profile p)
        {
            outward.y = 0f;
            float height = 1.05f;
            var go = new GameObject("Shop Sign (" + p.shopName + ")", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center + outward.normalized * 0.12f, Quaternion.LookRotation(-outward.normalized, Vector3.up));
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width * 100f, height * 100f);
            rt.localScale = Vector3.one * 0.01f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3f;
            var accent = p.accent.WithAlpha(1f);

            var bg = DeviceUI.Img(rt, new Color(0.015f, 0.02f, 0.03f, 0.96f), null, "Back");
            bg.rectTransform.FillParent();
            var frame = DeviceUI.Img(rt, accent, DeviceUI.Border2, "Frame");
            frame.rectTransform.FillParent();
            var title = DeviceUI.Text(rt, p.shopName, DeviceFonts.Heavy, 44, Color.Lerp(accent, Color.white, 0.55f), TextAnchor.MiddleCenter, false, "Name");
            title.rectTransform.FillParent(10f, 6f, 10f, 40f);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 16;
            title.resizeTextMaxSize = 44;
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            DeviceUI.AddGlow(title, accent, 1f);
            var sub = DeviceUI.Text(rt, DeviceUI.Track(p.sign), DeviceFonts.Display, 20, accent, TextAnchor.MiddleCenter, false, "Line");
            sub.rectTransform.FillParent(10f, 66f, 10f, 8f);

            // A little light spilling onto the wall and sidewalk.
            var l = new GameObject("Sign Light").AddComponent<Light>();
            l.transform.SetParent(go.transform.parent, false);
            l.transform.position = center + outward.normalized * 0.9f;
            l.type = LightType.Point;
            l.color = accent;
            l.intensity = 2.2f;
            l.range = 5f;
            l.shadows = LightShadows.None;
            return go;
        }

        /// <summary>The items a shop shows on a shelf of the given kind (from its catalog; cycles).</summary>
        public static List<ItemDefinition> Items(ShopDirectory.Profile p, Shelf shelf)
        {
            var list = new List<ItemDefinition>();
            foreach (var e in p.catalog.entries)
            {
                if (e?.item == null || list.Contains(e.item)) continue;
                var tab = ShopCatalog.Tab(e.item);
                bool ok = shelf switch
                {
                    Shelf.Weapon => tab == ShopCatalog.ShopTab.Weapons && !(e.item is WeaponDefinition w && w.melee),
                    Shelf.Handgun => tab == ShopCatalog.ShopTab.Weapons && !(e.item is WeaponDefinition hw && hw.melee) && Extents(e.item).z < 0.2f,
                    Shelf.Ammo => tab == ShopCatalog.ShopTab.Ammo,
                    Shelf.Health => tab == ShopCatalog.ShopTab.Health,
                    Shelf.Gear => tab == ShopCatalog.ShopTab.Gear,
                    _ => true,
                };
                if (ok) list.Add(e.item);
            }
            return list;
        }

        /// <summary>
        /// Puts the item's real model on display: its centre at <paramref name="center"/>, turned by
        /// <paramref name="rotation"/> (the model's barrel / long side runs along its +Z).
        /// </summary>
        public static GameObject Display(Transform parent, ItemDefinition item, Vector3 center, Quaternion rotation, float scale = 1f)
        {
            if (item == null) return null;
            var m = ItemModels.Get(item.iconShape);
            if (m == null || m.body == null) return null;
            var go = new GameObject("Display (" + item.DisplayName + ")");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rotation);
            go.transform.localScale = Vector3.one * scale;
            if (item.model != null)
            {
                // The item's own model (e.g. an imported gun).
                var inst = ItemInstance.Create(item, go.transform, parent != null ? parent.gameObject.layer : 0, false, "Model");
                inst.Root.localPosition = -ItemModels.BoundsOf(item).center;
                return go;
            }
            var inner = new GameObject("Model").transform;
            inner.SetParent(go.transform, false);
            inner.localPosition = -m.bounds.center;
            void Part(Mesh mesh, int[] slots)
            {
                if (mesh == null || slots == null) return;
                var p = new GameObject(mesh.name);
                p.transform.SetParent(inner, false);
                p.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = p.AddComponent<MeshRenderer>();
                r.sharedMaterials = ItemModels.Materials(item, slots);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Part(m.body, m.bodySlots);
            Part(m.slide, m.slideSlots);
            Part(m.mag, m.magSlots);
            if (m.hasIrons) Part(m.irons, m.ironSlots);
            return go;
        }

        /// <summary>Half the size of an item's model (metres, before scaling).</summary>
        public static Vector3 Extents(ItemDefinition item)
        {
            return item != null ? ItemModels.BoundsOf(item).extents : new Vector3(0.05f, 0.05f, 0.05f);
        }
    }
}
