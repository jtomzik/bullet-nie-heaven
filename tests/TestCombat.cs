using Godot;
using BulletNieHeaven.Entities;
using BulletNieHeaven.Entities.Upgrades;

namespace BulletNieHeaven.Tests;

/// <summary>
/// Kontroler sceny testowej walki (tests/test_combat.tscn).
/// HUD (GameUI) od SCRUM-66 sam subskrybuje GameEvents.OnPlayerHealthChanged,
/// więc kontroler tylko loguje zdarzenia mechaniki, nie dublując aktualizacji UI.
/// Od sprintu 4 zastępuje też okno wyboru ulepszeń (robi je Kiril w SCRUM-82):
/// po awansie klawisze 1/2/3 wybierają ulepszenie, a z AutoPickUpgrade wybór dzieje się sam.
/// </summary>
public partial class TestCombat : Node2D
{
	/// <summary>
	/// Czy po awansie automatycznie wybrać pierwsze ulepszenie (do testów bez klawiatury).
	/// </summary>
	[Export]
	public bool AutoPickUpgrade { get; set; } = false;

	/// <summary>
	/// Po ilu sekundach (czasu rzeczywistego) nastąpi automatyczny wybór.
	/// </summary>
	[Export]
	public float AutoPickDelay { get; set; } = 1.0f;

	private UpgradeDefinition[] _pendingOptions;
	private float _autoPickTimer;
	private Label _xpLabel;

	public override void _Ready()
	{
		// Kontroler działa także podczas pauzy na wybór ulepszenia.
		ProcessMode = ProcessModeEnum.Always;
		_xpLabel = GetNodeOrNull<Label>("Instructions/XpLabel");

		GameEvents.OnPlayerHealthChanged += OnPlayerHealthChanged;
		GameEvents.OnPlayerDied += OnPlayerDied;
		GameEvents.OnEnemyDied += OnEnemyDied;
		GameEvents.OnXpChanged += OnXpChanged;
		GameEvents.OnPlayerLeveledUp += OnPlayerLeveledUp;
		GameEvents.OnRunEnded += OnRunEnded;
	}

	public override void _ExitTree()
	{
		GameEvents.OnPlayerHealthChanged -= OnPlayerHealthChanged;
		GameEvents.OnPlayerDied -= OnPlayerDied;
		GameEvents.OnEnemyDied -= OnEnemyDied;
		GameEvents.OnXpChanged -= OnXpChanged;
		GameEvents.OnPlayerLeveledUp -= OnPlayerLeveledUp;
		GameEvents.OnRunEnded -= OnRunEnded;
	}

	public override void _Process(double delta)
	{
		if (_pendingOptions == null || !AutoPickUpgrade)
		{
			return;
		}

		_autoPickTimer -= (float)delta;
		if (_autoPickTimer <= 0.0f)
		{
			PickOption(0);
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (_pendingOptions == null || @event is not InputEventKey { Pressed: true, Echo: false } key)
		{
			return;
		}

		int index = key.Keycode switch
		{
			Key.Key1 => 0,
			Key.Key2 => 1,
			Key.Key3 => 2,
			_ => -1,
		};

		if (index >= 0)
		{
			PickOption(index);
		}
	}

	private void PickOption(int index)
	{
		if (_pendingOptions == null || index >= _pendingOptions.Length)
		{
			return;
		}

		UpgradeDefinition chosen = _pendingOptions[index];
		_pendingOptions = null;
		GD.Print($"[TestCombat] Wybrano ulepszenie: {chosen}");
		GameEvents.EmitUpgradeChosen(chosen.Id);
	}

	private void OnPlayerHealthChanged(float currentHealth, float maxHealth)
	{
		GD.Print($"[TestCombat] Zdarzenie HP gracza: {currentHealth}/{maxHealth}");
	}

	private void OnPlayerDied()
	{
		GD.Print("[TestCombat] Zdarzenie: gracz zginął");
	}

	private void OnEnemyDied(Vector2 position)
	{
		GD.Print($"[TestCombat] Zdarzenie: wróg pokonany przy {position.Round()}");
	}

	private void OnXpChanged(int currentXp, int requiredXp, int level)
	{
		GD.Print($"[TestCombat] Zdarzenie XP: {currentXp}/{requiredXp}, poziom {level}");
		if (_xpLabel != null)
		{
			_xpLabel.Text = $"Poziom {level}   XP {currentXp}/{requiredXp}";
		}
	}

	private void OnPlayerLeveledUp(int newLevel, UpgradeDefinition[] options)
	{
		_pendingOptions = options;
		_autoPickTimer = AutoPickDelay;

		GD.Print($"[TestCombat] Zdarzenie: awans na poziom {newLevel}, pauza={GetTree().Paused}. Wybierz 1/2/3:");
		for (int i = 0; i < options.Length; i++)
		{
			GD.Print($"[TestCombat]   {i + 1}. {options[i].Name}: {options[i].Description} ({options[i].IconPath})");
		}

		if (_xpLabel != null)
		{
			_xpLabel.Text = $"AWANS na poziom {newLevel}! Wybierz: " +
							string.Join("  ", System.Linq.Enumerable.Select(options, (o, i) => $"[{i + 1}] {o.Name}"));
		}
	}

	private void OnRunEnded(RunResult result)
	{
		GD.Print($"[TestCombat] Zdarzenie: koniec podejścia {result}");
	}
}
