using Godot;

namespace BulletNieHeaven.Entities;

/// <summary>
/// Odtwarza muzykę i efekty dźwiękowe gry (autoload „AudioManager”, SCRUM-101).
/// Muzyka (zapętlona) gra, dopóki na scenie jest gracz (arena), i cichnie po powrocie do menu.
/// Efekty dźwiękowe są podpięte pod zdarzenia z <see cref="GameEvents"/>: wystrzał, trafienie wroga,
/// śmierć wroga i zebranie kryształka XP. Brakujący plik dźwięku jest pomijany, więc efekty
/// zaczną grać same, gdy Mateusz doda pliki do <c>assets/audio/sfx/</c> (SCRUM-76).
/// </summary>
public partial class AudioManager : Node
{
	/// <summary>Muzyka areny.</summary>
	public const string MusicPath = "res://assets/sounds/music/music_loop.mp3";

	/// <summary>Dźwięk wystrzału (SCRUM-76).</summary>
	public const string ShootSfxPath = "res://assets/audio/sfx/shoot.wav";

	/// <summary>Dźwięk trafienia wroga (SCRUM-76).</summary>
	public const string HitSfxPath = "res://assets/audio/sfx/hit.wav";

	/// <summary>Dźwięk śmierci wroga (SCRUM-76).</summary>
	public const string EnemyDeathSfxPath = "res://assets/audio/sfx/enemy_death.wav";

	/// <summary>Dźwięk zebrania kryształka XP (SCRUM-76).</summary>
	public const string XpPickupSfxPath = "res://assets/audio/sfx/xp_pickup.wav";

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
		GameEvents.OnXpCollected -= OnXpCollected;
		Instance = null;
	}

	public override void _Ready()
	{
		_music = CreatePlayer("Music", LoadMusic(), MusicVolumeDb, 1);
		_shoot = CreatePlayer("SfxShoot", LoadOptional(ShootSfxPath), SfxVolumeDb, SfxPolyphony);
		_hit = CreatePlayer("SfxHit", LoadOptional(HitSfxPath), SfxVolumeDb, SfxPolyphony);
		_enemyDeath = CreatePlayer("SfxEnemyDeath", LoadOptional(EnemyDeathSfxPath), SfxVolumeDb, SfxPolyphony);
		_xpPickup = CreatePlayer("SfxXpPickup", LoadOptional(XpPickupSfxPath), SfxVolumeDb, SfxPolyphony);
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

	private static AudioStream LoadMusic()
	{
		AudioStream stream = LoadOptional(MusicPath);

		// Plik .import muzyki ma loop=false (to plik Mateusza), więc zapętlamy w kodzie.
		switch (stream)
		{
			case AudioStreamMP3 mp3:
				mp3.Loop = true;
				break;
			case AudioStreamOggVorbis ogg:
				ogg.Loop = true;
				break;
			case AudioStreamWav wav:
				wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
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
