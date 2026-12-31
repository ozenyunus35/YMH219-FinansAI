using FinansAI.Core.Ortak;

namespace FinansAI.Core.Varliklar;

public enum BorcYonu
{
    /// <summary>Kullanıcının ödeyeceği para.</summary>
    Borcum = 0,
    /// <summary>Kullanıcıya ödenecek para.</summary>
    Alacagim = 1
}

/// <summary>Taksitli ya da tek seferlik borç veya alacak.</summary>
public sealed class Borc : KullaniciyaAitVarlik
{
    private readonly List<Taksit> _taksitler = [];

    private Borc() { }

    public Borc(string kisiVeyaKurum, BorcYonu yon, decimal toplam, int taksitSayisi, DateOnly ilkVade, string? aciklama = null)
    {
        KisiVeyaKurum = Dogrula.Metin(kisiVeyaKurum, nameof(KisiVeyaKurum), "Kişi veya kurum", 80);
        Yon = yon;
        Toplam = Dogrula.PozitifTutar(toplam, nameof(Toplam), "Toplam tutar");
        Dogrula.Aralik(taksitSayisi, 1, 360, "TaksitSayisi", "Taksit sayısı");
        Aciklama = Dogrula.SecimlikMetin(aciklama, nameof(Aciklama), "Açıklama", 300);
        TaksitleriOlustur(taksitSayisi, ilkVade);
    }

    public string KisiVeyaKurum { get; private set; } = "";
    public BorcYonu Yon { get; private set; }
    public decimal Toplam { get; private set; }
    public string? Aciklama { get; private set; }

    public IReadOnlyCollection<Taksit> Taksitler => _taksitler;

    public decimal Odenen => _taksitler.Where(t => t.Odendi).Sum(t => t.Tutar);
    public decimal Kalan => Toplam - Odenen;
    public bool Kapandi => _taksitler.TrueForAll(t => t.Odendi);

    public Taksit? SiradakiTaksit => _taksitler.Where(t => !t.Odendi).MinBy(t => t.Sira);

    /// <param name="islemId">Ödemenin hesaba yansıdığı işlem; geri alınırken o da silinir.</param>
    public void TaksitOde(int sira, DateOnly tarih, int? islemId = null)
    {
        var taksit = TaksitBul(sira);
        if (taksit.Odendi)
            throw new DogrulamaHatasi("Taksit", $"{sira}. taksit zaten ödenmiş.");
        taksit.Ode(tarih, islemId);
    }

    /// <summary>Taksiti yeniden ödenmemiş yapar ve bağlı işlemin numarasını döndürür.</summary>
    public int? OdemeyiGeriAl(int sira)
    {
        var taksit = TaksitBul(sira);
        var islemId = taksit.IslemId;
        taksit.GeriAl();
        return islemId;
    }

    /// <summary>Ödenmiş taksitleriyle birlikte, henüz kaydedilmemiş bir kopyası. Silineni geri getirmek için kullanılır.</summary>
    internal Borc Kopyala()
    {
        var kopya = new Borc(KisiVeyaKurum, Yon, Toplam, _taksitler.Count, _taksitler.Min(t => t.Vade), Aciklama);
        foreach (var t in _taksitler.Where(t => t.Odendi)) kopya.TaksitBul(t.Sira).Ode(t.OdemeTarihi!.Value, t.IslemId);
        return kopya;
    }

    private Taksit TaksitBul(int sira) =>
        _taksitler.Find(t => t.Sira == sira) ?? throw new DogrulamaHatasi("Taksit", $"{sira}. taksit yok.");

    /// <summary>Tutarı eşit böler; kuruş farkı son taksite eklenir, böylece toplam birebir tutar.</summary>
    private void TaksitleriOlustur(int adet, DateOnly ilkVade)
    {
        var esit = Math.Floor(Toplam / adet * 100) / 100;
        if (esit <= 0)
            throw new DogrulamaHatasi("TaksitSayisi", "Tutar bu kadar taksite bölünemeyecek kadar küçük.");
        for (var i = 0; i < adet; i++)
        {
            var tutar = i == adet - 1 ? Toplam - esit * (adet - 1) : esit;
            _taksitler.Add(new Taksit(i + 1, tutar, ilkVade.AddMonths(i)));
        }
    }
}

public sealed class Taksit
{
    private Taksit() { }

    internal Taksit(int sira, decimal tutar, DateOnly vade)
    {
        Sira = sira;
        Tutar = tutar;
        Vade = vade;
    }

    public int Id { get; private set; }
    public int Sira { get; private set; }
    public decimal Tutar { get; private set; }
    public DateOnly Vade { get; private set; }
    public DateOnly? OdemeTarihi { get; private set; }
    public int? IslemId { get; private set; }

    public bool Odendi => OdemeTarihi is not null;

    public bool Gecikti(DateOnly bugun) => !Odendi && Vade < bugun;

    internal void Ode(DateOnly tarih, int? islemId)
    {
        OdemeTarihi = tarih;
        IslemId = islemId;
    }

    internal void IslemBaginiKopar() => IslemId = null;

    internal void GeriAl()
    {
        OdemeTarihi = null;
        IslemId = null;
    }
}
