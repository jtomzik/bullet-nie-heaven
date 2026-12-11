using Godot;

namespace BulletNieHeaven.Entities;

/// <summary>
/// Podstawowy przeciwnik generowany przez EnemySpawner.
/// Podąża za graczem, zadaje obrażenia kontaktowe, korzysta z HealthComponent
/// i po śmierci emituje GameEvents.OnEnemyDied.
/// Punkty życia ustawia spawner przed dodaniem do drzewa sceny (<see cref="ApplyHealthMultiplier"/>).
/// Wrogowie są brani z <see cref="ObjectPool"/> i po śmierci do niej wracają zamiast QueueFree.
/// </summary>
public partial class Enemy : CharacterBody2D, IDamageable, IPoolable
{
	[ExportGroup("Statystyki")]
	/// <summary>
	/// Maksymalne punkty życia. Spawner mnoży tę wartość przez mnożnik trudności.
	/// </summary>
	[Export]
	public float MaxHealth { get; set; } = 50.0f;

	/// <summary>
	/// Prędkość ruchu w pikselach na sekundę.
	/// </summary>
	[Export]
	public float Speed { get; set; } = 70.0f;

	/// <summary>
	/// Obrażenia zadawane graczowi przy kontakcie.
	/// </summary>
	[Export]
	public float ContactDamage { get; set; } = 10.0f;

	[ExportGroup("Animacja")]
	/// <summary>
	/// Liczba klatek animacji chodu na sekundę (Sprite2D z hframes).
	/// </summary>
	[Export]
	public float AnimationFps { get; set; } = 8.0f;

	[ExportGroup("Komponenty")]
	/// <summary>
	/// Komponent zarządzający punktami życia przeciwnika.
	/// </summary>
	[Export]
	public HealthComponent Health { get; set; }

	/// <summary>
	/// Zwraca aktualne punkty życia z komponentu zdrowia.
	/// </summary>
	public float CurrentHealth => Health?.CurrentHealth ?? 0.0f;

	// Bazowe HP z Inspektora, zapamiętane przy pierwszym skalowaniu, żeby ponownie użyty wróg
	// nie mnożył już przeskalowanej wartości.
	private float _baseMaxHealth = -1.0f;
	private bool _resetOnEnterTree;

	private Node2D _target;
	private Sprite2D _sprite;
	private float _animationTime;

	public override void _Ready()
	{
		AddToGroup("enemies");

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

		Health.Initialize(MaxHealth);
		Health.Damaged += OnDamaged;
		Health.Died += OnDied;

		_sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
		_target = GetTree().GetFirstNodeInGroup("player") as Node2D;
	}

	public override void _EnterTree()
	{
		if (!_resetOnEnterTree)
		{
			return;
		}

		// Ponowne użycie z puli: _Ready się nie wykona, więc resetujemy stan tutaj,
		// już po ustawieniu MaxHealth przez spawner.
		_resetOnEnterTree = false;
		Health?.Initialize(MaxHealth);
		Modulate = Colors.White;
		Velocity = Vector2.Zero;
		_animationTime = 0.0f;
		_target = null;
	}

	/// <summary>
	/// Ustawia maksymalne HP jako bazowe HP z Inspektora razy mnożnik trudności.
	/// Wołać przed dodaniem do drzewa sceny.
	/// </summary>
	public void ApplyHealthMultiplier(float multiplier)
	{
		if (_baseMaxHealth < 0.0f)
		{
			_baseMaxHealth = MaxHealth;
		}

		MaxHealth = _baseMaxHealth * multiplier;
	}

	/// <inheritdoc />
	public void OnTakenFromPool()
	{
		_resetOnEnterTree = true;
	}

	/// <inheritdoc />
	public void OnReturnedToPool()
	{
		Velocity = Vector2.Zero;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Health == null || Health.IsDead)
		{
			return;
		}

		if (_target == null || !IsInstanceValid(_target))
		{
			_target = GetTree().GetFirstNodeInGroup("player") as Node2D;
		}

		if (_target is Player player && player.Health != null && player.Health.IsDead)
		{
			// Gracz nie żyje - wróg zatrzymuje się.
			Velocity = Vector2.Zero;
			return;
		}

		Vector2 direction = _target != null
			? (_target.GlobalPosition - GlobalPosition).Normalized()
			: Vector2.Zero;

		Velocity = direction * Speed;
		MoveAndSlide();

		DealContactDamage();
		Animate((float)delta, direction);
	}

	/// <summary>
	/// Zadaje obrażenia graczowi, jeśli wróg w niego wszedł.
	/// Gracz sam sprawdza kolizje tylko gdy się rusza, więc stojący gracz
	/// musi otrzymać obrażenia od strony wroga. I-Frames gracza zapobiegają spamowi.
	/// </summary>
	private void DealContactDamage()
	{
		int collisionCount = GetSlideCollisionCount();
		for (int i = 0; i < collisionCount; i++)
		{
			if (GetSlideCollision(i).GetCollider() is Player player)
			{
				player.TakeDamage(ContactDamage);
				return;
			}
		}
	}

	private void Animate(float delta, Vector2 direction)
	{
		if (_sprite == null || _sprite.Hframes <= 1)
		{
			return;
		}

		_animationTime += delta;
		_sprite.Frame = (int)(_animationTime * AnimationFps) % _sprite.Hframes;

		if (Mathf.Abs(direction.X) > 0.01f)
		{
			_sprite.FlipH = direction.X < 0.0f;
		}
	}

	/// <summary>
	/// Implementacja IDamageable - przekazuje obrażenia do HealthComponent.
	/// </summary>
	public void TakeDamage(float amount)
	{
		Health?.Damage(amount);
	}

	private void OnDamaged(float amount)
	{
		GameEvents.EmitEnemyHit(GlobalPosition);

		Modulate = Colors.Crimson;
		GetTree().CreateTimer(0.1).Timeout += () =>
		{
			if (IsInstanceValid(this))
			{
				Modulate = Colors.White;
			}
		};
	}

	private void OnDied()
	{
		GameEvents.EmitEnemyDied(GlobalPosition);
		ObjectPool.Release(this);
	}
}
