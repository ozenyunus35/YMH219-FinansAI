using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>
/// Satır satır çizilen listelerin ortak davranışı: sığmayınca kaydırma, fare ve klavyeyle seçim, ekran okuyucuya
/// satırları tek tek bildirme. Alt sınıflar yalnızca satırın görünümünü ve tıklanınca ne olacağını belirler.
/// </summary>
public abstract class SatirListesi : CizimKontrolu
{
    private readonly Tekerlek _tekerlek = new();
    private float _kaydirma;

    protected SatirListesi() => AccessibleRole = AccessibleRole.List;

    /// <summary>Bir satırın 96 DPI'daki yüksekliği.</summary>
    protected abstract float SatirBoyu { get; }
    protected abstract int SatirAdedi { get; }

    /// <summary>Kayıt yokken ortada görünen yazı.</summary>
    public string BosMetin { get; set; } = "Kayıt yok";

    public int GerekenYukseklik => (int)(SatirAdedi * SatirBoyu);

    protected int Uzerindeki { get; private set; } = -1;
    protected int Odak { get; private set; }

    /// <summary>Farenin altındaki, fare yoksa klavyeyle gelinen satır.</summary>
    protected int Vurgulu => Uzerindeki >= 0 ? Uzerindeki : Focused && ShowFocusCues && SatirAdedi > 0 ? Odak : -1;

    private float EnCokKaydirma
    {
        get
        {
            var tasan = SatirAdedi * SatirBoyu * Olcek - Height;
            // Birkaç piksellik taşma için kaydırma çubuğu göstermeye değmez.
            return tasan > 8 * Olcek ? tasan : 0;
        }
    }

    protected abstract void SatirCiz(Graphics g, int sira, RectangleF satir);

    /// <summary>Ekran okuyucunun satır için söyleyeceği.</summary>
    protected abstract string SatirAdi(int sira);

    protected virtual bool Tiklanir(int sira) => true;

    /// <summary>Satıra tıklanınca ya da Enter'a basılınca. Klavyede <paramref name="x"/> sıfırdır.</summary>
    protected virtual void Sec(int sira, int x) { }

    /// <summary>Delete tuşuna basılınca.</summary>
    protected virtual void Kaldir(int sira) { }

    /// <summary>Fare satırın üstünde gezerken; satırdaki küçük düğmeler için.</summary>
    protected virtual void Gez(int sira, int x) { }

    /// <summary>Satırlar değişince alt sınıf çağırır. Kullanıcının bulunduğu yer korunur.</summary>
    protected void SatirlarDegisti(bool secilebilir)
    {
        Odak = Math.Clamp(Odak, 0, Math.Max(0, SatirAdedi - 1));
        Uzerindeki = -1;
        _kaydirma = Math.Clamp(_kaydirma, 0, EnCokKaydirma);
        SetStyle(ControlStyles.Selectable, secilebilir);
        TabStop = secilebilir;
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _kaydirma = Math.Clamp(_kaydirma, 0, EnCokKaydirma);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        // Listenin sonuna gelindiyse tekerlek sayfayı kaydırsın.
        if (e.Delta > 0 ? _kaydirma <= 0 : _kaydirma >= EnCokKaydirma) return;
        if (e is HandledMouseEventArgs islenen) islenen.Handled = true;
        if (_tekerlek.Kaydir(e.Delta, Olcek) is var piksel && piksel == 0) return;
        _kaydirma = Math.Clamp(_kaydirma + piksel, 0, EnCokKaydirma);
        UzerindekiniBul(e.X, e.Y);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        UzerindekiniBul(e.X, e.Y);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        Uzerindeki = -1;
        Gez(-1, 0);
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || Bul(e.Y) is not (var i and >= 0)) return;
        Odak = i;
        Sec(i, e.X);
    }

    protected override bool IsInputKey(Keys tus) => tus is Keys.Up or Keys.Down || base.IsInputKey(tus);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (SatirAdedi == 0) return;
        switch (e.KeyCode)
        {
            case Keys.Up: OdagiTasi(Odak - 1); break;
            case Keys.Down: OdagiTasi(Odak + 1); break;
            case Keys.Home: OdagiTasi(0); break;
            case Keys.End: OdagiTasi(SatirAdedi - 1); break;
            case Keys.Enter or Keys.Space when Tiklanir(Odak): Sec(Odak, 0); break;
            case Keys.Delete: Kaldir(Odak); break;
            default: return;
        }
        e.Handled = true;
    }

    private void OdagiTasi(int sira)
    {
        Odak = Math.Clamp(sira, 0, SatirAdedi - 1);
        var (ust, boy) = (Odak * SatirBoyu * Olcek, SatirBoyu * Olcek);
        _kaydirma = Math.Clamp(Math.Clamp(_kaydirma, ust + boy - Height, ust), 0, EnCokKaydirma);
        AccessibilityNotifyClients(AccessibleEvents.Focus, Odak);
        Invalidate();
    }

    protected sealed override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        if (SatirAdedi == 0)
        {
            Cizim.Metin(g, BosMetin, YaziTipi.Metin(13.5f * k), p.SolukMetin, ClientRectangle, StringAlignment.Center, cokSatir: true);
            return;
        }
        var kirpma = g.ClipBounds;
        var kayar = EnCokKaydirma > 0;
        var en = Width - (kayar ? 12 * k : 0);
        for (var i = 0; i < SatirAdedi; i++)
        {
            var satir = new RectangleF(0, i * SatirBoyu * k - _kaydirma, en, SatirBoyu * k);
            if (satir.Bottom <= kirpma.Y) continue;
            if (satir.Y >= Math.Min(Height, kirpma.Bottom)) break;
            if (i > 0) Cizim.Cizgi(g, p.Kenar, 0, satir.Y, en, satir.Y);
            SatirCiz(g, i, satir);
        }
        if (!kayar) return;
        var toplam = Height + EnCokKaydirma;
        var cubuk = new RectangleF(Width - 4 * k, _kaydirma / toplam * Height, 4 * k, Math.Max(24 * k, Height * Height / toplam));
        Cizim.Dolgu(g, cubuk with { Y = Math.Min(cubuk.Y, Height - cubuk.Height) }, 2 * k, p.GucluKenar);
    }

    private void UzerindekiniBul(int x, int y)
    {
        var i = Bul(y);
        Gez(i, x);
        if (i == Uzerindeki) return;
        Uzerindeki = i;
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    private int Bul(int y)
    {
        var i = (int)Math.Floor((y + _kaydirma) / (SatirBoyu * Olcek));
        return i >= 0 && i < SatirAdedi && Tiklanir(i) ? i : -1;
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new ListeErisimi(this);

    /// <summary>Liste tek parça çizildiği için ekran okuyucuya satırları buradan bildirir.</summary>
    private sealed class ListeErisimi(SatirListesi sahip) : ControlAccessibleObject(sahip)
    {
        public override int GetChildCount() => sahip.SatirAdedi;
        public override AccessibleObject? GetChild(int sira) => sira >= 0 && sira < sahip.SatirAdedi ? new SatirErisimi(sahip, this, sira) : null;
        public override AccessibleObject? GetFocused() => sahip.Focused ? GetChild(sahip.Odak) : null;
    }

    private sealed class SatirErisimi(SatirListesi sahip, AccessibleObject liste, int sira) : AccessibleObject
    {
        public override string? Name { get => sahip.SatirAdi(sira); set { } }
        public override AccessibleRole Role => AccessibleRole.ListItem;
        public override AccessibleObject Parent => liste;
        public override string? DefaultAction => sahip.Tiklanir(sira) ? "Aç" : null;
        public override AccessibleStates State => AccessibleStates.Focusable | (sahip.Focused && sahip.Odak == sira ? AccessibleStates.Focused : AccessibleStates.None);
        public override Rectangle Bounds => sahip.RectangleToScreen(Rectangle.Round(new RectangleF(0, sira * sahip.SatirBoyu * sahip.Olcek - sahip._kaydirma, sahip.Width, sahip.SatirBoyu * sahip.Olcek)));

        public override void DoDefaultAction()
        {
            if (sahip.Tiklanir(sira)) sahip.Sec(sira, 0);
        }
    }
}
