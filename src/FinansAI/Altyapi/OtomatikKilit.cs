namespace FinansAI.Altyapi;

/// <summary>Fare ve klavye bir süre kullanılmazsa haber verir. Uygulamanın bütün pencerelerini dinler.</summary>
public sealed class OtomatikKilit : IMessageFilter, IDisposable
{
    public const int VarsayilanDakika = 5;

    private const int FareHareketi = 0x0200, TekerDahilSonFare = 0x020E, TusBasildi = 0x0100, SonTus = 0x0109;

    private readonly System.Windows.Forms.Timer _sayac = new() { Interval = 5000 };
    private readonly TimeProvider _saat;
    private readonly Action _sureDoldu;
    private long _sonHareket;
    private Point _sonKonum;

    public OtomatikKilit(TimeProvider saat, Action sureDoldu)
    {
        (_saat, _sureDoldu) = (saat, sureDoldu);
        _sonHareket = saat.GetTimestamp();
        _sayac.Tick += (_, _) => Denetle();
        Application.AddMessageFilter(this);
        _sayac.Start();
    }

    /// <summary>0 ise otomatik kilit kapalıdır.</summary>
    public int Dakika { get; set; } = VarsayilanDakika;

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg is >= TusBasildi and <= SonTus or > FareHareketi and <= TekerDahilSonFare) _sonHareket = _saat.GetTimestamp();
        else if (m.Msg == FareHareketi && Cursor.Position != _sonKonum)
        {
            // Windows, fare kıpırdamadan da hareket mesajı gönderebilir; yalnızca konum değiştiyse sayılır.
            _sonKonum = Cursor.Position;
            _sonHareket = _saat.GetTimestamp();
        }
        return false;
    }

    private void Denetle()
    {
        if (Dakika <= 0 || _saat.GetElapsedTime(_sonHareket) < TimeSpan.FromMinutes(Dakika)) return;
        _sayac.Stop();
        _sureDoldu();
    }

    public void Dispose()
    {
        Application.RemoveMessageFilter(this);
        _sayac.Dispose();
    }
}
