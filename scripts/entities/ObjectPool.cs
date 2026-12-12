using System.Collections.Generic;
using Godot;

namespace BulletNieHeaven.Entities;

/// <summary>
/// Węzeł, który umie wrócić do stanu „jak nowy” po ponownym użyciu z <see cref="ObjectPool"/>.
/// </summary>
public interface IPoolable
{
	/// <summary>
	/// Wywoływane, gdy węzeł jest brany z puli ponownie (nie przy pierwszym utworzeniu),
	/// zanim trafi do drzewa sceny. Tu resetujemy stan (HP, czas życia, flagi).
	/// <c>_Ready</c> nie wykona się drugi raz, więc nie podpinamy tu sygnałów.
	/// </summary>
	void OnTakenFromPool();

	/// <summary>
	/// Wywoływane przy oddaniu do puli, gdy węzeł jest jeszcze w drzewie sceny.
	/// Tu zatrzymujemy ruch i trafienia; z drzewa węzeł zdejmuje pula pod koniec klatki.
	/// </summary>
	void OnReturnedToPool();
}

/// <summary>
/// Generyczna pula obiektów dla scen (<see cref="PackedScene"/>): pocisków, wrogów, kryształków XP.
/// Zamiast <c>Instantiate()</c> + <c>QueueFree()</c> węzły są zdejmowane z drzewa i używane ponownie,
/// co przy wielu wrogach w późniejszych minutach mocno odciąża silnik.
/// <para>
/// Użycie: <c>ObjectPool.Get&lt;Bullet&gt;(BulletScene)</c> zamiast <c>BulletScene.Instantiate&lt;Bullet&gt;()</c>
/// oraz <c>ObjectPool.Release(this)</c> zamiast <c>QueueFree()</c>. Węzeł, który nie pochodzi z puli,
/// jest przy <see cref="Release"/> po prostu usuwany (QueueFree), więc stare sceny testowe działają dalej.
/// </para>
/// </summary>
public static class ObjectPool
{
	/// <summary>Ile nieużywanych węzłów jednej sceny trzymamy w puli; nadmiarowe są usuwane.</summary>
	public static int MaxPooledPerScene { get; set; } = 300;

	/// <summary>Ile węzłów pula utworzyła od zera (Instantiate) od startu gry.</summary>
	public static int CreatedCount { get; private set; }

	/// <summary>Ile razy pula oddała węzeł użyty ponownie zamiast tworzyć nowy.</summary>
	public static int ReusedCount { get; private set; }

	private const string PoolKeyMeta = "_object_pool_key";

	private static readonly Dictionary<string, Stack<Node>> _pools = new();

	// Węzły leżące w puli albo czekające do końca klatki na zdjęcie z drzewa.
	// Chroni przed podwójnym oddaniem tego samego węzła (np. dwa trafienia w jednej klatce).
	private static readonly HashSet<Node> _released = new();

	/// <summary>
	/// Liczba nieużywanych węzłów danej sceny czekających w puli.
	/// </summary>
	public static int GetPooledCount(PackedScene scene) =>
		scene != null && _pools.TryGetValue(GetKey(scene), out Stack<Node> stack) ? stack.Count : 0;

	/// <summary>
	/// Zwraca węzeł danej sceny: z puli (po <see cref="IPoolable.OnTakenFromPool"/>) albo nowy.
	/// Węzeł nie jest jeszcze w drzewie sceny, trzeba go dodać przez AddChild.
	/// </summary>
	public static T Get<T>(PackedScene scene) where T : Node
	{
		if (scene == null)
		{
			GD.PrintErr("[ObjectPool] Próba pobrania z puli bez sceny (PackedScene == null).");
			return null;
		}

		string key = GetKey(scene);
		if (_pools.TryGetValue(key, out Stack<Node> stack))
		{
			while (stack.Count > 0)
			{
				Node node = stack.Pop();
				_released.Remove(node);

				if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion())
				{
					continue;
				}

				if (node is T typed)
				{
					(node as IPoolable)?.OnTakenFromPool();
					ReusedCount++;
					return typed;
				}

				node.QueueFree();
			}
		}

		T created = scene.Instantiate<T>();
		if (created == null)
		{
			GD.PrintErr($"[ObjectPool] Nie udało się zinstancjonować sceny '{key}' jako {typeof(T).Name}.");
			return null;
		}

		created.SetMeta(PoolKeyMeta, key);
		CreatedCount++;
		return created;
	}

	/// <summary>
	/// Oddaje węzeł do puli zamiast go usuwać. Bezpieczne w trakcie obsługi fizyki (sygnały kolizji):
	/// węzeł jest zdejmowany z drzewa z opóźnieniem do końca klatki. Węzły spoza puli są usuwane (QueueFree).
	/// </summary>
	public static void Release(Node node)
	{
		if (node == null || !GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion())
		{
			return;
		}

		if (!node.HasMeta(PoolKeyMeta))
		{
			node.QueueFree();
			return;
		}

		if (!_released.Add(node))
		{
			return;
		}

		(node as IPoolable)?.OnReturnedToPool();
		Callable.From(() => FinishRelease(node)).CallDeferred();
	}

	/// <summary>
	/// Usuwa wszystkie węzły czekające w puli (np. przy wyjściu z gry, żeby nie zostały osierocone węzły).
	/// </summary>
	public static void Clear()
	{
		foreach (Stack<Node> stack in _pools.Values)
		{
			while (stack.Count > 0)
			{
				Node node = stack.Pop();
				if (GodotObject.IsInstanceValid(node))
				{
					node.QueueFree();
				}
			}
		}

		_pools.Clear();
		_released.Clear();
	}

	private static void FinishRelease(Node node)
	{
		if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion())
		{
			_released.Remove(node);
			return;
		}

		node.GetParent()?.RemoveChild(node);

		string key = node.GetMeta(PoolKeyMeta).AsString();
		if (!_pools.TryGetValue(key, out Stack<Node> stack))
		{
			stack = new Stack<Node>();
			_pools[key] = stack;
		}

		if (stack.Count >= MaxPooledPerScene)
		{
			_released.Remove(node);
			node.QueueFree();
			return;
		}

		stack.Push(node);
	}

	private static string GetKey(PackedScene scene) =>
		string.IsNullOrEmpty(scene.ResourcePath) ? $"scene_{scene.GetInstanceId()}" : scene.ResourcePath;
}
