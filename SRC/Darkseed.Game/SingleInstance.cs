using System.Runtime.InteropServices;
using System.Text;

namespace Darkseed.Game;

/// <summary>
/// Instancia unica del port. Un mutex con nombre (en <c>Local\</c>, o sea por
/// sesion de Windows) impide que se abran dos ventanas del juego a la vez: el
/// segundo <c>darkseed.exe</c> detecta al primero, trae su ventana al frente y
/// sale sin cargar datos ni inicializar raylib.
/// </summary>
internal static class SingleInstance
{
    private const string MutexName = @"Local\DarkseedPort";
    private const string WindowTitle = "Dark Seed (port C#)";

    private delegate bool EnumWindowsProc(IntPtr handle, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback,
                                           IntPtr parameter);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr handle, StringBuilder text,
                                            int count);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr handle);

    /// <summary>
    /// Crea el mutex de instancia unica. Devuelve <c>null</c> si ya hay otro
    /// proceso con el mutex tomado (el mutex se libera solo al cerrar el
    /// proceso, incluso si revienta).
    /// </summary>
    public static Mutex? Acquire()
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName,
                              out bool createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return null;
        }
        return mutex;
    }

    /// <summary>
    /// Trae al frente la ventana de la instancia que ya esta en marcha.
    /// Devuelve <c>false</c> si todavia no hay ventana visible (la instancia
    /// existente esta cargando; ella misma se pondra delante al terminar el
    /// primer frame).
    /// </summary>
    public static bool ActivateExisting()
    {
        IntPtr handle = FindWindow();
        if (handle == IntPtr.Zero)
        {
            return false;
        }
        WindowFocus.BringToFront(handle);
        return true;
    }

    private static IntPtr FindWindow()
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((handle, _) =>
        {
            if (!IsWindowVisible(handle))
            {
                return true;
            }
            var title = new StringBuilder(64);
            GetWindowText(handle, title, title.Capacity);
            if (title.ToString() == WindowTitle)
            {
                found = handle;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
