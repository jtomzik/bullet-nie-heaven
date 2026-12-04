using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BulletNieHeaven.UI.Network;

/// <summary>
/// Panel rankingu TOP 10 graczy pobieranego przez ApiClient (/root/ApiClient).
/// Obsługuje tryb online oraz automatyczny komunikat i fallback do wyników lokalnych w trybie offline.
/// </summary>
public partial class LeaderboardPanel : Control
{
	[Signal]
	public delegate void ClosedEventHandler();

	[Export] public bool FreeOnClose { get; set; } = true;

	[ExportGroup("UI References")]
	[Export] private Label _statusLabel;
	[Export] private Control _tableHeaderRow;
	[Export] private ScrollContainer _scrollContainer;
	[Export] private VBoxContainer _rowsContainer;
	[Export] private Label _emptyLabel;
	[Export] private Button _refreshButton;
	[Export] private Button _headerCloseButton;
	[Export] private Button _footerCloseButton;

	private static readonly Color ColorSuccess = new Color(0.35f, 0.88f, 0.48f);
	private static readonly Color ColorWarning = new Color(0.95f, 0.72f, 0.28f);
	private static readonly Color ColorError = new Color(0.95f, 0.35f, 0.35f);
	private static readonly Color ColorInfo = new Color(0.78f, 0.82f, 0.9f);

	private static readonly Color ColorGold = new Color(1.0f, 0.84f, 0.28f);
	private static readonly Color ColorSilver = new Color(0.82f, 0.86f, 0.92f);
	private static readonly Color ColorBronze = new Color(0.86f, 0.56f, 0.32f);

	private static readonly Color RowBgEven = new Color(0.15f, 0.17f, 0.22f, 0.95f);
	private static readonly Color RowBgOdd = new Color(0.13f, 0.14f, 0.19f, 0.95f);
	private static readonly Color RowBgCurrentUser = new Color(0.19f, 0.27f, 0.38f, 0.98f);

	private ApiClient _apiClient;
	private bool _isLoading;

	public override void _Ready()
	{
		ResolveNodes();
		_apiClient = GetNodeOrNull<ApiClient>("/root/ApiClient");

		if (_refreshButton != null)
			_refreshButton.Pressed += OnRefreshPressed;
		if (_headerCloseButton != null)
			_headerCloseButton.Pressed += OnClosePressed;
		if (_footerCloseButton != null)
			_footerCloseButton.Pressed += OnClosePressed;

		if (_apiClient == null)
		{
			SetStatus("Brak autoloada /root/ApiClient.", ColorError);
			ShowEmptyState("Nie można załadować rankingu — brak konfiguracji ApiClient.");
			if (_refreshButton != null)
				_refreshButton.Disabled = true;
			return;
		}

		_ = RefreshScoresAsync();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("ui_cancel"))
		{
			GetViewport().SetInputAsHandled();
			OnClosePressed();
		}
	}

	public async Task RefreshScoresAsync()
	{
		if (_isLoading || _apiClient == null) return;

		_isLoading = true;
		if (_refreshButton != null)
			_refreshButton.Disabled = true;

		SetStatus("Pobieranie rankingu TOP 10...", ColorInfo);
		ClearRows();

		List<ScoreEntry> scores = await _apiClient.GetTop10Scores();
		if (!IsInstanceValid(this) || !IsInsideTree()) return;

		_isLoading = false;
		if (_refreshButton != null)
			_refreshButton.Disabled = false;

		bool online = ApiClient.IsServerOnline;
		if (online)
		{
			SetStatus("Serwer: ONLINE — globalny ranking TOP 10", ColorSuccess);
		}
		else
		{
			string offlineMsg = string.IsNullOrWhiteSpace(ApiClient.LastErrorMessage)
				? "Tryb OFFLINE — serwer nie odpowiada. Wyświetlono lokalne wyniki."
				: ApiClient.LastErrorMessage;
			SetStatus(offlineMsg, ColorWarning);
		}

		if (scores == null || scores.Count == 0)
		{
			string emptyText = online
				? "Brak zapisanych wyników w rankingu. Zagraj rundę, aby pojawić się na liście!"
				: "Serwer nie odpowiada i brak lokalnie zapisanych wyników.";
			ShowEmptyState(emptyText);
			return;
		}

		PopulateRows(scores);
	}

	private void ResolveNodes()
	{
		const string root = "CenterContainer/PanelContainer/MarginContainer/VBoxContainer";

		_statusLabel ??= GetNodeOrNull<Label>($"{root}/StatusLabel");
		_tableHeaderRow ??= GetNodeOrNull<Control>($"{root}/TableHeaderRow");
		_scrollContainer ??= GetNodeOrNull<ScrollContainer>($"{root}/ScrollContainer");
		_rowsContainer ??= GetNodeOrNull<VBoxContainer>($"{root}/ScrollContainer/RowsContainer");
		_emptyLabel ??= GetNodeOrNull<Label>($"{root}/EmptyLabel");
		_refreshButton ??= GetNodeOrNull<Button>($"{root}/FooterButtons/RefreshButton");
		_headerCloseButton ??= GetNodeOrNull<Button>($"{root}/HeaderRow/CloseButton");
		_footerCloseButton ??= GetNodeOrNull<Button>($"{root}/FooterButtons/CloseButton");
	}

	private void OnRefreshPressed()
	{
		_ = RefreshScoresAsync();
	}

	private void OnClosePressed()
	{
		EmitSignal(SignalName.Closed);
		if (FreeOnClose)
		{
			QueueFree();
		}
		else
		{
			Hide();
		}
	}

	private void ClearRows()
	{
		if (_rowsContainer == null) return;

		foreach (Node child in _rowsContainer.GetChildren())
		{
			child.QueueFree();
		}
	}

	private void ShowEmptyState(string message)
	{
		if (_tableHeaderRow != null)
			_tableHeaderRow.Visible = false;
		if (_scrollContainer != null)
			_scrollContainer.Visible = false;
		if (_emptyLabel != null)
		{
			_emptyLabel.Text = message;
			_emptyLabel.Visible = true;
		}
	}

	private void PopulateRows(List<ScoreEntry> scores)
	{
		if (_rowsContainer == null) return;

		if (_tableHeaderRow != null)
			_tableHeaderRow.Visible = true;
		if (_scrollContainer != null)
			_scrollContainer.Visible = true;
		if (_emptyLabel != null)
			_emptyLabel.Visible = false;

		int count = Mathf.Min(scores.Count, 10);
		for (int i = 0; i < count; i++)
		{
			ScoreEntry entry = scores[i];
			bool isCurrentUser = ApiClient.IsLoggedIn
				&& !string.IsNullOrEmpty(entry.Username)
				&& entry.Username == ApiClient.CurrentUsername;

			PanelContainer rowCard = CreateRowCard(i + 1, entry, isCurrentUser);
			_rowsContainer.AddChild(rowCard);
		}
	}

	private static PanelContainer CreateRowCard(int rank, ScoreEntry entry, bool isCurrentUser)
	{
		var panel = new PanelContainer();
		panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;

		var style = new StyleBoxFlat
		{
			BgColor = isCurrentUser ? RowBgCurrentUser : (rank % 2 == 1 ? RowBgEven : RowBgOdd),
			CornerRadiusTopLeft = 6,
			CornerRadiusTopRight = 6,
			CornerRadiusBottomRight = 6,
			CornerRadiusBottomLeft = 6,
			ContentMarginLeft = 10,
			ContentMarginRight = 10,
			ContentMarginTop = 6,
			ContentMarginBottom = 6
		};

		if (isCurrentUser)
		{
			style.BorderWidthLeft = 1;
			style.BorderWidthTop = 1;
			style.BorderWidthRight = 1;
			style.BorderWidthBottom = 1;
			style.BorderColor = new Color(0.42f, 0.68f, 0.96f, 0.9f);
		}

		panel.AddThemeStyleboxOverride("panel", style);

		var hbox = new HBoxContainer();
		hbox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		panel.AddChild(hbox);

		var rankLabel = new Label
		{
			Text = $"{rank}.",
			CustomMinimumSize = new Vector2(44, 0)
		};
		if (rank == 1) rankLabel.AddThemeColorOverride("font_color", ColorGold);
		else if (rank == 2) rankLabel.AddThemeColorOverride("font_color", ColorSilver);
		else if (rank == 3) rankLabel.AddThemeColorOverride("font_color", ColorBronze);
		hbox.AddChild(rankLabel);

		string displayName = string.IsNullOrWhiteSpace(entry.Username) ? "Nieznany gracz" : entry.Username;
		if (isCurrentUser)
		{
			displayName += " (Ty)";
		}

		var nameLabel = new Label
		{
			Text = displayName,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
		};
		hbox.AddChild(nameLabel);

		var timeLabel = new Label
		{
			Text = FormatTime(entry.SurvivalTimeInSeconds),
			CustomMinimumSize = new Vector2(90, 0),
			HorizontalAlignment = HorizontalAlignment.Right
		};
		hbox.AddChild(timeLabel);

		var killsLabel = new Label
		{
			Text = entry.EnemiesKilled.ToString(),
			CustomMinimumSize = new Vector2(96, 0),
			HorizontalAlignment = HorizontalAlignment.Right
		};
		hbox.AddChild(killsLabel);

		return panel;
	}

	private static string FormatTime(int totalSeconds)
	{
		int safeSeconds = Mathf.Max(0, totalSeconds);
		int minutes = safeSeconds / 60;
		int seconds = safeSeconds % 60;
		return $"{minutes:D2}:{seconds:D2}";
	}

	private void SetStatus(string text, Color color)
	{
		if (_statusLabel == null) return;
		_statusLabel.Text = text;
		_statusLabel.AddThemeColorOverride("font_color", color);
	}
}
