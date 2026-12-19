using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

[RequireComponent(typeof(ParticleSystem))]
public class CityRain : MonoBehaviour
{
	public float heightAboveCamera = 30f;

	[Tooltip("Drops per second at full density (Options > Graphics > Rain scales it).")]
	public float baseRate = 6000f;

	private Camera _cam;

	private ParticleSystemRenderer _renderer;

	private ParticleSystem _ps;

	private int _graphicsVersion = -1;

	private static readonly List<CityRain> _all = new List<CityRain>();

	public static IReadOnlyList<CityRain> All => _all;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_all.Clear();
	}

	private void OnEnable()
	{
		if (!_all.Contains(this))
		{
			_all.Add(this);
		}
	}

	private void OnDisable()
	{
		_all.Remove(this);
	}

	private void LateUpdate()
	{
		if (_graphicsVersion != CityGraphics.Version)
		{
			_graphicsVersion = CityGraphics.Version;
			if (_ps == null)
			{
				_ps = GetComponent<ParticleSystem>();
			}
			ParticleSystem.EmissionModule emission = _ps.emission;
			emission.rateOverTime = baseRate * Mathf.Clamp01(CityGraphics.RainDensity);
			if (CityGraphics.RainDensity <= 0f && _ps.particleCount > 0)
			{
				_ps.Clear();
			}
		}
		if (_cam == null || !_cam.isActiveAndEnabled)
		{
			_cam = Camera.main;
		}
		if (!(_cam == null))
		{
			Vector3 position = _cam.transform.position;
			base.transform.position = position + Vector3.up * heightAboveCamera;
			if (_renderer == null)
			{
				_renderer = GetComponent<ParticleSystemRenderer>();
			}
			bool flag = CityInteriorVolume.IsInside(position);
			if (_renderer.enabled == flag)
			{
				_renderer.enabled = !flag;
			}
		}
	}

	public static GameObject Create(Transform parent, Material material, float intensity)
	{
		GameObject obj = new GameObject("Rain");
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.localPosition = Vector3.up * 30f;
		ParticleSystem particleSystem = obj.AddComponent<ParticleSystem>();
		particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = particleSystem.main;
		main.loop = true;
		main.playOnAwake = true;
		main.duration = 5f;
		main.startLifetime = 1.4f;
		main.startSpeed = new ParticleSystem.MinMaxCurve(38f, 48f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
		main.startColor = new Color(0.7f, 0.8f, 1f, 0.5f);
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.maxParticles = 20000;
		main.gravityModifier = 0.4f;
		ParticleSystem.EmissionModule emission = particleSystem.emission;
		emission.rateOverTime = 6000f * intensity;
		ParticleSystem.ShapeModule shape = particleSystem.shape;
		shape.shapeType = ParticleSystemShapeType.Box;
		shape.scale = new Vector3(90f, 90f, 1f);
		shape.rotation = new Vector3(90f, 0f, 0f);
		ParticleSystemRenderer component = obj.GetComponent<ParticleSystemRenderer>();
		component.renderMode = ParticleSystemRenderMode.Stretch;
		component.velocityScale = 0.03f;
		component.lengthScale = 2f;
		component.sharedMaterial = material;
		component.shadowCastingMode = ShadowCastingMode.Off;
		component.receiveShadows = false;
		obj.AddComponent<CityRain>().baseRate = 6000f * intensity;
		particleSystem.Play();
		return obj;
	}
}
