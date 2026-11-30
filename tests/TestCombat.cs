using Godot;
using BulletNieHeaven.Entities;

namespace BulletNieHeaven.Tests;

/// <summary>
/// Kontroler sceny testowej walki (tests/test_combat.tscn).
/// HUD (GameUI) od SCRUM-66 sam subskrybuje GameEvents.OnPlayerHealthChanged,
/// więc kontroler tylko loguje zdarzenia mechaniki, nie dublując aktualizacji UI.
/// </summary>
public partial class TestCombat : Node2D
{
	public override void _Ready()
	{
		GameEvents.OnPlayerHealthChanged += OnPlayerHealthChanged;
		GameEvents.OnPlayerDied += OnPlayerDied;
		GameEvents.OnEnemyDied += OnEnemyDied;
	}

	public override void _ExitTree()
	{
		GameEvents.OnPlayerHealthChanged -= OnPlayerHealthChanged;
		GameEvents.OnPlayerDied -= OnPlayerDied;
		GameEvents.OnEnemyDied -= OnEnemyDied;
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
}
