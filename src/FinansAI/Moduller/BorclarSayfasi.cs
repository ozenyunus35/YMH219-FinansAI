using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Moduller;

public sealed class BorclarSayfasi : Modul
{
    public BorclarSayfasi(VeriOlaylari olaylar) : base(olaylar)
    {
        Ust.Goster("Borç ve alacak");
        Sayfa.Satir(62, Ust);
    }

    protected override Task YukleAsync() => Task.CompletedTask;
}
