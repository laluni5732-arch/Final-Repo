using UnityEngine;

namespace CyberpunkCity;

public class CitySpawnPoint : MonoBehaviour
{
	public string label = "Player Spawn";

	private void OnDrawGizmos()
	{
		Vector3 position = base.transform.position;
		Gizmos.color = new Color(0.2f, 1f, 0.6f, 0.9f);
		Gizmos.DrawWireCube(position + Vector3.up * 0.9f, new Vector3(0.7f, 1.8f, 0.7f));
		Gizmos.DrawLine(position + Vector3.up * 1.6f, position + Vector3.up * 1.6f + base.transform.forward * 1.2f);
		Gizmos.DrawWireSphere(position + Vector3.up * 1.6f + base.transform.forward * 1.2f, 0.1f);
	}
}
