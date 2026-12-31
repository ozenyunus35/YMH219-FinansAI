using FinansAI.Core.Ortak;

namespace FinansAI.Core.Varliklar;

/// <summary>Birikim hedefi: "Tatil için 30.000 TL" gibi.</summary>
public sealed class Hedef : KullaniciyaAitVarlik
{
    /// <summary>Ortalama bir ayın gün sayısı. Tahminlerde kullanılır.</summary>
    private const double AyGunu = 30.44;

    private readonly List<HedefKatkisi> _katkilar = [];

    private Hedef() { }

    public Hedef(string ad, decimal hedefTutar, DateOnly? sonTarih = null, string renk = "#F59E0B") =>
        Duzenle(ad, hedefTutar, sonTarih, renk);

    public string Ad { get; private set; } = "";
    public decimal HedefTutar { get; private set; }
    public DateOnly? SonTarih { get; private set; }
    public string Renk { get; private set; } = "#F59E0B";

    public IReadOnlyCollection<HedefKatkisi> Katkilar => _katkilar;

    public decimal Biriken => _katkilar.Sum(k => k.Tutar);
    public decimal Kalan => Math.Max(0, HedefTutar - Biriken);
    public bool Tamamlandi => Biriken >= HedefTutar;
    public decimal Yuzde => Math.Min(100, Math.Round(Biriken / HedefTutar * 100, 1));

    public void Duzenle(string ad, decimal hedefTutar, DateOnly? sonTarih, string renk)
    {
        Ad = Dogrula.Metin(ad, nameof(Ad), "Hedef adı", 60);
        HedefTutar = Dogrula.PozitifTutar(hedefTutar, nameof(HedefTutar), "Hedef tutarı");
        SonTarih = sonTarih;
        Renk = Dogrula.Renk(renk, nameof(Renk));
    }

    /// <summary>Para ekler. Eksi tutar, hedeften para çekmek anlamına gelir.</summary>
    public void KatkiEkle(decimal tutar, DateOnly tarih)
    {
        if (tutar == 0)
            throw new DogrulamaHatasi("Tutar", "Tutar sıfır olamaz.");
        Dogrula.Tutar(tutar, "Tutar", "Tutar");
        if (Biriken + tutar < 0)
            throw new DogrulamaHatasi("Tutar", $"Hedefte yalnızca {Biriken:N2} var, daha fazlası çekilemez.");
        _katkilar.Add(new HedefKatkisi(tutar, tarih));
    }

    /// <summary>Hedefin katkılarıyla birlikte, henüz kaydedilmemiş bir kopyası. Silineni geri getirmek için kullanılır.</summary>
    internal Hedef Kopyala()
    {
        var kopya = new Hedef(Ad, HedefTutar, SonTarih, Renk);
        kopya._katkilar.AddRange(_katkilar.OrderBy(k => k.Id).Select(k => new HedefKatkisi(k.Tutar, k.Tarih)));
        return kopya;
    }

    /// <summary>Son tarihe yetişmek için ayda biriktirilmesi gereken tutar. Tarih yoksa ya da geçtiyse null.</summary>
    public decimal? GerekenAylikTutar(DateOnly bugun)
    {
        if (SonTarih is not { } son || son <= bugun || Tamamlandi) return null;
        var ay = Math.Max(1, (son.DayNumber - bugun.DayNumber) / AyGunu);
        return Math.Round(Kalan / (decimal)ay, 2);
    }

    /// <summary>Şimdiye kadarki birikme hızıyla hedefe ulaşılacak tarih. Yeterli veri yoksa null.</summary>
    public DateOnly? TahminiBitis(DateOnly bugun)
    {
        if (Tamamlandi) return bugun;
        if (_katkilar.Count == 0 || Biriken <= 0) return null;

        // Bir aydan kısa geçmiş bir ay sayılır; yoksa tek katkı gerçek dışı bir hız gösterir.
        var gecenGun = Math.Max(AyGunu, bugun.DayNumber - _katkilar.Min(k => k.Tarih).DayNumber);
        var kalanGun = (double)Kalan / ((double)Biriken / gecenGun);
        return kalanGun > 365 * 50 ? null : bugun.AddDays((int)Math.Ceiling(kalanGun));
    }
}

/// <summary>Hedefe eklenen ya da hedeften çekilen tek bir tutar.</summary>
public sealed class HedefKatkisi
{
    private HedefKatkisi() { }

    internal HedefKatkisi(decimal tutar, DateOnly tarih)
    {
        Tutar = tutar;
        Tarih = tarih;
    }

    public int Id { get; private set; }
    public decimal Tutar { get; private set; }
    public DateOnly Tarih { get; private set; }
}
