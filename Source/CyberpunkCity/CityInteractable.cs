using UnityEngine;

namespace CyberpunkCity;

public abstract class CityInteractable : MonoBehaviour
{
	public abstract string Prompt { get; }

	public abstract void Interact();
}
