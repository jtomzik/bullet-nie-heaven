using System;
using System.Collections.Generic;
using BulletNieHeaven;
using BulletNieHeaven.Entities;
using Godot;

namespace RogueGame.UI;

/// <summary>
/// Ekran wyboru ulepszeń po awansie na nowy poziom (LevelUpPopup.tscn).
/// Zatrzymuje czas w grze (GetTree().Paused = true) na czas wyboru karty
/// i wznawia rozgrywkę po wybraniu jednego z ulepszeń.
/// </summary>
public partial class LevelUpPopup : CanvasLayer
{
	public const string GroupName = "level_up_popup";

	[Signal]
	public delegate void UpgradeSelectedEventHandler(string upgradeId);

	private sealed record UpgradeDefinition(
		string Id,
		string Category,
		string Title,
		string Description,
		string DeltaText,
		string IconPath,
		Rect2? AtlasRegion,
		Action<Player> ApplyEffect
	);

	private sealed class CardWidgets
	{
		public PanelContainer Panel { get; init; }
		public Button Button { get; init; }
		public Label CategoryLabel { get; init; }
		public TextureRect IconRect { get; init; }
		public Label TitleLabel { get; init; }
		public Label DescriptionLabel { get; init; }
		public Label DeltaLabel { get; init; }
	}

	private static readonly UpgradeDefinition[] UpgradePool =
	{
		new(
			"heavy_slingshot",
			"WEAPON",
			"Heavy Slingshot",
			"Reinforces your shots to hit forest enemies much harder.",
			"+10 Bullet Damage",
			"res://assets/sprites/weapons/proca.png",
			null,
			player => player.BulletDamage += 10.0f
		),
		new(
			"rapid_fire",
			"ATTACK SPEED",
			"Rapid Fire",
			"Reduces the cooldown between your automatic attacks.",
			"+15% Attack Speed",
			"res://assets/sprites/weapons/pocisk.png",
			null,
			player => player.AttackCooldown = Mathf.Max(0.18f, player.AttackCooldown * 0.85f)
		),
		new(
			"velocity_bolts",
			"PROJECTILE",
			"Velocity Bolts",
			"Launches projectiles faster so fewer shots miss moving targets.",
			"+120 Bullet Speed",
			"res://assets/sprites/weapons/pocisk.png",
			null,
			player => player.BulletSpeed += 120.0f
		),
		new(
			"eagle_eye",
			"RANGE",
			"Eagle Eye",
			"Expands target acquisition radius across the arena.",
			"+75 Attack Range",
			"res://assets/sprites/weapons/proca.png",
			null,
			player => player.AttackRange += 75.0f
		),
		new(
			"swift_steps",
			"MOBILITY",
			"Swift Steps",
			"Lightens your stride to dodge swarms and projectiles.",
			"+40 Move Speed",
			"res://assets/sprites/characters/player_sheet.png",
			new Rect2(0, 0, 32, 32),
			player => player.Speed += 40.0f
		),
		new(
			"forest_vitality",
			"VITALITY",
			"Forest Vitality",
			"Increases maximum health and immediately restores vitality.",
			"+25 Max HP & Heal",
			"res://assets/sprites/map/krzak.png",
			null,
			player =>
			{
				player.MaxHealth += 25.0f;
				if (player.Health != null)
				{
					float targetHp = Mathf.Min(player.MaxHealth, player.Health.CurrentHealth + 25.0f);
					player.Health.Initialize(player.MaxHealth, targetHp);
					GameEvents.EmitPlayerHealthChanged(player.Health.CurrentHealth, player.Health.MaxHealth);
				}
			}
		),
		new(
			"quick_recovery",
			"VITALITY",
			"Herbal Tonic",
			"Mends wounds from battle using forest herbs.",
			"Restore +40 HP",
			"res://assets/sprites/map/krzak.png",
			null,
			player =>
			{
				if (player.Health != null)
				{
					player.Health.Heal(40.0f);
					GameEvents.EmitPlayerHealthChanged(player.Health.CurrentHealth, player.Health.MaxHealth);
				}
			}
		)
	};

	[ExportGroup("UI References")]
	[Export] private Control _rootControl;
	[Export] private Label _levelBadgeLabel;
	[Export] private Label _titleLabel;
	[Export] private Label _subtitleLabel;
	[Export] private Label _statusLabel;
	[Export] private HBoxContainer _cardsRow;

	private readonly List<CardWidgets> _cardWidgets = new();
	private readonly List<UpgradeDefinition> _currentChoices = new();
	private readonly RandomNumberGenerator _rng = new();

	private bool _isOpen;
	private bool _isSelectionLocked;
	private bool _didPauseTree;
	private bool _isStandalonePreview;
	private int _previewLevel = 2;

	public override void _Ready()
	{
		AddToGroup(GroupName);
		ProcessMode = ProcessModeEnum.Always;
		_rng.Randomize();

		ResolveNodeReferences();
		CollectCardWidgets();

		GameEvents.OnPlayerLeveledUp += OnPlayerLeveledUp;

		_isStandalonePreview = GetTree().CurrentScene == this;
		if (_isStandalonePreview)
		{
			ShowLevelUp(_previewLevel);
		}
		else
		{
			Visible = false;
		}
	}

	public override void _ExitTree()
	{
		GameEvents.OnPlayerLeveledUp -= OnPlayerLeveledUp;
		UnpauseTreeIfNeeded();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!_isOpen || _isSelectionLocked) return;

		if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
		{
			int choiceIndex = keyEvent.Keycode switch
			{
				Key.Key1 or Key.Kp1 => 0,
				Key.Key2 or Key.Kp2 => 1,
				Key.Key3 or Key.Kp3 => 2,
				_ => -1
			};

			if (choiceIndex >= 0 && choiceIndex < _currentChoices.Count)
			{
				SelectUpgrade(choiceIndex);
				GetViewport().SetInputAsHandled();
			}
		}
	}

	/// <summary>
	/// Otwiera okno wyboru ulepszeń, losuje 3 karty i zatrzymuje czas w grze (Paused = true).
	/// </summary>
	public void ShowLevelUp(int newLevel = 2)
	{
		if (_isOpen) return;

		_isOpen = true;
		_isSelectionLocked = false;

		if (!GetTree().Paused)
		{
			GetTree().Paused = true;
			_didPauseTree = true;
		}

		if (_levelBadgeLabel != null)
		{
			_levelBadgeLabel.Text = $"LEVEL {Math.Max(2, newLevel)} REACHED • TIME FROZEN";
		}

		if (_statusLabel != null)
		{
			_statusLabel.Text = "Keys [1] [2] [3] or Arrow Keys + Enter";
		}

		RollAndPopulateChoices();

		Visible = true;
		PlayShowAnimation();

		if (_cardWidgets.Count > 0)
		{
			_cardWidgets[0].Button?.GrabFocus();
		}
	}

	private void OnPlayerLeveledUp(int newLevel)
	{
		ShowLevelUp(newLevel);
	}

	private void ResolveNodeReferences()
	{
		_rootControl ??= GetNodeOrNull<Control>("RootControl");
		_levelBadgeLabel ??= GetNodeOrNull<Label>("RootControl/CenterContainer/MainVBox/HeaderBlock/LevelBadge");
		_titleLabel ??= GetNodeOrNull<Label>("RootControl/CenterContainer/MainVBox/HeaderBlock/TitleLabel");
		_subtitleLabel ??= GetNodeOrNull<Label>("RootControl/CenterContainer/MainVBox/HeaderBlock/SubtitleLabel");
		_statusLabel ??= GetNodeOrNull<Label>("RootControl/CenterContainer/MainVBox/StatusLabel");
		_cardsRow ??= GetNodeOrNull<HBoxContainer>("RootControl/CenterContainer/MainVBox/CardsRow");
	}

	private void CollectCardWidgets()
	{
		_cardWidgets.Clear();
		if (_cardsRow == null) return;

		int index = 0;
		foreach (Node child in _cardsRow.GetChildren())
		{
			if (child is not PanelContainer panel) continue;

			Button button = panel.GetNodeOrNull<Button>("CardButton");
			var widgets = new CardWidgets
			{
				Panel = panel,
				Button = button,
				CategoryLabel = panel.GetNodeOrNull<Label>("ContentMargin/ContentVBox/TopRow/CategoryLabel"),
				IconRect = panel.GetNodeOrNull<TextureRect>("ContentMargin/ContentVBox/IconFrame/IconBackdrop/IconRect"),
				TitleLabel = panel.GetNodeOrNull<Label>("ContentMargin/ContentVBox/TitleLabel"),
				DescriptionLabel = panel.GetNodeOrNull<Label>("ContentMargin/ContentVBox/DescriptionLabel"),
				DeltaLabel = panel.GetNodeOrNull<Label>("ContentMargin/ContentVBox/DeltaLabel")
			};

			if (button != null)
			{
				int capturedIndex = index;
				button.Pressed += () => SelectUpgrade(capturedIndex);
				MenuUiHelpers.AttachButtonScalePolish(button, processWhilePaused: true, scaleTarget: panel);
			}

			_cardWidgets.Add(widgets);
			index++;
		}
	}

	private void RollAndPopulateChoices()
	{
		_currentChoices.Clear();

		var candidates = new List<UpgradeDefinition>(UpgradePool);
		int count = Math.Min(_cardWidgets.Count, candidates.Count);

		for (int i = 0; i < count; i++)
		{
			int pickIndex = _rng.RandiRange(0, candidates.Count - 1);
			UpgradeDefinition chosen = candidates[pickIndex];
			candidates.RemoveAt(pickIndex);
			_currentChoices.Add(chosen);

			ApplyCardData(_cardWidgets[i], chosen);
			_cardWidgets[i].Panel.Visible = true;
			if (_cardWidgets[i].Button != null)
			{
				_cardWidgets[i].Button.Disabled = false;
			}
		}

		for (int i = count; i < _cardWidgets.Count; i++)
		{
			_cardWidgets[i].Panel.Visible = false;
		}
	}

	private static void ApplyCardData(CardWidgets card, UpgradeDefinition data)
	{
		if (card.CategoryLabel != null) card.CategoryLabel.Text = data.Category;
		if (card.TitleLabel != null) card.TitleLabel.Text = data.Title;
		if (card.DescriptionLabel != null) card.DescriptionLabel.Text = data.Description;
		if (card.DeltaLabel != null) card.DeltaLabel.Text = data.DeltaText;

		if (card.IconRect != null && ResourceLoader.Exists(data.IconPath))
		{
			Texture2D baseTex = GD.Load<Texture2D>(data.IconPath);
			if (data.AtlasRegion is Rect2 region && baseTex != null)
			{
				card.IconRect.Texture = new AtlasTexture
				{
					Atlas = baseTex,
					Region = region
				};
			}
			else
			{
				card.IconRect.Texture = baseTex;
			}
		}
	}

	private void PlayShowAnimation()
	{
		if (_rootControl != null)
		{
			_rootControl.Modulate = new Color(1f, 1f, 1f, 0f);
			Tween fadeTween = CreateTween();
			fadeTween.SetPauseMode(Tween.TweenPauseMode.Process);
			fadeTween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
			fadeTween.TweenProperty(_rootControl, "modulate:a", 1.0f, 0.22f);
		}

		for (int i = 0; i < _cardWidgets.Count; i++)
		{
			PanelContainer panel = _cardWidgets[i].Panel;
			if (panel == null || !panel.Visible) continue;

			panel.PivotOffset = panel.Size * 0.5f;
			panel.Scale = new Vector2(0.88f, 0.88f);
			panel.Modulate = new Color(1f, 1f, 1f, 0f);

			Tween cardTween = CreateTween();
			cardTween.SetPauseMode(Tween.TweenPauseMode.Process);
			cardTween.TweenInterval(i * 0.06);
			cardTween.SetParallel(true);
			cardTween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
			cardTween.TweenProperty(panel, "scale", Vector2.One, 0.26f);
			cardTween.TweenProperty(panel, "modulate:a", 1.0f, 0.2f);
		}
	}

	private async void SelectUpgrade(int index)
	{
		if (_isSelectionLocked || index < 0 || index >= _currentChoices.Count) return;

		_isSelectionLocked = true;
		UpgradeDefinition chosen = _currentChoices[index];

		foreach (CardWidgets card in _cardWidgets)
		{
			if (card.Button != null)
			{
				card.Button.Disabled = true;
			}
		}

		ApplyUpgradeToPlayer(chosen);
		EmitSignal(SignalName.UpgradeSelected, chosen.Id);
		GameEvents.EmitUpgradeSelected(chosen.Id);
		GD.Print($"[LevelUpPopup] Wybrano ulepszenie: {chosen.Title} ({chosen.DeltaText})");

		UnpauseTreeIfNeeded();

		if (_isStandalonePreview)
		{
			if (_statusLabel != null)
			{
				_statusLabel.Text = $"Selected: {chosen.Title} ({chosen.DeltaText}) • Paused = {GetTree().Paused}";
			}

			await ToSignal(GetTree().CreateTimer(0.85, processAlways: true), SceneTreeTimer.SignalName.Timeout);
			if (!IsInstanceValid(this)) return;

			_isOpen = false;
			_previewLevel++;
			ShowLevelUp(_previewLevel);
			return;
		}

		if (_rootControl != null)
		{
			Tween outTween = CreateTween();
			outTween.SetPauseMode(Tween.TweenPauseMode.Process);
			outTween.SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
			outTween.TweenProperty(_rootControl, "modulate:a", 0.0f, 0.16f);
			await ToSignal(outTween, Tween.SignalName.Finished);
			if (!IsInstanceValid(this)) return;
		}

		Visible = false;
		_isOpen = false;
		_isSelectionLocked = false;
	}

	private void ApplyUpgradeToPlayer(UpgradeDefinition upgrade)
	{
		if (GetTree().GetFirstNodeInGroup("player") is Player player && IsInstanceValid(player))
		{
			upgrade.ApplyEffect?.Invoke(player);
		}
	}

	private void UnpauseTreeIfNeeded()
	{
		if (_didPauseTree && IsInsideTree())
		{
			GetTree().Paused = false;
			_didPauseTree = false;
		}
	}
}
