using System.Globalization;
using System.Xml.Linq;
using SkiaSharp;

namespace Telemavix.Core.Mapping;

/// <summary>
///     MapTiler's logo (maptiler-logo.svg, their file from https://api.maptiler.com/resources/logo.svg, kept unchanged; their
///     trademark, used only to credit their maps). Their terms ask a free account's maps to carry it beside the text credit.
///     Only what that file uses is read: filled paths with an opacity and a fill rule.
/// </summary>
public static class MapTilerLogo
{
	private const string Resource = "Telemavix.Core.Mapping.maptiler-logo.svg";

	private static readonly Lazy<(SKSize Size, (SKPath Path, SKColor Color)[] Shapes)> Logo = new(Load);

	/// <summary>Whether maps fetched with this URL template are to carry the logo.</summary>
	public static bool AppliesTo(string urlTemplate)
	{
		return Uri.TryCreate(urlTemplate, UriKind.Absolute, out Uri? uri) && MapProviders.TermsForHost(uri.Host) is { MapTilerLogo: true };
	}

	public static float WidthFor(float height)
	{
		return height * Logo.Value.Size.Width / Logo.Value.Size.Height;
	}

	/// <summary>The logo with its top left corner at (left, top), `height` high.</summary>
	public static void Draw(SKCanvas canvas, float left, float top, float height)
	{
		(SKSize size, (SKPath Path, SKColor Color)[] shapes) = Logo.Value;
		canvas.Save();
		canvas.Translate(left, top);
		canvas.Scale(height / size.Height);
		using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
		foreach ((SKPath path, SKColor color) in shapes)
		{
			paint.Color = color;
			canvas.DrawPath(path, paint);
		}

		canvas.Restore();
	}

	private static (SKSize, (SKPath, SKColor)[]) Load()
	{
		using Stream stream = typeof(MapTilerLogo).Assembly.GetManifestResourceStream(Resource) ??
		                      throw new InvalidOperationException($"Missing resource {Resource}");
		XElement svg = XDocument.Load(stream).Root!;

		static float Number(XElement element, string name, float fallback)
		{
			return element.Attribute(name) is { } value ? float.Parse(value.Value, CultureInfo.InvariantCulture) : fallback;
		}

		List<(SKPath, SKColor)> shapes = [];
		foreach (XElement element in svg.Elements().Where(e => e.Name.LocalName == "path"))
		{
			SKPath path = SKPath.ParseSvgPathData(element.Attribute("d")!.Value) ?? throw new InvalidDataException("Unreadable logo path");
			if (element.Attribute("fill-rule")?.Value == "evenodd") path.FillType = SKPathFillType.EvenOdd;
			SKColor color = element.Attribute("fill")!.Value switch
			{
				"black" => SKColors.Black,
				"white" => SKColors.White,
				var hex => SKColor.Parse(hex)
			};
			float opacity = Number(element, "opacity", 1) * Number(element, "fill-opacity", 1);
			shapes.Add((path, color.WithAlpha((byte)Math.Round(255 * opacity))));
		}

		return (new SKSize(Number(svg, "width", 0), Number(svg, "height", 0)), [.. shapes]);
	}
}
