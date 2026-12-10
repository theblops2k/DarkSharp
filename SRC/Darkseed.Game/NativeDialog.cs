using System.Runtime.InteropServices;

namespace Darkseed.Game;

/// <summary>
/// Avisos nativos. `darkseed.exe` es WinExe (sin consola), asi que los errores
/// de arranque (por ejemplo, que falte `DarkseedOriginal`) se muestran en un
/// cuadro de dialogo en vez de perderse en stderr.
/// </summary>
internal static class NativeDialog
{
    private const uint MbIconError = 0x00000010;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int MessageBoxW(
        IntPtr hWnd, string text, string caption, uint type);

    public static void Error(string caption, string text)
    {
        MessageBoxW(IntPtr.Zero, text, caption, MbIconError);
    }
}
