namespace ErpTranslateNluRagApp.Services.Schemes;

public static class InvoicesAssistantScheme
{
    public static readonly ErpAssistantScheme Definition = new(
        "Invoices",
        ["invoice", "purchase invoice", "sales invoice", "billing", "bill", "payment", "sales report", "revenue", "monthly sales", "sales summary"],
        [
            new(
                "Check",
                ["check", "show", "query", "find", "status", "balance", "level", "qty", "quantity", "how many", "list", "detect", "classify", "analyze", "analyse", "report", "summary", "between", "from", "range"],
                false,
                []),
            new(
                "Create",
                ["create", "new", "add", "generate", "post", "issue", "make", "prepare"],
                true,
                [
                    new("invoiceType", "Invoice Type", "Sales Invoice"),
                    new("invoiceNo", "Invoice No", "INV-1001"),
                    new("customerOrVendor", "Customer/Vendor", "ABC Trading"),
                    new("amount", "Amount", "1580.00", "number"),
                    new("date", "Date", "2026-04-22", "date"),
                    new("paymentRef", "Payment Ref", "PAY-3006"),
                    new("status", "Status", "Draft")
                ]),
            new(
                "Edit",
                ["edit", "update", "change", "modify", "revise", "amend"],
                true,
                [
                    new("invoiceNo", "Invoice No", "INV-1001"),
                    new("invoiceType", "Invoice Type", "Sales Invoice"),
                    new("customerOrVendor", "Customer/Vendor", "ABC Trading"),
                    new("amount", "Amount", "1600.00", "number"),
                    new("date", "Date", "2026-04-22", "date"),
                    new("paymentRef", "Payment Ref", "PAY-3007"),
                    new("status", "Status", "Posted")
                ]),
            new(
                "Delete",
                ["delete", "remove", "cancel", "void"],
                true,
                [
                    new("invoiceNo", "Invoice No", "INV-1001")
                ]),
            new(
                "Help",
                ["how", "where", "steps", "step", "guide", "help", "navigate", "path", "screen", "module", "menu", "in erp", "click", "select"],
                false,
                [])
        ]);
}
