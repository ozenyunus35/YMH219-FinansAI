using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Moduller;

public sealed class AsistanSayfasi : Modul
{
    public AsistanSayfasi(VeriOlaylari olaylar) : base(olaylar)
    {
        Ust.Goster("Asistan");
        Sayfa.Satir(62, Ust);
    }

    protected override Task YukleAsync() => Task.CompletedTask;
}
