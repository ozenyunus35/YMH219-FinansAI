namespace FinansAI.Altyapi;

/// <summary>Bir ekranda kayıt değişince diğer ekranların kendini yenilemesi için ortak haber kanalı.</summary>
public sealed class VeriOlaylari
{
    public event EventHandler? Degisti;

    public void Bildir() => Degisti?.Invoke(this, EventArgs.Empty);
}
