using DevExpress.XtraEditors;
using FinansAI.Core.Ortak;

namespace FinansAI.Altyapi;

/// <summary>Düğme olaylarındaki işleri çalıştırır; hatayı yakalayıp anlaşılır biçimde gösterir. Uygulama bu yüzden kapanmaz.</summary>
public static class Guvenli
{
    public static async void Calistir(Control sahip, Func<Task> isler) => await CalistirAsync(sahip, isler);

    /// <summary>Bitişi beklenebilen hali. Dönen görev hata fırlatmaz; hata kullanıcıya burada gösterilir.</summary>
    public static async Task CalistirAsync(Control sahip, Func<Task> isler)
    {
        try
        {
            await isler();
        }
        catch (OperationCanceledException)
        {
            // Kullanıcı vazgeçti; gösterilecek bir hata yok.
        }
        catch (Exception hata) when (sahip.IsDisposed || sahip.Disposing)
        {
            // Pencere iş bitmeden kapandı (çıkış, kilit); kullanıcıya gösterilecek bir şey yok, izi günlükte kalır.
            if (hata is not (FinansHatasi or ObjectDisposedException)) HataGunlugu.Yaz(hata);
        }
        catch (Exception hata)
        {
            HatayiGoster(sahip.FindForm(), hata);
        }
    }

    public static void HatayiGoster(IWin32Window? sahip, Exception hata)
    {
        if (hata is FinansHatasi)
        {
            XtraMessageBox.Show(sahip, hata.Message, "FinansAI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        HataGunlugu.Yaz(hata);
        XtraMessageBox.Show(sahip, $"Beklenmeyen bir hata oluştu. Verilerin güvende.\n\nTeknik ayrıntı şuraya kaydedildi:\n{HataGunlugu.Yol}",
            "FinansAI", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    /// <summary>Silme gibi geri alınamayan işlerden önce sorar. Varsayılan düğme "Hayır"dır.</summary>
    public static bool Onayla(Control sahip, string soru, string baslik) =>
        XtraMessageBox.Show(sahip.FindForm(), soru, baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    public static void Bilgi(Control sahip, string mesaj) =>
        XtraMessageBox.Show(sahip.FindForm(), mesaj, "FinansAI", MessageBoxButtons.OK, MessageBoxIcon.Information);
}
