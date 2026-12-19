using System;
using System.Collections.Generic;
using Progression;
using UnityEngine;

namespace Districts;

public static class CityZones
{
	private static ZoneDefinition[] _defs;

	private static ZoneId[,] _blocks;

	private static float _originX;

	private static float _originZ;

	private static float _pitch;

	private static float _road;

	private static int _nx;

	private static int _nz;

	private static readonly List<(ZoneId zone, Rect rect)> _regions = new List<(ZoneId, Rect)>();

	private static readonly Dictionary<ZoneId, List<Vector3>> _walkPoints = new Dictionary<ZoneId, List<Vector3>>();

	public static int LevelOverride = -1;

	public static Func<bool> OffStreetsCheck;

	public const float OffStreetsHeight = 1000f;

	public static bool OffStreets
	{
		get
		{
			try
			{
				return OffStreetsCheck != null && OffStreetsCheck();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				return false;
			}
		}
	}

	public static bool HasLayout => _blocks != null;

	public static int BlocksX => _nx;

	public static int BlocksZ => _nz;

	public static float Pitch => _pitch;

	public static float RoadWidth => _road;

	public static Vector2 Origin => new Vector2(_originX, _originZ);

	public static IReadOnlyList<(ZoneId zone, Rect rect)> Regions => _regions;

	public static IEnumerable<ZoneDefinition> All
	{
		get
		{
			EnsureDefs();
			return _defs;
		}
	}

	public static int LocalLevel
	{
		get
		{
			if (LevelOverride < 0)
			{
				return PlayerProgress.Level;
			}
			return LevelOverride;
		}
	}

	public static event Action LayoutChanged;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_defs = null;
		_blocks = null;
		_regions.Clear();
		_walkPoints.Clear();
		CityZones.LayoutChanged = null;
		LevelOverride = -1;
		OffStreetsCheck = null;
	}

	public static ZoneDefinition Get(ZoneId id)
	{
		EnsureDefs();
		return _defs[(int)id];
	}

	private static void EnsureDefs()
	{
		if (_defs != null)
		{
			return;
		}
		_defs = new ZoneDefinition[4];
		ZoneDefinition[] array = Resources.LoadAll<ZoneDefinition>("Districts");
		foreach (ZoneDefinition zoneDefinition in array)
		{
			if (zoneDefinition != null && _defs[(int)zoneDefinition.id] == null)
			{
				_defs[(int)zoneDefinition.id] = zoneDefinition;
			}
		}
		for (int j = 0; j < _defs.Length; j++)
		{
			if (_defs[j] == null)
			{
				_defs[j] = ZoneDefinition.CreateDefault((ZoneId)j);
			}
		}
	}

	public static bool IsLocked(ZoneId zone)
	{
		return LocalLevel < Get(zone).requiredLevel;
	}

	public static bool Allows(ZoneId zone, int level)
	{
		return level >= Get(zone).requiredLevel;
	}

	public static void SetLayout(float originX, float originZ, float pitch, float roadWidth, ZoneId[,] blocks)
	{
		_originX = originX;
		_originZ = originZ;
		_pitch = pitch;
		_road = roadWidth;
		_blocks = blocks;
		_nx = blocks.GetLength(0);
		_nz = blocks.GetLength(1);
		BuildRegions();
		_walkPoints.Clear();
		CityZones.LayoutChanged?.Invoke();
	}

	public static void ClearLayout()
	{
		_blocks = null;
		_regions.Clear();
		_walkPoints.Clear();
		CityZones.LayoutChanged?.Invoke();
	}

	public static Vector2Int BlockAt(Vector3 p)
	{
		if (_pitch <= 0f)
		{
			return new Vector2Int(-1, -1);
		}
		int x = Mathf.FloorToInt((p.x - _originX) / _pitch);
		int y = Mathf.FloorToInt((p.z - _originZ) / _pitch);
		return new Vector2Int(x, y);
	}

	public static bool InGrid(Vector2Int b)
	{
		if (_blocks != null && b.x >= 0 && b.y >= 0 && b.x < _nx)
		{
			return b.y < _nz;
		}
		return false;
	}

	public static ZoneId ZoneOfBlock(Vector2Int b)
	{
		if (!InGrid(b))
		{
			if (_blocks == null)
			{
				return ZoneId.Downtown;
			}
			b.x = Mathf.Clamp(b.x, 0, _nx - 1);
			b.y = Mathf.Clamp(b.y, 0, _nz - 1);
		}
		return _blocks[b.x, b.y];
	}

	public static ZoneId ZoneAt(Vector3 p)
	{
		if (_blocks == null)
		{
			return ZoneId.Downtown;
		}
		float f = (p.x - _originX) / _pitch;
		float f2 = (p.z - _originZ) / _pitch;
		int x = Mathf.FloorToInt(f);
		int y = Mathf.FloorToInt(f2);
		return ZoneOfBlock(new Vector2Int(x, y));
	}

	public static ZoneDefinition DefinitionAt(Vector3 p)
	{
		return Get(ZoneAt(p));
	}

	public static Rect BlockRect(Vector2Int b)
	{
		float num = _road * 0.5f;
		return Rect.MinMaxRect(_originX + (float)b.x * _pitch + num, _originZ + (float)b.y * _pitch + num, _originX + (float)(b.x + 1) * _pitch - num, _originZ + (float)(b.y + 1) * _pitch - num);
	}

	public static Vector3 BlockCenter(Vector2Int b)
	{
		Rect rect = BlockRect(b);
		return new Vector3(rect.center.x, 0f, rect.center.y);
	}

	public static List<Vector2Int> BlocksOf(ZoneId zone)
	{
		List<Vector2Int> list = new List<Vector2Int>();
		if (_blocks == null)
		{
			return list;
		}
		for (int i = 0; i < _nx; i++)
		{
			for (int j = 0; j < _nz; j++)
			{
				if (_blocks[i, j] == zone)
				{
					list.Add(new Vector2Int(i, j));
				}
			}
		}
		return list;
	}

	public static List<Vector3> SidewalkPoints(ZoneId zone)
	{
		if (_walkPoints.TryGetValue(zone, out var value))
		{
			return value;
		}
		value = new List<Vector3>();
		if (_blocks != null)
		{
			foreach (Vector2Int item in BlocksOf(zone))
			{
				Rect rect = BlockRect(item);
				Rect rect2 = Rect.MinMaxRect(rect.xMin + 2.3f, rect.yMin + 2.3f, rect.xMax - 2.3f, rect.yMax - 2.3f);
				value.Add(new Vector3(rect2.xMin, 0.2f, rect2.yMin));
				value.Add(new Vector3(rect2.xMax, 0.2f, rect2.yMin));
				value.Add(new Vector3(rect2.xMin, 0.2f, rect2.yMax));
				value.Add(new Vector3(rect2.xMax, 0.2f, rect2.yMax));
				value.Add(new Vector3(rect2.center.x, 0.2f, rect2.yMin));
				value.Add(new Vector3(rect2.center.x, 0.2f, rect2.yMax));
				value.Add(new Vector3(rect2.xMin, 0.2f, rect2.center.y));
				value.Add(new Vector3(rect2.xMax, 0.2f, rect2.center.y));
			}
		}
		_walkPoints[zone] = value;
		return value;
	}

	public static bool NearestOpenPoint(Vector3 from, out Vector3 point)
	{
		point = from;
		float num = float.MaxValue;
		bool result = false;
		for (int i = 0; i < 4; i++)
		{
			if (IsLocked((ZoneId)i))
			{
				continue;
			}
			foreach (Vector3 item in SidewalkPoints((ZoneId)i))
			{
				float sqrMagnitude = (item - from).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					point = item;
					result = true;
				}
			}
		}
		return result;
	}

	public static Vector3 LabelPoint(ZoneId zone)
	{
		Rect rect = default(Rect);
		float num = -1f;
		foreach (var (zoneId, rect2) in _regions)
		{
			if (zoneId == zone && rect2.width * rect2.height > num)
			{
				num = rect2.width * rect2.height;
				rect = rect2;
			}
		}
		return new Vector3(rect.center.x, 0f, rect.center.y);
	}

	private static void BuildRegions()
	{
		_regions.Clear();
		if (_blocks == null)
		{
			return;
		}
		List<(ZoneId, int, int, int)> list = new List<(ZoneId, int, int, int)>();
		for (int i = 0; i <= _nz; i++)
		{
			List<(ZoneId, int, int)> list2 = new List<(ZoneId, int, int)>();
			if (i < _nz)
			{
				int num = 0;
				for (int j = 1; j <= _nx; j++)
				{
					if (j == _nx || _blocks[j, i] != _blocks[num, i])
					{
						list2.Add((_blocks[num, i], num, j - 1));
						num = j;
					}
				}
			}
			List<(ZoneId, int, int, int)> list3 = new List<(ZoneId, int, int, int)>();
			foreach (var o in list)
			{
				int num2 = list2.FindIndex(((ZoneId zone, int i0, int i1) r) => r.zone == o.Item1 && r.i0 == o.Item2 && r.i1 == o.Item3);
				if (num2 >= 0)
				{
					list3.Add(o);
					list2.RemoveAt(num2);
				}
				else
				{
					_regions.Add((o.Item1, CellRect(o.Item2, o.Item3, o.Item4, i - 1)));
				}
			}
			foreach (var item in list2)
			{
				list3.Add((item.Item1, item.Item2, item.Item3, i));
			}
			list = list3;
		}
	}

	private static Rect CellRect(int i0, int i1, int j0, int j1)
	{
		return Rect.MinMaxRect(_originX + (float)i0 * _pitch, _originZ + (float)j0 * _pitch, _originX + (float)(i1 + 1) * _pitch, _originZ + (float)(j1 + 1) * _pitch);
	}
}
