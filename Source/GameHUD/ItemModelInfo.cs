using UnityEngine;

namespace GameHUD;

[DisallowMultipleComponent]
public sealed class ItemModelInfo : MonoBehaviour
{
	[Tooltip("Aiming down sights: distance from the eye to the \"Sight\" marker (metres).")]
	public float sightRelief = 0.2f;
}
