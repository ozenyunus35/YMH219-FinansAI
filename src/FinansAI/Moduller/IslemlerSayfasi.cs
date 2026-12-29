using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Moduller;

public sealed class IslemlerSayfasi : Modul
{
    public IslemlerSayfasi(VeriOlaylari olaylar) : base(olaylar)
    {
        Ust.Goster("İşlemler");
        Sayfa.Satir(62, Ust);
    }

    protected override Task YukleAsync() => Task.CompletedTask;
}
