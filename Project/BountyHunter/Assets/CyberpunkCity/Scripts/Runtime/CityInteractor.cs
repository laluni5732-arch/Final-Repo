using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>Crosshair + "look at it and press the Interact key (E / click by default)" interaction, attached to the player camera.</summary>
    public class CityInteractor : MonoBehaviour
    {
        public float range = 2.6f;
        public CityInteractable Hovered { get; private set; }
        bool _wasLocked;
        GUIStyle _style;
        string _prompt, _promptFor;
        int _promptVersion = -1;

        /// <summary>A weapon draws its own crosshair (or you're aiming down sights): skip the centre dot (prompts still show).</summary>
        public static bool HideDot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => HideDot = false;

        static readonly RaycastHit[] Hits = new RaycastHit[16];

        void OnDisable() => Hovered = null;   // e.g. switched off in a car: don't keep the car "hovered"

        void Update()
        {
            Hovered = Pick();
            bool press = false;
#if ENABLE_INPUT_SYSTEM
            // A click that captures the mouse cursor isn't a use.
            if (!Keybinds.CaptureBusy) press = Keybinds.Down(GameAction.Interact, allowMouse: _wasLocked);
#endif
            if (CityPlayerController.UIWantsCursor) press = false;   // inventory / menu open
            if (press && Hovered != null) Hovered.Interact();
            _wasLocked = Cursor.lockState == CursorLockMode.Locked;
        }

        void OnGUI()
        {
            if (CityPlayerController.UIWantsCursor) return;
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            var old = GUI.color;
            GUI.color = Hovered != null ? new Color(0.3f, 1f, 0.9f, 0.95f) : new Color(1f, 1f, 1f, 0.6f);
            if (!HideDot) GUI.DrawTexture(new Rect(cx - 2, cy - 2, 4, 4), Texture2D.whiteTexture);
            if (Hovered != null)
            {
                _style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
                if (_promptVersion != Keybinds.Version || _promptFor != Hovered.Prompt)
                {
                    _promptVersion = Keybinds.Version;
                    _promptFor = Hovered.Prompt;
                    _prompt = "[" + Keybinds.Name(GameAction.Interact) + "]  " + _promptFor;
                }
                GUI.color = Color.black;
                GUI.Label(new Rect(cx - 199, cy + 19, 400, 30), _prompt, _style);
                GUI.color = new Color(0.4f, 1f, 0.95f);
                GUI.Label(new Rect(cx - 200, cy + 18, 400, 30), _prompt, _style);
            }
            GUI.color = old;
        }

        // ------------------------------------------------------------------ what's under the crosshair

        /// <summary>How far around the line of sight usable things are looked for.</summary>
        const float NearRadius = 0.35f;
        static readonly Collider[] Near = new Collider[32];
        static readonly RaycastHit[] Sight = new RaycastHit[16];

        /// <summary>
        /// What the crosshair is on. Of the usable things on or just next to the line of sight (and not behind a wall),
        /// the one nearest the crosshair: a big trigger (a bed, a desk) no longer hides a small thing on or in front of
        /// it, a small thing (a dropped tag, an elevator button) is found with the crosshair just beside it, and of two
        /// that overlap you get the one you're looking at. Bodies and dropped items don't hide what's behind them.
        /// </summary>
        CityInteractable Pick()
        {
            var origin = transform.position;
            var dir = transform.forward;
            var self = transform.root;
            int n = Physics.RaycastNonAlloc(origin, dir, Hits, range, ~0, QueryTriggerInteraction.Collide);
            // The nearest hit (what you got before) and the first solid thing in the way.
            float wall = range, nearestD = float.MaxValue;
            Collider nearest = null;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c == null || c.transform.IsChildOf(self)) continue;
                if (Hits[i].distance < nearestD) { nearestD = Hits[i].distance; nearest = c; }
                if (Blocks(c) && Hits[i].distance < wall) wall = Hits[i].distance;
            }
            CityInteractable best = null;
            float bestScore = float.MaxValue, bestDist = float.MaxValue;
            // On the line of sight: scored by how near the crosshair its middle is.
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c == null || Hits[i].distance > wall + 0.02f || c.transform.IsChildOf(self)) continue;
                var it = Usable(c);
                if (it == null) continue;
                Consider(it, 0.35f * Vector3.Angle(dir, c.bounds.center - origin), Hits[i].distance, ref best, ref bestScore, ref bestDist);
            }
            // Just next to it (small things get more leeway).
            var to = origin + dir * Mathf.Max(0.3f, wall);
            int m = Physics.OverlapCapsuleNonAlloc(origin + dir * 0.15f, to, NearRadius, Near, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < m; i++)
            {
                var c = Near[i];
                if (c == null || c.transform.IsChildOf(self)) continue;
                var b = c.bounds;
                if (b.Contains(origin)) continue;   // standing inside a trigger: the ray never saw it either
                var it = Usable(c);
                if (it == null) continue;
                var q = b.ClosestPoint(origin + dir * Mathf.Clamp(Vector3.Dot(b.center - origin, dir), 0f, wall));
                var v = q - origin;
                float along = Vector3.Dot(v, dir);
                if (along <= 0.05f || along > wall + 0.02f) continue;
                bool small = b.size.magnitude < 0.9f;
                float off = (v - dir * along).magnitude, aim = Vector3.Angle(dir, v);
                if (off > (small ? 0.3f : 0.12f) || aim > (small ? 12f : 5f)) continue;
                if (!InSight(origin, q, it, self)) continue;
                Consider(it, aim + 0.35f * Vector3.Angle(dir, b.center - origin), along, ref best, ref bestScore, ref bestDist);
            }
            if (best != null) return best;
            // Nothing with something to say: as before, whatever the nearest hit belongs to.
            return nearest != null ? nearest.GetComponentInParent<CityInteractable>() : null;
        }

        static void Consider(CityInteractable it, float score, float dist, ref CityInteractable best, ref float bestScore, ref float bestDist)
        {
            if (score < bestScore - 0.01f || (score <= bestScore + 0.01f && dist < bestDist))
            {
                best = it;
                bestScore = score;
                bestDist = dist;
            }
        }

        /// <summary>The usable thing <paramref name="c"/> belongs to, if it has something to say right now.</summary>
        static CityInteractable Usable(Collider c)
        {
            var it = c.GetComponentInParent<CityInteractable>();
            if (it == null) return null;
            string prompt;
            try { prompt = it.Prompt; }
            catch { return null; }
            return string.IsNullOrEmpty(prompt) ? null : it;
        }

        /// <summary>Solid and in the way: not a trigger, not a person, not a body or a dropped thing you can reach past.</summary>
        static bool Blocks(Collider c)
        {
            if (c.isTrigger || c is CharacterController) return false;
            var rb = c.attachedRigidbody;
            return rb == null || rb.isKinematic || rb.mass >= 150f;
        }

        /// <summary>Nothing solid between the eye and <paramref name="point"/> (on <paramref name="it"/>).</summary>
        static bool InSight(Vector3 origin, Vector3 point, CityInteractable it, Transform self)
        {
            var v = point - origin;
            float d = v.magnitude - 0.03f;
            if (d <= 0f) return true;
            int n = Physics.RaycastNonAlloc(origin, v / (d + 0.03f), Sight, d, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = Sight[i].collider;
                if (c == null || c.transform.IsChildOf(self) || !Blocks(c)) continue;
                if (c.GetComponentInParent<CityInteractable>() == it) continue;
                return false;
            }
            return true;
        }
    }
}
