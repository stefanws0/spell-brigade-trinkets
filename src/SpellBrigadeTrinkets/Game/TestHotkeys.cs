namespace SpellBrigadeTrinkets.Game;

using System;
using System.IO;
using BepInEx;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Test hotkeys (config <c>Debug.TestHotkeys</c>), host only, inside a mission:
///  * Ctrl+T drops the next trinket (in order) in front of your wizard; Ctrl+Shift+T drops all seven around you;
///  * Ctrl+F11 saves a screenshot to BepInEx\TrinketsCaptures\.
/// With it on, a screenshot is also saved 0.8 s after each test drop and 0.5 s after each pickup of yours, so the
/// orbs, banner, HUD and glow can be checked from the files.
/// </summary>
internal static class TestHotkeys
{
    private static bool _keyboardRead;
    private static float _shootAt = -1f;
    private static string _shootTag = "";

    public static void Update(float now)
    {
        if (!ModConfig.TestHotkeys.Value) return;
        if (_shootAt > 0f && now >= _shootAt)
        {
            _shootAt = -1f;
            Shoot(_shootTag);
        }

        var first = !_keyboardRead;
        _keyboardRead = true;
        if (first) ModLog.Step("first Keyboard.current read");
        var k = Keyboard.current;
        if (k == null) return;
        if (!k.leftCtrlKey.isPressed && !k.rightCtrlKey.isPressed) return;
        if (k.f11Key.wasPressedThisFrame) Shoot("manual");
        if (!k.tKey.wasPressedThisFrame) return;
        if (!Net.IsAuthority(Net.Manager) || !HostDirector.Active)
        {
            ModLog.Info("Ctrl+T: only works in a mission when you host (or play solo).");
            return;
        }

        bool all = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
        HostDirector.SpawnTest(all);
        ShootSoon(now, 0.8f, all ? "all" : "drop");
    }

    /// <summary>Debug capture a moment from now (only with TestHotkeys on).</summary>
    public static void ShootSoon(float now, float delay, string tag)
    {
        if (!ModConfig.TestHotkeys.Value) return;
        _shootAt = now + delay;
        _shootTag = tag;
    }

    private static void Shoot(string tag)
    {
        try
        {
            var dir = Path.Combine(Paths.BepInExRootPath, "TrinketsCaptures");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"tk_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{tag}.png");
            ScreenCapture.CaptureScreenshot(file);
            ModLog.Info($"Debug capture -> {file}");
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("capture", $"Debug capture failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}
