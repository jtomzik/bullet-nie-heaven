using System;
using BulletNieHeaven.Entities.Upgrades;
using Godot;

namespace BulletNieHeaven.Entities;

/// <summary>
/// Statyczna szyna zdarzeń (Event Bus) dla gry.
/// Odpowiada za luźne powiązanie (decoupling) pomiędzy mechanikami rozgrywki (obrażenia, śmierć)
/// a elementami interfejsu użytkownika (HUD, ekran Game Over) czy systemem statystyk.
/// </summary>
public static class GameEvents
{
	/// <summary>
	/// Zdarzenie wywoływane w momencie otrzymania obrażeń przez gracza.
	/// Parametry: aktualne punkty życia (currentHealth), maksymalne punkty życia (maxHealth).
	/// </summary>
	public static event Action<float, float> OnPlayerDamaged;

	/// <summary>
	/// Zdarzenie wywoływane przy jakiejkolwiek zmianie poziomu zdrowia gracza (obrażenia, leczenie).
	/// Parametry: aktualne punkty życia (currentHealth), maksymalne punkty życia (maxHealth).
	/// </summary>
	public static event Action<float, float> OnPlayerHealthChanged;

	/// <summary>
	/// Zdarzenie wywoływane w momencie śmierci gracza (wyzerowanie punktów życia).
	/// </summary>
	public static event Action OnPlayerDied;

	/// <summary>
	/// Zdarzenie wywoływane w momencie śmierci przeciwnika.
	/// Parametr: pozycja na scenie (Vector2), w której przeciwnik został pokonany.
	/// </summary>
	public static event Action<Vector2> OnEnemyDied;

	/// <summary>
	/// Zdarzenie wywoływane przy każdym wystrzale broni gracza (np. pod kątem dźwięku strzału i błysku).
	/// Parametr: pozycja w świecie, z której wystrzelono pocisk.
	/// </summary>
	public static event Action<Vector2> OnBulletFired;

	/// <summary>
	/// Zdarzenie wywoływane, gdy przeciwnik otrzyma obrażenia (np. pod kątem dźwięku i efektu trafienia).
	/// Parametr: pozycja trafionego przeciwnika w świecie.
	/// </summary>
	public static event Action<Vector2> OnEnemyHit;

	/// <summary>
	/// Zdarzenie wywoływane po zebraniu kryształka XP przez gracza (np. pod kątem dźwięku i efektu zebrania).
	/// Parametry: pozycja kryształka w świecie w momencie zebrania, ilość zebranego XP.
	/// </summary>
	public static event Action<Vector2, int> OnXpCollected;

	/// <summary>
	/// Zdarzenie wywoływane, gdy spawner fal przechodzi na kolejny poziom trudności (co pełną minutę gry).
	/// Parametr: numer minuty gry (0 na starcie).
	/// </summary>
	public static event Action<int> OnDifficultyIncreased;

	/// <summary>
	/// Zdarzenie wywoływane przy każdej zmianie doświadczenia gracza (zebranie XP, awans).
	/// Parametry: aktualne XP w bieżącym poziomie (currentXp), XP wymagane do awansu (requiredXp),
	/// aktualny poziom gracza (level).
	/// </summary>
	public static event Action<int, int, int> OnXpChanged;

	/// <summary>
	/// Zdarzenie wywoływane w momencie awansu gracza na kolejny poziom.
	/// Parametry: nowy poziom (newLevel), 3 ulepszenia do wyboru (options).
	/// GameManager pauzuje grę, a UI wyświetla karty wyboru.
	/// </summary>
	public static event Action<int, UpgradeDefinition[]> OnPlayerLeveledUp;

	/// <summary>
	/// Zdarzenie wywoływane po wybraniu ulepszenia przez gracza (kliknięcie karty w UI).
	/// Parametr: identyfikator ulepszenia (upgradeId), jeden z UpgradeIds.
	/// GameManager wznawia grę, a gracz aplikuje modyfikator.
	/// </summary>
	public static event Action<string> OnUpgradeChosen;

	/// <summary>
	/// Zdarzenie wywoływane po zakończeniu podejścia (po śmierci gracza i policzeniu wyniku).
	/// Parametr: podsumowanie podejścia (RunResult).
	/// </summary>
	public static event Action<RunResult> OnRunEnded;

	/// <summary>
	/// Emituje zdarzenie otrzymania obrażeń przez gracza.
	/// </summary>
	public static void EmitPlayerDamaged(float currentHealth, float maxHealth)
	{
		OnPlayerDamaged?.Invoke(currentHealth, maxHealth);
		OnPlayerHealthChanged?.Invoke(currentHealth, maxHealth);
	}

	/// <summary>
	/// Emituje zdarzenie zmiany punktów życia gracza (np. leczenie).
	/// </summary>
	public static void EmitPlayerHealthChanged(float currentHealth, float maxHealth)
	{
		OnPlayerHealthChanged?.Invoke(currentHealth, maxHealth);
	}

	/// <summary>
	/// Emituje zdarzenie śmierci gracza.
	/// </summary>
	public static void EmitPlayerDied()
	{
		OnPlayerDied?.Invoke();
	}

	/// <summary>
	/// Emituje zdarzenie śmierci przeciwnika (np. pod kątem wypadania kryształów XP).
	/// </summary>
	public static void EmitEnemyDied(Vector2 deathPosition)
	{
		OnEnemyDied?.Invoke(deathPosition);
	}

	/// <summary>
	/// Emituje zdarzenie wystrzału broni gracza.
	/// </summary>
	public static void EmitBulletFired(Vector2 position)
	{
		OnBulletFired?.Invoke(position);
	}

	/// <summary>
	/// Emituje zdarzenie trafienia przeciwnika.
	/// </summary>
	public static void EmitEnemyHit(Vector2 position)
	{
		OnEnemyHit?.Invoke(position);
	}

	/// <summary>
	/// Emituje zdarzenie zebrania kryształka XP.
	/// </summary>
	public static void EmitXpCollected(Vector2 position, int amount)
	{
		OnXpCollected?.Invoke(position, amount);
	}

	/// <summary>
	/// Emituje zdarzenie wzrostu poziomu trudności (np. pod kątem komunikatu w HUD).
	/// </summary>
	public static void EmitDifficultyIncreased(int minute)
	{
		OnDifficultyIncreased?.Invoke(minute);
	}

	/// <summary>
	/// Emituje zdarzenie zmiany doświadczenia gracza (np. pod kątem paska XP w HUD).
	/// </summary>
	public static void EmitXpChanged(int currentXp, int requiredXp, int level)
	{
		OnXpChanged?.Invoke(currentXp, requiredXp, level);
	}

	/// <summary>
	/// Emituje zdarzenie awansu gracza wraz z 3 ulepszeniami do wyboru.
	/// </summary>
	public static void EmitPlayerLeveledUp(int newLevel, UpgradeDefinition[] options)
	{
		OnPlayerLeveledUp?.Invoke(newLevel, options);
	}

	/// <summary>
	/// Emituje zdarzenie wyboru ulepszenia. Wywołuje je UI po kliknięciu karty.
	/// </summary>
	public static void EmitUpgradeChosen(string upgradeId)
	{
		OnUpgradeChosen?.Invoke(upgradeId);
	}

	/// <summary>
	/// Emituje zdarzenie końca podejścia z jego podsumowaniem.
	/// </summary>
	public static void EmitRunEnded(RunResult result)
	{
		OnRunEnded?.Invoke(result);
	}
}
