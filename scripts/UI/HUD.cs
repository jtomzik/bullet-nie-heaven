using Godot;
using System;
using BulletNieHeaven.Entities;
using BulletNieHeaven.Entities.Upgrades;

namespace RogueGame.UI;

/// <summary>
/// Kontroler interfejsu użytkownika (HUD) podczas rozgrywki.
/// Wyświetla pasek zdrowia gracza, licznik czasu oraz reaguje na zdarzenia z GameEvents.
/// </summary>
public partial class HUD : CanvasLayer
{
	[ExportGroup("UI References")]
	[Export] private TextureProgressBar _healthBar;
	[Export] private Label _healthLabel;
	[Export] private Label _timerLabel;

	[ExportGroup("Settings")]
	[Export] private float _maxHealth = 100f;
	[Export] private float _currentHealth = 100f;
	[Export(PropertyHint.File, "*.tscn")] private string _gameOverScenePath = "res://scenes/UI/GameOver.tscn";
	[Export(PropertyHint.File, "*.tscn")] private string _levelUpScenePath = "res://scenes/UI/LevelUpPopup.tscn";

	private float _elapsedTime = 0f;
	private int _enemiesKilled = 0;
	private bool _isGameOver = false;

	public override void _Ready()
	{
		_healthBar ??= GetNodeOrNull<TextureProgressBar>("HUD/MarginContainer/TopBarContainer/HealthContainer/HealthBar");
		_healthLabel ??= GetNodeOrNull<Label>("HUD/MarginContainer/TopBarContainer/HealthContainer/HealthLabel");
		_timerLabel ??= GetNodeOrNull<Label>("HUD/MarginContainer/TopBarContainer/TimerContainer/TimerLabel");

		// Subskrypcja na globalne zdarzenia rozgrywki
		GameEvents.OnPlayerHealthChanged += OnPlayerHealthChanged;
		GameEvents.OnEnemyDied += OnEnemyDied;
		GameEvents.OnPlayerDied += OnPlayerDied;
		GameEvents.OnRunEnded += OnRunEnded;
		GameEvents.OnPlayerLeveledUp += OnPlayerLeveledUp;

		// Synchronizacja początkowego stanu HP, jeśli Player wykonał _Ready() przed HUD
		if (GetTree().GetFirstNodeInGroup("player") is BulletNieHeaven.Player player && player.Health != null)
		{
			_maxHealth = player.Health.MaxHealth;
			_currentHealth = Mathf.Clamp(player.Health.CurrentHealth, 0f, _maxHealth);
		}

		// Inicjalizacja paska zdrowia i tekstu
		if (_healthBar != null)
		{
			_healthBar.MaxValue = _maxHealth;
			_healthBar.Value = _currentHealth;
		}
		UpdateHealthText();
	}

	public override void _ExitTree()
	{
		// Odpięcie subskrypcji przy usuwaniu węzła, zapobiega wyciekom pamięci
		GameEvents.OnPlayerHealthChanged -= OnPlayerHealthChanged;
		GameEvents.OnEnemyDied -= OnEnemyDied;
		GameEvents.OnPlayerDied -= OnPlayerDied;
		GameEvents.OnRunEnded -= OnRunEnded;
		GameEvents.OnPlayerLeveledUp -= OnPlayerLeveledUp;
	}

	private void OnPlayerHealthChanged(float currentHealth, float maxHealth)
	{
		_maxHealth = maxHealth;
		UpdateHealth(currentHealth);
	}

	private void OnEnemyDied(Vector2 _)
	{
		if (!_isGameOver)
		{
			_enemiesKilled++;
		}
	}

	private void OnPlayerDied()
	{
		// Jeśli GameManager jest aktywny, poczekamy na oficjalny OnRunEnded(RunResult).
		if (GameManager.Instance != null) return;

		OpenGameOver(_elapsedTime, _enemiesKilled, saveScore: true);
	}

	private void OnRunEnded(RunResult result)
	{
		if (result == null) return;
		OpenGameOver(result.SurvivalTime, result.Kills, saveScore: false);
	}

	private void OpenGameOver(float survivalTime, int kills, bool saveScore)
	{
		if (_isGameOver) return;
		_isGameOver = true;

		if (GetTree().GetFirstNodeInGroup(GameOver.GroupName) != null)
		{
			return;
		}

		GameOver gameOver = InstantiateOverlay<GameOver>(_gameOverScenePath);
		gameOver?.ShowGameOver(survivalTime, kills, saveScore);
	}

	private void OnPlayerLeveledUp(int newLevel, UpgradeDefinition[] options)
	{
		if (_isGameOver) return;

		if (GetTree().GetFirstNodeInGroup(LevelUpPopup.GroupName) != null)
		{
			return;
		}

		LevelUpPopup popup = InstantiateOverlay<LevelUpPopup>(_levelUpScenePath);
		popup?.ShowLevelUp(newLevel, options);
	}

	private T InstantiateOverlay<T>(string scenePath) where T : Node
	{
		if (string.IsNullOrWhiteSpace(scenePath) || !ResourceLoader.Exists(scenePath))
		{
			return null;
		}

		PackedScene packed = GD.Load<PackedScene>(scenePath);
		if (packed?.Instantiate() is not T instance)
		{
			return null;
		}

		Node targetParent = GetTree().CurrentScene ?? GetParent();
		targetParent?.AddChild(instance);
		return instance;
	}

	public override void _Process(double delta)
	{
		if (_isGameOver) return;

		// Aktualizacja timera
		_elapsedTime += (float)delta;
		UpdateTimerDisplay(_elapsedTime);
	}

	private void UpdateTimerDisplay(float totalSeconds)
	{
		if (_timerLabel == null) return;

		int minutes = Mathf.FloorToInt(totalSeconds / 60f);
		int seconds = Mathf.FloorToInt(totalSeconds % 60f);

		_timerLabel.Text = $"Czas: {minutes:D2}:{seconds:D2}";
	}

	public void UpdateHealth(float newHealth)
	{
		_currentHealth = Mathf.Clamp(newHealth, 0f, _maxHealth);
		if (_healthBar != null)
		{
			_healthBar.MaxValue = _maxHealth;
			_healthBar.Value = _currentHealth;
		}
		UpdateHealthText();
	}

	private void UpdateHealthText()
	{
		if (_healthLabel != null)
		{
			_healthLabel.Text = $"HP: {Mathf.RoundToInt(_currentHealth)}/{Mathf.RoundToInt(_maxHealth)}";
		}
	}
}
