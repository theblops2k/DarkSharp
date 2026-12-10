using System.Runtime.InteropServices;

namespace Darkseed.Game;

/// <summary>
/// Oculta de verdad el cursor del sistema (la flecha de Windows) mientras se
/// juega. `Raylib.HideCursor()` cambia el modo de GLFW, pero la flecha del
/// sistema reaparece al cambiar el foco o al alternar ventana/pantalla
/// completa, y se ve encima del cursor del juego (CBASE/GBASE). Aqui se
/// instala un cursor transparente de 1x1 con Win32 y se re-aplica cada frame.
/// No afecta a la posicion del raton: el juego sigue leyendo el puntero normal.
/// </summary>
internal static class SystemCursor
{
    [DllImport("user32.dll")]
    private static extern int ShowCursor(bool show);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCursor(IntPtr cursor);

    [DllImport("user32.dll")]
    private static extern IntPtr CreateCursor(
        IntPtr instance, int hotX, int hotY, int width, int height,
        byte[] andPlane, byte[] xorPlane);

    private static IntPtr _blank;
    private static bool _hidden;

    /// <summary>Handle del cursor transparente (diagnostico).</summary>
    public static IntPtr BlankHandle => _blank;

    /// <summary>Valor final del contador de `ShowCursor` (diagnostico).</summary>
    public static int ShowCount { get; private set; }

    /// <summary>Instala el cursor transparente y baja el contador del sistema.</summary>
    public static void Hide()
    {
        if (_hidden)
        {
            return;
        }
        _hidden = true;
        // El contador lo suben GLFW/driver al crear y enfocar la ventana.
        ShowCount = 0;
        for (int i = 0; i < 8; i++)
        {
            ShowCount = ShowCursor(false);
            if (ShowCount < 0)
            {
                break;
            }
        }
        // 1x1: AND a 1 significa "dejar el fondo" (transparente), XOR a 0.
        _blank = CreateCursor(IntPtr.Zero, 0, 0, 1, 1, [0xFF, 0xFF], [0x00, 0x00]);
        Apply();
    }

    /// <summary>
    /// Se llama cada frame tras dibujar: Windows puede restaurar la flecha al
    /// mover el raton, al recuperar el foco o al salir de pantalla completa.
    /// </summary>
    public static void Apply()
    {
        if (_hidden && _blank != IntPtr.Zero)
        {
            SetCursor(_blank);
        }
    }
}
