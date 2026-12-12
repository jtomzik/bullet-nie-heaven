using System;
using System.Collections.Generic;
using System.Linq;

namespace BulletNieHeaven.Entities.Upgrades;

/// <summary>
/// Katalog wszystkich ulepszeń i ich siły działania.
/// Losuje opcje do wyboru po awansie; samo aplikowanie robi Player.ApplyUpgrade.
/// </summary>
public static class UpgradeCatalog
{
	/// <summary>Bonus do obrażeń pocisku: +20% obrażeń bazowych za każdy wybór.</summary>
	public const float DamageBonus = 0.20f;

	/// <summary>Skrócenie odstępu między strzałami: odstęp x0.85 za każdy wybór.</summary>
	public const float FireRateCooldownMultiplier = 0.85f;

	/// <summary>Najkrótszy możliwy odstęp między strzałami (sekundy).</summary>
	public const float MinAttackCooldown = 0.1f;

	/// <summary>Bonus do prędkości ruchu: +10% prędkości bazowej za każdy wybór.</summary>
	public const float MoveSpeedBonus = 0.10f;

	/// <summary>Bonus do maksymalnego zdrowia (punkty), o tyle samo gracz się leczy.</summary>
	public const float MaxHealthBonus = 20.0f;

	/// <summary>Bonus do prędkości pocisku: +15% prędkości bazowej za każdy wybór.</summary>
	public const float ProjectileSpeedBonus = 0.15f;

	/// <summary>Bonus do promienia zbierania XP: +25% promienia bazowego za każdy wybór.</summary>
	public const float PickupRadiusBonus = 0.25f;

	private static readonly Dictionary<string, UpgradeDefinition> _definitions = new()
	{
		[UpgradeIds.Damage] = new UpgradeDefinition(
			UpgradeIds.Damage, "Obrażenia", "+20% obrażeń pocisków"),
		[UpgradeIds.FireRate] = new UpgradeDefinition(
			UpgradeIds.FireRate, "Szybkostrzelność", "Strzały o 15% częściej"),
		[UpgradeIds.MoveSpeed] = new UpgradeDefinition(
			UpgradeIds.MoveSpeed, "Szybkość ruchu", "+10% prędkości poruszania"),
		[UpgradeIds.MaxHealth] = new UpgradeDefinition(
			UpgradeIds.MaxHealth, "Wytrzymałość", "+20 maks. zdrowia i leczenie o 20"),
		[UpgradeIds.ProjectileSpeed] = new UpgradeDefinition(
			UpgradeIds.ProjectileSpeed, "Prędkość pocisków", "+15% prędkości pocisków"),
		[UpgradeIds.PickupRadius] = new UpgradeDefinition(
			UpgradeIds.PickupRadius, "Magnes", "+25% zasięgu zbierania XP"),
		[UpgradeIds.AuraWeapon] = new UpgradeDefinition(
			UpgradeIds.AuraWeapon, "Fala uderzeniowa", "Nowa broń: rani wszystkich wrogów wokół gracza"),
	};

	/// <summary>Wszystkie ulepszenia w stałej kolejności.</summary>
	public static IReadOnlyList<UpgradeDefinition> All { get; } =
		UpgradeIds.All.Select(id => _definitions[id]).ToArray();

	/// <summary>Zwraca definicję ulepszenia albo null dla nieznanego Id.</summary>
	public static UpgradeDefinition Get(string id) =>
		id != null && _definitions.TryGetValue(id, out var definition) ? definition : null;

	/// <summary>
	/// Losuje <paramref name="count"/> różnych ulepszeń (bez powtórzeń).
	/// </summary>
	/// <param name="count">Liczba opcji do wyboru.</param>
	/// <param name="random">Generator liczb losowych (domyślnie wspólny).</param>
	/// <param name="isAvailable">Opcjonalny filtr, np. pomija broń, którą gracz już ma
	/// (<see cref="Player.CanTakeUpgrade"/>).</param>
	public static UpgradeDefinition[] RollOptions(int count = 3, Random random = null,
		Func<string, bool> isAvailable = null)
	{
		random ??= Random.Shared;
		var pool = All.Where(definition => isAvailable?.Invoke(definition.Id) ?? true).ToList();
		count = Math.Clamp(count, 0, pool.Count);

		// Częściowe tasowanie Fishera-Yatesa: wystarczy wylosować pierwsze count pozycji.
		for (int i = 0; i < count; i++)
		{
			int j = random.Next(i, pool.Count);
			(pool[i], pool[j]) = (pool[j], pool[i]);
		}

		return pool.Take(count).ToArray();
	}
}
