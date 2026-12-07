using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace RogueGame.UI;

/// <summary>
/// Kontroler sceny głównego menu (MainMenu.tscn).
/// Obsługuje nawigację, animacje tła i przycisków, panel opcji (z zapisem w user://settings.cfg),
/// tabelę wyników przez ApiClient (online/offline) oraz płynne przejścia między scenami.
/// </summary>
public partial class MainMenu : Control
{
	private const string SettingsPath = "user://settings.cfg";
	private const string SettingsSectionAudio = "audio";
	private const string SettingsSectionDisplay = "display";
	private const int PlayerIdleFrameCount = 5;
	private const float PlayerFrameDuration = 0.22f;

	[ExportGroup("Navigation")]
	[Export(PropertyHint.File, "*.tscn")]
	private string _gameScenePath = "res://scenes/main.tscn";

	[Export] private Button _startButton;
	[Export] private Button _leaderboardButton;
	[Export] private Button _optionsButton;
	[Export] private Button _exitButton;

	[ExportGroup("Visuals")]
	[Export] private Label _titleLabel;
	[Export] private TextureRect _playerPreview;
	[Export] private Label _statusLabel;
	[Export] private ColorRect _fadeOverlay;
	[Export] private Label _toastLabel;

	[ExportGroup("Overlays")]
	[Export] private Control _optionsOverlay;
	[Export] private Control _leaderboardOverlay;
	[Export] private HSlider _masterVolumeSlider;
	[Export] private Label _volumeValueLabel;
	[Export] private CheckButton _muteCheck;
	[Export] private CheckButton _fullscreenCheck;
	[Export] private CheckButton _vsyncCheck;
	[Export] private Button _optionsBackButton;
	[Export] private Label _leaderboardSourceLabel;
	[Export] private VBoxContainer _scoresList;
	[Export] private Button _refreshScoresButton;
	[Export] private Button _leaderboardBackButton;

	private ApiClient _api;
	private AtlasTexture _playerAtlas;
	private Tween _toastTween;
	private float _frameTimer;
	private int _currentFrame;
	private bool _isTransitioning;
	private bool _suppressSettingsSave;

	public override void _Ready()
	{
		ResolveNodeReferences();
		_api = GetNodeOrNull<ApiClient>("/root/ApiClient");

		if (_playerPreview?.Texture is AtlasTexture atlas)
		{
			_playerAtlas = atlas;
		}

		LoadAndApplySettings();
		WireSignals();
		PlayIntroTransition();
		StartShowcaseAnimation();

		_startButton?.GrabFocus();
		_ = RefreshFooterStatusAsync();
	}

	public override void _Process(double delta)
	{
		if (_playerAtlas == null) return;

		_frameTimer += (float)delta;
		if (_frameTimer >= PlayerFrameDuration)
		{
			_frameTimer -= PlayerFrameDuration;
			_currentFrame = (_currentFrame + 1) % PlayerIdleFrameCount;
			_playerAtlas.Region = new Rect2(_currentFrame * 32, 0, 32, 32);
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("ui_cancel")) return;

		if (_optionsOverlay != null && _optionsOverlay.Visible)
		{
			CloseOverlay(_optionsOverlay, _optionsButton);
			GetViewport().SetInputAsHandled();
		}
		else if (_leaderboardOverlay != null && _leaderboardOverlay.Visible)
		{
			CloseOverlay(_leaderboardOverlay, _leaderboardButton);
			GetViewport().SetInputAsHandled();
		}
	}

	private void ResolveNodeReferences()
	{
		_startButton ??= GetNodeOrNull<Button>("CenterContainer/MainVBox/MenuPanel/MenuContainer/ButtonStart");
		_leaderboardButton ??= GetNodeOrNull<Button>("CenterContainer/MainVBox/MenuPanel/MenuContainer/ButtonLeaderboard");
		_optionsButton ??= GetNodeOrNull<Button>("CenterContainer/MainVBox/MenuPanel/MenuContainer/ButtonOptions");
		_exitButton ??= GetNodeOrNull<Button>("CenterContainer/MainVBox/MenuPanel/MenuContainer/ButtonExit");

		_titleLabel ??= GetNodeOrNull<Label>("CenterContainer/MainVBox/TitleBlock/Title");
		_playerPreview ??= GetNodeOrNull<TextureRect>("CenterContainer/MainVBox/TitleBlock/HeroShowcase/PlayerPreview");
		_statusLabel ??= GetNodeOrNull<Label>("FooterMargin/FooterRow/StatusLabel");
		_fadeOverlay ??= GetNodeOrNull<ColorRect>("FadeOverlay");
		_toastLabel ??= GetNodeOrNull<Label>("ToastLabel");

		_optionsOverlay ??= GetNodeOrNull<Control>("OptionsOverlay");
		_leaderboardOverlay ??= GetNodeOrNull<Control>("LeaderboardOverlay");
		_masterVolumeSlider ??= GetNodeOrNull<HSlider>("OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/VolumeRow/MasterVolumeSlider");
		_volumeValueLabel ??= GetNodeOrNull<Label>("OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/VolumeRow/VolumeValueLabel");
		_muteCheck ??= GetNodeOrNull<CheckButton>("OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/MuteCheck");
		_fullscreenCheck ??= GetNodeOrNull<CheckButton>("OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/FullscreenCheck");
		_vsyncCheck ??= GetNodeOrNull<CheckButton>("OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/VsyncCheck");
		_optionsBackButton ??= GetNodeOrNull<Button>("OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/ButtonOptionsBack");

		_leaderboardSourceLabel ??= GetNodeOrNull<Label>("LeaderboardOverlay/LeaderboardCenter/LeaderboardPanel/LeaderboardVBox/LeaderboardSourceLabel");
		_scoresList ??= GetNodeOrNull<VBoxContainer>("LeaderboardOverlay/LeaderboardCenter/LeaderboardPanel/LeaderboardVBox/ScoresScroll/ScoresList");
		_refreshScoresButton ??= GetNodeOrNull<Button>("LeaderboardOverlay/LeaderboardCenter/LeaderboardPanel/LeaderboardVBox/ActionsRow/ButtonRefreshScores");
		_leaderboardBackButton ??= GetNodeOrNull<Button>("LeaderboardOverlay/LeaderboardCenter/LeaderboardPanel/LeaderboardVBox/ActionsRow/ButtonLeaderboardBack");
	}

	private void WireSignals()
	{
		if (_startButton != null) _startButton.Pressed += OnStartPressed;
		if (_leaderboardButton != null) _leaderboardButton.Pressed += OnLeaderboardPressed;
		if (_optionsButton != null) _optionsButton.Pressed += OnOptionsPressed;
		if (_exitButton != null) _exitButton.Pressed += OnExitPressed;

		if (_optionsBackButton != null)
			_optionsBackButton.Pressed += () => CloseOverlay(_optionsOverlay, _optionsButton);

		if (_leaderboardBackButton != null)
			_leaderboardBackButton.Pressed += () => CloseOverlay(_leaderboardOverlay, _leaderboardButton);

		if (_refreshScoresButton != null)
			_refreshScoresButton.Pressed += () => _ = LoadLeaderboardAsync();

		if (_masterVolumeSlider != null)
			_masterVolumeSlider.ValueChanged += OnVolumeChanged;

		if (_muteCheck != null)
			_muteCheck.Toggled += OnMuteToggled;

		if (_fullscreenCheck != null)
			_fullscreenCheck.Toggled += OnFullscreenToggled;

		if (_vsyncCheck != null)
			_vsyncCheck.Toggled += OnVsyncToggled;

		foreach (Button button in new[] { _startButton, _leaderboardButton, _optionsButton, _exitButton })
		{
			MenuUiHelpers.AttachButtonScalePolish(button);
		}
	}

	private void PlayIntroTransition()
	{
		if (_fadeOverlay == null) return;

		_fadeOverlay.Visible = true;
		_fadeOverlay.Modulate = Colors.White;

		Tween tween = CreateTween();
		tween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
		tween.TweenProperty(_fadeOverlay, "modulate:a", 0.0f, 0.35f);
		tween.TweenCallback(Callable.From(() =>
		{
			if (IsInstanceValid(_fadeOverlay))
				_fadeOverlay.Visible = false;
		}));
	}

	private void StartShowcaseAnimation()
	{
		if (_titleLabel == null) return;

		Tween titleTween = CreateTween().SetLoops();
		titleTween.SetEase(Tween.EaseType.InOut).SetTrans(Tween.TransitionType.Sine);
		titleTween.TweenProperty(_titleLabel, "modulate", new Color(1.0f, 0.96f, 0.85f, 1.0f), 1.8f);
		titleTween.TweenProperty(_titleLabel, "modulate", Colors.White, 1.8f);
	}

	private async void OnStartPressed()
	{
		if (_isTransitioning) return;

		if (string.IsNullOrWhiteSpace(_gameScenePath) || !ResourceLoader.Exists(_gameScenePath))
		{
			ShowToast($"Game scene not found: {_gameScenePath}");
			return;
		}

		_isTransitioning = true;
		await FadeOutAsync(0.25f);
		if (!IsInstanceValid(this)) return;

		Error err = GetTree().ChangeSceneToFile(_gameScenePath);
		if (err != Error.Ok)
		{
			_isTransitioning = false;
			if (_fadeOverlay != null) _fadeOverlay.Visible = false;
			ShowToast($"Failed to load scene ({err})");
		}
	}

	private void OnOptionsPressed()
	{
		OpenOverlay(_optionsOverlay, _masterVolumeSlider);
	}

	private void OnLeaderboardPressed()
	{
		OpenOverlay(_leaderboardOverlay, _leaderboardBackButton);
		_ = LoadLeaderboardAsync();
	}

	private async void OnExitPressed()
	{
		if (_isTransitioning) return;
		_isTransitioning = true;

		await FadeOutAsync(0.2f);
		if (!IsInstanceValid(this)) return;

		GetTree().Quit();
	}

	private void OpenOverlay(Control overlay, Control focusTarget)
	{
		if (overlay == null) return;

		overlay.Visible = true;
		overlay.Modulate = new Color(1f, 1f, 1f, 0f);

		Tween tween = CreateTween();
		tween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
		tween.TweenProperty(overlay, "modulate:a", 1.0f, 0.16f);

		focusTarget?.GrabFocus();
	}

	private void CloseOverlay(Control overlay, Control returnFocus)
	{
		if (overlay == null || !overlay.Visible) return;

		Tween tween = CreateTween();
		tween.SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
		tween.TweenProperty(overlay, "modulate:a", 0.0f, 0.12f);
		tween.TweenCallback(Callable.From(() =>
		{
			if (IsInstanceValid(overlay))
				overlay.Visible = false;
		}));

		returnFocus?.GrabFocus();
	}

	private async Task FadeOutAsync(float duration)
	{
		if (_fadeOverlay == null) return;

		_fadeOverlay.Visible = true;
		_fadeOverlay.Modulate = new Color(1f, 1f, 1f, 0f);

		Tween tween = CreateTween();
		tween.SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
		tween.TweenProperty(_fadeOverlay, "modulate:a", 1.0f, duration);
		await ToSignal(tween, Tween.SignalName.Finished);
	}

	private void ShowToast(string message)
	{
		if (_toastLabel == null) return;

		_toastTween?.Kill();
		_toastLabel.Text = message;
		_toastLabel.Visible = true;
		_toastLabel.Modulate = Colors.White;

		_toastTween = CreateTween();
		_toastTween.TweenInterval(2.2);
		_toastTween.TweenProperty(_toastLabel, "modulate:a", 0.0f, 0.4f);
		_toastTween.TweenCallback(Callable.From(() =>
		{
			if (IsInstanceValid(_toastLabel))
				_toastLabel.Visible = false;
		}));
	}

	private void LoadAndApplySettings()
	{
		_suppressSettingsSave = true;

		var config = new ConfigFile();
		Error loadResult = config.Load(SettingsPath);

		float volumePercent = 100.0f;
		bool muted = false;
		bool fullscreen = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
		bool vsync = DisplayServer.WindowGetVsyncMode() != DisplayServer.VSyncMode.Disabled;

		if (loadResult == Error.Ok)
		{
			volumePercent = (float)config.GetValue(SettingsSectionAudio, "master_volume", 100.0f);
			muted = (bool)config.GetValue(SettingsSectionAudio, "muted", false);
			fullscreen = (bool)config.GetValue(SettingsSectionDisplay, "fullscreen", fullscreen);
			vsync = (bool)config.GetValue(SettingsSectionDisplay, "vsync", vsync);
		}

		if (_masterVolumeSlider != null) _masterVolumeSlider.Value = Mathf.Clamp(volumePercent, 0f, 100f);
		if (_muteCheck != null) _muteCheck.ButtonPressed = muted;
		if (_fullscreenCheck != null) _fullscreenCheck.ButtonPressed = fullscreen;
		if (_vsyncCheck != null) _vsyncCheck.ButtonPressed = vsync;

		ApplyAudioSettings(volumePercent, muted);
		ApplyFullscreen(fullscreen);
		ApplyVsync(vsync);

		_suppressSettingsSave = false;
	}

	private void SaveSettings()
	{
		if (_suppressSettingsSave) return;

		var config = new ConfigFile();
		config.SetValue(SettingsSectionAudio, "master_volume", _masterVolumeSlider?.Value ?? 100.0);
		config.SetValue(SettingsSectionAudio, "muted", _muteCheck?.ButtonPressed ?? false);
		config.SetValue(SettingsSectionDisplay, "fullscreen", _fullscreenCheck?.ButtonPressed ?? false);
		config.SetValue(SettingsSectionDisplay, "vsync", _vsyncCheck?.ButtonPressed ?? true);
		config.Save(SettingsPath);
	}

	private void OnVolumeChanged(double value)
	{
		float percent = (float)value;
		bool muted = _muteCheck?.ButtonPressed ?? false;
		ApplyAudioSettings(percent, muted);
		SaveSettings();
	}

	private void OnMuteToggled(bool muted)
	{
		float percent = (float)(_masterVolumeSlider?.Value ?? 100.0);
		ApplyAudioSettings(percent, muted);
		SaveSettings();
	}

	private void OnFullscreenToggled(bool enabled)
	{
		ApplyFullscreen(enabled);
		SaveSettings();
	}

	private void OnVsyncToggled(bool enabled)
	{
		ApplyVsync(enabled);
		SaveSettings();
	}

	private void ApplyAudioSettings(float volumePercent, bool muted)
	{
		int masterBus = AudioServer.GetBusIndex("Master");
		if (masterBus >= 0)
		{
			float linear = Mathf.Clamp(volumePercent / 100.0f, 0.0f, 1.0f);
			float db = linear <= 0.001f ? -80.0f : Mathf.LinearToDb(linear);
			AudioServer.SetBusVolumeDb(masterBus, db);
			AudioServer.SetBusMute(masterBus, muted || linear <= 0.001f);
		}

		if (_volumeValueLabel != null)
		{
			_volumeValueLabel.Text = muted ? "MUTE" : $"{Mathf.RoundToInt(volumePercent)}%";
		}
	}

	private static void ApplyFullscreen(bool enabled)
	{
		DisplayServer.WindowMode target = enabled
			? DisplayServer.WindowMode.Fullscreen
			: DisplayServer.WindowMode.Windowed;

		if (DisplayServer.WindowGetMode() != target)
		{
			DisplayServer.WindowSetMode(target);
		}
	}

	private static void ApplyVsync(bool enabled)
	{
		DisplayServer.VSyncMode target = enabled
			? DisplayServer.VSyncMode.Enabled
			: DisplayServer.VSyncMode.Disabled;

		if (DisplayServer.WindowGetVsyncMode() != target)
		{
			DisplayServer.WindowSetVsyncMode(target);
		}
	}

	private async Task RefreshFooterStatusAsync()
	{
		if (_statusLabel == null) return;

		if (_api == null)
		{
			_statusLabel.Text = "Offline Mode";
			return;
		}

		bool online = await _api.Ping(2);
		if (!IsInstanceValid(this) || !IsInstanceValid(_statusLabel)) return;

		string statusPrefix = online ? "Server Online" : "Offline Mode";
		ScoreEntry best = _api.GetLocalBestScore();
		if (best != null)
		{
			_statusLabel.Text = $"{statusPrefix} • Best: {MenuUiHelpers.FormatDuration(best.SurvivalTimeInSeconds)} ({best.EnemiesKilled} kills)";
		}
		else
		{
			_statusLabel.Text = statusPrefix;
		}
	}

	private async Task LoadLeaderboardAsync()
	{
		if (_scoresList == null) return;

		ClearScoresList();
		if (_leaderboardSourceLabel != null)
			_leaderboardSourceLabel.Text = "Fetching top survivors...";

		if (_refreshScoresButton != null)
			_refreshScoresButton.Disabled = true;

		List<ScoreEntry> scores = _api != null
			? await _api.GetTop10Scores()
			: new List<ScoreEntry>();

		if (!IsInstanceValid(this) || !IsInstanceValid(_scoresList)) return;

		if (_refreshScoresButton != null)
			_refreshScoresButton.Disabled = false;

		if (_leaderboardSourceLabel != null)
		{
			_leaderboardSourceLabel.Text = ApiClient.IsServerOnline
				? "Online Ranking (Server)"
				: "Offline Local Ranking";
		}

		if (scores.Count == 0)
		{
			var emptyLabel = new Label
			{
				Text = "No runs recorded yet. Enter the arena to set a record!",
				HorizontalAlignment = HorizontalAlignment.Center,
				AutowrapMode = TextServer.AutowrapMode.WordSmart
			};
			emptyLabel.AddThemeColorOverride("font_color", new Color(0.68f, 0.72f, 0.68f, 0.85f));
			_scoresList.AddChild(emptyLabel);
			return;
		}

		for (int i = 0; i < scores.Count; i++)
		{
			_scoresList.AddChild(CreateScoreRow(i + 1, scores[i]));
		}
	}

	private void ClearScoresList()
	{
		foreach (Node child in _scoresList.GetChildren())
		{
			child.QueueFree();
		}
	}

	private static Control CreateScoreRow(int rank, ScoreEntry entry)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 10);

		var rankLabel = new Label
		{
			Text = $"#{rank}",
			CustomMinimumSize = new Vector2(36, 0)
		};
		Color rankColor = rank switch
		{
			1 => new Color(0.98f, 0.82f, 0.34f, 1f),
			2 => new Color(0.82f, 0.86f, 0.9f, 1f),
			3 => new Color(0.82f, 0.56f, 0.36f, 1f),
			_ => new Color(0.66f, 0.7f, 0.66f, 0.9f)
		};
		rankLabel.AddThemeColorOverride("font_color", rankColor);

		var nameLabel = new Label
		{
			Text = string.IsNullOrWhiteSpace(entry.Username) ? "Survivor" : entry.Username,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
		};

		var statsLabel = new Label
		{
			Text = $"{MenuUiHelpers.FormatDuration(entry.SurvivalTimeInSeconds)}  •  {entry.EnemiesKilled} kills",
			HorizontalAlignment = HorizontalAlignment.Right
		};
		statsLabel.AddThemeColorOverride("font_color", new Color(0.72f, 0.82f, 0.62f, 0.95f));

		row.AddChild(rankLabel);
		row.AddChild(nameLabel);
		row.AddChild(statsLabel);
		return row;
	}
}
