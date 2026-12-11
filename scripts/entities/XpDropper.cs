using Godot;

namespace BulletNieHeaven.Entities;

/// <summary>
/// Zostawia kryształek XP w miejscu śmierci każdego wroga (nasłuchuje GameEvents.OnEnemyDied).
/// Wystarczy jeden węzeł na scenę; kryształki dodawane są jako dzieci rodzica tego węzła.
/// </summary>
public partial class XpDropper : Node
{
	/// <summary>Scena kryształka. Domyślnie res://scenes/entities/xp_gem.tscn.</summary>
	[Export]
	public PackedScene GemScene { get; set; }

	/// <summary>Ile XP daje kryształek wypadający z jednego wroga.</summary>
	[Export]
	public int XpPerEnemy { get; set; } = 1;

	public override void _Ready()
	{
		GemScene ??= GD.Load<PackedScene>("res://scenes/entities/xp_gem.tscn");
	}

	public override void _EnterTree()
	{
		GameEvents.OnEnemyDied += OnEnemyDied;
	}

	public override void _ExitTree()
	{
		GameEvents.OnEnemyDied -= OnEnemyDied;
	}

	private void OnEnemyDied(Vector2 deathPosition)
	{
		// Śmierć wroga zachodzi w trakcie obsługi fizyki (trafienie pociskiem),
		// więc nowy węzeł dodajemy z opóźnieniem do końca klatki.
		CallDeferred(MethodName.SpawnGem, deathPosition);
	}

	/// <summary>
	/// Pobiera kryształek XP z puli obiektów i stawia go w podanej pozycji.
	/// </summary>
	public XpGem SpawnGem(Vector2 position)
	{
		if (GemScene == null)
		{
			GD.PrintErr("[XpDropper] Brak sceny kryształka XP!");
			return null;
		}

		var gem = ObjectPool.Get<XpGem>(GemScene);
		if (gem == null)
		{
			return null;
		}

		gem.XpValue = XpPerEnemy;
		gem.Position = position;

		Node container = GetParent() ?? GetTree().CurrentScene;
		container.AddChild(gem);
		gem.GlobalPosition = position;
		return gem;
	}
}
