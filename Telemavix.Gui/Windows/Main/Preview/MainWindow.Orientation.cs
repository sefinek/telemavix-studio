using Avalonia.Controls;
using Avalonia.Interactivity;
using Telemavix.Core;

namespace Telemavix.Gui;

/// <summary>The toolbar's picture orientation (PictureOrientation) of the loaded recording - kept in its project, followed by the preview, the render and the tilt.</summary>
public partial class MainWindow
{
	private PictureOrientation _orientation;

	private void ResetOrientation()
	{
		_orientation = PictureOrientation.Auto;
		UpdateOrientationControls();
	}

	private void UpdateOrientationControls()
	{
		OrientationButton.IsVisible = _phase == UiPhase.SummaryReady && !_trackOnly && !Is360;
		OrientationButton.Classes.Set("active", _orientation != PictureOrientation.Auto);
		OrientationAutoButton.Classes.Set("active", _orientation == PictureOrientation.Auto);
		OrientationAsStoredButton.Classes.Set("active", _orientation == PictureOrientation.AsStored);
		OrientationUpsideDownButton.Classes.Set("active", _orientation == PictureOrientation.UpsideDown);
	}

	private async void OnOrientationClick(object? sender, RoutedEventArgs e)
	{
		if (sender is not Button { Tag: PictureOrientation orientation }) return;

		OrientationButton.Flyout?.Hide();
		await ApplyOrientationAsync(orientation);
	}

	/// <summary>The decoder and the tilt are set at open, so the preview reopens where it was, and the filmstrip with it.</summary>
	private async Task ApplyOrientationAsync(PictureOrientation orientation)
	{
		if (orientation == _orientation) return;

		_orientation = orientation;
		UpdateOrientationControls();
		CommitHistory();
		await ReopenPreviewAsync();
		await ReloadTimelineThumbnailsAsync();
	}
}
