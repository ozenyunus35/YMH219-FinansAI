using FinansAI.Core.Arayuzler;

namespace FinansAI.Core.Servisler;

public sealed class Oturum : IOturum
{
    public OturumBilgisi? Aktif { get; private set; }

    public event EventHandler? Degisti;

    public void Baslat(OturumBilgisi bilgi)
    {
        Aktif = bilgi;
        Degisti?.Invoke(this, EventArgs.Empty);
    }

    public void Bitir()
    {
        if (Aktif is null) return;
        Aktif = null;
        Degisti?.Invoke(this, EventArgs.Empty);
    }
}
