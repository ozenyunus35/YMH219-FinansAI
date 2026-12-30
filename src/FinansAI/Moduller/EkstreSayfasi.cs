using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Ekstre;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Moduller;

/// <summary>
/// Bankadan indirilen dökümü okur. Kategorileri yapay zekâ önerir, daha önce girilmiş satırları
/// işaretler; kullanıcı kontrol edip onaylamadan hiçbir şey kaydedilmez.
/// </summary>
public sealed class EkstreSayfasi : Modul
{
    private readonly EkstreServisi _ekstre;
    private readonly HesapServisi _hesaplar;
    private readonly KategoriServisi _kategoriler;
    private readonly SecimDugmesi<int?> _hesap = new("Ekstrenin ait olduğu hesap", "wallet");
    private readonly HapDugme _kaydet;
    private readonly HapDugme _vazgec;
    private readonly GridControl _izgara;
    private readonly GridView _gorunum;
    private readonly RepositoryItemLookUpEdit _giderSecimi = new();
    private readonly RepositoryItemLookUpEdit _gelirSecimi = new();
    private readonly SayfaSatiri _bosSatir;
    private readonly SayfaSatiri _aracSatiri;
    private readonly SayfaSatiri _listeSatiri;
    private readonly LabelControl _bilgi = new() { AutoSizeMode = LabelAutoSizeMode.None, BackColor = Color.Transparent, Tag = 700 };
    private IReadOnlyList<EkstreOnizleme> _satirlar = [];
    private int _atlanan;
    private string? _sonDosya;
    private int? _sonHesap;
    private bool _duzeltildi;

    public EkstreSayfasi(VeriOlaylari olaylar, EkstreServisi ekstre, HesapServisi hesaplar, KategoriServisi kategoriler) : base(olaylar)
    {
        (_ekstre, _hesaplar, _kategoriler) = (ekstre, hesaplar, kategoriler);
        _kaydet = Dugmeler.Ana("Kaydet", "check", (_, _) => Kaydet());
        _kaydet.Name = "btnEkstreKaydet";
        _vazgec = Dugmeler.Yan("Vazgeç", "arrow-left", (_, _) => Goster([], 0));
        Ust.Ekle(_vazgec, _kaydet);

        (_izgara, _gorunum) = Izgara.Olustur("ekstre");
        _gorunum.OptionsBehavior.Editable = true;
        _gorunum.OptionsView.ShowButtonMode = DevExpress.XtraGrid.Views.Base.ShowButtonModeEnum.ShowForFocusedRow;
        _gorunum.Sutun(nameof(EkstreOnizleme.Secili), "Ekle", 60, sabit: true);
        Kilitle(_gorunum.Sutun(nameof(EkstreOnizleme.Tarih), "Tarih", 100, "dd.MM.yyyy", sabit: true, soluk: true));
        Kilitle(_gorunum.Sutun(nameof(EkstreOnizleme.Aciklama), "Açıklama", 300));
        var kategori = _gorunum.Sutun(nameof(EkstreOnizleme.KategoriId), "Kategori", 230);
        var guven = _gorunum.Sutun(nameof(EkstreOnizleme.Guven), "Yapay zekâ", 150, soluk: true);
        Kilitle(guven);
        kategori.AppearanceCell.TextOptions.HAlignment = guven.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Near;
        var tutar = _gorunum.Sutun(nameof(EkstreOnizleme.Tutar), "Tutar", 140, saga: true, sabit: true);
        Kilitle(tutar);
        foreach (var secim in new[] { _giderSecimi, _gelirSecimi })
        {
            secim.DisplayMember = nameof(ListeOgesi.Ad);
            secim.ValueMember = nameof(ListeOgesi.Id);
            secim.Columns.Add(new LookUpColumnInfo(nameof(ListeOgesi.Ad)));
            secim.ShowHeader = secim.ShowFooter = false;
            secim.NullText = "Kategorisiz";
            _izgara.RepositoryItems.Add(secim);
        }
        _gorunum.CustomRowCellEdit += (_, e) =>
        {
            if (e.Column == kategori && _gorunum.GetRow(e.RowHandle) is EkstreOnizleme s) e.RepositoryItem = s.Tur == KategoriTuru.Gelir ? _gelirSecimi : _giderSecimi;
        };
        _gorunum.CustomColumnDisplayText += (_, e) =>
        {
            if (e.ListSourceRowIndex < 0 || e.ListSourceRowIndex >= _satirlar.Count) return;
            var s = _satirlar[e.ListSourceRowIndex];
            if (e.Column == tutar) e.DisplayText = Bicim.Tl(s.Tutar);
            else if (e.Column == guven) e.DisplayText = s.ZatenVar ? "Zaten kayıtlı" : s.Guven is { } g ? $"%{g * 100:N0} emin" : "Emin değil, sen seç";
        };
        _gorunum.RowCellStyle += (_, e) =>
        {
            if (_gorunum.GetRow(e.RowHandle) is not EkstreOnizleme s) return;
            if (!s.Secili) e.Appearance.ForeColor = Tema.Renkler.SilikMetin;
            else if (e.Column == tutar && s.Tutar > 0) e.Appearance.ForeColor = Tema.Renkler.Iyi;
            else if (e.Column == guven && s.Guven is null) e.Appearance.ForeColor = Tema.Renkler.Uyari;
        };
        // Onay kutusu tek tıklamada değişsin; kullanıcının satırdan çıkması beklenmez.
        _gorunum.CellValueChanging += (_, e) =>
        {
            if (e.Column.FieldName == nameof(EkstreOnizleme.Secili)) BeginInvoke(() => { _gorunum.PostEditor(); _gorunum.UpdateCurrentRow(); OzetiYaz(); });
        };

        var liste = new Kart { Duz = true, IcBosluk = 8 };
        liste.Controls.Add(_izgara);
        var birak = new BirakmaAlani([.. ekstre.DesteklenenUzantilar]);
        birak.DosyaSecildi += (_, yol) => Ac(yol);
        birak.OrnekIstendi += (_, _) => OrnekAc();

        Sayfa.Satir(62, Ust);
        _bosSatir = Sayfa.DolanSatir(440, birak);
        _aracSatiri = Sayfa.Satir(38, new AracSatiri([_hesap, _bilgi]));
        _listeSatiri = Sayfa.DolanSatir(420, liste);
        _gorunum.CellValueChanged += (_, _) => _duzeltildi = true;
        _hesap.Degisti += (_, _) => HesapDegisti();
        Goster([], 0);

        static void Kilitle(DevExpress.XtraGrid.Columns.GridColumn sutun) => sutun.OptionsColumn.AllowEdit = false;
    }

    protected override async Task YukleAsync()
    {
        var hesaplar = await _hesaplar.ListeleAsync();
        if (hesaplar.Count > 0)
            _hesap.Doldur([.. hesaplar.Select(h => (h.Hesap.Ad, (int?)h.Hesap.Id))], _hesap.Secili ?? (hesaplar.FirstOrDefault(h => h.Hesap is BankaHesabi) ?? hesaplar[0]).Hesap.Id);
        var kategoriler = await _kategoriler.ListeleAsync();
        _giderSecimi.DataSource = Ogeler(KategoriTuru.Gider);
        _gelirSecimi.DataSource = Ogeler(KategoriTuru.Gelir);

        List<ListeOgesi> Ogeler(KategoriTuru tur) => [.. kategoriler.Where(k => k.Tur == tur).Select(k => new ListeOgesi(k.Id, k.Ad)).OrderBy(k => k.Ad, StringComparer.Create(Bicim.Tr, true))];
    }

    protected override void RenkleriUygula() => _bilgi.Appearance.ForeColor = Tema.Renkler.SolukMetin;

    private void Ac(string yol) => Guvenli.Calistir(this, async () =>
    {
        if (_hesap.Secili is not { } hesap) throw new DogrulamaHatasi("Hesap", "Önce Hesaplar sayfasından bir hesap ekle.");
        var sonuc = await _ekstre.OnizleAsync(yol, hesap);
        (_sonDosya, _sonHesap, _duzeltildi) = (yol, hesap, false);
        Goster(sonuc.Satirlar, sonuc.Atlanan);
    });

    /// <summary>Hangi satırların zaten kayıtlı olduğu hesaba bağlıdır; hesap değişince dosya yeniden okunur.</summary>
    private void HesapDegisti()
    {
        if (_sonDosya is not { } yol) return;
        if (_duzeltildi && !Guvenli.Onayla(this, "Hesabı değiştirince dosya yeniden okunur ve yaptığın düzeltmeler silinir.\nDevam edilsin mi?", "Hesabı değiştir")) _hesap.Ayarla(_sonHesap);
        else Ac(yol);
    }

    /// <summary>Elinde döküm olmayanlar için programa gömülü örnek dosyayı açar.</summary>
    private void OrnekAc()
    {
        var yol = Path.Combine(Path.GetTempPath(), "FinansAI-ornek-ekstre.csv");
        using (var kaynak = typeof(EkstreSayfasi).Assembly.GetManifestResourceStream("ornek.ekstre")!)
        using (var hedef = File.Create(yol)) kaynak.CopyTo(hedef);
        Ac(yol);
    }

    private void Goster(IReadOnlyList<EkstreOnizleme> satirlar, int atlanan)
    {
        _satirlar = satirlar;
        _atlanan = atlanan;
        _izgara.DataSource = satirlar;
        var dolu = satirlar.Count > 0;
        if (!dolu) _sonDosya = null;
        _bosSatir.Gorunur = !dolu;
        _aracSatiri.Gorunur = _listeSatiri.Gorunur = _kaydet.Visible = _vazgec.Visible = dolu;
        RenkleriUygula();
        OzetiYaz();
        Sayfa.Diz();
    }

    private void OzetiYaz()
    {
        var secili = _satirlar.Count(s => s.Secili);
        Ust.Goster("Ekstre yükle", _satirlar.Count == 0
            ? "Bankanın verdiği dökümü yükle, harcamaların kendiliğinden kategorilere ayrılsın."
            : "Kategorileri kontrol et, istemediğin satırların işaretini kaldır.");
        var (var_, onerilen) = (_satirlar.Count(s => s.ZatenVar), _satirlar.Count(s => s.Guven is not null));
        _bilgi.Text = $"{_satirlar.Count} satır okundu, {onerilen} tanesinin kategorisini yapay zekâ buldu"
            + (var_ > 0 ? $", {var_} tanesi zaten kayıtlı" : "") + (_atlanan > 0 ? $", {_atlanan} satır okunamadı" : "") + ".";
        _kaydet.Text = $"{secili} satırı kaydet";
        _kaydet.Enabled = secili > 0;
        Ust.PerformLayout();
    }

    private void Kaydet()
    {
        if (_hesap.Secili is not { } hesap) return;
        _gorunum.PostEditor();
        _gorunum.UpdateCurrentRow();
        var satirlar = _satirlar;
        // Kayıt sürerken ikinci tıklama satırları iki kez yazmasın.
        _kaydet.Enabled = false;
        Degistir(async () =>
        {
            int adet;
            try
            {
                adet = await _ekstre.KaydetAsync(hesap, satirlar);
            }
            catch
            {
                _kaydet.Enabled = true;
                throw;
            }
            Goster([], 0);
            Bildirim.Goster(this, $"{adet} işlem kaydedildi");
        });
    }

    /// <summary>Dosyanın sürüklenip bırakıldığı alan.</summary>
    private sealed class BirakmaAlani : CizimKontrolu
    {
        private readonly HapDugme _sec;
        private readonly HapDugme _ornek;
        private readonly string[] _uzantilar;
        private bool _ustunde;

        public BirakmaAlani(string[] uzantilar)
        {
            _uzantilar = uzantilar;
            AllowDrop = true;
            AccessibleName = "Ekstre dosyasını buraya bırak";
            SetStyle(ControlStyles.Selectable, false);
            _sec = new HapDugme("Dosya seç", "file-up", DugmeTuru.Ana, (_, _) => DosyaSec()) { Yukseklik = 42 };
            _ornek = new HapDugme("Örnek dosyayla dene", "play", DugmeTuru.Yan, (_, _) => OrnekIstendi?.Invoke(this, EventArgs.Empty)) { Name = "btnOrnekEkstre", Yukseklik = 42 };
            Controls.AddRange([_sec, _ornek]);
        }

        public event EventHandler<string>? DosyaSecildi;
        public event EventHandler? OrnekIstendi;

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            var (a, b, ara) = (_sec.GetPreferredSize(Size.Empty), _ornek.GetPreferredSize(Size.Empty), (int)(10 * Olcek));
            var (x, y) = ((Width - a.Width - b.Width - ara) / 2, Height / 2 + (int)(34 * Olcek));
            _sec.Bounds = new Rectangle(x, y, a.Width, a.Height);
            _ornek.Bounds = new Rectangle(_sec.Right + ara, y, b.Width, b.Height);
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            if (Dosya(e) is null) return;
            e.Effect = DragDropEffects.Copy;
            _ustunde = true;
            Invalidate();
        }

        protected override void OnDragLeave(EventArgs e) { base.OnDragLeave(e); _ustunde = false; Invalidate(); }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            _ustunde = false;
            Invalidate();
            if (Dosya(e) is { } yol) DosyaSecildi?.Invoke(this, yol);
        }

        protected override void Ciz(Graphics g)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            var r = new RectangleF(1, 1, Width - 2, Height - 2);
            Cizim.Yuzey(g, r, 18 * k, _ustunde ? p.Iz : p.KartUst, p.KartAlt);
            using (var yol = Cizim.YuvarlakKose(r, 18 * k))
            using (var kalem = new Pen(_ustunde ? p.Metin : p.GucluKenar, 1.4f * k) { DashPattern = [5, 4] }) g.DrawPath(kalem, yol);
            var y = Height / 2f - 86 * k;
            Cizim.Simge(g, "file-up", p.SolukMetin, Width / 2f - 17 * k, y, 34 * k);
            Cizim.Metin(g, "Ekstre dosyanı buraya bırak", YaziTipi.Baslik(22 * k), p.Metin, new RectangleF(0, y + 46 * k, Width, 32 * k), StringAlignment.Center);
            Cizim.Metin(g, $"Excel ya da CSV ({string.Join(", ", _uzantilar)}). Dosya bilgisayarından çıkmaz, sen onaylamadan hiçbir şey kaydedilmez.",
                YaziTipi.Metin(14 * k), p.SolukMetin, new RectangleF(0, y + 80 * k, Width, 24 * k), StringAlignment.Center);
        }

        private void DosyaSec()
        {
            using var sec = new OpenFileDialog { Filter = $"Banka dökümü|{string.Join(";", _uzantilar.Select(u => "*" + u))}", Title = "Ekstre dosyasını seç" };
            if (sec.ShowDialog(FindForm()) == DialogResult.OK) DosyaSecildi?.Invoke(this, sec.FileName);
        }

        private static string? Dosya(DragEventArgs e) => (e.Data?.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault();
    }
}
