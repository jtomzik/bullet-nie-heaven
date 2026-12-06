using System;
using System.Collections.Generic;
using BulletNieHeaven.Entities;
using BulletNieHeaven.Entities.Upgrades;
using Godot;

namespace RogueGame.UI;

/// <summary>
/// Ekran wyboru ulepszeń po awansie na nowy poziom (LevelUpPopup.tscn).
/// Zatrzymuje czas w grze (GetTree().Paused = true) na czas wyboru karty
/// i wznawia rozgrywkę po wybraniu jednego z ulepszeń z UpgradeCatalog.
/// </summary>
public partial class LevelUpPopup : CanvasLayer
{
	public const string GroupName = "level_up_popup";

	[Signal]
	public delegate void UpgradeSelectedEventHandler(string upgradeId);

	private sealed record UpgradeVisuals(string Category, string FallbackIconPath, Rect2? AtlasRegion = null);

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

	private static readonly Dictionary<string, UpgradeVisuals> VisualsByUpgradeId = new()
	{
		[UpgradeIds.Damage] = new("WEAPON", "res://assets/sprites/weapons/proca.png"),
		[UpgradeIds.FireRate] = new("ATTACK SPEED", "res://assets/sprites/weapons/pocisk.png"),
		[UpgradeIds.MoveSpeed] = new("MOBILITY", "res://assets/sprites/characters/player_sheet.png", new Rect2(0, 0, 32, 32)),
		[UpgradeIds.MaxHealth] = new("VITALITY", "res://assets/sprites/map/krzak.png"),
		[UpgradeIds.ProjectileSpeed] = new("PROJECTILE", "res://assets/sprites/weapons/pocisk.png"),
		[UpgradeIds.PickupRadius] = new("UTILITY", "res://assets/sprites/map/krzak.png"),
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

	private bool _isOpen;
	private bool _isSelectionLocked;
	private bool _didPauseTree;
	private bool _isStandalonePreview;
	private int _previewLevel = 2;

	public override void _Ready()
	{
		AddToGroup(GroupName);
		ProcessMode = ProcessModeEnum.Always;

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
	/// Otwiera okno wyboru ulepszeń, wyświetla przekazane opcje (lub losuje z UpgradeCatalog)
	/// i zatrzymuje czas w grze (Paused = true).
	/// </summary>
	public void ShowLevelUp(int newLevel = 2, UpgradeDefinition[] options = null)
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

		UpgradeDefinition[] resolvedOptions = options != null && options.Length > 0
			? options
			: UpgradeCatalog.RollOptions(_cardWidgets.Count);

		PopulateCards(resolvedOptions);

		Visible = true;
		PlayShowAnimation();

		if (_cardWidgets.Count > 0)
		{
			_cardWidgets[0].Button?.GrabFocus();
		}
	}

	private void OnPlayerLeveledUp(int newLevel, UpgradeDefinition[] options)
	{
		ShowLevelUp(newLevel, options);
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

	private void PopulateCards(UpgradeDefinition[] options)
	{
		_currentChoices.Clear();
		int count = Math.Min(_cardWidgets.Count, options?.Length ?? 0);

		for (int i = 0; i < count; i++)
		{
			UpgradeDefinition chosen = options[i];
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
		VisualsByUpgradeId.TryGetValue(data.Id, out UpgradeVisuals visuals);

		if (card.CategoryLabel != null)
			card.CategoryLabel.Text = visuals?.Category ?? "UPGRADE";

		if (card.TitleLabel != null)
			card.TitleLabel.Text = data.Name;

		if (card.DescriptionLabel != null)
			card.DescriptionLabel.Text = data.Description;

		if (card.DeltaLabel != null)
			card.DeltaLabel.Text = data.Description;

		if (card.IconRect != null)
		{
			ApplyUpgradeIcon(card.IconRect, data, visuals);
		}
	}

	private static void ApplyUpgradeIcon(TextureRect iconRect, UpgradeDefinition data, UpgradeVisuals visuals)
	{
		if (!string.IsNullOrEmpty(data.IconPath) && ResourceLoader.Exists(data.IconPath))
		{
			iconRect.Texture = GD.Load<Texture2D>(data.IconPath);
			return;
		}

		if (visuals == null || !ResourceLoader.Exists(visuals.FallbackIconPath))
		{
			return;
		}

		Texture2D baseTex = GD.Load<Texture2D>(visuals.FallbackIconPath);
		if (visuals.AtlasRegion is Rect2 region && baseTex != null)
		{
			iconRect.Texture = new AtlasTexture
			{
				Atlas = baseTex,
				Region = region
			};
		}
		else
		{
			iconRect.Texture = baseTex;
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

		EmitSignal(SignalName.UpgradeSelected, chosen.Id);
		GameEvents.EmitUpgradeChosen(chosen.Id);
		GD.Print($"[LevelUpPopup] Wybrano ulepszenie: {chosen.Name} ({chosen.Description})");

		UnpauseTreeIfNeeded();

		if (_isStandalonePreview)
		{
			if (_statusLabel != null)
			{
				_statusLabel.Text = $"Selected: {chosen.Name} • Paused = {GetTree().Paused}";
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

	private void UnpauseTreeIfNeeded()
	{
		if (_didPauseTree && IsInsideTree())
		{
			GetTree().Paused = false;
			_didPauseTree = false;
		}
	}
}
