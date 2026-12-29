using System.Buffers.Binary;
using System.Text;

namespace Telemavix.Core.Mapping;

/// <summary>Reads a Mapbox Vector Tile (the protobuf format of specification 2.1), only the layers asked for.</summary>
internal static class MvtReader
{
	private const int DefaultExtent = 4096;

	/// <exception cref="InvalidDataException">The bytes are not a tile.</exception>
	public static IReadOnlyDictionary<string, VectorLayer> Read(ReadOnlySpan<byte> tile, IReadOnlySet<string> wanted)
	{
		var layers = new Dictionary<string, VectorLayer>();
		var reader = new Protobuf(tile);
		while (reader.Next(out int field, out int wire))
		{
			if (field == 3 && wire == 2)
			{
				if (ReadLayer(reader.Bytes(), wanted) is { } layer) layers[layer.Name] = layer;
			}
			else reader.Skip(wire);
		}

		return layers;
	}

	private static VectorLayer? ReadLayer(ReadOnlySpan<byte> data, IReadOnlySet<string> wanted)
	{
		string name = "";
		int extent = DefaultExtent;
		var keys = new List<string>();
		var values = new List<object>();
		var features = new List<Range>();

		var reader = new Protobuf(data);
		while (reader.Next(out int field, out int wire))
		{
			switch (field)
			{
				case 1 when wire == 2:
					name = Encoding.UTF8.GetString(reader.Bytes());
					break;
				case 2 when wire == 2:
					features.Add(reader.BytesRange());
					break;
				case 3 when wire == 2:
					keys.Add(Encoding.UTF8.GetString(reader.Bytes()));
					break;
				case 4 when wire == 2:
					values.Add(ReadValue(reader.Bytes()));
					break;
				case 5 when wire == 0:
					extent = (int)reader.Varint();
					break;
				default:
					reader.Skip(wire);
					break;
			}
		}

		if (!wanted.Contains(name) || extent <= 0) return null;

		var read = new List<VectorFeature>(features.Count);
		foreach (Range feature in features) read.Add(ReadFeature(data[feature], keys, values));
		return new VectorLayer(name, extent, read);
	}

	/// <summary>Numbers of every type become doubles, so a style compares them without knowing how they were written.</summary>
	private static object ReadValue(ReadOnlySpan<byte> data)
	{
		object value = "";
		var reader = new Protobuf(data);
		while (reader.Next(out int field, out int wire))
		{
			switch (field)
			{
				case 1 when wire == 2:
					value = Encoding.UTF8.GetString(reader.Bytes());
					break;
				case 2 when wire == 5:
					value = (double)BinaryPrimitives.ReadSingleLittleEndian(reader.Fixed(4));
					break;
				case 3 when wire == 1:
					value = BinaryPrimitives.ReadDoubleLittleEndian(reader.Fixed(8));
					break;
				case 4 or 5 when wire == 0:
					value = (double)(long)reader.Varint();
					break;
				case 6 when wire == 0:
					ulong raw = reader.Varint();
					value = (double)((long)(raw >> 1) ^ -(long)(raw & 1));
					break;
				case 7 when wire == 0:
					value = reader.Varint() != 0;
					break;
				default:
					reader.Skip(wire);
					break;
			}
		}

		return value;
	}

	private static VectorFeature ReadFeature(ReadOnlySpan<byte> data, List<string> keys, List<object> values)
	{
		var kind = GeometryKind.Unknown;
		var tags = new Dictionary<string, object>();
		List<TilePoint[]> parts = [];

		var reader = new Protobuf(data);
		while (reader.Next(out int field, out int wire))
		{
			if (field == 2 && wire == 2)
			{
				var pairs = new Protobuf(reader.Bytes());
				while (!pairs.End)
				{
					ulong key = pairs.Varint(), value = pairs.Varint();
					if (key < (ulong)keys.Count && value < (ulong)values.Count) tags[keys[(int)key]] = values[(int)value];
				}
			}
			else if (field == 3 && wire == 0) kind = (GeometryKind)reader.Varint();
			else if (field == 4 && wire == 2) parts = ReadGeometry(reader.Bytes());
			else reader.Skip(wire);
		}

		return new VectorFeature(kind, parts, tags);
	}

	private static List<TilePoint[]> ReadGeometry(ReadOnlySpan<byte> data)
	{
		var parts = new List<TilePoint[]>();
		var current = new List<TilePoint>();
		int x = 0, y = 0;

		var reader = new Protobuf(data);
		while (!reader.End)
		{
			ulong command = reader.Varint();
			int id = (int)(command & 7);
			ulong count = command >> 3;
			if (id == 7)
			{
				if (current.Count > 0) current.Add(current[0]);
				continue;
			}

			if (id is not (1 or 2)) throw new InvalidDataException("Unknown geometry command.");

			for (ulong i = 0; i < count; i++)
			{
				x += ZigZag(reader.Varint());
				y += ZigZag(reader.Varint());
				if (id == 1 && current.Count > 0)
				{
					parts.Add([.. current]);
					current.Clear();
				}

				current.Add(new TilePoint(x, y));
			}
		}

		if (current.Count > 0) parts.Add([.. current]);
		return parts;
	}

	private static int ZigZag(ulong value)
	{
		return (int)(value >> 1) ^ -(int)(value & 1);
	}

	private ref struct Protobuf(ReadOnlySpan<byte> data)
	{
		private readonly ReadOnlySpan<byte> _data = data;
		private int _at;

		public bool End => _at >= _data.Length;

		public bool Next(out int field, out int wire)
		{
			if (End)
			{
				field = wire = 0;
				return false;
			}

			ulong key = Varint();
			field = (int)(key >> 3);
			wire = (int)(key & 7);
			return true;
		}

		public ulong Varint()
		{
			ulong value = 0;
			for (int shift = 0; shift < 64; shift += 7)
			{
				if (End) break;

				byte next = _data[_at++];
				value |= (ulong)(next & 0x7F) << shift;
				if (next < 0x80) return value;
			}

			throw new InvalidDataException("Truncated number in a tile.");
		}

		public Range BytesRange()
		{
			ulong length = Varint();
			if (length > (ulong)(_data.Length - _at)) throw new InvalidDataException("Truncated field in a tile.");

			int start = _at;
			_at += (int)length;
			return start.._at;
		}

		public ReadOnlySpan<byte> Bytes()
		{
			return _data[BytesRange()];
		}

		public ReadOnlySpan<byte> Fixed(int length)
		{
			if (length > _data.Length - _at) throw new InvalidDataException("Truncated field in a tile.");

			_at += length;
			return _data.Slice(_at - length, length);
		}

		public void Skip(int wire)
		{
			switch (wire)
			{
				case 0:
					Varint();
					break;
				case 1:
					Fixed(8);
					break;
				case 2:
					BytesRange();
					break;
				case 5:
					Fixed(4);
					break;
				default:
					throw new InvalidDataException("Unknown wire type in a tile.");
			}
		}
	}
}
