namespace ErpTranslateNluRagApp.Services.Schemes;

public static class InventoryAssistantScheme
{
    public static readonly ErpAssistantScheme Definition = new(
        "Inventory",
        ["inventory", "stock", "warehouse", "item", "product", "grn", "goods receipt"],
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
                    new("product", "Product", "PRD200"),
                    new("productName", "Product Name", "Aluminium Frame"),
                    new("warehouse", "Warehouse", "MAIN"),
                    new("quantity", "Quantity", "10"),
                    new("uom", "UOM", "PCS"),
                    new("date", "Date", "2026-04-22", "date")
                ]),
            new(
                "Edit",
                ["edit", "update", "change", "modify", "revise", "amend"],
                true,
                [
                    new("product", "Product", "PRD200"),
                    new("productName", "Product Name", "Aluminium Frame"),
                    new("warehouse", "Warehouse", "MAIN"),
                    new("quantity", "Quantity", "130"),
                    new("uom", "UOM", "PCS"),
                    new("date", "Date", "2026-04-22", "date")
                ]),
            new(
                "Delete",
                ["delete", "remove", "cancel", "void"],
                true,
                [
                    new("product", "Product", "PRD200"),
                    new("warehouse", "Warehouse", "MAIN")
                ]),
            new(
                "Help",
                ["how", "where", "steps", "step", "guide", "help", "navigate", "path", "screen", "module", "menu", "in erp", "click", "select"],
                false,
                [])
        ]);
}
