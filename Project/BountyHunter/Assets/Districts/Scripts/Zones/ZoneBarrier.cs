using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>
    /// A holographic wall on the road between two zones. It is only there (visible and solid) for a hunter whose
    /// level doesn't clear one of the two zones: it says which zone and what level it takes. Bullets, cars and
    /// people on foot can't get through; traffic and passers-by drive / walk through the hologram.
    /// </summary>
    public class ZoneBarrier : MonoBehaviour
    {
        public ZoneId a, b;
        static readonly List<ZoneBarrier> All = new List<ZoneBarrier>();
        static readonly HashSet<Material> Scrolling = new HashSet<Material>();
        static int _lastLevel = int.MinValue, _scrollFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            Scrolling.Clear();
            _lastLevel = int.MinValue;
            _scrollFrame = -1;
        }

        MeshRenderer _renderer;
        BoxCollider _collider;
        Text[] _labels;
        Transform _visual;
        float _length;
        bool _on = true;

        public static ZoneBarrier Create(Transform parent, Vector3 from, Vector3 to, float height, ZoneId a, ZoneId b)
        {
            var dir = to - from;
            float len = dir.magnitude;
            var go = new GameObject($"Barrier {a} | {b}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(dir / len, Vector3.up));
            var z = go.AddComponent<ZoneBarrier>();
            z.a = a;
            z.b = b;
            z._length = len;

            // The hologram: one quad (two-sided material) plus glowing posts at the ends.
            var vis = new GameObject("Hologram");
            vis.transform.SetParent(go.transform, false);
            z._visual = vis.transform;
            var mesh = new Mesh { name = "Barrier Quad", hideFlags = HideFlags.DontSave };
            float hl = len * 0.5f;
            mesh.vertices = new[] { new Vector3(0f, 0f, -hl), new Vector3(0f, 0f, hl), new Vector3(0f, height, hl), new Vector3(0f, height, -hl) };
            float u = len / 9f;
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(u, 0f), new Vector2(u, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            vis.AddComponent<MeshFilter>().sharedMesh = mesh;
            z._renderer = vis.AddComponent<MeshRenderer>();
            z._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            z._renderer.receiveShadows = false;
            for (int s = -1; s <= 1; s += 2)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "Post";
                Object.DestroyImmediate(post.GetComponent<Collider>());
                post.transform.SetParent(vis.transform, false);
                post.transform.localPosition = new Vector3(0f, height * 0.5f, s * hl);
                post.transform.localScale = new Vector3(0.18f, height, 0.18f);
                post.GetComponent<Renderer>().sharedMaterial = DistrictMaterials.Glow(Color.white, 2.5f);
            }

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, height * 0.5f, 0f);
            col.size = new Vector3(0.5f, height, len);
            z._collider = col;

            // A label on each side, in the middle of the road: which zone, which level.
            z._labels = new Text[2];
            for (int s = 0; s < 2; s++)
            {
                var lgo = new GameObject("Label", typeof(RectTransform));
                lgo.transform.SetParent(vis.transform, false);
                lgo.transform.localPosition = new Vector3(s == 0 ? 0.06f : -0.06f, height * 0.55f, 0f);
                lgo.transform.localRotation = Quaternion.LookRotation(s == 0 ? Vector3.right : Vector3.left, Vector3.up) * Quaternion.Euler(0f, 180f, 0f);
                var rt = (RectTransform)lgo.transform;
                rt.sizeDelta = new Vector2(1400f, 300f);
                rt.localScale = Vector3.one * 0.01f;
                var canvas = lgo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                lgo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
                var t = Devices.DeviceUI.Text(rt, "", Devices.DeviceFonts.Heavy, 88, Color.white, TextAnchor.MiddleCenter, false, "Text");
                t.rectTransform.FillParent();
                t.supportRichText = true;
                t.lineSpacing = 0.9f;
                z._labels[s] = t;
            }
            All.Add(z);
            z.Refresh(true);
            return z;
        }

        void OnDestroy() => All.Remove(this);

        /// <summary>Which of the two zones keeps the local hunter out (null = neither).</summary>
        ZoneDefinition Locking()
        {
            bool la = CityZones.IsLocked(a), lb = CityZones.IsLocked(b);
            if (!la && !lb) return null;
            if (la && lb) return CityZones.Get(a).requiredLevel <= CityZones.Get(b).requiredLevel ? CityZones.Get(a) : CityZones.Get(b);
            return CityZones.Get(la ? a : b);
        }

        void Refresh(bool force = false)
        {
            var lockz = Locking();
            bool on = lockz != null;
            if (!force && on == _on && !on) return;
            _on = on;
            _visual.gameObject.SetActive(on);
            _collider.enabled = on;
            if (!on) return;
            var mat = DistrictMaterials.Hologram(lockz.color);
            _renderer.sharedMaterial = mat;
            Scrolling.Add(mat);
            string text = $"<color=#{HUDTheme.Hex(lockz.color)}>{lockz.UpperName}</color>\nLEVEL {lockz.requiredLevel} REQUIRED";
            foreach (var l in _labels) if (l != null) l.text = text;
        }

        /// <summary>
        /// The wall is see-through, so the label on the far side would show mirrored through it: only the one
        /// facing the camera is drawn.
        /// </summary>
        void ShowFacingLabel()
        {
            var cam = Camera.main;
            if (cam == null || _labels == null) return;
            bool plus = Vector3.Dot(cam.transform.position - transform.position, transform.right) >= 0f;
            for (int s = 0; s < _labels.Length; s++)
            {
                var c = _labels[s] != null ? _labels[s].canvas : null;
                bool want = (s == 0) == plus;
                if (c != null && c.enabled != want) c.enabled = want;
            }
        }

        void Update()
        {
            // Co-op: a crewmate who has cleared more opens their districts to you too (AccessLevel).
            int level = CityZones.AccessLevel;
            if (level != _lastLevel && Time.frameCount != _scrollFrame)
            {
                // The hunter levelled up (or a save loaded, or a crewmate came or went): every barrier re-checks once.
                bool first = _lastLevel == int.MinValue;
                int was = _lastLevel;
                _lastLevel = level;
                foreach (var z in All) if (z != null) z.Refresh(true);
                if (!first && level > was) foreach (var zd in CityZones.All)
                        if (!zd.neutral && zd.requiredLevel > was && zd.requiredLevel <= level)
                            HUDMessages.Show($"{zd.UpperName} UNLOCKED  //  the barrier is down", zd.color);
            }
            if (_on) ShowFacingLabel();
            if (_scrollFrame == Time.frameCount) return;
            _scrollFrame = Time.frameCount;
            var off = new Vector2(Time.time * 0.12f, 0f);
            foreach (var m in Scrolling) if (m != null) m.SetTextureOffset("_BaseMap", off);
        }
    }

    /// <summary>
    /// Keeps the local hunter out of zones their level doesn't clear even where a barrier can't (a monorail ride,
    /// a fast car, loading a save): back to the nearest street they may stand on, with a warning.
    /// </summary>
    public class ZoneGuard : MonoBehaviour
    {
        float _next;
        Vector3 _lastGood;
        bool _hasGood;

        void Update()
        {
            if (Time.time < _next || !CityZones.HasLayout) return;
            _next = Time.time + 0.4f;
            var pc = CityPlayerController.Active;
            if (pc == null) return;
            // In a mission arena (high above a district line on the map) the locks don't apply: before this, walking
            // over that line teleported the hunter down to the street mid-mission. A spot in there is also no place
            // to send anyone back to once they're out on the street again.
            if (CityZones.OffStreets) { _hasGood = false; return; }
            var pos = pc.transform.position;
            var zone = CityZones.ZoneAt(pos);
            if (!CityZones.IsLocked(zone))
            {
                _lastGood = pos;
                _hasGood = true;
                return;
            }
            Vector3 to;
            if (_hasGood && !CityZones.IsLocked(CityZones.ZoneAt(_lastGood)) && (_lastGood - pos).sqrMagnitude < 60f * 60f) to = _lastGood;
            else if (!CityZones.NearestOpenPoint(pos, out to)) return;
            var def = CityZones.Get(zone);
            var face = pos - to;
            face.y = 0f;
            pc.Teleport(to + Vector3.up * 0.1f, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(-face.normalized, Vector3.up) : pc.transform.rotation);
            HUDAudio.Play(HUDAudio.Deny);
            HUDMessages.Show($"{def.UpperName} IS LOCKED  //  LEVEL {def.requiredLevel} REQUIRED (you're {CityZones.LocalLevel})", def.color);
        }
    }
}
