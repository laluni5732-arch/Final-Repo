using GameHUD;
using UnityEngine;

namespace Bounties;

public class BountyMinimapTracker : MonoBehaviour
{
	private BountyManager _mgr;

	private MinimapMarker _marker;

	private static Color Red => GameColors.Enemy;

	private static Color Amber => GameColors.Warning;

	private void Awake()
	{
		_mgr = GetComponent<BountyManager>();
		GameObject gameObject = new GameObject("Bounty Minimap Marker");
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		_marker = MinimapMarker.Add(gameObject, MinimapIcon.Diamond, Red, "", "Tracked bounty", clampToEdge: true, 22f, 100);
		_marker.category = MapCategory.Bounty;
		gameObject.SetActive(value: false);
	}

	private void LateUpdate()
	{
		BountyDefinition bountyDefinition = ((_mgr != null) ? _mgr.TrackedNow : null);
		Vector3 position = default(Vector3);
		BountyManager.TrackKind kind = BountyManager.TrackKind.None;
		bool flag = bountyDefinition != null && _mgr.TrackPosition(bountyDefinition, out position, out kind);
		if (_marker.gameObject.activeSelf != flag)
		{
			_marker.gameObject.SetActive(flag);
		}
		if (flag)
		{
			_marker.transform.position = position;
			_marker.color = ((kind == BountyManager.TrackKind.Subject) ? Red : Amber);
			_marker.label = kind switch
			{
				BountyManager.TrackKind.Body => bountyDefinition.subjectName + "'s body", 
				BountyManager.TrackKind.Station => "Police station: turn in " + bountyDefinition.subjectName, 
				_ => bountyDefinition.subjectName, 
			};
		}
	}
}
