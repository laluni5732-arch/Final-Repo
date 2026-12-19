using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bounties;

public class BountyHazard : MonoBehaviour
{
	public float radius = 1.8f;

	public float damagePerSecond = 8f;

	public float duration = 4f;

	public Color color = new Color(0.5f, 1f, 0.2f);

	private float _age;

	private float _tick;

	private MeshRenderer _mr;

	public static BountyHazard Create(Vector3 position, float radius, float dps, float duration, Color color)
	{
		GameObject gameObject = new GameObject("Hazard");
		gameObject.transform.position = position + Vector3.up * 0.04f;
		gameObject.transform.localScale = new Vector3(radius, 1f, radius);
		gameObject.AddComponent<MeshFilter>().sharedMesh = BountyFX.DiscMesh;
		BountyHazard bountyHazard = gameObject.AddComponent<BountyHazard>();
		bountyHazard._mr = gameObject.AddComponent<MeshRenderer>();
		bountyHazard._mr.sharedMaterial = BountyFX.Transparent;
		bountyHazard._mr.shadowCastingMode = ShadowCastingMode.Off;
		bountyHazard.radius = radius;
		bountyHazard.damagePerSecond = dps;
		bountyHazard.duration = duration;
		bountyHazard.color = color;
		Light light = gameObject.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = color;
		light.range = radius * 2f;
		light.intensity = 0.8f;
		light.shadows = LightShadows.None;
		return bountyHazard;
	}

	private void Update()
	{
		_age += Time.deltaTime;
		if (_age >= duration)
		{
			Object.Destroy(base.gameObject);
			return;
		}
		float num = Mathf.Clamp01(_age / 0.15f) * Mathf.Clamp01((duration - _age) / 0.6f);
		float num2 = 0.8f + 0.2f * Mathf.Sin(Time.time * 7f + base.transform.position.x);
		BountyFX.SetColor(_mr, BountyFX.Hdr(color, 0.9f * num2, 0.32f * num));
		_tick -= Time.deltaTime;
		if (_tick > 0f)
		{
			return;
		}
		_tick = 0.25f;
		CityPlayerController active = CityPlayerController.Active;
		if (active == null)
		{
			return;
		}
		Vector3 vector = active.transform.position - base.transform.position;
		if (Mathf.Abs(vector.y) < 1.2f && new Vector2(vector.x, vector.z).magnitude < radius)
		{
			PlayerHealth component = active.GetComponent<PlayerHealth>();
			if (component != null)
			{
				component.TakeDamage(damagePerSecond * 0.25f, active.transform.position, Vector3.up);
			}
		}
	}
}
