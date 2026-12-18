using System.Text.Json;
using Application.Common.Services.SecurityManager;

namespace Infrastructure.SecurityManager.NavigationMenu;






public class JsonStructureItem
{
    public string? URL { get; set; }
    public string? Name { get; set; }
    public string? Icon { get; set; }
    public bool IsModule { get; set; }
    public List<JsonStructureItem> Children { get; set; } = new List<JsonStructureItem>();
}

public static class NavigationTreeStructure
{

    public static readonly string JsonStructure = """
    [
        {
            "URL": "#",
            "Name": "Dashboards",
            "Icon": "fas fa-tachometer-alt",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/Dashboards/DefaultDashboard",
                    "Name": "Default",
                    "Icon": "fas fa-home",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Sales",
            "Icon": "fas fa-chart-line",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/CustomerGroups/CustomerGroupList",
                    "Name": "Customer Group",
                    "Icon": "fas fa-layer-group",
                    "IsModule": false
                },
                {
                    "URL": "/CustomerCategories/CustomerCategoryList",
                    "Name": "Customer Category",
                    "Icon": "fas fa-tags",
                    "IsModule": false
                },
                {
                    "URL": "/Customers/CustomerList",
                    "Name": "Customer",
                    "Icon": "fas fa-user-friends",
                    "IsModule": false
                },
                {
                    "URL": "/CustomerContacts/CustomerContactList",
                    "Name": "Customer Contact",
                    "Icon": "fas fa-address-book",
                    "IsModule": false
                },
                {
                    "URL": "/SalesOrders/SalesOrderList",
                    "Name": "Sales Order",
                    "Icon": "fas fa-file-invoice-dollar",
                    "IsModule": false
                },
                {
                    "URL": "/Dues/DueList",
                    "Name": "Customer Due",
                    "Icon": "fas fa-hand-holding-usd",
                    "IsModule": false
                },
                {
                    "URL": "/SalesReports/SalesReportList",
                    "Name": "Sales Report",
                    "Icon": "fas fa-chart-bar",
                    "IsModule": false
                },
                {
                    "URL": "/Warranties/WarrantyCheck",
                    "Name": "Warranty Check",
                    "Icon": "fas fa-shield-alt",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Purchase",
            "Icon": "fas fa-shopping-cart",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/VendorGroups/VendorGroupList",
                    "Name": "Vendor Group",
                    "Icon": "fas fa-layer-group",
                    "IsModule": false
                },
                {
                    "URL": "/VendorCategories/VendorCategoryList",
                    "Name": "Vendor Category",
                    "Icon": "fas fa-tags",
                    "IsModule": false
                },
                {
                    "URL": "/Vendors/VendorList",
                    "Name": "Vendor",
                    "Icon": "fas fa-store",
                    "IsModule": false
                },
                {
                    "URL": "/VendorContacts/VendorContactList",
                    "Name": "Vendor Contact",
                    "Icon": "fas fa-address-book",
                    "IsModule": false
                },
                {
                    "URL": "/PurchaseOrders/PurchaseOrderList",
                    "Name": "Purchase Order",
                    "Icon": "fas fa-file-alt",
                    "IsModule": false
                },
                {
                    "URL": "/PurchaseReports/PurchaseReportList",
                    "Name": "Purchase Report",
                    "Icon": "fas fa-chart-bar",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Inventory",
            "Icon": "fas fa-warehouse",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/UnitMeasures/UnitMeasureList",
                    "Name": "Unit Measure",
                    "Icon": "fas fa-ruler",
                    "IsModule": false
                },
                {
                    "URL": "/ProductGroups/ProductGroupList",
                    "Name": "Product Group",
                    "Icon": "fas fa-cubes",
                    "IsModule": false
                },
                {
                    "URL": "/Brands/BrandList",
                    "Name": "Brand",
                    "Icon": "fas fa-trademark",
                    "IsModule": false
                },
                {
                    "URL": "/Products/ProductList",
                    "Name": "Product",
                    "Icon": "fas fa-cube",
                    "IsModule": false
                },
                {
                    "URL": "/Warehouses/WarehouseList",
                    "Name": "Warehouse",
                    "Icon": "fas fa-building",
                    "IsModule": false
                },
                {
                    "URL": "/Batches/ProductBatchList",
                    "Name": "Batch & Expiry",
                    "Icon": "fas fa-boxes-stacked",
                    "IsModule": false
                },
                {
                    "URL": "/DeliveryOrders/DeliveryOrderList",
                    "Name": "Delivery Order",
                    "Icon": "fas fa-truck",
                    "IsModule": false
                },
                {
                    "URL": "/SalesReturns/SalesReturnList",
                    "Name": "Sales Return",
                    "Icon": "fas fa-undo-alt",
                    "IsModule": false
                },
                {
                    "URL": "/GoodsReceives/GoodsReceiveList",
                    "Name": "Goods Receive",
                    "Icon": "fas fa-boxes",
                    "IsModule": false
                },
                {
                    "URL": "/PurchaseReturns/PurchaseReturnList",
                    "Name": "Purchase Return",
                    "Icon": "fas fa-undo",
                    "IsModule": false
                },
                {
                    "URL": "/TransferOuts/TransferOutList",
                    "Name": "Transfer Out",
                    "Icon": "fas fa-sign-out-alt",
                    "IsModule": false
                },
                {
                    "URL": "/TransferIns/TransferInList",
                    "Name": "Transfer In",
                    "Icon": "fas fa-sign-in-alt",
                    "IsModule": false
                },
                {
                    "URL": "/PositiveAdjustments/PositiveAdjustmentList",
                    "Name": "Positive Adjustment",
                    "Icon": "fas fa-plus-circle",
                    "IsModule": false
                },
                {
                    "URL": "/NegativeAdjustments/NegativeAdjustmentList",
                    "Name": "Negative Adjustment",
                    "Icon": "fas fa-minus-circle",
                    "IsModule": false
                },
                {
                    "URL": "/Scrappings/ScrappingList",
                    "Name": "Scrapping",
                    "Icon": "fas fa-trash-alt",
                    "IsModule": false
                },
                {
                    "URL": "/StockCounts/StockCountList",
                    "Name": "Stock Count",
                    "Icon": "fas fa-clipboard-list",
                    "IsModule": false
                },
                {
                    "URL": "/TransactionReports/TransactionReportList",
                    "Name": "Transaction Report",
                    "Icon": "fas fa-exchange-alt",
                    "IsModule": false
                },
                {
                    "URL": "/StockReports/StockReportList",
                    "Name": "Stock Report",
                    "Icon": "fas fa-chart-pie",
                    "IsModule": false
                },
                {
                    "URL": "/MovementReports/MovementReportList",
                    "Name": "Movement Reports",
                    "Icon": "fas fa-arrows-alt-h",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Point of Sale",
            "Icon": "fas fa-cash-register",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/Pos/Pos",
                    "Name": "POS Terminal",
                    "Icon": "fas fa-cash-register",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Pharmacy",
            "Icon": "fas fa-prescription-bottle-alt",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/Prescriptions/PrescriptionList",
                    "Name": "Prescriptions",
                    "Icon": "fas fa-prescription",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Pricing",
            "Icon": "fas fa-tags",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/PricePolicies/PricePolicyList",
                    "Name": "Price Policy",
                    "Icon": "fas fa-file-invoice-dollar",
                    "IsModule": false
                },
                {
                    "URL": "/ProductPrices/ProductPriceList",
                    "Name": "Product Price",
                    "Icon": "fas fa-dollar-sign",
                    "IsModule": false
                },
                {
                    "URL": "/Promotions/PromotionList",
                    "Name": "Promotion",
                    "Icon": "fas fa-percent",
                    "IsModule": false
                },
                {
                    "URL": "/PriceReports/PriceReportList",
                    "Name": "Price Report",
                    "Icon": "fas fa-chart-bar",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Utilities",
            "Icon": "fas fa-tools",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/Todos/TodoList",
                    "Name": "Todo",
                    "Icon": "fas fa-tasks",
                    "IsModule": false
                },
                {
                    "URL": "/TodoItems/TodoItemList",
                    "Name": "Todo Item",
                    "Icon": "fas fa-check-square",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Membership",
            "Icon": "fas fa-users",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/Users/UserList",
                    "Name": "Users",
                    "Icon": "fas fa-user",
                    "IsModule": false
                },
                {
                    "URL": "/Roles/RoleList",
                    "Name": "Roles",
                    "Icon": "fas fa-shield-alt",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Profiles",
            "Icon": "fas fa-user-circle",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/Profiles/MyProfile",
                    "Name": "My Profile",
                    "Icon": "fas fa-user-edit",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Ticketing",
            "Icon": "fas fa-ticket-alt",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/Tickets/TicketList",
                    "Name": "My Tickets",
                    "Icon": "fas fa-inbox",
                    "IsModule": false
                },
                {
                    "URL": "/TicketAgent/TicketDashboard",
                    "Name": "Dashboard",
                    "Icon": "fas fa-chart-pie",
                    "IsModule": false
                },
                {
                    "URL": "/TicketAgent/TicketList",
                    "Name": "All Tickets",
                    "Icon": "fas fa-list-ul",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Settings",
            "Icon": "fas fa-cog",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/Companies/MyCompany",
                    "Name": "My Company",
                    "Icon": "fas fa-building",
                    "IsModule": false
                },
                {
                    "URL": "/Subscription/Billing",
                    "Name": "Billing & Subscription",
                    "Icon": "fas fa-credit-card",
                    "IsModule": false
                },
                {
                    "URL": "/Taxs/TaxList",
                    "Name": "Tax",
                    "Icon": "fas fa-percent",
                    "IsModule": false
                },
                {
                    "URL": "/NumberSequences/NumberSequenceList",
                    "Name": "Number Sequence",
                    "Icon": "fas fa-sort-numeric-up",
                    "IsModule": false
                },
                {
                    "URL": "/QuickShortcuts/QuickShortcutList",
                    "Name": "Quick Shortcuts",
                    "Icon": "fas fa-thumbtack",
                    "IsModule": false
                },
                {
                    "URL": "/TicketConfigurations/TicketCategoryList",
                    "Name": "Ticket Categories",
                    "Icon": "fas fa-tags",
                    "IsModule": false
                },
                {
                    "URL": "/TicketConfigurations/TicketPriorityList",
                    "Name": "Ticket Priorities",
                    "Icon": "fas fa-layer-group",
                    "IsModule": false
                },
                {
                    "URL": "/TicketConfigurations/TicketTagList",
                    "Name": "Ticket Tags",
                    "Icon": "fas fa-hashtag",
                    "IsModule": false
                }
            ]
        },
        {
            "URL": "#",
            "Name": "Logs",
            "Icon": "fas fa-history",
            "IsModule": true,
            "Children": [
                {
                    "URL": "/Tenants/TenantList",
                    "Name": "Tenants",
                    "Icon": "fas fa-city",
                    "IsModule": false
                },
                {
                    "URL": "/Tenants/SubscriptionRequestList",
                    "Name": "Subscription Requests",
                    "Icon": "fas fa-inbox",
                    "IsModule": false
                },
                {
                    "URL": "/Tenants/AllTicketList",
                    "Name": "All Tickets (All Tenants)",
                    "Icon": "fas fa-globe",
                    "IsModule": false
                },
                {
                    "URL": "/AuditLogs/AuditLogList",
                    "Name": "Audit Log",
                    "Icon": "fas fa-shield-alt",
                    "IsModule": false
                },
                {
                    "URL": "/UserActivityLogs/UserActivityLogList",
                    "Name": "User Activity Log",
                    "Icon": "fas fa-user-clock",
                    "IsModule": false
                }
            ]
        }
    ]
    """;

    public static List<MenuNavigationTreeNodeDto> GetCompleteMenuNavigationTreeNode()
    {
        var json = JsonStructure;

        var menus = JsonSerializer.Deserialize<List<JsonStructureItem>>(json);

        var nodes = new List<MenuNavigationTreeNodeDto>();

        var index = 1;
        void AddNodes(List<JsonStructureItem> menuItems, string? parentId = null)
        {
            foreach (var item in menuItems)
            {
                var nodeId = index.ToString();
                if (item.IsModule)
                {
                    nodes.Add(new MenuNavigationTreeNodeDto(nodeId, item.Name ?? "", param_hasChild: true, param_expanded: false, param_icon: item.Icon));
                }
                else
                {
                    nodes.Add(new MenuNavigationTreeNodeDto(nodeId, item.Name ?? "", parentId, item.URL, param_icon: item.Icon));
                }

                index++;

                if (item.Children != null && item.Children.Count > 0)
                {
                    AddNodes(item.Children, nodeId);
                }
            }
        }

        if (menus != null) AddNodes(menus);

        return nodes;
    }

    public static string GetFirstSegmentFromUrlPath(string? path)
    {
        var result = string.Empty;
        if (path != null && path.Contains("/"))
        {
            var parts = path.Split("/");
            if (parts.Length > 2)
            {
                result = parts[1];
            }
        }
        return result;
    }

    public static List<string> GetCompleteFirstMenuNavigationSegment()
    {
        var json = JsonStructure;
        var menus = JsonSerializer.Deserialize<List<JsonStructureItem>>(json);
        var result = new List<string>();

        if (menus != null)
        {
            foreach (var item in menus)
            {
                ProcessMenuItem(item, result);
            }
        }

        return result;
    }

    private static void ProcessMenuItem(JsonStructureItem item, List<string> result)
    {
        if (!string.IsNullOrEmpty(item.URL) && item.URL != "#")
        {
            var segment = GetFirstSegmentFromUrlPath(item.URL);
            if (!string.IsNullOrEmpty(segment) && !result.Contains(segment))
            {
                result.Add(segment);
            }
        }

        if (item.Children != null)
        {
            foreach (var child in item.Children)
            {
                ProcessMenuItem(child, result);
            }
        }
    }


}

