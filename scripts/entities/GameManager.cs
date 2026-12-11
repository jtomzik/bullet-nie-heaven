using Godot;

namespace BulletNieHeaven.Entities;

/// <summary>
/// Stany gry kontrolowane przez <see cref="GameManager"/>.
/// </summary>
public enum GameState
{
	/// <summary>Menu główne, brak trwającego podejścia.</summary>
	Menu,

	/// <summary>Trwa rozgrywka.</summary>
	Playing,

	/// <summary>Pauza na wybór ulepszenia po awansie.</summary>
	Paused,

	/// <summary>Gracz zginął, wyświetlany jest ekran końca gry.</summary>
	GameOver,

	/// <summary>Pauza z menu pauzy (gracz sam zatrzymał grę), patrz <see cref="GameManager.PauseGame"/>.</summary>
	MenuPaused,
}

/// <summary>
/// Zarządca stanu gry (singleton, autoload podpinany w SCRUM-100).
/// Pauzuje drzewo sceny po awansie (OnPlayerLeveledUp) i wznawia je po wyborze ulepszenia
/// (OnUpgradeChosen). Liczy czas przetrwania i zabójstwa, a po śmierci gracza (OnPlayerDied)
/// tworzy RunResult, emituje OnRunEnded i pauzuje grę.
/// Menu pauzy zatrzymuje i wznawia grę przez <see cref="PauseGame"/> / <see cref="ResumeGame"/>
/// (stan <see cref="GameState.MenuPaused"/>), oddzielnie od pauzy na wybór ulepszenia
/// (stan <see cref="GameState.Paused"/>).
/// UI tylko wyświetla stan, pauzą steruje wyłącznie ten węzeł.
/// </summary>
public partial class GameManager : Node
{
	/// <summary>Punkty za każdego pokonanego wroga.</summary>
	public const int ScorePerKill = 10;

	/// <summary>Punkty za każdą pełną sekundę przetrwania.</summary>
	public const int ScorePerSecond = 1;

	/// <summary>Punkty za każdy zdobyty poziom powyżej pierwszego.</summary>
	public const int ScorePerLevel = 50;

	/// <summary>Sygnał zmiany stanu gry (np. dla menu pauzy).</summary>
	[Signal]
	public delegate void StateChangedEventHandler(GameState newState);

	/// <summary>Aktywna instancja zarządcy (autoload).</summary>
	public static GameManager Instance { get; private set; }

	/// <summary>Scena menu głównego, do której wraca <see cref="ReturnToMenu"/>.</summary>
	[Export(PropertyHint.File, "*.tscn")]
	public string MenuScenePath { get; set; } = "res://scenes/UI/MainMenu.tscn";

	/// <summary>Scena rozgrywki uruchamiana przez <see cref="StartNewRun"/>.</summary>
	[Export(PropertyHint.File, "*.tscn")]
	public string GameScenePath { get; set; } = "res://scenes/main.tscn";

	/// <summary>Aktualny stan gry.</summary>
	public GameState State { get; private set; } = GameState.Menu;

	/// <summary>Czas przetrwania w bieżącym podejściu (sekundy, bez pauz).</summary>
	public float SurvivalTime { get; private set; }

	/// <summary>Liczba pokonanych wrogów w bieżącym podejściu.</summary>
	public int Kills { get; private set; }

	/// <summary>Aktualny poziom gracza w bieżącym podejściu.</summary>
	public int Level { get; private set; } = 1;

	/// <summary>Czy gra jest zatrzymana z menu pauzy (a nie na wybór ulepszenia).</summary>
	public bool IsMenuPaused => State == GameState.MenuPaused;

	/// <summary>Wynik ostatniego zakończonego podejścia (null przed pierwszą śmiercią).</summary>
	public RunResult LastResult { get; private set; }

	private Node _trackedPlayer;

	public override void _EnterTree()
	{
		if (Instance != null && Instance != this)
		{
			GD.PrintErr("[GameManager] Druga instancja GameManagera zostanie usunięta.");
			QueueFree();
			return;
		}

		Instance = this;

		// Zarządca musi działać także wtedy, gdy drzewo sceny jest zapauzowane.
		ProcessMode = ProcessModeEnum.Always;

		GameEvents.OnPlayerLeveledUp += OnPlayerLeveledUp;
		GameEvents.OnUpgradeChosen += OnUpgradeChosen;
		GameEvents.OnPlayerDied += OnPlayerDied;
		GameEvents.OnEnemyDied += OnEnemyDied;
		GameEvents.OnXpChanged += OnXpChanged;
	}

	public override void _ExitTree()
	{
		if (Instance != this)
		{
			return;
		}

		GameEvents.OnPlayerLeveledUp -= OnPlayerLeveledUp;
		GameEvents.OnUpgradeChosen -= OnUpgradeChosen;
		GameEvents.OnPlayerDied -= OnPlayerDied;
		GameEvents.OnEnemyDied -= OnEnemyDied;
		GameEvents.OnXpChanged -= OnXpChanged;
		Instance = null;

		// Autoload opuszcza drzewo przy zamykaniu gry: usuwamy węzły czekające w puli,
		// żeby Godot nie zgłaszał osieroconych węzłów.
		ObjectPool.Clear();
	}

	public override void _Process(double delta)
	{
		Node player = GetTree().GetFirstNodeInGroup("player");

		// Pojawił się nowy gracz (start z menu, restart sceny lub uruchomienie sceny rozgrywki
		// prosto z edytora): zaczynamy nowe podejście.
		if (player != null && player != _trackedPlayer && State is GameState.Menu or GameState.GameOver)
		{
			_trackedPlayer = player;
			BeginRun();
		}
		// Gracz zniknął (zmiana sceny na menu, także przyciskiem „Menu” z ekranu końca gry,
		// który nie woła ReturnToMenu): zdejmujemy pauzę i wracamy do stanu menu.
		else if (player == null && State is GameState.Playing or GameState.Paused or GameState.MenuPaused or GameState.GameOver)
		{
			_trackedPlayer = null;
			SetPaused(false);
			ChangeState(GameState.Menu);
		}

		if (State == GameState.Playing && !GetTree().Paused)
		{
			SurvivalTime += (float)delta;
		}
	}

	/// <summary>
	/// Wczytuje scenę rozgrywki i zaczyna nowe podejście (przycisk Start lub „Zagraj ponownie”).
	/// </summary>
	public void StartNewRun()
	{
		SetPaused(false);
		ChangeState(GameState.Menu);
		GetTree().ChangeSceneToFile(GameScenePath);
	}

	/// <summary>
	/// Wraca do menu głównego (przycisk „Menu” na ekranie końca gry).
	/// </summary>
	public void ReturnToMenu()
	{
		SetPaused(false);
		ChangeState(GameState.Menu);
		GetTree().ChangeSceneToFile(MenuScenePath);
	}

	/// <summary>
	/// Zatrzymuje grę z menu pauzy. Działa tylko w trakcie rozgrywki: nie zatrzymuje gry,
	/// gdy otwarte jest okno wyboru ulepszenia, po śmierci gracza ani w menu głównym.
	/// </summary>
	/// <returns>true, jeśli gra została zatrzymana.</returns>
	public bool PauseGame()
	{
		if (State != GameState.Playing)
		{
			return false;
		}

		SetPaused(true);
		ChangeState(GameState.MenuPaused);
		return true;
	}

	/// <summary>
	/// Wznawia grę zatrzymaną przez <see cref="PauseGame"/>. Nie zdejmuje pauzy na wybór
	/// ulepszenia (tę zdejmuje dopiero wybór karty, OnUpgradeChosen).
	/// </summary>
	/// <returns>true, jeśli gra została wznowiona.</returns>
	public bool ResumeGame()
	{
		if (State != GameState.MenuPaused)
		{
			return false;
		}

		SetPaused(false);
		ChangeState(GameState.Playing);
		return true;
	}

	/// <summary>
	/// Przełącza pauzę z menu (np. pod klawisz Esc): zatrzymuje grę w trakcie rozgrywki
	/// albo wznawia ją, gdy jest zatrzymana z menu pauzy.
	/// </summary>
	/// <returns>true, jeśli stan pauzy się zmienił.</returns>
	public bool TogglePause() => IsMenuPaused ? ResumeGame() : PauseGame();

	/// <summary>
	/// Liczy wynik podejścia: zabójstwa, czas przetrwania i zdobyte poziomy.
	/// </summary>
	public static int CalculateScore(float survivalTime, int kills, int level) =>
		kills * ScorePerKill
		+ Mathf.FloorToInt(survivalTime) * ScorePerSecond
		+ Mathf.Max(0, level - 1) * ScorePerLevel;

	private void BeginRun()
	{
		SurvivalTime = 0.0f;
		Kills = 0;
		Level = 1;
		SetPaused(false);
		ChangeState(GameState.Playing);
		GD.Print("[GameManager] Start podejścia.");
	}

	private void OnPlayerLeveledUp(int newLevel, Upgrades.UpgradeDefinition[] options)
	{
		Level = newLevel;
		if (State != GameState.Playing)
		{
			return;
		}

		SetPaused(true);
		ChangeState(GameState.Paused);
	}

	private void OnUpgradeChosen(string upgradeId)
	{
		if (State != GameState.Paused)
		{
			return;
		}

		SetPaused(false);
		ChangeState(GameState.Playing);
	}

	private void OnEnemyDied(Vector2 position)
	{
		if (State == GameState.Playing)
		{
			Kills++;
		}
	}

	private void OnXpChanged(int currentXp, int requiredXp, int level)
	{
		Level = level;
	}

	private void OnPlayerDied()
	{
		if (State is not (GameState.Playing or GameState.Paused))
		{
			return;
		}

		LastResult = new RunResult(SurvivalTime, Kills, Level, CalculateScore(SurvivalTime, Kills, Level));
		GD.Print($"[GameManager] Koniec gry: {LastResult}");

		SetPaused(true);
		ChangeState(GameState.GameOver);
		GameEvents.EmitRunEnded(LastResult);
	}

	private void SetPaused(bool paused)
	{
		if (IsInsideTree())
		{
			GetTree().Paused = paused;
		}
	}

	private void ChangeState(GameState newState)
	{
		if (State == newState)
		{
			return;
		}

		GD.Print($"[GameManager] Stan: {State} -> {newState}");
		State = newState;
		EmitSignal(SignalName.StateChanged, Variant.From(newState));
	}
}
