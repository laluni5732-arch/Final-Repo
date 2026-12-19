using CyberpunkCity;

namespace Vehicles;

public sealed class CarModelInfo
{
	public string id;

	public CityCarFactory.Kind kind;

	public string name;

	public string bodyStyle;

	public string blurb;

	public long price;

	public float power = 1f;

	public float topSpeed = 1f;

	public float grip = 1f;

	public float speedRating;

	public float accelRating;

	public float handlingRating;

	public CityCarFactory.Model Model => CityCarFactory.Get(kind);

	public int Seats
	{
		get
		{
			if (Model == null)
			{
				return 4;
			}
			return Model.SeatCount;
		}
	}
}
