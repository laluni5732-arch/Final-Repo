using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;

namespace Vehicles;

public static class CarCatalog
{
	private struct Physics0
	{
		public float enginePower;

		public float maxDriveForce;

		public float maxSpeed;

		public float gripFront;

		public float gripRear;

		public float brakeForce;
	}

	public static readonly CarModelInfo[] Models = new CarModelInfo[8]
	{
		new CarModelInfo
		{
			id = "ex-fleet-cab",
			kind = CityCarFactory.Kind.Taxi,
			name = "Ex-Fleet Cab",
			bodyStyle = "Sedan (ex-taxi)",
			blurb = "A retired yellow cab with a fresh tune-up. Cheap, tough, and nobody looks twice at it.",
			price = 16500L,
			power = 0.92f,
			topSpeed = 0.94f,
			grip = 0.96f,
			speedRating = 0.48f,
			accelRating = 0.42f,
			handlingRating = 0.5f
		},
		new CarModelInfo
		{
			id = "orbis-zip",
			kind = CityCarFactory.Kind.Hatchback,
			name = "Orbis Zip",
			bodyStyle = "Hatchback",
			blurb = "Tiny, nimble and easy to park. Darts through gaps in traffic that bigger cars can only dream about.",
			price = 22000L,
			power = 0.95f,
			topSpeed = 0.95f,
			grip = 1.1f,
			speedRating = 0.5f,
			accelRating = 0.5f,
			handlingRating = 0.82f
		},
		new CarModelInfo
		{
			id = "vanta-meridian",
			kind = CityCarFactory.Kind.Sedan,
			name = "Vanta Meridian",
			bodyStyle = "Sedan",
			blurb = "The sensible four-door: quiet, comfortable and forgettable on purpose. Seats your whole crew.",
			price = 38000L,
			power = 1.05f,
			topSpeed = 1.02f,
			grip = 1.02f,
			speedRating = 0.62f,
			accelRating = 0.58f,
			handlingRating = 0.64f
		},
		new CarModelInfo
		{
			id = "hexa-courier",
			kind = CityCarFactory.Kind.Van,
			name = "Hexa Courier 9",
			bodyStyle = "Van",
			blurb = "Room for the crew and everything they carry. Slow off the line, impossible to push around.",
			price = 41000L,
			power = 1f,
			topSpeed = 0.9f,
			grip = 0.92f,
			speedRating = 0.42f,
			accelRating = 0.4f,
			handlingRating = 0.38f
		},
		new CarModelInfo
		{
			id = "kessel-haulmark",
			kind = CityCarFactory.Kind.Pickup,
			name = "Kessel Haulmark",
			bodyStyle = "Pickup",
			blurb = "Body-on-frame pickup with a bed for anything and a V8 that shrugs off a rough night.",
			price = 52000L,
			power = 1.18f,
			topSpeed = 0.98f,
			grip = 0.96f,
			speedRating = 0.6f,
			accelRating = 0.66f,
			handlingRating = 0.46f
		},
		new CarModelInfo
		{
			id = "vanta-bulwark",
			kind = CityCarFactory.Kind.Suv,
			name = "Vanta Bulwark",
			bodyStyle = "SUV",
			blurb = "High, heavy and hard to stop. Built for hunters who'd rather go through traffic than around it.",
			price = 64000L,
			power = 1.22f,
			topSpeed = 1.02f,
			grip = 1f,
			speedRating = 0.66f,
			accelRating = 0.68f,
			handlingRating = 0.55f
		},
		new CarModelInfo
		{
			id = "orbis-razorline",
			kind = CityCarFactory.Kind.Coupe,
			name = "Orbis Razorline GT",
			bodyStyle = "Coupe",
			blurb = "Two doors, too much power. The fastest thing on four wheels in the city, and it knows it.",
			price = 145000L,
			power = 1.55f,
			topSpeed = 1.22f,
			grip = 1.18f,
			speedRating = 0.95f,
			accelRating = 0.92f,
			handlingRating = 0.88f
		},
		new CarModelInfo
		{
			id = "vexa-wraith",
			kind = CityCarFactory.Kind.Motorcycle,
			name = "Vexa Wraith R",
			bodyStyle = "Sport bike",
			blurb = "A blacked-out superbike with bladed wheels and a fairing like a knife. Seats you and one brave passenger.",
			price = 92000L,
			power = 1.7f,
			topSpeed = 1.3f,
			grip = 1.05f,
			speedRating = 1f,
			accelRating = 1f,
			handlingRating = 0.92f
		}
	};

	public static readonly CarPaint[] Paints = new CarPaint[12]
	{
		new CarPaint
		{
			id = "arctic-white",
			name = "Arctic White",
			color = new Color(0.84f, 0.85f, 0.86f),
			metallic = 0.05f,
			smoothness = 0.86f
		},
		new CarPaint
		{
			id = "midnight-black",
			name = "Midnight Black",
			color = new Color(0.018f, 0.019f, 0.022f),
			metallic = 0.4f,
			smoothness = 0.9f
		},
		new CarPaint
		{
			id = "chrome-silver",
			name = "Chrome Silver",
			color = new Color(0.58f, 0.59f, 0.61f),
			metallic = 0.8f,
			smoothness = 0.8f
		},
		new CarPaint
		{
			id = "gunmetal",
			name = "Gunmetal",
			color = new Color(0.2f, 0.21f, 0.23f),
			metallic = 0.7f,
			smoothness = 0.8f
		},
		new CarPaint
		{
			id = "signal-red",
			name = "Signal Red",
			color = new Color(0.55f, 0.025f, 0.03f),
			metallic = 0.3f,
			smoothness = 0.88f
		},
		new CarPaint
		{
			id = "sunset-orange",
			name = "Sunset Orange",
			color = new Color(0.8f, 0.24f, 0.02f),
			metallic = 0.35f,
			smoothness = 0.88f
		},
		new CarPaint
		{
			id = "cab-yellow",
			name = "Cab Yellow",
			color = new Color(0.85f, 0.6f, 0.04f),
			metallic = 0.1f,
			smoothness = 0.85f
		},
		new CarPaint
		{
			id = "toxic-green",
			name = "Toxic Green",
			color = new Color(0.22f, 0.58f, 0.04f),
			metallic = 0.4f,
			smoothness = 0.86f
		},
		new CarPaint
		{
			id = "neon-cyan",
			name = "Neon Cyan",
			color = new Color(0.02f, 0.52f, 0.58f),
			metallic = 0.5f,
			smoothness = 0.9f
		},
		new CarPaint
		{
			id = "electric-blue",
			name = "Electric Blue",
			color = new Color(0.04f, 0.17f, 0.62f),
			metallic = 0.55f,
			smoothness = 0.88f
		},
		new CarPaint
		{
			id = "ultraviolet",
			name = "Ultraviolet",
			color = new Color(0.26f, 0.04f, 0.55f),
			metallic = 0.55f,
			smoothness = 0.88f
		},
		new CarPaint
		{
			id = "hot-pink",
			name = "Hot Pink",
			color = new Color(0.72f, 0.03f, 0.3f),
			metallic = 0.45f,
			smoothness = 0.88f
		}
	};

	private static Dictionary<string, CarModelInfo> _models;

	private static Dictionary<string, CarPaint> _paints;

	private static Physics0? _defaults;

	private static Physics0 DefaultPhysics
	{
		get
		{
			if (_defaults.HasValue)
			{
				return _defaults.Value;
			}
			GameObject gameObject = new GameObject("Physics Defaults");
			gameObject.hideFlags = HideFlags.HideAndDontSave;
			gameObject.SetActive(value: false);
			CityCarPhysics cityCarPhysics = gameObject.AddComponent<CityCarPhysics>();
			_defaults = new Physics0
			{
				enginePower = cityCarPhysics.enginePower,
				maxDriveForce = cityCarPhysics.maxDriveForce,
				maxSpeed = cityCarPhysics.maxSpeed,
				gripFront = cityCarPhysics.gripFront,
				gripRear = cityCarPhysics.gripRear,
				brakeForce = cityCarPhysics.brakeForce
			};
			Object.DestroyImmediate(gameObject);
			return _defaults.Value;
		}
	}

	public static CarModelInfo Find(string id)
	{
		if (_models == null)
		{
			_models = new Dictionary<string, CarModelInfo>();
			CarModelInfo[] models = Models;
			foreach (CarModelInfo carModelInfo in models)
			{
				_models[carModelInfo.id] = carModelInfo;
			}
		}
		if (id == null || !_models.TryGetValue(id, out var value))
		{
			return null;
		}
		return value;
	}

	public static CarPaint Paint(string id)
	{
		if (_paints == null)
		{
			_paints = new Dictionary<string, CarPaint>();
			CarPaint[] paints = Paints;
			foreach (CarPaint carPaint in paints)
			{
				_paints[carPaint.id] = carPaint;
			}
		}
		if (id == null || !_paints.TryGetValue(id, out var value))
		{
			return Paints[0];
		}
		return value;
	}

	public static void Tune(CityVehicle v, CarModelInfo m, OwnedCarData car = null)
	{
		if (!(v == null) && m != null && !(v.Physics == null))
		{
			CityCarPhysics physics = v.Physics;
			Physics0 defaultPhysics = DefaultPhysics;
			CityCarFactory.Model model = v.Model;
			float num = model?.driveScale ?? 1f;
			float num2 = model?.speedScale ?? 1f;
			float num3 = m.power * CarMods.PowerMul(car?.engine ?? 0);
			float num4 = m.grip * CarMods.GripMul(car?.tires ?? 0);
			physics.enginePower = defaultPhysics.enginePower * num3 * num;
			physics.maxDriveForce = defaultPhysics.maxDriveForce * Mathf.Lerp(1f, num3, 0.6f) * num;
			physics.maxSpeed = defaultPhysics.maxSpeed * m.topSpeed * num2 * CarMods.TopSpeedMul(car?.turbo ?? 0);
			physics.gripFront = defaultPhysics.gripFront * num4;
			physics.gripRear = defaultPhysics.gripRear * num4;
			physics.brakeForce = defaultPhysics.brakeForce * num * CarMods.BrakeMul(car?.brakes ?? 0);
		}
	}
}
