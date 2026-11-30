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
        Finish();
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

    private static RenderTexture? _shot;
    private static string _shotFile = "";
    private static int _readFrame;

    /// <summary>
    /// The plain ScreenCapture.CaptureScreenshot(path) is broken in this game's interop (MissingMethodException), so
    /// the screen (UI included) is captured into a render texture at the end of this frame and saved on the next one.
    /// </summary>
    private static void Shoot(string tag)
    {
        if (_shot != null) return; // one at a time
        try
        {
            var dir = Path.Combine(Paths.BepInExRootPath, "TrinketsCaptures");
            Directory.CreateDirectory(dir);
            _shotFile = Path.Combine(dir, $"tk_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{tag}.png");
            _shot = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_shot);
            _readFrame = Time.frameCount + 1;
        }
        catch (Exception ex)
        {
            Drop();
            ModLog.WarnOnce("capture", $"Debug capture failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>Called every frame: saves a capture taken last frame.</summary>
    public static void Finish()
    {
        if (_shot == null || Time.frameCount < _readFrame) return;
        var prev = RenderTexture.active;
        try
        {
            RenderTexture.active = _shot;
            var tex = new Texture2D(_shot.width, _shot.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _shot.width, _shot.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(_shotFile, ImageConversion.EncodeToPNG(tex));
            UnityEngine.Object.Destroy(tex);
            ModLog.Info($"Debug capture -> {_shotFile} (may be upside down on DirectX).");
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("capture-save", $"Debug capture failed to save: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            RenderTexture.active = prev;
            Drop();
        }
    }

    private static void Drop()
    {
        if (_shot != null) UnityEngine.Object.Destroy(_shot);
        _shot = null;
    }
}
