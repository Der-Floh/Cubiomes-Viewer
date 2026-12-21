using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Avalonia.Controls;

namespace Cubiomes_Viewer.Views.Interop;

/// <summary>
/// Shows the hand cursor over the minimize, maximize and close buttons of a window whose title bar the app draws. Windows
/// counts those buttons as part of the window frame, so it picks their cursor itself instead of asking the app.
/// </summary>
[SupportedOSPlatform("windows")]
internal static partial class CaptionButtonHandCursor
{
    private const uint WmSetCursor = 0x0020;
    private const int HtMinButton = 8;
    private const int HtMaxButton = 9;
    private const int HtClose = 20;
    private const int IdcHand = 32649;

    private static readonly Win32Properties.CustomWndProcHookCallback _hook = OnWindowMessage;
    private static readonly nint _handCursor = LoadCursor(0, IdcHand);

    public static void Attach(TopLevel topLevel) => Win32Properties.AddWndProcHookCallback(topLevel, _hook);

    public static void Detach(TopLevel topLevel) => Win32Properties.RemoveWndProcHookCallback(topLevel, _hook);

    private static nint OnWindowMessage(nint window, uint message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != WmSetCursor || !IsCaptionButton(GetHitTest(lParam)))
            return 0;

        SetCursor(_handCursor);
        handled = true;
        return 1;
    }

    private static int GetHitTest(nint lParam) => (short)(lParam & 0xFFFF);

    private static bool IsCaptionButton(int hitTest) => hitTest is HtMinButton or HtMaxButton or HtClose;

    [LibraryImport("user32.dll", EntryPoint = "LoadCursorW")]
    private static partial nint LoadCursor(nint instance, nint cursorName);

    [LibraryImport("user32.dll")]
    private static partial nint SetCursor(nint cursor);
}
