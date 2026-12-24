using System.Windows.Input;
using System.Windows.Interop;
using GameTranslator.Core.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace GameTranslator.App.Input;

/// <summary>System-wide hotkeys. Create and use it on the UI thread.</summary>
public sealed class HotkeyService : IDisposable
{
    private const int MessageOnlyParent = -3;

    private readonly HwndSource _source;
    private readonly HashSet<HotkeyId> _registered = [];

    public HotkeyService()
    {
        _source = new HwndSource(new HwndSourceParameters("GameTranslator.Hotkeys") { ParentWindow = MessageOnlyParent, WindowStyle = 0 });
        _source.AddHook(OnMessage);
    }

    public event Action<HotkeyId>? Pressed;

    /// <summary>Returns false when the key name is unknown or another program already owns the combination.</summary>
    public bool Register(HotkeyId id, Hotkey key)
    {
        Unregister(id);
        if (!Enum.TryParse<Key>(key.Key, ignoreCase: true, out var parsed)) return false;

        var modifiers = HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        if (key.Ctrl) modifiers |= HOT_KEY_MODIFIERS.MOD_CONTROL;
        if (key.Alt) modifiers |= HOT_KEY_MODIFIERS.MOD_ALT;
        if (key.Shift) modifiers |= HOT_KEY_MODIFIERS.MOD_SHIFT;

        if (!PInvoke.RegisterHotKey(new HWND(_source.Handle), (int)id, modifiers, (uint)KeyInterop.VirtualKeyFromKey(parsed))) return false;
        _registered.Add(id);
        return true;
    }

    private void Unregister(HotkeyId id)
    {
        if (_registered.Remove(id)) PInvoke.UnregisterHotKey(new HWND(_source.Handle), (int)id);
    }

    private nint OnMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != PInvoke.WM_HOTKEY) return 0;
        handled = true;
        Pressed?.Invoke((HotkeyId)(int)wParam);
        return 0;
    }

    public void Dispose()
    {
        foreach (var id in _registered.ToArray()) Unregister(id);
        _source.Dispose();
    }
}
