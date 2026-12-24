using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace GameTranslator.App.Windowing;

public enum ConvertResult { NotNeeded, Converted, Refused, NeedsAdmin }

/// <summary>
/// Turns an exclusive fullscreen game into a borderless window that covers the same monitor.
/// Uses only Alt+Enter and the window's own style and size. Tries once per game process.
/// </summary>
public sealed class FullscreenConverter
{
    private const WINDOW_STYLE FrameStyles = WINDOW_STYLE.WS_CAPTION | WINDOW_STYLE.WS_THICKFRAME
        | WINDOW_STYLE.WS_MINIMIZEBOX | WINDOW_STYLE.WS_MAXIMIZEBOX | WINDOW_STYLE.WS_SYSMENU;

    private readonly HashSet<uint> _attempted = [];
    private readonly Dictionary<nint, (nint Style, RECT Area)> _originals = [];

    public async Task<ConvertResult> EnsureBorderlessAsync(nint window)
    {
        if (!IsExclusiveFullscreen()) return ConvertResult.NotNeeded;

        var hwnd = new HWND(window);
        var processId = ProcessIdOf(hwnd);
        if (!Environment.IsPrivilegedProcess && IsElevated(processId)) return ConvertResult.NeedsAdmin;
        if (!_attempted.Add(processId)) return ConvertResult.Refused;

        await WaitForModifierReleaseAsync();
        SendAltEnter();
        if (!await WaitAsync(() => !IsExclusiveFullscreen(), TimeSpan.FromSeconds(2))) return ConvertResult.Refused;

        // Read the monitor again: leaving exclusive mode can change the desktop resolution.
        var monitor = ForegroundWindow.MonitorArea(window);
        var style = PInvoke.GetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        PInvoke.GetWindowRect(hwnd, out var area);
        _originals[window] = (style, area);

        PInvoke.SetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE, style & ~(nint)(uint)FrameStyles);
        PInvoke.SetWindowPos(hwnd, default, monitor.left, monitor.top, monitor.right - monitor.left,
            monitor.bottom - monitor.top, SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED | SET_WINDOW_POS_FLAGS.SWP_NOZORDER);

        var covers = await WaitAsync(() => PInvoke.GetWindowRect(hwnd, out var now) && now.Equals(monitor), TimeSpan.FromSeconds(1));
        return covers && !IsExclusiveFullscreen() ? ConvertResult.Converted : ConvertResult.Refused;
    }

    /// <summary>Gives every converted window its original frame and size back.</summary>
    public void RestoreAll()
    {
        foreach (var (window, original) in _originals)
        {
            var hwnd = new HWND(window);
            PInvoke.SetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE, original.Style);
            var a = original.Area;
            PInvoke.SetWindowPos(hwnd, default, a.left, a.top, a.right - a.left, a.bottom - a.top,
                SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        }
        _originals.Clear();
    }

    private static bool IsExclusiveFullscreen() =>
        PInvoke.SHQueryUserNotificationState(out var state).Succeeded
        && state == QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN;

    private static unsafe uint ProcessIdOf(HWND hwnd)
    {
        uint id;
        PInvoke.GetWindowThreadProcessId(hwnd, &id);
        return id;
    }

    /// <summary>A process we are not allowed to ask about counts as elevated: our keys will not reach it either.</summary>
    private static unsafe bool IsElevated(uint processId)
    {
        using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process.IsInvalid || !PInvoke.OpenProcessToken(process, TOKEN_ACCESS_MASK.TOKEN_QUERY, out var token)) return true;
        using (token)
        {
            TOKEN_ELEVATION elevation;
            uint size;
            var read = PInvoke.GetTokenInformation(new HANDLE(token.DangerousGetHandle()), TOKEN_INFORMATION_CLASS.TokenElevation,
                &elevation, (uint)sizeof(TOKEN_ELEVATION), &size);
            return !read || elevation.TokenIsElevated != 0;
        }
    }

    /// <summary>The user is still holding the hotkey; Ctrl would turn our Alt+Enter into something else.</summary>
    private static Task<bool> WaitForModifierReleaseAsync() => WaitAsync(
        () => !IsDown(VIRTUAL_KEY.VK_CONTROL) && !IsDown(VIRTUAL_KEY.VK_MENU) && !IsDown(VIRTUAL_KEY.VK_SHIFT),
        TimeSpan.FromSeconds(2));

    private static bool IsDown(VIRTUAL_KEY key) => (PInvoke.GetAsyncKeyState((int)key) & 0x8000) != 0;

    private static void SendAltEnter()
    {
        ReadOnlySpan<INPUT> keys =
        [
            Key(VIRTUAL_KEY.VK_MENU, up: false), Key(VIRTUAL_KEY.VK_RETURN, up: false),
            Key(VIRTUAL_KEY.VK_RETURN, up: true), Key(VIRTUAL_KEY.VK_MENU, up: true),
        ];
        PInvoke.SendInput(keys, Marshal.SizeOf<INPUT>());
    }

    private static INPUT Key(VIRTUAL_KEY key, bool up)
    {
        var input = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD };
        input.Anonymous.ki = new KEYBDINPUT { wVk = key, dwFlags = up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0 };
        return input;
    }

    private static async Task<bool> WaitAsync(Func<bool> condition, TimeSpan limit)
    {
        var end = Environment.TickCount64 + (long)limit.TotalMilliseconds;
        while (!condition())
        {
            if (Environment.TickCount64 > end) return false;
            await Task.Delay(50);
        }
        return true;
    }
}
