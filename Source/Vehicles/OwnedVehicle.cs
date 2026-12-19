using CyberpunkCity;
using UnityEngine;

namespace Vehicles;

[DisallowMultipleComponent]
public class OwnedVehicle : MonoBehaviour
{
	public int carId;

	public byte owner = byte.MaxValue;

	public string ownerName = "";

	public string plate = "";

	public string modelId = "";

	public string paintId = "";

	public string style = "";

	public bool mirror;

	public CityVehicle Vehicle { get; internal set; }
}
