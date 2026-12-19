using Godot;

namespace BulletNieHeaven.Entities.Weapons;

/// <summary>
/// Fala uderzeniowa: druga broń, odblokowywana ulepszeniem <see cref="Upgrades.UpgradeIds.AuraWeapon"/>.
/// Co <see cref="Cooldown"/> sekund rani wszystkich wrogów w promieniu <see cref="Radius"/> wokół gracza
/// i rysuje rozchodzący się pierścień. Działa równolegle z procą; ulepszenia obrażeń
/// i szybkostrzelności działają też na nią.
/// Jeśli Mateusz doda grafikę (<see cref="TexturePath"/>), zastąpi ona rysowany pierścień.
/// </summary>
public partial class AuraWeapon : Weapon
{
	/// <summary>Identyfikator fali uderzeniowej.</summary>
	public const string Id = "aura";

	/// <summary>Ścieżka grafiki fali (opcjonalna, dostarcza Mateusz w podzadaniu SCRUM-30).</summary>
	public const string TexturePath = "res://assets/sprites/weapons/aura.png";

	/// <summary>Bazowe obrażenia zadawane każdemu wrogowi w zasięgu.</summary>
	[Export]
	public float BaseDamage { get; set; } = 15.0f;

	/// <summary>Bazowy odstęp między falami (sekundy).</summary>
	[Export]
	public float Cooldown { get; set; } = 1.5f;

	/// <summary>Promień rażenia w pikselach.</summary>
	[Export]
	public float Radius { get; set; } = 110.0f;

	/// <summary>Czas trwania efektu wizualnego fali (sekundy).</summary>
	[Export]
	public float PulseDuration { get; set; } = 0.3f;

	/// <summary>Kolor rysowanego pierścienia.</summary>
	[Export]
	public Color PulseColor { get; set; } = new(0.55f, 0.85f, 1.0f, 0.8f);

	/// <inheritdoc />
	public override string WeaponId => Id;

	/// <inheritdoc />
	public override string DisplayName => "Fala uderzeniowa";

	/// <inheritdoc />
	public override float BaseCooldown => Cooldown;

	/// <summary>Obrażenia fali po ulepszeniach.</summary>
	public float Damage => ScaleDamage(BaseDamage);

	private const int AuraColumns = 8;
	private const int AuraRows = 3;
	private const int AuraFrameCount = 16;

	private float _pulseTime = -1.0f;
	private Sprite2D _sprite;

	public override void _Ready()
	{
		// Fala ma być pod graczem, a nie przykrywać jego sprite.
		ZIndex = -1;

		if (ResourceLoader.Exists(TexturePath))
		{
			_sprite = new Sprite2D
			{
				Texture = GD.Load<Texture2D>(TexturePath),
				TextureFilter = TextureFilterEnum.Nearest,
				Hframes = AuraColumns,
				Vframes = AuraRows,
				Offset = new Vector2(0, -11),
				Visible = false,
			};
			AddChild(_sprite);
		}
	}

	public override void _Process(double delta)
	{
		if (_pulseTime < 0.0f)
		{
			return;
		}

		_pulseTime += (float)delta;
		if (_pulseTime >= PulseDuration)
		{
			_pulseTime = -1.0f;
			if (_sprite != null)
			{
				_sprite.Visible = false;
			}
		}

		UpdatePulseVisual();
	}

	public override void _Draw()
	{
		if (_pulseTime < 0.0f || _sprite != null)
		{
			return;
		}

		float t = Mathf.Clamp(_pulseTime / PulseDuration, 0.0f, 1.0f);
		Color color = PulseColor with { A = PulseColor.A * (1.0f - t) };
		DrawCircle(Vector2.Zero, Radius * t, color with { A = color.A * 0.25f });
		DrawArc(Vector2.Zero, Radius * t, 0.0f, Mathf.Tau, 48, color, 3.0f);
	}

	/// <inheritdoc />
	protected override bool TryAttack()
	{
		if (Wielder == null)
		{
			return false;
		}

		float radiusSquared = Radius * Radius;
		float damage = Damage;
		int hits = 0;

		var targets = new System.Collections.Generic.HashSet<Node>(GetTree().GetNodesInGroup("enemies"));
		targets.UnionWith(GetTree().GetNodesInGroup("enemy"));

		foreach (Node node in targets)
		{
			if (node is not Node2D enemy || !IsInstanceValid(enemy)
				|| enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) > radiusSquared)
			{
				continue;
			}

			if (enemy is IDamageable damageable)
			{
				damageable.TakeDamage(damage);
				hits++;
			}
			else if (enemy.HasMethod("TakeDamage"))
			{
				enemy.Call("TakeDamage", damage);
				hits++;
			}
		}

		// Bez wrogów w zasięgu fala nie wybucha, żeby nie migać bez powodu.
		if (hits == 0)
		{
			return false;
		}

		_pulseTime = 0.0f;
		UpdatePulseVisual();
		return true;
	}

	private void UpdatePulseVisual()
	{
		if (_sprite == null)
		{
			QueueRedraw();
			return;
		}

		bool visible = _pulseTime >= 0.0f;
		_sprite.Visible = visible;
		if (!visible || _sprite.Texture == null)
		{
			return;
		}

		float t = Mathf.Clamp(_pulseTime / PulseDuration, 0.0f, 1.0f);
		float frameWidth = Mathf.Max(1.0f, _sprite.Texture.GetWidth() / (float)AuraColumns);
		_sprite.Scale = Vector2.One * (Radius / (frameWidth * 0.5f));
		_sprite.Frame = Mathf.Clamp(Mathf.FloorToInt(t * AuraFrameCount), 0, AuraFrameCount - 1);
		_sprite.Modulate = Colors.White;
	}
}
