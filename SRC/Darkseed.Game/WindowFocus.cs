using System.Runtime.InteropServices;

namespace Darkseed.Game;

/// <summary>
/// Trae la ventana al primer plano al arrancar. GLFW (raylib) crea la ventana
/// pero no le da el foco: si el port se lanza desde una consola o un lanzador,
/// la ventana aparece detras. Windows solo deja robar el foco al hilo que ya
/// lo tiene, asi que se adjunta al hilo en primer plano, se fuerza el orden
/// (topmost y luego normal) y se pide el foco. Es solo presentacion: no toca
/// la logica del juego.
/// </summary>
internal static class WindowFocus
{
    private const int SwRestore = 9;
    private const int SwHide = 0;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpShowWindow = 0x0040;
    private static readonly IntPtr HwndTopmost = new(-1);
    private static readonly IntPtr HwndNotTopmost = new(-2);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy,
        uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(
        IntPtr hWnd, IntPtr processId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(
        uint idAttach, uint idAttachTo, bool attach);

    /// <summary>
    /// Oculta la ventana mientras se prepara el primer frame. raylib/GLFW la
    /// crea visible y se vería el fondo en blanco hasta el primer SwapBuffers.
    /// </summary>
    public static void Hide(IntPtr handle)
    {
        if (handle != IntPtr.Zero)
        {
            ShowWindow(handle, SwHide);
        }
    }

    /// <summary>true si Windows considera la ventana visible.</summary>
    public static bool IsVisible(IntPtr handle) =>
        handle != IntPtr.Zero && IsWindowVisible(handle);

    /// <summary>Pone la ventana del juego delante y con el teclado.</summary>
    public static void BringToFront(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
        {
            return;
        }

        ShowWindow(handle, SwRestore);
        // El orden topmost/normal fuerza a Windows a subirla sin dejarla
        // siempre encima (no queremos tapar al jugador el resto del escritorio).
        SetWindowPos(handle, HwndTopmost, 0, 0, 0, 0,
                     SwpNoMove | SwpNoSize | SwpShowWindow);
        SetWindowPos(handle, HwndNotTopmost, 0, 0, 0, 0,
                     SwpNoMove | SwpNoSize | SwpShowWindow);

        IntPtr foreground = GetForegroundWindow();
        uint foregroundThread = GetWindowThreadProcessId(foreground, IntPtr.Zero);
        uint thisThread = GetCurrentThreadId();
        bool attached = foregroundThread != 0 &&
                        foregroundThread != thisThread &&
                        AttachThreadInput(thisThread, foregroundThread, true);
        try
        {
            SetForegroundWindow(handle);
            BringWindowToTop(handle);
            SetFocus(handle);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(thisThread, foregroundThread, false);
            }
        }
    }
}
