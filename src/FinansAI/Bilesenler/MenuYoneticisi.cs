using DevExpress.Utils.Menu;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>DevExpress bileşenlerinin kendi menülerini (sağ tıkta Kes, Kopyala, Yapıştır) ve açılır listelerini programın menüsüyle açar.</summary>
internal sealed class MenuYoneticisi : IDXMenuManager
{
    public static MenuYoneticisi Ornek { get; } = new();

    public void ShowPopupMenu(DXPopupMenu menu, Control control, Point pos)
    {
        menu.GenerateBeforePopupEvent();
        List<MenuOgesi> ogeler = [];
        var ayrac = false;
        foreach (DXMenuItem oge in menu.Items)
        {
            ayrac |= oge.BeginGroup;
            if (!oge.Visible) continue;
            ogeler.Add(new MenuOgesi(oge.Caption.Replace("&", ""), oge.GenerateClickEvent, Secili: oge is DXMenuCheckItem { Checked: true }, Etkin: oge.Enabled, Ayrac: ayrac && ogeler.Count > 0));
            ayrac = false;
        }
        AcilirMenu.Ac(control, ogeler, new RectangleF(pos.X, pos.Y, 1, 1));
    }

    public IDXMenuManager Clone(Form newForm) => this;
    public void DisposeManager() { }

    /// <summary>Kutunun hazır açılır penceresi yerine programın listesini, takvimini ya da renklerini açar.</summary>
    public static void Bagla(BaseEdit kutu)
    {
        kutu.MenuManager = Ornek;
        if (kutu is PopupBaseEdit acilir) acilir.QueryPopUp += Ac;
    }

    /// <summary>Tablo hücresinde açılan liste kutusu için.</summary>
    public static void Ac(object? gonderen, System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        var kutu = (PopupBaseEdit)gonderen!;
        if (kutu.Properties.ReadOnly || !kutu.Enabled) return;
        var k = kutu.DeviceDpi / 96f;
        // Yuvarlak çerçeveyi form çizer; menü kutuya değil o çerçeveye yaslanır.
        var cerceve = kutu.Parent is KayitFormu ? RectangleF.FromLTRB(-11 * k, -5 * k, kutu.Width + 7 * k, kutu.Height + 5 * k) : kutu.ClientRectangle;
        switch (kutu)
        {
            case LookUpEdit liste:
                var ogeler = ((System.Collections.IEnumerable)liste.Properties.DataSource).Cast<ListeOgesi>();
                AcilirMenu.Ac(kutu, [.. ogeler.Select(o => new MenuOgesi(o.Ad, () => Yaz(o.Id), Secili: Equals(liste.EditValue, o.Id)))], cerceve);
                break;
            case ImageComboBoxEdit secim:
                AcilirMenu.Ac(kutu, [.. secim.Properties.Items.Cast<ImageComboBoxItem>().Select(o => new MenuOgesi(o.Description, () => Yaz(o.Value), Secili: Equals(secim.EditValue, o.Value)))], cerceve);
                break;
            case DateEdit tarih:
                TarihSecici.Ac(kutu, cerceve, (tarih.EditValue as DateTime?)?.Gun(), tarih.Properties.AllowNullInput == DevExpress.Utils.DefaultBoolean.True, gun => Yaz(gun?.Zaman()));
                break;
            case ColorPickEdit renk:
                RenkSecici.Ac(kutu, cerceve, renk.Color, r => renk.Color = r);
                break;
            default:
                e.Cancel = false;
                break;
        }

        void Yaz(object? deger)
        {
            kutu.EditValue = deger;
            // Tabloda açık kutu değeri hemen satıra yazsın.
            (kutu.Parent as DevExpress.XtraGrid.GridControl)?.FocusedView.PostEditor();
        }
    }
}
