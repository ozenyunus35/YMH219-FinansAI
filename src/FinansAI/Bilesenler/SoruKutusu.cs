using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Finans asistanına soru yazılan hap biçimli kutu.</summary>
public sealed class SoruKutusu : CizimKontrolu
{
    private readonly TextEdit _kutu = new() { Name = "txtSoru", BorderStyle = BorderStyles.NoBorder, AccessibleName = "Asistana sorulacak soru" };
    private readonly HapDugme _gonder;

    public SoruKutusu(string ipucu, int genislik = 0, int yukseklik = 42)
    {
        (Genislik, Yukseklik) = (genislik, yukseklik);
        _kutu.Properties.NullValuePrompt = ipucu;
        _kutu.Properties.MaxLength = 500;
        _kutu.Properties.AutoHeight = false;
        _gonder = new HapDugme("Gönder", "send", DugmeTuru.Ana, (_, _) => Gonder()) { YalnizSimge = true, Name = "btnSor", Yukseklik = yukseklik - 12 };
        _kutu.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            Gonder();
        };
        _kutu.GotFocus += (_, _) => Invalidate();
        _kutu.LostFocus += (_, _) => Invalidate();
        Controls.Add(_kutu);
        Controls.Add(_gonder);
        Tema.Degisti += Boya;
        Boya(null, EventArgs.Empty);
    }

    public int Genislik { get; }
    public int Yukseklik { get; }

    public event EventHandler<string>? Soruldu;

    public string Metin
    {
        get => _kutu.Text;
        set => _kutu.Text = value;
    }

    public bool Mesgul
    {
        set => _gonder.Enabled = !value;
    }

    public void Odaklan() => _kutu.Focus();

    public override Size GetPreferredSize(Size onerilen) => new((int)Math.Min(Genislik * Olcek, (FindForm()?.ClientSize.Width ?? int.MaxValue) * 0.27f), (int)(Yukseklik * Olcek));

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var k = Olcek;
        var d = _gonder.GetPreferredSize(Size.Empty);
        _gonder.Bounds = new Rectangle(Width - d.Width - (int)(6 * k), (Height - d.Height) / 2, d.Width, d.Height);
        var boy = (int)(24 * k);
        _kutu.Bounds = new Rectangle((int)(42 * k), (Height - boy) / 2, _gonder.Left - (int)(50 * k), boy);
    }

    protected override void OnClick(EventArgs e) { base.OnClick(e); _kutu.Focus(); }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Cizim.Yuzey(g, r, r.Height / 2, p.Girdi, p.Girdi, _kutu.ContainsFocus ? p.SolukMetin : p.GucluKenar, p.KenarIsigi);
        Cizim.Simge(g, "sparkles", p.SolukMetin, 16 * k, Height / 2f - 8 * k, 16 * k);
    }

    private void Gonder()
    {
        var soru = _kutu.Text.Trim();
        if (soru.Length == 0 || !_gonder.Enabled) return;
        _kutu.Text = "";
        Soruldu?.Invoke(this, soru);
    }

    private void Boya(object? gonderen, EventArgs e)
    {
        _kutu.BackColor = Tema.Renkler.Girdi;
        _kutu.ForeColor = Tema.Renkler.Metin;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Tema.Degisti -= Boya;
        base.Dispose(disposing);
    }
}
