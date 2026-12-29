using SkiaSharp;

namespace Telemavix.Core.Mapping;

internal sealed record VectorPalette(
	SKColor Land, SKColor Water, SKColor Wood, SKColor Grass, SKColor Sand, SKColor Wetland, SKColor Residential, SKColor Industrial, SKColor Cemetery, SKColor School,
	SKColor Building, SKColor BuildingEdge, SKColor Casing, SKColor Motorway, SKColor Trunk, SKColor Primary, SKColor Secondary, SKColor Tertiary, SKColor Minor, SKColor Service,
	SKColor Path, SKColor Track, SKColor Rail, SKColor Boundary, SKColor Runway, SKColor Ice,
	SKColor Name, SKColor MinorName, SKColor WaterName, SKColor Halo)
{
	private const byte HaloAlpha = 0xE6;

	private static SKColor C(uint rgb)
	{
		return new SKColor(0xFF000000 | rgb);
	}

	public static VectorPalette Light { get; } = new(
		C(0xF4F1EA), C(0xA9D3E8), C(0xBBD9A9), C(0xD6E9C0), C(0xF2E6BC), C(0xCCE2D3), C(0xEBE7E0), C(0xE6E1E8), C(0xCDDFC0), C(0xF0E8D0),
		C(0xDCD4C8), C(0xC8BEB0), C(0xC4BAA8), C(0xF29A55), C(0xF8B374), C(0xFCD183), C(0xFAE59C), C(0xFFFFFF), C(0xFFFFFF), C(0xFFFFFF),
		C(0xA9744F), C(0x96713F), C(0x9A9AA5), C(0x9A7FB5), C(0xC9C6CF), C(0xE3F0F4),
		C(0x1C2230), C(0x4A4F5A), C(0x2F6488), C(0xFFFFFF).WithAlpha(HaloAlpha));

	public static VectorPalette Dark { get; } = new(
		C(0x141A23), C(0x0D2B47), C(0x172A1D), C(0x1B2B20), C(0x2C2A1B), C(0x162A21), C(0x1A212B), C(0x1E1F2A), C(0x1A291B), C(0x25241D),
		C(0x252E3B), C(0x323D4D), C(0x0A0D12), C(0xB4642F), C(0xA26A36), C(0x8D7137), C(0x716742), C(0x566174), C(0x465064), C(0x394253),
		C(0x8C7156), C(0x8F764F), C(0x626979), C(0x6E5A88), C(0x343E4E), C(0x2A3442),
		C(0xF1F5FB), C(0xB8C2D1), C(0x7DB4DC), C(0x10151D).WithAlpha(HaloAlpha));
}
