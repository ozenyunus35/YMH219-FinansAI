using DevExpress.Utils.Drawing.Animation;

namespace FinansAI.Altyapi;

/// <summary>
/// DevExpress'in yumuşak yanıp sönen imleci, odaktaki kutuyu saniyede yüz kez yeniden çizdirir. Windows'ta fark edilmez,
/// Mac'te işlemciyi sürekli çalıştırıp pili bitirir. Orada imleç, yarım saniyede bir yanıp sönen sıradan haline getirilir.
/// </summary>
internal static class SakinImlec
{
    private const int YarimSaniye = 5_000_000;

    public static void Baslat()
    {
        if (CalismaOrtami.Wine) Application.Idle += (_, _) => Yavaslat();
    }

    private static void Yavaslat()
    {
        // İmleç her odak değişiminde yeniden canlandırıldığı için ayar tek seferlik yapılamaz.
        foreach (BaseAnimationInfo canlandirma in XtraAnimator.Current.Animations)
            if (canlandirma.FrameCount > 2 && canlandirma.GetType().Name == "TextEditCaretFadeAnimationInfo")
                (canlandirma.FrameCount, canlandirma.DeltaTick) = (2, YarimSaniye);
    }
}
