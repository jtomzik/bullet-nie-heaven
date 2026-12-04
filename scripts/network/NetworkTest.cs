using Godot;
using BulletNieHeaven.UI.Network;

public partial class NetworkTest : Control
{
	private const string LoginPanelScenePath = "res://scenes/UI/network/LoginPanel.tscn";
	private const string LeaderboardPanelScenePath = "res://scenes/UI/network/LeaderboardPanel.tscn";

	private Label _authStatusLabel;
	private Label _statusLabel;
	private SpinBox _survivalTimeSpinBox;
	private SpinBox _killsSpinBox;
	private ApiClient _apiClient;
	private LoginPanel _activeLoginPanel;
	private LeaderboardPanel _activeLeaderboardPanel;

	public override async void _Ready()
	{
		_authStatusLabel = GetNode<Label>("MarginContainer/VBoxContainer/AuthStatusLabel");
		_statusLabel = GetNode<Label>("MarginContainer/VBoxContainer/StatusLabel");
		_survivalTimeSpinBox = GetNode<SpinBox>("MarginContainer/VBoxContainer/RunInputsRow/SurvivalTimeSpinBox");
		_killsSpinBox = GetNode<SpinBox>("MarginContainer/VBoxContainer/RunInputsRow/KillsSpinBox");

		_apiClient = GetNode<ApiClient>("/root/ApiClient");

		GetNode<Button>("MarginContainer/VBoxContainer/OpenLoginPanelButton").Pressed += OnOpenLoginPanelPressed;
		GetNode<Button>("MarginContainer/VBoxContainer/OpenLeaderboardPanelButton").Pressed += OnOpenLeaderboardPanelPressed;
		GetNode<Button>("MarginContainer/VBoxContainer/SimulateRunEndedButton").Pressed += OnSimulateRunEndedPressed;
		GetNode<Button>("MarginContainer/VBoxContainer/SubmitScoreButton").Pressed += OnSubmitScorePressed;
		GetNode<Button>("MarginContainer/VBoxContainer/GetScoresButton").Pressed += OnGetScoresPressed;

		if (_apiClient?.Reporter != null)
		{
			_apiClient.Reporter.ScoreReported += OnScoreReported;
		}

		UpdateAuthStatusLabel();

		// Automatyczny test połączenia przy starcie sceny
		_statusLabel.Text = "Status: Łączenie z serwerem...";
		bool online = await _apiClient.Ping();
		if (!IsInstanceValid(this) || !IsInsideTree()) return;

		_statusLabel.Text = online ? "Status: Serwer ONLINE" : "Status: Serwer OFFLINE";
	}

	public override void _ExitTree()
	{
		if (_apiClient?.Reporter != null && IsInstanceValid(_apiClient.Reporter))
		{
			_apiClient.Reporter.ScoreReported -= OnScoreReported;
		}
	}

	private void OnOpenLoginPanelPressed()
	{
		if (_activeLoginPanel != null && IsInstanceValid(_activeLoginPanel))
		{
			return;
		}

		if (!ResourceLoader.Exists(LoginPanelScenePath))
		{
			_statusLabel.Text = $"Status: Nie znaleziono sceny {LoginPanelScenePath}";
			return;
		}

		var scene = GD.Load<PackedScene>(LoginPanelScenePath);
		if (scene == null)
		{
			_statusLabel.Text = "Status: Nie udało się załadować LoginPanel.tscn";
			return;
		}

		_activeLoginPanel = scene.Instantiate<LoginPanel>();
		_activeLoginPanel.LoginSucceeded += username =>
		{
			UpdateAuthStatusLabel();
			_statusLabel.Text = $"Status: Zalogowano jako {username} (ID: {ApiClient.CurrentUserId}).";
		};
		_activeLoginPanel.LoggedOut += () =>
		{
			UpdateAuthStatusLabel();
			_statusLabel.Text = "Status: Wylogowano.";
		};
		_activeLoginPanel.Closed += () =>
		{
			_activeLoginPanel = null;
			UpdateAuthStatusLabel();
		};

		AddChild(_activeLoginPanel);
	}

	private void OnOpenLeaderboardPanelPressed()
	{
		if (_activeLeaderboardPanel != null && IsInstanceValid(_activeLeaderboardPanel))
		{
			return;
		}

		if (!ResourceLoader.Exists(LeaderboardPanelScenePath))
		{
			_statusLabel.Text = $"Status: Nie znaleziono sceny {LeaderboardPanelScenePath}";
			return;
		}

		var scene = GD.Load<PackedScene>(LeaderboardPanelScenePath);
		if (scene == null)
		{
			_statusLabel.Text = "Status: Nie udało się załadować LeaderboardPanel.tscn";
			return;
		}

		_activeLeaderboardPanel = scene.Instantiate<LeaderboardPanel>();
		_activeLeaderboardPanel.Closed += () =>
		{
			_activeLeaderboardPanel = null;
		};

		AddChild(_activeLeaderboardPanel);
	}

	private void UpdateAuthStatusLabel()
	{
		if (_authStatusLabel == null) return;

		_authStatusLabel.Text = ApiClient.IsLoggedIn
			? $"Konto: {ApiClient.CurrentUsername} (ID: {ApiClient.CurrentUserId})"
			: "Konto: Niezalogowano (tryb gościa / offline)";
	}

	private async void OnSimulateRunEndedPressed()
	{
		if (_apiClient?.Reporter == null)
		{
			_statusLabel.Text = "Status: Brak ScoreReporter pod /root/ApiClient.";
			return;
		}

		float survivalTime = _survivalTimeSpinBox != null ? (float)_survivalTimeSpinBox.Value : 185f;
		int kills = _killsSpinBox != null ? (int)_killsSpinBox.Value : 64;

		_statusLabel.Text = $"Status: Symulacja OnRunEnded ({survivalTime:0}s, {kills} zabójstw)...";
		await _apiClient.Reporter.SimulateRunEndedAsync(survivalTime, kills);
	}

	private void OnScoreReported(bool sentOnline, int survivalTimeSeconds, int enemiesKilled, string statusMessage)
	{
		if (!IsInstanceValid(this) || !IsInsideTree()) return;

		string mode = sentOnline ? "ONLINE" : "OFFLINE/LOKALNIE";
		_statusLabel.Text = $"ScoreReporter [{mode}]: {statusMessage}";
	}

	private async void OnSubmitScorePressed()
	{
		_statusLabel.Text = "Status: Wysyłanie wyniku...";
		bool sentOnline = await _apiClient.SubmitScore(120, 45);
		if (!IsInstanceValid(this) || !IsInsideTree()) return;

		_statusLabel.Text = sentOnline
			? "Status: Wynik zapisany ONLINE (i lokalnie)!"
			: "Status: Tryb OFFLINE / brak logowania - wynik zapisany lokalnie.";
	}

	private async void OnGetScoresPressed()
	{
		_statusLabel.Text = "Status: Pobieranie wyników...";
		var scores = await _apiClient.GetTop10Scores();
		if (!IsInstanceValid(this) || !IsInsideTree()) return;

		if (scores.Count == 0)
		{
			_statusLabel.Text = "Status: Brak wyników.";
			return;
		}

		string header = ApiClient.IsServerOnline ? "TOP 10 (ONLINE):\n" : "TOP 10 (OFFLINE - LOKALNE):\n";
		for (int i = 0; i < scores.Count; i++)
		{
			header += $"{i + 1}. {scores[i].Username} - {scores[i].SurvivalTimeInSeconds}s ({scores[i].EnemiesKilled} zabitych)\n";
		}
		_statusLabel.Text = header;
	}
}
