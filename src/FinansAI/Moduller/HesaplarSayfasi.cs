using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Moduller;

public sealed class HesaplarSayfasi : Modul
{
    public HesaplarSayfasi(VeriOlaylari olaylar) : base(olaylar)
    {
        Ust.Goster("Hesaplar");
        Sayfa.Satir(62, Ust);
    }

    protected override Task YukleAsync() => Task.CompletedTask;
}
