using Godot;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using BulletNieHeaven.Network;
using HttpClient = System.Net.Http.HttpClient;

// Model pojedynczego rekordu rankingu (gotowy do użycia przez skrypty UI)
public class ScoreEntry
{
	public string Username { get; set; } = string.Empty;
	public int SurvivalTimeInSeconds { get; set; }
	public int EnemiesKilled { get; set; }
}

public partial class ApiClient : Node
{
	private static readonly HttpClient client = new HttpClient(new HttpClientHandler
	{
		ServerCertificateCustomValidationCallback = (sender, cert, chain, sslPolicyErrors) => true
	});

	// Opcje deserializacji ignorujące wielkość liter (ASP.NET zwraca camelCase, C# używa PascalCase)
	private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
	{
		PropertyNameCaseInsensitive = true
	};

	// Domyślny adres bazowy zgodny z run_server.bat; można go nadpisać zmienną BULLET_API_URL
	// lub plikiem server_config.json obok pliku .exe (albo w user://server_config.json).
	private const string DefaultBaseUrl = "http://localhost:5157/api";
	private const string ServerConfigFileName = "server_config.json";
	private const string LocalScoresPath = "user://local_scores.json";

	public static string BaseUrl { get; private set; } = DefaultBaseUrl;
	public static bool IsServerOnline { get; private set; } = false;
	public static string SessionToken { get; private set; } = string.Empty;
	public static int CurrentUserId { get; private set; } = 0;
	public static string CurrentUsername { get; private set; } = string.Empty;
	public static string LastErrorMessage { get; private set; } = string.Empty;

	public static bool IsLoggedIn => CurrentUserId > 0 && !string.IsNullOrEmpty(SessionToken);

	public ScoreReporter Reporter { get; private set; }

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		LoadServerConfig();
		Reporter = new ScoreReporter { Name = "ScoreReporter" };
		AddChild(Reporter);
	}

	private static void LoadServerConfig()
	{
		// 1. Zmienna środowiskowa BULLET_API_URL (najwyższy priorytet)
		string envUrl = System.Environment.GetEnvironmentVariable("BULLET_API_URL");
		if (TryNormalizeBaseUrl(envUrl, out string normalizedEnv))
		{
			BaseUrl = normalizedEnv;
			GD.Print($"[ApiClient] Adres serwera API (BULLET_API_URL): {BaseUrl}");
			return;
		}

		// 2. Plik server_config.json obok wyeksportowanego .exe
		if (!OS.HasFeature("editor"))
		{
			string exeDir = System.IO.Path.GetDirectoryName(OS.GetExecutablePath());
			if (!string.IsNullOrEmpty(exeDir))
			{
				string exeConfigPath = System.IO.Path.Combine(exeDir, ServerConfigFileName);
				if (TryReadBaseUrlFromFile(exeConfigPath, out string exeUrl))
				{
					BaseUrl = exeUrl;
					GD.Print($"[ApiClient] Adres serwera API ({exeConfigPath}): {BaseUrl}");
					return;
				}
			}
		}

		// 3. Opcjonalny plik user://server_config.json
		string userConfigPath = ProjectSettings.GlobalizePath($"user://{ServerConfigFileName}");
		if (TryReadBaseUrlFromFile(userConfigPath, out string userUrl))
		{
			BaseUrl = userUrl;
			GD.Print($"[ApiClient] Adres serwera API (user://{ServerConfigFileName}): {BaseUrl}");
			return;
		}

		BaseUrl = DefaultBaseUrl;
		GD.Print($"[ApiClient] Adres serwera API (domyślny): {BaseUrl}");
	}

	private static bool TryReadBaseUrlFromFile(string filePath, out string normalizedUrl)
	{
		normalizedUrl = string.Empty;
		if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
		{
			return false;
		}

		try
		{
			string raw = System.IO.File.ReadAllText(filePath);
			using JsonDocument doc = JsonDocument.Parse(raw);
			if (doc.RootElement.ValueKind == JsonValueKind.Object)
			{
				if (doc.RootElement.TryGetProperty("baseUrl", out JsonElement prop) && prop.ValueKind == JsonValueKind.String
					&& TryNormalizeBaseUrl(prop.GetString(), out normalizedUrl))
				{
					return true;
				}
				if (doc.RootElement.TryGetProperty("BaseUrl", out JsonElement propPascal) && propPascal.ValueKind == JsonValueKind.String
					&& TryNormalizeBaseUrl(propPascal.GetString(), out normalizedUrl))
				{
					return true;
				}
			}
		}
		catch (Exception e)
		{
			GD.PrintErr($"[ApiClient] Nie udało się odczytać {filePath}: {e.Message}");
		}

		return false;
	}

	private static bool TryNormalizeBaseUrl(string rawUrl, out string normalizedUrl)
	{
		normalizedUrl = string.Empty;
		if (string.IsNullOrWhiteSpace(rawUrl))
		{
			return false;
		}

		string trimmed = rawUrl.Trim().TrimEnd('/');
		if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri uri)
			|| (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
		{
			return false;
		}

		// Jeśli podano sam host/port (np. http://192.168.1.10:5157), dopisz automatycznie /api
		if (string.IsNullOrEmpty(uri.AbsolutePath) || uri.AbsolutePath == "/")
		{
			trimmed += "/api";
		}

		normalizedUrl = trimmed;
		return true;
	}

	// Szybkie sprawdzenie statusu serwera z limitem czasu (domyślnie 3 sekundy)
	public async Task<bool> Ping(int timeoutSeconds = 3)
	{
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
		try
		{
			HttpResponseMessage response = await client.GetAsync($"{BaseUrl}/health/ping", cts.Token);
			IsServerOnline = response.IsSuccessStatusCode;
			return IsServerOnline;
		}
		catch (Exception)
		{
			IsServerOnline = false;
			return false;
		}
	}

	public async Task<bool> Register(string username, string password)
	{
		LastErrorMessage = string.Empty;
		var requestData = new { Username = username, Password = password };
		string json = JsonSerializer.Serialize(requestData);
		using var content = new StringContent(json, Encoding.UTF8, "application/json");
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

		try
		{
			HttpResponseMessage response = await client.PostAsync($"{BaseUrl}/auth/register", content, cts.Token);
			IsServerOnline = true;
			if (response.IsSuccessStatusCode)
			{
				GD.Print("Rejestracja udana!");
				return true;
			}

			string error = await response.Content.ReadAsStringAsync();
			LastErrorMessage = ExtractErrorMessage(error, "Błąd rejestracji.");
			GD.PrintErr($"Błąd rejestracji: {LastErrorMessage}");
			return false;
		}
		catch (Exception e)
		{
			LastErrorMessage = "Brak połączenia z serwerem. Sprawdź, czy serwer backendu jest uruchomiony.";
			GD.PrintErr($"Błąd połączenia (Register): {e.Message}");
			IsServerOnline = false;
			return false;
		}
	}

	public async Task<bool> Login(string username, string password)
	{
		LastErrorMessage = string.Empty;
		var requestData = new { Username = username, Password = password };
		string json = JsonSerializer.Serialize(requestData);
		using var content = new StringContent(json, Encoding.UTF8, "application/json");
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

		try
		{
			HttpResponseMessage response = await client.PostAsync($"{BaseUrl}/auth/login", content, cts.Token);
			IsServerOnline = true;
			if (response.IsSuccessStatusCode)
			{
				string responseBody = await response.Content.ReadAsStringAsync();
				using JsonDocument doc = JsonDocument.Parse(responseBody);
				JsonElement root = doc.RootElement;

				SessionToken = root.GetProperty("token").GetString() ?? string.Empty;
				CurrentUserId = root.GetProperty("userId").GetInt32();
				CurrentUsername = username;

				client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", SessionToken);

				GD.Print($"Zalogowano jako {CurrentUsername} (ID: {CurrentUserId})");
				return true;
			}

			string error = await response.Content.ReadAsStringAsync();
			LastErrorMessage = ExtractErrorMessage(error, "Nieprawidłowa nazwa użytkownika lub hasło.");
			GD.PrintErr($"Błąd logowania: {LastErrorMessage}");
			return false;
		}
		catch (Exception e)
		{
			LastErrorMessage = "Brak połączenia z serwerem. Sprawdź, czy serwer backendu jest uruchomiony.";
			GD.PrintErr($"Błąd połączenia (Login): {e.Message}");
			IsServerOnline = false;
			return false;
		}
	}

	public void Logout()
	{
		SessionToken = string.Empty;
		CurrentUserId = 0;
		CurrentUsername = string.Empty;
		LastErrorMessage = string.Empty;
		client.DefaultRequestHeaders.Authorization = null;
		GD.Print("Wylogowano.");
	}

	private static string ExtractErrorMessage(string rawBody, string fallback)
	{
		if (string.IsNullOrWhiteSpace(rawBody))
		{
			return fallback;
		}

		string trimmed = rawBody.Trim();
		try
		{
			using JsonDocument doc = JsonDocument.Parse(trimmed);
			if (doc.RootElement.ValueKind == JsonValueKind.String)
			{
				string str = doc.RootElement.GetString();
				return string.IsNullOrWhiteSpace(str) ? fallback : str;
			}

			if (doc.RootElement.ValueKind == JsonValueKind.Object)
			{
				if (doc.RootElement.TryGetProperty("message", out JsonElement msg) && msg.ValueKind == JsonValueKind.String)
				{
					return msg.GetString() ?? fallback;
				}
				if (doc.RootElement.TryGetProperty("title", out JsonElement title) && title.ValueKind == JsonValueKind.String)
				{
					return title.GetString() ?? fallback;
				}
			}
		}
		catch (JsonException)
		{
			// Odpowiedź nie jest JSON-em (np. czysty tekst z BadRequest/Unauthorized)
		}

		return trimmed.Trim('"');
	}

	public async Task<bool> SubmitScore(int survivalTime, int enemiesKilled)
	{
		LastErrorMessage = string.Empty;
		// Zawsze zapisujemy wynik lokalnie jako kopię zapasową i rekord offline
		SaveLocalScore(survivalTime, enemiesKilled);

		if (!IsLoggedIn)
		{
			LastErrorMessage = "Brak zalogowanego konta — wynik zapisano wyłącznie lokalnie.";
			GD.Print("Tryb offline / brak logowania: wynik zapisany wyłącznie lokalnie.");
			return false;
		}

		var requestData = new
		{
			UserId = CurrentUserId,
			SurvivalTimeInSeconds = survivalTime,
			EnemiesKilled = enemiesKilled
		};

		string json = JsonSerializer.Serialize(requestData);
		using var content = new StringContent(json, Encoding.UTF8, "application/json");
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

		try
		{
			HttpResponseMessage response = await client.PostAsync($"{BaseUrl}/score", content, cts.Token);
			IsServerOnline = true;
			if (response.IsSuccessStatusCode)
			{
				GD.Print("Wynik pomyślnie wysłany na serwer oraz zapisany lokalnie!");
				return true;
			}

			string error = await response.Content.ReadAsStringAsync();
			LastErrorMessage = ExtractErrorMessage(error, "Błąd serwera przy zapisie wyniku (zapisano lokalnie).");
			GD.PrintErr($"Błąd serwera przy zapisie wyniku: {LastErrorMessage}");
			return false;
		}
		catch (Exception e)
		{
			LastErrorMessage = "Brak połączenia z serwerem. Wynik zapisano lokalnie.";
			GD.PrintErr($"Brak połączenia (SubmitScore): {e.Message}. Wynik zapisano lokalnie.");
			IsServerOnline = false;
			return false;
		}
	}

	// Pobiera TOP 10 z serwera; w razie braku połączenia automatycznie zwraca lokalne TOP 10
	public async Task<List<ScoreEntry>> GetTop10Scores()
	{
		LastErrorMessage = string.Empty;
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

		try
		{
			HttpResponseMessage response = await client.GetAsync($"{BaseUrl}/score/top10", cts.Token);
			if (response.IsSuccessStatusCode)
			{
				IsServerOnline = true;
				string jsonResponse = await response.Content.ReadAsStringAsync();
				var scores = JsonSerializer.Deserialize<List<ScoreEntry>>(jsonResponse, JsonOptions);
				return scores ?? new List<ScoreEntry>();
			}

			IsServerOnline = false;
			LastErrorMessage = "Serwer zwrócił błąd przy pobieraniu rankingu. Wyświetlono wyniki lokalne.";
			GD.PrintErr("Błąd pobierania rankingu online. Przełączanie na wyniki lokalne.");
			return GetLocalTop10Scores();
		}
		catch (Exception e)
		{
			IsServerOnline = false;
			LastErrorMessage = "Serwer nie odpowiada (tryb offline). Wyświetlono wyniki lokalne.";
			GD.PrintErr($"Brak połączenia (GetTop10Scores): {e.Message}. Ładowanie wyników lokalnych.");
			return GetLocalTop10Scores();
		}
	}

	// --- TRYB OFFLINE (LOKALNY PLIK JSON) ---

	public void SaveLocalScore(int survivalTime, int enemiesKilled)
	{
		var scores = GetLocalTop10Scores();
		scores.Add(new ScoreEntry
		{
			Username = IsLoggedIn ? CurrentUsername : "Gracz (Offline)",
			SurvivalTimeInSeconds = survivalTime,
			EnemiesKilled = enemiesKilled
		});

		// Sortowanie identyczne jak na serwerze: czas przetrwania, potem pokonani wrogowie
		var top10 = scores
			.OrderByDescending(s => s.SurvivalTimeInSeconds)
			.ThenByDescending(s => s.EnemiesKilled)
			.Take(10)
			.ToList();

		try
		{
			string json = JsonSerializer.Serialize(top10, new JsonSerializerOptions { WriteIndented = true });
			using var file = FileAccess.Open(LocalScoresPath, FileAccess.ModeFlags.Write);
			file.StoreString(json);
		}
		catch (Exception e)
		{
			GD.PrintErr($"Błąd zapisu lokalnego pliku wyników: {e.Message}");
		}
	}

	public List<ScoreEntry> GetLocalTop10Scores()
	{
		if (!FileAccess.FileExists(LocalScoresPath))
		{
			return new List<ScoreEntry>();
		}

		try
		{
			using var file = FileAccess.Open(LocalScoresPath, FileAccess.ModeFlags.Read);
			string json = file.GetAsText();
			var scores = JsonSerializer.Deserialize<List<ScoreEntry>>(json, JsonOptions);
			return scores ?? new List<ScoreEntry>();
		}
		catch (Exception e)
		{
			GD.PrintErr($"Błąd odczytu lokalnego pliku wyników: {e.Message}");
			return new List<ScoreEntry>();
		}
	}

	public ScoreEntry GetLocalBestScore()
	{
		return GetLocalTop10Scores().FirstOrDefault();
	}
}
