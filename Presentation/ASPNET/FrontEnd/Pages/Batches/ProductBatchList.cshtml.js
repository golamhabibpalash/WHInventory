const App = {
    setup() {
        const state = Vue.reactive({
            capabilityEnabled: true,
            mainData: [],
            products: [],
            deleteMode: false,
            mainTitle: null,
            id: '',
            productId: '',
            batchNumber: '',
            expiryDate: '',
            manufactureDate: '',
            notes: '',
            errors: { productId: '', batchNumber: '' },
            isSubmitting: false
        });

        const mainGridRef = Vue.ref(null);
        const mainModalRef = Vue.ref(null);

        // Converts an ISO datetime (or null) to the yyyy-mm-dd an <input type=date> expects.
        const toDateInput = (value) => {
            if (!value) return '';
            const d = new Date(value);
            if (isNaN(d)) return '';
            return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
        };

        const resetFormState = () => {
            state.id = '';
            state.productId = '';
            state.batchNumber = '';
            state.expiryDate = '';
            state.manufactureDate = '';
            state.notes = '';
            state.errors = { productId: '', batchNumber: '' };
        };

        const validateForm = () => {
            state.errors = { productId: '', batchNumber: '' };
            let isValid = true;
            if (state.deleteMode) return true;
            if (!state.productId) {
                state.errors.productId = 'Product is required.';
                isValid = false;
            }
            if (!state.batchNumber) {
                state.errors.batchNumber = 'Batch number is required.';
                isValid = false;
            }
            return isValid;
        };

        const services = {
            getMainData: async () => await AxiosManager.get('/Batch/GetProductBatchList', {}),
            getProducts: async () => await AxiosManager.get('/Product/GetProductList', {}),
            createMainData: async (payload) => await AxiosManager.post('/Batch/CreateProductBatch', payload),
            updateMainData: async (payload) => await AxiosManager.post('/Batch/UpdateProductBatch', payload),
            deleteMainData: async (id, deletedById) => await AxiosManager.post('/Batch/DeleteProductBatch', { id, deletedById }),
        };

        const methods = {
            populateMainData: async () => {
                const response = await services.getMainData();
                state.mainData = (response?.data?.content?.data ?? []).map(item => ({
                    ...item,
                    expiryDate: item.expiryDate ? new Date(item.expiryDate) : null,
                    manufactureDate: item.manufactureDate ? new Date(item.manufactureDate) : null
                }));
            },
            populateProducts: async () => {
                const response = await services.getProducts();
                state.products = response?.data?.content?.data ?? [];
            }
        };

        const handler = {
            handleSubmit: async function () {
                try {
                    state.isSubmitting = true;
                    if (!validateForm()) return;

                    const userId = StorageManager.getUserId();
                    const response = state.deleteMode
                        ? await services.deleteMainData(state.id, userId)
                        : state.id === ''
                            ? await services.createMainData({
                                productId: state.productId,
                                batchNumber: state.batchNumber,
                                expiryDate: state.expiryDate || null,
                                manufactureDate: state.manufactureDate || null,
                                notes: state.notes,
                                createdById: userId
                            })
                            : await services.updateMainData({
                                id: state.id,
                                batchNumber: state.batchNumber,
                                expiryDate: state.expiryDate || null,
                                manufactureDate: state.manufactureDate || null,
                                notes: state.notes,
                                updatedById: userId
                            });

                    if (response.data.code === 200) {
                        await methods.populateMainData();
                        mainGrid.refresh();
                        mainModal.obj.hide();
                        Swal.fire({ icon: 'success', title: state.deleteMode ? 'Batch Deleted' : (state.id ? 'Batch Updated' : 'Batch Created') });
                    } else {
                        Swal.fire({ icon: 'error', title: 'Save Failed', text: response.data.message ?? 'Please check your data.', confirmButtonText: 'Try Again' });
                    }
                } catch (error) {
                    Swal.fire({ icon: 'error', title: 'An Error Occurred', text: error.response?.data?.message ?? 'Please try again.', confirmButtonText: 'OK' });
                } finally {
                    state.isSubmitting = false;
                }
            }
        };

        Vue.onMounted(async () => {
            try {
                await SecurityManager.authorizePage(['Batches']);
                await SecurityManager.validateToken();

                state.capabilityEnabled = await BusinessProfileManager.hasCapability('BatchExpiry');
                if (!state.capabilityEnabled) return;

                await methods.populateProducts();
                await methods.populateMainData();
                mainGrid.create(state.mainData);
                mainModal.create();
                mainModalRef.value?.addEventListener('hidden.bs.modal', resetFormState);
            } catch (e) {
                console.error('ProductBatchList failed to initialise', e);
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
                    allowResizing: true,
                    allowPaging: true,
                    filterSettings: { type: 'CheckBox' },
                    searchSettings: { keyDelay: 150, searchAsType: true },
                    pageSettings: { currentPage: 1, pageSize: 50, pageSizes: ["10", "20", "50", "100", "All"] },
                    selectionSettings: { persistSelection: true, type: 'Single' },
                    autoFit: true,
                    showColumnMenu: true,
                    gridLines: 'Horizontal',
                    columns: [
                        { type: 'checkbox', width: 60 },
                        { field: 'id', isPrimaryKey: true, headerText: 'Id', visible: false },
                        { field: 'productName', headerText: 'Product', width: 220, minWidth: 180 },
                        { field: 'batchNumber', headerText: 'Batch No.', width: 150, minWidth: 120 },
                        { field: 'expiryDate', headerText: 'Expiry', width: 130, format: 'dd/MM/yyyy', textAlign: 'Center' },
                        { field: 'onHand', headerText: 'On Hand', width: 110, textAlign: 'Right' },
                        {
                            field: 'isExpired', headerText: 'Status', width: 120, textAlign: 'Center',
                            template: '${if(isExpired)}<span class="badge bg-danger">Expired</span>${else}<span class="badge bg-success">Valid</span>${/if}'
                        },
                        { field: 'manufactureDate', headerText: 'Mfg', width: 130, format: 'dd/MM/yyyy', textAlign: 'Center' }
                    ],
                    toolbar: [
                        'Search',
                        { type: 'Separator' },
                        { text: 'Add', tooltipText: 'Add', prefixIcon: 'e-add', id: 'AddCustom' },
                        { text: 'Edit', tooltipText: 'Edit', prefixIcon: 'e-edit', id: 'EditCustom' },
                        { text: 'Delete', tooltipText: 'Delete', prefixIcon: 'e-delete', id: 'DeleteCustom' }
                    ],
                    dataBound: function () {
                        mainGrid.obj.toolbarModule.enableItems(['EditCustom', 'DeleteCustom'], false);
                    },
                    rowSelected: () => {
                        mainGrid.obj.toolbarModule.enableItems(['EditCustom', 'DeleteCustom'], mainGrid.obj.getSelectedRecords().length === 1);
                    },
                    rowDeselected: () => {
                        mainGrid.obj.toolbarModule.enableItems(['EditCustom', 'DeleteCustom'], mainGrid.obj.getSelectedRecords().length === 1);
                    },
                    toolbarClick: (args) => {
                        if (args.item.id === 'AddCustom') {
                            resetFormState();
                            state.deleteMode = false;
                            state.mainTitle = 'Add Batch';
                            mainModal.obj.show();
                        }
                        const selected = mainGrid.obj.getSelectedRecords()[0];
                        if (args.item.id === 'EditCustom' && selected) {
                            state.deleteMode = false;
                            state.mainTitle = 'Edit Batch';
                            state.id = selected.id ?? '';
                            state.productId = selected.productId ?? '';
                            state.batchNumber = selected.batchNumber ?? '';
                            state.expiryDate = toDateInput(selected.expiryDate);
                            state.manufactureDate = toDateInput(selected.manufactureDate);
                            state.notes = selected.notes ?? '';
                            mainModal.obj.show();
                        }
                        if (args.item.id === 'DeleteCustom' && selected) {
                            state.deleteMode = true;
                            state.mainTitle = 'Delete Batch?';
                            state.id = selected.id ?? '';
                            state.productId = selected.productId ?? '';
                            state.batchNumber = selected.batchNumber ?? '';
                            mainModal.obj.show();
                        }
                    }
                });
                mainGrid.obj.appendTo(mainGridRef.value);
                GridHeightManager.apply(mainGrid.obj, mainGridRef.value);
            },
            refresh: () => {
                mainGrid.obj.setProperties({ dataSource: state.mainData });
            }
        };

        const mainModal = {
            obj: null,
            create: () => {
                mainModal.obj = new bootstrap.Modal(mainModalRef.value, { backdrop: 'static', keyboard: false });
            }
        };

        return { mainGridRef, mainModalRef, state, handler };
    }
};

Vue.createApp(App).mount('#app');
