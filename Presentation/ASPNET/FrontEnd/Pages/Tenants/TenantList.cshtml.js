const App = {
    setup() {
        const state = Vue.reactive({
            mainData: [],
            deleteMode: false,
            mainTitle: null,
            id: '',
            name: '',
            slug: '',
            isActive: true,
            businessType: 0,
            businessTypes: [
                { value: 0, text: 'General Retail' },
                { value: 1, text: 'Pharmacy' },
                { value: 2, text: 'Grocery / Supermarket' },
                { value: 3, text: 'Electronics' },
                { value: 4, text: 'Other' }
            ],
            adminEmail: '',
            adminPassword: '',
            adminFirstName: '',
            adminLastName: '',
            errors: { name: '', slug: '', adminEmail: '', adminPassword: '' },
            isSubmitting: false,
            // Read-only details modal. Each tab loads on first open and is cached until the modal closes.
            selected: {},
            activeTab: 'users',
            detailLoading: false,
            loadedTabs: {},
            tenantUsers: [],
            tenantProducts: [],
            tenantWarehouses: [],
            productSearch: ''
        });

        const tabs = [
            { key: 'users', label: 'Users', icon: 'fas fa-users' },
            { key: 'products', label: 'Products', icon: 'fas fa-box' },
            { key: 'warehouses', label: 'Warehouses', icon: 'fas fa-warehouse' }
        ];

        const filteredProducts = Vue.computed(() => {
            const term = state.productSearch.trim().toLowerCase();
            if (!term) return state.tenantProducts;
            return state.tenantProducts.filter(p =>
                [p.number, p.name, p.productGroupName].some(v => (v ?? '').toLowerCase().includes(term)));
        });

        const mainGridRef = Vue.ref(null);
        const mainModalRef = Vue.ref(null);
        const detailsModalRef = Vue.ref(null);

        const resetFormState = () => {
            state.id = '';
            state.name = '';
            state.slug = '';
            state.isActive = true;
            state.businessType = 0;
            state.adminEmail = '';
            state.adminPassword = '';
            state.adminFirstName = '';
            state.adminLastName = '';
            state.errors = { name: '', slug: '', adminEmail: '', adminPassword: '' };
        };

        const validateForm = () => {
            state.errors = { name: '', slug: '', adminEmail: '', adminPassword: '' };
            let isValid = true;

            if (state.deleteMode) return true;

            if (!state.name) {
                state.errors.name = 'Organisation name is required.';
                isValid = false;
            }
            if (!state.slug) {
                state.errors.slug = 'Address is required.';
                isValid = false;
            } else if (!/^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$/.test(state.slug)) {
                state.errors.slug = 'Use lowercase letters, digits and hyphens only.';
                isValid = false;
            }

            // The administrator is only collected when the tenant is first created.
            if (!state.id) {
                if (!state.adminEmail) {
                    state.errors.adminEmail = 'Administrator email is required.';
                    isValid = false;
                } else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(state.adminEmail)) {
                    state.errors.adminEmail = 'Enter a valid email address.';
                    isValid = false;
                }
                if (!state.adminPassword) {
                    state.errors.adminPassword = 'Administrator password is required.';
                    isValid = false;
                } else if (state.adminPassword.length < 6) {
                    state.errors.adminPassword = 'Use at least 6 characters.';
                    isValid = false;
                }
            }

            return isValid;
        };

        const services = {
            getMainData: async () => await AxiosManager.get('/Tenant/GetTenantList', {}),
            createMainData: async (payload) => await AxiosManager.post('/Tenant/CreateTenant', payload),
            updateMainData: async (payload) => await AxiosManager.post('/Tenant/UpdateTenant', payload),
            deleteMainData: async (id, deletedById) => await AxiosManager.post('/Tenant/DeleteTenant', { id, deletedById }),
            getTenantUsers: async (tenantId) => await AxiosManager.get(`/Tenant/GetTenantUserList?tenantId=${encodeURIComponent(tenantId)}`, {}),
            getTenantProducts: async (tenantId) => await AxiosManager.get(`/Tenant/GetTenantProductList?tenantId=${encodeURIComponent(tenantId)}`, {}),
            getTenantWarehouses: async (tenantId) => await AxiosManager.get(`/Tenant/GetTenantWarehouseList?tenantId=${encodeURIComponent(tenantId)}`, {}),
        };

        const methods = {
            populateMainData: async () => {
                const response = await services.getMainData();
                state.mainData = (response?.data?.content?.data ?? []).map(item => ({
                    ...item,
                    createdAtUtc: item.createdAtUtc ? new Date(item.createdAtUtc) : null
                }));
            },
        };

        const handler = {
            formatDate: (value) => {
                if (!value) return '—';
                const d = new Date(value);
                const dd = String(d.getDate()).padStart(2, '0');
                const mm = String(d.getMonth() + 1).padStart(2, '0');
                return `${dd}/${mm}/${d.getFullYear()}`;
            },
            formatNumber: (value) => {
                if (value === null || value === undefined) return '—';
                return Number(value).toLocaleString(undefined, { maximumFractionDigits: 2 });
            },
            summaryTiles: () => [
                { label: 'Users', value: state.selected.userCount ?? 0, icon: 'fas fa-users' },
                { label: 'Products', value: state.selected.productCount ?? 0, icon: 'fas fa-box' },
                { label: 'Warehouses', value: state.selected.warehouseCount ?? 0, icon: 'fas fa-warehouse' },
                { label: 'Sales Orders', value: state.selected.salesOrderCount ?? 0, icon: 'fas fa-file-invoice-dollar' },
                { label: 'Purchase Orders', value: state.selected.purchaseOrderCount ?? 0, icon: 'fas fa-file-invoice' }
            ],
            openDetails: async function (tenant) {
                state.selected = { ...tenant };
                state.loadedTabs = {};
                state.tenantUsers = [];
                state.tenantProducts = [];
                state.tenantWarehouses = [];
                state.productSearch = '';
                detailsModal.obj.show();
                await handler.selectTab('users');
            },
            selectTab: async function (key) {
                state.activeTab = key;
                if (state.loadedTabs[key]) return;

                const tenantId = state.selected.id;
                try {
                    state.detailLoading = true;
                    const loaders = {
                        users: [services.getTenantUsers, 'tenantUsers'],
                        products: [services.getTenantProducts, 'tenantProducts'],
                        warehouses: [services.getTenantWarehouses, 'tenantWarehouses']
                    };
                    const [load, target] = loaders[key];
                    const response = await load(tenantId);
                    // Drop a late response if the modal has since moved on to a different tenant.
                    if (state.selected.id !== tenantId) return;
                    state[target] = response?.data?.content?.data ?? [];
                    state.loadedTabs[key] = true;
                } catch (error) {
                    Swal.fire({
                        icon: 'error',
                        title: 'Could not load tenant data',
                        text: error.response?.data?.message ?? 'Please try again.',
                        confirmButtonText: 'OK'
                    });
                } finally {
                    state.detailLoading = false;
                }
            },
            handleSubmit: async function () {
                try {
                    state.isSubmitting = true;

                    if (!validateForm()) return;

                    const userId = StorageManager.getUserId();
                    const response = state.deleteMode
                        ? await services.deleteMainData(state.id, userId)
                        : state.id === ''
                            ? await services.createMainData({
                                name: state.name,
                                slug: state.slug,
                                businessType: state.businessType,
                                adminEmail: state.adminEmail,
                                adminPassword: state.adminPassword,
                                adminFirstName: state.adminFirstName,
                                adminLastName: state.adminLastName,
                                createdById: userId
                            })
                            : await services.updateMainData({
                                id: state.id,
                                name: state.name,
                                slug: state.slug,
                                isActive: state.isActive,
                                businessType: state.businessType,
                                updatedById: userId
                            });

                    if (response.data.code === 200) {
                        const created = !state.deleteMode && state.id === '';
                        await methods.populateMainData();
                        mainGrid.refresh();
                        mainModal.obj.hide();

                        Swal.fire({
                            icon: 'success',
                            title: state.deleteMode ? 'Tenant Deleted' : created ? 'Tenant Created' : 'Tenant Updated',
                            text: created
                                ? `${state.name} is ready. Its administrator can sign in with ${state.adminEmail}.`
                                : undefined,
                            timer: created ? undefined : 2000,
                            showConfirmButton: created
                        });
                    } else {
                        Swal.fire({
                            icon: 'error',
                            title: 'Save Failed',
                            text: response.data.message ?? 'Please check your data.',
                            confirmButtonText: 'Try Again'
                        });
                    }
                } catch (error) {
                    Swal.fire({
                        icon: 'error',
                        title: 'An Error Occurred',
                        text: error.response?.data?.message ?? 'Please try again.',
                        confirmButtonText: 'OK'
                    });
                } finally {
                    state.isSubmitting = false;
                }
            },
        };

        Vue.onMounted(async () => {
            try {
                await SecurityManager.authorizePage(['Tenants']);
                await SecurityManager.validateToken();

                await methods.populateMainData();
                mainGrid.create(state.mainData);
                mainModal.create();
                detailsModal.create();
                mainModalRef.value?.addEventListener('hidden.bs.modal', resetFormState);
            } catch (e) {
                // Surfaced rather than swallowed: a failure here leaves an empty page with no clue.
                console.error('TenantList failed to initialise', e);
            }
        });

        Vue.onUnmounted(() => {
            mainModalRef.value?.removeEventListener('hidden.bs.modal', resetFormState);
        });

        const mainGrid = {
            obj: null,
            create: (dataSource) => {
                mainGrid.obj = new ej.grids.Grid({
                    height: '360px',
                    dataSource: dataSource,
                    allowFiltering: true,
                    allowSorting: true,
                    allowSelection: true,
                    allowTextWrap: true,
                    allowResizing: true,
                    allowPaging: true,
                    allowExcelExport: true,
                    filterSettings: { type: 'CheckBox' },
                    searchSettings: { keyDelay: 150, searchAsType: true },
                    sortSettings: { columns: [{ field: 'name', direction: 'Ascending' }] },
                    pageSettings: { currentPage: 1, pageSize: 50, pageSizes: ["10", "20", "50", "100", "All"] },
                    selectionSettings: { persistSelection: true, type: 'Single' },
                    autoFit: true,
                    showColumnMenu: true,
                    gridLines: 'Horizontal',
                    columns: [
                        { type: 'checkbox', width: 60 },
                        { field: 'id', isPrimaryKey: true, headerText: 'Id', visible: false },
                        { field: 'name', headerText: 'Organisation', width: 220, minWidth: 200 },
                        { field: 'slug', headerText: 'Address', width: 160, minWidth: 140 },
                        { field: 'businessTypeText', headerText: 'Business Type', width: 150, minWidth: 130 },
                        { field: 'userCount', headerText: 'Users', width: 100, textAlign: 'Right' },
                        { field: 'productCount', headerText: 'Products', width: 110, textAlign: 'Right' },
                        { field: 'warehouseCount', headerText: 'Warehouses', width: 120, textAlign: 'Right' },
                        { field: 'salesOrderCount', headerText: 'Sales Orders', width: 120, textAlign: 'Right' },
                        { field: 'purchaseOrderCount', headerText: 'Purchase Orders', width: 140, textAlign: 'Right' },
                        { field: 'planName', headerText: 'Plan', width: 140, minWidth: 110 },
                        {
                            field: 'subscriptionStatusText', headerText: 'Subscription', width: 140, textAlign: 'Center',
                            template: '${if(planName)}${if(isEntitled)}<span class="badge bg-success">${subscriptionStatusText}</span>${else}<span class="badge bg-danger">${subscriptionStatusText}</span>${/if}${else}<span class="text-muted">None</span>${/if}'
                        },
                        {
                            field: 'isActive', headerText: 'Status', width: 120, textAlign: 'Center',
                            // String template, not a function: EJ2 runs column templates through its
                            // own engine, and a function leaves the grid rendering nothing at all.
                            template: '${if(isActive)}<span class="badge bg-success">Active</span>${else}<span class="badge bg-secondary">Inactive</span>${/if}'
                        },
                        { field: 'createdAtUtc', headerText: 'Created', width: 160, format: 'dd/MM/yyyy HH:mm' }
                    ],
                    toolbar: [
                        'ExcelExport', 'Search',
                        { type: 'Separator' },
                        { text: 'Add', tooltipText: 'Add', prefixIcon: 'e-add', id: 'AddCustom' },
                        { text: 'Edit', tooltipText: 'Edit', prefixIcon: 'e-edit', id: 'EditCustom' },
                        { text: 'Delete', tooltipText: 'Delete', prefixIcon: 'e-delete', id: 'DeleteCustom' },
                        { type: 'Separator' },
                        { text: 'Details', tooltipText: 'View users, products and warehouses of this tenant (read-only)', prefixIcon: 'e-eye', id: 'DetailsCustom' },
                    ],
                    dataBound: function () {
                        mainGrid.obj.toolbarModule.enableItems(['EditCustom', 'DeleteCustom', 'DetailsCustom'], false);
                        mainGrid.obj.autoFitColumns(['name', 'slug', 'businessTypeText', 'userCount', 'productCount', 'warehouseCount', 'salesOrderCount', 'purchaseOrderCount', 'planName', 'subscriptionStatusText', 'isActive', 'createdAtUtc']);
                    },
                    rowSelected: () => {
                        mainGrid.obj.toolbarModule.enableItems(['EditCustom', 'DeleteCustom', 'DetailsCustom'],
                            mainGrid.obj.getSelectedRecords().length === 1);
                    },
                    rowDeselected: () => {
                        mainGrid.obj.toolbarModule.enableItems(['EditCustom', 'DeleteCustom', 'DetailsCustom'],
                            mainGrid.obj.getSelectedRecords().length === 1);
                    },
                    rowSelecting: () => {
                        if (mainGrid.obj.getSelectedRecords().length) {
                            mainGrid.obj.clearSelection();
                        }
                    },
                    toolbarClick: (args) => {
                        if (args.item.id === 'MainGrid_excelexport') {
                            mainGrid.obj.excelExport();
                        }

                        if (args.item.id === 'AddCustom') {
                            resetFormState();
                            state.deleteMode = false;
                            state.mainTitle = 'Add Tenant';
                            mainModal.obj.show();
                        }

                        const selected = mainGrid.obj.getSelectedRecords()[0];

                        if (args.item.id === 'EditCustom' && selected) {
                            state.deleteMode = false;
                            state.mainTitle = 'Edit Tenant';
                            state.id = selected.id ?? '';
                            state.name = selected.name ?? '';
                            state.slug = selected.slug ?? '';
                            state.isActive = selected.isActive ?? true;
                            state.businessType = selected.businessType ?? 0;
                            mainModal.obj.show();
                        }

                        if (args.item.id === 'DeleteCustom' && selected) {
                            state.deleteMode = true;
                            state.mainTitle = 'Delete Tenant?';
                            state.id = selected.id ?? '';
                            state.name = selected.name ?? '';
                            state.slug = selected.slug ?? '';
                            state.isActive = selected.isActive ?? true;
                            mainModal.obj.show();
                        }

                        if (args.item.id === 'DetailsCustom' && selected) {
                            handler.openDetails(selected);
                        }
                    }
                });

                mainGrid.obj.appendTo(mainGridRef.value);
                GridHeightManager.apply(mainGrid.obj, mainGridRef.value);
                GridActionManager.enableRowDoubleClickEdit(mainGrid.obj);
            },
            refresh: () => {
                mainGrid.obj.setProperties({ dataSource: state.mainData });
            }
        };

        const mainModal = {
            obj: null,
            create: () => {
                mainModal.obj = new bootstrap.Modal(mainModalRef.value, {
                    backdrop: 'static',
                    keyboard: false
                });
            }
        };

        const detailsModal = {
            obj: null,
            create: () => {
                detailsModal.obj = new bootstrap.Modal(detailsModalRef.value, {
                    backdrop: 'static',
                    keyboard: false
                });
            }
        };

        return { mainGridRef, mainModalRef, detailsModalRef, state, handler, tabs, filteredProducts };
    }
};

Vue.createApp(App).mount('#app');
