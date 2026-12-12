using Godot;

namespace BulletNieHeaven.Entities.Weapons;

/// <summary>
/// Bazowa klasa broni gracza. Broń jest dzieckiem węzła <see cref="Player"/>, który co klatkę fizyki
/// woła <see cref="Tick"/>. Broń odlicza swój czas odnowienia i atakuje przez <see cref="TryAttack"/>.
/// Ulepszenia ogólne (obrażenia, szybkostrzelność) działają na wszystkie bronie przez mnożniki gracza:
/// <see cref="Player.DamageMultiplier"/> i <see cref="Player.CooldownMultiplier"/>.
/// </summary>
public abstract partial class Weapon : Node2D
{
	/// <summary>Stały identyfikator broni (np. do logów i ulepszeń).</summary>
	public abstract string WeaponId { get; }

	/// <summary>Nazwa broni wyświetlana graczowi.</summary>
	public abstract string DisplayName { get; }

	/// <summary>Bazowy odstęp między atakami (sekundy), przed ulepszeniami szybkostrzelności.</summary>
	public abstract float BaseCooldown { get; }

	/// <summary>Gracz, do którego należy broń (rodzic węzła).</summary>
	public Player Wielder { get; private set; }

	/// <summary>
	/// Odstęp między atakami po ulepszeniach, nie krótszy niż <see cref="Upgrades.UpgradeCatalog.MinAttackCooldown"/>.
	/// </summary>
	public float EffectiveCooldown =>
		Mathf.Max(Upgrades.UpgradeCatalog.MinAttackCooldown, BaseCooldown * (Wielder?.CooldownMultiplier ?? 1.0f));

	private float _cooldownTimer;

	public override void _EnterTree()
	{
		Wielder = GetParent() as Player;
	}

	/// <summary>
	/// Odlicza czas odnowienia i atakuje, gdy broń jest gotowa. Woła to gracz w _PhysicsProcess.
	/// Jeśli atak się nie udał (np. brak wroga w zasięgu), broń próbuje ponownie w kolejnej klatce.
	/// </summary>
	public void Tick(float delta)
	{
		_cooldownTimer += delta;
		if (_cooldownTimer >= EffectiveCooldown && TryAttack())
		{
			_cooldownTimer = 0.0f;
		}
	}

	/// <summary>
	/// Obrażenia po ulepszeniach: bazowe obrażenia broni razy mnożnik obrażeń gracza.
	/// </summary>
	protected float ScaleDamage(float baseDamage) => baseDamage * (Wielder?.DamageMultiplier ?? 1.0f);

	/// <summary>
	/// Wykonuje atak. Zwraca true, jeśli atak się odbył (wtedy liczy się czas odnowienia od nowa).
	/// </summary>
	protected abstract bool TryAttack();
}
