using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>
/// Fare tekerleği ve dokunmatik yüzey hareketini piksele çevirir. Dokunmatik yüzey saniyede onlarca küçük adım gönderir;
/// her adımda bir satır atlamak yerine içerik parmağı izler. Piksele yetmeyen parça bir sonraki adıma saklanır.
/// </summary>
internal sealed class Tekerlek
{
    /// <summary>Tekerleğin bir tıkı.</summary>
    private const int Tik = 120;

    /// <summary>Wine, Mac'in dokunmatik yüzeyindeki bir noktalık hareketi bu sayıyla çarpıp iletir.</summary>
    private const float MacCarpani = 6;

    private float _kalan;

    /// <returns>İçeriğin kayacağı piksel; aşağı doğru artı.</returns>
    public int Kaydir(int hareket, float olcek)
    {
        var satir = SystemInformation.MouseWheelScrollLines is > 0 and < 20 and var s ? s : 3;
        var piksel = CalismaOrtami.Wine && hareket % Tik != 0 ? hareket / MacCarpani : hareket * 30f * satir / Tik;
        // Yön değişince eski yönün artığı hareketi geciktirmesin.
        if (Math.Sign(_kalan) == Math.Sign(hareket)) _kalan = 0;
        _kalan -= piksel * olcek;
        var tam = (int)_kalan;
        _kalan -= tam;
        return tam;
    }
}
