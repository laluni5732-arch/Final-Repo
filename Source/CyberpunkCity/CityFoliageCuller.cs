using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

public class CityFoliageCuller : MonoBehaviour
{
	public float baseDistance = 240f;

	private const int Slices = 8;

	private Renderer[] _renderers = new Renderer[0];

	private Bounds[] _bounds = new Bounds[0];

	private bool[] _on = new bool[0];

	private int _next;

	private bool _showAll;

	private static readonly List<CityFoliageCuller> _all = new List<CityFoliageCuller>();

	public int Count => _renderers.Length;

	public static IReadOnlyList<CityFoliageCuller> All => _all;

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

	public void Init(List<Renderer> renderers)
	{
		_renderers = renderers.ToArray();
		_bounds = new Bounds[_renderers.Length];
		_on = new bool[_renderers.Length];
		for (int i = 0; i < _renderers.Length; i++)
		{
			_bounds[i] = ((_renderers[i] != null) ? _renderers[i].bounds : default(Bounds));
			_on[i] = _renderers[i] != null && _renderers[i].enabled;
		}
		_next = 0;
	}

	public void ShowAll(bool on)
	{
		_showAll = on;
		if (!on)
		{
			return;
		}
		for (int i = 0; i < _renderers.Length; i++)
		{
			if (!(_renderers[i] == null))
			{
				_renderers[i].enabled = true;
				_on[i] = true;
			}
		}
	}

	private void LateUpdate()
	{
		int num = _renderers.Length;
		if (num == 0 || _showAll)
		{
			return;
		}
		Camera main = Camera.main;
		if (main == null)
		{
			return;
		}
		Vector3 position = main.transform.position;
		float num2 = baseDistance * Mathf.Max(1f, QualitySettings.lodBias);
		float num3 = num2 * num2;
		int num4 = num / 8 + 1;
		for (int i = 0; i < num4; i++)
		{
			int next = _next;
			_next = (_next + 1) % num;
			Renderer renderer = _renderers[next];
			if (!(renderer == null))
			{
				bool flag = _bounds[next].SqrDistance(position) < num3;
				if (flag != _on[next])
				{
					_on[next] = flag;
					renderer.enabled = flag;
				}
			}
		}
	}
}
