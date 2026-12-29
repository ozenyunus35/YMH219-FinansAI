using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Guvenlik;

namespace FinansAI.Giris;

/// <summary>Parola yazılırken gücünü dört parçalı bir çubukla ve sözle gösterir.</summary>
internal sealed class ParolaGucuCubugu : CizimKontrolu
{
    private const int Parca = 4;

    private ParolaGucu _guc;
    private bool _bos = true;

    public ParolaGucuCubugu()
    {
        SetStyle(ControlStyles.Selectable, false);
        AccessibleName = "Parola gücü";
    }

    public void Goster(string parola)
    {
        _bos = parola.Length == 0;
        _guc = ParolaKurallari.Gucu(parola);
        AccessibleDescription = Aciklama();
        Invalidate();
    }

    protected override void Ciz(Graphics g)
    {
        var k = Olcek;
        var metinGenisligi = 84 * k;
        var bosluk = 5 * k;
        var genislik = (Width - metinGenisligi - bosluk * Parca) / Parca;
        for (var i = 0; i < Parca; i++)
            Cizim.Dolgu(g, new RectangleF(i * (genislik + bosluk), Height / 2f - 2 * k, genislik, 4 * k), 2 * k, !_bos && i < (int)_guc ? Renk() : Tema.Renkler.Iz);
        if (!_bos) Cizim.Metin(g, Aciklama(), YaziTipi.Metin(12.5f * k), Renk(), ClientRectangle, StringAlignment.Far);
    }

    private Color Renk() => _guc switch
    {
        ParolaGucu.CokZayif or ParolaGucu.Zayif => Tema.Renkler.Hata,
        ParolaGucu.Orta => Tema.Renkler.Uyari,
        _ => Tema.Renkler.Iyi
    };

    private string Aciklama() => _bos ? "" : _guc switch
    {
        ParolaGucu.CokZayif or ParolaGucu.Zayif => "Zayıf",
        ParolaGucu.Orta => "Orta",
        ParolaGucu.Guclu => "Güçlü",
        _ => "Çok güçlü"
    };
}
