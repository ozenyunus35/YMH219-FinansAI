using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace FinansAI.Altyapi;

/// <summary>Elinde fiş olmayanların okumayı deneyebilmesi için masada çekilmiş gibi duran bir örnek fiş çizer.</summary>
public static class OrnekFis
{
    public const string Isyeri = "ÖRNEK MARKET";
    public const decimal Tutar = 284.75m;

    /// <param name="tarih">Fişin üstünde yazacak gün.</param>
    public static MemoryStream Ciz(DateOnly tarih)
    {
        (string Sol, string Sag)[] satirlar =
        [
            ("", ""), ("TARİH: " + tarih.ToString("dd.MM.yyyy"), "SAAT: 18.42"), ("FİŞ NO: 0045", ""), ("", ""),
            ("SÜT 1 LT", "*42,50"), ("EKMEK", "*15,00"), ("PEYNİR 500 GR", "*168,25"), ("DOMATES", "*59,00"), ("", ""),
            ("ARA TOPLAM", "*284,75"), ("TOPKDV", "*2,82"), ("TOPLAM", "*284,75"), ("", ""), ("KREDİ KARTI", "*284,75")
        ];
        using var resim = new Bitmap(1100, 1300);
        using (var g = Graphics.FromImage(resim))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(Color.FromArgb(70, 62, 55));
            g.TranslateTransform(550, 650);
            g.RotateTransform(2);
            var kagit = new Rectangle(-400, -580, 800, 1160);
            g.FillRectangle(Brushes.WhiteSmoke, kagit);
            using var baslik = new Font("Arial", 46, FontStyle.Bold, GraphicsUnit.Pixel);
            using var yazi = new Font("Arial", 34, FontStyle.Regular, GraphicsUnit.Pixel);
            using var orta = new StringFormat { Alignment = StringAlignment.Center };
            using var sag = new StringFormat { Alignment = StringAlignment.Far };
            g.DrawString(Isyeri, baslik, Brushes.Black, new RectangleF(kagit.X, kagit.Y + 50, kagit.Width, 60), orta);
            g.DrawString("Fırat Mah. No 12 Elazığ", yazi, Brushes.Black, new RectangleF(kagit.X, kagit.Y + 115, kagit.Width, 50), orta);
            for (var i = 0; i < satirlar.Length; i++)
            {
                var satir = new RectangleF(kagit.X + 60, kagit.Y + 170 + i * 66, kagit.Width - 120, 50);
                g.DrawString(satirlar[i].Sol, yazi, Brushes.Black, satir);
                g.DrawString(satirlar[i].Sag, yazi, Brushes.Black, satir, sag);
            }
        }
        var akis = new MemoryStream();
        resim.Save(akis, ImageFormat.Png);
        akis.Position = 0;
        return akis;
    }
}
