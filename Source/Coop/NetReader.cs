using System;
using System.Text;
using UnityEngine;

namespace Coop;

public sealed class NetReader
{
	private readonly byte[] _buf;

	private int _pos;

	private readonly int _end;

	public bool AtEnd => _pos >= _end;

	public NetReader(byte[] data)
		: this(data, 0, data.Length)
	{
	}

	public NetReader(byte[] data, int offset, int count)
	{
		_buf = data;
		_pos = offset;
		_end = offset + count;
	}

	private void Need(int n)
	{
		if (_pos + n > _end)
		{
			throw new IndexOutOfRangeException("Message too short");
		}
	}

	public byte Byte()
	{
		Need(1);
		return _buf[_pos++];
	}

	public bool Bool()
	{
		return Byte() != 0;
	}

	public int Int()
	{
		Need(4);
		int result = _buf[_pos] | (_buf[_pos + 1] << 8) | (_buf[_pos + 2] << 16) | (_buf[_pos + 3] << 24);
		_pos += 4;
		return result;
	}

	public ulong ULong()
	{
		int num = Int();
		uint num2 = (uint)Int();
		return (uint)num | ((ulong)num2 << 32);
	}

	public float Float()
	{
		FloatBits floatBits = new FloatBits
		{
			i = Int()
		};
		float f = floatBits.f;
		if (!float.IsNaN(f) && !float.IsInfinity(f))
		{
			return f;
		}
		return 0f;
	}

	public ushort UShort()
	{
		Need(2);
		ushort result = (ushort)(_buf[_pos] | (_buf[_pos + 1] << 8));
		_pos += 2;
		return result;
	}

	public double Double()
	{
		return BitConverter.Int64BitsToDouble((long)ULong());
	}

	public Quaternion Quat()
	{
		Quaternion quaternion = new Quaternion(Float(), Float(), Float(), Float());
		float num = Mathf.Sqrt(quaternion.x * quaternion.x + quaternion.y * quaternion.y + quaternion.z * quaternion.z + quaternion.w * quaternion.w);
		if (!(num > 0.0001f))
		{
			return Quaternion.identity;
		}
		return new Quaternion(quaternion.x / num, quaternion.y / num, quaternion.z / num, quaternion.w / num);
	}

	public Vector3 Vec3()
	{
		return new Vector3(Float(), Float(), Float());
	}

	public Color Color()
	{
		return new Color((float)(int)Byte() / 255f, (float)(int)Byte() / 255f, (float)(int)Byte() / 255f, 1f);
	}

	public Color ColorHdr()
	{
		return new Color(Float(), Float(), Float(), Float());
	}

	public string String()
	{
		int num = Int();
		if (num < 0 || num > 8000)
		{
			throw new IndexOutOfRangeException("Bad string length");
		}
		Need(num);
		string result = Encoding.UTF8.GetString(_buf, _pos, num);
		_pos += num;
		return result;
	}
}
