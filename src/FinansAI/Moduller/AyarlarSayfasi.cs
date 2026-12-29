using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Moduller;

public sealed class AyarlarSayfasi : Modul
{
    public AyarlarSayfasi(VeriOlaylari olaylar) : base(olaylar)
    {
        Ust.Goster("Ayarlar");
        Sayfa.Satir(62, Ust);
    }

    protected override Task YukleAsync() => Task.CompletedTask;
}
