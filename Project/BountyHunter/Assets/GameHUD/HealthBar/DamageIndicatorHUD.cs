using CyberpunkCity;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// Red arcs round the crosshair pointing at whatever just hurt you (they keep pointing at it as you turn), brighter
    /// for bigger hits, fading over a second and a half. Hits with no direction (falls, burning) show only the health
    /// bar's own flash. Built by <see cref="PlayerHUD"/>, fed by <see cref="PlayerHealth.Hurt"/>.
    /// </summary>
    public class DamageIndicatorHUD : MonoBehaviour
    {
        const int Count = 6;
        const float Life = 1.6f, Size = 330f;

        sealed class Arc
        {
            public RectTransform rt;
            public Image img, glow;
            public Vector3 source;
            public float t, strength;
        }

        readonly Arc[] _arcs = new Arc[Count];
        PlayerHealth _health;
        CityPlayerController _pc;
        static Sprite _sprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _sprite = null;

        public static DamageIndicatorHUD Build(RectTransform screen, PlayerHealth health, CityPlayerController pc)
        {
            var rt = HUDTheme.Rect("Damage Direction", screen).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var hud = rt.gameObject.AddComponent<DamageIndicatorHUD>();
            hud._health = health;
            hud._pc = pc;
            for (int i = 0; i < Count; i++)
            {
                var a = new Arc { rt = HUDTheme.Rect("Arc", rt).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Size, Size)) };
                a.glow = HUDTheme.Img("Glow", a.rt, ArcSprite, Color.clear);
                a.glow.rectTransform.Fill(-26f);
                a.img = HUDTheme.Img("Arc", a.rt, ArcSprite, Color.clear);
                a.img.rectTransform.Fill();
                a.rt.gameObject.SetActive(false);
                hud._arcs[i] = a;
            }
            if (health != null) health.Hurt += hud.OnHurt;
            return hud;
        }

        void OnDestroy()
        {
            if (_health != null) _health.Hurt -= OnHurt;
        }

        void OnHurt(float amount, Vector3 point, Vector3 direction)
        {
            var me = _health.transform.position;
            Vector3 source;
            if (direction.sqrMagnitude > 0.0001f)
            {
                // It was travelling along `direction`: it came from back along it.
                var back = -direction.normalized;
                back.y = 0f;
                if (back.sqrMagnitude < 0.01f) return;   // straight down / up: no useful bearing
                source = me + back.normalized * 12f;
            }
            else
            {
                var d = point - me;
                d.y = 0f;
                if (d.sqrMagnitude < 0.3f * 0.3f) return;
                source = point;
            }
            float strength = Mathf.Clamp01(0.55f + amount / 25f);
            // Another hit from the same way brightens that arc instead of stacking a new one.
            Arc pick = null;
            var dirNew = Flat(source - me);
            foreach (var a in _arcs)
                if (a.t > 0f && Vector3.Angle(Flat(a.source - me), dirNew) < 25f) { pick = a; break; }
            if (pick == null)
            {
                pick = _arcs[0];
                foreach (var a in _arcs) if (a.t < pick.t) pick = a;
            }
            pick.source = source;
            pick.strength = Mathf.Max(pick.t > 0f ? pick.strength : 0f, strength);
            pick.t = Life;
            pick.rt.gameObject.SetActive(true);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward; }

        void LateUpdate()
        {
            if (_pc == null) _pc = CityPlayerController.Active;
            var cam = _pc != null && _pc.playerCamera != null ? _pc.playerCamera : Camera.main;
            float dt = Time.deltaTime;
            var me = _health != null ? _health.transform.position : Vector3.zero;
            var fwd = cam != null ? Flat(cam.transform.forward) : Vector3.forward;
            foreach (var a in _arcs)
            {
                if (a.t <= 0f) continue;
                a.t -= dt;
                if (a.t <= 0f || _health == null || !_health.IsAlive) { a.t = 0f; a.rt.gameObject.SetActive(false); continue; }
                float angle = Vector3.SignedAngle(fwd, Flat(a.source - me), Vector3.up);   // + = to your right
                a.rt.localRotation = Quaternion.Euler(0f, 0f, -angle);
                float k = a.t / Life;
                float alpha = a.strength * Mathf.Clamp01(k * 1.6f) * Mathf.Clamp01((Life - a.t) / 0.06f);
                float pulse = 1f + 0.05f * Mathf.Clamp01((a.t - Life + 0.25f) / 0.25f);   // a small kick when it lands
                a.rt.localScale = Vector3.one * pulse;
                a.img.color = HUDTheme.Hot.WithAlpha(alpha);
                a.glow.color = new Color(1f, 0.05f, 0.1f, alpha * 0.35f);
            }
        }

        /// <summary>A soft-edged arc at the top of a ring (the image turns to aim it).</summary>
        static Sprite ArcSprite
        {
            get
            {
                if (_sprite != null) return _sprite;
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Damage Arc", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var px = new Color32[n * n];
                const float r0 = 0.80f, r1 = 0.96f, halfAngle = 26f;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Abs(Mathf.Atan2(u, v) * Mathf.Rad2Deg);   // 0 at the top
                    float radial = Mathf.Clamp01(Mathf.Min(r - r0, r1 - r) / 0.035f);
                    float mid = Mathf.Clamp01(1f - Mathf.Abs(r - (r0 + r1) * 0.5f) / ((r1 - r0) * 0.5f));
                    float angular = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((halfAngle - ang) / 14f));
                    float a = radial * angular * Mathf.Lerp(0.55f, 1f, mid);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                _sprite.hideFlags = HideFlags.DontSave;
                return _sprite;
            }
        }
    }
}
