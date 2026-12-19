using GameHUD;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// Puts the tracked bounty on the minimap: a red diamond on the target, amber on its body once it's down, and on
    /// the nearest police station while you have the body (over your shoulder, on your bike, in the trunk of the car
    /// you're in). Pinned to the rim of the minimap while it is out of range. Added next to the <see cref="BountyManager"/>.
    /// </summary>
    public class BountyMinimapTracker : MonoBehaviour
    {
        // Palette roles (Options > Accessibility): bounty targets, and the warning colour once the target's down.
        static Color Red => GameColors.Enemy;
        static Color Amber => GameColors.Warning;

        BountyManager _mgr;
        MinimapMarker _marker;

        void Awake()
        {
            _mgr = GetComponent<BountyManager>();
            var go = new GameObject("Bounty Minimap Marker");
            go.transform.SetParent(transform, false);
            _marker = MinimapMarker.Add(go, MinimapIcon.Diamond, Red, "", "Tracked bounty", clampToEdge: true, size: 22f, priority: 100);
            _marker.category = MapCategory.Bounty;
            go.SetActive(false);
        }

        void LateUpdate()
        {
            var def = _mgr != null ? _mgr.TrackedNow : null;
            Vector3 pos = default;
            var kind = BountyManager.TrackKind.None;
            bool on = def != null && _mgr.TrackPosition(def, out pos, out kind);
            if (_marker.gameObject.activeSelf != on) _marker.gameObject.SetActive(on);
            if (!on) return;
            _marker.transform.position = pos;
            _marker.color = kind == BountyManager.TrackKind.Subject ? Red : Amber;
            _marker.label = kind == BountyManager.TrackKind.Station ? "Police station: turn in " + def.subjectName
                : kind == BountyManager.TrackKind.Body ? def.subjectName + "'s body" : def.subjectName;
        }
    }
}
