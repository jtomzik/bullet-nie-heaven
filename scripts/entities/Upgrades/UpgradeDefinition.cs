namespace BulletNieHeaven.Entities.Upgrades;

/// <summary>
/// Stałe identyfikatory ulepszeń. Pod te nazwy Mateusz rysuje ikony
/// (res://assets/sprites/ui/upgrades/{Id}.png), więc w tym sprincie ich nie zmieniamy.
/// </summary>
public static class UpgradeIds
{
	public const string Damage = "damage";
	public const string FireRate = "fire_rate";
	public const string MoveSpeed = "move_speed";
	public const string MaxHealth = "max_health";
	public const string ProjectileSpeed = "projectile_speed";
	public const string PickupRadius = "pickup_radius";

	/// <summary>Odblokowanie drugiej broni: fali uderzeniowej wokół gracza (SCRUM-104).</summary>
	public const string AuraWeapon = "weapon_aura";

	/// <summary>Wszystkie dostępne identyfikatory, w stałej kolejności.</summary>
	public static readonly string[] All =
	{
		Damage, FireRate, MoveSpeed, MaxHealth, ProjectileSpeed, PickupRadius, AuraWeapon,
	};
}

/// <summary>
/// Opis jednego ulepszenia, które gracz może wybrać po awansie.
/// Dane tylko do odczytu: UI (karty wyboru) wyświetla Name, Description i ikonę,
/// a po kliknięciu wywołuje GameEvents.EmitUpgradeChosen(Id).
/// </summary>
public sealed class UpgradeDefinition
{
	/// <summary>Stały identyfikator, jeden z <see cref="UpgradeIds"/>.</summary>
	public string Id { get; }

	/// <summary>Nazwa wyświetlana na karcie.</summary>
	public string Name { get; }

	/// <summary>Krótki opis efektu wyświetlany na karcie.</summary>
	public string Description { get; }

	/// <summary>Ścieżka ikony ulepszenia.</summary>
	public string IconPath => $"res://assets/sprites/ui/upgrades/{Id}.png";

	public UpgradeDefinition(string id, string name, string description)
	{
		Id = id;
		Name = name;
		Description = description;
	}

	public override string ToString() => $"{Id} ({Name})";
}
