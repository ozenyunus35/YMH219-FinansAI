using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace FinansAI.Bilesenler;

/// <summary>DevExpress yazı kutularının uygulamadaki ortak ayarları.</summary>
internal static class YaziKutusu
{
    /// <summary>Kutuyu kenarsız yapar; yuvarlak çerçeveyi içinde durduğu bileşen çizer.</summary>
    public static void Sadelestir(this BaseEdit kutu)
    {
        kutu.Properties.AutoHeight = false;
        kutu.Properties.BorderStyle = BorderStyles.NoBorder;
    }
}
