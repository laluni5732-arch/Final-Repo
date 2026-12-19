using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameHUD;

public sealed class HumanArm
{
	public readonly bool Left;

	public readonly Transform Upper;

	public readonly Transform Lower;

	public readonly Transform Hand;

	private readonly Transform _root;

	private readonly Transform[][] _fingers = new Transform[5][];

	private readonly Quaternion[][] _fingerRest = new Quaternion[5][];

	private readonly Vector3[][] _fingerAxis = new Vector3[5][];

	private Quaternion _upperFrame0;

	private Quaternion _upper0;

	private Quaternion _lowerLocal0;

	private Quaternion _handLocal0;

	private Quaternion _handToBone;

	private Vector3 _gripLocal;

	private Vector3 _palmLocal;

	private float _scale0 = 1f;

	private float _palm0 = 0.08f;

	private static readonly float[] CurlMax = new float[3] { 78f, 98f, 62f };

	private static readonly float[] ThumbMax = new float[3] { 42f, 30f, 48f };

	private static Mesh _palmMesh;

	public bool HasFingers
	{
		get
		{
			if (_fingers[1] == null)
			{
				return _fingers[2] != null;
			}
			return true;
		}
	}

	public float PalmLength => _palm0 * ((_root != null) ? (_root.lossyScale.x / _scale0) : 1f);

	public float GripReach => Reach + PalmLength * 0.8f;

	public float LastError { get; private set; }

	public Quaternion HandFrame
	{
		get
		{
			if (!(Hand != null))
			{
				return Quaternion.identity;
			}
			return Hand.rotation * Quaternion.Inverse(_handToBone);
		}
	}

	public float Reach
	{
		get
		{
			if (!(Upper != null) || !(Lower != null) || !(Hand != null))
			{
				return 0f;
			}
			return Vector3.Distance(Upper.position, Lower.position) + Vector3.Distance(Lower.position, Hand.position);
		}
	}

	private static Mesh PalmMesh
	{
		get
		{
			if (_palmMesh != null)
			{
				return _palmMesh;
			}
			ItemMeshBuilder itemMeshBuilder = new ItemMeshBuilder();
			itemMeshBuilder.Box(0, Vector3.zero, Vector3.one, 0.32f);
			_palmMesh = itemMeshBuilder.ToMesh("Palm", out var _);
			return _palmMesh;
		}
	}

	public static HumanArm Create(Transform modelRoot, bool left)
	{
		Animator componentInChildren = modelRoot.GetComponentInChildren<Animator>();
		string text = (left ? "Left" : "Right");
		Transform transform = Bone(componentInChildren, modelRoot, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, text + "Arm", text + "UpperArm", left ? "upperarm_l" : "upperarm_r");
		Transform transform2 = Bone(componentInChildren, modelRoot, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, text + "ForeArm", text + "LowerArm", left ? "lowerarm_l" : "lowerarm_r");
		Transform transform3 = Bone(componentInChildren, modelRoot, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, text + "Hand", left ? "hand_l" : "hand_r");
		if (transform == null || transform2 == null || transform3 == null)
		{
			return null;
		}
		Transform[][] array = new Transform[5][];
		string[] array2 = new string[5] { "Thumb", "Index", "Middle", "Ring", "Pinky" };
		int[] array3 = ((!left) ? new int[5] { 39, 42, 45, 48, 51 } : new int[5] { 24, 27, 30, 33, 36 });
		for (int i = 0; i < 5; i++)
		{
			Transform[] array4 = new Transform[3];
			for (int j = 0; j < 3; j++)
			{
				array4[j] = Bone(componentInChildren, transform3, (HumanBodyBones)(array3[i] + j), text + "Hand" + array2[i] + (j + 1), ((i == 4) ? (text + "HandLittle") : (text + array2[i])) + (j + 1));
			}
			array[i] = ((array4[0] != null) ? array4 : null);
		}
		return new HumanArm(modelRoot, left, transform, transform2, transform3, array);
	}

	public HumanArm(Transform root, bool left, Transform upper, Transform lower, Transform hand, Transform[][] fingers)
	{
		_root = root;
		Left = left;
		Upper = upper;
		Lower = lower;
		Hand = hand;
		for (int i = 0; i < 5; i++)
		{
			_fingers[i] = ((fingers != null && i < fingers.Length) ? fingers[i] : null);
		}
		Calibrate();
	}

	private static Transform Bone(Animator anim, Transform root, HumanBodyBones hb, params string[] names)
	{
		Transform transform = FindByName(root, names);
		if (transform != null)
		{
			return transform;
		}
		if (anim != null && anim.avatar != null && anim.avatar.isHuman)
		{
			try
			{
				transform = anim.GetBoneTransform(hb);
			}
			catch
			{
				transform = null;
			}
		}
		return transform;
	}

	private static Transform FindByName(Transform root, string[] names)
	{
		Stack<Transform> stack = new Stack<Transform>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			string text = transform.name;
			int num = text.LastIndexOf(':');
			if (num >= 0)
			{
				text = text.Substring(num + 1);
			}
			foreach (string b in names)
			{
				if (string.Equals(text, b, StringComparison.OrdinalIgnoreCase))
				{
					return transform;
				}
			}
			for (int j = 0; j < transform.childCount; j++)
			{
				stack.Push(transform.GetChild(j));
			}
		}
		return null;
	}

	private void Calibrate()
	{
		Quaternion rotation = _root.rotation;
		Quaternion quaternion = Quaternion.Inverse(rotation);
		_scale0 = Mathf.Max(1E-05f, _root.lossyScale.x);
		_upper0 = quaternion * Upper.rotation;
		_lowerLocal0 = Lower.localRotation;
		_handLocal0 = Hand.localRotation;
		Vector3 vector = quaternion * (Lower.position - Upper.position).normalized;
		Vector3 vector2 = Vector3.ProjectOnPlane(Vector3.back, vector);
		if (vector2.sqrMagnitude < 1E-06f)
		{
			vector2 = Vector3.ProjectOnPlane(Vector3.down, vector);
		}
		_upperFrame0 = Quaternion.LookRotation(vector, vector2.normalized);
		Vector3 position = Hand.position;
		Vector3 vector3 = Vector3.zero;
		int num = 0;
		for (int i = 1; i < 5; i++)
		{
			if (_fingers[i] != null)
			{
				vector3 += _fingers[i][0].position;
				num++;
			}
		}
		float num2 = Vector3.Distance(Lower.position, position);
		if (num == 0)
		{
			vector3 = position + (position - Lower.position).normalized * num2 * 0.33f;
		}
		else
		{
			vector3 /= (float)num;
		}
		Vector3 normalized = (vector3 - position).normalized;
		Transform transform = ((_fingers[4] != null) ? _fingers[4][0] : ((_fingers[3] != null) ? _fingers[3][0] : null));
		Vector3 rhs = ((_fingers[1] != null && transform != null) ? (_fingers[1][0].position - transform.position) : (rotation * Vector3.forward));
		Vector3 vector4 = Vector3.Cross(normalized, rhs).normalized;
		if (vector4.sqrMagnitude < 1E-06f)
		{
			vector4 = rotation * Vector3.up;
		}
		if (Vector3.Dot(vector4, rotation * Vector3.up) < 0f)
		{
			vector4 = -vector4;
		}
		vector4 = Vector3.ProjectOnPlane(vector4, normalized).normalized;
		Quaternion quaternion2 = Quaternion.LookRotation(normalized, vector4);
		_handToBone = Quaternion.Inverse(quaternion2) * Hand.rotation;
		float num3 = (_palm0 = Mathf.Max(0.01f, Vector3.Distance(position, vector3)));
		Vector3 vector5 = Quaternion.Inverse(quaternion2) * (vector3 - position);
		_gripLocal = new Vector3(vector5.x, -0.36f * num3, 0.82f * num3);
		_palmLocal = new Vector3(vector5.x, -0.2f * num3, 0.5f * num3);
		Vector3 vector6 = quaternion2 * Vector3.right;
		for (int j = 1; j < 5; j++)
		{
			Transform[] array = _fingers[j];
			if (array == null)
			{
				continue;
			}
			_fingerRest[j] = new Quaternion[3];
			_fingerAxis[j] = new Vector3[3];
			for (int k = 0; k < 3; k++)
			{
				if (!(array[k] == null))
				{
					_fingerRest[j][k] = array[k].localRotation;
					_fingerAxis[j][k] = Quaternion.Inverse(array[k].rotation) * vector6;
				}
			}
		}
		Transform[] array2 = _fingers[0];
		if (array2 == null)
		{
			return;
		}
		_fingerRest[0] = new Quaternion[3];
		_fingerAxis[0] = new Vector3[3];
		Vector3 vector7 = quaternion2 * (Left ? Vector3.back : Vector3.forward);
		Vector3 vector8 = Vector3.Cross((array2[1] != null) ? (array2[1].position - array2[0].position).normalized : normalized, -vector4);
		if (vector8.sqrMagnitude < 1E-06f)
		{
			vector8 = vector6;
		}
		vector8.Normalize();
		for (int l = 0; l < 3; l++)
		{
			if (!(array2[l] == null))
			{
				_fingerRest[0][l] = array2[l].localRotation;
				_fingerAxis[0][l] = Quaternion.Inverse(array2[l].rotation) * ((l == 0) ? vector7 : vector8);
			}
		}
	}

	public void Hold(in HandGrip g, Vector3 pole, float weight = 1f)
	{
		if (!g.valid || weight <= 0.001f)
		{
			return;
		}
		float num = _root.lossyScale.x / _scale0;
		Quaternion quaternion;
		Vector3 wrist;
		if (g.kind == GripKind.Rod)
		{
			Vector3 vector = (Left ? g.axis : (-g.axis));
			Vector3 vector2 = Vector3.ProjectOnPlane(g.back, vector);
			if (vector2.sqrMagnitude < 1E-06f)
			{
				vector2 = Vector3.ProjectOnPlane(Vector3.up, vector);
			}
			vector2.Normalize();
			quaternion = Quaternion.LookRotation(Vector3.Cross(vector, vector2), vector2);
			wrist = g.point - quaternion * (_gripLocal * num);
		}
		else
		{
			Vector3 axis = g.axis;
			Vector3 vector3 = Vector3.ProjectOnPlane(g.back, axis);
			if (vector3.sqrMagnitude < 1E-06f)
			{
				vector3 = Vector3.ProjectOnPlane(Vector3.up, axis);
			}
			quaternion = Quaternion.LookRotation(axis, vector3.normalized);
			wrist = g.point - quaternion * (_palmLocal * num);
		}
		Reach2(wrist, quaternion, pole, weight);
		Curl(g.fingers, g.index, g.thumb, weight);
	}

	public void Reach2(Vector3 wrist, Quaternion handFrame, Vector3 pole, float weight = 1f)
	{
		Quaternion rotation = Upper.rotation;
		Quaternion rotation2 = Lower.rotation;
		Quaternion rotation3 = Hand.rotation;
		Quaternion rotation4 = _root.rotation;
		Vector3 position = Upper.position;
		float num = Vector3.Distance(position, Lower.position);
		float num2 = Vector3.Distance(Lower.position, Hand.position);
		Vector3 vector = wrist - position;
		float magnitude = vector.magnitude;
		Vector3 vector2 = ((magnitude > 1E-05f) ? (vector / magnitude) : (rotation4 * Vector3.forward));
		float num3 = Mathf.Clamp(magnitude, Mathf.Abs(num - num2) + 0.0001f, (num + num2) * 0.9995f);
		Vector3 vector3 = Vector3.ProjectOnPlane(pole, vector2);
		if (vector3.sqrMagnitude < 1E-06f)
		{
			vector3 = Vector3.ProjectOnPlane(Vector3.down, vector2);
		}
		vector3.Normalize();
		float num4 = Mathf.Clamp((num * num + num3 * num3 - num2 * num2) / (2f * num * num3), -1f, 1f);
		float num5 = Mathf.Sqrt(1f - num4 * num4);
		Vector3 normalized = (position + vector2 * (num4 * num) + vector3 * (num5 * num) - position).normalized;
		Vector3 vector4 = Vector3.ProjectOnPlane(vector3, normalized);
		if (vector4.sqrMagnitude < 1E-06f)
		{
			vector4 = Vector3.ProjectOnPlane(Vector3.down, normalized);
		}
		Upper.rotation = Quaternion.LookRotation(normalized, vector4.normalized) * Quaternion.Inverse(rotation4 * _upperFrame0) * (rotation4 * _upper0);
		Lower.localRotation = _lowerLocal0;
		Hand.localRotation = _handLocal0;
		Vector3 vector5 = position + vector2 * num3;
		Vector3 fromDirection = Hand.position - Lower.position;
		Vector3 toDirection = vector5 - Lower.position;
		if (fromDirection.sqrMagnitude > 1E-10f && toDirection.sqrMagnitude > 1E-10f)
		{
			Lower.rotation = Quaternion.FromToRotation(fromDirection, toDirection) * Lower.rotation;
		}
		Quaternion rotation5 = handFrame * _handToBone;
		Vector3 normalized2 = toDirection.normalized;
		Vector3 vector6 = Hand.rotation * Quaternion.Inverse(_handToBone) * Vector3.up;
		Vector3 vector7 = handFrame * Vector3.up;
		Vector3 vector8 = Vector3.ProjectOnPlane(vector6, normalized2);
		Vector3 to = Vector3.ProjectOnPlane(vector7, normalized2);
		if (vector8.sqrMagnitude > 1E-06f && to.sqrMagnitude > 1E-06f)
		{
			Lower.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(vector8, to, normalized2) * 0.5f, normalized2) * Lower.rotation;
		}
		Hand.rotation = rotation5;
		LastError = Vector3.Distance(Hand.position, wrist);
		if (weight < 0.999f)
		{
			Upper.rotation = Quaternion.Slerp(rotation, Upper.rotation, weight);
			Lower.rotation = Quaternion.Slerp(rotation2, Lower.rotation, weight);
			Hand.rotation = Quaternion.Slerp(rotation3, Hand.rotation, weight);
		}
	}

	public void Curl(float fingers, float index, float thumb, float weight = 1f)
	{
		for (int i = 0; i < 5; i++)
		{
			Transform[] array = _fingers[i];
			if (array == null || _fingerRest[i] == null)
			{
				continue;
			}
			float num = i switch
			{
				1 => index, 
				0 => thumb, 
				_ => fingers, 
			};
			for (int j = 0; j < 3; j++)
			{
				if (!(array[j] == null))
				{
					float angle = num * ((i == 0) ? ThumbMax[j] : CurlMax[j]) * weight;
					array[j].localRotation = _fingerRest[i][j] * Quaternion.AngleAxis(angle, _fingerAxis[i][j]);
				}
			}
		}
	}

	public void ResetFingers()
	{
		Curl(0f, 0f, 0f, 0f);
	}

	public static Mesh ArmsOnly(SkinnedMeshRenderer smr, HashSet<Transform> armBones, Func<int, bool> dropVertex = null)
	{
		Mesh sharedMesh = smr.sharedMesh;
		if (sharedMesh == null || !sharedMesh.isReadable)
		{
			return null;
		}
		Transform[] bones = smr.bones;
		bool[] array = new bool[bones.Length];
		for (int i = 0; i < bones.Length; i++)
		{
			array[i] = bones[i] != null && armBones.Contains(bones[i]);
		}
		int vertexCount = sharedMesh.vertexCount;
		float[] array2 = new float[vertexCount];
		NativeArray<byte> bonesPerVertex = sharedMesh.GetBonesPerVertex();
		NativeArray<BoneWeight1> allBoneWeights = sharedMesh.GetAllBoneWeights();
		if (bonesPerVertex.Length != vertexCount)
		{
			return null;
		}
		int num = 0;
		for (int j = 0; j < vertexCount; j++)
		{
			int num2 = bonesPerVertex[j];
			float num3 = 0f;
			int num4 = 0;
			while (num4 < num2)
			{
				BoneWeight1 boneWeight = allBoneWeights[num];
				if (boneWeight.boneIndex >= 0 && boneWeight.boneIndex < array.Length && array[boneWeight.boneIndex])
				{
					num3 += boneWeight.weight;
				}
				num4++;
				num++;
			}
			array2[j] = num3;
		}
		Mesh mesh = UnityEngine.Object.Instantiate(sharedMesh);
		mesh.name = sharedMesh.name + " (arms)";
		mesh.hideFlags = HideFlags.DontSave;
		int num5 = 0;
		for (int k = 0; k < sharedMesh.subMeshCount; k++)
		{
			int[] triangles = sharedMesh.GetTriangles(k);
			List<int> list = new List<int>(triangles.Length / 4);
			for (int l = 0; l + 2 < triangles.Length; l += 3)
			{
				if (!(array2[triangles[l]] < 0.5f) && !(array2[triangles[l + 1]] < 0.5f) && !(array2[triangles[l + 2]] < 0.5f) && (dropVertex == null || (!dropVertex(triangles[l]) && !dropVertex(triangles[l + 1]) && !dropVertex(triangles[l + 2]))))
				{
					list.Add(triangles[l]);
					list.Add(triangles[l + 1]);
					list.Add(triangles[l + 2]);
				}
			}
			num5 += list.Count;
			mesh.SetTriangles(list, k, calculateBounds: false);
		}
		if (num5 == 0)
		{
			UnityEngine.Object.Destroy(mesh);
			return null;
		}
		return mesh;
	}

	public static void Collect(Transform t, HashSet<Transform> into)
	{
		if (!(t == null))
		{
			into.Add(t);
			for (int i = 0; i < t.childCount; i++)
			{
				Collect(t.GetChild(i), into);
			}
		}
	}

	public void AddJointedHand(Material skin, int layer, float thickness, List<Renderer> into, float bareForearm = 0f)
	{
		if (Hand == null)
		{
			return;
		}
		Mesh capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
		Mesh builtinResource = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
		Quaternion handFrame = HandFrame;
		Vector3 vector = handFrame * Vector3.right;
		Vector3 vector2 = handFrame * Vector3.up;
		Vector3 vector3 = handFrame * Vector3.forward;
		float palmLength = PalmLength;
		Vector3 position = Hand.position;
		Vector3 zero = Vector3.zero;
		int num = 0;
		float num2 = float.MaxValue;
		float num3 = float.MinValue;
		for (int i = 1; i < 5; i++)
		{
			if (_fingers[i] != null && !(_fingers[i][0] == null))
			{
				Vector3 position2 = _fingers[i][0].position;
				zero += position2;
				num++;
				float b = Vector3.Dot(position2 - position, vector);
				num2 = Mathf.Min(num2, b);
				num3 = Mathf.Max(num3, b);
			}
		}
		if (num != 0)
		{
			zero /= (float)num;
			Vector3 normalized = (zero - position).normalized;
			float num4 = ((num >= 2) ? Mathf.Clamp((num3 - num2) / 0.6f, palmLength * 0.55f, palmLength) : palmLength);
			Vector3 vector4 = zero - normalized * num4;
			float num5 = num4 * 0.1f * thickness;
			float num6 = Mathf.Max(num4 * 0.8f, num3 - num2 + 2.2f * num5);
			Vector3 vector5 = vector * ((num2 + num3) * 0.5f - Vector3.Dot(zero - position, vector));
			Vector3 centre = (vector4 + zero) * 0.5f + vector5 - vector2 * num4 * 0.04f;
			Shape(Hand, PalmMesh, centre, handFrame, new Vector3(num6, num4 * 0.32f * thickness, num4 * 1.02f));
			Shape(Hand, capsule, zero + vector5 - normalized * num4 * 0.06f - vector2 * num4 * 0.04f, handFrame * Quaternion.Euler(0f, 0f, 90f), new Vector3(num4 * 0.25f * thickness, num6 * 0.5f, num4 * 0.25f * thickness));
			float num7 = num4 * 0.25f * thickness;
			Segment(Hand, (palmLength - num4 > num4 * 0.4f) ? position : (vector4 - normalized * num4 * 0.06f), vector4 + normalized * num4 * 0.3f, num7);
			if (bareForearm > 0.4f && Lower != null)
			{
				Vector3 normalized2 = (position - Lower.position).normalized;
				Segment(Lower, position - normalized2 * palmLength * (bareForearm + 1.6f), position - normalized2 * num7 * 0.5f, num7 * 1.06f);
			}
			if (_fingers[1] != null)
			{
				Chain(_fingers[1], num5, Vector3.zero);
			}
			if (_fingers[2] != null)
			{
				Chain(_fingers[2], num5 * 1.04f, Vector3.zero);
			}
			if (_fingers[3] != null)
			{
				Chain(_fingers[3], num5 * 0.97f, Vector3.zero);
			}
			else if (_fingers[2] != null && _fingers[4] != null)
			{
				Chain(_fingers[2], num5 * 0.96f, (_fingers[4][0].position - _fingers[2][0].position) * 0.5f - vector3 * num4 * 0.03f);
			}
			if (_fingers[4] != null)
			{
				Chain(_fingers[4], num5 * 0.85f, Vector3.zero);
			}
			Transform[] array = _fingers[0];
			if (array != null && array[0] != null)
			{
				Chain(array, num5 * 1.12f, Vector3.zero);
				Vector3 position3 = array[0].position;
				Shape(Hand, builtinResource, Vector3.Lerp(vector4, position3, 0.6f) - vector2 * num4 * 0.08f, handFrame, new Vector3(num4 * 0.28f * thickness, num4 * 0.22f * thickness, num4 * 0.46f));
			}
		}
		void Chain(Transform[] j, float r, Vector3 offset)
		{
			Vector3 vector6 = Tip(j);
			for (int k = 0; k < 3; k++)
			{
				if (!(j[k] == null))
				{
					Vector3 a = j[k].position + offset;
					Vector3 b2 = ((k < 2 && j[k + 1] != null) ? j[k + 1].position : vector6) + offset;
					Segment(j[k], a, b2, r * (1f - 0.08f * (float)k));
				}
			}
		}
		void Segment(Transform parent, Vector3 a, Vector3 vector7, float r)
		{
			Vector3 vector6 = vector7 - a;
			float magnitude = vector6.magnitude;
			if (!(magnitude < 1E-05f))
			{
				float num8 = magnitude + 2f * r * 0.8f;
				Shape(parent, capsule, (a + vector7) * 0.5f, Quaternion.FromToRotation(Vector3.up, vector6 / magnitude), new Vector3(2f * r, num8 * 0.5f, 2f * r));
			}
		}
		Renderer Shape(Transform parent, Mesh mesh, Vector3 position4, Quaternion rot, Vector3 size)
		{
			GameObject gameObject = new GameObject("Hand Shape");
			gameObject.layer = layer;
			gameObject.transform.SetParent(parent, worldPositionStays: true);
			gameObject.transform.SetPositionAndRotation(position4, rot);
			Vector3 lossyScale = parent.lossyScale;
			gameObject.transform.localScale = new Vector3(size.x / Mathf.Max(1E-05f, lossyScale.x), size.y / Mathf.Max(1E-05f, lossyScale.y), size.z / Mathf.Max(1E-05f, lossyScale.z));
			gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = skin;
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = false;
			into?.Add(meshRenderer);
			return meshRenderer;
		}
		Vector3 Tip(Transform[] j)
		{
			Transform transform = ((j[2] != null) ? j[2] : ((j[1] != null) ? j[1] : j[0]));
			if (transform.childCount > 0)
			{
				return transform.GetChild(0).position;
			}
			Transform transform2 = ((transform == j[0]) ? Hand : ((transform == j[1]) ? j[0] : j[1]));
			return transform.position + (transform.position - transform2.position) * 0.85f;
		}
	}

	public static Transform BuildStandIn(Transform parent, int layer, Color sleeve, Color glove, out HumanArm left, out HumanArm right)
	{
		Transform root = new GameObject("Stand-in Arms")
		{
			layer = layer
		}.transform;
		root.SetParent(parent, worldPositionStays: false);
		Mesh capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
		Material sleeveMat = ItemPickup.MakeMat(sleeve, Color.black, 0.35f, 0f);
		Material gloveMat = ItemPickup.MakeMat(glove, Color.black, 0.3f, 0f);
		left = Arm(isLeft: true);
		right = Arm(isLeft: false);
		return root;
		HumanArm Arm(bool isLeft)
		{
			float num = (isLeft ? (-1f) : 1f);
			Quaternion rot = Quaternion.Euler(0f, 0f, 90f);
			Transform transform = Joint(root, isLeft ? "LeftArm" : "RightArm", new Vector3(num * 0.18f, 1.45f, 0f));
			Shape(transform, new Vector3(num * 0.15f, 0f, 0f), new Vector3(0.1f, 0.17f, 0.1f), sleeveMat, rot);
			Transform transform2 = Joint(transform, isLeft ? "LeftForeArm" : "RightForeArm", new Vector3(num * 0.3f, 0f, 0f));
			Shape(transform2, new Vector3(num * 0.13f, 0f, 0f), new Vector3(0.085f, 0.15f, 0.085f), sleeveMat, rot);
			Transform transform3 = Joint(transform2, isLeft ? "LeftHand" : "RightHand", new Vector3(num * 0.27f, 0f, 0f));
			Shape(transform3, new Vector3(num * 0.045f, 0f, 0f), new Vector3(0.075f, 0.05f, 0.085f), gloveMat, rot);
			Transform[][] array = new Transform[5][];
			for (int i = 0; i < 5; i++)
			{
				float z = ((i == 0) ? 0.035f : (0.03f - (float)(i - 1) * 0.019f));
				Vector3 obj = ((i == 0) ? new Vector3(num * 0.025f, -0.01f, 0.04f) : new Vector3(num * 0.09f, 0f, z));
				Transform[] array2 = new Transform[3];
				Transform p = transform3;
				Vector3 local = obj;
				for (int j = 0; j < 3; j++)
				{
					array2[j] = Joint(p, "F" + i + j, local);
					float num2 = ((i == 0) ? 0.03f : (0.026f - (float)j * 0.004f));
					Vector3 vector = ((i == 0) ? new Vector3(num * 0.7f, 0f, 0.7f).normalized : new Vector3(num, 0f, 0f));
					Shape(array2[j], vector * num2 * 0.5f, new Vector3(0.019f, num2 * 0.5f, 0.019f), gloveMat, Quaternion.FromToRotation(Vector3.up, vector));
					p = array2[j];
					local = vector * num2;
				}
				array[i] = array2;
			}
			return new HumanArm(root, isLeft, transform, transform2, transform3, array);
		}
		Transform Joint(Transform p, string n, Vector3 local)
		{
			Transform transform = new GameObject(n)
			{
				layer = layer
			}.transform;
			transform.SetParent(p, worldPositionStays: false);
			transform.localPosition = local;
			return transform;
		}
		void Shape(Transform p, Vector3 centre, Vector3 size, Material m, Quaternion rot)
		{
			GameObject gameObject = new GameObject("Shape");
			gameObject.layer = layer;
			gameObject.transform.SetParent(p, worldPositionStays: false);
			gameObject.transform.localPosition = centre;
			gameObject.transform.localRotation = rot;
			gameObject.transform.localScale = size;
			gameObject.AddComponent<MeshFilter>().sharedMesh = capsule;
			MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = m;
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
		}
	}
}
