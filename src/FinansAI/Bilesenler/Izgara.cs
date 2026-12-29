using DevExpress.Data;
using DevExpress.Utils;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;

namespace FinansAI.Bilesenler;

/// <summary>DevExpress GridControl'ü uygulamanın ortak ayarlarıyla kurar.</summary>
internal static class Izgara
{
    public static (GridControl Izgara, GridView Gorunum) Olustur(string ad)
    {
        var izgara = new GridControl { Name = ad, Dock = DockStyle.Fill };
        var gorunum = new GridView(izgara) { Name = ad + "Gorunum", RowHeight = 34 };
        izgara.MainView = gorunum;
        izgara.ViewCollection.Add(gorunum);
        gorunum.OptionsBehavior.Editable = false;
        gorunum.OptionsBehavior.AutoPopulateColumns = false;
        gorunum.OptionsView.ShowGroupPanel = false;
        gorunum.OptionsView.ShowIndicator = false;
        gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        gorunum.OptionsMenu.EnableColumnMenu = true;
        gorunum.FocusRectStyle = DrawFocusRectStyle.RowFocus;
        gorunum.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        return (izgara, gorunum);
    }

    public static GridColumn Sutun(this GridView gorunum, string alan, string baslik, int genislik, string? bicim = null, bool saga = false, bool sabit = false)
    {
        var sutun = gorunum.Columns.AddVisible(alan, baslik);
        sutun.Width = genislik;
        if (sabit) sutun.OptionsColumn.FixedWidth = true;
        if (bicim is not null)
        {
            sutun.DisplayFormat.FormatType = FormatType.Custom;
            sutun.DisplayFormat.FormatString = bicim;
        }
        if (saga)
        {
            sutun.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
            sutun.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
        }
        return sutun;
    }

    public static void AltToplam(this GridColumn sutun, string bicim = "{0:N2}")
    {
        sutun.Summary.Add(SummaryItemType.Sum, sutun.FieldName, bicim);
        ((GridView)sutun.View).OptionsView.ShowFooter = true;
    }

    /// <summary>Seçili satırın verisi; satır yoksa null.</summary>
    public static T? Secili<T>(this GridView gorunum) where T : class => gorunum.GetFocusedRow() as T;
}
