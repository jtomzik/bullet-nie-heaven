using Godot;
using System.Threading.Tasks;

namespace BulletNieHeaven.UI.Network;

/// <summary>
/// Panel logowania i rejestracji gracza spięty z singletonem ApiClient (/root/ApiClient).
/// Przeznaczony do samodzielnego wyświetlania jako nakładka (np. z MainMenu lub test_network.tscn).
/// </summary>
public partial class LoginPanel : Control
{
	[Signal]
	public delegate void LoginSucceededEventHandler(string username);

	[Signal]
	public delegate void LoggedOutEventHandler();

	[Signal]
	public delegate void ClosedEventHandler();

	[Export] public bool FreeOnClose { get; set; } = true;

	[ExportGroup("UI References")]
	[Export] private Label _serverStatusLabel;
	[Export] private Control _formContainer;
	[Export] private LineEdit _usernameInput;
	[Export] private LineEdit _passwordInput;
	[Export] private Button _loginButton;
	[Export] private Button _registerButton;
	[Export] private Control _loggedInContainer;
	[Export] private Label _loggedInInfoLabel;
	[Export] private Button _logoutButton;
	[Export] private Label _messageLabel;
	[Export] private Button _headerCloseButton;
	[Export] private Button _footerCloseButton;

	private static readonly Color ColorError = new Color(0.95f, 0.35f, 0.35f);
	private static readonly Color ColorSuccess = new Color(0.35f, 0.88f, 0.48f);
	private static readonly Color ColorWarning = new Color(0.95f, 0.72f, 0.28f);
	private static readonly Color ColorInfo = new Color(0.78f, 0.82f, 0.9f);

	private ApiClient _apiClient;
	private bool _isBusy;

	public override void _Ready()
	{
		ResolveNodes();
		_apiClient = GetNodeOrNull<ApiClient>("/root/ApiClient");

		if (_loginButton != null)
			_loginButton.Pressed += OnLoginPressed;
		if (_registerButton != null)
			_registerButton.Pressed += OnRegisterPressed;
		if (_logoutButton != null)
			_logoutButton.Pressed += OnLogoutPressed;
		if (_headerCloseButton != null)
			_headerCloseButton.Pressed += OnClosePressed;
		if (_footerCloseButton != null)
			_footerCloseButton.Pressed += OnClosePressed;

		if (_usernameInput != null)
			_usernameInput.TextSubmitted += _ => _passwordInput?.GrabFocus();
		if (_passwordInput != null)
			_passwordInput.TextSubmitted += _ => OnLoginPressed();

		RefreshAuthView();
		ClearMessage();

		if (_apiClient == null)
		{
			SetServerStatus("Serwer: brak autoloada ApiClient", ColorError);
			ShowMessage("Nie znaleziono /root/ApiClient. Sprawdź konfigurację Autoload.", ColorError);
			SetBusy(true);
			return;
		}

		if (!ApiClient.IsLoggedIn)
		{
			_usernameInput?.GrabFocus();
		}

		_ = CheckServerStatusAsync();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("ui_cancel"))
		{
			GetViewport().SetInputAsHandled();
			OnClosePressed();
		}
	}

	private void ResolveNodes()
	{
		const string root = "CenterContainer/PanelContainer/MarginContainer/VBoxContainer";

		_serverStatusLabel ??= GetNodeOrNull<Label>($"{root}/ServerStatusLabel");
		_formContainer ??= GetNodeOrNull<Control>($"{root}/FormContainer");
		_usernameInput ??= GetNodeOrNull<LineEdit>($"{root}/FormContainer/UsernameInput");
		_passwordInput ??= GetNodeOrNull<LineEdit>($"{root}/FormContainer/PasswordInput");
		_loginButton ??= GetNodeOrNull<Button>($"{root}/FormContainer/ActionButtons/LoginButton");
		_registerButton ??= GetNodeOrNull<Button>($"{root}/FormContainer/ActionButtons/RegisterButton");
		_loggedInContainer ??= GetNodeOrNull<Control>($"{root}/LoggedInContainer");
		_loggedInInfoLabel ??= GetNodeOrNull<Label>($"{root}/LoggedInContainer/LoggedInInfoLabel");
		_logoutButton ??= GetNodeOrNull<Button>($"{root}/LoggedInContainer/LogoutButton");
		_messageLabel ??= GetNodeOrNull<Label>($"{root}/MessageLabel");
		_headerCloseButton ??= GetNodeOrNull<Button>($"{root}/HeaderRow/CloseButton");
		_footerCloseButton ??= GetNodeOrNull<Button>($"{root}/FooterCloseButton");
	}

	private async Task CheckServerStatusAsync()
	{
		SetServerStatus("Sprawdzanie połączenia z serwerem...", ColorInfo);
		bool online = await _apiClient.Ping();
		if (!IsInstanceValid(this) || !IsInsideTree()) return;

		if (online)
		{
			SetServerStatus("Serwer: ONLINE", ColorSuccess);
		}
		else
		{
			SetServerStatus("Serwer: OFFLINE (uruchom backend, aby się zalogować)", ColorWarning);
		}
	}

	private async void OnLoginPressed()
	{
		if (_isBusy || _apiClient == null) return;

		string username = _usernameInput?.Text.Trim() ?? string.Empty;
		string password = _passwordInput?.Text ?? string.Empty;

		if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
		{
			ShowMessage("Wpisz nazwę użytkownika i hasło.", ColorError);
			return;
		}

		SetBusy(true);
		ShowMessage("Logowanie w toku...", ColorInfo);

		bool success = await _apiClient.Login(username, password);
		if (!IsInstanceValid(this) || !IsInsideTree()) return;

		SetBusy(false);

		if (success)
		{
			SetServerStatus("Serwer: ONLINE", ColorSuccess);
			if (_passwordInput != null)
				_passwordInput.Text = string.Empty;

			RefreshAuthView();
			ShowMessage($"Zalogowano jako {ApiClient.CurrentUsername}!", ColorSuccess);
			EmitSignal(SignalName.LoginSucceeded, ApiClient.CurrentUsername);
		}
		else
		{
			UpdateServerStatusFromClient();
			string errorMsg = string.IsNullOrWhiteSpace(ApiClient.LastErrorMessage)
				? "Błąd logowania. Sprawdź dane i spróbuj ponownie."
				: ApiClient.LastErrorMessage;
			ShowMessage(errorMsg, ColorError);
		}
	}

	private async void OnRegisterPressed()
	{
		if (_isBusy || _apiClient == null) return;

		string username = _usernameInput?.Text.Trim() ?? string.Empty;
		string password = _passwordInput?.Text ?? string.Empty;

		if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
		{
			ShowMessage("Wpisz nazwę użytkownika i hasło.", ColorError);
			return;
		}

		if (username.Length < 3)
		{
			ShowMessage("Nazwa użytkownika musi mieć co najmniej 3 znaki.", ColorError);
			return;
		}

		if (password.Length < 4)
		{
			ShowMessage("Hasło musi mieć co najmniej 4 znaki.", ColorError);
			return;
		}

		SetBusy(true);
		ShowMessage("Rejestracja konta...", ColorInfo);

		bool success = await _apiClient.Register(username, password);
		if (!IsInstanceValid(this) || !IsInsideTree()) return;

		SetBusy(false);

		if (success)
		{
			SetServerStatus("Serwer: ONLINE", ColorSuccess);
			ShowMessage("Konto zostało utworzone! Możesz się teraz zalogować.", ColorSuccess);
		}
		else
		{
			UpdateServerStatusFromClient();
			string errorMsg = string.IsNullOrWhiteSpace(ApiClient.LastErrorMessage)
				? "Błąd rejestracji. Spróbuj ponownie."
				: ApiClient.LastErrorMessage;
			ShowMessage(errorMsg, ColorError);
		}
	}

	private void OnLogoutPressed()
	{
		if (_isBusy || _apiClient == null) return;

		_apiClient.Logout();
		RefreshAuthView();
		ShowMessage("Wylogowano pomyślnie.", ColorInfo);
		EmitSignal(SignalName.LoggedOut);
		_usernameInput?.GrabFocus();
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

	private void RefreshAuthView()
	{
		bool loggedIn = ApiClient.IsLoggedIn;

		if (_formContainer != null)
			_formContainer.Visible = !loggedIn;

		if (_loggedInContainer != null)
			_loggedInContainer.Visible = loggedIn;

		if (loggedIn && _loggedInInfoLabel != null)
		{
			_loggedInInfoLabel.Text = $"Zalogowano jako: {ApiClient.CurrentUsername} (ID: {ApiClient.CurrentUserId})";
		}
	}

	private void SetBusy(bool busy)
	{
		_isBusy = busy;

		if (_usernameInput != null)
			_usernameInput.Editable = !busy;
		if (_passwordInput != null)
			_passwordInput.Editable = !busy;
		if (_loginButton != null)
			_loginButton.Disabled = busy;
		if (_registerButton != null)
			_registerButton.Disabled = busy;
		if (_logoutButton != null)
			_logoutButton.Disabled = busy;
	}

	private void UpdateServerStatusFromClient()
	{
		if (ApiClient.IsServerOnline)
		{
			SetServerStatus("Serwer: ONLINE", ColorSuccess);
		}
		else
		{
			SetServerStatus("Serwer: OFFLINE (uruchom backend, aby się zalogować)", ColorWarning);
		}
	}

	private void SetServerStatus(string text, Color color)
	{
		if (_serverStatusLabel == null) return;
		_serverStatusLabel.Text = text;
		_serverStatusLabel.AddThemeColorOverride("font_color", color);
	}

	private void ShowMessage(string text, Color color)
	{
		if (_messageLabel == null) return;
		_messageLabel.Text = text;
		_messageLabel.AddThemeColorOverride("font_color", color);
		_messageLabel.Visible = true;
	}

	private void ClearMessage()
	{
		if (_messageLabel == null) return;
		_messageLabel.Text = string.Empty;
		_messageLabel.Visible = false;
	}
}
