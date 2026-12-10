namespace Darkseed.Core;

/// <summary>
/// Morph::draw (morph.cpp): mezcla 17 pasos entre dos pantallas completas
/// dentro de un rectangulo. Solo toca los pixeles donde origen y destino
/// difieren: <c>(src*(16-idx) + dst*idx) >> 4</c>.
/// </summary>
public sealed class Morph
{
    private readonly byte[] _source = new byte[Screen.Width * Screen.Height];
    private readonly byte[] _dest = new byte[Screen.Width * Screen.Height];
    private int _stepCount;
    private int _direction = 1; // 1 = Forward, -1 = Backward

    public (int Left, int Top, int Right, int Bottom) Area { get; private set; }

    public bool Active { get; private set; }

    public void SetArea(int left, int top, int right, int bottom)
    {
        Area = (left, top, right, bottom);
    }

    public void LoadSource(Screen screen) => screen.Pixels.CopyTo(_source, 0);

    public void LoadDest(Screen screen) => screen.Pixels.CopyTo(_dest, 0);

    public void Start(int direction)
    {
        _stepCount = 0;
        _direction = direction;
        Active = true;
    }

    /// <summary>Morph::morphStep: dibuja un paso y devuelve true mientras siga.</summary>
    public bool Step(Screen screen)
    {
        if (_stepCount > 16)
        {
            Active = false;
            return false;
        }
        Draw(screen, _direction > 0 ? _stepCount : 16 - _stepCount);
        _stepCount++;
        if (_stepCount < 17)
        {
            return true;
        }
        Active = false;
        return false;
    }

    private void Draw(Screen screen, int drawIndex)
    {
        (int left, int top, int right, int bottom) = Area;
        int width = right - left;
        for (int y = top; y < bottom && y < Screen.Height; y++)
        {
            int row = y * Screen.Width;
            for (int x = left; x < right && x < Screen.Width; x++)
            {
                int i = row + x;
                if (_source[i] == _dest[i])
                {
                    continue;
                }
                screen.Pixels[i] = (byte)(((_source[i] * (16 - drawIndex)) +
                                           (_dest[i] * drawIndex)) >> 4);
            }
        }
        _ = width;
    }
}
