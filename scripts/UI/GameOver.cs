using System;
using System.Threading.Tasks;
using BulletNieHeaven.Entities;
using Godot;

namespace RogueGame.UI;

/// <summary>
/// Kontroler ekranu przegranej (GameOver.tscn).
/// Może działać jako nakładka reagująca na GameEvents.OnPlayerDied, być wywołany z HUD,
/// lub uruchamiany samodzielnie w edytorze do podglądu.
/// </summary>
public partial class GameOver : CanvasLayer
{
	public const string GroupName = "game_over_ui";

	[ExportGroup("Navigation")]
	[Export(PropertyHint.File, "*.tscn")]
	private string _mainMenuScenePath = "res://scenes/UI/MainMenu.tscn";

	[Export(PropertyHint.File, "*.tscn")]
	private string _fallbackGameScenePath = "res://scenes/main.tscn";

	[Export] private bool _pauseGameOnShow = true;

	[ExportGroup("UI References")]
	[Export] private Control _rootControl;
	[Export] private PanelContainer _summaryPanel;
	[Export] private Label _titleLabel;
	[Export] private Label _survivalTimeValue;
	[Export] private Label _killsValue;
	[Export] private Label _bestScoreValue;
	[Export] private Label _saveStatusLabel;
	[Export] private Button _restartButton;
	[Export] private Button _mainMenuButton;
	[Export] private Button _exitButton;

	private ApiClient _api;
	private float _trackedSurvivalTime;
	private int _trackedKills;
	private bool _isShown;
	private bool _isTransitioning;
	private bool _didPauseTree;
	private bool _isStandalonePreview;

	public override void _Ready()
	{
		AddToGroup(GroupName);
		ProcessMode = ProcessModeEnum.Always;

		ResolveNodeReferences();
		_api = GetNodeOrNull<ApiClient>("/root/ApiClient");
		WireSignals();

		GameEvents.OnEnemyDied += OnEnemyDied;
		GameEvents.OnPlayerDied += OnPlayerDied;
		GameEvents.OnRunEnded += OnRunEnded;

		_isStandalonePreview = GetTree().CurrentScene == this;
		if (_isStandalonePreview)
		{
			ShowGameOver(0f, 0, saveScore: false);
		}
		else
		{
			Visible = false;
		}
	}

	public override void _Process(double delta)
	{
		if (!_isShown && !_isStandalonePreview && !GetTree().Paused)
		{
			_trackedSurvivalTime += (float)delta;
		}
	}

	public override void _ExitTree()
	{
		GameEvents.OnEnemyDied -= OnEnemyDied;
		GameEvents.OnPlayerDied -= OnPlayerDied;
		GameEvents.OnRunEnded -= OnRunEnded;

		if (_didPauseTree && IsInsideTree())
		{
			GetTree().Paused = false;
			_didPauseTree = false;
		}
	}

	/// <summary>
	/// Wyświetla ekran przegranej wraz z podsumowaniem podejścia.
	/// </summary>
	public void ShowGameOver(float survivalSeconds = -1f, int enemiesKilled = -1, bool saveScore = true)
	{
		if (_isShown) return;
		_isShown = true;

		float finalTime = survivalSeconds >= 0f ? survivalSeconds : _trackedSurvivalTime;
		int finalKills = enemiesKilled >= 0 ? enemiesKilled : _trackedKills;

		UpdateStatsDisplay(finalTime, finalKills);

		if (_pauseGameOnShow && !_isStandalonePreview && !GetTree().Paused)
		{
			GetTree().Paused = true;
			_didPauseTree = true;
		}

		Visible = true;
		PlayShowAnimation();
		_restartButton?.GrabFocus();

		if (saveScore && _api != null && (finalTime > 0f || finalKills > 0))
		{
			_ = SubmitRunScoreAsync(Mathf.RoundToInt(finalTime), finalKills);
		}
		else if (_saveStatusLabel != null)
		{
			_saveStatusLabel.Text = _isStandalonePreview ? "Preview mode" : "Score recorded";
		}
	}

	private void ResolveNodeReferences()
	{
		_rootControl ??= GetNodeOrNull<Control>("RootControl");
		_summaryPanel ??= GetNodeOrNull<PanelContainer>("RootControl/CenterContainer/MainVBox/SummaryPanel");
		_titleLabel ??= GetNodeOrNull<Label>("RootControl/CenterContainer/MainVBox/HeaderBlock/Title");
		_survivalTimeValue ??= GetNodeOrNull<Label>("RootControl/CenterContainer/MainVBox/SummaryPanel/ContentVBox/StatsGrid/TimeRow/SurvivalTimeValue");
		_killsValue ??= GetNodeOrNull<Label>("RootControl/CenterContainer/MainVBox/SummaryPanel/ContentVBox/StatsGrid/KillsRow/KillsValue");
		_bestScoreValue ??= GetNodeOrNull<Label>("RootControl/CenterContainer/MainVBox/SummaryPanel/ContentVBox/StatsGrid/BestRow/BestScoreValue");
		_saveStatusLabel ??= GetNodeOrNull<Label>("RootControl/CenterContainer/MainVBox/SummaryPanel/ContentVBox/SaveStatusLabel");
		_restartButton ??= GetNodeOrNull<Button>("RootControl/CenterContainer/MainVBox/SummaryPanel/ContentVBox/ButtonsVBox/ButtonRestart");
		_mainMenuButton ??= GetNodeOrNull<Button>("RootControl/CenterContainer/MainVBox/SummaryPanel/ContentVBox/ButtonsVBox/ButtonMainMenu");
		_exitButton ??= GetNodeOrNull<Button>("RootControl/CenterContainer/MainVBox/SummaryPanel/ContentVBox/ButtonsVBox/ButtonExit");
	}

	private void WireSignals()
	{
		if (_restartButton != null) _restartButton.Pressed += OnRestartPressed;
		if (_mainMenuButton != null) _mainMenuButton.Pressed += OnMainMenuPressed;
		if (_exitButton != null) _exitButton.Pressed += OnExitPressed;

		foreach (Button button in new[] { _restartButton, _mainMenuButton, _exitButton })
		{
			MenuUiHelpers.AttachButtonScalePolish(button, processWhilePaused: true);
		}
	}

	private void PlayShowAnimation()
	{
		if (_rootControl != null)
		{
			_rootControl.Modulate = new Color(1f, 1f, 1f, 0f);
			Tween fadeTween = CreateTween();
			fadeTween.SetPauseMode(Tween.TweenPauseMode.Process);
			fadeTween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
			fadeTween.TweenProperty(_rootControl, "modulate:a", 1.0f, 0.35f);
		}

		if (_summaryPanel != null)
		{
			_summaryPanel.PivotOffset = _summaryPanel.Size * 0.5f;
			_summaryPanel.Scale = new Vector2(0.94f, 0.94f);
			Tween panelTween = CreateTween();
			panelTween.SetPauseMode(Tween.TweenPauseMode.Process);
			panelTween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
			panelTween.TweenProperty(_summaryPanel, "scale", Vector2.One, 0.3f);
		}
	}

	private void OnEnemyDied(Vector2 _)
	{
		if (!_isShown)
		{
			_trackedKills++;
		}
	}

	private void OnPlayerDied()
	{
		if (GameManager.Instance != null) return;
		ShowGameOver(_trackedSurvivalTime, _trackedKills, saveScore: true);
	}

	private void OnRunEnded(RunResult result)
	{
		if (result == null) return;
		ShowGameOver(result.SurvivalTime, result.Kills, saveScore: false);
	}

	private void UpdateStatsDisplay(float survivalSeconds, int enemiesKilled)
	{
		if (_survivalTimeValue != null)
			_survivalTimeValue.Text = MenuUiHelpers.FormatDuration(Mathf.RoundToInt(survivalSeconds));

		if (_killsValue != null)
			_killsValue.Text = enemiesKilled.ToString();

		RefreshBestScoreLabel();
	}

	private void RefreshBestScoreLabel()
	{
		if (_bestScoreValue == null) return;

		ScoreEntry best = _api?.GetLocalBestScore();
		_bestScoreValue.Text = best != null
			? $"{MenuUiHelpers.FormatDuration(best.SurvivalTimeInSeconds)} ({best.EnemiesKilled} kills)"
			: "--:--";
	}

	private async Task SubmitRunScoreAsync(int survivalSeconds, int enemiesKilled)
	{
		if (_saveStatusLabel != null)
			_saveStatusLabel.Text = "Saving score...";

		bool uploaded = await _api.SubmitScore(survivalSeconds, enemiesKilled);
		if (!IsInstanceValid(this)) return;

		RefreshBestScoreLabel();

		if (_saveStatusLabel != null)
		{
			_saveStatusLabel.Text = uploaded
				? "Score uploaded to leaderboard!"
				: "Score saved locally";
		}
	}

	private async void OnRestartPressed()
	{
		if (_isTransitioning) return;
		_isTransitioning = true;

		await FadeOutRootAsync(0.2f);
		if (!IsInstanceValid(this)) return;

		UnpauseTreeIfNeeded();

		if (_isStandalonePreview)
		{
			if (ResourceLoader.Exists(_fallbackGameScenePath))
			{
				GetTree().ChangeSceneToFile(_fallbackGameScenePath);
			}
			else
			{
				GetTree().ReloadCurrentScene();
			}
			return;
		}

		GetTree().ReloadCurrentScene();
	}

	private async void OnMainMenuPressed()
	{
		if (_isTransitioning) return;

		if (string.IsNullOrWhiteSpace(_mainMenuScenePath) || !ResourceLoader.Exists(_mainMenuScenePath))
		{
			if (_saveStatusLabel != null)
				_saveStatusLabel.Text = $"Main menu scene not found: {_mainMenuScenePath}";
			return;
		}

		_isTransitioning = true;
		await FadeOutRootAsync(0.22f);
		if (!IsInstanceValid(this)) return;

		UnpauseTreeIfNeeded();
		Error err = GetTree().ChangeSceneToFile(_mainMenuScenePath);
		if (err != Error.Ok)
		{
			_isTransitioning = false;
			if (_rootControl != null) _rootControl.Modulate = Colors.White;
			if (_saveStatusLabel != null) _saveStatusLabel.Text = $"Failed to open Main Menu ({err})";
		}
	}

	private async void OnExitPressed()
	{
		if (_isTransitioning) return;
		_isTransitioning = true;

		await FadeOutRootAsync(0.18f);
		if (!IsInstanceValid(this)) return;

		UnpauseTreeIfNeeded();
		GetTree().Quit();
	}

	private async Task FadeOutRootAsync(float duration)
	{
		if (_rootControl == null) return;

		Tween tween = CreateTween();
		tween.SetPauseMode(Tween.TweenPauseMode.Process);
		tween.SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
		tween.TweenProperty(_rootControl, "modulate:a", 0.0f, duration);
		await ToSignal(tween, Tween.SignalName.Finished);
	}

	private void UnpauseTreeIfNeeded()
	{
		if (_didPauseTree)
		{
			GetTree().Paused = false;
			_didPauseTree = false;
		}
	}
}
