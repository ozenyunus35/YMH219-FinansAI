using DevExpress.XtraEditors;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>
/// Ana pencerenin ortasında açılan ekran. Yükleme, yenileme ve hata gösterme burada ortaktır;
/// her ekran yalnızca kendi içeriğini ve <see cref="YukleAsync"/> işini tanımlar.
/// </summary>
public abstract class Modul : XtraUserControl
{
    private readonly VeriOlaylari _olaylar;
    private bool _bayat = true;
    private bool _yukleniyor;

    protected Modul(VeriOlaylari olaylar)
    {
        _olaylar = olaylar;
        Dock = DockStyle.Fill;
        Padding = new Padding(16, 8, 16, 16);
        olaylar.Degisti += VeriDegisti;
        Tema.Degisti += TemaDegisti;
        BackColor = Tema.Renkler.Zemin;
    }

    public abstract string Baslik { get; }

    protected abstract Task YukleAsync();

    /// <summary>Tema değişince DevExpress'in kendiliğinden boyamadığı bölümler için.</summary>
    protected virtual void RenkleriUygula() { }

    /// <summary>Ekran öne gelince çağrılır; veri değişmediyse yeniden yüklemez.</summary>
    public void Goster()
    {
        if (_bayat) Yenile();
    }

    protected void Yenile() => Guvenli.Calistir(this, async () =>
    {
        if (_yukleniyor) return;
        _yukleniyor = true;
        _bayat = false;
        try
        {
            await YukleAsync();
        }
        finally
        {
            _yukleniyor = false;
        }
        // Yükleme sürerken yeni bir değişiklik geldiyse bir kez daha yüklenir.
        if (_bayat && Visible) Yenile();
    });

    /// <summary>Bir işi yapar, ardından bütün ekranlara verinin değiştiğini bildirir.</summary>
    protected void Degistir(Func<Task> isler) => Guvenli.Calistir(this, async () =>
    {
        await isler();
        _olaylar.Bildir();
    });

    /// <summary>Kayıt penceresini açar; kaydedildiyse ekranları yeniler.</summary>
    protected void Ac(Form pencere)
    {
        using (pencere)
            if (pencere.ShowDialog(FindForm()) == DialogResult.OK) _olaylar.Bildir();
    }

    protected static FlowLayoutPanel AracCubugu(params Control[] dugmeler)
    {
        var cubuk = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(8, 4, 8, 4), WrapContents = false, BackColor = Color.Transparent };
        cubuk.Controls.AddRange(dugmeler);
        return cubuk;
    }

    /// <summary>Yüzde olarak bölünmüş satır ve sütunlar.</summary>
    protected static TableLayoutPanel Tablo(float[] sutunlar, float[] satirlar, float ilkSatirSabit = 0)
    {
        var tablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = sutunlar.Length, RowCount = satirlar.Length, BackColor = Color.Transparent };
        foreach (var s in sutunlar) tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, s));
        for (var i = 0; i < satirlar.Length; i++)
            tablo.RowStyles.Add(i == 0 && ilkSatirSabit > 0 ? new RowStyle(SizeType.Absolute, ilkSatirSabit) : new RowStyle(SizeType.Percent, satirlar[i]));
        return tablo;
    }

    private void VeriDegisti(object? gonderen, EventArgs e)
    {
        _bayat = true;
        if (Visible && IsHandleCreated) Yenile();
    }

    private void TemaDegisti(object? gonderen, EventArgs e)
    {
        BackColor = Tema.Renkler.Zemin;
        RenkleriUygula();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _olaylar.Degisti -= VeriDegisti;
            Tema.Degisti -= TemaDegisti;
        }
        base.Dispose(disposing);
    }
}
