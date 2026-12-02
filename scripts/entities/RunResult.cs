namespace BulletNieHeaven.Entities;

/// <summary>
/// Podsumowanie zakończonego podejścia (runu). Liczy je GameManager po śmierci gracza
/// i przekazuje w GameEvents.OnRunEnded: ekran Game Over je wyświetla, a backend wysyła wynik.
/// </summary>
public sealed class RunResult
{
	/// <summary>Czas przetrwania w sekundach.</summary>
	public float SurvivalTime { get; }

	/// <summary>Liczba pokonanych przeciwników.</summary>
	public int Kills { get; }

	/// <summary>Poziom gracza w chwili śmierci.</summary>
	public int Level { get; }

	/// <summary>Wynik punktowy podejścia.</summary>
	public int Score { get; }

	public RunResult(float survivalTime, int kills, int level, int score)
	{
		SurvivalTime = survivalTime;
		Kills = kills;
		Level = level;
		Score = score;
	}

	public override string ToString() =>
		$"RunResult(czas={SurvivalTime:0.0}s, zabójstwa={Kills}, poziom={Level}, wynik={Score})";
}
