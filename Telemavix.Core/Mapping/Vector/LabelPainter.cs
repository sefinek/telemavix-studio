using System.Text;
using SkiaSharp;

namespace Telemavix.Core.Mapping;

/// <summary>Lays names over a finished map: the important ones first, none on top of another, one name not repeated close by.</summary>
internal static class LabelPainter
{
	private const float RepeatDistance = 240, HaloWidth = 3;

	public static void Draw(SKCanvas canvas, IEnumerable<MapLabel> labels, VectorPalette palette)
	{
		var placed = new List<(SKRect Box, string Text, SKPoint At)>();
		var typefaces = new Dictionary<LabelKind, SKTypeface>();
		using var halo = new SKPaint();
		halo.IsAntialias = true;
		halo.Style = SKPaintStyle.Stroke;
		halo.StrokeWidth = HaloWidth;
		halo.StrokeJoin = SKStrokeJoin.Round;
		halo.Color = palette.Halo;
		using var ink = new SKPaint();
		ink.IsAntialias = true;
		try
		{
			// The tiles arrive in any order: without a full sort the same map would come out with different names each time.
			foreach (MapLabel label in labels.OrderBy(l => l.Priority).ThenByDescending(l => l.Room).ThenBy(l => l.X).ThenBy(l => l.Y).ThenBy(l => l.Text, StringComparer.Ordinal))
			{
				(float size, SKFontStyleWeight weight, SKFontStyleSlant slant) = label.Kind switch
				{
					LabelKind.City => (17f, SKFontStyleWeight.Bold, SKFontStyleSlant.Upright),
					LabelKind.Town => (15f, SKFontStyleWeight.Bold, SKFontStyleSlant.Upright),
					LabelKind.Village => (13f, SKFontStyleWeight.SemiBold, SKFontStyleSlant.Upright),
					LabelKind.Water => (12f, SKFontStyleWeight.Medium, SKFontStyleSlant.Italic),
					_ => (11f, SKFontStyleWeight.Medium, SKFontStyleSlant.Upright)
				};
				var style = new SKFontStyle(weight, SKFontStyleWidth.Normal, slant);
				if (!typefaces.TryGetValue(label.Kind, out SKTypeface? typeface)) typefaces[label.Kind] = typeface = MapTypeface(style);
				using var font = new SKFont(typeface, size);
				font.Subpixel = true;
				using SKTypeface? substitute = Substitute(font, label.Text, style);
				if (substitute is not null) font.Typeface = substitute;

				float width = font.MeasureText(label.Text), height = font.Metrics.Descent - font.Metrics.Ascent;
				if (label.Room > 0 && width > label.Room * 1.15f) continue;

				(float sin, float cos) = MathF.SinCos(label.Angle * MathF.PI / 180);
				(sin, cos) = (Math.Abs(sin), Math.Abs(cos));
				float across = width * cos + height * sin + 6, down = width * sin + height * cos + 4;
				var box = SKRect.Create(label.X - across / 2, label.Y - down / 2, across, down);
				var at = new SKPoint(label.X, label.Y);
				if (placed.Any(p => p.Box.IntersectsWith(box) || p.Text == label.Text && Math.Abs(p.At.X - at.X) + Math.Abs(p.At.Y - at.Y) < RepeatDistance)) continue;

				placed.Add((box, label.Text, at));
				ink.Color = label.Kind switch
				{
					LabelKind.Water => palette.WaterName,
					LabelKind.Road or LabelKind.Suburb or LabelKind.Peak => palette.MinorName,
					_ => palette.Name
				};
				canvas.Save();
				canvas.Translate(at.X, at.Y);
				canvas.RotateDegrees(label.Angle);
				float baseline = -(font.Metrics.Ascent + font.Metrics.Descent) / 2;
				canvas.DrawText(label.Text, -width / 2, baseline, SKTextAlign.Left, font, halo);
				canvas.DrawText(label.Text, -width / 2, baseline, SKTextAlign.Left, font, ink);
				canvas.Restore();
			}
		}
		finally
		{
			foreach (SKTypeface typeface in typefaces.Values) typeface.Dispose();
		}
	}

	private static SKTypeface MapTypeface(SKFontStyle style)
	{
		string family = OperatingSystem.IsWindows() ? "Segoe UI" : OperatingSystem.IsMacOS() ? "Helvetica Neue" : "Noto Sans";
		return SKFontManager.Default.MatchFamily(family, style) ?? SKTypeface.FromFamilyName(null, style);
	}

	/// <summary>A font that has the first letter `font` lacks (Chinese, Japanese, Korean...), or null when it has them all.</summary>
	private static SKTypeface? Substitute(SKFont font, string text, SKFontStyle style)
	{
		if (font.ContainsGlyphs(text)) return null;

		foreach (Rune letter in text.EnumerateRunes())
		{
			if (font.GetGlyph(letter.Value) == 0) return SKFontManager.Default.MatchCharacter(font.Typeface.FamilyName, style, null, letter.Value);
		}

		return null;
	}
}
