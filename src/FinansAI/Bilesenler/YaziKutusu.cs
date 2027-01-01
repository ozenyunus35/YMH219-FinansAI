using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;

namespace FinansAI.Bilesenler;

/// <summary>DevExpress yazı kutularının uygulamadaki ortak ayarları.</summary>
internal static class YaziKutusu
{
    /// <summary>Kutuyu kenarsız yapar; yuvarlak çerçeveyi içinde durduğu bileşen çizer.</summary>
    public static void Sadelestir(this BaseEdit kutu)
    {
        kutu.Properties.AutoHeight = false;
        // Sayfa kaydırılırken fare bir kutunun üstünden geçince tarih ya da kategori kendiliğinden değişmesin.
        kutu.Properties.AllowMouseWheel = false;
        kutu.Properties.BorderStyle = BorderStyles.NoBorder;
        // Seçim animasyonu, seçim yokken de kutuyu sürekli yeniden çizdirir; imleçle ilgili öbür yarısı SakinImlec'tedir.
        if (kutu.Properties is RepositoryItemTextEdit yazi) yazi.AdvancedModeOptions.AllowSelectionAnimation = DefaultBoolean.False;
    }
}
