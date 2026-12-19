using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

[DisallowMultipleComponent]
public class CityLightManager : MonoBehaviour
{
	private const float RankInterval = 0.25f;

	private const float FadeSpeed = 2.5f;

	private readonly List<Light> _lights = new List<Light>();

	private readonly List<float> _base = new List<float>();

	private readonly List<float> _level = new List<float>();

	private readonly List<bool> _want = new List<bool>();

	private readonly List<float> _range = new List<float>();

	private float[] _keys = new float[0];

	private int[] _order = new int[0];

	private float _nextRank;

	private int _version = -1;

	private Vector3 _lastCam = new Vector3(1E+09f, 0f, 0f);

	public static CityLightManager Instance { get; private set; }

	public int Count => _lights.Count;

	public int ActiveCount { get; private set; }

	private void OnEnable()
	{
		Instance = this;
	}

	private IEnumerator Start()
	{
		yield return null;
		RegisterAllUnder(base.transform);
		yield return new WaitForSeconds(3f);
		RegisterAllUnder(base.transform);
	}

	private void OnDisable()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	public void Register(Light l)
	{
		if (!(l == null) && l.type != LightType.Directional && !_lights.Contains(l))
		{
			_lights.Add(l);
			_base.Add(l.intensity);
			_level.Add(0f);
			_want.Add(item: false);
			_range.Add(l.range);
			l.enabled = false;
			_nextRank = 0f;
		}
	}

	public void RegisterAllUnder(Transform root)
	{
		Light[] componentsInChildren = root.GetComponentsInChildren<Light>(includeInactive: false);
		foreach (Light light in componentsInChildren)
		{
			if (light.enabled && light.type != LightType.Directional)
			{
				Register(light);
			}
		}
	}

	private void LateUpdate()
	{
		Camera main = Camera.main;
		if (main == null || _lights.Count == 0)
		{
			return;
		}
		Vector3 position = main.transform.position;
		float unscaledTime = Time.unscaledTime;
		if (_version != CityGraphics.Version || unscaledTime >= _nextRank || (position - _lastCam).sqrMagnitude > 625f)
		{
			_version = CityGraphics.Version;
			_nextRank = unscaledTime + 0.25f;
			_lastCam = position;
			Rank(position);
		}
		float maxDelta = Time.unscaledDeltaTime * 2.5f;
		int num = 0;
		for (int i = 0; i < _lights.Count; i++)
		{
			Light light = _lights[i];
			if (light == null)
			{
				continue;
			}
			float num2 = (_want[i] ? 1f : 0f);
			float num3 = _level[i];
			if (num3 != num2)
			{
				num3 = Mathf.MoveTowards(num3, num2, maxDelta);
				_level[i] = num3;
				light.intensity = _base[i] * num3;
				bool flag = num3 > 0.001f;
				if (light.enabled != flag)
				{
					light.enabled = flag;
				}
			}
			if (num3 > 0f)
			{
				num++;
			}
		}
		ActiveCount = num;
	}

	private void Rank(Vector3 cam)
	{
		int count = _lights.Count;
		if (_keys.Length < count)
		{
			_keys = new float[count];
			_order = new int[count];
		}
		float num = Mathf.Max(0f, CityGraphics.LightDistance);
		int num2 = 0;
		for (int i = 0; i < count; i++)
		{
			Light light = _lights[i];
			if (light == null)
			{
				_want[i] = false;
				continue;
			}
			float num3 = Mathf.Max(0f, Vector3.Distance(cam, light.transform.position) - _range[i]);
			if (_want[i])
			{
				num3 -= 6f;
			}
			_want[i] = false;
			if (!(num3 > num))
			{
				_keys[num2] = num3;
				_order[num2] = i;
				num2++;
			}
		}
		Array.Sort(_keys, _order, 0, num2);
		int num4 = Mathf.Min(num2, Mathf.Max(0, CityGraphics.MaxLights));
		for (int j = 0; j < num4; j++)
		{
			_want[_order[j]] = true;
		}
	}
}
