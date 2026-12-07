using System;
using Godot;

namespace RogueGame.UI;

/// <summary>
/// Wspólne narzędzia pomocnicze dla ekranów menu i nakładek UI.
/// </summary>
internal static class MenuUiHelpers
{
	public static void AttachButtonScalePolish(Button button, bool processWhilePaused = false, Control scaleTarget = null)
	{
		if (button == null) return;

		Control target = scaleTarget ?? button;
		target.Resized += () => target.PivotOffset = target.Size * 0.5f;
		target.PivotOffset = target.Size * 0.5f;

		button.MouseEntered += () => AnimateControlScale(target, 1.03f, processWhilePaused);
		button.MouseExited += () => AnimateControlScale(target, button.HasFocus() ? 1.02f : 1.0f, processWhilePaused);
		button.FocusEntered += () => AnimateControlScale(target, 1.03f, processWhilePaused);
		button.FocusExited += () => AnimateControlScale(target, 1.0f, processWhilePaused);
	}

	public static void AnimateControlScale(Control target, float targetScale, bool processWhilePaused = false)
	{
		if (!GodotObject.IsInstanceValid(target)) return;

		target.PivotOffset = target.Size * 0.5f;
		Tween tween = target.CreateTween();
		if (processWhilePaused)
		{
			tween.SetPauseMode(Tween.TweenPauseMode.Process);
		}
		tween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
		tween.TweenProperty(target, "scale", new Vector2(targetScale, targetScale), 0.12f);
	}

	public static string FormatDuration(int totalSeconds)
	{
		int safeSeconds = Math.Max(0, totalSeconds);
		int minutes = safeSeconds / 60;
		int seconds = safeSeconds % 60;
		return $"{minutes:D2}:{seconds:D2}";
	}
}
