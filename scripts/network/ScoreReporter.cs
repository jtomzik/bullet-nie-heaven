using Godot;
using System;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;
using BulletNieHeaven.Entities;
using LinqExpression = System.Linq.Expressions.Expression;

namespace BulletNieHeaven.Network;

/// <summary>
/// Automatycznie nasłuchuje zdarzenia zakończenia podejścia (GameEvents.OnRunEnded)
/// i wysyła wynik przez ApiClient (online dla zalogowanego gracza lub zapis lokalny w trybie offline).
/// Tworzony jako dziecko autoloada ApiClient, więc nie wymaga wpisu w project.godot.
/// </summary>
public partial class ScoreReporter : Node
{
	[Signal]
	public delegate void ScoreReportedEventHandler(bool sentOnline, int survivalTimeSeconds, int enemiesKilled, string statusMessage);

	private ApiClient _apiClient;
	private EventInfo _runEndedEvent;
	private Delegate _runEndedDelegate;
	private bool _isSubmitting;

	/// <summary>
	/// Informuje, czy zdarzenie GameEvents.OnRunEnded (z SCRUM-97) zostało znalezione i podpięte.
	/// </summary>
	public bool IsSubscribedToGameEvents => _runEndedDelegate != null;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		_apiClient = GetParent() as ApiClient ?? GetNodeOrNull<ApiClient>("/root/ApiClient");
		TrySubscribeToRunEnded();
	}

	public override void _ExitTree()
	{
		UnsubscribeFromRunEnded();
	}

	/// <summary>
	/// Ręczne / testowe zgłoszenie wyniku (np. ze sceny test_network.tscn przed merge'em SCRUM-97).
	/// Jeśli kontrakt GameEvents.EmitRunEnded istnieje, można też wywołać SimulateRunEnded.
	/// </summary>
	public async Task<bool> ReportRunResultAsync(float survivalTime, int kills)
	{
		if (_apiClient == null)
		{
			GD.PrintErr("[ScoreReporter] Brak referencji do ApiClient.");
			EmitSignal(SignalName.ScoreReported, false, 0, 0, "Brak ApiClient — nie można zapisać wyniku.");
			return false;
		}

		if (_isSubmitting)
		{
			GD.Print("[ScoreReporter] Zapis wyniku jest już w toku — pomijam duplikat.");
			return false;
		}

		int survivalSeconds = Mathf.Max(0, Mathf.RoundToInt(survivalTime));
		int safeKills = Mathf.Max(0, kills);

		_isSubmitting = true;
		try
		{
			bool sentOnline = await _apiClient.SubmitScore(survivalSeconds, safeKills);
			if (!IsInstanceValid(this) || !IsInsideTree())
			{
				return sentOnline;
			}

			string message = sentOnline
				? $"Wynik wysłany na serwer ({survivalSeconds}s, {safeKills} zabójstw)."
				: (string.IsNullOrWhiteSpace(ApiClient.LastErrorMessage)
					? $"Wynik zapisany lokalnie w trybie offline ({survivalSeconds}s, {safeKills} zabójstw)."
					: $"{ApiClient.LastErrorMessage} ({survivalSeconds}s, {safeKills} zabójstw).");

			GD.Print($"[ScoreReporter] {message}");
			EmitSignal(SignalName.ScoreReported, sentOnline, survivalSeconds, safeKills, message);
			return sentOnline;
		}
		finally
		{
			_isSubmitting = false;
		}
	}

	/// <summary>
	/// Wywołuje pełny przepływ OnRunEnded: jeśli SCRUM-97 jest już zmergowany, emituje prawdziwe
	/// GameEvents.EmitRunEnded(new RunResult(...)); w przeciwnym razie przekazuje dane bezpośrednio do ReportRunResultAsync.
	/// </summary>
	public async Task SimulateRunEndedAsync(float survivalTime, int kills, int level = 1, int score = 0)
	{
		MethodInfo emitMethod = typeof(GameEvents).GetMethod("EmitRunEnded", BindingFlags.Public | BindingFlags.Static);
		if (emitMethod != null && IsSubscribedToGameEvents)
		{
			ParameterInfo[] parameters = emitMethod.GetParameters();
			if (parameters.Length == 1)
			{
				Type runResultType = parameters[0].ParameterType;
				object runResult = Activator.CreateInstance(runResultType, survivalTime, kills, level, score);
				if (runResult != null)
				{
					emitMethod.Invoke(null, new[] { runResult });
					return;
				}
			}
		}

		await ReportRunResultAsync(survivalTime, kills);
	}

	private void TrySubscribeToRunEnded()
	{
		_runEndedEvent = typeof(GameEvents).GetEvent("OnRunEnded", BindingFlags.Public | BindingFlags.Static);
		if (_runEndedEvent?.EventHandlerType == null)
		{
			GD.Print("[ScoreReporter] Kontrakt GameEvents.OnRunEnded (SCRUM-97) nie jest jeszcze obecny — gotowy na ręczne wywołanie testowe.");
			return;
		}

		MethodInfo invokeMethod = _runEndedEvent.EventHandlerType.GetMethod("Invoke");
		ParameterInfo[] parameters = invokeMethod?.GetParameters();
		if (parameters == null || parameters.Length != 1)
		{
			GD.PrintErr("[ScoreReporter] Nieoczekiwana sygnatura GameEvents.OnRunEnded.");
			return;
		}

		MethodInfo handlerMethod = typeof(ScoreReporter).GetMethod(
			nameof(HandleRunEndedPayload),
			BindingFlags.Instance | BindingFlags.NonPublic);
		if (handlerMethod == null)
		{
			return;
		}

		ParameterExpression param = LinqExpression.Parameter(parameters[0].ParameterType, "result");
		LinqExpression boxedParam = LinqExpression.Convert(param, typeof(object));
		MethodCallExpression call = LinqExpression.Call(LinqExpression.Constant(this), handlerMethod, boxedParam);

		_runEndedDelegate = LinqExpression.Lambda(_runEndedEvent.EventHandlerType, call, param).Compile();
		_runEndedEvent.AddEventHandler(null, _runEndedDelegate);
		GD.Print("[ScoreReporter] Podpięto automatycznie pod GameEvents.OnRunEnded.");
	}

	private void UnsubscribeFromRunEnded()
	{
		if (_runEndedEvent != null && _runEndedDelegate != null)
		{
			_runEndedEvent.RemoveEventHandler(null, _runEndedDelegate);
			_runEndedDelegate = null;
			_runEndedEvent = null;
		}
	}

	private void HandleRunEndedPayload(object runResult)
	{
		if (runResult == null)
		{
			GD.PrintErr("[ScoreReporter] Otrzymano pusty RunResult z OnRunEnded.");
			return;
		}

		Type type = runResult.GetType();
		float survivalTime = ReadFloatProperty(type, runResult, "SurvivalTime", "SurvivalTimeInSeconds");
		int kills = ReadIntProperty(type, runResult, "Kills", "EnemiesKilled");

		_ = ReportRunResultAsync(survivalTime, kills);
	}

	private static float ReadFloatProperty(Type type, object instance, params string[] names)
	{
		foreach (string name in names)
		{
			PropertyInfo prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
			if (prop != null && prop.CanRead)
			{
				object value = prop.GetValue(instance);
				if (value is float f) return f;
				if (value is double d) return (float)d;
				if (value is int i) return i;
			}
		}
		return 0f;
	}

	private static int ReadIntProperty(Type type, object instance, params string[] names)
	{
		foreach (string name in names)
		{
			PropertyInfo prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
			if (prop != null && prop.CanRead)
			{
				object value = prop.GetValue(instance);
				if (value is int i) return i;
				if (value is float f) return Mathf.RoundToInt(f);
			}
		}
		return 0;
	}
}
