namespace ErpTranslateNluRagApp.Services.Schemes;

public static class EmployeesAssistantScheme
{
    public static readonly ErpAssistantScheme Definition = new(
        "Employees",
        ["employee", "employees", "staff", "worker", "workers", "team member", "personnel"],
        [
            new(
                "Check",
                ["check", "show", "give", "get", "display", "query", "find", "status", "list", "report", "summary", "between", "from", "range"],
                false,
                []),
            new(
                "Create",
                ["create", "new", "add", "register", "hire", "make", "prepare"],
                true,
                [
                    new("employeeCode", "Employee Code", "EMP-1008"),
                    new("fullName", "Full Name", "Ivy Chen"),
                    new("department", "Department", "Sales"),
                    new("title", "Title", "Sales Coordinator"),
                    new("email", "Email", "ivy.chen@dummyerp.local", "email"),
                    new("hireDate", "Hire Date", "2026-05-12", "date"),
                    new("status", "Status", "Active")
                ]),
            new(
                "Edit",
                ["edit", "update", "change", "modify", "revise", "amend"],
                true,
                [
                    new("employeeCode", "Employee Code", "EMP-1001"),
                    new("fullName", "Full Name", "Caleb Tan"),
                    new("department", "Department", "Sales"),
                    new("title", "Title", "Senior Sales Executive"),
                    new("email", "Email", "caleb.tan@dummyerp.local", "email"),
                    new("hireDate", "Hire Date", "2024-01-15", "date"),
                    new("status", "Status", "Active")
                ]),
            new(
                "Delete",
                ["delete", "remove", "deactivate", "terminate"],
                true,
                [
                    new("employeeCode", "Employee Code", "EMP-1008")
                ]),
            new(
                "Help",
                ["how", "where", "steps", "step", "guide", "help", "navigate", "path", "screen", "module", "menu", "in erp", "click", "select"],
                false,
                [])
        ]);
}
