using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Darkseed.Game;

/// <summary>
/// Musica de fondo de SOUND/*.MID reproducida de forma nativa por el
/// secuenciador MIDI del sistema (MCI de winmm). El juego original tambien
/// delegaba en el driver MIDI de la tarjeta de sonido, asi que la logica es la
/// misma: cargar el SMF, arrancarlo, pararlo y fundirlo.
///
/// Sound::playMusic usa dos tablas (sound.cpp):
///   - MusicId      -> musica de sala, en bucle (mpAutoLoop = true).
///   - StartMusicId -> musica de una secuencia, una sola vez.
/// Sound::startFadeOut funde a 0 en 1100 ms (MusicPlayer::startFadeOutMusic).
///
/// El secuenciador MCI de Windows no admite "setaudio ... volume" (error 261)
/// y abrir el mapper con midiOutOpen deja sin dispositivo al secuenciador, asi
/// que el fundido conserva la duracion (1100 ms) y corta al final; el volumen
/// no se puede rampar sin un secuenciador propio.
/// </summary>
internal sealed class MidiMusic : IDisposable
{
    private const string Alias = "ds_music";
    private const int FadeDurationMs = 1100;

    private readonly Action<string> _log;
    private readonly StringBuilder _status = new(64);

    private bool _open;
    private string? _path;
    private bool _loop;
    private bool _fading;
    private long _fadeStart;
    private int _playCount;

    public MidiMusic(Action<string> log)
    {
        _log = log;
    }

    /// <summary>Ruta del .MID que esta cargado (null si no hay musica).</summary>
    public string? Current => _open ? _path : null;

    public bool IsPlaying => _open && Mode() == "playing";

    public bool IsFading => _fading;

    /// <summary>Contador de reproducciones (para el log de diagnostico).</summary>
    public int PlayCount => _playCount;

    /// <summary>
    /// Sound::playMusic: abre el fichero, arranca desde el principio y anula
    /// cualquier fundido anterior (MusicPlayer::playMusic aborta el fade).
    /// </summary>
    public bool Play(string path, bool loop)
    {
        Close();
        int error = Send($"open \"{path}\" type sequencer alias {Alias}", null);
        if (error != 0)
        {
            _log($"musica: no se pudo abrir {Path.GetFileName(path)} " +
                 $"({ErrorText(error)})");
            return false;
        }
        _open = true;
        _path = path;
        _loop = loop;
        _fading = false;
        if (PlayFromStart())
        {
            _playCount++;
            _log($"musica {Path.GetFileName(path)} loop={loop}");
            return true;
        }
        Close();
        return false;
    }

    /// <summary>Sound::stopMusic.</summary>
    public void Stop()
    {
        if (!_open)
        {
            return;
        }
        _log($"musica stop {Path.GetFileName(_path ?? "?")}");
        Close();
    }

    /// <summary>Sound::startFadeOut: 1100 ms hasta detener la musica.</summary>
    public void StartFadeOut()
    {
        if (!_open || _fading)
        {
            return;
        }
        _fading = true;
        _fadeStart = Stopwatch.GetTimestamp();
        _log($"musica fadeout {Path.GetFileName(_path ?? "?")}");
    }

    /// <summary>
    /// Hay que llamarlo una vez por frame: cierra el fundido y reinicia la
    /// musica de sala cuando el secuenciador termina (mpAutoLoop = true).
    /// </summary>
    public void Update()
    {
        if (!_open)
        {
            return;
        }
        if (_fading)
        {
            double elapsed =
                (Stopwatch.GetTimestamp() - _fadeStart) * 1000.0 /
                Stopwatch.Frequency;
            if (elapsed >= FadeDurationMs)
            {
                _fading = false;
                _log($"musica fin de fundido ({FadeDurationMs} ms)");
                Stop();
            }
            return;
        }
        if (_loop && Mode() == "stopped")
        {
            if (PlayFromStart())
            {
                _playCount++;
                _log($"musica repite {Path.GetFileName(_path ?? "?")} " +
                     $"#{_playCount}");
            }
        }
    }

    public void Dispose() => Close();

    private bool PlayFromStart()
    {
        // "from 0" es necesario para repetir: sin el, play arranca desde la
        // posicion actual, que al terminar esta al final del fichero.
        int error = Send($"play {Alias} from 0", null);
        if (error != 0)
        {
            _log($"musica: fallo al reproducir {ErrorText(error)}");
            return false;
        }
        return true;
    }

    /// <summary>MCI status ... mode: "playing", "stopped", "paused"...</summary>
    private string Mode()
    {
        _status.Clear();
        int error = Send($"status {Alias} mode", _status);
        return error == 0 ? _status.ToString() : "";
    }

    private void Close()
    {
        if (!_open)
        {
            return;
        }
        _open = false;
        _path = null;
        _fading = false;
        _loop = false;
        Send($"close {Alias}", null);
    }

    private static int Send(string command, StringBuilder? output)
    {
        try
        {
            return MciSendString(command, output, output?.Capacity ?? 0,
                                 IntPtr.Zero);
        }
        catch (Exception error) when (error is DllNotFoundException
                                      or EntryPointNotFoundException)
        {
            // Sin winmm (o sin MCI) el juego sigue sin musica.
            return -1;
        }
    }

    private static string ErrorText(int code)
    {
        if (code < 0)
        {
            return "sin MCI";
        }
        var text = new StringBuilder(128);
        return MciGetErrorString(code, text, text.Capacity)
            ? text.ToString()
            : $"MCI {code}";
    }

    [DllImport("winmm.dll", CharSet = CharSet.Ansi, ExactSpelling = true,
               EntryPoint = "mciSendStringA")]
    private static extern int MciSendString(
        string command, StringBuilder? returnValue, int returnLength,
        IntPtr callback);

    [DllImport("winmm.dll", CharSet = CharSet.Ansi, ExactSpelling = true,
               EntryPoint = "mciGetErrorStringA")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MciGetErrorString(
        int error, StringBuilder text, int textLength);
}
