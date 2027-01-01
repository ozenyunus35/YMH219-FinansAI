namespace FinansAI.Altyapi;

/// <summary>Odak halkası yalnızca klavyeyle gezene gösterilir; fareyle tıklanan düğmenin çevresinde iz kalmaz.</summary>
internal sealed class KlavyeGezinmesi : IMessageFilter
{
    private const int TusBasildi = 0x0100, SolTus = 0x0201, SagTus = 0x0204;

    public static bool Acik { get; private set; }

    public static void Baslat() => Application.AddMessageFilter(new KlavyeGezinmesi());

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg is SolTus or SagTus) Acik = false;
        else if (m.Msg == TusBasildi && (Keys)(int)m.WParam is Keys.Tab or Keys.Up or Keys.Down or Keys.Left or Keys.Right) Acik = true;
        return false;
    }
}
