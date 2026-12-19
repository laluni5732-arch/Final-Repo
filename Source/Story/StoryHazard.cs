using Bounties;
using Districts;
using GameHUD;
using UnityEngine;

namespace Story;

public sealed class StoryHazard : MonoBehaviour
{
	private enum Kind
	{
		Plate,
		Laser
	}

	private Kind _kind;

	private Vector2 _size;

	private float _length;

	private float _phase;

	private float _nextHit;

	private Renderer _glow;

	private Light _light;

	private Material _on;

	private Material _off;

	private static readonly Color Shock = new Color(0.35f, 0.75f, 1f);

	private static readonly Color LaserRed = new Color(1f, 0.12f, 0.1f);

	private const float Period = 5f;

	private bool Live
	{
		get
		{
			if (_phase < 0f)
			{
				return true;
			}
			float num = Mathf.Repeat(Time.time + _phase, 5f);
			if (_kind != Kind.Plate)
			{
				return num < 3.5f;
			}
			return num < 2.5f;
		}
	}

	public static StoryHazard ShockPlate(Transform root, Vector3 local, Vector2 size, float phase)
	{
		GameObject gameObject = new GameObject("Shock Plate");
		gameObject.transform.SetParent(root, worldPositionStays: false);
		gameObject.transform.localPosition = local;
		StoryHazard storyHazard = gameObject.AddComponent<StoryHazard>();
		storyHazard._kind = Kind.Plate;
		storyHazard._size = size;
		storyHazard._phase = phase;
		CineKit.Box(gameObject.transform, Vector3.zero, new Vector3(size.x, 0.02f, size.y), CineKit.Lit(new Color(0.2f, 0.22f, 0.25f), 0.9f, 0.6f), null, shadows: false);
		storyHazard._on = CineKit.Glow(Shock, 3f);
		storyHazard._off = CineKit.Glow(Shock * 0.15f, 1f);
		storyHazard._glow = CineKit.Box(gameObject.transform, new Vector3(0f, 0.015f, 0f), new Vector3(size.x - 0.2f, 0.01f, size.y - 0.2f), storyHazard._off, null, shadows: false).GetComponent<Renderer>();
		for (int i = 0; i < 4; i++)
		{
			Quaternion quaternion = Quaternion.Euler(0f, (float)i * 90f, 0f);
			CineKit.Box(gameObject.transform, quaternion * new Vector3(0f, 0.02f, size.y * 0.5f - 0.05f), quaternion * new Vector3(size.x, 0.02f, 0.06f), CineKit.Glow(new Color(1f, 0.85f, 0.2f), 1.5f), null, shadows: false);
		}
		storyHazard._light = CineKit.Point(gameObject.transform, new Vector3(0f, 0.4f, 0f), Shock, 0f, 3f);
		return storyHazard;
	}

	public static StoryHazard Laser(Transform root, Vector3 local, float length, float yaw, float phase)
	{
		GameObject gameObject = new GameObject("Laser Tripwire");
		gameObject.transform.SetParent(root, worldPositionStays: false);
		gameObject.transform.localPosition = local;
		gameObject.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		StoryHazard storyHazard = gameObject.AddComponent<StoryHazard>();
		storyHazard._kind = Kind.Laser;
		storyHazard._length = length;
		storyHazard._phase = phase;
		storyHazard._on = CineKit.Glow(LaserRed, 6f);
		storyHazard._off = CineKit.Glow(LaserRed * 0.1f, 1f);
		storyHazard._glow = CineKit.Box(gameObject.transform, Vector3.zero, new Vector3(length, 0.025f, 0.025f), storyHazard._on, null, shadows: false).GetComponent<Renderer>();
		Material m = CineKit.Lit(new Color(0.1f, 0.1f, 0.1f), 0.8f, 0.5f);
		CineKit.Box(gameObject.transform, new Vector3((0f - length) * 0.5f, (0f - local.y) * 0.5f, 0f), new Vector3(0.12f, local.y + 0.2f, 0.12f), m);
		CineKit.Box(gameObject.transform, new Vector3(length * 0.5f, (0f - local.y) * 0.5f, 0f), new Vector3(0.12f, local.y + 0.2f, 0.12f), m);
		storyHazard._light = CineKit.Point(gameObject.transform, Vector3.zero, LaserRed, 0.6f, 2.5f);
		return storyHazard;
	}

	private void Update()
	{
		bool live = Live;
		if (_glow != null)
		{
			_glow.sharedMaterial = (live ? _on : _off);
		}
		if (_light != null)
		{
			_light.intensity = ((!live) ? 0f : ((_kind == Kind.Plate) ? (2.5f + Mathf.PerlinNoise(Time.time * 20f, 0f) * 2f) : 0.6f));
		}
		if (!live || Time.time < _nextHit)
		{
			return;
		}
		PlayerHealth health = LocalPlayer.Health;
		if (health == null || !health.IsAlive)
		{
			return;
		}
		Vector3 vector = base.transform.InverseTransformPoint(LocalPlayer.Position);
		bool num;
		if (_kind != Kind.Plate)
		{
			if (!(Mathf.Abs(vector.x) < _length * 0.5f) || !(Mathf.Abs(vector.z) < 0.45f) || !(vector.y < 0.2f))
			{
				return;
			}
			num = vector.y > 0f - base.transform.localPosition.y - 0.3f;
		}
		else
		{
			if (!(Mathf.Abs(vector.x) < _size.x * 0.5f) || !(Mathf.Abs(vector.z) < _size.y * 0.5f) || !(vector.y < 0.6f))
			{
				return;
			}
			num = vector.y > -0.5f;
		}
		if (num)
		{
			float amount = ((_kind == Kind.Plate) ? 9f : 16f);
			health.TakeDamage(amount, LocalPlayer.Position, Vector3.up);
			_nextHit = Time.time + ((_kind == Kind.Plate) ? 0.5f : 1f);
			if (_kind == Kind.Laser)
			{
				BountyFX.Sound(BountyFX.Thud, base.transform.position, 0.5f, 3f);
			}
		}
	}
}
