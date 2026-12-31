using FinansAI.Core.Arayuzler;

namespace FinansAI.Core.Servisler;

/// <summary>
/// Yapılan bir değişikliğin geri dönüş bileti (Memento deseni). Servis, kaydı eski haline getirecek bilgiyi
/// içine koyar; arayüz bilginin ne olduğunu bilmeden yalnızca "Geri al" der. Bilet bir kez kullanılır.
/// </summary>
public sealed class GeriAlma
{
    private readonly ICalismaBirimiFabrikasi _fabrika;
    private readonly Func<ICalismaBirimi, CancellationToken, Task> _eskiHaleGetir;
    private int _kullanildi;

    internal GeriAlma(ICalismaBirimiFabrikasi fabrika, Func<ICalismaBirimi, CancellationToken, Task> eskiHaleGetir) =>
        (_fabrika, _eskiHaleGetir) = (fabrika, eskiHaleGetir);

    public bool Kullanildi => _kullanildi == 1;

    public async Task UygulaAsync(CancellationToken iptal = default)
    {
        // Düğmeye art arda basılırsa kayıt iki kez eklenmesin.
        if (Interlocked.Exchange(ref _kullanildi, 1) == 1) return;
        try
        {
            await using var birim = _fabrika.Olustur();
            await birim.AtomikAsync(async () =>
            {
                await _eskiHaleGetir(birim, iptal);
                await birim.KaydetAsync(iptal);
            }, iptal);
        }
        catch
        {
            _kullanildi = 0;
            throw;
        }
    }
}
