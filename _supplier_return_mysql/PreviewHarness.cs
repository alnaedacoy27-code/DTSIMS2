using System;
using System.Data;
using System.Windows.Forms;
using DTSIMS2;

internal static class PreviewHarness
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        var lines = new DataTable();
        lines.Columns.Add("name", typeof(string));
        lines.Columns.Add("measurement", typeof(string));
        lines.Columns.Add("unit", typeof(string));
        lines.Columns.Add("qty", typeof(decimal));
        lines.Columns.Add("unit_cost", typeof(decimal));
        lines.Columns.Add("amount", typeof(decimal));
        lines.Columns.Add("reason", typeof(string));
        lines.Columns.Add("note", typeof(string));
        lines.Columns.Add("batch_no", typeof(string));
        lines.Columns.Add("delivery_date", typeof(DateTime));
        lines.Rows.Add("Galvanized pipe", "1/2 inch", "piece", 3m, 125m, 375m, "damaged", "Dented on arrival", "BATCH-2026-004", DateTime.Today);

        var model = new RefundLetterModel {
            RequestNo = "RR-2026-TEST",
            RequestedAt = DateTime.Today,
            ShopName = "DARWIN TRADING",
            ShopAddress = "Taguig City",
            ShopContact = "0912 345 6789",
            SupplierCompany = "Test Hardware Supplier",
            SupplierAddress = "Supplier Street",
            SupplierContact = "Test Contact",
            SupplierPhone = "0900 000 0000",
            PreparedBy = "Naed Acoy",
            PreparedRole = "Superadmin",
            Lines = lines
        };
        Application.Run(new RefundLetterDialog(model));
    }
}
