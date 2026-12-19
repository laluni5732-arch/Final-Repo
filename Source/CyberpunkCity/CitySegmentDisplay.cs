using UnityEngine;

namespace CyberpunkCity;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CitySegmentDisplay : MonoBehaviour
{
	public Material litMaterial;

	public float height = 0.12f;

	private string _text;

	private Mesh _mesh;

	public void SetText(string text)
	{
		if (text == _text)
		{
			return;
		}
		_text = text;
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		float num = CitySegmentText.Width(text, height);
		CitySegmentText.Build(cityMeshBuilder, litMaterial, new Vector3((0f - num) * 0.5f, (0f - height) * 0.5f, 0f), Vector3.right, Vector3.up, height, text);
		if (_mesh != null)
		{
			if (Application.isPlaying)
			{
				Object.Destroy(_mesh);
			}
			else
			{
				Object.DestroyImmediate(_mesh);
			}
		}
		if (cityMeshBuilder.IsEmpty)
		{
			GetComponent<MeshFilter>().sharedMesh = null;
			return;
		}
		_mesh = cityMeshBuilder.ToMesh("Display", out var materials);
		_mesh.hideFlags = HideFlags.DontSave;
		GetComponent<MeshFilter>().sharedMesh = _mesh;
		GetComponent<MeshRenderer>().sharedMaterials = materials;
	}

	private void OnDestroy()
	{
		if (_mesh != null)
		{
			if (Application.isPlaying)
			{
				Object.Destroy(_mesh);
			}
			else
			{
				Object.DestroyImmediate(_mesh);
			}
		}
	}
}
