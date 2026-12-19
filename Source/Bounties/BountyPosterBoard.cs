using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bounties;

public class BountyPosterBoard : MonoBehaviour
{
	public static float Interval = 7f;

	public static float Range = 110f;

	private static BountyPosterBoard _instance;

	private readonly List<BountyDefinition> _list = new List<BountyDefinition>();

	private float _nextList;

	private float _nextScan;

	private const float ScanInterval = 0.05f;

	public static IReadOnlyList<BountyDefinition> Showing
	{
		get
		{
			if (!(_instance != null))
			{
				return Array.Empty<BountyDefinition>();
			}
			return _instance._list;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
	}

	public static void Ensure()
	{
		if (!(_instance != null) && Application.isPlaying)
		{
			GameObject obj = new GameObject("Wanted Posters")
			{
				hideFlags = HideFlags.DontSave
			};
			UnityEngine.Object.DontDestroyOnLoad(obj);
			_instance = obj.AddComponent<BountyPosterBoard>();
		}
	}

	private void Update()
	{
		if (Time.unscaledTime >= _nextList)
		{
			_nextList = Time.unscaledTime + 2f;
			_list.Clear();
			try
			{
				_list.AddRange(BountyManager.AccessibleCatalog());
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		BountyPosterArt.Pump();
		if (Time.unscaledTime < _nextScan)
		{
			return;
		}
		_nextScan = Time.unscaledTime + 0.05f;
		Camera main = Camera.main;
		Vector3 vector = ((main != null) ? main.transform.position : Vector3.zero);
		float num = Range * Range;
		float time = Time.time;
		foreach (BountyPoster item in BountyPoster.All)
		{
			if (item == null || item.target == null || (main != null && (item.pos - vector).sqrMagnitude > num))
			{
				continue;
			}
			BountyDefinition bountyDefinition = null;
			if (_list.Count > 0)
			{
				int num2 = Mathf.FloorToInt((time + item.phase) / Interval);
				bountyDefinition = _list[(num2 % _list.Count + _list.Count) % _list.Count];
			}
			if (item.flashUntil > 0f)
			{
				if (!(time < item.flashUntil))
				{
					item.flashUntil = -1f;
					Show(item, item.pending);
				}
			}
			else if ((!item.hasShown || !(bountyDefinition == item.shown)) && !(((bountyDefinition != null) ? BountyPosterArt.Get(bountyDefinition, item.style) : BountyPosterArt.Idle(item.style)) == null))
			{
				if (!item.hasShown)
				{
					Show(item, bountyDefinition);
					continue;
				}
				item.pending = bountyDefinition;
				item.flashUntil = time + ((item.style == PosterStyle.Paper) ? 0.22f : 0.12f);
				item.target.sharedMaterial = BountyPosterArt.Blank(item.style);
			}
		}
	}

	private static void Show(BountyPoster p, BountyDefinition def)
	{
		Material material = ((def != null) ? BountyPosterArt.Get(def, p.style) : BountyPosterArt.Idle(p.style));
		if (material == null)
		{
			material = BountyPosterArt.Placeholder(p.style);
		}
		p.target.sharedMaterial = material;
		p.shown = def;
		p.hasShown = true;
	}
}
