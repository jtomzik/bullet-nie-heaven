using Godot;

namespace BulletNieHeaven.Entities;

/// <summary>
/// Odtwarza muzykę i efekty dźwiękowe gry (autoload „AudioManager”, SCRUM-101).
/// Muzyka (zapętlona) gra, dopóki na scenie jest gracz (arena), i cichnie po powrocie do menu.
/// Efekty dźwiękowe są podpięte pod zdarzenia z <see cref="GameEvents"/>: wystrzał, trafienie wroga,
/// śmierć wroga, śmierć gracza i zebranie kryształka XP. Brakujący plik dźwięku jest pomijany, więc efekty
/// zaczną grać same, gdy pojawią się w projekcie.
/// </summary>
public partial class AudioManager : Node
{
	/// <summary>Muzyka areny.</summary>
	public const string MusicPath = "res://assets/sounds/music/music_loop.mp3";

	/// <summary>Dźwięk wystrzału pocisku.</summary>
	public const string ShootSfxPath = "res://assets/sounds/effects/swoosh_sound.mp3";

	/// <summary>Dźwięk trafienia wroga (SCRUM-76).</summary>
	public const string HitSfxPath = "res://assets/sounds/effects/hit.mp3";

	/// <summary>Dźwięk śmierci wroga (SCRUM-76).</summary>
	public const string EnemyDeathSfxPath = "res://assets/sounds/effects/enemy_death.mp3";

	/// <summary>Dźwięk śmierci gracza.</summary>
	public const string PlayerDeathSfxPath = "res://assets/sounds/effects/death_sound.mp3";

	/// <summary>Dźwięk zebrania kryształka XP.</summary>
	public const string XpPickupSfxPath = "res://assets/sounds/effects/pop_sound.mp3";

	/// <summary>Aktywna instancja (autoload).</summary>
	public static AudioManager Instance { get; private set; }

	/// <summary>Głośność muzyki w decybelach.</summary>
	[Export]
	public float MusicVolumeDb { get; set; } = -12.0f;

	/// <summary>Głośność efektów dźwiękowych w decybelach.</summary>
	[Export]
	public float SfxVolumeDb { get; set; } = -6.0f;

	/// <summary>Ile kopii jednego efektu może grać naraz (np. wiele trafień w tej samej klatce).</summary>
	[Export]
	public int SfxPolyphony { get; set; } = 6;

	/// <summary>Czy muzyka ma grać na arenie.</summary>
	[Export]
	public bool MusicEnabled { get; set; } = true;

	private AudioStreamPlayer _music;
	private AudioStreamPlayer _shoot;
	private AudioStreamPlayer _hit;
	private AudioStreamPlayer _enemyDeath;
	private AudioStreamPlayer _playerDeath;
	private AudioStreamPlayer _xpPickup;

	public override void _EnterTree()
	{
		if (Instance != null && Instance != this)
		{
			GD.PrintErr("[AudioManager] Druga instancja AudioManagera zostanie usunięta.");
			QueueFree();
			return;
		}

		Instance = this;

		// Muzyka gra dalej także podczas pauzy (wybór ulepszenia, menu pauzy).
		ProcessMode = ProcessModeEnum.Always;

		GameEvents.OnBulletFired += OnBulletFired;
		GameEvents.OnEnemyHit += OnEnemyHit;
		GameEvents.OnEnemyDied += OnEnemyDied;
		GameEvents.OnPlayerDied += OnPlayerDied;
		GameEvents.OnXpCollected += OnXpCollected;
	}

	public override void _ExitTree()
	{
		if (Instance != this)
		{
			return;
		}

		GameEvents.OnBulletFired -= OnBulletFired;
		GameEvents.OnEnemyHit -= OnEnemyHit;
		GameEvents.OnEnemyDied -= OnEnemyDied;
		GameEvents.OnPlayerDied -= OnPlayerDied;
		GameEvents.OnXpCollected -= OnXpCollected;
		Instance = null;
	}

	public override void _Ready()
	{
		_music = CreatePlayer("Music", LoadWithLoop(MusicPath, loop: true), MusicVolumeDb, 1);
		_shoot = CreatePlayer("SfxShoot", LoadWithLoop(ShootSfxPath, loop: false), SfxVolumeDb, SfxPolyphony);
		_hit = CreatePlayer("SfxHit", LoadWithLoop(HitSfxPath, loop: false), SfxVolumeDb, SfxPolyphony);
		_enemyDeath = CreatePlayer("SfxEnemyDeath", LoadWithLoop(EnemyDeathSfxPath, loop: false), SfxVolumeDb, SfxPolyphony);
		_playerDeath = CreatePlayer("SfxPlayerDeath", LoadWithLoop(PlayerDeathSfxPath, loop: false), SfxVolumeDb, 1);
		_xpPickup = CreatePlayer("SfxXpPickup", LoadWithLoop(XpPickupSfxPath, loop: false), SfxVolumeDb, SfxPolyphony);
	}

	public override void _Process(double delta)
	{
		bool onArena = GetTree().GetFirstNodeInGroup("player") != null;
		bool shouldPlay = MusicEnabled && onArena && _music?.Stream != null;

		if (shouldPlay && !_music.Playing)
		{
			_music.Play();
			GD.Print("[AudioManager] Start muzyki areny.");
		}
		else if (!shouldPlay && _music is { Playing: true })
		{
			_music.Stop();
		}
	}

	private void OnBulletFired(Vector2 position) => PlaySfx(_shoot);

	private void OnEnemyHit(Vector2 position) => PlaySfx(_hit);

	private void OnEnemyDied(Vector2 position) => PlaySfx(_enemyDeath);

	private void OnPlayerDied() => PlaySfx(_playerDeath);

	private void OnXpCollected(Vector2 position, int amount) => PlaySfx(_xpPickup);

	private static void PlaySfx(AudioStreamPlayer player)
	{
		if (player?.Stream != null && player.IsInsideTree())
		{
			player.Play();
		}
	}

	private AudioStreamPlayer CreatePlayer(string name, AudioStream stream, float volumeDb, int polyphony)
	{
		var player = new AudioStreamPlayer
		{
			Name = name,
			Stream = stream,
			VolumeDb = volumeDb,
			MaxPolyphony = Mathf.Max(1, polyphony),
		};
		AddChild(player);
		return player;
	}

	private static AudioStream LoadWithLoop(string path, bool loop)
	{
		AudioStream stream = LoadOptional(path);

		// Plik .import muzyki ma loop=false (to plik Mateusza), więc jawnie ustawiamy zapętlenie w kodzie.
		switch (stream)
		{
			case AudioStreamMP3 mp3:
				mp3.Loop = loop;
				break;
			case AudioStreamOggVorbis ogg:
				ogg.Loop = loop;
				break;
			case AudioStreamWav wav:
				wav.LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled;
				break;
		}

		return stream;
	}

	private static AudioStream LoadOptional(string path)
	{
		if (!ResourceLoader.Exists(path))
		{
			GD.Print($"[AudioManager] Brak pliku dźwięku {path}, pomijam.");
			return null;
		}

		return GD.Load<AudioStream>(path);
	}
}
