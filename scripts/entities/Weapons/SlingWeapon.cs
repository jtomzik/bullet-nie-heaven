using Godot;

namespace BulletNieHeaven.Entities.Weapons;

/// <summary>
/// Proca: startowa broń gracza. Strzela pociskiem (z <see cref="ObjectPool"/>) w najbliższego wroga w zasięgu.
/// Statystyki bazowe czyta z eksportowanych właściwości <see cref="Player"/> (BulletScene, AttackRange,
/// AttackCooldown, BulletSpeed, BulletDamage, BulletLifetime), więc ustawienia w player.tscn działają jak dotąd.
/// </summary>
public partial class SlingWeapon : Weapon
{
	/// <summary>Identyfikator procy.</summary>
	public const string Id = "sling";

	/// <inheritdoc />
	public override string WeaponId => Id;

	/// <inheritdoc />
	public override string DisplayName => "Proca";

	/// <inheritdoc />
	public override float BaseCooldown => Wielder?.AttackCooldown ?? 0.8f;

	/// <summary>Obrażenia pocisku po ulepszeniach.</summary>
	public float Damage => ScaleDamage(Wielder?.BulletDamage ?? 0.0f);

	/// <inheritdoc />
	protected override bool TryAttack()
	{
		Node2D target = Wielder?.FindNearestEnemy();
		if (target == null)
		{
			return false;
		}

		ShootAt(target.GlobalPosition);
		return true;
	}

	/// <summary>
	/// Pobiera pocisk z puli obiektów i wystrzeliwuje go z pozycji gracza w stronę celu.
	/// </summary>
	public void ShootAt(Vector2 targetPosition)
	{
		if (Wielder == null)
		{
			return;
		}

		if (Wielder.BulletScene == null)
		{
			GD.PrintErr("[SlingWeapon] BulletScene gracza nie jest przypisana!");
			return;
		}

		Bullet bullet = ObjectPool.Get<Bullet>(Wielder.BulletScene);
		if (bullet == null)
		{
			GD.PrintErr("[SlingWeapon] Nie udało się pobrać pocisku z puli!");
			return;
		}

		Vector2 origin = Wielder.GlobalPosition;
		Vector2 direction = (targetPosition - origin).Normalized();
		bullet.GlobalPosition = origin;
		bullet.Initialize(direction, Wielder.BulletSpeed, Damage, Wielder.BulletLifetime);

		Node container = Wielder.GetParent() ?? GetTree().CurrentScene;
		container?.AddChild(bullet);

		GameEvents.EmitBulletFired(origin);
	}
}
