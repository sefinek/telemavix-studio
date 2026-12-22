using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Telemavix.Gui;

/// <summary>
///     Keeps links alive inside a disabled panel. A disabled control takes no pointer events, though a link only reads, so the
///     enabled host above it finds the link under the pointer, shows it as hovered and runs the action it carries in its Tag.
/// </summary>
internal static class LockedLinks
{
	private static readonly Cursor HandCursor = new(StandardCursorType.Hand);

	public static void Enable(Control host)
	{
		TextBlock? hovered = null;
		host.AddHandler(InputElement.PointerMovedEvent, (_, e) => Hover(LinkAt(host, e)), RoutingStrategies.Bubble, true);
		host.PointerExited += (_, _) => Hover(null);
		host.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
		{
			if (e.Handled || !e.GetCurrentPoint(host).Properties.IsLeftButtonPressed || LinkAt(host, e) is not { Tag: Action open }) return;

			open();
			e.Handled = true;
		}, RoutingStrategies.Bubble);

		void Hover(TextBlock? link)
		{
			if (ReferenceEquals(link, hovered)) return;

			hovered?.Classes.Remove("hovered");
			link?.Classes.Add("hovered");
			hovered = link;
			if (link is null) host.ClearValue(InputElement.CursorProperty);
			else host.Cursor = HandCursor;
		}
	}

	private static TextBlock? LinkAt(Control host, PointerEventArgs e)
	{
		return host.GetVisualsAt(e.GetPosition(host))
			.OfType<TextBlock>()
			.FirstOrDefault(t => t is { Tag: Action, IsEffectivelyEnabled: false } && t.Classes.Contains("link"));
	}
}
