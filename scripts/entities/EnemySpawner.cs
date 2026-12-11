using Godot;

namespace BulletNieHeaven.Entities;

/// <summary>
/// Spawner fal przeciwników (SCRUM-36).
/// Co określony odstęp czasu generuje falę wrogów tuż za krawędzią widocznego ekranu
/// (SCRUM-72), a wraz z upływem minut gry zwiększa liczbę wrogów w fali, ich punkty życia
/// i skraca odstęp między falami (SCRUM-73).
/// Spawner zatrzymuje się po śmierci gracza (GameEvents.OnPlayerDied).
/// </summary>
public partial class EnemySpawner : Node2D
{
	/// <summary>
	/// Sygnał emitowany po wygenerowaniu fali.
	/// </summary>
	[Signal]
	public delegate void WaveSpawnedEventHandler(int waveNumber, int enemyCount, float healthMultiplier);

	[ExportGroup("Przeciwnicy")]
	/// <summary>
	/// Scena przeciwnika. Domyślnie res://scenes/entities/enemy.tscn.
	/// </summary>
	[Export]
	public PackedScene EnemyScene { get; set; }

	/// <summary>
	/// Węzeł, do którego trafiają wygenerowani wrogowie. Domyślnie rodzic spawnera.
	/// </summary>
	[Export]
	public Node EnemyContainer { get; set; }

	/// <summary>
	/// Maksymalna liczba żywych wrogów na mapie (ochrona wydajności).
	/// </summary>
	[Export]
	public int MaxAliveEnemies { get; set; } = 150;

	/// <summary>
	/// Czy spawner jest aktywny.
	/// </summary>
	[Export]
	public bool Active { get; set; } = true;

	[ExportGroup("Fale")]
	/// <summary>
	/// Odstęp między falami na początku gry (sekundy).
	/// </summary>
	[Export]
	public float BaseSpawnInterval { get; set; } = 2.0f;

	/// <summary>
	/// Najkrótszy możliwy odstęp między falami (sekundy).
	/// </summary>
	[Export]
	public float MinSpawnInterval { get; set; } = 0.6f;

	/// <summary>
	/// Mnożnik odstępu między falami za każdą pełną minutę gry (0.85 = o 15% krócej co minutę).
	/// </summary>
	[Export]
	public float SpawnIntervalMultiplierPerMinute { get; set; } = 0.85f;

	/// <summary>
	/// Liczba wrogów w fali na początku gry.
	/// </summary>
	[Export]
	public int BaseEnemiesPerWave { get; set; } = 1;

	/// <summary>
	/// Dodatkowi wrogowie w fali za każdą pełną minutę gry.
	/// </summary>
	[Export]
	public int ExtraEnemiesPerMinute { get; set; } = 1;

	/// <summary>
	/// Przyrost punktów życia wrogów za każdą pełną minutę gry (0.25 = +25% bazowego HP co minutę).
	/// </summary>
	[Export]
	public float HealthGrowthPerMinute { get; set; } = 0.25f;

	[ExportGroup("Pozycje")]
	/// <summary>
	/// Odległość (w pikselach) za krawędzią widocznego ekranu, w której pojawiają się wrogowie.
	/// </summary>
	[Export]
	public float SpawnMargin { get; set; } = 24.0f;

	/// <summary>
	/// Czy ograniczać pozycje pojawiania się do obszaru areny (żeby wrogowie nie utknęli za ścianami).
	/// </summary>
	[Export]
	public bool ClampToArena { get; set; } = true;

	/// <summary>
	/// Obszar areny w koordynatach świata (domyślnie granice kamery: 1152x648).
	/// </summary>
	[Export]
	public Rect2 ArenaBounds { get; set; } = new Rect2(0, 0, 1152, 648);

	/// <summary>
	/// Odsunięcie pozycji pojawiania się od krawędzi areny (żeby wróg nie wszedł w ścianę).
	/// </summary>
	[Export]
	public float ArenaPadding { get; set; } = 24.0f;

	/// <summary>
	/// Czas gry zliczany przez spawner (sekundy). Zatrzymuje się po śmierci gracza.
	/// </summary>
	public float ElapsedTime { get; private set; }

	/// <summary>
	/// Liczba pełnych minut gry = aktualny poziom trudności (0 na starcie).
	/// </summary>
	public int CurrentMinute => Mathf.FloorToInt(ElapsedTime / 60.0f);

	/// <summary>
	/// Numer ostatnio wygenerowanej fali.
	/// </summary>
	public int WaveNumber { get; private set; }

	private float _spawnTimer;
	private int _lastAnnouncedMinute = -1;
	private readonly RandomNumberGenerator _rng = new();

	public override void _Ready()
	{
		_rng.Randomize();
		EnemyScene ??= GD.Load<PackedScene>("res://scenes/entities/enemy.tscn");
		GameEvents.OnPlayerDied += OnPlayerDied;
	}

	public override void _ExitTree()
	{
		GameEvents.OnPlayerDied -= OnPlayerDied;
	}

	public override void _Process(double delta)
	{
		if (!Active)
		{
			return;
		}

		ElapsedTime += (float)delta;

		int minute = CurrentMinute;
		if (minute != _lastAnnouncedMinute)
		{
			_lastAnnouncedMinute = minute;
			GD.Print($"[EnemySpawner] Minuta {minute}: fala = {GetEnemiesPerWave(minute)} wrogów, " +
					 $"HP x{GetHealthMultiplier(minute):0.00}, odstęp {GetSpawnInterval(minute):0.00}s");
			GameEvents.EmitDifficultyIncreased(minute);
		}

		_spawnTimer += (float)delta;
		if (_spawnTimer >= GetSpawnInterval(minute))
		{
			_spawnTimer = 0.0f;
			SpawnWave(minute);
		}
	}

	/// <summary>
	/// Przesuwa licznik czasu gry do przodu (do testów skalowania trudności, np. skok o minutę).
	/// </summary>
	public void AdvanceTime(float seconds)
	{
		ElapsedTime += Mathf.Max(0.0f, seconds);
	}

	// --- Skalowanie trudności (SCRUM-73) ---

	/// <summary>
	/// Liczba wrogów w jednej fali dla danej minuty gry.
	/// </summary>
	public int GetEnemiesPerWave(int minute)
	{
		return Mathf.Max(1, BaseEnemiesPerWave + ExtraEnemiesPerMinute * Mathf.Max(0, minute));
	}

	/// <summary>
	/// Mnożnik punktów życia wrogów dla danej minuty gry.
	/// </summary>
	public float GetHealthMultiplier(int minute)
	{
		return 1.0f + HealthGrowthPerMinute * Mathf.Max(0, minute);
	}

	/// <summary>
	/// Odstęp między falami (sekundy) dla danej minuty gry.
	/// </summary>
	public float GetSpawnInterval(int minute)
	{
		float interval = BaseSpawnInterval * Mathf.Pow(SpawnIntervalMultiplierPerMinute, Mathf.Max(0, minute));
		return Mathf.Max(MinSpawnInterval, interval);
	}

	// --- Generowanie fal (SCRUM-72) ---

	/// <summary>
	/// Generuje falę wrogów dla podanej minuty gry, z uwzględnieniem limitu żywych wrogów.
	/// </summary>
	public void SpawnWave(int minute)
	{
		if (EnemyScene == null)
		{
			GD.PrintErr("[EnemySpawner] EnemyScene nie jest przypisana!");
			return;
		}

		int alive = GetTree().GetNodesInGroup("enemies").Count;
		int count = Mathf.Min(GetEnemiesPerWave(minute), MaxAliveEnemies - alive);
		if (count <= 0)
		{
			return;
		}

		float healthMultiplier = GetHealthMultiplier(minute);
		Node container = EnemyContainer ?? GetParent() ?? this;

		for (int i = 0; i < count; i++)
		{
			Node2D enemy = ObjectPool.Get<Node2D>(EnemyScene);
			if (enemy == null)
			{
				return;
			}

			// HP ustawiamy przed AddChild, bo wróg inicjalizuje HealthComponent w _Ready
			// (a ponownie użyty z puli w _EnterTree).
			if (enemy is Enemy scalable)
			{
				scalable.ApplyHealthMultiplier(healthMultiplier);
			}

			container.AddChild(enemy);
			enemy.GlobalPosition = GetSpawnPosition();
		}

		WaveNumber++;
		EmitSignal(SignalName.WaveSpawned, WaveNumber, count, healthMultiplier);
	}

	/// <summary>
	/// Losuje pozycję tuż za krawędzią widocznego ekranu (losowa krawędź, losowy punkt na niej).
	/// Jeśli punkt wypada poza areną, próbuje innej krawędzi, a w ostateczności przycina go do areny.
	/// </summary>
	public Vector2 GetSpawnPosition()
	{
		Rect2 view = GetVisibleWorldRect().Grow(SpawnMargin);
		Rect2 arena = ArenaBounds.Grow(-ArenaPadding);

		Vector2 point = Vector2.Zero;
		for (int attempt = 0; attempt < 8; attempt++)
		{
			point = RandomPointOnEdge(view);
			if (!ClampToArena || arena.HasPoint(point))
			{
				return point;
			}
		}

		return new Vector2(
			Mathf.Clamp(point.X, arena.Position.X, arena.End.X),
			Mathf.Clamp(point.Y, arena.Position.Y, arena.End.Y));
	}

	/// <summary>
	/// Zwraca prostokąt widocznego obszaru w koordynatach świata (uwzględnia Camera2D i zoom).
	/// </summary>
	private Rect2 GetVisibleWorldRect()
	{
		Viewport viewport = GetViewport();
		return viewport.GetCanvasTransform().AffineInverse() * viewport.GetVisibleRect();
	}

	private Vector2 RandomPointOnEdge(Rect2 rect)
	{
		float x = _rng.RandfRange(rect.Position.X, rect.End.X);
		float y = _rng.RandfRange(rect.Position.Y, rect.End.Y);

		return _rng.RandiRange(0, 3) switch
		{
			0 => new Vector2(x, rect.Position.Y), // góra
			1 => new Vector2(x, rect.End.Y),      // dół
			2 => new Vector2(rect.Position.X, y), // lewo
			_ => new Vector2(rect.End.X, y),      // prawo
		};
	}

	private void OnPlayerDied()
	{
		Active = false;
		GD.Print($"[EnemySpawner] Gracz zginął - spawner zatrzymany po {ElapsedTime:0.0}s i {WaveNumber} falach.");
	}
}
