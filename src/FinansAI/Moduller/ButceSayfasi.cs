using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Moduller;

public sealed class ButceSayfasi : Modul
{
    public ButceSayfasi(VeriOlaylari olaylar) : base(olaylar)
    {
        Ust.Goster("Bütçe");
        Sayfa.Satir(62, Ust);
    }

    protected override Task YukleAsync() => Task.CompletedTask;
}
