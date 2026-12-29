using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Moduller;

public sealed class DuzenliOdemelerSayfasi : Modul
{
    public DuzenliOdemelerSayfasi(VeriOlaylari olaylar) : base(olaylar)
    {
        Ust.Goster("Düzenli ödemeler");
        Sayfa.Satir(62, Ust);
    }

    protected override Task YukleAsync() => Task.CompletedTask;
}
