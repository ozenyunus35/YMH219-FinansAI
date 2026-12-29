using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Moduller;

public sealed class EkstreSayfasi : Modul
{
    public EkstreSayfasi(VeriOlaylari olaylar) : base(olaylar)
    {
        Ust.Goster("Ekstre yükle");
        Sayfa.Satir(62, Ust);
    }

    protected override Task YukleAsync() => Task.CompletedTask;
}
