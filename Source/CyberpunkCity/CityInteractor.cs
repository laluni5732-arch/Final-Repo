using UnityEngine;

namespace CyberpunkCity;

public class CityInteractor : MonoBehaviour
{
	public float range = 2.6f;

	private bool _wasLocked;

	private GUIStyle _style;

	private string _prompt;

	private string _promptFor;

	private int _promptVersion = -1;

	public static bool HideDot;

	private static readonly RaycastHit[] Hits = new RaycastHit[16];

	private const float NearRadius = 0.35f;

	private static readonly Collider[] Near = new Collider[32];

	private static readonly RaycastHit[] Sight = new RaycastHit[16];

	public CityInteractable Hovered { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		HideDot = false;
	}

	private void OnDisable()
	{
		Hovered = null;
	}

	private void Update()
	{
		Hovered = Pick();
		bool flag = false;
		if (!Keybinds.CaptureBusy)
		{
			flag = Keybinds.Down(GameAction.Interact, _wasLocked);
		}
		if (CityPlayerController.UIWantsCursor)
		{
			flag = false;
		}
		if (flag && Hovered != null)
		{
			Hovered.Interact();
		}
		_wasLocked = Cursor.lockState == CursorLockMode.Locked;
	}

	private void OnGUI()
	{
		if (CityPlayerController.UIWantsCursor)
		{
			return;
		}
		float num = (float)Screen.width * 0.5f;
		float num2 = (float)Screen.height * 0.5f;
		Color color = GUI.color;
		GUI.color = ((Hovered != null) ? new Color(0.3f, 1f, 0.9f, 0.95f) : new Color(1f, 1f, 1f, 0.6f));
		if (!HideDot)
		{
			GUI.DrawTexture(new Rect(num - 2f, num2 - 2f, 4f, 4f), Texture2D.whiteTexture);
		}
		if (Hovered != null)
		{
			if (_style == null)
			{
				_style = new GUIStyle(GUI.skin.label)
				{
					fontSize = 16,
					alignment = TextAnchor.UpperCenter,
					fontStyle = FontStyle.Bold
				};
			}
			if (_promptVersion != Keybinds.Version || _promptFor != Hovered.Prompt)
			{
				_promptVersion = Keybinds.Version;
				_promptFor = Hovered.Prompt;
				_prompt = "[" + Keybinds.Name(GameAction.Interact) + "]  " + _promptFor;
			}
			GUI.color = Color.black;
			GUI.Label(new Rect(num - 199f, num2 + 19f, 400f, 30f), _prompt, _style);
			GUI.color = new Color(0.4f, 1f, 0.95f);
			GUI.Label(new Rect(num - 200f, num2 + 18f, 400f, 30f), _prompt, _style);
		}
		GUI.color = color;
	}

	private CityInteractable Pick()
	{
		Vector3 position = base.transform.position;
		Vector3 forward = base.transform.forward;
		Transform root = base.transform.root;
		int num = Physics.RaycastNonAlloc(position, forward, Hits, range, -1, QueryTriggerInteraction.Collide);
		float distance = range;
		float num2 = float.MaxValue;
		Collider collider = null;
		for (int i = 0; i < num; i++)
		{
			Collider collider2 = Hits[i].collider;
			if (!(collider2 == null) && !collider2.transform.IsChildOf(root))
			{
				if (Hits[i].distance < num2)
				{
					num2 = Hits[i].distance;
					collider = collider2;
				}
				if (Blocks(collider2) && Hits[i].distance < distance)
				{
					distance = Hits[i].distance;
				}
			}
		}
		CityInteractable best = null;
		float bestScore = float.MaxValue;
		float bestDist = float.MaxValue;
		for (int j = 0; j < num; j++)
		{
			Collider collider3 = Hits[j].collider;
			if (!(collider3 == null) && !(Hits[j].distance > distance + 0.02f) && !collider3.transform.IsChildOf(root))
			{
				CityInteractable cityInteractable = Usable(collider3);
				if (!(cityInteractable == null))
				{
					Consider(cityInteractable, 0.35f * Vector3.Angle(forward, collider3.bounds.center - position), Hits[j].distance, ref best, ref bestScore, ref bestDist);
				}
			}
		}
		Vector3 point = position + forward * Mathf.Max(0.3f, distance);
		int num3 = Physics.OverlapCapsuleNonAlloc(position + forward * 0.15f, point, 0.35f, Near, -1, QueryTriggerInteraction.Collide);
		for (int k = 0; k < num3; k++)
		{
			Collider collider4 = Near[k];
			if (collider4 == null || collider4.transform.IsChildOf(root))
			{
				continue;
			}
			Bounds bounds = collider4.bounds;
			if (bounds.Contains(position))
			{
				continue;
			}
			CityInteractable cityInteractable2 = Usable(collider4);
			if (cityInteractable2 == null)
			{
				continue;
			}
			Vector3 vector = bounds.ClosestPoint(position + forward * Mathf.Clamp(Vector3.Dot(bounds.center - position, forward), 0f, distance));
			Vector3 vector2 = vector - position;
			float num4 = Vector3.Dot(vector2, forward);
			if (!(num4 <= 0.05f) && !(num4 > distance + 0.02f))
			{
				bool flag = bounds.size.magnitude < 0.9f;
				float magnitude = (vector2 - forward * num4).magnitude;
				float num5 = Vector3.Angle(forward, vector2);
				if (!(magnitude > (flag ? 0.3f : 0.12f)) && !(num5 > (flag ? 12f : 5f)) && InSight(position, vector, cityInteractable2, root))
				{
					Consider(cityInteractable2, num5 + 0.35f * Vector3.Angle(forward, bounds.center - position), num4, ref best, ref bestScore, ref bestDist);
				}
			}
		}
		if (best != null)
		{
			return best;
		}
		if (!(collider != null))
		{
			return null;
		}
		return collider.GetComponentInParent<CityInteractable>();
	}

	private static void Consider(CityInteractable it, float score, float dist, ref CityInteractable best, ref float bestScore, ref float bestDist)
	{
		if (score < bestScore - 0.01f || (score <= bestScore + 0.01f && dist < bestDist))
		{
			best = it;
			bestScore = score;
			bestDist = dist;
		}
	}

	private static CityInteractable Usable(Collider c)
	{
		CityInteractable componentInParent = c.GetComponentInParent<CityInteractable>();
		if (componentInParent == null)
		{
			return null;
		}
		string prompt;
		try
		{
			prompt = componentInParent.Prompt;
		}
		catch
		{
			return null;
		}
		if (!string.IsNullOrEmpty(prompt))
		{
			return componentInParent;
		}
		return null;
	}

	private static bool Blocks(Collider c)
	{
		if (c.isTrigger || c is CharacterController)
		{
			return false;
		}
		Rigidbody attachedRigidbody = c.attachedRigidbody;
		if (!(attachedRigidbody == null) && !attachedRigidbody.isKinematic)
		{
			return attachedRigidbody.mass >= 150f;
		}
		return true;
	}

	private static bool InSight(Vector3 origin, Vector3 point, CityInteractable it, Transform self)
	{
		Vector3 vector = point - origin;
		float num = vector.magnitude - 0.03f;
		if (num <= 0f)
		{
			return true;
		}
		int num2 = Physics.RaycastNonAlloc(origin, vector / (num + 0.03f), Sight, num, -1, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < num2; i++)
		{
			Collider collider = Sight[i].collider;
			if (!(collider == null) && !collider.transform.IsChildOf(self) && Blocks(collider) && !(collider.GetComponentInParent<CityInteractable>() == it))
			{
				return false;
			}
		}
		return true;
	}
}
