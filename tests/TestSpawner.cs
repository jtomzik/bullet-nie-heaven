using System.Linq;
using Godot;
using BulletNieHeaven.Entities;
using BulletNieHeaven.Entities.Upgrades;

namespace BulletNieHeaven.Tests;

/// <summary>
/// Kontroler sceny testowej spawnera fal (tests/test_spawner.tscn, SCRUM-36).
/// Wypisuje tabelę skalowania trudności, pokazuje stan spawnera na ekranie
/// i pozwala przeskoczyć o minutę gry klawiszem T.
/// Od sprintu 4 pokazuje też XP i awans: klawisze 1/2/3 wybierają ulepszenie
/// (zastępują okno Kirila z SCRUM-82), a po śmierci R uruchamia scenę od nowa.
/// </summary>
public partial class TestSpawner : Node2D
{
	/// <summary>
	/// Ile minut gry przeskoczyć na starcie (do szybkiego sprawdzenia późniejszych fal).
	/// </summary>
	[Export]
	public int SkipMinutesOnStart { get; set; } = 0;

	private EnemySpawner _spawner;
	private Label _statusLabel;
	private int _kills;
	private Label _xpLabel;
	private UpgradeDefinition[] _pendingOptions;
	private bool _runEnded;

	public override void _Ready()
	{
		_spawner = GetNodeOrNull<EnemySpawner>("EnemySpawner");
		_statusLabel = GetNodeOrNull<Label>("Instructions/StatusLabel");
		_xpLabel = GetNodeOrNull<Label>("Instructions/XpLabel");

		// Kontroler musi reagować na klawisze także podczas pauzy (wybór ulepszenia, koniec gry).
		ProcessMode = ProcessModeEnum.Always;
		GameEvents.OnXpChanged += OnXpChanged;
		GameEvents.OnPlayerLeveledUp += OnPlayerLeveledUp;
		GameEvents.OnRunEnded += OnRunEnded;

		if (_spawner == null)
		{
			GD.PrintErr("[TestSpawner] Brak węzła EnemySpawner w scenie!");
			return;
		}

		GD.Print("[TestSpawner] Tabela skalowania trudności (minuta: wrogów w fali, mnożnik HP, odstęp fal):");
		for (int minute = 0; minute <= 10; minute++)
		{
			GD.Print($"[TestSpawner]   min {minute,2}: {_spawner.GetEnemiesPerWave(minute),2} wrogów, " +
					 $"HP x{_spawner.GetHealthMultiplier(minute):0.00}, co {_spawner.GetSpawnInterval(minute):0.00}s");
		}

		_spawner.AdvanceTime(SkipMinutesOnStart * 60.0f);
		_spawner.WaveSpawned += OnWaveSpawned;
		GameEvents.OnEnemyDied += OnEnemyDied;
	}

	public override void _ExitTree()
	{
		GameEvents.OnEnemyDied -= OnEnemyDied;
		GameEvents.OnXpChanged -= OnXpChanged;
		GameEvents.OnPlayerLeveledUp -= OnPlayerLeveledUp;
		GameEvents.OnRunEnded -= OnRunEnded;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is not InputEventKey { Pressed: true, Echo: false } key)
		{
			return;
		}

		if (_pendingOptions != null)
		{
			int index = key.Keycode switch
			{
				Key.Key1 => 0,
				Key.Key2 => 1,
				Key.Key3 => 2,
				_ => -1,
			};

			if (index >= 0 && index < _pendingOptions.Length)
			{
				UpgradeDefinition chosen = _pendingOptions[index];
				_pendingOptions = null;
				GD.Print($"[TestSpawner] Wybrano ulepszenie: {chosen}");
				GameEvents.EmitUpgradeChosen(chosen.Id);
			}
			return;
		}

		if (_runEnded && key.Keycode == Key.R)
		{
			// GameManager wykryje nowego gracza po przeładowaniu, zacznie nowe podejście i zdejmie pauzę.
			GetTree().ReloadCurrentScene();
			return;
		}

		if (GetTree().Paused)
		{
			return;
		}

		if (_spawner != null && @event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.T })
		{
			_spawner.AdvanceTime(60.0f);
			GD.Print($"[TestSpawner] Przeskok o minutę -> minuta {_spawner.CurrentMinute}");
		}
	}

	public override void _Process(double delta)
	{
		if (_spawner == null || _statusLabel == null)
		{
			return;
		}

		int minute = _spawner.CurrentMinute;
		int alive = GetTree().GetNodesInGroup("enemies").Count;
		_statusLabel.Text =
			$"Czas spawnera: {_spawner.ElapsedTime:0.0}s | Minuta: {minute} | Fala: {_spawner.WaveNumber}\n" +
			$"Wrogów w fali: {_spawner.GetEnemiesPerWave(minute)} | HP x{_spawner.GetHealthMultiplier(minute):0.00} | " +
			$"Odstęp: {_spawner.GetSpawnInterval(minute):0.00}s\n" +
			$"Żywi wrogowie: {alive} | Pokonani: {_kills} | Spawner aktywny: {_spawner.Active}";
	}

	private void OnWaveSpawned(int waveNumber, int enemyCount, float healthMultiplier)
	{
		GD.Print($"[TestSpawner] Fala {waveNumber}: {enemyCount} wrogów, HP x{healthMultiplier:0.00} " +
				 $"(minuta {_spawner.CurrentMinute})");
	}

	private void OnEnemyDied(Vector2 position)
	{
		_kills++;
		GD.Print($"[TestSpawner] Wróg pokonany przy {position.Round()} (łącznie: {_kills})");
	}

	private void OnXpChanged(int currentXp, int requiredXp, int level)
	{
		if (_xpLabel != null && _pendingOptions == null && !_runEnded)
		{
			_xpLabel.Text = $"Poziom {level}   XP {currentXp}/{requiredXp}";
		}
	}

	private void OnPlayerLeveledUp(int newLevel, UpgradeDefinition[] options)
	{
		_pendingOptions = options;
		GD.Print($"[TestSpawner] Awans na poziom {newLevel}, pauza={GetTree().Paused}. Opcje: {string.Join<UpgradeDefinition>(", ", options)}");
		if (_xpLabel != null)
		{
			_xpLabel.Text = $"AWANS na poziom {newLevel}! Wybierz: " +
							string.Join("   ", options.Select((o, i) => $"[{i + 1}] {o.Name} ({o.Description})"));
		}
	}

	private void OnRunEnded(RunResult result)
	{
		_runEnded = true;
		_pendingOptions = null;
		GD.Print($"[TestSpawner] Koniec gry: {result}");
		if (_xpLabel != null)
		{
			_xpLabel.Text = $"KONIEC GRY  czas {result.SurvivalTime:0}s, zabójstwa {result.Kills}, " +
							$"poziom {result.Level}, wynik {result.Score}   [R] od nowa";
		}
	}
}
