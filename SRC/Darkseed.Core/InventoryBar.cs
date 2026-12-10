namespace Darkseed.Core;

/// <summary>
/// Barra de inventario (inventory.cpp). El original reserva 42 huecos y 9
/// iconos visibles: el primero es el boton de guardar/cargar (objeto 4), el
/// resto son objetos del inventario; al desplazarse aparecen las flechas 42
/// (izquierda) y 43 (derecha). Los iconos son sprites de CBASE.NSP con
/// indice <c>objeto + 42</c> (los TOS no son demo) y el marco de seleccion es
/// el sprite 95.
/// </summary>
public sealed class InventoryBar
{
    public const int MaxInventory = 42;
    public const int MaxIcons = 9;
    public const int MenuObject = 4;
    public const int LeftArrow = 42;
    public const int RightArrow = 43;
    public const int SelectionSprite = 95;
    public const int IconSpriteOffset = 42;

    public const int BarLeft = 139;
    public const int BarTop = 0;
    public const int BarWidth = 334;
    public const int BarHeight = 40;
    public const int IconsLeft = 140;
    public const int IconStride = 37;

    private readonly List<int> _items = new();
    private readonly int[] _iconList = new int[MaxIcons];

    public InventoryBar() => Reset();

    public IReadOnlyList<int> Items => _items;

    public int ViewOffset { get; private set; }

    public int NumIcons { get; private set; } = 1;

    public bool Redraw { get; private set; }

    public bool Visible { get; set; }

    public int Icon(int index) => _iconList[index];

    public void Reset()
    {
        ViewOffset = 0;
        _items.Clear();
        _items.Add(8);
        Update();
    }

    /// <summary>
    /// Carga el inventario de una partida: el original sincroniza el array
    /// completo (objeto 8 incluido), asi que se sustituye tal cual.
    /// </summary>
    public void SetItems(IEnumerable<int> items)
    {
        _items.Clear();
        _items.AddRange(items);
        ViewOffset = 0;
        Update();
    }

    public void AddItem(int item)
    {
        if (_items.Count >= MaxInventory)
        {
            return;
        }
        _items.Add(item);
        Update();
    }

    public void RemoveItem(int item)
    {
        if (_items.Remove(item))
        {
            Update();
        }
    }

    public bool Contains(int item) => _items.Contains(item);

    /// <summary>inventory.cpp:update (63-94).</summary>
    public void Update()
    {
        if (ViewOffset != 0)
        {
            if (_items.Count <= ViewOffset + (MaxIcons - 1))
            {
                ViewOffset = _items.Count - (MaxIcons - 1);
            }
            if (ViewOffset > 50)
            {
                ViewOffset = 0;
            }
        }
        _iconList[0] = MenuObject;
        if (_items.Count + 1 < MaxIcons)
        {
            ViewOffset = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                _iconList[i + 1] = _items[i];
            }
        }
        else
        {
            for (int i = 0; i < MaxIcons - 1; i++)
            {
                _iconList[i + 1] = _items[ViewOffset + i];
            }
            if (ViewOffset + 8 < _items.Count)
            {
                _iconList[8] = RightArrow;
            }
            if (ViewOffset != 0)
            {
                _iconList[1] = LeftArrow;
            }
        }
        NumIcons = Math.Min(_items.Count + 1, MaxIcons);
        Redraw = true;
    }

    /// <summary>Icono bajo un clic en la barra; -1 si cae fuera (inventory.cpp:132-138).</summary>
    public int IconAt(int x)
    {
        if (x < IconsLeft || x > IconsLeft + NumIcons * IconStride)
        {
            return -1;
        }
        int index = (x - IconsLeft) / IconStride;
        return index >= 0 && index < MaxIcons ? _iconList[index] : -1;
    }

    /// <summary>Posicion del sprite del icono i en pantalla (inventory.cpp:116-128).</summary>
    public (int X, int Y) IconPosition(int index, int height) =>
        (IconsLeft + index * IconStride, 20 - height / 2);

    /// <summary>Posicion del marco de seleccion (sprite 95).</summary>
    public (int X, int Y) SelectionPosition(int index, int height) =>
        (BarLeft + index * IconStride, 20 - height / 2);

    public void ClearRedraw() => Redraw = false;

    public void LeftArrowClicked()
    {
        if (ViewOffset > 0)
        {
            ViewOffset--;
            Update();
        }
    }

    public void RightArrowClicked()
    {
        ViewOffset++;
        Update();
    }
}
