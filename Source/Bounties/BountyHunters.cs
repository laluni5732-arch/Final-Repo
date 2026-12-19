using System;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Bounties;

public static class BountyHunters
{
	private sealed class LocalHunter : IBountyHunter
	{
		private CityPlayerController _pc;

		private PlayerHealth _health;

		private CharacterController _cc;

		private CityPlayerController Pc
		{
			get
			{
				CityPlayerController active = CityPlayerController.Active;
				if (active != _pc)
				{
					_pc = active;
					_health = ((active != null) ? active.GetComponent<PlayerHealth>() : null);
					_cc = ((active != null) ? active.GetComponent<CharacterController>() : null);
				}
				return active;
			}
		}

		public bool Targetable
		{
			get
			{
				CityPlayerController pc = Pc;
				if (pc != null && pc.isActiveAndEnabled)
				{
					return !LocalHidden;
				}
				return false;
			}
		}

		public bool Alive
		{
			get
			{
				if (Pc != null)
				{
					if (!(_health == null))
					{
						return _health.IsAlive;
					}
					return true;
				}
				return false;
			}
		}

		public float Noticeability => LocalNoticeability;

		public Transform Root
		{
			get
			{
				if (!(Pc != null))
				{
					return null;
				}
				return _pc.transform;
			}
		}

		public Vector3 EyePosition
		{
			get
			{
				CityPlayerController pc = Pc;
				if (pc == null)
				{
					return Vector3.zero;
				}
				if (!(pc.playerCamera != null))
				{
					return pc.transform.position + Vector3.up * 1.6f;
				}
				return pc.playerCamera.transform.position;
			}
		}

		public Vector3 Velocity
		{
			get
			{
				if (!(Pc != null) || !(_cc != null) || !_cc.enabled)
				{
					return Vector3.zero;
				}
				return _cc.velocity;
			}
		}

		public bool TakeHit(float damage, Vector3 point, Vector3 knockback)
		{
			CityPlayerController pc = Pc;
			if (pc == null || _health == null || !_health.IsAlive)
			{
				return false;
			}
			_health.TakeDamage(damage, point, knockback.normalized);
			if (knockback.sqrMagnitude > 0.01f)
			{
				pc.AddImpulse(knockback);
			}
			return true;
		}
	}

	private static readonly List<IBountyHunter> Others = new List<IBountyHunter>();

	private static readonly LocalHunter LocalPlayer = new LocalHunter();

	private static int _partySize = 1;

	public static float LocalNoticeability = 1f;

	public static bool LocalHidden;

	public static int LocalSpace;

	public static Func<IBountyHunter, int> RemoteSpace;

	public static int PartySize
	{
		get
		{
			return _partySize;
		}
		set
		{
			value = Mathf.Max(1, value);
			if (value != _partySize)
			{
				_partySize = value;
				BountyHunters.PartySizeChanged?.Invoke();
			}
		}
	}

	public static IBountyHunter Local
	{
		get
		{
			if (!(CityPlayerController.Active != null))
			{
				return null;
			}
			return LocalPlayer;
		}
	}

	public static event Action PartySizeChanged;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Others.Clear();
		_partySize = 1;
		BountyHunters.PartySizeChanged = null;
		LocalNoticeability = 1f;
		LocalHidden = false;
		LocalSpace = 0;
		RemoteSpace = null;
	}

	public static int SpaceOf(IBountyHunter h)
	{
		if (h == null)
		{
			return 0;
		}
		if (h == LocalPlayer)
		{
			return LocalSpace;
		}
		if (RemoteSpace == null)
		{
			return 0;
		}
		return RemoteSpace(h);
	}

	public static bool InSpace(IBountyHunter h, int space)
	{
		return SpaceOf(h) == space;
	}

	public static void Register(IBountyHunter hunter)
	{
		if (hunter != null && !Others.Contains(hunter))
		{
			Others.Add(hunter);
		}
	}

	public static void Unregister(IBountyHunter hunter)
	{
		Others.Remove(hunter);
	}

	public static void Collect(List<IBountyHunter> into)
	{
		into.Clear();
		if (CityPlayerController.Active != null)
		{
			into.Add(LocalPlayer);
		}
		for (int num = Others.Count - 1; num >= 0; num--)
		{
			IBountyHunter bountyHunter = Others[num];
			if (bountyHunter == null || (bountyHunter is UnityEngine.Object obj && obj == null))
			{
				Others.RemoveAt(num);
			}
			else
			{
				into.Add(bountyHunter);
			}
		}
	}

	public static void HitLocal(float damage, Vector3 point, Vector3 knockback)
	{
		if (Local != null && LocalPlayer.TakeHit(damage, point, knockback))
		{
			BountyFX.Sound(BountyFX.Thud, LocalPlayer.EyePosition - Vector3.up * 0.45f, 0.8f, UnityEngine.Random.Range(0.85f, 1.1f));
		}
	}
}
