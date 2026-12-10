using Darkseed.Core;
using Raylib_cs;

namespace Darkseed.Game;

/// <summary>
/// Voces de SPEECH/*.VOC (Sound::playTosSpeech de sound.cpp). Cada texto de
/// TOSTEXT.BIN tiene su fichero <c>SPEECH/&lt;indice+1&gt;.VOC</c>; el motor
/// original solo reproduce cada voz una vez hasta resetSpeech() y no repite la
/// que ya sono (por ejemplo al volver a mirar el mismo objeto).
///
/// Los .VOC son Creative Voice File de 8 bits sin signo: se reutiliza
/// <see cref="SfxFile"/> para convertirlos a WAV 16 bits y raylib los cachea.
/// Solo suena una voz a la vez (SoundHandle _speechHandle).
/// </summary>
internal sealed class SpeechPlayer : IDisposable
{
    private readonly string _gameDir;
    private readonly Action<string> _log;
    private readonly Dictionary<int, Sound> _cache = [];
    private readonly HashSet<int> _did = [];

    private Sound _current;
    private bool _hasCurrent;
    private int _currentIndex = -1;
    private int _pending = -1;

    public SpeechPlayer(string gameDir, Action<string> log)
    {
        _gameDir = gameDir;
        _log = log;
    }

    /// <summary>Sound::isPlayingSpeech.</summary>
    public bool IsPlaying =>
        _hasCurrent && Raylib.IsSoundPlaying(_current);

    /// <summary>Indice del texto que esta sonando (-1 si ninguno).</summary>
    public int CurrentIndex => IsPlaying ? _currentIndex : -1;

    public int PlayedCount => _did.Count;

    /// <summary>
    /// Copia el array de 978 bytes `_didSpeech` que se guarda al final del
    /// `*.SAV` original.
    /// </summary>
    public byte[] GetDidSpeech()
    {
        var result = new byte[GameState.SpeechCount];
        foreach (int index in _did)
        {
            if (index is >= 0 and < GameState.SpeechCount)
            {
                result[index] = 1;
            }
        }
        return result;
    }

    /// <summary>
    /// Restaura `_didSpeech` al cargar una partida. El original lo lee antes de
    /// volver a habilitar las voces, de modo que no repite las ya oidas.
    /// </summary>
    public void SetDidSpeech(ReadOnlySpan<byte> data)
    {
        _did.Clear();
        int count = Math.Min(data.Length, GameState.SpeechCount);
        for (int i = 0; i < count; i++)
        {
            if (data[i] != 0)
            {
                _did.Add(i);
            }
        }
    }

    /// <summary>
    /// Sound::playTosSpeech(tosIdx): busca SPEECH/(tosIdx+1).VOC; si no existe
    /// no hace nada y no marca la voz como reproducida.
    /// </summary>
    public bool Play(int textIndex)
    {
        if (textIndex < 0 || _did.Contains(textIndex))
        {
            return false;
        }
        if (!Raylib.IsAudioDeviceReady())
        {
            // La intro arranca antes de InitAudioDevice(): se guarda para el
            // primer Update con dispositivo listo.
            _pending = textIndex;
            return false;
        }
        string path = Path.Combine(_gameDir, "SPEECH", $"{textIndex + 1}.VOC");
        if (!File.Exists(path))
        {
            return false;
        }
        if (!_cache.TryGetValue(textIndex, out Sound sound))
        {
            try
            {
                SfxFile voc = SfxFile.Load(path);
                Wave wave = Raylib.LoadWaveFromMemory(".wav", voc.ToWave16());
                sound = Raylib.LoadSoundFromWave(wave);
                Raylib.UnloadWave(wave);
                if (sound.FrameCount == 0)
                {
                    _log($"voz {textIndex + 1}: VOC vacio");
                    return false;
                }
                _cache[textIndex] = sound;
                _log($"voz {textIndex + 1}.VOC {voc.DurationMs}ms " +
                     $"rate={voc.SampleRate}");
            }
            catch (Exception error)
            {
                _log($"voz {textIndex + 1}: {error.Message}");
                return false;
            }
        }
        StopCurrent();
        Raylib.PlaySound(sound);
        _current = sound;
        _hasCurrent = true;
        _currentIndex = textIndex;
        _did.Add(textIndex);
        return true;
    }

    /// <summary>Sound::stopSpeech.</summary>
    public void Stop()
    {
        StopCurrent();
    }

    /// <summary>Reproduce la voz que quedo pendiente antes de abrir el audio.</summary>
    public void Update()
    {
        if (_pending < 0 || !Raylib.IsAudioDeviceReady())
        {
            return;
        }
        int index = _pending;
        _pending = -1;
        Play(index);
    }

    /// <summary>Sound::resetSpeech: se vuelven a permitir todas las voces.</summary>
    public void Reset()
    {
        StopCurrent();
        if (_did.Count > 0)
        {
            _log($"resetSpeech ({_did.Count} voces reproducidas)");
        }
        _did.Clear();
    }

    /// <summary>Sound::resetIndividualSpeech(tosIdx): permite repetir esa voz.</summary>
    public void ResetOne(int textIndex) => _did.Remove(textIndex);

    private void StopCurrent()
    {
        if (_hasCurrent)
        {
            Raylib.StopSound(_current);
            _hasCurrent = false;
        }
    }

    public void Dispose()
    {
        StopCurrent();
        foreach (Sound sound in _cache.Values)
        {
            Raylib.UnloadSound(sound);
        }
        _cache.Clear();
    }
}
