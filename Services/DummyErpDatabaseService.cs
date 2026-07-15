using System.Globalization;
using System.Text.RegularExpressions;
using ERPVoiceAvatarApp.Services.NLU;
using ErpTranslateNluRagApp.Models;
using Microsoft.Data.Sqlite;

namespace ErpTranslateNluRagApp.Services;

public class DummyErpDatabaseService
{
    private readonly string _connectionString;

    public DummyErpDatabaseService(IWebHostEnvironment environment)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDirectory);

        var dbPath = Path.Combine(dataDirectory, "dummy-erp.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath
        }.ToString();

        InitializeDatabase();
    }

    public DummyErpLookupResult Lookup(string category, string translatedText, NluResult nlu, SmartErpQuery? smartQuery = null)
    {
        return category switch
        {
            "Orders" => LookupOrders(translatedText, nlu, smartQuery),
            "Invoices" => LookupInvoices(translatedText, nlu, smartQuery),
            "Inventory" => LookupInventory(translatedText, nlu, smartQuery),
            "Employees" => LookupEmployees(translatedText, smartQuery),
            _ => new DummyErpLookupResult(false, "Dummy ERP", ["No dummy data source is configured for this category."])
        };
    }

    public UnifiedAssistantSubmissionResult Submit(UnifiedAssistantForm form)
    {
        return (form.Category, form.Action) switch
        {
            ("Orders", "Create") => CreateOrder(form),
            ("Orders", "Edit") => EditOrder(form),
            ("Orders", "Delete") => DeleteOrder(form),
            ("Invoices", "Create") => CreateInvoice(form),
            ("Invoices", "Edit") => EditInvoice(form),
            ("Invoices", "Delete") => DeleteInvoice(form),
            ("Inventory", "Create") => CreateInventory(form),
            ("Inventory", "Edit") => EditInventory(form),
            ("Inventory", "Delete") => DeleteInventory(form),
            ("Employees", "Create") => CreateEmployee(form),
            ("Employees", "Edit") => EditEmployee(form),
            ("Employees", "Delete") => DeleteEmployee(form),
            _ => new UnifiedAssistantSubmissionResult
            {
                Success = false,
                Title = "Dummy ERP submission",
                Message = $"The dummy database does not support {form.Action} for {form.Category}."
            }
        };
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
            """
            PRAGMA foreign_keys = ON;

            CREATE TABLE IF NOT EXISTS Products (
                ProductCode TEXT PRIMARY KEY,
                ProductName TEXT NOT NULL,
                Category TEXT NOT NULL,
                DefaultUom TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Customers (
                CustomerCode TEXT PRIMARY KEY,
                CustomerName TEXT NOT NULL,
                AccountOwnerEmployeeCode TEXT,
                FOREIGN KEY (AccountOwnerEmployeeCode) REFERENCES Employees(EmployeeCode)
            );

            CREATE TABLE IF NOT EXISTS Warehouses (
                WarehouseCode TEXT PRIMARY KEY,
                WarehouseName TEXT NOT NULL,
                ManagerEmployeeCode TEXT,
                FOREIGN KEY (ManagerEmployeeCode) REFERENCES Employees(EmployeeCode)
            );

            CREATE TABLE IF NOT EXISTS InventoryItems (
                ProductCode TEXT NOT NULL,
                ProductName TEXT NOT NULL,
                WarehouseCode TEXT NOT NULL,
                Quantity INTEGER NOT NULL,
                Uom TEXT NOT NULL,
                LastUpdated TEXT NOT NULL,
                LastUpdatedByEmployeeCode TEXT,
                PRIMARY KEY (ProductCode, WarehouseCode)
            );

            CREATE TABLE IF NOT EXISTS Orders (
                OrderNo TEXT PRIMARY KEY,
                CustomerCode TEXT,
                CustomerPo TEXT,
                DeliveryRequest TEXT,
                ProductCode TEXT NOT NULL,
                Quantity INTEGER NOT NULL,
                Status TEXT NOT NULL,
                RequestedDate TEXT NOT NULL,
                SalesEmployeeCode TEXT
            );

            CREATE TABLE IF NOT EXISTS Invoices (
                InvoiceNo TEXT PRIMARY KEY,
                InvoiceType TEXT NOT NULL,
                CustomerCode TEXT,
                CustomerVendor TEXT NOT NULL,
                Amount REAL NOT NULL,
                Status TEXT NOT NULL,
                InvoiceDate TEXT NOT NULL,
                PaymentRef TEXT,
                OrderNo TEXT,
                OwnerEmployeeCode TEXT
            );

            CREATE TABLE IF NOT EXISTS Employees (
                EmployeeCode TEXT PRIMARY KEY,
                FullName TEXT NOT NULL,
                Department TEXT NOT NULL,
                Title TEXT NOT NULL,
                Email TEXT NOT NULL,
                HireDate TEXT NOT NULL,
                Status TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();

        EnsureColumn(connection, "InventoryItems", "LastUpdatedByEmployeeCode", "TEXT");
        EnsureColumn(connection, "Orders", "CustomerCode", "TEXT");
        EnsureColumn(connection, "Orders", "SalesEmployeeCode", "TEXT");
        EnsureColumn(connection, "Invoices", "CustomerCode", "TEXT");
        EnsureColumn(connection, "Invoices", "OrderNo", "TEXT");
        EnsureColumn(connection, "Invoices", "OwnerEmployeeCode", "TEXT");

        SeedEmployees(connection);
        SeedProducts(connection);
        SeedCustomers(connection);
        SeedWarehouses(connection);
        SeedInventory(connection);
        SeedOrders(connection);
        SeedInvoices(connection);
    }

    private static void SeedProducts(SqliteConnection connection)
    {
        var seedRows = new (string ProductCode, string ProductName, string Category, string DefaultUom)[]
        {
            ("PRD200", "Aluminium Frame", "Raw Material", "PCS"),
            ("PRD310", "Bearing Kit", "Spare Part", "PCS"),
            ("PRD450", "Hydraulic Pump", "Finished Good", "PCS"),
            ("ITEMA1", "Sensor Module", "Component", "PCS")
        };

        foreach (var row in seedRows)
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT OR IGNORE INTO Products (ProductCode, ProductName, Category, DefaultUom)
                VALUES ($productCode, $productName, $category, $defaultUom);
                """;
            command.Parameters.AddWithValue("$productCode", row.ProductCode);
            command.Parameters.AddWithValue("$productName", row.ProductName);
            command.Parameters.AddWithValue("$category", row.Category);
            command.Parameters.AddWithValue("$defaultUom", row.DefaultUom);
            command.ExecuteNonQuery();
        }
    }

    private static void SeedCustomers(SqliteConnection connection)
    {
        var seedRows = new (string CustomerCode, string CustomerName, string AccountOwnerEmployeeCode)[]
        {
            ("CUST-001", "ABC Trading", "EMP-1001"),
            ("CUST-002", "Northern Market", "EMP-1006"),
            ("CUST-003", "Central Supply", "EMP-1001"),
            ("CUST-004", "Global Retail", "EMP-1006"),
            ("CUST-005", "Metro Projects", "EMP-1001"),
            ("CUST-006", "Summit Engineering", "EMP-1006"),
            ("CUST-007", "Apex Components", "EMP-1001"),
            ("VEND-001", "Parts Supplier Sdn Bhd", "EMP-1002")
        };

        foreach (var row in seedRows)
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT OR IGNORE INTO Customers (CustomerCode, CustomerName, AccountOwnerEmployeeCode)
                VALUES ($customerCode, $customerName, $accountOwnerEmployeeCode);
                """;
            command.Parameters.AddWithValue("$customerCode", row.CustomerCode);
            command.Parameters.AddWithValue("$customerName", row.CustomerName);
            command.Parameters.AddWithValue("$accountOwnerEmployeeCode", row.AccountOwnerEmployeeCode);
            command.ExecuteNonQuery();
        }
    }

    private static void SeedWarehouses(SqliteConnection connection)
    {
        var seedRows = new (string WarehouseCode, string WarehouseName, string ManagerEmployeeCode)[]
        {
            ("MAIN", "Main Warehouse", "EMP-1004"),
            ("EAST", "East Distribution Store", "EMP-1003"),
            ("WEST", "West Service Warehouse", "EMP-1004")
        };

        foreach (var row in seedRows)
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT OR IGNORE INTO Warehouses (WarehouseCode, WarehouseName, ManagerEmployeeCode)
                VALUES ($warehouseCode, $warehouseName, $managerEmployeeCode);
                """;
            command.Parameters.AddWithValue("$warehouseCode", row.WarehouseCode);
            command.Parameters.AddWithValue("$warehouseName", row.WarehouseName);
            command.Parameters.AddWithValue("$managerEmployeeCode", row.ManagerEmployeeCode);
            command.ExecuteNonQuery();
        }
    }

    private static void SeedInventory(SqliteConnection connection)
    {
        var seedRows = new (string ProductCode, string ProductName, string WarehouseCode, int Quantity, string Uom, string LastUpdated, string LastUpdatedByEmployeeCode)[]
        {
            ("PRD200", "Aluminium Frame", "MAIN", 125, "PCS", "2026-04-20", "EMP-1004"),
            ("PRD200", "Aluminium Frame", "EAST", 48, "PCS", "2026-04-18", "EMP-1003"),
            ("PRD310", "Bearing Kit", "MAIN", 64, "PCS", "2026-04-19", "EMP-1004"),
            ("PRD450", "Hydraulic Pump", "WEST", 12, "PCS", "2026-04-17", "EMP-1004"),
            ("ITEMA1", "Sensor Module", "MAIN", 30, "PCS", "2026-04-16", "EMP-1003")
        };

        foreach (var row in seedRows)
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO InventoryItems (ProductCode, ProductName, WarehouseCode, Quantity, Uom, LastUpdated, LastUpdatedByEmployeeCode)
                VALUES ($productCode, $productName, $warehouseCode, $quantity, $uom, $lastUpdated, $lastUpdatedByEmployeeCode)
                ON CONFLICT(ProductCode, WarehouseCode) DO UPDATE SET
                    ProductName = excluded.ProductName,
                    Uom = excluded.Uom,
                    LastUpdatedByEmployeeCode = COALESCE(InventoryItems.LastUpdatedByEmployeeCode, excluded.LastUpdatedByEmployeeCode);
                """;
            command.Parameters.AddWithValue("$productCode", row.ProductCode);
            command.Parameters.AddWithValue("$productName", row.ProductName);
            command.Parameters.AddWithValue("$warehouseCode", row.WarehouseCode);
            command.Parameters.AddWithValue("$quantity", row.Quantity);
            command.Parameters.AddWithValue("$uom", row.Uom);
            command.Parameters.AddWithValue("$lastUpdated", row.LastUpdated);
            command.Parameters.AddWithValue("$lastUpdatedByEmployeeCode", row.LastUpdatedByEmployeeCode);
            command.ExecuteNonQuery();
        }
    }

    private static void SeedOrders(SqliteConnection connection)
    {
        var seedRows = new (string OrderNo, string CustomerCode, string CustomerPo, string DeliveryRequest, string ProductCode, int Quantity, string Status, string RequestedDate, string SalesEmployeeCode)[]
        {
            ("SO-1001", "CUST-001", "PO-7788", "DR-2001", "PRD200", 10, "Open", "2026-05-02", "EMP-1001"),
            ("SO-1002", "CUST-004", "PO-7789", "DR-2002", "PRD310", 25, "Released", "2026-05-06", "EMP-1006"),
            ("SO-1003", "CUST-005", "PO-7790", "DR-2003", "PRD450", 5, "Pending Approval", "2026-05-09", "EMP-1001")
        };

        foreach (var row in seedRows)
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO Orders (OrderNo, CustomerCode, CustomerPo, DeliveryRequest, ProductCode, Quantity, Status, RequestedDate, SalesEmployeeCode)
                VALUES ($orderNo, $customerCode, $customerPo, $deliveryRequest, $productCode, $quantity, $status, $requestedDate, $salesEmployeeCode)
                ON CONFLICT(OrderNo) DO UPDATE SET
                    CustomerCode = COALESCE(Orders.CustomerCode, excluded.CustomerCode),
                    SalesEmployeeCode = COALESCE(Orders.SalesEmployeeCode, excluded.SalesEmployeeCode);
                """;
            command.Parameters.AddWithValue("$orderNo", row.OrderNo);
            command.Parameters.AddWithValue("$customerCode", row.CustomerCode);
            command.Parameters.AddWithValue("$customerPo", row.CustomerPo);
            command.Parameters.AddWithValue("$deliveryRequest", row.DeliveryRequest);
            command.Parameters.AddWithValue("$productCode", row.ProductCode);
            command.Parameters.AddWithValue("$quantity", row.Quantity);
            command.Parameters.AddWithValue("$status", row.Status);
            command.Parameters.AddWithValue("$requestedDate", row.RequestedDate);
            command.Parameters.AddWithValue("$salesEmployeeCode", row.SalesEmployeeCode);
            command.ExecuteNonQuery();
        }
    }

    private static void SeedInvoices(SqliteConnection connection)
    {
        var seedRows = new (string InvoiceNo, string InvoiceType, string CustomerCode, string CustomerVendor, decimal Amount, string Status, string InvoiceDate, string PaymentRef, string OrderNo, string OwnerEmployeeCode)[]
        {
            ("INV-0901", "Sales Invoice", "CUST-002", "Northern Market", 1240.00m, "Posted", "2026-02-11", "PAY-2901", "", "EMP-1006"),
            ("INV-0902", "Sales Invoice", "CUST-003", "Central Supply", 1765.00m, "Posted", "2026-03-08", "PAY-2902", "", "EMP-1001"),
            ("INV-1001", "Sales Invoice", "CUST-001", "ABC Trading", 1580.00m, "Posted", "2026-04-15", "PAY-3003", "SO-1001", "EMP-1001"),
            ("INV-1002", "Purchase Invoice", "VEND-001", "Parts Supplier Sdn Bhd", 2480.50m, "Pending Payment", "2026-04-17", "PAY-3004", "", "EMP-1002"),
            ("INV-1003", "Sales Invoice", "CUST-004", "Global Retail", 830.75m, "Draft", "2026-04-20", "PAY-3005", "SO-1002", "EMP-1006"),
            ("INV-1004", "Sales Invoice", "CUST-005", "Metro Projects", 2125.50m, "Posted", "2026-05-12", "PAY-3006", "SO-1003", "EMP-1001"),
            ("INV-1005", "Sales Invoice", "CUST-006", "Summit Engineering", 980.25m, "Posted", "2026-06-06", "PAY-3007", "", "EMP-1006"),
            ("INV-1006", "Sales Invoice", "CUST-007", "Apex Components", 1450.00m, "Unpaid", "2026-05-20", "PAY-3008", "", "EMP-1001")
        };

        foreach (var row in seedRows)
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO Invoices (InvoiceNo, InvoiceType, CustomerCode, CustomerVendor, Amount, Status, InvoiceDate, PaymentRef, OrderNo, OwnerEmployeeCode)
                VALUES ($invoiceNo, $invoiceType, $customerCode, $customerVendor, $amount, $status, $invoiceDate, $paymentRef, $orderNo, $ownerEmployeeCode)
                ON CONFLICT(InvoiceNo) DO UPDATE SET
                    CustomerCode = COALESCE(Invoices.CustomerCode, excluded.CustomerCode),
                    OrderNo = COALESCE(Invoices.OrderNo, excluded.OrderNo),
                    OwnerEmployeeCode = COALESCE(Invoices.OwnerEmployeeCode, excluded.OwnerEmployeeCode);
                """;
            command.Parameters.AddWithValue("$invoiceNo", row.InvoiceNo);
            command.Parameters.AddWithValue("$invoiceType", row.InvoiceType);
            command.Parameters.AddWithValue("$customerCode", row.CustomerCode);
            command.Parameters.AddWithValue("$customerVendor", row.CustomerVendor);
            command.Parameters.AddWithValue("$amount", row.Amount);
            command.Parameters.AddWithValue("$status", row.Status);
            command.Parameters.AddWithValue("$invoiceDate", row.InvoiceDate);
            command.Parameters.AddWithValue("$paymentRef", row.PaymentRef);
            command.Parameters.AddWithValue("$orderNo", row.OrderNo);
            command.Parameters.AddWithValue("$ownerEmployeeCode", row.OwnerEmployeeCode);
            command.ExecuteNonQuery();
        }
    }

    private static void SeedEmployees(SqliteConnection connection)
    {
        var seedRows = new (string EmployeeCode, string FullName, string Department, string Title, string Email, string HireDate, string Status)[]
        {
            ("EMP-1001", "Caleb Tan", "Sales", "Sales Executive", "caleb.tan@dummyerp.local", "2024-01-15", "Active"),
            ("EMP-1002", "Chloe Ng", "Finance", "Accounts Officer", "chloe.ng@dummyerp.local", "2023-11-20", "Active"),
            ("EMP-1003", "Daniel Lee", "Operations", "Operations Planner", "daniel.lee@dummyerp.local", "2022-08-10", "Active"),
            ("EMP-1004", "Ethan Lim", "Warehouse", "Warehouse Supervisor", "ethan.lim@dummyerp.local", "2021-04-05", "Active"),
            ("EMP-1005", "Farah Aziz", "HR", "HR Executive", "farah.aziz@dummyerp.local", "2020-02-01", "Active"),
            ("EMP-1006", "Grace Wong", "Sales", "Key Account Manager", "grace.wong@dummyerp.local", "2025-01-08", "Probation"),
            ("EMP-1007", "Hannah Goh", "Finance", "Payroll Analyst", "hannah.goh@dummyerp.local", "2024-07-14", "Active")
        };

        foreach (var row in seedRows)
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT OR IGNORE INTO Employees (EmployeeCode, FullName, Department, Title, Email, HireDate, Status)
                VALUES ($employeeCode, $fullName, $department, $title, $email, $hireDate, $status);
                """;
            command.Parameters.AddWithValue("$employeeCode", row.EmployeeCode);
            command.Parameters.AddWithValue("$fullName", row.FullName);
            command.Parameters.AddWithValue("$department", row.Department);
            command.Parameters.AddWithValue("$title", row.Title);
            command.Parameters.AddWithValue("$email", row.Email);
            command.Parameters.AddWithValue("$hireDate", row.HireDate);
            command.Parameters.AddWithValue("$status", row.Status);
            command.ExecuteNonQuery();
        }
    }

    private DummyErpLookupResult LookupInventory(string translatedText, NluResult nlu, SmartErpQuery? smartQuery)
    {
        var product = FirstNonEmpty(
            GetEntity(nlu, "product"),
            ExtractPattern(translatedText, @"\bPRD\d+\b"),
            ExtractPattern(translatedText, @"\bITEM[A-Z0-9]+\b"));

        var warehouse = ExtractPattern(translatedText, @"\b(MAIN|EAST|WEST|NORTH|SOUTH)\b");

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        var conditions = new List<string>();

        if (!string.IsNullOrWhiteSpace(product))
        {
            conditions.Add("(i.ProductCode LIKE $product OR i.ProductName LIKE $product OR p.ProductName LIKE $product)");
            command.Parameters.AddWithValue("$product", $"%{product}%");
        }

        if (!string.IsNullOrWhiteSpace(warehouse))
        {
            conditions.Add("i.WarehouseCode = $warehouse");
            command.Parameters.AddWithValue("$warehouse", warehouse);
        }

        command.CommandText =
            """
            SELECT i.ProductCode,
                   COALESCE(p.ProductName, i.ProductName) AS ProductName,
                   i.WarehouseCode,
                   COALESCE(w.WarehouseName, i.WarehouseCode) AS WarehouseName,
                   i.Quantity,
                   i.Uom,
                   i.LastUpdated,
                   COALESCE(e.FullName, 'Unassigned') AS UpdatedBy
            FROM InventoryItems i
            LEFT JOIN Products p ON p.ProductCode = i.ProductCode
            LEFT JOIN Warehouses w ON w.WarehouseCode = i.WarehouseCode
            LEFT JOIN Employees e ON e.EmployeeCode = i.LastUpdatedByEmployeeCode
            """ +
            (conditions.Count > 0 ? $" WHERE {string.Join(" AND ", conditions)}" : string.Empty) +
            " ORDER BY i.ProductCode, i.WarehouseCode LIMIT 5;";

        var lines = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            lines.Add(
                $"{reader.GetString(0)} | {reader.GetString(1)} | Warehouse {reader.GetString(2)} ({reader.GetString(3)}) | Qty {reader.GetInt32(4)} {reader.GetString(5)} | Updated {reader.GetString(6)} by {reader.GetString(7)}");
        }

        return lines.Count > 0
            ? new DummyErpLookupResult(true, "Dummy ERP inventory", lines)
            : new DummyErpLookupResult(false, "Dummy ERP inventory", ["No matching inventory record was found in the dummy database."]);
    }

    private DummyErpLookupResult LookupOrders(string translatedText, NluResult nlu, SmartErpQuery? smartQuery)
    {
        var orderNo = ExtractPattern(translatedText, @"\bSO-\d+\b");
        var customerPo = ExtractPattern(translatedText, @"\bPO-\d+\b");
        var deliveryRequest = ExtractPattern(translatedText, @"\bDR-\d+\b");
        var product = FirstNonEmpty(GetEntity(nlu, "product"), ExtractPattern(translatedText, @"\bPRD\d+\b"));

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        var conditions = new List<string>();

        if (!string.IsNullOrWhiteSpace(orderNo))
        {
            conditions.Add("o.OrderNo = $orderNo");
            command.Parameters.AddWithValue("$orderNo", orderNo);
        }

        if (!string.IsNullOrWhiteSpace(customerPo))
        {
            conditions.Add("o.CustomerPo = $customerPo");
            command.Parameters.AddWithValue("$customerPo", customerPo);
        }

        if (!string.IsNullOrWhiteSpace(deliveryRequest))
        {
            conditions.Add("o.DeliveryRequest = $deliveryRequest");
            command.Parameters.AddWithValue("$deliveryRequest", deliveryRequest);
        }

        if (!string.IsNullOrWhiteSpace(product))
        {
            conditions.Add("o.ProductCode LIKE $product");
            command.Parameters.AddWithValue("$product", $"%{product}%");
        }

        command.CommandText =
            """
            SELECT o.OrderNo,
                   o.CustomerPo,
                   o.DeliveryRequest,
                   o.ProductCode,
                   COALESCE(p.ProductName, o.ProductCode) AS ProductName,
                   o.Quantity,
                   o.Status,
                   o.RequestedDate,
                   COALESCE(c.CustomerName, o.CustomerCode, 'Unassigned customer') AS CustomerName,
                   COALESCE(e.FullName, 'Unassigned') AS SalesEmployee
            FROM Orders o
            LEFT JOIN Products p ON p.ProductCode = o.ProductCode
            LEFT JOIN Customers c ON c.CustomerCode = o.CustomerCode
            LEFT JOIN Employees e ON e.EmployeeCode = o.SalesEmployeeCode
            """ +
            (conditions.Count > 0 ? $" WHERE {string.Join(" AND ", conditions)}" : string.Empty) +
            " ORDER BY o.RequestedDate LIMIT 5;";

        var lines = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            lines.Add(
                $"{reader.GetString(0)} | Customer {reader.GetString(8)} | Customer PO {reader.GetString(1)} | DR {reader.GetString(2)} | Product {reader.GetString(3)} ({reader.GetString(4)}) | Qty {reader.GetInt32(5)} | {reader.GetString(6)} | Requested {reader.GetString(7)} | Sales {reader.GetString(9)}");
        }

        return lines.Count > 0
            ? new DummyErpLookupResult(true, "Dummy ERP orders", lines)
            : new DummyErpLookupResult(false, "Dummy ERP orders", ["No matching order record was found in the dummy database."]);
    }

    private DummyErpLookupResult LookupInvoices(string translatedText, NluResult nlu, SmartErpQuery? smartQuery)
    {
        if (string.Equals(smartQuery?.QueryMode, "report", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(smartQuery?.ReportType, "sales_report", StringComparison.OrdinalIgnoreCase) ||
            translatedText.Contains("sales report", StringComparison.OrdinalIgnoreCase))
        {
            return LookupSalesReport(smartQuery);
        }

        var invoiceNo = ExtractPattern(translatedText, @"\bINV-\d+\b");
        var paymentRef = ExtractPattern(translatedText, @"\bPAY-\d+\b");
        var invoiceType = translatedText.Contains("purchase invoice", StringComparison.OrdinalIgnoreCase)
            ? "Purchase Invoice"
            : translatedText.Contains("sales invoice", StringComparison.OrdinalIgnoreCase)
                ? "Sales Invoice"
                : null;

        var yearOrMonth = string.IsNullOrWhiteSpace(invoiceNo) && string.IsNullOrWhiteSpace(paymentRef)
            ? smartQuery?.DateFrom ?? GetEntity(nlu, "date")
            : null;

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        var conditions = new List<string>();

        if (!string.IsNullOrWhiteSpace(invoiceNo))
        {
            conditions.Add("i.InvoiceNo = $invoiceNo");
            command.Parameters.AddWithValue("$invoiceNo", invoiceNo);
        }

        if (!string.IsNullOrWhiteSpace(paymentRef))
        {
            conditions.Add("i.PaymentRef = $paymentRef");
            command.Parameters.AddWithValue("$paymentRef", paymentRef);
        }

        if (!string.IsNullOrWhiteSpace(invoiceType))
        {
            conditions.Add("i.InvoiceType = $invoiceType");
            command.Parameters.AddWithValue("$invoiceType", invoiceType);
        }

        if (!string.IsNullOrWhiteSpace(yearOrMonth))
        {
            conditions.Add("i.InvoiceDate LIKE $invoiceDate");
            command.Parameters.AddWithValue("$invoiceDate", $"%{NormalizeDateToken(yearOrMonth)}%");
        }

        AddInvoiceFilters(command, conditions, smartQuery, "i");

        command.CommandText =
            """
            SELECT i.InvoiceNo,
                   i.InvoiceType,
                   COALESCE(c.CustomerName, i.CustomerVendor) AS CustomerVendor,
                   i.Amount,
                   i.Status,
                   i.InvoiceDate,
                   i.PaymentRef,
                   COALESCE(e.FullName, 'Unassigned') AS OwnerEmployee,
                   COALESCE(i.OrderNo, '') AS OrderNo
            FROM Invoices i
            LEFT JOIN Customers c ON c.CustomerCode = i.CustomerCode
            LEFT JOIN Employees e ON e.EmployeeCode = i.OwnerEmployeeCode
            """ +
            (conditions.Count > 0 ? $" WHERE {string.Join(" AND ", conditions)}" : string.Empty) +
            " ORDER BY i.InvoiceDate DESC LIMIT 5;";

        var lines = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var amount = Convert.ToDecimal(reader.GetValue(3), CultureInfo.InvariantCulture);
            var orderText = string.IsNullOrWhiteSpace(reader.GetString(8)) ? "No linked order" : $"Order {reader.GetString(8)}";
            lines.Add(
                $"{reader.GetString(0)} | {reader.GetString(1)} | {reader.GetString(2)} | Amount {amount.ToString("0.00", CultureInfo.InvariantCulture)} | {reader.GetString(4)} | {reader.GetString(5)} | Payment {reader.GetString(6)} | {orderText} | Owner {reader.GetString(7)}");
        }

        return lines.Count > 0
            ? new DummyErpLookupResult(true, "Dummy ERP invoices", lines)
            : new DummyErpLookupResult(false, "Dummy ERP invoices", ["No matching invoice record was found in the dummy database."]);
    }

    private DummyErpLookupResult LookupSalesReport(SmartErpQuery? smartQuery)
    {
        var fromDate = NormalizeRangeDate(smartQuery?.DateFrom, true);
        var toDate = NormalizeRangeDate(smartQuery?.DateTo, false);

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        var excludedMonths = smartQuery?.ExcludedMonths
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim().PadLeft(2, '0'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];

        var excludedConditions = new List<string>();
        for (var i = 0; i < excludedMonths.Count; i++)
        {
            var parameterName = $"$excludedMonth{i}";
            excludedConditions.Add($"strftime('%m', InvoiceDate) <> {parameterName}");
            command.Parameters.AddWithValue(parameterName, excludedMonths[i]);
        }

        var filterConditions = new List<string>();
        AddInvoiceFilters(command, filterConditions, smartQuery);

        command.CommandText =
            $"""
            SELECT strftime('%Y-%m', InvoiceDate) AS InvoiceMonth,
                   COUNT(*) AS InvoiceCount,
                   SUM(Amount) AS TotalAmount
            FROM Invoices
            WHERE InvoiceType = 'Sales Invoice'
              AND InvoiceDate >= $fromDate
              AND InvoiceDate <= $toDate
              {(excludedConditions.Count > 0 ? "AND " + string.Join(" AND ", excludedConditions) : string.Empty)}
              {(filterConditions.Count > 0 ? "AND " + string.Join(" AND ", filterConditions) : string.Empty)}
            GROUP BY strftime('%Y-%m', InvoiceDate)
            ORDER BY InvoiceMonth;
            """;
        command.Parameters.AddWithValue("$fromDate", fromDate);
        command.Parameters.AddWithValue("$toDate", toDate);

        var lines = new List<string>();
        var filterSummary = BuildSalesReportFilterSummary(smartQuery);
        if (!string.IsNullOrWhiteSpace(filterSummary))
        {
            lines.Add(filterSummary);
        }

        decimal grandTotal = 0m;
        int invoiceCount = 0;

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var month = reader.GetString(0);
            var count = reader.GetInt32(1);
            var total = Convert.ToDecimal(reader.GetValue(2), CultureInfo.InvariantCulture);
            grandTotal += total;
            invoiceCount += count;
            lines.Add($"{month} | Sales invoices {count} | Total {total.ToString("0.00", CultureInfo.InvariantCulture)}");
        }

        if (invoiceCount == 0)
        {
            lines.Add("No sales invoices were found for the requested period.");
            return new DummyErpLookupResult(false, "Dummy ERP sales report", lines);
        }

        lines.Add($"Grand total | Sales invoices {invoiceCount} | Total {grandTotal.ToString("0.00", CultureInfo.InvariantCulture)}");
        return new DummyErpLookupResult(true, "Dummy ERP sales report", lines);
    }

    private static string BuildSalesReportFilterSummary(SmartErpQuery? smartQuery)
    {
        if (smartQuery is null)
        {
            return string.Empty;
        }

        var filters = new List<string>();
        if (!string.IsNullOrWhiteSpace(smartQuery.DateFrom) || !string.IsNullOrWhiteSpace(smartQuery.DateTo))
        {
            filters.Add($"{NormalizeRangeDate(smartQuery.DateFrom, true)} to {NormalizeRangeDate(smartQuery.DateTo, false)}");
        }

        if (smartQuery.ExcludedMonths.Count > 0)
        {
            filters.Add($"excluding month(s) {string.Join(", ", smartQuery.ExcludedMonths)}");
        }

        if (smartQuery.MinAmount.HasValue)
        {
            filters.Add($"amount > {smartQuery.MinAmount.Value.ToString("0.##", CultureInfo.InvariantCulture)}");
        }

        if (smartQuery.MaxAmount.HasValue)
        {
            filters.Add($"amount < {smartQuery.MaxAmount.Value.ToString("0.##", CultureInfo.InvariantCulture)}");
        }

        if (!string.IsNullOrWhiteSpace(smartQuery.CustomerStartsWith))
        {
            filters.Add($"customer starts with {smartQuery.CustomerStartsWith}");
        }

        if (!string.IsNullOrWhiteSpace(smartQuery.Status))
        {
            filters.Add($"status {smartQuery.Status}");
        }

        return filters.Count == 0 ? string.Empty : $"Filters: {string.Join(" | ", filters)}";
    }

    private static void AddInvoiceFilters(SqliteCommand command, List<string> conditions, SmartErpQuery? smartQuery)
    {
        AddInvoiceFilters(command, conditions, smartQuery, string.Empty);
    }

    private static void AddInvoiceFilters(SqliteCommand command, List<string> conditions, SmartErpQuery? smartQuery, string alias)
    {
        if (smartQuery is null)
        {
            return;
        }

        var prefix = string.IsNullOrWhiteSpace(alias) ? string.Empty : $"{alias}.";

        if (smartQuery.MinAmount.HasValue)
        {
            conditions.Add($"{prefix}Amount > $minAmount");
            command.Parameters.AddWithValue("$minAmount", smartQuery.MinAmount.Value);
        }

        if (smartQuery.MaxAmount.HasValue)
        {
            conditions.Add($"{prefix}Amount < $maxAmount");
            command.Parameters.AddWithValue("$maxAmount", smartQuery.MaxAmount.Value);
        }

        if (!string.IsNullOrWhiteSpace(smartQuery.CustomerStartsWith))
        {
            conditions.Add($"UPPER({prefix}CustomerVendor) LIKE $customerStartsWith");
            command.Parameters.AddWithValue("$customerStartsWith", $"{smartQuery.CustomerStartsWith.Trim().ToUpperInvariant()}%");
        }

        if (!string.IsNullOrWhiteSpace(smartQuery.Status))
        {
            conditions.Add($"{prefix}Status = $status");
            command.Parameters.AddWithValue("$status", smartQuery.Status.Trim());
        }
    }

    private DummyErpLookupResult LookupEmployees(string translatedText, SmartErpQuery? smartQuery)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        var conditions = new List<string>();

        var startLetter = FirstAlpha(smartQuery?.StartLetter);
        var endLetter = FirstAlpha(smartQuery?.EndLetter);
        if (startLetter.HasValue && endLetter.HasValue)
        {
            conditions.Add("UPPER(SUBSTR(FullName, 1, 1)) >= $startLetter AND UPPER(SUBSTR(FullName, 1, 1)) <= $endLetter");
            command.Parameters.AddWithValue("$startLetter", startLetter.Value.ToString());
            command.Parameters.AddWithValue("$endLetter", endLetter.Value.ToString());
        }

        var excludedLetters = smartQuery?.ExcludedLetters
            .Select(FirstAlpha)
            .Where(value => value.HasValue)
            .Select(value => value!.Value.ToString())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];

        for (var i = 0; i < excludedLetters.Count; i++)
        {
            var parameterName = $"$excluded{i}";
            conditions.Add($"UPPER(SUBSTR(FullName, 1, 1)) <> {parameterName}");
            command.Parameters.AddWithValue(parameterName, excludedLetters[i]);
        }

        var searchText = ExtractEmployeeSearchTerm(translatedText, smartQuery?.SearchText);
        if (!string.IsNullOrWhiteSpace(searchText))
        {
            conditions.Add("(FullName LIKE $searchText OR Department LIKE $searchText OR Title LIKE $searchText)");
            command.Parameters.AddWithValue("$searchText", $"%{searchText}%");
        }

        command.CommandText =
            """
            SELECT EmployeeCode, FullName, Department, Title, Status
            FROM Employees
            """ +
            (conditions.Count > 0 ? $" WHERE {string.Join(" AND ", conditions)}" : string.Empty) +
            " ORDER BY FullName LIMIT 10;";

        var lines = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            lines.Add($"{reader.GetString(0)} | {reader.GetString(1)} | {reader.GetString(2)} | {reader.GetString(3)} | {reader.GetString(4)}");
        }

        return lines.Count > 0
            ? new DummyErpLookupResult(true, "Dummy ERP employees", lines)
            : new DummyErpLookupResult(false, "Dummy ERP employees", ["No matching employee record was found in the dummy database."]);
    }

    private static int GetTableCount(SqliteConnection connection, string tableName)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {tableName};";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static void EnsureColumn(SqliteConnection connection, string tableName, string columnName, string columnDefinition)
    {
        using var checkCommand = connection.CreateCommand();
        checkCommand.CommandText = $"PRAGMA table_info({tableName});";
        using var reader = checkCommand.ExecuteReader();
        while (reader.Read())
        {
            if (reader.GetString(1).Equals(columnName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        using var alterCommand = connection.CreateCommand();
        alterCommand.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};";
        alterCommand.ExecuteNonQuery();
    }

    private static string? FindCustomerCode(SqliteConnection connection, string? customerName)
    {
        if (string.IsNullOrWhiteSpace(customerName))
        {
            return null;
        }

        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT CustomerCode
            FROM Customers
            WHERE CustomerCode = $customer
               OR CustomerName LIKE $customerLike
            ORDER BY CustomerCode
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$customer", customerName.Trim());
        command.Parameters.AddWithValue("$customerLike", $"%{customerName.Trim()}%");
        return command.ExecuteScalar()?.ToString();
    }

    private static string? FindCustomerOwnerEmployeeCode(SqliteConnection connection, string? customerCode)
    {
        if (string.IsNullOrWhiteSpace(customerCode))
        {
            return null;
        }

        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT AccountOwnerEmployeeCode
            FROM Customers
            WHERE CustomerCode = $customerCode
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$customerCode", customerCode.Trim());
        return command.ExecuteScalar()?.ToString();
    }

    private static string? FindWarehouseManagerEmployeeCode(SqliteConnection connection, string warehouseCode)
    {
        if (string.IsNullOrWhiteSpace(warehouseCode))
        {
            return null;
        }

        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT ManagerEmployeeCode
            FROM Warehouses
            WHERE WarehouseCode = $warehouseCode
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$warehouseCode", warehouseCode.Trim().ToUpperInvariant());
        return command.ExecuteScalar()?.ToString();
    }

    private static bool IsEmployeeReferenced(SqliteConnection connection, string employeeCode)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT EXISTS(
                SELECT 1 FROM InventoryItems WHERE LastUpdatedByEmployeeCode = $employeeCode
                UNION ALL
                SELECT 1 FROM Orders WHERE SalesEmployeeCode = $employeeCode
                UNION ALL
                SELECT 1 FROM Invoices WHERE OwnerEmployeeCode = $employeeCode
                UNION ALL
                SELECT 1 FROM Customers WHERE AccountOwnerEmployeeCode = $employeeCode
                UNION ALL
                SELECT 1 FROM Warehouses WHERE ManagerEmployeeCode = $employeeCode
            );
            """;
        command.Parameters.AddWithValue("$employeeCode", employeeCode.Trim());
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) == 1;
    }

    private UnifiedAssistantSubmissionResult CreateOrder(UnifiedAssistantForm form)
    {
        var orderNo = RequiredValue(form, "orderNo");
        var customerPo = Value(form, "customerPo");
        var deliveryRequest = Value(form, "deliveryRequest");
        var product = RequiredValue(form, "product");
        var quantity = ParseInt(Value(form, "quantity"), 0);
        var requestedDate = NormalizeDate(Value(form, "requestedDate"));
        var status = DefaultValue(Value(form, "status"), "Open");

        if (string.IsNullOrWhiteSpace(orderNo) || string.IsNullOrWhiteSpace(product) || quantity <= 0)
        {
            return InvalidFormResult("Orders create", "Order No, Product, and Quantity are required.");
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        var customerCode = FirstNonEmpty(FindCustomerCode(connection, Value(form, "customerOrVendor")), "CUST-001");
        var salesEmployeeCode = FirstNonEmpty(FindCustomerOwnerEmployeeCode(connection, customerCode), "EMP-1001");

        using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Orders (OrderNo, CustomerCode, CustomerPo, DeliveryRequest, ProductCode, Quantity, Status, RequestedDate, SalesEmployeeCode)
            VALUES ($orderNo, $customerCode, $customerPo, $deliveryRequest, $productCode, $quantity, $status, $requestedDate, $salesEmployeeCode);
            """;
        command.Parameters.AddWithValue("$orderNo", orderNo);
        command.Parameters.AddWithValue("$customerCode", customerCode);
        command.Parameters.AddWithValue("$customerPo", customerPo);
        command.Parameters.AddWithValue("$deliveryRequest", deliveryRequest);
        command.Parameters.AddWithValue("$productCode", product);
        command.Parameters.AddWithValue("$quantity", quantity);
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$requestedDate", requestedDate);
        command.Parameters.AddWithValue("$salesEmployeeCode", salesEmployeeCode);

        return ExecuteWrite(command, "Orders create", $"Created order {orderNo}.", form);
    }

    private UnifiedAssistantSubmissionResult EditOrder(UnifiedAssistantForm form)
    {
        var orderNo = RequiredValue(form, "orderNo");
        if (string.IsNullOrWhiteSpace(orderNo))
        {
            return InvalidFormResult("Orders edit", "Order No is required to update an order.");
        }

        var updates = new List<string>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();

        AddUpdate(command, updates, "CustomerPo", "$customerPo", Value(form, "customerPo"));
        AddUpdate(command, updates, "DeliveryRequest", "$deliveryRequest", Value(form, "deliveryRequest"));
        AddUpdate(command, updates, "ProductCode", "$productCode", Value(form, "product"));
        AddUpdate(command, updates, "Status", "$status", Value(form, "status"));
        AddUpdate(command, updates, "RequestedDate", "$requestedDate", NormalizeDate(Value(form, "requestedDate")));

        var quantity = Value(form, "quantity");
        if (!string.IsNullOrWhiteSpace(quantity))
        {
            updates.Add("Quantity = $quantity");
            command.Parameters.AddWithValue("$quantity", ParseInt(quantity, 0));
        }

        if (updates.Count == 0)
        {
            return InvalidFormResult("Orders edit", "Fill at least one field to update the order.");
        }

        command.CommandText = $"UPDATE Orders SET {string.Join(", ", updates)} WHERE OrderNo = $orderNo;";
        command.Parameters.AddWithValue("$orderNo", orderNo);

        return ExecuteWrite(command, "Orders edit", $"Updated order {orderNo}.", form, requireAffectedRow: true);
    }

    private UnifiedAssistantSubmissionResult DeleteOrder(UnifiedAssistantForm form)
    {
        var orderNo = RequiredValue(form, "orderNo");
        if (string.IsNullOrWhiteSpace(orderNo))
        {
            return InvalidFormResult("Orders delete", "Order No is required to delete an order.");
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Orders WHERE OrderNo = $orderNo;";
        command.Parameters.AddWithValue("$orderNo", orderNo);

        return ExecuteWrite(command, "Orders delete", $"Deleted order {orderNo}.", form, requireAffectedRow: true);
    }

    private UnifiedAssistantSubmissionResult CreateInvoice(UnifiedAssistantForm form)
    {
        var invoiceNo = RequiredValue(form, "invoiceNo");
        var invoiceType = DefaultValue(Value(form, "invoiceType"), "Sales Invoice");
        var customerVendor = RequiredValue(form, "customerOrVendor");
        var amount = ParseDecimal(Value(form, "amount"), 0m);
        var invoiceDate = NormalizeDate(Value(form, "date"));
        var paymentRef = Value(form, "paymentRef");
        var status = DefaultValue(Value(form, "status"), "Draft");

        if (string.IsNullOrWhiteSpace(invoiceNo) || string.IsNullOrWhiteSpace(customerVendor) || amount <= 0m)
        {
            return InvalidFormResult("Invoices create", "Invoice No, Customer/Vendor, and Amount are required.");
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        var customerCode = FindCustomerCode(connection, customerVendor);
        var ownerEmployeeCode = FirstNonEmpty(FindCustomerOwnerEmployeeCode(connection, customerCode), "EMP-1002");
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Invoices (InvoiceNo, InvoiceType, CustomerCode, CustomerVendor, Amount, Status, InvoiceDate, PaymentRef, OwnerEmployeeCode)
            VALUES ($invoiceNo, $invoiceType, $customerCode, $customerVendor, $amount, $status, $invoiceDate, $paymentRef, $ownerEmployeeCode);
            """;
        command.Parameters.AddWithValue("$invoiceNo", invoiceNo);
        command.Parameters.AddWithValue("$invoiceType", invoiceType);
        command.Parameters.AddWithValue("$customerCode", (object?)customerCode ?? DBNull.Value);
        command.Parameters.AddWithValue("$customerVendor", customerVendor);
        command.Parameters.AddWithValue("$amount", amount);
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$invoiceDate", invoiceDate);
        command.Parameters.AddWithValue("$paymentRef", paymentRef);
        command.Parameters.AddWithValue("$ownerEmployeeCode", ownerEmployeeCode);

        return ExecuteWrite(command, "Invoices create", $"Created invoice {invoiceNo}.", form);
    }

    private UnifiedAssistantSubmissionResult EditInvoice(UnifiedAssistantForm form)
    {
        var invoiceNo = RequiredValue(form, "invoiceNo");
        if (string.IsNullOrWhiteSpace(invoiceNo))
        {
            return InvalidFormResult("Invoices edit", "Invoice No is required to update an invoice.");
        }

        var updates = new List<string>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();

        AddUpdate(command, updates, "InvoiceType", "$invoiceType", Value(form, "invoiceType"));
        var customerVendor = Value(form, "customerOrVendor");
        AddUpdate(command, updates, "CustomerVendor", "$customerVendor", customerVendor);
        var customerCode = FindCustomerCode(connection, customerVendor);
        if (!string.IsNullOrWhiteSpace(customerCode))
        {
            AddUpdate(command, updates, "CustomerCode", "$customerCode", customerCode);
            AddUpdate(command, updates, "OwnerEmployeeCode", "$ownerEmployeeCode", FindCustomerOwnerEmployeeCode(connection, customerCode) ?? string.Empty);
        }
        AddUpdate(command, updates, "Status", "$status", Value(form, "status"));
        AddUpdate(command, updates, "InvoiceDate", "$invoiceDate", NormalizeDate(Value(form, "date")));
        AddUpdate(command, updates, "PaymentRef", "$paymentRef", Value(form, "paymentRef"));

        var amount = Value(form, "amount");
        if (!string.IsNullOrWhiteSpace(amount))
        {
            updates.Add("Amount = $amount");
            command.Parameters.AddWithValue("$amount", ParseDecimal(amount, 0m));
        }

        if (updates.Count == 0)
        {
            return InvalidFormResult("Invoices edit", "Fill at least one field to update the invoice.");
        }

        command.CommandText = $"UPDATE Invoices SET {string.Join(", ", updates)} WHERE InvoiceNo = $invoiceNo;";
        command.Parameters.AddWithValue("$invoiceNo", invoiceNo);

        return ExecuteWrite(command, "Invoices edit", $"Updated invoice {invoiceNo}.", form, requireAffectedRow: true);
    }

    private UnifiedAssistantSubmissionResult DeleteInvoice(UnifiedAssistantForm form)
    {
        var invoiceNo = RequiredValue(form, "invoiceNo");
        if (string.IsNullOrWhiteSpace(invoiceNo))
        {
            return InvalidFormResult("Invoices delete", "Invoice No is required to delete an invoice.");
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Invoices WHERE InvoiceNo = $invoiceNo;";
        command.Parameters.AddWithValue("$invoiceNo", invoiceNo);

        return ExecuteWrite(command, "Invoices delete", $"Deleted invoice {invoiceNo}.", form, requireAffectedRow: true);
    }

    private UnifiedAssistantSubmissionResult CreateInventory(UnifiedAssistantForm form)
    {
        var product = RequiredValue(form, "product");
        var productName = DefaultValue(Value(form, "productName"), product);
        var warehouse = RequiredValue(form, "warehouse");
        var quantity = ParseInt(Value(form, "quantity"), 0);
        var uom = DefaultValue(Value(form, "uom"), "PCS");
        var date = NormalizeDate(Value(form, "date"));

        if (string.IsNullOrWhiteSpace(product) || string.IsNullOrWhiteSpace(warehouse) || quantity < 0)
        {
            return InvalidFormResult("Inventory create", "Product and Warehouse are required, and Quantity cannot be negative.");
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        var lastUpdatedByEmployeeCode = FirstNonEmpty(FindWarehouseManagerEmployeeCode(connection, warehouse), "EMP-1004");
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO InventoryItems (ProductCode, ProductName, WarehouseCode, Quantity, Uom, LastUpdated, LastUpdatedByEmployeeCode)
            VALUES ($productCode, $productName, $warehouseCode, $quantity, $uom, $lastUpdated, $lastUpdatedByEmployeeCode);
            """;
        command.Parameters.AddWithValue("$productCode", product);
        command.Parameters.AddWithValue("$productName", productName);
        command.Parameters.AddWithValue("$warehouseCode", warehouse);
        command.Parameters.AddWithValue("$quantity", quantity);
        command.Parameters.AddWithValue("$uom", uom);
        command.Parameters.AddWithValue("$lastUpdated", date);
        command.Parameters.AddWithValue("$lastUpdatedByEmployeeCode", lastUpdatedByEmployeeCode);

        return ExecuteWrite(command, "Inventory create", $"Created inventory row for {product} in {warehouse}.", form);
    }

    private UnifiedAssistantSubmissionResult EditInventory(UnifiedAssistantForm form)
    {
        var product = RequiredValue(form, "product");
        var warehouse = RequiredValue(form, "warehouse");

        if (string.IsNullOrWhiteSpace(product) || string.IsNullOrWhiteSpace(warehouse))
        {
            return InvalidFormResult("Inventory edit", "Product and Warehouse are required to update inventory.");
        }

        var updates = new List<string>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();

        AddUpdate(command, updates, "ProductName", "$productName", Value(form, "productName"));
        AddUpdate(command, updates, "Uom", "$uom", Value(form, "uom"));
        AddUpdate(command, updates, "LastUpdated", "$lastUpdated", NormalizeDate(Value(form, "date")));
        AddUpdate(command, updates, "LastUpdatedByEmployeeCode", "$lastUpdatedByEmployeeCode", FindWarehouseManagerEmployeeCode(connection, warehouse) ?? string.Empty);

        var quantity = Value(form, "quantity");
        if (!string.IsNullOrWhiteSpace(quantity))
        {
            updates.Add("Quantity = $quantity");
            command.Parameters.AddWithValue("$quantity", ParseInt(quantity, 0));
        }

        if (updates.Count == 0)
        {
            return InvalidFormResult("Inventory edit", "Fill at least one field to update inventory.");
        }

        command.CommandText =
            $"UPDATE InventoryItems SET {string.Join(", ", updates)} WHERE ProductCode = $productCode AND WarehouseCode = $warehouseCode;";
        command.Parameters.AddWithValue("$productCode", product);
        command.Parameters.AddWithValue("$warehouseCode", warehouse);

        return ExecuteWrite(command, "Inventory edit", $"Updated inventory row for {product} in {warehouse}.", form, requireAffectedRow: true);
    }

    private UnifiedAssistantSubmissionResult DeleteInventory(UnifiedAssistantForm form)
    {
        var product = RequiredValue(form, "product");
        var warehouse = RequiredValue(form, "warehouse");

        if (string.IsNullOrWhiteSpace(product) || string.IsNullOrWhiteSpace(warehouse))
        {
            return InvalidFormResult("Inventory delete", "Product and Warehouse are required to delete inventory.");
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM InventoryItems WHERE ProductCode = $productCode AND WarehouseCode = $warehouseCode;";
        command.Parameters.AddWithValue("$productCode", product);
        command.Parameters.AddWithValue("$warehouseCode", warehouse);

        return ExecuteWrite(command, "Inventory delete", $"Deleted inventory row for {product} in {warehouse}.", form, requireAffectedRow: true);
    }

    private UnifiedAssistantSubmissionResult CreateEmployee(UnifiedAssistantForm form)
    {
        var employeeCode = RequiredValue(form, "employeeCode");
        var fullName = RequiredValue(form, "fullName");
        var department = DefaultValue(Value(form, "department"), "General");
        var title = DefaultValue(Value(form, "title"), "Staff");
        var email = DefaultValue(Value(form, "email"), BuildEmployeeEmail(fullName, employeeCode));
        var hireDate = NormalizeDate(Value(form, "hireDate"));
        var status = DefaultValue(Value(form, "status"), "Active");

        if (string.IsNullOrWhiteSpace(employeeCode) || string.IsNullOrWhiteSpace(fullName))
        {
            return InvalidFormResult("Employees create", "Employee Code and Full Name are required.");
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Employees (EmployeeCode, FullName, Department, Title, Email, HireDate, Status)
            VALUES ($employeeCode, $fullName, $department, $title, $email, $hireDate, $status);
            """;
        command.Parameters.AddWithValue("$employeeCode", employeeCode);
        command.Parameters.AddWithValue("$fullName", fullName);
        command.Parameters.AddWithValue("$department", department);
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$email", email);
        command.Parameters.AddWithValue("$hireDate", hireDate);
        command.Parameters.AddWithValue("$status", status);

        return ExecuteWrite(command, "Employees create", $"Created employee {employeeCode} for {fullName}.", form);
    }

    private UnifiedAssistantSubmissionResult EditEmployee(UnifiedAssistantForm form)
    {
        var employeeCode = RequiredValue(form, "employeeCode");
        if (string.IsNullOrWhiteSpace(employeeCode))
        {
            return InvalidFormResult("Employees edit", "Employee Code is required to update an employee.");
        }

        var updates = new List<string>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();

        AddUpdate(command, updates, "FullName", "$fullName", Value(form, "fullName"));
        AddUpdate(command, updates, "Department", "$department", Value(form, "department"));
        AddUpdate(command, updates, "Title", "$title", Value(form, "title"));
        AddUpdate(command, updates, "Email", "$email", Value(form, "email"));
        AddUpdate(command, updates, "HireDate", "$hireDate", NormalizeDate(Value(form, "hireDate")));
        AddUpdate(command, updates, "Status", "$status", Value(form, "status"));

        if (updates.Count == 0)
        {
            return InvalidFormResult("Employees edit", "Fill at least one field to update the employee.");
        }

        command.CommandText = $"UPDATE Employees SET {string.Join(", ", updates)} WHERE EmployeeCode = $employeeCode;";
        command.Parameters.AddWithValue("$employeeCode", employeeCode);

        return ExecuteWrite(command, "Employees edit", $"Updated employee {employeeCode}.", form, requireAffectedRow: true);
    }

    private UnifiedAssistantSubmissionResult DeleteEmployee(UnifiedAssistantForm form)
    {
        var employeeCode = RequiredValue(form, "employeeCode");
        if (string.IsNullOrWhiteSpace(employeeCode))
        {
            return InvalidFormResult("Employees delete", "Employee Code is required to delete an employee.");
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        if (IsEmployeeReferenced(connection, employeeCode))
        {
            return new UnifiedAssistantSubmissionResult
            {
                Success = false,
                Title = "Employees delete",
                Message = $"Employee {employeeCode} is linked to inventory, orders, invoices, customers, or warehouses. Edit their status instead of deleting the connected record.",
                Details = BuildFormDetails(form)
            };
        }

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Employees WHERE EmployeeCode = $employeeCode;";
        command.Parameters.AddWithValue("$employeeCode", employeeCode);

        return ExecuteWrite(command, "Employees delete", $"Deleted employee {employeeCode}.", form, requireAffectedRow: true);
    }

    private static string? GetEntity(NluResult nlu, string key)
    {
        return nlu.Entities.TryGetValue(key, out var value) ? value : null;
    }

    private static string Value(UnifiedAssistantForm form, string key)
    {
        return form.Fields
            .FirstOrDefault(field => field.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
            ?.Value
            ?.Trim() ?? string.Empty;
    }

    private static string RequiredValue(UnifiedAssistantForm form, string key)
    {
        return Value(form, key);
    }

    private static string DefaultValue(string value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    private static int ParseInt(string value, int fallback)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;
    }

    private static decimal ParseDecimal(string value, decimal fallback)
    {
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;
    }

    private static string BuildEmployeeEmail(string fullName, string employeeCode)
    {
        var normalizedName = Regex.Replace(fullName.ToLowerInvariant(), @"[^a-z0-9]+", ".");
        normalizedName = normalizedName.Trim('.');
        return !string.IsNullOrWhiteSpace(normalizedName)
            ? $"{normalizedName}@dummyerp.local"
            : $"{employeeCode.ToLowerInvariant()}@dummyerp.local";
    }

    private static string NormalizeDate(string value)
    {
        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ||
            DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out parsed))
        {
            return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return string.IsNullOrWhiteSpace(value)
            ? DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : value.Trim();
    }

    private static void AddUpdate(SqliteCommand command, List<string> updates, string column, string parameterName, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        updates.Add($"{column} = {parameterName}");
        command.Parameters.AddWithValue(parameterName, value);
    }

    private static UnifiedAssistantSubmissionResult ExecuteWrite(
        SqliteCommand command,
        string title,
        string successMessage,
        UnifiedAssistantForm form,
        bool requireAffectedRow = false)
    {
        try
        {
            var affected = command.ExecuteNonQuery();
            if (requireAffectedRow && affected == 0)
            {
                return new UnifiedAssistantSubmissionResult
                {
                    Success = false,
                    Title = title,
                    Message = "No matching record was found in the dummy database.",
                    Details = BuildFormDetails(form)
                };
            }

            return new UnifiedAssistantSubmissionResult
            {
                Success = true,
                Title = title,
                Message = successMessage,
                Details = BuildFormDetails(form)
            };
        }
        catch (SqliteException ex)
        {
            return new UnifiedAssistantSubmissionResult
            {
                Success = false,
                Title = title,
                Message = $"Dummy database operation failed: {ex.Message}",
                Details = BuildFormDetails(form)
            };
        }
    }

    private static UnifiedAssistantSubmissionResult InvalidFormResult(string title, string message)
    {
        return new UnifiedAssistantSubmissionResult
        {
            Success = false,
            Title = title,
            Message = message
        };
    }

    private static List<string> BuildFormDetails(UnifiedAssistantForm form)
    {
        return form.Fields
            .Where(field => !string.IsNullOrWhiteSpace(field.Value))
            .Select(field => $"{field.Label}: {field.Value.Trim()}")
            .ToList();
    }

    private static string? ExtractPattern(string text, string pattern)
    {
        var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
        return match.Success ? match.Value.ToUpperInvariant() : null;
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
    }

    private static string NormalizeDateToken(string value)
    {
        var normalized = value.Trim();
        if (Regex.IsMatch(normalized, @"^\d{4}$"))
        {
            return normalized;
        }

        return normalized[..Math.Min(3, normalized.Length)].ToLowerInvariant() switch
        {
            "jan" => "-01-",
            "feb" => "-02-",
            "mar" => "-03-",
            "apr" => "-04-",
            "may" => "-05-",
            "jun" => "-06-",
            "jul" => "-07-",
            "aug" => "-08-",
            "sep" => "-09-",
            "oct" => "-10-",
            "nov" => "-11-",
            "dec" => "-12-",
            _ => normalized
        };
    }

    private static string NormalizeRangeDate(string? value, bool startOfRange)
    {
        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ||
            DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out parsed))
        {
            return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        var fallback = DateTime.UtcNow;
        var month = startOfRange ? 1 : 12;
        var day = startOfRange ? 1 : DateTime.DaysInMonth(fallback.Year, month);
        return new DateTime(fallback.Year, month, day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static char? FirstAlpha(string? value)
    {
        var token = value?.Trim().FirstOrDefault(char.IsLetter);
        return token.HasValue && token.Value != default
            ? char.ToUpperInvariant(token.Value)
            : null;
    }

    private static string? ExtractEmployeeSearchTerm(string translatedText, string? smartSearchText)
    {
        var namedMatch = Regex.Match(translatedText, @"\b(?:named|name)\s+([A-Za-z]+)\b", RegexOptions.IgnoreCase);
        if (namedMatch.Success)
        {
            return namedMatch.Groups[1].Value;
        }

        if (IsEmployeeListRequest(translatedText))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(smartSearchText) &&
            smartSearchText.Length <= 30 &&
            Regex.IsMatch(smartSearchText, @"[A-Za-z]"))
        {
            return smartSearchText;
        }

        return null;
    }

    private static bool IsEmployeeListRequest(string translatedText)
    {
        return Regex.IsMatch(
            translatedText,
            @"\b(?:show|list|view|get|give|display)\b.*\b(?:employee|employees|staff|worker|workers)\b(?:\s+list)?\b",
            RegexOptions.IgnoreCase);
    }
}

public record DummyErpLookupResult(bool HasMatch, string Title, IReadOnlyList<string> Lines);
