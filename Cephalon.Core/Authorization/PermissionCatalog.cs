using System.Collections.Frozen;
using Cephalon.Core.Multitenancy;

namespace Cephalon.Core.Authorization;

public static class PermissionCatalog
{
    public const string ClaimType = "permission";

    private static readonly FrozenDictionary<string, PermissionModuleDefinition> s_modules = BuildModules();
    private static readonly FrozenDictionary<string, PermissionDefinition> s_permissions = s_modules.Values
        .SelectMany(static module => module.permissions)
        .ToFrozenDictionary(static permission => permission.permission_key, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyCollection<PermissionModuleDefinition> AllModules => s_modules.Values;
    public static IReadOnlyCollection<PermissionDefinition> AllPermissions => s_permissions.Values;

    public static bool IsKnown(string? permissionKey)
        => s_permissions.ContainsKey(Normalize(permissionKey));

    public static bool TryGet(string? permissionKey, out PermissionDefinition? permission)
        => s_permissions.TryGetValue(Normalize(permissionKey), out permission);

    public static string Normalize(string? permissionKey)
        => string.IsNullOrWhiteSpace(permissionKey)
            ? string.Empty
            : permissionKey.Trim().ToLowerInvariant();

    private static FrozenDictionary<string, PermissionModuleDefinition> BuildModules()
    {
        var modules = new[]
        {
            Module(TenantModuleCatalog.Platform,
                Permission("platform.tenants.read", "Read Tenants", "View tenant records and module subscriptions."),
                Permission("platform.tenants.provision", "Provision Tenants", "Create new tenants and initial topology."),
                Permission("platform.tenants.manage_domains", "Manage Tenant Domains", "Manage system and custom tenant domains."),
                Permission("platform.tenants.manage_modules", "Manage Tenant Modules", "Enable or disable tenant module subscriptions."),
                Permission("platform.tenants.manage_deployment", "Manage Tenant Deployment", "Move tenants between shared and dedicated databases.")),
            Module(TenantModuleCatalog.Identity,
                Permission("identity.users.read", "Read Users", "View tenant users and their profile details."),
                Permission("identity.users.manage", "Manage Users", "Create, update, and disable tenant users."),
                Permission("identity.roles.read", "Read Roles", "View tenant roles and assignments."),
                Permission("identity.roles.manage", "Manage Roles", "Create roles and manage role claims."),
                Permission("identity.permissions.read", "Read Permission Catalog", "View available permission definitions."),
                Permission("identity.permissions.assign", "Assign Permissions", "Assign permission claims to roles or users.")),
            Module(TenantModuleCatalog.ProjectManagement,
                Permission("project_management.read", "Read Projects", "View projects, tasks, milestones, and time entries."),
                Permission("project_management.project.manage", "Manage Projects", "Create and update project structures and project templates."),
                Permission("project_management.task.manage", "Manage Tasks", "Manage tasks, issues, checklists, and blockers."),
                Permission("project_management.time_entry.manage", "Manage Time Entries", "Capture and approve project time entries.")),
            Module(TenantModuleCatalog.Catalog,
                Permission("catalog.items.read", "Read Catalog", "View products, materials, and services."),
                Permission("catalog.items.manage", "Manage Catalog", "Create and update items, variants, and profiles."),
                Permission("catalog.pricing.manage", "Manage Pricing", "Manage price lists, taxes, and catalog pricing metadata.")),
            Module(TenantModuleCatalog.Crm,
                Permission("crm.read", "Read CRM", "View customers, contacts, leads, and opportunities."),
                Permission("crm.accounts.manage", "Manage CRM Accounts", "Manage customer accounts, contacts, and segmentation."),
                Permission("crm.leads.manage", "Manage Leads", "Manage lead capture, scoring, and pipeline updates.")),
            Module(TenantModuleCatalog.Calendar,
                Permission("calendar.read", "Read Calendar", "View schedules, holidays, and appointment availability."),
                Permission("calendar.schedule.manage", "Manage Schedules", "Manage internal schedules and appointments."),
                Permission("calendar.sync.manage", "Manage Calendar Sync", "Manage Google, Outlook, and external calendar sync.")),
            Module(TenantModuleCatalog.Inventory,
                Permission("inventory.read", "Read Inventory", "View stock balances, lots, and reservations."),
                Permission("inventory.adjust", "Adjust Inventory", "Post stock adjustments and stock count corrections."),
                Permission("inventory.reserve", "Manage Reservations", "Create and release stock reservations.")),
            Module(TenantModuleCatalog.Warehouse,
                Permission("warehouse.read", "Read Warehouses", "View warehouses, zones, bins, and warehouse operations."),
                Permission("warehouse.transfer", "Transfer Stock", "Create warehouse transfer, replenishment, and movement tasks."),
                Permission("warehouse.operations.manage", "Manage Warehouse Operations", "Manage receiving, putaway, picking, and packing.")),
            Module(TenantModuleCatalog.Procurement,
                Permission("procurement.read", "Read Procurement", "View purchase requests, purchase orders, and receipts."),
                Permission("procurement.orders.manage", "Manage Procurement Orders", "Manage purchase requisitions and purchase orders."),
                Permission("procurement.receipts.manage", "Manage Procurement Receipts", "Manage goods receipt and supplier return flows.")),
            Module(TenantModuleCatalog.Sales,
                Permission("sales.read", "Read Sales", "View quotations, orders, and returns."),
                Permission("sales.orders.manage", "Manage Sales Orders", "Create, update, confirm, and cancel sales orders."),
                Permission("sales.returns.manage", "Manage Sales Returns", "Create and manage sales return flows.")),
            Module(TenantModuleCatalog.Payments,
                Permission("payments.read", "Read Payments", "View payment intents, captures, refunds, and settlements."),
                Permission("payments.capture", "Capture Payments", "Authorize and capture payments."),
                Permission("payments.refund", "Refund Payments", "Create voids and refunds."),
                Permission("payments.reconcile", "Reconcile Payments", "Manage payment settlement and reconciliation.")),
            Module(TenantModuleCatalog.Pos,
                Permission("pos.read", "Read POS", "View cashier sessions, tills, and POS transactions."),
                Permission("pos.sell", "Sell In Store", "Create retail sales in POS."),
                Permission("pos.returns.manage", "Manage POS Returns", "Create and manage in-store returns."),
                Permission("pos.shifts.manage", "Manage POS Shifts", "Manage cashier sessions and till shifts.")),
            Module(TenantModuleCatalog.Commerce,
                Permission("commerce.read", "Read Commerce", "View ecommerce, marketplace, and social commerce orders."),
                Permission("commerce.orders.manage", "Manage Commerce Orders", "Manage online and channel order flows."),
                Permission("commerce.channels.manage", "Manage Commerce Channels", "Manage ecommerce and marketplace channel connections.")),
            Module(TenantModuleCatalog.Logistics,
                Permission("logistics.read", "Read Logistics", "View shipments, routes, and dispatch plans."),
                Permission("logistics.dispatch", "Dispatch Shipments", "Dispatch shipments and route stops."),
                Permission("logistics.routes.manage", "Manage Routes", "Manage route plans, vehicles, and driver assignments.")),
            Module(TenantModuleCatalog.Delivery,
                Permission("delivery.read", "Read Delivery", "View delivery tasks and proof of delivery records."),
                Permission("delivery.execute", "Execute Delivery", "Perform delivery tasks and update status."),
                Permission("delivery.proof.manage", "Manage Delivery Proof", "Manage proof of delivery and delivery exceptions.")),
            Module(TenantModuleCatalog.Marketing,
                Permission("marketing.read", "Read Marketing", "View campaigns, promotions, and marketing metrics."),
                Permission("marketing.campaigns.manage", "Manage Campaigns", "Create and manage marketing campaigns and journeys."),
                Permission("marketing.promotions.manage", "Manage Promotions", "Manage promotion engines, coupons, and loyalty triggers."),
                Permission("marketing.attribution.manage", "Manage Attribution", "Manage campaign spend, attribution, and conversion tracking.")),
            Module(TenantModuleCatalog.Manufacturing,
                Permission("manufacturing.read", "Read Manufacturing", "View BOMs, work orders, and production status."),
                Permission("manufacturing.work_orders.manage", "Manage Work Orders", "Create and manage work orders and routing execution."),
                Permission("manufacturing.issue", "Issue Materials", "Issue materials to production lines."),
                Permission("manufacturing.output", "Receive Production Output", "Post production output, by-product, and scrap.")),
            Module(TenantModuleCatalog.Service,
                Permission("service.read", "Read Service", "View service definitions, appointments, and service orders."),
                Permission("service.orders.manage", "Manage Service Orders", "Create and manage service orders and service execution."),
                Permission("service.schedule.manage", "Manage Service Scheduling", "Manage technician assignments and service schedules.")),
            Module(TenantModuleCatalog.Hr,
                Permission("hr.read", "Read HR", "View employees, attendance, and leave data."),
                Permission("hr.attendance.manage", "Manage Attendance", "Manage attendance, shifts, and overtime."),
                Permission("hr.leave.approve", "Approve Leave", "Approve leave, lateness, and absence workflows.")),
            Module(TenantModuleCatalog.Finance,
                Permission("finance.read", "Read Finance", "View journals, invoices, and finance dashboards."),
                Permission("finance.journal.post", "Post Journals", "Post journals, invoice results, and finance entries."),
                Permission("finance.tax.manage", "Manage Taxes", "Manage tax codes, tax rules, and tax posting."),
                Permission("finance.costing.manage", "Manage Costing", "Manage landed cost, valuation, and costing rules."),
                Permission("finance.reconcile", "Reconcile Finance", "Manage cash, bank, and payment reconciliation.")),
            Module(TenantModuleCatalog.Reporting,
                Permission("reporting.read", "Read Reporting", "View dashboards and reports."),
                Permission("reporting.export", "Export Reporting", "Export reports and analytics datasets."))
        };

        return modules.ToFrozenDictionary(static module => module.module_key, StringComparer.OrdinalIgnoreCase);
    }

    private static PermissionModuleDefinition Module(string moduleKey, params PermissionDefinition[] permissions)
    {
        var module = TenantModuleCatalog.GetRequired(moduleKey);
        return new PermissionModuleDefinition(
            module.module_key,
            module.display_name,
            permissions
                .OrderBy(static permission => permission.permission_key, StringComparer.OrdinalIgnoreCase)
                .ToArray());
    }

    private static PermissionDefinition Permission(string permissionKey, string displayName, string description)
        => new(
            Normalize(permissionKey),
            displayName,
            description);
}
