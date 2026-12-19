using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

public class CityTrafficSignals : MonoBehaviour
{
	public enum Light : byte
	{
		Green,
		Yellow,
		Red
	}

	public sealed class Signal
	{
		public Vector3 center;

		public float offset;

		public readonly Renderer[] lamps = new Renderer[2];

		public readonly int[] shown = new int[2] { -1, -1 };
	}

	public const float GreenTime = 15f;

	public const float YellowTime = 3.5f;

	public const float AllRedTime = 2f;

	public const float Half = 20.5f;

	public const float Cycle = 41f;

	private const float FlashDontWalk = 5f;

	public readonly List<Signal> signals = new List<Signal>();

	private Material[][] _sets;

	public int Add(Vector3 center, float offset)
	{
		signals.Add(new Signal
		{
			center = center,
			offset = offset
		});
		return signals.Count - 1;
	}

	private float Phase(int signal)
	{
		double num = CityNet.Clock + (double)signals[signal].offset;
		return (float)(num - Math.Floor(num / 41.0) * 41.0);
	}

	public Light State(int signal, int axis)
	{
		if (signal < 0 || signal >= signals.Count)
		{
			return Light.Green;
		}
		float num = Phase(signal) - ((axis == 0) ? 0f : 20.5f);
		if (num < 0f)
		{
			num += 41f;
		}
		if (num < 15f)
		{
			return Light.Green;
		}
		if (num < 18.5f)
		{
			return Light.Yellow;
		}
		return Light.Red;
	}

	public float GreenLeft(int signal, int axis)
	{
		if (signal < 0 || signal >= signals.Count)
		{
			return 99f;
		}
		float num = Phase(signal) - ((axis == 0) ? 0f : 20.5f);
		if (num < 0f)
		{
			num += 41f;
		}
		if (!(num < 15f))
		{
			return 0f;
		}
		return 15f - num;
	}

	private int PedState(int signal, int axis)
	{
		float num = Phase(signal) - ((axis == 0) ? 0f : 20.5f);
		if (num < 0f)
		{
			num += 41f;
		}
		if (num < 10f)
		{
			return 0;
		}
		if (num < 18.5f)
		{
			if (!(Mathf.Repeat(num, 1f) < 0.5f))
			{
				return 2;
			}
			return 1;
		}
		return 1;
	}

	private Material[] SetFor(int vehicle, int ped)
	{
		if (_sets == null)
		{
			CityRuntimeMaterials.Ensure();
			_sets = new Material[9][];
			for (int i = 0; i < 3; i++)
			{
				for (int j = 0; j < 3; j++)
				{
					_sets[i * 3 + j] = new Material[5]
					{
						(i == 2) ? CityRuntimeMaterials.SignalRedOn : CityRuntimeMaterials.SignalRedOff,
						(i == 1) ? CityRuntimeMaterials.SignalYellowOn : CityRuntimeMaterials.SignalYellowOff,
						(i == 0) ? CityRuntimeMaterials.SignalGreenOn : CityRuntimeMaterials.SignalGreenOff,
						(j == 0) ? CityRuntimeMaterials.WalkOn : CityRuntimeMaterials.WalkOff,
						(j == 1) ? CityRuntimeMaterials.DontWalkOn : CityRuntimeMaterials.DontWalkOff
					};
				}
			}
		}
		return _sets[vehicle * 3 + ped];
	}

	private void LateUpdate()
	{
		Camera main = Camera.main;
		Vector3 vector = ((main != null) ? main.transform.position : Vector3.zero);
		for (int i = 0; i < signals.Count; i++)
		{
			Signal signal = signals[i];
			if (main != null && (signal.center - vector).sqrMagnitude > 202500f && (Time.frameCount + i) % 15 != 0)
			{
				continue;
			}
			for (int j = 0; j < 2; j++)
			{
				Renderer renderer = signal.lamps[j];
				if (!(renderer == null))
				{
					int num = (int)State(i, j) * 3 + PedState(i, j);
					if (num != signal.shown[j])
					{
						signal.shown[j] = num;
						renderer.sharedMaterials = SetFor(num / 3, num % 3);
					}
				}
			}
		}
	}
}
