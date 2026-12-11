using Godot;

namespace BulletNieHeaven.Entities;

/// <summary>
/// Obiekt, który może zbierać kryształki XP (w praktyce komponent PlayerExperience gracza).
/// Kryształek szuka go w grupie <see cref="XpGem.CollectorGroup"/>.
/// </summary>
public interface IXpCollector
{
	/// <summary>Pozycja w świecie, do której przyciągane są kryształki.</summary>
	Vector2 CollectorPosition { get; }

	/// <summary>Promień (w pikselach), w którym kryształki zaczynają lecieć do gracza.</summary>
	float PickupRadius { get; }

	/// <summary>Dodaje zebrane doświadczenie.</summary>
	void CollectXp(int amount);
}

/// <summary>
/// Kryształek doświadczenia zostawiany przez pokonanego wroga.
/// Leży w miejscu, dopóki gracz nie wejdzie w promień przyciągania, potem leci do gracza
/// z rosnącą prędkością i po dotarciu przekazuje XP do <see cref="IXpCollector"/>.
/// </summary>
public partial class XpGem : Node2D, IPoolable
{
	/// <summary>Grupa, w której kryształek szuka zbieracza XP.</summary>
	public const string CollectorGroup = "xp_collector";

	/// <summary>Grupa wszystkich kryształków na mapie.</summary>
	public const string GemGroup = "xp_gems";

	/// <summary>Ścieżka grafiki kryształka (dostarcza Mateusz w SCRUM-74).</summary>
	public const string TexturePath = "res://assets/sprites/items/xp_gem.png";

	/// <summary>Ile XP daje kryształek.</summary>
	[Export]
	public int XpValue { get; set; } = 1;

	/// <summary>Promień przyciągania, gdy gracz nie ma zbieracza XP (np. w starszych scenach testowych).</summary>
	[Export]
	public float FallbackPickupRadius { get; set; } = 80.0f;

	/// <summary>Prędkość początkowa lotu do gracza (piksele na sekundę).</summary>
	[Export]
	public float StartSpeed { get; set; } = 120.0f;

	/// <summary>Przyspieszenie lotu do gracza (piksele na sekundę kwadrat).</summary>
	[Export]
	public float Acceleration { get; set; } = 1200.0f;

	/// <summary>Maksymalna prędkość lotu do gracza.</summary>
	[Export]
	public float MaxSpeed { get; set; } = 900.0f;

	/// <summary>Odległość od gracza, przy której kryształek uznaje się za zebrany.</summary>
	[Export]
	public float CollectDistance { get; set; } = 14.0f;

	/// <summary>Czy kryształek leci już do gracza (raz przyciągnięty nie wraca na ziemię).</summary>
	public bool IsAttracted { get; private set; }

	private float _speed;
	private bool _collected;

	/// <inheritdoc />
	public void OnTakenFromPool()
	{
		_collected = false;
		IsAttracted = false;
		_speed = 0.0f;
	}

	/// <inheritdoc />
	public void OnReturnedToPool()
	{
		_collected = true;
	}

	public override void _Ready()
	{
		AddToGroup(GemGroup);
		ApplyTextureIfAvailable();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_collected)
		{
			return;
		}

		IXpCollector collector = FindCollector(out Vector2 targetPosition, out float radius);
		if (collector == null && !HasPlayerTarget(out targetPosition))
		{
			return;
		}

		float distance = GlobalPosition.DistanceTo(targetPosition);

		if (!IsAttracted && distance <= radius)
		{
			IsAttracted = true;
			_speed = StartSpeed;
		}

		if (!IsAttracted)
		{
			return;
		}

		_speed = Mathf.Min(MaxSpeed, _speed + Acceleration * (float)delta);
		float step = _speed * (float)delta;

		if (distance <= CollectDistance || step >= distance)
		{
			Collect(collector);
			return;
		}

		GlobalPosition += (targetPosition - GlobalPosition) / distance * step;
	}

	/// <summary>
	/// Szuka zbieracza XP w grupie <see cref="CollectorGroup"/>.
	/// </summary>
	private IXpCollector FindCollector(out Vector2 position, out float radius)
	{
		foreach (Node node in GetTree().GetNodesInGroup(CollectorGroup))
		{
			if (node is IXpCollector collector && IsInstanceValid(node))
			{
				position = collector.CollectorPosition;
				radius = collector.PickupRadius;
				return collector;
			}
		}

		position = Vector2.Zero;
		radius = FallbackPickupRadius;
		return null;
	}

	/// <summary>
	/// Zapasowo celuje w węzeł z grupy "player", gdy nikt nie zbiera XP.
	/// </summary>
	private bool HasPlayerTarget(out Vector2 position)
	{
		if (GetTree().GetFirstNodeInGroup("player") is Node2D player)
		{
			position = player.GlobalPosition;
			return true;
		}

		position = Vector2.Zero;
		return false;
	}

	private void Collect(IXpCollector collector)
	{
		_collected = true;
		if (collector != null)
		{
			collector.CollectXp(XpValue);
			GameEvents.EmitXpCollected(GlobalPosition, XpValue);
		}

		ObjectPool.Release(this);
	}

	/// <summary>
	/// Jeśli grafika kryształka już istnieje, podmienia nią zastępczy romb.
	/// </summary>
	private void ApplyTextureIfAvailable()
	{
		if (!ResourceLoader.Exists(TexturePath))
		{
			return;
		}

		var sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
		var placeholder = GetNodeOrNull<CanvasItem>("Placeholder");
		if (sprite == null)
		{
			return;
		}

		sprite.Texture = GD.Load<Texture2D>(TexturePath);
		sprite.Visible = true;
		if (placeholder != null)
		{
			placeholder.Visible = false;
		}
	}
}
