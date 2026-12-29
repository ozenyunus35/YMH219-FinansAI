using DevExpress.Utils;
using DevExpress.XtraEditors;
using FinansAI.Altyapi;
using FinansAI.Core.Arayuzler;

namespace FinansAI;

/// <summary>Ana pencere. Şimdilik yalnızca karşılama; ekranlar bir sonraki aşamada eklenecek.</summary>
public sealed class FrmAna : XtraForm
{
    public FrmAna(IOturum oturum)
    {
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1180, 700);
        StartPosition = FormStartPosition.CenterScreen;
        Text = "FinansAI";
        IconOptions.SvgImage = SimgeDeposu.Al("wallet", Tema.Renkler.Vurgu);

        var karsilama = new LabelControl
        {
            Name = "lblKarsilama",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text = $"Hoş geldin, {oturum.Zorunlu.AdSoyad}"
        };
        karsilama.Appearance.Font = new Font("Segoe UI Semibold", 22);
        karsilama.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        Controls.Add(karsilama);
    }
}
