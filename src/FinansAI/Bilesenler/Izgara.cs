using DevExpress.Data;
using DevExpress.Utils;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraGrid.Views.Grid.ViewInfo;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>DevExpress GridControl'ü uygulamanın ortak ayarları ve renkleriyle kurar.</summary>
internal static class Izgara
{
    private const int SatirBoyu = 42;

    public static (GridControl Izgara, GridView Gorunum) Olustur(string ad)
    {
        var olcek = 1f;
        var izgara = new GridControl { Name = ad, Dock = DockStyle.Fill };
        var gorunum = new GridView(izgara) { Name = ad + "Gorunum" };
        izgara.MainView = gorunum;
        izgara.ViewCollection.Add(gorunum);
        gorunum.OptionsBehavior.Editable = false;
        gorunum.OptionsBehavior.AutoPopulateColumns = false;
        gorunum.OptionsView.ShowGroupPanel = false;
        gorunum.OptionsView.ShowIndicator = false;
        gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        gorunum.OptionsMenu.EnableColumnMenu = false;
        gorunum.OptionsHint.ShowCellHints = gorunum.OptionsHint.ShowColumnHeaderHints = false;
        izgara.MenuManager = MenuYoneticisi.Ornek;
        gorunum.FocusRectStyle = DrawFocusRectStyle.None;
        gorunum.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        izgara.HandleCreated += (_, _) => Boyutla();
        izgara.DpiChangedAfterParent += (_, _) => Boyutla();
        gorunum.CustomDrawColumnHeader += BaslikCiz;
        gorunum.MouseWheel += SayfayaBirak;
        Tema.Degisti += TemaDegisti;
        izgara.Disposed += (_, _) => Tema.Degisti -= TemaDegisti;
        Boya(gorunum);
        CubukTak(izgara, gorunum);
        return (izgara, gorunum);

        void TemaDegisti(object? gonderen, EventArgs e) => Boya(gorunum);
        void Boyutla()
        {
            var k = izgara.DeviceDpi / 96f;
            gorunum.RowHeight = (int)(SatirBoyu * k);
            gorunum.ColumnPanelRowHeight = (int)(40 * k);
            // Sütun genişlikleri %100 ölçeğe göre yazılır; büyük ölçekli ekranda tarih ve tutar sığsın diye onlar da büyütülür.
            foreach (GridColumn s in gorunum.Columns)
            {
                s.MinWidth = (int)(20 * k);
                s.Width = (int)MathF.Round(s.Width * k / olcek);
            }
            olcek = k;
        }
    }

    /// <summary>
    /// DevExpress'in gri yollu çubuğu yerine sayfadakiyle aynı ince çubuk. Tablonun üstünde değil, kartın kenar boşluğunda durur;
    /// sütunlar çubuğa yer açmak için daralmaz.
    /// </summary>
    private static void CubukTak(GridControl izgara, GridView gorunum)
    {
        gorunum.VertScrollVisibility = DevExpress.XtraGrid.Views.Base.ScrollVisibility.Never;
        var cubuk = new KaydirmaCubugu { Name = izgara.Name + "Cubuk", AccessibleName = "Tabloyu kaydır", Visible = false };
        izgara.Disposed += (_, _) => cubuk.Dispose();
        izgara.ParentChanged += (_, _) =>
        {
            if (izgara.Parent is not { } kart || cubuk.IsDisposed) return;
            kart.Controls.Add(cubuk);
            cubuk.BringToFront();
        };
        cubuk.Kaydirildi += (_, yer) => gorunum.TopRowPixel = Math.Clamp(yer, 0, Math.Max(0, Toplam() - Alan().Height));
        izgara.Paint += (_, _) =>
        {
            if (izgara.Parent is not { } kart) return;
            var (k, alan, toplam) = (izgara.DeviceDpi / 96f, Alan(), Toplam());
            cubuk.Goster(gorunum.TopRowPixel, toplam);
            cubuk.Bounds = new Rectangle(Math.Min(izgara.Right - (int)(2 * k), kart.ClientSize.Width - (int)(9 * k)), izgara.Top + alan.Top, (int)(9 * k), alan.Height);
            cubuk.Visible = alan.Height > 0 && toplam > alan.Height;
        };

        Rectangle Alan() => ((GridViewInfo)gorunum.GetViewInfo()).ViewRects.Rows;
        int Toplam() => ((GridViewInfo)gorunum.GetViewInfo()).RowsInfo.FirstOrDefault() is { } satir ? gorunum.RowCount * satir.TotalBounds.Height : 0;
    }

    /// <summary>Tablonun o yönde kayacak satırı kalmadıysa tekerlek sayfayı kaydırır.</summary>
    private static void SayfayaBirak(object? gonderen, MouseEventArgs e)
    {
        var gorunum = (GridView)gonderen!;
        var bitti = e.Delta > 0
            ? gorunum.TopRowIndex == 0 && gorunum.TopRowPixel == 0
            : gorunum.RowCount == 0 || gorunum.IsRowVisible(gorunum.GetVisibleRowHandle(gorunum.RowCount - 1)) == RowVisibleState.Visible;
        if (!bitti) return;
        for (Control? c = gorunum.GridControl.Parent; c is not null; c = c.Parent)
        {
            if (c is not SayfaAlani sayfa) continue;
            sayfa.TekerlekleKaydir(e.Delta);
            DXMouseEventArgs.GetMouseArgs(e).Handled = true;
            return;
        }
    }

    /// <summary>Seçili satır vurgusunu açar ya da kapatır (hiçbir kayıt düzenlenmiyorken ilk satır seçili görünmesin diye).</summary>
    public static void SeciliyiVurgula(this GridView gorunum, bool acik) => gorunum.OptionsSelection.EnableAppearanceFocusedRow = acik;

    private static void BaslikCiz(object? gonderen, ColumnHeaderCustomDrawEventArgs e)
    {
        if (e.Column is null) return;
        var g = e.Cache.Graphics;
        var durum = g.Save();
        Cizim.Hazirla(g);
        var (p, k) = (Tema.Renkler, ((GridView)gonderen!).GridControl.DeviceDpi / 96f);
        using (var zemin = new SolidBrush(Kart.DuzRenk)) g.FillRectangle(zemin, Rectangle.Inflate(e.Bounds, 1, 1));
        Cizim.Cizgi(g, Cizim.Karistir(p.Kenar, Kart.DuzRenk), e.Bounds.X, e.Bounds.Bottom - 0.5f, e.Bounds.Right, e.Bounds.Bottom - 0.5f);
        var font = YaziTipi.Orta(12.5f * k);
        var saga = e.Column.AppearanceHeader.TextOptions.HAlignment == HorzAlignment.Far;
        var alan = RectangleF.Inflate(e.Bounds, -8 * k, 0);
        Cizim.Metin(g, e.Column.Caption, font, p.SilikMetin, alan, saga ? StringAlignment.Far : StringAlignment.Near);
        if (e.Column.SortOrder != ColumnSortOrder.None)
        {
            var en = Cizim.Genislik(g, e.Column.Caption, font);
            Cizim.Ucgen(g, e.Column.SortOrder == ColumnSortOrder.Ascending, p.SilikMetin, saga ? alan.Right - en - 14 * k : alan.X + en + 7 * k, e.Bounds.Y + e.Bounds.Height / 2f - 3 * k, 6 * k);
        }
        g.Restore(durum);
        e.Handled = true;
    }

    public static GridColumn Sutun(this GridView gorunum, string alan, string baslik, int genislik, string? bicim = null, bool saga = false, bool sabit = false, bool soluk = false)
    {
        var sutun = gorunum.Columns.AddVisible(alan, baslik);
        sutun.Width = genislik;
        if (sabit) sutun.OptionsColumn.FixedWidth = true;
        if (bicim is not null)
        {
            sutun.DisplayFormat.FormatType = FormatType.Custom;
            sutun.DisplayFormat.FormatString = bicim;
        }
        if (saga)
        {
            sutun.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
            sutun.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
        }
        if (soluk)
        {
            sutun.Tag = "soluk";
            sutun.AppearanceCell.ForeColor = Tema.Renkler.SolukMetin;
        }
        return sutun;
    }

    /// <summary>Hücreyi renk noktalı bir etiket olarak çizer (kategori gibi).</summary>
    public static void EtiketYap(this GridColumn sutun, string renkAlani)
    {
        var gorunum = (GridView)sutun.View;
        gorunum.CustomDrawCell += (_, e) =>
        {
            if (e.Column != sutun || e.DisplayText.Length == 0) return;
            e.Appearance.DrawBackground(e.Cache, e.Bounds);
            var k = gorunum.GridControl.DeviceDpi / 96f;
            var renk = gorunum.GetRowCellValue(e.RowHandle, renkAlani) as string ?? "#94A3B8";
            var g = e.Cache.Graphics;
            var durum = g.Save();
            EtiketCiz(g, e.DisplayText, Cizim.Renk(renk), e.Bounds, k);
            g.Restore(durum);
            e.Handled = true;
        };
    }

    /// <summary>Veriyi yeniler ama kullanıcının seçtiği kaydı seçili tutar; kayıt listede yer değiştirmiş olsa bile.</summary>
    public static void VeriyiYenile<T>(this GridView gorunum, List<T> satirlar, Func<T, int> kimlik) where T : class
    {
        var secili = gorunum.Secili<T>() is { } s ? kimlik(s) : (int?)null;
        gorunum.GridControl.DataSource = satirlar;
        if (secili is { } id && satirlar.FindIndex(x => kimlik(x) == id) is var i and >= 0) gorunum.FocusedRowHandle = gorunum.GetRowHandle(i);
    }

    /// <summary>Bir kayda çift tıklanınca. Başlığa ve boş alana çift tıklamak sayılmaz.</summary>
    public static void CiftTiklaninca<T>(this GridView gorunum, Action<T> isler) where T : class => gorunum.DoubleClick += (_, _) =>
    {
        var yer = gorunum.CalcHitInfo(gorunum.GridControl.PointToClient(Control.MousePosition));
        if (yer.InRow && gorunum.GetRow(yer.RowHandle) is T satir) isler(satir);
    };

    /// <summary>Seçili satırın verisi; satır yoksa null.</summary>
    public static T? Secili<T>(this GridView gorunum) where T : class => gorunum.GetFocusedRow() as T;

    internal static void EtiketCiz(Graphics g, string metin, Color renk, RectangleF hucre, float k)
    {
        Cizim.Hazirla(g);
        var p = Tema.Renkler;
        var font = YaziTipi.Orta(12.5f * k);
        var en = Math.Min(hucre.Width - 6 * k, Cizim.Genislik(g, metin, font) + 32 * k);
        var r = new RectangleF(hucre.X + 1 * k, hucre.Y + (hucre.Height - 24 * k) / 2, en, 24 * k);
        Cizim.Yuzey(g, r, r.Height / 2, Color.Empty, Color.Empty, Cizim.Karistir(Cizim.Seffaf(p.Metin, 34), Kart.DuzRenk));
        Cizim.Nokta(g, renk, r.X + 10 * k, r.Y + r.Height / 2 - 3.5f * k, 7 * k);
        Cizim.Metin(g, metin, font, p.Metin, new RectangleF(r.X + 23 * k, r.Y, r.Width - 28 * k, r.Height));
    }

    private static void Boya(GridView v)
    {
        var (p, zemin) = (Tema.Renkler, Kart.DuzRenk);
        var secili = Cizim.Karistir(p.SatirSecili, zemin);
        v.Appearance.Empty.BackColor = zemin;
        v.Appearance.Empty.Options.UseBackColor = true;
        foreach (var satir in new[] { v.Appearance.Row, v.Appearance.HeaderPanel, v.Appearance.FooterPanel, v.Appearance.GroupRow })
        {
            satir.BackColor = zemin;
            satir.Options.UseBackColor = true;
        }
        v.Appearance.Row.ForeColor = v.Appearance.FooterPanel.ForeColor = v.Appearance.GroupRow.ForeColor = p.Metin;
        v.Appearance.HeaderPanel.ForeColor = p.SilikMetin;
        foreach (var satir in new[] { v.Appearance.FocusedRow, v.Appearance.SelectedRow, v.Appearance.HideSelectionRow })
        {
            satir.BackColor = secili;
            satir.ForeColor = p.Metin;
            satir.Options.UseBackColor = satir.Options.UseForeColor = true;
        }
        v.Appearance.HorzLine.BackColor = Cizim.Karistir(p.Kenar, zemin);
        v.Appearance.HorzLine.Options.UseBackColor = true;
        foreach (GridColumn s in v.Columns)
            if (s.Tag is "soluk") s.AppearanceCell.ForeColor = p.SolukMetin;
    }
}
