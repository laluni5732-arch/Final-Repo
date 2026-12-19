using UnityEngine;

namespace GameHUD;

[DisallowMultipleComponent]
public sealed class ItemGripMarker : MonoBehaviour
{
	public GripKind kind;

	[Range(0f, 1f)]
	[Tooltip("Finger curl: 0 open, 1 fist.")]
	public float fingers = 0.92f;

	[Range(-1f, 1f)]
	[Tooltip("Index (trigger) finger curl; -1 = same as the fingers.")]
	public float index = -1f;

	[Range(0f, 1f)]
	[Tooltip("Thumb wrap.")]
	public float thumb = 0.8f;
}
