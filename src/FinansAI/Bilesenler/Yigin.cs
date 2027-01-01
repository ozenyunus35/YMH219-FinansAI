namespace FinansAI.Bilesenler;

/// <summary>Kartları alt alta dizer; her kartın boyu 96 DPI'a göre verilir.</summary>
public sealed class Yigin : Panel
{
    private (Control Kontrol, float Boy)[] _kartlar = [];

    public Yigin()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    /// <summary>Kartların rahat okunacağı en büyük genişlik (96 DPI).</summary>
    public int EnGenis { get; init; } = 1040;

    public float GerekenYukseklik => _kartlar.Sum(k => k.Boy) + Math.Max(0, _kartlar.Length - 1) * SayfaAlani.Ara;

    public void Goster(params (Control Kontrol, float Boy)[] kartlar)
    {
        SuspendLayout();
        _kartlar = kartlar;
        Controls.Clear();
        Controls.AddRange([.. kartlar.Select(k => k.Kontrol)]);
        ResumeLayout(true);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var k = DeviceDpi / 96f;
        var (y, en) = (0f, (int)Math.Min(Width, EnGenis * k));
        foreach (var (kontrol, boy) in _kartlar)
        {
            kontrol.Bounds = new Rectangle(0, (int)y, en, (int)(boy * k));
            y += (boy + SayfaAlani.Ara) * k;
        }
    }
}
