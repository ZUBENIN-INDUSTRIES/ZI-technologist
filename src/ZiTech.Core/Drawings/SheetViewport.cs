namespace ZiTech.Core.Drawings;

/// <summary>
/// Показ листа в окне: масштаб и сдвиг. «Содержимое» — прямоугольник <c>0…Width × 0…Height</c> в своих единицах
/// (мм для векторного снимка, пиксели для картинки), ось Y вниз; «экран» — пиксели окна показа.
/// Состояние живёт только в окне — в документ не пишется.
/// </summary>
public sealed class SheetViewport
{
    /// <summary>Во сколько раз можно приблизить от «вписать».</summary>
    public const double MaxOverFit = 64;
    /// <summary>Во сколько раз можно отдалить от «вписать».</summary>
    public const double MinOverFit = 0.25;
    /// <summary>Сколько пикселей содержимого остаётся в окне при сдвиге (чтобы лист не потерялся).</summary>
    public const double KeepVisible = 32;

    public double ContentWidth { get; private set; }
    public double ContentHeight { get; private set; }
    public double ViewWidth { get; private set; }
    public double ViewHeight { get; private set; }

    /// <summary>Пикселей экрана на единицу содержимого.</summary>
    public double Scale { get; private set; } = 1;
    /// <summary>Где на экране левый верхний угол содержимого.</summary>
    public double OffsetX { get; private set; }
    public double OffsetY { get; private set; }

    /// <summary>Режим «вписать»: при смене размера окна лист подгоняется заново.</summary>
    public bool IsFit { get; private set; } = true;

    public bool IsEmpty => ContentWidth <= 0 || ContentHeight <= 0 || ViewWidth <= 0 || ViewHeight <= 0;

    /// <summary>Масштаб, при котором лист целиком помещается в окно.</summary>
    public double FitScale => IsEmpty ? 1 : Math.Min(ViewWidth / ContentWidth, ViewHeight / ContentHeight);

    public double MinScale => FitScale * MinOverFit;
    public double MaxScale => FitScale * MaxOverFit;

    /// <summary>Новое содержимое (другой эскиз) — показать целиком.</summary>
    public void SetContent(double width, double height)
    {
        ContentWidth = Math.Max(0, width);
        ContentHeight = Math.Max(0, height);
        Fit();
    }

    /// <summary>Размер окна показа: «вписать» — подогнать заново, иначе центр вида остаётся на месте.</summary>
    public void SetView(double width, double height)
    {
        width = Math.Max(0, width);
        height = Math.Max(0, height);
        if (width == ViewWidth && height == ViewHeight) return;
        var (cx, cy) = ToContent(ViewWidth / 2, ViewHeight / 2);
        var had = !IsEmpty;
        ViewWidth = width;
        ViewHeight = height;
        if (IsFit || !had) { Fit(); return; }
        OffsetX = ViewWidth / 2 - cx * Scale;
        OffsetY = ViewHeight / 2 - cy * Scale;
        Clamp();
    }

    /// <summary>Показать весь лист по центру окна.</summary>
    public void Fit()
    {
        IsFit = true;
        Scale = FitScale;
        OffsetX = (ViewWidth - ContentWidth * Scale) / 2;
        OffsetY = (ViewHeight - ContentHeight * Scale) / 2;
    }

    /// <summary>Изменить масштаб в <paramref name="factor"/> раз так, чтобы точка экрана осталась над той же точкой листа.</summary>
    public void ZoomAt(double screenX, double screenY, double factor)
    {
        if (IsEmpty || factor <= 0 || double.IsNaN(factor)) return;
        SetScaleAt(screenX, screenY, Scale * factor);
    }

    /// <summary>Задать масштаб вокруг центра окна.</summary>
    public void SetScale(double scale) => SetScaleAt(ViewWidth / 2, ViewHeight / 2, scale);

    private void SetScaleAt(double screenX, double screenY, double scale)
    {
        if (IsEmpty || double.IsNaN(scale)) return;
        var (cx, cy) = ToContent(screenX, screenY);
        Scale = Math.Clamp(scale, MinScale, MaxScale);
        OffsetX = screenX - cx * Scale;
        OffsetY = screenY - cy * Scale;
        IsFit = false;
        Clamp();
    }

    /// <summary>Сдвинуть лист на экране.</summary>
    public void Pan(double dx, double dy)
    {
        if (IsEmpty) return;
        OffsetX += dx;
        OffsetY += dy;
        IsFit = false;
        Clamp();
    }

    /// <summary>Поставить точку содержимого в центр окна (масштаб не меняется).</summary>
    public void CenterOn(double contentX, double contentY)
    {
        if (IsEmpty) return;
        OffsetX = ViewWidth / 2 - contentX * Scale;
        OffsetY = ViewHeight / 2 - contentY * Scale;
        IsFit = false;
        Clamp();
    }

    public (double X, double Y) ToScreen(double contentX, double contentY) =>
        (OffsetX + contentX * Scale, OffsetY + contentY * Scale);

    public (double X, double Y) ToContent(double screenX, double screenY) =>
        Scale <= 0 ? (0, 0) : ((screenX - OffsetX) / Scale, (screenY - OffsetY) / Scale);

    private void Clamp()
    {
        OffsetX = ClampAxis(OffsetX, ContentWidth * Scale, ViewWidth);
        OffsetY = ClampAxis(OffsetY, ContentHeight * Scale, ViewHeight);
    }

    private static double ClampAxis(double offset, double size, double view)
    {
        var keep = Math.Min(KeepVisible, Math.Min(size, view));
        return Math.Clamp(offset, keep - size, view - keep);
    }
}
