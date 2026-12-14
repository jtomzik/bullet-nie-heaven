using System.Collections.Generic;
using Godot;
using BulletNieHeaven.Entities;
using BulletNieHeaven.Entities.Upgrades;
using BulletNieHeaven.Entities.Weapons;

namespace BulletNieHeaven;

/// <summary>
/// Reprezentuje postać gracza sterowaną przez użytkownika.
/// Obsługuje poruszanie się (WSAD/strzałki), kolizje ze ścianami,
/// automatyczny atak bronią (lista <see cref="Weapon"/>, na start proca), zarządzanie zdrowiem (HealthComponent),
/// chwilową nietykalność (I-Frames) oraz zgłaszanie zdarzeń do GameEvents.
/// </summary>
public partial class Player : CharacterBody2D, IDamageable
{
	[ExportGroup("Ruch")]
	/// <summary>
	/// Prędkość poruszania się gracza w pikselach na sekundę.
	/// </summary>
	[Export]
	public float Speed { get; set; } = 250.0f;

	[ExportGroup("Życie i Obrona")]
	/// <summary>
	/// Maksymalna pula punktów życia gracza.
	/// </summary>
	[Export]
	public float MaxHealth { get; set; } = 100.0f;

	/// <summary>
	/// Czas trwania chwilowej nietykalności po otrzymaniu obrażeń (w sekundach).
	/// W tym czasie gracz nie otrzymuje obrażeń i może przechodzić przez przeciwników.
	/// </summary>
	[Export]
	public float InvulnerabilityDuration { get; set; } = 0.5f;

	/// <summary>
	/// Komponent punktów życia gracza.
	/// </summary>
	[Export]
	public HealthComponent Health { get; set; }

	[ExportGroup("Automatyczny Atak (proca)")]
	/// <summary>
	/// Scena pocisku wystrzeliwanego podczas ataku.
	/// Jeśli nie zostanie przypisana w Inspektorze, załaduje się automatycznie res://scenes/entities/bullet.tscn.
	/// </summary>
	[Export]
	public PackedScene BulletScene { get; set; }

	/// <summary>
	/// Zasięg wykrywania przeciwników w pikselach.
	/// </summary>
	[Export]
	public float AttackRange { get; set; } = 400.0f;

	/// <summary>
	/// Bazowy odstęp czasu między strzałami procy (w sekundach), przed ulepszeniem szybkostrzelności.
	/// </summary>
	[Export]
	public float AttackCooldown { get; set; } = 0.8f;

	/// <summary>
	/// Prędkość lotu wystrzeliwanych pocisków.
	/// </summary>
	[Export]
	public float BulletSpeed { get; set; } = 600.0f;

	/// <summary>
	/// Bazowe obrażenia pocisku procy, przed ulepszeniem obrażeń (<see cref="DamageMultiplier"/>).
	/// </summary>
	[Export]
	public float BulletDamage { get; set; } = 25.0f;

	/// <summary>
	/// Czas życia pocisku w sekundach zanim zniknie.
	/// </summary>
	[Export]
	public float BulletLifetime { get; set; } = 2.0f;

	[ExportGroup("Zbieranie XP")]
	/// <summary>
	/// Promień (w pikselach), w którym kryształki XP zaczynają lecieć do gracza.
	/// </summary>
	[Export]
	public float PickupRadius { get; set; } = 80.0f;

	/// <summary>
	/// Mnożnik obrażeń wszystkich broni (ulepszenie „Obrażenia”: +20% za każdy wybór).
	/// </summary>
	public float DamageMultiplier { get; private set; } = 1.0f;

	/// <summary>
	/// Mnożnik odstępu między atakami wszystkich broni (ulepszenie „Szybkostrzelność”: x0.85 za każdy wybór).
	/// </summary>
	public float CooldownMultiplier { get; private set; } = 1.0f;

	/// <summary>
	/// Bronie gracza. Na start tylko proca, kolejne odblokowują ulepszenia.
	/// </summary>
	public IReadOnlyList<Weapon> Weapons => _weapons;

	/// <summary>
	/// Ile razy wybrano każde ulepszenie (Id z UpgradeIds -> liczba wyborów).
	/// </summary>
	public IReadOnlyDictionary<string, int> UpgradeLevels => _upgradeLevels;

	private readonly Dictionary<string, int> _upgradeLevels = new();
	private readonly List<Weapon> _weapons = new();

	// Wartości bazowe statystyk zapamiętane w _Ready. Bonusy procentowe liczymy od nich,
	// żeby kolejne wybory tego samego ulepszenia rosły liniowo, a nie wykładniczo.
	private float _baseSpeed;
	private float _baseBulletSpeed;
	private float _basePickupRadius;

	private Tween _invulnerabilityTween;

	// Przeciwnicy, z którymi kolizje są wyłączone na czas nietykalności (w obie strony).
	private readonly HashSet<PhysicsBody2D> _phasedEnemies = new();
	private bool _phasingThroughEnemies;
	private AnimatedSprite2D _animatedSprite;

	public override void _Ready()
	{
		AddToGroup("player");
		_animatedSprite = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
		_animatedSprite?.Play("idle");

		// Inicjalizacja HealthComponent
		if (Health == null)
		{
			Health = GetNodeOrNull<HealthComponent>("HealthComponent");
			if (Health == null)
			{
				Health = new HealthComponent();
				Health.Name = "HealthComponent";
				AddChild(Health);
			}
		}

		Health.InvulnerabilityDuration = InvulnerabilityDuration;
		Health.Initialize(MaxHealth);
		Health.Damaged += OnPlayerDamaged;
		Health.Died += OnPlayerDied;
		Health.InvulnerabilityStarted += OnInvulnerabilityStarted;
		Health.InvulnerabilityEnded += OnInvulnerabilityEnded;

		// Wysłanie początkowego stanu zdrowia do UI / szyny zdarzeń
		GameEvents.EmitPlayerHealthChanged(Health.CurrentHealth, Health.MaxHealth);

		// Domyślne załadowanie sceny pocisku, jeśli nie ustawiono w Inspektorze
		if (BulletScene == null)
		{
			BulletScene = GD.Load<PackedScene>("res://scenes/entities/bullet.tscn");
		}

		_baseSpeed = Speed;
		_baseBulletSpeed = BulletSpeed;
		_basePickupRadius = PickupRadius;
		AddWeapon(new SlingWeapon());
		GameEvents.OnUpgradeChosen += ApplyUpgrade;
	}

	public override void _ExitTree()
	{
		GameEvents.OnUpgradeChosen -= ApplyUpgrade;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Health != null && Health.IsDead)
		{
			return;
		}

		if (_phasingThroughEnemies)
		{
			PhaseThroughEnemies();
		}

		HandleMovement();
		CheckEnemyContactCollisions();
		foreach (Weapon weapon in _weapons)
		{
			weapon.Tick((float)delta);
		}
	}

	/// <summary>
	/// Obsługuje płynne poruszanie się postaci (WSAD / strzałki) bez przyspieszenia po skosie.
	/// </summary>
	private void HandleMovement()
	{
		Vector2 direction = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down");

		if (direction != Vector2.Zero)
		{
			Velocity = direction * Speed;
		}
		else
		{
			Velocity = Vector2.Zero;
		}

		UpdateAnimation(direction);
		MoveAndSlide();
	}

	/// <summary>
	/// Dobiera i odtwarza animację postaci w zależności od kierunku ruchu.
	/// </summary>
	private void UpdateAnimation(Vector2 direction)
	{
		if (_animatedSprite == null)
		{
			return;
		}

		string targetAnimation;
		if (direction == Vector2.Zero)
		{
			targetAnimation = "idle";
		}
		else if (Mathf.Abs(direction.X) >= Mathf.Abs(direction.Y))
		{
			targetAnimation = direction.X > 0 ? "walk_right" : "walk_left";
		}
		else
		{
			targetAnimation = direction.Y > 0 ? "walk_down" : "walk_up";
		}

		if (_animatedSprite.Animation != targetAnimation || !_animatedSprite.IsPlaying())
		{
			_animatedSprite.Play(targetAnimation);
		}
	}

	/// <summary>
	/// Sprawdza kolizje kontaktowe z przeciwnikami i zadaje graczowi obrażenia kontaktowe.
	/// </summary>
	private void CheckEnemyContactCollisions()
	{
		int collisionCount = GetSlideCollisionCount();
		for (int i = 0; i < collisionCount; i++)
		{
			KinematicCollision2D collision = GetSlideCollision(i);
			if (collision.GetCollider() is Node collider)
			{
				if (collider.IsInGroup("enemies") || collider.IsInGroup("enemy"))
				{
					// Wróg zabity w tej klatce stoi jeszcze w drzewie do końca klatki (ObjectPool),
					// ale nie powinien już ranić.
					if (collider is IDamageable && collider.GetNodeOrNull<HealthComponent>("HealthComponent") is { IsDead: true })
					{
						continue;
					}

					float contactDamage = 15.0f;
					if (collider is DummyEnemy dummy)
					{
						contactDamage = dummy.ContactDamage;
					}
					else if (collider is Enemy enemy)
					{
						contactDamage = enemy.ContactDamage;
					}

					TakeDamage(contactDamage);
					break;
				}
			}
		}
	}

	/// <summary>
	/// Implementacja IDamageable - przekazuje obrażenia do HealthComponent.
	/// </summary>
	/// <param name="amount">Wartość obrażeń.</param>
	public void TakeDamage(float amount)
	{
		Health?.Damage(amount);
	}

	/// <summary>
	/// Obsługa otrzymania obrażeń przez gracza - emisja do GameEvents.
	/// </summary>
	private void OnPlayerDamaged(float amount)
	{
		GD.Print($"[Player] Otrzymano {amount} obrażeń! Pozostałe HP: {Health.CurrentHealth}/{Health.MaxHealth}");
		GameEvents.EmitPlayerDamaged(Health.CurrentHealth, Health.MaxHealth);
	}

	/// <summary>
	/// Efekt wizualny nietykalności - migotanie postaci.
	/// </summary>
	private void OnInvulnerabilityStarted()
	{
		_invulnerabilityTween?.Kill();
		_invulnerabilityTween = CreateTween().SetLoops();
		_invulnerabilityTween.TweenProperty(this, "modulate:a", 0.3f, 0.1f);
		_invulnerabilityTween.TweenProperty(this, "modulate:a", 1.0f, 0.1f);

		_phasingThroughEnemies = true;
		PhaseThroughEnemies();
	}

	/// <summary>
	/// Przywrócenie standardowego wyglądu po zakończeniu nietykalności.
	/// </summary>
	private void OnInvulnerabilityEnded()
	{
		_invulnerabilityTween?.Kill();
		_invulnerabilityTween = null;
		Modulate = Colors.White;
		StopPhasingThroughEnemies();
	}

	/// <summary>
	/// Wyłącza kolizje gracza z przeciwnikami (w obie strony), żeby w czasie nietykalności
	/// gracz mógł przejść przez tłum. Wołane co klatkę, bo w tym czasie mogą pojawić się nowi wrogowie.
	/// Ściany dalej blokują gracza.
	/// </summary>
	private void PhaseThroughEnemies()
	{
		AddPhaseExceptions("enemies");
		AddPhaseExceptions("enemy");
	}

	private void AddPhaseExceptions(string group)
	{
		foreach (Node node in GetTree().GetNodesInGroup(group))
		{
			if (node is PhysicsBody2D body && body != this && _phasedEnemies.Add(body))
			{
				AddCollisionExceptionWith(body);
				body.AddCollisionExceptionWith(this);
			}
		}
	}

	/// <summary>
	/// Przywraca kolizje z przeciwnikami po końcu nietykalności.
	/// </summary>
	private void StopPhasingThroughEnemies()
	{
		_phasingThroughEnemies = false;
		foreach (PhysicsBody2D body in _phasedEnemies)
		{
			if (IsInstanceValid(body))
			{
				RemoveCollisionExceptionWith(body);
				body.RemoveCollisionExceptionWith(this);
			}
		}

		_phasedEnemies.Clear();
	}

	/// <summary>
	/// Obsługa śmierci gracza.
	/// </summary>
	private void OnPlayerDied()
	{
		GD.Print("[Player] Gracz zginął! Koniec gry.");
		_invulnerabilityTween?.Kill();
		StopPhasingThroughEnemies();
		_animatedSprite?.Stop();
		Modulate = new Color(0.4f, 0.4f, 0.4f, 0.8f);
		GameEvents.EmitPlayerDied();
	}

	/// <summary>
	/// Dodaje broń jako dziecko gracza. Od tej chwili atakuje równolegle z pozostałymi.
	/// </summary>
	public void AddWeapon(Weapon weapon)
	{
		if (weapon == null)
		{
			return;
		}

		weapon.Name = $"Weapon_{weapon.WeaponId}";
		AddChild(weapon);
		_weapons.Add(weapon);
		GD.Print($"[Player] Nowa broń: {weapon.DisplayName}");
	}

	/// <summary>
	/// Zwraca broń danego typu albo null, jeśli gracz jej nie ma.
	/// </summary>
	public T GetWeapon<T>() where T : Weapon
	{
		foreach (Weapon weapon in _weapons)
		{
			if (weapon is T typed)
			{
				return typed;
			}
		}

		return null;
	}

	/// <summary>
	/// Czy ulepszenie może pojawić się w losowaniu (np. broni, którą gracz już ma, nie losujemy ponownie).
	/// </summary>
	public bool CanTakeUpgrade(string upgradeId) => upgradeId switch
	{
		UpgradeIds.AuraWeapon => GetWeapon<AuraWeapon>() == null,
		_ => true,
	};

	/// <summary>
	/// Wyszukuje najbliższego przeciwnika w obrębie zasięgu ataku (AttackRange).
	/// </summary>
	public Node2D FindNearestEnemy()
	{
		Node2D nearestEnemy = null;
		float minDistanceSquared = AttackRange * AttackRange;

		var enemies = GetTree().GetNodesInGroup("enemies");
		foreach (Node node in enemies)
		{
			if (node is Node2D enemy2D && IsInstanceValid(enemy2D))
			{
				float distSq = GlobalPosition.DistanceSquaredTo(enemy2D.GlobalPosition);
				if (distSq <= minDistanceSquared)
				{
					minDistanceSquared = distSq;
					nearestEnemy = enemy2D;
				}
			}
		}

		if (nearestEnemy == null)
		{
			var altEnemies = GetTree().GetNodesInGroup("enemy");
			foreach (Node node in altEnemies)
			{
				if (node is Node2D enemy2D && IsInstanceValid(enemy2D))
				{
					float distSq = GlobalPosition.DistanceSquaredTo(enemy2D.GlobalPosition);
					if (distSq <= minDistanceSquared)
					{
						minDistanceSquared = distSq;
						nearestEnemy = enemy2D;
					}
				}
			}
		}

		return nearestEnemy;
	}

	/// <summary>
	/// Strzela z procy w stronę pozycji wskazanego celu (z pominięciem czasu odnowienia).
	/// </summary>
	public void ShootAt(Vector2 targetPosition)
	{
		SlingWeapon sling = GetWeapon<SlingWeapon>();
		if (sling == null)
		{
			GD.PrintErr("[Player] Gracz nie ma procy!");
			return;
		}

		sling.ShootAt(targetPosition);
	}

	/// <summary>
	/// Aplikuje wybrane ulepszenie do statystyk gracza (wywoływane przez GameEvents.OnUpgradeChosen).
	/// </summary>
	/// <param name="upgradeId">Identyfikator ulepszenia z UpgradeIds.</param>
	public void ApplyUpgrade(string upgradeId)
	{
		switch (upgradeId)
		{
			case UpgradeIds.Damage:
				DamageMultiplier += UpgradeCatalog.DamageBonus;
				break;
			case UpgradeIds.FireRate:
				CooldownMultiplier *= UpgradeCatalog.FireRateCooldownMultiplier;
				break;
			case UpgradeIds.MoveSpeed:
				Speed += _baseSpeed * UpgradeCatalog.MoveSpeedBonus;
				break;
			case UpgradeIds.MaxHealth:
				MaxHealth += UpgradeCatalog.MaxHealthBonus;
				if (Health != null)
				{
					Health.IncreaseMaxHealth(UpgradeCatalog.MaxHealthBonus);
					GameEvents.EmitPlayerHealthChanged(Health.CurrentHealth, Health.MaxHealth);
				}
				break;
			case UpgradeIds.ProjectileSpeed:
				BulletSpeed += _baseBulletSpeed * UpgradeCatalog.ProjectileSpeedBonus;
				break;
			case UpgradeIds.PickupRadius:
				PickupRadius += _basePickupRadius * UpgradeCatalog.PickupRadiusBonus;
				break;
			case UpgradeIds.AuraWeapon:
				if (!CanTakeUpgrade(upgradeId))
				{
					GD.PrintErr("[Player] Fala uderzeniowa jest już odblokowana.");
					return;
				}

				AddWeapon(new AuraWeapon());
				break;
			default:
				GD.PrintErr($"[Player] Nieznane ulepszenie: '{upgradeId}'");
				return;
		}

		_upgradeLevels[upgradeId] = _upgradeLevels.GetValueOrDefault(upgradeId) + 1;
		GD.Print($"[Player] Ulepszenie {upgradeId} (poziom {_upgradeLevels[upgradeId]}): " +
				 $"obrażenia x{DamageMultiplier:0.##} (proca {GetWeapon<SlingWeapon>()?.Damage:0.#}), " +
				 $"odstęp ataków x{CooldownMultiplier:0.###}, bronie={_weapons.Count}, prędkość={Speed:0.#}, " +
				 $"HP max={Health?.MaxHealth:0.#}, prędkość pocisku={BulletSpeed:0.#}, zasięg XP={PickupRadius:0.#}");
	}
}
