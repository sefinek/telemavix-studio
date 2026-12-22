using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Telemavix.Core;
using Telemavix.Core.Overlay;
using Telemavix.Core.Telemetry;
using Telemavix.Core.Telemetry.External;

namespace Telemavix.Gui;

/// <summary>
///     Puts an external track on the recording in three steps: the file, the alignment (the app's own proposal, or the user's anchors) and
///     a summary to confirm. Nothing is applied before the last step - a proposal is only ever offered.
/// </summary>
public partial class ExternalTrackWindow : Window
{
	private enum Step
	{
		File,
		Sync,
		Summary
	}

	private static readonly string[] StepTitles = [Strings.Track_StepFile, Strings.Track_StepSync, Strings.Track_StepSummary];

	private readonly FileSummary? _summary;
	private readonly Control[] _pages;
	private readonly Border[] _dots;
	private string _trackRange = "";
	private TrackAlignment? _proposal;
	private TrackSynchronization? _sync;
	private Step _step;
	private bool _proposalReady;
	private bool _modeChosen;
	private bool _choiceShown;
	private TrackOverlap _overlap, _onlyFile;
	private readonly Dictionary<TrackOverlap, (RadioButton Recording, RadioButton Track)> _trackChoices = [];
	private bool _busy;
	private bool _closed;

	public bool Accepted { get; private set; }
	public ExternalTrackSource? Source { get; private set; }
	internal ExternalTrack? LoadedTrack { get; private set; }

	/// <summary>What the window does (reading, matching, a failure) - the main window puts it in its log, which stays visible behind the dialog.</summary>
	public event Action<string, LogLevel>? Log;

	public ExternalTrackWindow() : this(null, null, 0)
	{
	}

	public ExternalTrackWindow(FileSummary? summary, ExternalTrackSource? source, double currentSeconds)
	{
		InitializeComponent();
		_summary = summary;
		Source = source;
		_pages = [FileStep, SyncStep, SummaryStep];
		_dots = [.. StepTitles.Select(_ => StepDot())];
		RemoveButton.IsVisible = source is not null;
		double last = summary is { TotalFrameCount: > 0 } ? (summary.TotalFrameCount - 1) / summary.Video.Fps : 0;
		double fps = summary?.Video.Fps ?? 0;
		FirstAnchor.SetVideoRange(last, fps, currentSeconds);
		SecondAnchor.SetVideoRange(last, fps, currentSeconds);
		FirstAnchor.VideoSeconds = currentSeconds;
		SecondAnchor.VideoSeconds = last;
		if (source?.Synchronization is { } sync)
		{
			FirstAnchor.VideoSeconds = sync.First.VideoSeconds;
			FirstAnchor.Utc = sync.First.TrackUtc;
			SecondAnchor.Utc = sync.At(last);
			if (sync.Second is { } second)
			{
				UseSecond.IsChecked = true;
				SecondAnchor.VideoSeconds = second.VideoSeconds;
				SecondAnchor.Utc = second.TrackUtc;
			}
		}

		FirstAnchor.Changed += UpdateDifference;
		SecondAnchor.Changed += UpdateDifference;
		ManualMode.IsCheckedChanged += (_, _) => UpdateDifference();
		UseSecond.IsCheckedChanged += (_, _) => UpdateDifference();

		PhoneButton.IsVisible = summary?.CameraFormat?.IsDrone == true;
		ShowStep(Step.File);
		Opened += async (_, _) =>
		{
			if (source is not null) await OpenCurrentAsync(source);
			else await UseSavedLogAsync();
		};
		Closed += (_, _) => _closed = true;
	}

	/// <summary>
	///     A drone's flight log kept from an earlier search (or beside the recording) that covers the recording is loaded at once - the user only
	///     picks one by hand when there is none, or another is wanted. A track picked meanwhile is left alone.
	/// </summary>
	private async Task UseSavedLogAsync()
	{
		if (_summary is not { CameraFormat.IsDrone: true } summary) return;

		ExternalTrackSource? found = await Task.Run(() => ExternalTrackSource.FindFor(summary.CameraFormat, summary.InputPaths[0], summary.ContainerRecordingStartUtc));
		if (_closed || found is null || LoadedTrack is not null || _busy) return;

		Log?.Invoke(string.Format(Strings.Track_FoundSaved, Path.GetFileName(found.Path)), LogLevel.Info);
		await LoadTrackAsync(found.Path);
	}

	/// <summary>An attached track: its file is read again and the window opens on the summary of how it is placed now.</summary>
	private async Task OpenCurrentAsync(ExternalTrackSource source)
	{
		if (!await LoadTrackAsync(source.Path)) return;

		await EnsureProposalAsync();
		if (_closed) return;

		_sync = source.Synchronization ?? (source.OffsetSeconds is { } offset && _summary?.ContainerRecordingStartUtc is { } start
			? new TrackSynchronization(new TrackSyncAnchor(0, start.AddSeconds(offset)))
			: null);
		if (_sync is null) return;

		FirstAnchor.VideoSeconds = _sync.First.VideoSeconds;
		FirstAnchor.Utc = _sync.First.TrackUtc;
		bool automatic = MatchesProposal(_sync);
		AutoMode.IsChecked = automatic && _proposal is not null;
		ManualMode.IsChecked = !AutoMode.IsChecked;
		_modeChosen = true;
		ShowSummary(_sync);
	}

	/// <summary>A step indicator: a pill for the current step, a dot for the others.</summary>
	private Border StepDot()
	{
		var dot = new Border { Height = 6, CornerRadius = new CornerRadius(3) };
		StepDots.Children.Add(dot);
		return dot;
	}

	private void ShowStep(Step step)
	{
		_step = step;
		for (int i = 0; i < _pages.Length; i++)
		{
			bool current = i == (int)step;
			_pages[i].IsVisible = current;
			_dots[i].Width = current ? 18 : 6;
			_dots[i].Background = current ? Palette.Accent : Palette.StrokeStrong;
		}

		StepLabel.Text = string.Format(Strings.Welcome_StepOf, (int)step + 1, _pages.Length);
		StepTitle.Text = StepTitles[(int)step];
		BackButton.IsVisible = step != Step.File;
		NextButton.Content = step == Step.Summary ? Strings.Track_Apply : Strings.Welcome_Next;
		Show(ProblemText, "");
		UpdateButtons();
	}

	private async void OnPhoneClick(object? sender, RoutedEventArgs e)
	{
		var window = new PhoneLogWindow(_summary);
		window.Log += (message, level) => Log?.Invoke(message, level);
		await window.ShowDialog(this);
		if (!_closed && window.FoundPath is { } path) await LoadTrackAsync(path);
	}

	private async void OnBrowseClick(object? sender, RoutedEventArgs e)
	{
		IReadOnlyList<IStorageFile> files = await StorageProvider.OpenRememberedAsync("gps-track", new FilePickerOpenOptions
		{
			Title = Strings.Track_Title,
			FileTypeFilter = [new FilePickerFileType(Strings.Track_FileType) { Patterns = [.. ExternalTrackReader.Extensions.SelectMany(e => new[] { "*" + e, "*" + e.ToUpperInvariant() })] }]
		});
		if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;
		await LoadTrackAsync(path);
	}

	private async Task<bool> LoadTrackAsync(string path)
	{
		SetBusy(true);
		Show(ProblemText, "");
		string name = Path.GetFileName(path);
		Show(LoadingText, Path.GetExtension(path).Equals(".txt", StringComparison.OrdinalIgnoreCase) ? Strings.Track_ReadingDjiLog : Strings.Track_Reading);
		Log?.Invoke(string.Format(Strings.Track_ReadingFile, name), LogLevel.Info);
		try
		{
			(ExternalTrack? read, string? problem) = await Task.Run<(ExternalTrack?, string?)>(() =>
			{
				ExternalTrackReader.TryRead(path, out ExternalTrack? track, out string? error);
				return (track, error);
			});
			if (_closed) return false;
			if (read is not { } track)
			{
				Show(ProblemText, problem ?? "");
				Log?.Invoke(string.Format(Strings.Track_ReadFailed, name, problem), LogLevel.Warn);
				return false;
			}

			bool attached = Source?.Path == path;
			LoadedTrack = track;
			_choiceShown = false;
			_proposal = null;
			_proposalReady = false;
			_modeChosen = false;
			_sync = null;
			PathBox.Text = path;
			string from = track.StartUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), to = track.EndUtc.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
			_trackRange = track.HasPositions ? string.Format(Strings.Track_Info, from, to, track.Points.Count, track.Pauses.Count) : string.Format(Strings.Track_InfoRange, from, to);
			TrackFileRows.Fill(TrackFileRowsHost, TrackFileRows.Of(track), 150, "rowHint", "summaryValue");
			Log?.Invoke(string.Format(Strings.Track_Loaded, name, track.Points.Count, track.StartUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), track.EndUtc.ToString("HH:mm:ss", CultureInfo.InvariantCulture)), LogLevel.Info);
			FirstAnchor.SetTrackPoints(track.Points);
			SecondAnchor.SetTrackPoints(track.Points);
			if (!attached)
			{
				UseSecond.IsChecked = false;
				FirstAnchor.Utc = track.StartUtc;
				SecondAnchor.Utc = track.EndUtc;
			}

			return true;
		}
		catch (Exception ex)
		{
			Show(ProblemText, ex.Message);
			Log?.Invoke(string.Format(Strings.Track_ReadFailed, name, ex.Message), LogLevel.Warn);
			return false;
		}
		finally
		{
			Show(LoadingText, "");
			if (!_closed) SetBusy(false);
		}
	}

	/// <summary>Finds where the recording lies on the track by itself, once per track - the manual anchors start from that place.</summary>
	private async Task EnsureProposalAsync()
	{
		if (_proposalReady || LoadedTrack is not { } track || _summary is not { TelemetryFrames: { } frames } summary) return;

		SetBusy(true);
		Show(LoadingText, Strings.Track_Aligning);
		try
		{
			_proposal = await Task.Run(() => ExternalTrackSource.Propose(frames, summary.Video.Fps, summary.ContainerRecordingStartUtc, track));
			if (_closed) return;

			_proposalReady = true;
			if (_proposal is { } found)
			{
				if (Source?.Path != PathBox.Text)
				{
					FirstAnchor.VideoSeconds = 0;
					FirstAnchor.Utc = found.VideoStartUtc;
				}
			}
			else
			{
				Log?.Invoke(Strings.Track_Auto_None, LogLevel.Warn);
			}
		}
		catch (Exception ex)
		{
			Show(ProblemText, ex.Message);
			Log?.Invoke(ex.Message, LogLevel.Warn);
		}
		finally
		{
			Show(LoadingText, "");
			if (!_closed) SetBusy(false);
		}
	}

	private static string ProposalText(TrackAlignment alignment)
	{
		return alignment.Method switch
		{
			TrackAlignmentMethod.RecordingSpan => Strings.Track_Auto_RecordingSpan,
			TrackAlignmentMethod.ContainerClock => Strings.Track_Auto_ContainerClock,
			TrackAlignmentMethod.GpsClock => Strings.Track_Auto_GpsClock,
			_ => string.Format(Strings.Track_Auto_Motion, alignment.Correlation)
		};
	}

	private static string MethodText(TrackAlignmentMethod method)
	{
		return method switch
		{
			TrackAlignmentMethod.RecordingSpan => Strings.Track_Method_RecordingSpan,
			TrackAlignmentMethod.ContainerClock => Strings.Track_Method_ContainerClock,
			TrackAlignmentMethod.GpsClock => Strings.Track_Method_GpsClock,
			_ => Strings.Track_Method_Motion
		};
	}

	private bool MatchesProposal(TrackSynchronization sync)
	{
		return _proposal is { } found && sync.Second is null && sync.First.VideoSeconds == 0 && Math.Abs((sync.First.TrackUtc - found.VideoStartUtc).TotalSeconds) < 0.001;
	}

	private async void OnNextClick(object? sender, RoutedEventArgs e)
	{
		if (_busy) return;

		switch (_step)
		{
			case Step.File when LoadedTrack is not null:
				await EnsureProposalAsync();
				if (!_closed) ShowSync();
				break;
			case Step.Sync:
				if (TryBuildSync() is { } sync) ShowSummary(sync);
				break;
			case Step.Summary:
				Accept();
				break;
		}
	}

	private void OnBackClick(object? sender, RoutedEventArgs e)
	{
		if (_busy || _step == Step.File) return;
		if (_step == Step.Summary) ShowSync();
		else ShowStep(Step.File);
	}

	private void ShowSync()
	{
		ShowStep(Step.Sync);
		AutoMode.IsEnabled = _proposal is not null;
		if (!_modeChosen)
		{
			AutoMode.IsChecked = _proposal is not null;
			ManualMode.IsChecked = _proposal is null;
			_modeChosen = true;
		}

		if (_proposal is { } found)
		{
			VerdictText.Text = ProposalText(found);
			SetAlert(found.NeedsVerification ? "warning" : "success");
			Show(VerdictHint, string.Format(Strings.Track_Auto_Start, found.VideoStartUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
			double lead = LoadedTrack is { } loaded ? (loaded.StartUtc - found.VideoStartUtc).TotalSeconds : 0;
			if (lead >= 0.5)
			{
				string text = found.Method == TrackAlignmentMethod.RecordingSpan ? Strings.Track_Auto_LeadsTrack : Strings.Track_Auto_LeadsTrackClock;
				Show(VerdictHint, VerdictHint.Text + " " + string.Format(text, lead.ToString("0.#", CultureInfo.CurrentCulture)));
			}
		}
		else
		{
			VerdictText.Text = Strings.Track_Auto_None;
			SetAlert("error");
			Show(VerdictHint, Strings.Track_Auto_NoneHint);
		}

		UpdateDifference();
	}

	/// <summary>
	///     Under the manual anchors: how far they put the recording from the automatic proposal (and so, when that came from the camera's clock,
	///     how far the camera's clock is from the track's), and the advice to set the camera's time. Empty while there is nothing to compare.
	/// </summary>
	private void UpdateDifference()
	{
		string difference = "", advice = "";
		VerdictAlert.IsVisible = _proposal is null || ManualMode.IsChecked != true;
		if (_proposal is { } found)
		{
			if (found.Method == TrackAlignmentMethod.ContainerClock) advice = Strings.Track_ClockAdvice;
			if (ManualMode.IsChecked == true && ReadManual() is { } manual)
			{
				double shift = found.ShiftOf(manual);
				if (Math.Abs(shift) < 0.05)
				{
					difference = Strings.Track_Diff_Same;
				}
				else
				{
					difference = string.Format(shift > 0 ? Strings.Track_Diff_Later : Strings.Track_Diff_Earlier, Math.Abs(shift).ToString("0.0", CultureInfo.CurrentCulture),
						ClockText(manual.At(0)), ClockText(found.VideoStartUtc));
					if (found.Method == TrackAlignmentMethod.ContainerClock) difference += " " + (shift > 0 ? Strings.Track_Diff_ClockBehind : Strings.Track_Diff_ClockAhead);
				}
			}
		}

		Show(ManualDifference, difference);
		Show(ClockAdvice, advice);
	}

	/// <summary>A time of day to a tenth of a second, rounded like the shift beside it and with the decimal separator of the numbers around it.</summary>
	private static string ClockText(DateTime utc)
	{
		const long tenth = TimeSpan.TicksPerSecond / 10;
		var rounded = new DateTime((utc.Ticks + tenth / 2) / tenth * tenth, DateTimeKind.Utc);
		return rounded.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator + rounded.Millisecond / 100;
	}

	/// <summary>The anchors as typed, or null while they don't make a valid synchronization (half-typed time, a second point not after the first).</summary>
	private TrackSynchronization? ReadManual()
	{
		if (FirstAnchor.TryRead() is not { } first) return null;

		TrackSyncAnchor? second = null;
		if (UseSecond.IsChecked == true && (second = SecondAnchor.TryRead()) is null) return null;

		var sync = new TrackSynchronization(first, second);
		try
		{
			sync.Validate();
			return sync;
		}
		catch (InvalidDataException)
		{
			return null;
		}
	}

	private void SetAlert(string kind)
	{
		VerdictAlert.Classes.Remove("note");
		VerdictAlert.Classes.Remove("success");
		VerdictAlert.Classes.Remove("warning");
		VerdictAlert.Classes.Remove("error");
		VerdictAlert.Classes.Add(kind);
	}

	/// <summary>The synchronization the second step describes, or null with the reason shown when it can't be used.</summary>
	private TrackSynchronization? TryBuildSync()
	{
		if (LoadedTrack is not { } track) return null;
		try
		{
			TrackSynchronization sync;
			if (AutoMode.IsChecked == true && _proposal is { } found)
			{
				sync = new TrackSynchronization(new TrackSyncAnchor(0, found.VideoStartUtc));
			}
			else
			{
				TrackSyncAnchor first = FirstAnchor.Read();
				TrackSyncAnchor? second = UseSecond.IsChecked == true ? SecondAnchor.Read() : null;
				sync = new TrackSynchronization(first, second);
				sync.Validate();
			}

			if (ExternalTrackSource.Coverage(track, sync, FirstAnchor.MaxVideoSeconds) <= 0) throw new InvalidDataException(Strings.Track_NoOverlap);
			return sync;
		}
		catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException)
		{
			Show(ProblemText, ex.Message);
			return null;
		}
	}

	private void ShowSummary(TrackSynchronization sync)
	{
		_sync = sync;
		ShowStep(Step.Summary);
		double coverage = LoadedTrack is { } track ? ExternalTrackSource.Coverage(track, sync, FirstAnchor.MaxVideoSeconds) : 0;
		bool exact = MatchesProposal(sync) && _proposal is { NeedsVerification: false };
		SumTrack.Text = Path.GetFileName(PathBox.Text);
		SumRange.Text = _trackRange;
		SumMethod.Text = sync.Second is not null ? Strings.Track_Method_ManualDrift : MatchesProposal(sync) ? MethodText(_proposal!.Method) : Strings.Track_Method_Manual;
		SumCoverage.Text = string.Format(Strings.Track_Coverage, (int)Math.Round(coverage * 100));
		ShowTelemetryChoice();

		List<string> hints = [];
		if (coverage < 0.995) hints.Add(Strings.Track_CoverageHint);
		if (!exact) hints.Add(Strings.Track_VerifyHint);
		SummaryHint.Text = string.Join(" ", hints);
		SummaryAlert.IsVisible = hints.Count > 0;
	}

	/// <summary>
	///     What each side holds, and where both have a kind of reading, the user's choice of which one it comes from: per kind, or all at once with the two buttons. What only one side has needs no
	///     choice (it is used) and is shown as such. The last choice is the one offered first, and is kept.
	/// </summary>
	private void ShowTelemetryChoice()
	{
		if (LoadedTrack is not { } track) return;

		NoRouteAlert.IsVisible = !track.HasPositions;
		if (_choiceShown) return;

		_choiceShown = true;
		_trackChoices.Clear();
		ChoiceRows.Children.Clear();
		TrackOverlap camera = _summary?.TelemetryFrames is { } frames ? TrackConflicts.Camera(frames) : TrackOverlap.None, fromFile = TrackConflicts.Track(track);
		_overlap = camera & fromFile;
		_onlyFile = fromFile & ~camera;
		AllRecordingButton.Content = Strings.Track_AllRecording;
		AllTrackButton.Content = Strings.Track_AllTrack;
		TrackOverlap wanted = Source is { } attached ? attached.Selection : OverlaySettingsStore.Load().PreferredFromTrack;
		foreach ((TrackOverlap kind, string name) in Kinds)
		{
			bool inRecording = camera.HasFlag(kind), inFile = fromFile.HasFlag(kind);
			if (!inRecording && !inFile) continue;

			var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8 };
			row.Children.Add(new TextBlock { Text = name, Classes = { "rowTitle" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
			if (inRecording && inFile)
			{
				var fromRecording = new RadioButton { Content = Strings.Track_FromRecording, GroupName = kind.ToString(), MinWidth = 110, IsChecked = !wanted.HasFlag(kind) };
				var fromTrack = new RadioButton { Content = Strings.Track_FromFile, GroupName = kind.ToString(), MinWidth = 80, IsChecked = wanted.HasFlag(kind) };
				Grid.SetColumn(fromRecording, 1);
				Grid.SetColumn(fromTrack, 2);
				row.Children.Add(fromRecording);
				row.Children.Add(fromTrack);
				_trackChoices[kind] = (fromRecording, fromTrack);
			}
			else
			{
				var only = new TextBlock { Text = inFile ? Strings.Track_OnlyInFile : Strings.Track_OnlyInRecording, Classes = { "rowHint" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
				Grid.SetColumn(only, 1);
				Grid.SetColumnSpan(only, 2);
				row.Children.Add(only);
			}

			ChoiceRows.Children.Add(row);
		}

		ChoiceHint.Text = _trackChoices.Count > 0 ? Strings.Track_ChoiceHint : Strings.Track_ChoiceHintSingle;
		ChoiceButtons.IsVisible = _trackChoices.Count > 1;
		ChoiceCard.IsVisible = ChoiceRows.Children.Count > 0;
	}

	/// <summary>The kinds of reading a choice is made for, in the order they are listed.</summary>
	private static readonly (TrackOverlap Kind, string Name)[] Kinds =
	[
		(TrackOverlap.Position, Strings.Track_Kind_Position), (TrackOverlap.Altitude, Strings.Track_Kind_Altitude),
		(TrackOverlap.Temperature, Strings.Track_Kind_Temperature), (TrackOverlap.Satellites, Strings.Track_Kind_Satellites)
	];

	/// <summary>Sets every kind both sides have to one source.</summary>
	private void ChooseAll(bool fromTrack)
	{
		foreach ((RadioButton recording, RadioButton track) in _trackChoices.Values)
		{
			recording.IsChecked = !fromTrack;
			track.IsChecked = fromTrack;
		}
	}

	private void OnAllRecordingClick(object? sender, RoutedEventArgs e) => ChooseAll(false);

	private void OnAllTrackClick(object? sender, RoutedEventArgs e) => ChooseAll(true);

	private void Accept()
	{
		if (_sync is null || PathBox.Text is not { Length: > 0 } path) return;

		if (MatchesProposal(_sync) && _proposal is { } used) Log?.Invoke(ProposalText(used), used.NeedsVerification ? LogLevel.Warn : LogLevel.Info);
		TrackOverlap fromTrack = _trackChoices.Where(c => c.Value.Track.IsChecked == true).Aggregate(_onlyFile, (kinds, c) => kinds | c.Key);
		TrackOverlap asked = _trackChoices.Keys.Aggregate(TrackOverlap.None, (kinds, kind) => kinds | kind);
		if (asked != TrackOverlap.None)
		{
			OverlaySettings settings = OverlaySettingsStore.Load();
			OverlaySettingsStore.Save(settings with { PreferredFromTrack = (settings.PreferredFromTrack & ~asked) | (fromTrack & asked) });
		}

		Source = new ExternalTrackSource(path, Synchronization: _sync, Supplement: fromTrack == TrackOverlap.None, FromTrack: fromTrack);
		Accepted = true;
		Close();
	}

	/// <summary>A message line is there only while it has something to say - an empty one would leave a gap in the layout.</summary>
	private void Show(TextBlock line, string text)
	{
		line.Text = text;
		line.IsVisible = !string.IsNullOrEmpty(text);
		if (line == ProblemText) line.Text = ProblemLinks.SetMessage(text);
	}

	private void SetBusy(bool busy)
	{
		_busy = busy;
		Busy.IsVisible = busy;
		TrackDetails.IsVisible = LoadedTrack is not null;
		Pages.IsEnabled = !busy;
		RemoveButton.IsEnabled = !busy;
		UpdateButtons();
	}

	private void UpdateButtons()
	{
		NextButton.IsEnabled = !_busy && (_step != Step.File || LoadedTrack is not null);
		BackButton.IsEnabled = !_busy;
	}

	private void OnCancelClick(object? sender, RoutedEventArgs e) => Close();

	private void OnRemoveClick(object? sender, RoutedEventArgs e)
	{
		Source = null;
		Accepted = true;
		Close();
	}
}
