using System;
using System.Text;
using UnityEngine;

namespace Coop;

public sealed class NetWriter
{
	private byte[] _buf = new byte[256];

	public int Length { get; private set; }

	public byte[] Buffer => _buf;

	public NetWriter Reset(Msg type)
	{
		Length = 0;
		Byte((byte)type);
		return this;
	}

	private void Ensure(int extra)
	{
		if (Length + extra > _buf.Length)
		{
			Array.Resize(ref _buf, Math.Max(_buf.Length * 2, Length + extra));
		}
	}

	public NetWriter Byte(byte v)
	{
		Ensure(1);
		_buf[Length++] = v;
		return this;
	}

	public NetWriter Bool(bool v)
	{
		return Byte(v ? ((byte)1) : ((byte)0));
	}

	public NetWriter Int(int v)
	{
		Ensure(4);
		_buf[Length++] = (byte)v;
		_buf[Length++] = (byte)(v >> 8);
		_buf[Length++] = (byte)(v >> 16);
		_buf[Length++] = (byte)(v >> 24);
		return this;
	}

	public NetWriter ULong(ulong v)
	{
		Int((int)(v & 0xFFFFFFFFu));
		return Int((int)(v >> 32));
	}

	public NetWriter Float(float v)
	{
		FloatBits floatBits = new FloatBits
		{
			f = v
		};
		return Int(floatBits.i);
	}

	public NetWriter UShort(ushort v)
	{
		Ensure(2);
		_buf[Length++] = (byte)v;
		_buf[Length++] = (byte)(v >> 8);
		return this;
	}

	public NetWriter Double(double v)
	{
		return ULong((ulong)BitConverter.DoubleToInt64Bits(v));
	}

	public NetWriter Quat(Quaternion q)
	{
		return Float(q.x).Float(q.y).Float(q.z).Float(q.w);
	}

	public NetWriter Vec3(Vector3 v)
	{
		return Float(v.x).Float(v.y).Float(v.z);
	}

	public NetWriter Color(Color c)
	{
		return Byte((byte)(Mathf.Clamp01(c.r) * 255f)).Byte((byte)(Mathf.Clamp01(c.g) * 255f)).Byte((byte)(Mathf.Clamp01(c.b) * 255f));
	}

	public NetWriter ColorHdr(Color c)
	{
		return Float(c.r).Float(c.g).Float(c.b).Float(c.a);
	}

	public NetWriter String(string s)
	{
		if (s == null)
		{
			s = "";
		}
		int byteCount = Encoding.UTF8.GetByteCount(s);
		if (byteCount > 4000)
		{
			s = s.Substring(0, 1000);
			byteCount = Encoding.UTF8.GetByteCount(s);
		}
		Int(byteCount);
		Ensure(byteCount);
		Encoding.UTF8.GetBytes(s, 0, s.Length, _buf, Length);
		Length += byteCount;
		return this;
	}

	public byte[] ToArray()
	{
		byte[] array = new byte[Length];
		Array.Copy(_buf, array, Length);
		return array;
	}
}
