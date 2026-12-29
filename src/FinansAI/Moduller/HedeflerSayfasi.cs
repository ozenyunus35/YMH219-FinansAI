using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Moduller;

public sealed class HedeflerSayfasi : Modul
{
    public HedeflerSayfasi(VeriOlaylari olaylar) : base(olaylar)
    {
        Ust.Goster("Hedefler");
        Sayfa.Satir(62, Ust);
    }

    protected override Task YukleAsync() => Task.CompletedTask;
}
