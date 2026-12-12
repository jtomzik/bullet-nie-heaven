using BulletNieHeaven.Entities.Upgrades;
using Godot;

namespace BulletNieHeaven.Entities;

/// <summary>
/// Komponent doświadczenia gracza (dziecko węzła Player).
/// Zbiera XP z kryształków, liczy próg awansu i emituje GameEvents.OnXpChanged
/// oraz GameEvents.OnPlayerLeveledUp z 3 losowymi ulepszeniami.
/// Do czasu wyboru ulepszenia (GameEvents.OnUpgradeChosen) kolejny awans czeka,
/// więc kilka awansów naraz pokazuje się graczowi po kolei.
/// </summary>
public partial class PlayerExperience : Node, IXpCollector
{
	/// <summary>XP potrzebne do awansu z poziomu 1 na 2.</summary>
	[Export]
	public int BaseXpRequired { get; set; } = 5;

	/// <summary>O ile rośnie próg awansu z każdym kolejnym poziomem.</summary>
	[Export]
	public int XpRequiredGrowth { get; set; } = 5;

	/// <summary>Liczba ulepszeń do wyboru po awansie.</summary>
	[Export]
	public int UpgradeOptionsCount { get; set; } = 3;

	/// <summary>Promień przyciągania, gdy komponent nie jest dzieckiem gracza.</summary>
	[Export]
	public float DefaultPickupRadius { get; set; } = 80.0f;

	/// <summary>Aktualny poziom gracza (od 1).</summary>
	public int Level { get; private set; } = 1;

	/// <summary>XP zebrane w bieżącym poziomie.</summary>
	public int CurrentXp { get; private set; }

	/// <summary>XP potrzebne do awansu z bieżącego poziomu.</summary>
	public int RequiredXp => GetRequiredXp(Level);

	/// <summary>Czy trwa wybór ulepszenia po awansie.</summary>
	public bool IsAwaitingUpgradeChoice { get; private set; }

	private Node2D _owner2D;

	/// <inheritdoc />
	public Vector2 CollectorPosition => _owner2D?.GlobalPosition ?? Vector2.Zero;

	/// <inheritdoc />
	public float PickupRadius => (_owner2D as Player)?.PickupRadius ?? DefaultPickupRadius;

	public override void _Ready()
	{
		_owner2D = GetParent() as Node2D;
		AddToGroup(XpGem.CollectorGroup);
		GameEvents.OnUpgradeChosen += OnUpgradeChosen;

		// Stan początkowy wysyłamy po zakończeniu _Ready całej sceny, żeby HUD zdążył się zapisać.
		CallDeferred(MethodName.EmitXpChanged);
	}

	public override void _ExitTree()
	{
		GameEvents.OnUpgradeChosen -= OnUpgradeChosen;
	}

	/// <summary>
	/// Próg XP dla podanego poziomu: BaseXpRequired + XpRequiredGrowth * (poziom - 1).
	/// </summary>
	public int GetRequiredXp(int level) =>
		Mathf.Max(1, BaseXpRequired + XpRequiredGrowth * (Mathf.Max(1, level) - 1));

	/// <inheritdoc />
	public void CollectXp(int amount)
	{
		AddXp(amount);
	}

	/// <summary>
	/// Dodaje doświadczenie i sprawdza awans.
	/// </summary>
	public void AddXp(int amount)
	{
		if (amount <= 0)
		{
			return;
		}

		CurrentXp += amount;
		if (!TryLevelUp())
		{
			EmitXpChanged();
		}
	}

	/// <summary>
	/// Awansuje gracza, jeśli zebrał wystarczająco XP i nie czeka już na wybór ulepszenia.
	/// </summary>
	/// <returns>True, jeśli nastąpił awans.</returns>
	private bool TryLevelUp()
	{
		if (IsAwaitingUpgradeChoice || CurrentXp < RequiredXp)
		{
			return false;
		}

		CurrentXp -= RequiredXp;
		Level++;
		IsAwaitingUpgradeChoice = true;

		EmitXpChanged();

		Player player = _owner2D as Player;
		UpgradeDefinition[] options = UpgradeCatalog.RollOptions(UpgradeOptionsCount, null,
			player != null ? player.CanTakeUpgrade : null);
		GD.Print($"[PlayerExperience] Awans na poziom {Level}! Opcje: {string.Join<UpgradeDefinition>(", ", options)}");
		GameEvents.EmitPlayerLeveledUp(Level, options);
		return true;
	}

	private void OnUpgradeChosen(string upgradeId)
	{
		if (!IsAwaitingUpgradeChoice)
		{
			return;
		}

		IsAwaitingUpgradeChoice = false;

		// Jeśli XP starczyło na kilka poziomów, pokazujemy kolejny wybór. Z opóźnieniem,
		// żeby wszyscy słuchacze OnUpgradeChosen (np. GameManager zdejmujący pauzę)
		// skończyli obsługę, zanim przyjdzie następne OnPlayerLeveledUp.
		CallDeferred(MethodName.TryLevelUpDeferred);
	}

	private void TryLevelUpDeferred()
	{
		TryLevelUp();
	}

	private void EmitXpChanged()
	{
		GameEvents.EmitXpChanged(CurrentXp, RequiredXp, Level);
	}
}
