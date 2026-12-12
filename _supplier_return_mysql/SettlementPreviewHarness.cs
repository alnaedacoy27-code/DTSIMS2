using System;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using DTSIMS2;
internal static class SettlementPreviewHarness
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        var dt = new DataTable();
        dt.Columns.Add("id", typeof(int)); dt.Columns.Add("name", typeof(string)); dt.Columns.Add("measurement", typeof(string));
        dt.Columns.Add("unit", typeof(string)); dt.Columns.Add("qty", typeof(decimal)); dt.Columns.Add("amount", typeof(decimal));
        dt.Columns.Add("reason", typeof(string)); dt.Columns.Add("company_name", typeof(string));
        dt.Rows.Add(1, "Steel pipe", "1/2 inch", "piece", 3m, 375m, "damaged", "Test Hardware Supplier");
        dt.Rows.Add(2, "Wrong fitting", "3/4 inch", "piece", 2m, 90m, "wrong_item", "Test Hardware Supplier");
        Application.Run(new SettleReturnDialog(dt.DefaultView.Cast<DataRowView>().ToList()));
    }
}
