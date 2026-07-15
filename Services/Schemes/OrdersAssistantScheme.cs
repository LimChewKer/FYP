namespace ErpTranslateNluRagApp.Services.Schemes;

public static class OrdersAssistantScheme
{
    public static readonly ErpAssistantScheme Definition = new(
        "Orders",
        ["sales order", "order", "delivery request", "customer po", "cust po", "dr"],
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
                    new("orderNo", "Order No", "SO-1004"),
                    new("customerPo", "Customer PO", "PO-7788"),
                    new("deliveryRequest", "Delivery Request", "DR-2004"),
                    new("product", "Product", "PRD200"),
                    new("quantity", "Quantity", "10"),
                    new("requestedDate", "Requested Date", "2026-05-12", "date"),
                    new("status", "Status", "Open")
                ]),
            new(
                "Edit",
                ["edit", "update", "change", "modify", "revise", "amend"],
                true,
                [
                    new("orderNo", "Order No", "SO-1001"),
                    new("customerPo", "Customer PO", "PO-7788"),
                    new("deliveryRequest", "Delivery Request", "DR-2001"),
                    new("product", "Product", "PRD200"),
                    new("quantity", "Quantity", "12"),
                    new("requestedDate", "Requested Date", "2026-05-15", "date"),
                    new("status", "Status", "Released")
                ]),
            new(
                "Delete",
                ["delete", "remove", "cancel", "void"],
                true,
                [
                    new("orderNo", "Order No", "SO-1001")
                ]),
            new(
                "Help",
                ["how", "where", "steps", "step", "guide", "help", "navigate", "path", "screen", "module", "menu", "in erp", "click", "select"],
                false,
                [])
        ]);
}
