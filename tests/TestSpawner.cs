using Godot;
using BulletNieHeaven.Entities;

namespace BulletNieHeaven.Tests;

/// <summary>
/// Kontroler sceny testowej spawnera fal (tests/test_spawner.tscn, SCRUM-36).
/// Wypisuje tabelę skalowania trudności, pokazuje stan spawnera na ekranie
/// i pozwala przeskoczyć o minutę gry klawiszem T.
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

	public override void _Ready()
	{
		_spawner = GetNodeOrNull<EnemySpawner>("EnemySpawner");
		_statusLabel = GetNodeOrNull<Label>("Instructions/StatusLabel");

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
	}

	public override void _UnhandledInput(InputEvent @event)
	{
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
}
