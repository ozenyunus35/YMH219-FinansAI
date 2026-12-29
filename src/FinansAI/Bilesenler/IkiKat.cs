namespace FinansAI.Bilesenler;

/// <summary>Aynı sütunda üst üste iki kart. Üsttekinin boyu sabittir, alttaki kalanı doldurur.</summary>
public sealed class IkiKat : Panel
{
    private readonly Control _ust;
    private readonly Control _alt;
    private readonly float _ustBoy;

    public IkiKat(Control ust, Control alt, float ustBoy)
    {
        (_ust, _alt, _ustBoy) = (ust, alt, ustBoy);
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Color.Transparent;
        Controls.AddRange([ust, alt]);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var k = DeviceDpi / 96f;
        var (boy, ara) = ((int)(_ustBoy * k), (int)(SayfaAlani.Ara * k));
        _ust.Bounds = new Rectangle(0, 0, Width, boy);
        _alt.Bounds = new Rectangle(0, boy + ara, Width, Math.Max(0, Height - boy - ara));
    }
}
