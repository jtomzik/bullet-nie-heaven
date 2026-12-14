using System.Threading.Tasks;
using BulletNieHeaven.Entities;
using Godot;

namespace RogueGame.UI;

/// <summary>
/// Kontroler menu pauzy (PauseMenu.tscn).
/// Otwierane i zamykane klawiszem Esc (akcja ui_cancel) wyłącznie za pośrednictwem GameManagera
/// (PauseGame / ResumeGame / StartNewRun / ReturnToMenu).
/// Nie otwiera się podczas wyboru ulepszenia ani na ekranie Game Over.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
	public const string GroupName = "pause_menu_ui";

	private const string SettingsPath = "user://settings.cfg";
	private const string SettingsSectionAudio = "audio";
	private const string SettingsSectionDisplay = "display";

	[ExportGroup("UI References")]
	[Export] private Control _rootControl;
	[Export] private ColorRect _dimBackdrop;
	[Export] private PanelContainer _menuPanel;
	[Export] private Label _runStatsLabel;
	[Export] private Button _resumeButton;
	[Export] private Button _optionsButton;
	[Export] private Button _restartButton;
	[Export] private Button _mainMenuButton;
	[Export] private ColorRect _fadeOverlay;

	[ExportGroup("Options Overlay")]
	[Export] private Control _optionsOverlay;
	[Export] private HSlider _masterVolumeSlider;
	[Export] private Label _volumeValueLabel;
	[Export] private CheckButton _muteCheck;
	[Export] private CheckButton _fullscreenCheck;
	[Export] private CheckButton _vsyncCheck;
	[Export] private Button _optionsBackButton;

	private Tween _visibilityTween;
	private Tween _optionsTween;
	private bool _isMenuOpen;
	private bool _isTransitioning;
	private bool _isStandalonePreview;
	private bool _suppressSettingsSave;

	public override void _Ready()
	{
		AddToGroup(GroupName);
		ProcessMode = ProcessModeEnum.Always;

		ResolveNodeReferences();
		WireSignals();
		LoadAndApplySettings();

		if (GameManager.Instance != null)
		{
			GameManager.Instance.StateChanged += OnGameStateChanged;
		}

		_isStandalonePreview = GetTree().CurrentScene == this;
		if (_isStandalonePreview)
		{
			ShowPauseMenu();
		}
		else if (GameManager.Instance?.State == GameState.MenuPaused)
		{
			ShowPauseMenu();
		}
		else
		{
			Visible = false;
		}
	}

	public override void _ExitTree()
	{
		if (GameManager.Instance != null)
		{
			GameManager.Instance.StateChanged -= OnGameStateChanged;
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("ui_cancel")) return;

		if (_isTransitioning)
		{
			GetViewport().SetInputAsHandled();
			return;
		}

		if (_optionsOverlay != null && _optionsOverlay.Visible)
		{
			CloseOptionsOverlay();
			GetViewport().SetInputAsHandled();
			return;
		}

		if (_isStandalonePreview)
		{
			if (_isMenuOpen) HidePauseMenu();
			else ShowPauseMenu();
			GetViewport().SetInputAsHandled();
			return;
		}

		GameManager gm = GameManager.Instance;
		if (gm == null) return;

		if (gm.State == GameState.MenuPaused)
		{
			if (gm.ResumeGame())
			{
				GetViewport().SetInputAsHandled();
			}
		}
		else if (gm.State == GameState.Playing && !IsBlockingOverlayOpen())
		{
			if (gm.PauseGame())
			{
				GetViewport().SetInputAsHandled();
			}
		}
	}

	private void OnGameStateChanged(GameState newState)
	{
		if (_isTransitioning) return;

		if (newState == GameState.MenuPaused)
		{
			ShowPauseMenu();
		}
		else if (_isMenuOpen || Visible)
		{
			HidePauseMenu();
		}
	}

	private void ResolveNodeReferences()
	{
		_rootControl ??= GetNodeOrNull<Control>("RootControl");
		_dimBackdrop ??= GetNodeOrNull<ColorRect>("RootControl/DimBackdrop");
		_menuPanel ??= GetNodeOrNull<PanelContainer>("RootControl/CenterContainer/MainVBox/MenuPanel");
		_runStatsLabel ??= GetNodeOrNull<Label>("RootControl/CenterContainer/MainVBox/MenuPanel/MenuContainer/RunStatsLabel");
		_resumeButton ??= GetNodeOrNull<Button>("RootControl/CenterContainer/MainVBox/MenuPanel/MenuContainer/ButtonResume");
		_optionsButton ??= GetNodeOrNull<Button>("RootControl/CenterContainer/MainVBox/MenuPanel/MenuContainer/ButtonOptions");
		_restartButton ??= GetNodeOrNull<Button>("RootControl/CenterContainer/MainVBox/MenuPanel/MenuContainer/ButtonRestart");
		_mainMenuButton ??= GetNodeOrNull<Button>("RootControl/CenterContainer/MainVBox/MenuPanel/MenuContainer/ButtonMainMenu");
		_fadeOverlay ??= GetNodeOrNull<ColorRect>("RootControl/FadeOverlay");

		_optionsOverlay ??= GetNodeOrNull<Control>("RootControl/OptionsOverlay");
		_masterVolumeSlider ??= GetNodeOrNull<HSlider>("RootControl/OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/VolumeRow/MasterVolumeSlider");
		_volumeValueLabel ??= GetNodeOrNull<Label>("RootControl/OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/VolumeRow/VolumeValueLabel");
		_muteCheck ??= GetNodeOrNull<CheckButton>("RootControl/OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/MuteCheck");
		_fullscreenCheck ??= GetNodeOrNull<CheckButton>("RootControl/OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/FullscreenCheck");
		_vsyncCheck ??= GetNodeOrNull<CheckButton>("RootControl/OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/VsyncCheck");
		_optionsBackButton ??= GetNodeOrNull<Button>("RootControl/OptionsOverlay/OptionsCenter/OptionsPanel/OptionsVBox/ButtonOptionsBack");
	}

	private void WireSignals()
	{
		if (_resumeButton != null) _resumeButton.Pressed += OnResumePressed;
		if (_optionsButton != null) _optionsButton.Pressed += OnOptionsPressed;
		if (_restartButton != null) _restartButton.Pressed += OnRestartPressed;
		if (_mainMenuButton != null) _mainMenuButton.Pressed += OnMainMenuPressed;
		if (_optionsBackButton != null) _optionsBackButton.Pressed += CloseOptionsOverlay;

		if (_masterVolumeSlider != null) _masterVolumeSlider.ValueChanged += OnVolumeChanged;
		if (_muteCheck != null) _muteCheck.Toggled += OnMuteToggled;
		if (_fullscreenCheck != null) _fullscreenCheck.Toggled += OnFullscreenToggled;
		if (_vsyncCheck != null) _vsyncCheck.Toggled += OnVsyncToggled;

		foreach (Button button in new[] { _resumeButton, _optionsButton, _restartButton, _mainMenuButton, _optionsBackButton })
		{
			MenuUiHelpers.AttachButtonScalePolish(button, processWhilePaused: true);
		}
	}

	private void ShowPauseMenu()
	{
		_isMenuOpen = true;
		_visibilityTween?.Kill();
		_optionsTween?.Kill();

		if (_optionsOverlay != null)
		{
			_optionsOverlay.Visible = false;
			_optionsOverlay.Modulate = Colors.White;
		}

		if (_fadeOverlay != null)
		{
			_fadeOverlay.Visible = false;
		}

		if (_dimBackdrop != null)
		{
			_dimBackdrop.MouseFilter = Control.MouseFilterEnum.Stop;
		}

		SetMenuButtonsDisabled(false);
		UpdateRunStatsDisplay();
		LoadAndApplySettings();

		Visible = true;
		PlayShowAnimation();
		_resumeButton?.GrabFocus();
	}

	private void HidePauseMenu()
	{
		if (!_isMenuOpen && !Visible) return;

		_isMenuOpen = false;
		_visibilityTween?.Kill();
		_optionsTween?.Kill();

		if (_optionsOverlay != null)
		{
			_optionsOverlay.Visible = false;
		}

		if (_dimBackdrop != null)
		{
			_dimBackdrop.MouseFilter = Control.MouseFilterEnum.Ignore;
		}

		if (_rootControl == null)
		{
			Visible = false;
			return;
		}

		_visibilityTween = CreateTween();
		_visibilityTween.SetPauseMode(Tween.TweenPauseMode.Process);
		_visibilityTween.SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
		_visibilityTween.TweenProperty(_rootControl, "modulate:a", 0.0f, 0.12f);
		_visibilityTween.TweenCallback(Callable.From(() =>
		{
			if (!IsInstanceValid(this) || _isMenuOpen) return;
			Visible = false;
			_rootControl.Modulate = Colors.White;
		}));
	}

	private void PlayShowAnimation()
	{
		if (_rootControl != null)
		{
			_rootControl.Modulate = new Color(1f, 1f, 1f, 0f);
			_visibilityTween = CreateTween();
			_visibilityTween.SetPauseMode(Tween.TweenPauseMode.Process);
			_visibilityTween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
			_visibilityTween.TweenProperty(_rootControl, "modulate:a", 1.0f, 0.18f);
		}

		if (_menuPanel != null)
		{
			_menuPanel.PivotOffset = _menuPanel.Size * 0.5f;
			_menuPanel.Scale = new Vector2(0.94f, 0.94f);
			Tween panelTween = CreateTween();
			panelTween.SetPauseMode(Tween.TweenPauseMode.Process);
			panelTween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
			panelTween.TweenProperty(_menuPanel, "scale", Vector2.One, 0.22f);
		}
	}

	private void UpdateRunStatsDisplay()
	{
		if (_runStatsLabel == null) return;

		GameManager gm = GameManager.Instance;
		if (gm == null)
		{
			_runStatsLabel.Text = "Time 00:00  •  0 Kills  •  Lv. 1";
			return;
		}

		string duration = MenuUiHelpers.FormatDuration(Mathf.FloorToInt(gm.SurvivalTime));
		_runStatsLabel.Text = $"Time {duration}  •  {gm.Kills} Kills  •  Lv. {gm.Level}";
	}

	private void OnResumePressed()
	{
		if (_isTransitioning) return;

		if (_isStandalonePreview && GameManager.Instance == null)
		{
			HidePauseMenu();
			return;
		}

		GameManager.Instance?.ResumeGame();
	}

	private void OnOptionsPressed()
	{
		if (_isTransitioning || _optionsOverlay == null) return;

		LoadAndApplySettings();
		_optionsTween?.Kill();
		_optionsOverlay.Visible = true;
		_optionsOverlay.Modulate = new Color(1f, 1f, 1f, 0f);

		_optionsTween = CreateTween();
		_optionsTween.SetPauseMode(Tween.TweenPauseMode.Process);
		_optionsTween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
		_optionsTween.TweenProperty(_optionsOverlay, "modulate:a", 1.0f, 0.16f);

		_masterVolumeSlider?.GrabFocus();
	}

	private void CloseOptionsOverlay()
	{
		if (_optionsOverlay == null || !_optionsOverlay.Visible) return;

		_optionsTween?.Kill();
		_optionsTween = CreateTween();
		_optionsTween.SetPauseMode(Tween.TweenPauseMode.Process);
		_optionsTween.SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
		_optionsTween.TweenProperty(_optionsOverlay, "modulate:a", 0.0f, 0.12f);
		_optionsTween.TweenCallback(Callable.From(() =>
		{
			if (IsInstanceValid(_optionsOverlay))
			{
				_optionsOverlay.Visible = false;
			}
		}));

		_optionsButton?.GrabFocus();
	}

	private async void OnRestartPressed()
	{
		if (_isTransitioning) return;
		if (GameManager.Instance == null && !_isStandalonePreview) return;

		_isTransitioning = true;
		SetMenuButtonsDisabled(true);

		await FadeOutAsync(0.2f);
		if (!IsInstanceValid(this)) return;

		if (GameManager.Instance != null)
		{
			GameManager.Instance.StartNewRun();
			return;
		}

		GetTree().ReloadCurrentScene();
	}

	private async void OnMainMenuPressed()
	{
		if (_isTransitioning) return;
		if (GameManager.Instance == null && !_isStandalonePreview) return;

		_isTransitioning = true;
		SetMenuButtonsDisabled(true);

		await FadeOutAsync(0.22f);
		if (!IsInstanceValid(this)) return;

		if (GameManager.Instance != null)
		{
			GameManager.Instance.ReturnToMenu();
			return;
		}

		const string fallbackMenu = "res://scenes/UI/MainMenu.tscn";
		if (ResourceLoader.Exists(fallbackMenu))
		{
			GetTree().ChangeSceneToFile(fallbackMenu);
		}
	}

	private async Task FadeOutAsync(float duration)
	{
		if (_fadeOverlay == null) return;

		_fadeOverlay.Visible = true;
		_fadeOverlay.Modulate = new Color(1f, 1f, 1f, 0f);

		Tween tween = CreateTween();
		tween.SetPauseMode(Tween.TweenPauseMode.Process);
		tween.SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
		tween.TweenProperty(_fadeOverlay, "modulate:a", 1.0f, duration);
		await ToSignal(tween, Tween.SignalName.Finished);
	}

	private void SetMenuButtonsDisabled(bool disabled)
	{
		foreach (Button button in new[] { _resumeButton, _optionsButton, _restartButton, _mainMenuButton })
		{
			if (button != null)
			{
				button.Disabled = disabled;
			}
		}
	}

	private bool IsBlockingOverlayOpen()
	{
		return IsAnyVisibleInGroup(LevelUpPopup.GroupName) || IsAnyVisibleInGroup(GameOver.GroupName);
	}

	private bool IsAnyVisibleInGroup(string groupName)
	{
		foreach (Node node in GetTree().GetNodesInGroup(groupName))
		{
			if (node is CanvasLayer layer && layer.Visible) return true;
			if (node is Control control && control.Visible) return true;
		}
		return false;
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
		ApplyAudioSettings((float)value, _muteCheck?.ButtonPressed ?? false);
		SaveSettings();
	}

	private void OnMuteToggled(bool muted)
	{
		ApplyAudioSettings((float)(_masterVolumeSlider?.Value ?? 100.0), muted);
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
}
