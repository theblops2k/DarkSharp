namespace Darkseed.Core;

/// <summary>
/// Movimiento de un objeto por su path, equivalente a FUN_1e10_6e0b:
/// cada tick decrementa el contador; cuando llega a cero avanza al siguiente
/// punto del .OBT, suma su desplazamiento (escalado por la perspectiva de la
/// sala) y carga su frame.
/// </summary>
public sealed class ObjectMotion
{
    public ObjectAnimation Animation { get; }
    public int Slot { get; }
    public int Index { get; private set; }
    public int Counter { get; private set; }
    public int X { get; private set; }
    public int Y { get; private set; }
    public int Frame { get; private set; }
    public bool Finished { get; private set; }

    /// <summary>Pulso de un solo tick: el recorrido acaba de reiniciarse
    /// (equivalente a `_animation->_objRestarted` para este objeto).</summary>
    public bool Restarted { get; private set; }

    private readonly int _scaleX;
    private readonly int _scaleY;

    public ObjectMotion(ObjectAnimation animation, int slot, int x, int y,
                        int scaleX = 1000, int scaleY = 1000)
    {
        Animation = animation;
        Slot = slot;
        X = x;
        Y = y;
        _scaleX = scaleX;
        _scaleY = scaleY;
        List<ObjectPath> points = animation.GetRecord(slot);
        Index = 0;
        Frame = points.Count > 0 ? points[0].Frame : 0;
        Counter = points.Count > 0 ? Math.Max(1, points[0].Speed) : 1;
    }

    /// <summary>Un tick. Devuelve true si el objeto se ha desplazado.</summary>
    public bool Tick()
    {
        Restarted = false;
        Counter--;
        if (Counter >= 1)
        {
            return false;
        }

        List<ObjectPath> points = Animation.GetRecord(Slot);
        if (points.Count == 0)
        {
            return false;
        }
        Index++;
        if (Index >= points.Count)
        {
            // Vuelta al primer frame: el original hace _locObjFrame = 0 y
            // vuelve a cargar frameNo[0] y su duracion; ademas marca
            // _frameAdvanced (room.cpp:1395-1408), por eso devuelve true.
            Index = 0;
            Finished = true;
            Restarted = true;
            ObjectPath first = points[0];
            Frame = first.Frame;
            Counter = Math.Max(1, first.Speed);
            return true;
        }

        ObjectPath point = points[Index];
        X += point.X * _scaleX / 1000;
        Y += point.Y * _scaleY / 1000;
        Frame = point.Frame;
        Counter = Math.Max(1, point.Speed);
        return true;
    }
}
