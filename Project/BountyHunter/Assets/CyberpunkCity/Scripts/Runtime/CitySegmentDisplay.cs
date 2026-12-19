using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>A live LED display (e.g. elevator floor indicator). Faces its local -Z; text is centred.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class CitySegmentDisplay : MonoBehaviour
    {
        public Material litMaterial;
        public float height = 0.12f;
        string _text;
        Mesh _mesh;

        public void SetText(string text)
        {
            if (text == _text) return;
            _text = text;
            var b = new CityMeshBuilder();
            float w = CitySegmentText.Width(text, height);
            CitySegmentText.Build(b, litMaterial, new Vector3(-w * 0.5f, -height * 0.5f, 0f), Vector3.right, Vector3.up, height, text);
            if (_mesh != null) { if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh); }
            if (b.IsEmpty) { GetComponent<MeshFilter>().sharedMesh = null; return; }
            _mesh = b.ToMesh("Display", out var mats);
            _mesh.hideFlags = HideFlags.DontSave;
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            GetComponent<MeshRenderer>().sharedMaterials = mats;
        }

        void OnDestroy() { if (_mesh != null) { if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh); } }
    }
}
