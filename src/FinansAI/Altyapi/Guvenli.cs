using FinansAI.Bilesenler;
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

    public static void HatayiGoster(Form? sahip, Exception hata)
    {
        if (hata is FinansHatasi)
        {
            SoruPenceresi.Uyari(sahip, hata.Message);
            return;
        }
        HataGunlugu.Yaz(hata);
        SoruPenceresi.Hata(sahip, $"Verilerin güvende. Teknik ayrıntı şuraya kaydedildi:\n{HataGunlugu.Yol}");
    }

    /// <summary>Geri alınamayan işlerden önce sorar. Enter'a dalgınlıkla basmak bir şey yapmasın diye odak "Vazgeç"tedir.</summary>
    public static bool Onayla(Control sahip, string soru, string baslik, string evet = "Devam et") => SoruPenceresi.Sor(sahip.FindForm(), soru, baslik, evet);

    public static void Bilgi(Control sahip, string mesaj) => SoruPenceresi.Bilgi(sahip.FindForm(), mesaj);
}
