using System;
using UnityEngine;

namespace Vehicles;

[Serializable]
public class OwnedCarData
{
	public int id;

	public string model;

	public string paint;

	public string plate;

	public bool stored = true;

	public string garage;

	public Vector3 position;

	public float yaw;

	public long bought;

	public string rims = "";

	public int tint;

	public string underglow = "";

	public int engine;

	public int turbo;

	public int tires;

	public int brakes;

	public float damage;

	public CarModelInfo Info => CarCatalog.Find(model);

	public CarPaint Paint => CarCatalog.Paint(paint);

	public string DisplayName
	{
		get
		{
			if (Info == null)
			{
				return "Car";
			}
			return Info.name;
		}
	}
}
