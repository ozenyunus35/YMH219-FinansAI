using DevExpress.XtraEditors.Controls;

namespace FinansAI.Altyapi;

/// <summary>DevExpress'in hazır yazılarından kullanıcının görebileceklerinin Türkçesi (sağ tık menüsü, geçersiz değer uyarısı).</summary>
internal sealed class TurkceMetinler : Localizer
{
    public override string Language => "Türkçe";

    public override string GetLocalizedString(StringId id) => id switch
    {
        StringId.TextEditMenuUndo => "Geri al",
        StringId.TextEditMenuCut => "Kes",
        StringId.TextEditMenuCopy => "Kopyala",
        StringId.TextEditMenuPaste => "Yapıştır",
        StringId.TextEditMenuDelete => "Sil",
        StringId.TextEditMenuSelectAll => "Tümünü seç",
        StringId.InvalidValueText => "Geçersiz değer",
        StringId.DataEmpty => "Kayıt yok",
        StringId.DateEditToday => "Bugün",
        StringId.DateEditClear => "Temizle",
        StringId.OK or StringId.XtraMessageBoxOkButtonText => "Tamam",
        StringId.Cancel or StringId.XtraMessageBoxCancelButtonText => "Vazgeç",
        StringId.XtraMessageBoxYesButtonText => "Evet",
        StringId.XtraMessageBoxNoButtonText => "Hayır",
        _ => base.GetLocalizedString(id)
    };
}
