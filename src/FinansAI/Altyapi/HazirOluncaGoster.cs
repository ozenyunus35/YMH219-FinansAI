namespace FinansAI.Altyapi;

/// <summary>Pencereyi, içi bütünüyle çizilene kadar görünmez tutar. Kullanıcı boş ya da parça parça dolan bir pencere görmez.</summary>
internal sealed class HazirOluncaGoster
{
    private readonly Form _pencere;
    private readonly Func<bool> _hazirMi;
    private readonly TaskCompletionSource _bitti = new();

    /// <param name="hazirMi">İçerik yerleşti mi. Yerleştikten sonra bekleyen çizimler bitince pencere görünür.</param>
    public HazirOluncaGoster(Form pencere, Func<bool> hazirMi)
    {
        (_pencere, _hazirMi) = (pencere, hazirMi);
        pencere.Opacity = 0;
        Application.Idle += Bak;
        pencere.Disposed += (_, _) => Application.Idle -= Bak;
    }

    /// <summary>Pencere görünür olunca biter.</summary>
    public Task Bitti => _bitti.Task;

    private void Bak(object? gonderen, EventArgs e)
    {
        if (!_pencere.Visible || !_hazirMi()) return;
        Application.Idle -= Bak;
        _pencere.Opacity = 1;
        _pencere.AllowTransparency = false;
        _bitti.SetResult();
    }
}
