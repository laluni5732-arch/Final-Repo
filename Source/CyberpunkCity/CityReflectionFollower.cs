using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

[RequireComponent(typeof(ReflectionProbe))]
public class CityReflectionFollower : MonoBehaviour
{
	public float moveThreshold = 3f;

	public float minInterval = 0.75f;

	public float maxInterval = 4f;

	public float maxRenderSpeed = 9f;

	private ReflectionProbe _probe;

	private Vector3 _lastPos = new Vector3(1000000f, 0f, 0f);

	private Vector3 _prevFramePos;

	private float _speed;

	private float _lastTime = -100f;

	private int _renderId = -1;

	private int _quality = -1;

	private void Awake()
	{
		_probe = GetComponent<ReflectionProbe>();
		_probe.mode = ReflectionProbeMode.Realtime;
		_probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
		_probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
		_probe.resolution = 128;
		_probe.hdr = true;
		_probe.size = new Vector3(180f, 90f, 180f);
		_probe.boxProjection = false;
		_probe.importance = 1;
		_probe.nearClipPlane = 1.2f;
		_probe.farClipPlane = 450f;
		_probe.intensity = 1f;
		_probe.blendDistance = 2f;
	}

	private void ApplyQuality()
	{
		_quality = Mathf.Clamp(CityGraphics.Reflections, 0, 2);
		_probe.enabled = _quality > 0;
		if (_quality == 1)
		{
			_probe.resolution = 64;
			_probe.farClipPlane = 160f;
			moveThreshold = 14f;
			minInterval = 3f;
			maxInterval = 20f;
		}
		else if (_quality == 2)
		{
			_probe.resolution = 128;
			_probe.farClipPlane = 320f;
			moveThreshold = 6f;
			minInterval = 1.5f;
			maxInterval = 8f;
		}
		_lastTime = -100f;
	}

	private void LateUpdate()
	{
		if (_quality != Mathf.Clamp(CityGraphics.Reflections, 0, 2))
		{
			ApplyQuality();
		}
		if (_quality == 0)
		{
			return;
		}
		Camera main = Camera.main;
		if (main == null)
		{
			return;
		}
		Vector3 position = main.transform.position;
		float num = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
		_speed = Mathf.Lerp(_speed, Mathf.Min((position - _prevFramePos).magnitude / num, 200f), Mathf.Clamp01(num * 4f));
		_prevFramePos = position;
		int num2;
		if (_renderId >= 0)
		{
			num2 = (_probe.IsFinishedRendering(_renderId) ? 1 : 0);
			if (num2 == 0)
			{
				goto IL_00c0;
			}
		}
		else
		{
			num2 = 1;
		}
		base.transform.position = position;
		goto IL_00c0;
		IL_00c0:
		float num3 = Time.unscaledTime - _lastTime;
		bool flag = (position - _lastPos).sqrMagnitude > moveThreshold * moveThreshold;
		bool flag2 = _renderId < 0;
		if (num2 != 0 && num3 > minInterval && (flag || num3 > maxInterval) && (flag2 || _speed < maxRenderSpeed))
		{
			_renderId = _probe.RenderProbe();
			_lastPos = position;
			_lastTime = Time.unscaledTime;
		}
	}
}
