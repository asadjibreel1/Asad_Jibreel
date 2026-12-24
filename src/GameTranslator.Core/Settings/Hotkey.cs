namespace GameTranslator.Core.Settings;

public enum HotkeyId { Translate = 1, PickRegion = 2, ToggleContinuous = 3 }

/// <param name="Key">A WPF key name such as "T".</param>
public sealed record Hotkey(bool Ctrl, bool Alt, bool Shift, string Key);
