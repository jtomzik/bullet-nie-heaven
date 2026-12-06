using System;
using Godot;

namespace RogueGame.UI;

/// <summary>
/// Wspólne narzędzia pomocnicze dla ekranów menu i nakładek UI.
/// </summary>
internal static class MenuUiHelpers
{
	public static void AttachButtonScalePolish(Button button, bool processWhilePaused = false)
	{
		if (button == null) return;

		button.Resized += () => button.PivotOffset = button.Size * 0.5f;
		button.PivotOffset = button.Size * 0.5f;

		button.MouseEntered += () => AnimateButtonScale(button, 1.03f, processWhilePaused);
		button.MouseExited += () => AnimateButtonScale(button, button.HasFocus() ? 1.02f : 1.0f, processWhilePaused);
		button.FocusEntered += () => AnimateButtonScale(button, 1.03f, processWhilePaused);
		button.FocusExited += () => AnimateButtonScale(button, 1.0f, processWhilePaused);
	}

	public static void AnimateButtonScale(Button button, float targetScale, bool processWhilePaused = false)
	{
		if (!GodotObject.IsInstanceValid(button)) return;

		button.PivotOffset = button.Size * 0.5f;
		Tween tween = button.CreateTween();
		if (processWhilePaused)
		{
			tween.SetPauseMode(Tween.TweenPauseMode.Process);
		}
		tween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
		tween.TweenProperty(button, "scale", new Vector2(targetScale, targetScale), 0.12f);
	}

	public static string FormatDuration(int totalSeconds)
	{
		int safeSeconds = Math.Max(0, totalSeconds);
		int minutes = safeSeconds / 60;
		int seconds = safeSeconds % 60;
		return $"{minutes:D2}:{seconds:D2}";
	}
}
