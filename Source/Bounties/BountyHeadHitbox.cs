using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Bounties;

[DefaultExecutionOrder(1000)]
[DisallowMultipleComponent]
public sealed class BountyHeadHitbox : MonoBehaviour, IPreferredHitbox
{
	private sealed class Scanner : MonoBehaviour
	{
		private float _next;

		private void Update()
		{
			if (Time.unscaledTime < _next)
			{
				return;
			}
			_next = Time.unscaledTime + 0.3f;
			BountyTarget[] array = Object.FindObjectsByType<BountyTarget>(FindObjectsSortMode.None);
			foreach (BountyTarget bountyTarget in array)
			{
				if (bountyTarget != null && bountyTarget.IsAlive && bountyTarget.GetComponentInChildren<BountyHeadHitbox>(includeInactive: true) == null)
				{
					Attach(bountyTarget);
				}
			}
		}
	}

	public const float RadiusShare = 0.06f;

	public const float LiftShare = 0.045f;

	private SphereCollider _col;

	private CharacterController _ignoredPlayer;

	private static readonly List<BountyHeadHitbox> All = new List<BountyHeadHitbox>();

	public BountyTarget Target { get; private set; }

	public static void Attach(BountyTarget t)
	{
		if (t == null)
		{
			return;
		}
		foreach (BountyHeadHitbox item in All)
		{
			if (item != null && item.Target == t)
			{
				return;
			}
		}
		GameObject obj = new GameObject("Head Hitbox");
		obj.layer = 9;
		obj.hideFlags = HideFlags.DontSave;
		obj.transform.SetParent(t.transform, worldPositionStays: false);
		obj.AddComponent<BountyHeadHitbox>().Init(t);
	}

	private void Init(BountyTarget t)
	{
		Target = t;
		_col = base.gameObject.AddComponent<SphereCollider>();
		_col.radius = 0.06f * t.Height;
		CharacterController component = t.GetComponent<CharacterController>();
		if (component != null)
		{
			Physics.IgnoreCollision(component, _col, ignore: true);
		}
		All.Add(this);
		Follow();
	}

	private void OnDestroy()
	{
		All.Remove(this);
	}

	private void LateUpdate()
	{
		Follow();
	}

	private void Follow()
	{
		if (_col == null)
		{
			return;
		}
		if (Target == null)
		{
			Object.Destroy(base.gameObject);
			return;
		}
		Transform transform = ((Target.Rig != null) ? Target.Rig.Head : null);
		bool flag = transform != null && Target.IsAlive && transform.IsChildOf(Target.transform);
		if (_col.enabled != flag)
		{
			_col.enabled = flag;
		}
		if (flag)
		{
			base.transform.position = transform.position + Vector3.up * (0.045f * Target.Height);
			CityPlayerController active = CityPlayerController.Active;
			CharacterController characterController = ((active != null) ? active.GetComponent<CharacterController>() : null);
			if (characterController != null && characterController != _ignoredPlayer)
			{
				Physics.IgnoreCollision(characterController, _col, ignore: true);
				_ignoredPlayer = characterController;
			}
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		All.Clear();
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Hook()
	{
		BountyTarget.Spawned -= Attach;
		BountyTarget.Spawned += Attach;
		GameObject obj = new GameObject("Bounty Head Hitboxes")
		{
			hideFlags = HideFlags.HideAndDontSave
		};
		Object.DontDestroyOnLoad(obj);
		obj.AddComponent<Scanner>();
	}
}
